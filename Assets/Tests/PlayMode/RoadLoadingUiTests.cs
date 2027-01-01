using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Zenject;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.PlayMode
{
    public class RoadLoadingUiTests
    {
        private sealed class ControlledInitialization : IAsyncInitialization
        {
            private readonly UniTaskCompletionSource _completion = new();

            public ControlledInitialization()
            {
                Initialization = UniTask.Lazy(() =>
                {
                    Attempts++;
                    return _completion.Task;
                });
            }

            public AsyncLazy Initialization { get; }
            public int Attempts { get; private set; }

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
        private ControlledInitialization _initialization;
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
            Assert.That(_initialization.Attempts, Is.EqualTo(1));
            _initialization.Finish(RoadLoadingStatus.Ready);
            yield return WaitFor(() => state != null, "the road initialization outcome with a disabled view");
            Assert.That(state.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            AssertLoading(loading: false);

            _view.enabled = true;
            yield return null; // The initially disabled view binds for the first time in Start.
            AssertLoading(loading: false);
            Assert.That(_initialization.Attempts, Is.EqualTo(1));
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
            Assert.That(_initialization.Attempts, Is.EqualTo(1));

            _view.enabled = false;
            AssertLoading(loading: false);
            _initialization.Finish(RoadLoadingStatus.Ready);

            yield return WaitFor(() => state != null, "the road loading outcome while the view is closed");
            Assert.That(state?.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            _view.enabled = true;
            AssertLoading(loading: false);
            Assert.That(_initialization.Attempts, Is.EqualTo(1));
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

            _initialization.Finish(RoadLoadingStatus.Ready);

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
            _initialization.Finish(RoadLoadingStatus.Ready);
            yield return WaitFor(() => !_view.LoadPanel.activeSelf, "the panel to observe completion directly");

            Assert.That(committedState?.Status, Is.EqualTo(RoadLoadingStatus.Ready));
            Assert.That(_viewEvents.ViewDeliveries, Is.Zero);
            AssertLoading(loading: false);
        }

        private IEnumerator CheckCompletion(RoadLoadingStatus outcome)
        {
            RoadLoadingState state = null;
            yield return OpenRoad(bus => bus.Subscribe<RoadLoadingChanged>(change => state = change.State, _observers));
            if (outcome == RoadLoadingStatus.Failed)
                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: Controlled road initialization failure"));

            _initialization.Finish(outcome);
            yield return WaitFor(() => !_view.LoadPanel.activeSelf, "the loading panel to close");

            Assert.That(state?.Status, Is.EqualTo(outcome));
            Assert.That(_viewEvents.ViewDeliveries, Is.EqualTo(1));
            Assert.That(_initialization.Attempts, Is.EqualTo(1));
            AssertLoading(loading: false);
        }

        private IEnumerator OpenRoad(Action<IEventBus> arrange, bool disableViewBeforeStart = false)
        {
            Assert.That(ProjectContext.HasInstance, Is.False, "Expected a fresh Boot");
            _hadDispatcher = MainThreadDispatcher.IsInitialized;
            _observers = new Lifetime();
            _started = true;
            SceneManager.LoadSceneAsync("Boot", LoadSceneMode.Single);
            yield return WaitFor(() => SceneManager.GetActiveScene().name == "StartMenuScene", "Boot to open menu");

            var project = ProjectContext.Instance.Container;
            var bus = project.Resolve<IEventBus>();
            arrange(bus);
            _viewEvents = new RecordingEventBus(bus);
            _initialization = new ControlledInitialization();

            Assert.That(SceneContext.ExtraBindingsLateInstallMethod, Is.Null);
            Action<DiContainer> installFixture = container =>
            {
                container.Rebind<IAsyncInitialization>().FromInstance(_initialization);
                container.Bind<IEventBus>().FromInstance(_viewEvents);
                if (disableViewBeforeStart)
                    Object.FindAnyObjectByType<InitGameSceneController>().enabled = false;
            };
            SceneContext.ExtraBindingsLateInstallMethod = installFixture;
            try
            {
                project.Resolve<ISceneLoadService>().LoadLevelScene();
                yield return WaitFor(() => SceneManager.GetActiveScene().name == "RoadScene", "RoadScene to activate");
            }
            finally
            {
                if (SceneContext.ExtraBindingsLateInstallMethod == installFixture)
                    SceneContext.ExtraBindingsLateInstallMethod = null;
            }

            _view = Object.FindAnyObjectByType<InitGameSceneController>();
            Assert.That(_view, Is.Not.Null);
            yield return WaitFor(() => _initialization.Attempts == 1, "the scene to start road initialization");
            if (!disableViewBeforeStart)
                yield return WaitFor(() => _view.LoadPanel.activeSelf, "the loading view to bind");
            var road = SceneManager.GetActiveScene().GetRootGameObjects().Select(root => root.GetComponent<SceneContext>())
                .Single(context => context != null).Container;
            _inputProbe = new VisualElement();
            _probeRegistration = road.Resolve<IScreenManager>().RegisterSceneInputRoot(_inputProbe);
            AssertLoading(loading: !disableViewBeforeStart);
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
            if (ProjectContext.HasInstance)
                Object.Destroy(ProjectContext.Instance.gameObject);
            if (!_hadDispatcher && MainThreadDispatcher.IsInitialized)
                Object.Destroy(Object.FindAnyObjectByType<MainThreadDispatcher>().gameObject);
            yield return null;
        }
    }
}
