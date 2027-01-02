using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Core.Events.Interfaces;
using Core.ResourceLoader;
using Core.ResourceLoader.Interfaces;
using Core.ScreenManager.Interfaces;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using NUnit.Framework;
using UI.Interfaces;
using UI.Services;
using UniRx;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Zenject;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.PlayMode
{
    public class RoadLoadingUiTests
    {
        private sealed class ControlledPlayerResources : ResourcesLoadService, IResourceLoadService
        {
            private readonly IResourceLoadService _production;
            private readonly UniTaskCompletionSource _completion = new();

            public ControlledPlayerResources(IResourceLoadService production) => _production = production;

            public int Attempts { get; private set; }

            async UniTask<T> IResourceLoadService.LoadAsync<T>(string key, ILifetime lifetime)
            {
                if (key == "DogPBR")
                {
                    Attempts++;
                    await _completion.Task;
                }

                return await _production.LoadAsync<T>(key, lifetime);
            }

            public void CancelPending() => _completion.TrySetCanceled();

            public void Finish(RoadLoadingStatus outcome)
            {
                switch (outcome)
                {
                    case RoadLoadingStatus.Ready:
                        Assert.That(_completion.TrySetResult(), Is.True);
                        break;
                    case RoadLoadingStatus.Failed:
                        Assert.That(_completion.TrySetException(
                            new InvalidOperationException("Controlled road initialization failure")), Is.True);
                        break;
                    case RoadLoadingStatus.Canceled:
                        Assert.That(_completion.TrySetCanceled(), Is.True);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(outcome));
                }
            }
        }

        private sealed class RecordingEventBus : IEventBus
        {
            private readonly IEventBus _bus;

            public RecordingEventBus(IEventBus bus) => _bus = bus;

            public int ViewDeliveries { get; private set; }

            public IDisposable Subscribe<TEvent>(Action<TEvent> handler, ILifetime lifetime)
                => _bus.Subscribe<TEvent>(message =>
                {
                    ViewDeliveries++;
                    handler(message);
                }, lifetime);

            public void Publish<TEvent>(TEvent message) => _bus.Publish(message);
        }

        private Lifetime _observers;
        private ControlledPlayerResources _resources;
        private IRoadRunEntry _entry;
        private RoadLoadingState _loading;
        private UniTask _preparation;
        private Guid _attemptId;
        private RecordingEventBus _viewEvents;
        private InitGameSceneController _view;
        private VisualElement _inputProbe;
        private IDisposable _probeRegistration;
        private bool _started;
        private bool _hadDispatcher;

        [UnityTest]
        public IEnumerator RoadLoadingCompletesAndRestoresInput()
            => CheckCompletion(RoadLoadingStatus.Ready);

        [UnityTest]
        public IEnumerator RoadLoadingFailureRestoresInput()
            => CheckCompletion(RoadLoadingStatus.Failed);

        [UnityTest]
        public IEnumerator RoadLoadingCancellationRestoresInput()
            => CheckCompletion(RoadLoadingStatus.Canceled);

        [UnityTest]
        public IEnumerator InitiallyDisabledLoadingViewDoesNotDelayRoadInitialization()
        {
            RoadLoadingState state = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change => state = change.State, _observers),
                disableViewBeforeStart: true);

            Assert.That(_view.enabled, Is.False);
            Assert.That(_resources.Attempts, Is.EqualTo(1));
            yield return FinishPreparation(RoadLoadingStatus.Ready);
            yield return WaitFor(() => state != null, "the road initialization outcome with a disabled view");
            Assert.That(state.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            AssertLoading(loading: false);

            _view.enabled = true;
            yield return null; // The initially disabled view binds for the first time in Start.
            AssertLoading(loading: false);
            Assert.That(_resources.Attempts, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ClosedLoadingViewMissesEventAndReopensFromSnapshot()
        {
            RoadLoadingState state = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change => state = change.State, _observers));
            _view.enabled = false;
            AssertLoading(loading: false);
            _view.enabled = true;
            AssertLoading(loading: true);
            Assert.That(_resources.Attempts, Is.EqualTo(1));

            _view.enabled = false;
            AssertLoading(loading: false);
            yield return FinishPreparation(RoadLoadingStatus.Ready);

            yield return WaitFor(() => state != null, "the road loading outcome while the view is closed");
            Assert.That(state?.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            _view.enabled = true;
            AssertLoading(loading: false);
            Assert.That(_resources.Attempts, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator SynchronousLoadingViewReopenReadsCommittedOutcome()
        {
            RoadLoadingStatus? statusDuringPublish = null;
            bool? panelActiveDuringPublish = null;
            bool? inputEnabledDuringPublish = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change =>
            {
                statusDuringPublish = change.State.Status;
                _view.enabled = false;
                _view.enabled = true;
                panelActiveDuringPublish = _view.LoadPanel.activeSelf;
                inputEnabledDuringPublish = _inputProbe.enabledSelf;
            }, _observers));

            yield return FinishPreparation(RoadLoadingStatus.Ready);

            yield return WaitFor(() => statusDuringPublish.HasValue, "the synchronous road loading notification");
            Assert.That(statusDuringPublish, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(panelActiveDuringPublish, Is.False);
            Assert.That(inputEnabledDuringPublish, Is.True);
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            AssertLoading(loading: false);
        }

        [UnityTest]
        public IEnumerator FailingSubscriberDoesNotKeepLoadingViewOrInputBlocked()
        {
            RoadLoadingState committedState = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change =>
            {
                committedState = change.State;
                throw new InvalidOperationException("Controlled road loading subscriber failure");
            }, _observers));

            LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: Controlled road loading subscriber failure"));
            yield return FinishPreparation(RoadLoadingStatus.Ready);
            yield return WaitFor(() => !_view.LoadPanel.activeSelf, "the panel to observe completion directly");

            Assert.That(committedState?.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            AssertLoading(loading: false);
        }

        private IEnumerator CheckCompletion(RoadLoadingStatus outcome)
        {
            RoadLoadingState state = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change => state = change.State, _observers));
            yield return FinishPreparation(outcome);
            yield return WaitFor(() => !_view.LoadPanel.activeSelf, "the loading panel to close");

            Assert.That(state?.Status, Is.EqualTo(outcome));
            Assert.That(_viewEvents.ViewDeliveries, Is.EqualTo(1));
            Assert.That(_resources.Attempts, Is.EqualTo(1));
            AssertLoading(loading: false);
        }

        private IEnumerator OpenRoad(Action<IEventBus> arrange, bool disableViewBeforeStart = false)
        {
            Assert.That(ProjectContext.HasInstance, Is.False, "Expected a fresh Boot");
            _hadDispatcher = MainThreadDispatcher.IsInitialized;
            _observers = new Lifetime();
            _started = true;
            SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return WaitFor(() => ProjectContext.HasInstance, "Boot to create the project context");

            var project = ProjectContext.Instance.Container;
            var scenes = project.Resolve<ISceneLoadService>();
            yield return WaitFor(() => scenes.Current.Phase == SceneTransitionPhase.Failed ||
                (scenes.Current.Phase == SceneTransitionPhase.Idle && SceneManager.GetActiveScene().name == "StartMenuScene"),
                "the project to finish loading StartMenuScene");
            Assert.That(scenes.Current.Phase, Is.EqualTo(SceneTransitionPhase.Idle), scenes.Current.Reason);

            var bus = project.Resolve<IEventBus>();
            arrange(bus);
            _viewEvents = new RecordingEventBus(bus);
            _resources = new ControlledPlayerResources(project.Resolve<IResourceLoadService>());
            var spec = new RunSpec(Guid.NewGuid(), project.Resolve<IChapterCatalogSource>().CreateSnapshot(),
                project.Resolve<ICombatCatalogSource>().CreateSnapshot());
            _attemptId = spec.AttemptId;

            Assert.That(SceneContext.ExtraBindingsLateInstallMethod, Is.Null);
            Action<DiContainer> installFixture = container =>
            {
                container.Bind<IResourceLoadService>().FromInstance(_resources);
                container.Bind<IEventBus>().FromInstance(_viewEvents);
                if (disableViewBeforeStart)
                    Object.FindAnyObjectByType<InitGameSceneController>().enabled = false;
            };
            SceneContext.ExtraBindingsLateInstallMethod = installFixture;
            try
            {
                var load = Addressables.LoadSceneAsync("RoadScene", LoadSceneMode.Single);
                yield return load;
                if (load.Status != AsyncOperationStatus.Succeeded)
                {
                    var failure = load.OperationException;
                    Addressables.Release(load);
                    Assert.Fail($"Failed to open the road for the loading view: {failure}");
                }

                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(load.Result.Scene));
            }
            finally
            {
                if (SceneContext.ExtraBindingsLateInstallMethod == installFixture)
                    SceneContext.ExtraBindingsLateInstallMethod = null;
            }

            _view = Object.FindAnyObjectByType<InitGameSceneController>();
            Assert.That(_view, Is.Not.Null);
            var road = SceneManager.GetActiveScene().GetRootGameObjects().Select(root => root.GetComponent<SceneContext>())
                .Single(context => context != null).Container;
            _entry = road.Resolve<IRoadRunEntry>();
            _loading = road.Resolve<RoadLoadingState>();
            _preparation = _entry.PrepareAsync(spec, CancellationToken.None);
            Assert.That(_entry.TryActivate(_attemptId), Is.False);

            yield return WaitFor(() => _resources.Attempts == 1, "the scene to start road preparation");
            if (!disableViewBeforeStart)
                yield return WaitFor(() => _view.LoadPanel.activeSelf, "the loading view to bind");
            _inputProbe = new VisualElement();
            _probeRegistration = road.Resolve<IScreenManager>().RegisterSceneInputRoot(_inputProbe);
            AssertLoading(loading: !disableViewBeforeStart);
        }

        private IEnumerator FinishPreparation(RoadLoadingStatus outcome)
        {
            _resources.Finish(outcome);
            yield return WaitFor(() => _preparation.Status != UniTaskStatus.Pending, "the road preparation result");

            switch (outcome)
            {
                case RoadLoadingStatus.Ready:
                    _preparation.GetAwaiter().GetResult();
                    Assert.That(_loading.Status, Is.EqualTo(RoadLoadingStatus.Loading));
                    Assert.That(_entry.TryActivate(Guid.NewGuid()), Is.False);
                    Assert.That(_entry.TryActivate(_attemptId), Is.True);
                    Assert.That(_entry.TryActivate(_attemptId), Is.False);
                    break;
                case RoadLoadingStatus.Failed:
                    Assert.That(() => _preparation.GetAwaiter().GetResult(),
                        Throws.TypeOf<InvalidOperationException>().With.Message.Contains("Controlled road initialization failure"));
                    Assert.That(_entry.TryActivate(_attemptId), Is.False);
                    break;
                case RoadLoadingStatus.Canceled:
                    Assert.That(() => _preparation.GetAwaiter().GetResult(), Throws.InstanceOf<OperationCanceledException>());
                    Assert.That(_entry.TryActivate(_attemptId), Is.False);
                    break;
            }
        }

        private void AssertLoading(bool loading)
        {
            Assert.That(_view.LoadPanel.activeSelf, Is.EqualTo(loading));
            Assert.That(_inputProbe.enabledSelf, Is.EqualTo(!loading));
        }

        private static IEnumerator WaitFor(Func<bool> ready, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 45;
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out waiting for {expected}.");
                yield return null;
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadRun()
        {
            _observers?.Dispose();
            _probeRegistration?.Dispose();
            if (!_started)
                yield break;

            _started = false;
            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene(nameof(RoadLoadingUiTests)));
            yield return SceneManager.UnloadSceneAsync(scene);
            _resources?.CancelPending();
            _resources?.Dispose();
            if (ProjectContext.HasInstance)
                Object.Destroy(ProjectContext.Instance.gameObject);
            if (!_hadDispatcher && MainThreadDispatcher.IsInitialized)
                Object.Destroy(Object.FindAnyObjectByType<MainThreadDispatcher>().gameObject);
            yield return null;
        }
    }
}
