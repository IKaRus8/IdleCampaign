using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Core.Initialization.Interfaces;
using Core.ResourceLoader;
using Core.ResourceLoader.Interfaces;
using Cysharp.Threading.Tasks;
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
    public class BootInitializationTests
    {
        private const string BootScene = "Boot";
        private const string MenuScene = "StartMenuScene";
        private const string FailureMessage = "Controlled Boot initialization failure";

        private sealed class ControlledFirstAttempt : IInitializableAsync
        {
            private readonly IInitializableAsync _addressables;
            private readonly UniTaskCompletionSource _firstAttempt = new();

            public ControlledFirstAttempt(IInitializableAsync addressables)
            {
                _addressables = addressables;
            }

            public int Attempts { get; private set; }

            public async UniTask InitializeAsync()
            {
                Attempts++;
                if (Attempts == 1)
                    await _firstAttempt.Task;

                await _addressables.InitializeAsync();
            }

            public void Succeed() => _firstAttempt.TrySetResult();
            public void Fail() => _firstAttempt.TrySetException(new InvalidOperationException(FailureMessage));
            public void Cancel() => _firstAttempt.TrySetCanceled();
        }

        private sealed class RecordingSceneTransport : ISceneTransport
        {
            private readonly AddressableSceneTransport _transport = new();

            public int MenuLoads { get; private set; }

            public UniTask<Scene> LoadSingleAsync(string sceneKey)
            {
                Assert.That(sceneKey, Is.EqualTo(MenuScene));
                MenuLoads++;
                return _transport.LoadSingleAsync(sceneKey);
            }
        }

        private ControlledFirstAttempt _step;
        private bool _started;
        private bool _hadDispatcher;

        [UnityTest]
        public IEnumerator ProjectContextRegistersOneInstanceOfEachBootService()
        {
            yield return OpenBoot();
            yield return WaitForMenu("Boot to open the menu");

            var container = ProjectContext.Instance.Container;
            Assert.That(ResolveSingleBinding<IInitializableAsync>(container), Is.TypeOf<AddressablesManager>());
            ResolveSingleBinding<BootInitialization>(container);
            Assert.That(ResolveSingleBinding<IResourceLoadService>(container), Is.TypeOf<ResourcesLoadService>());
            ResolveSingleBinding<ISceneLoadService>(container);
        }

        [UnityTest]
        public IEnumerator FailedBootStaysActiveAndRetryOpensMenu()
        {
            yield return OpenBoot(controlFirstAttempt: true);
            yield return WaitForFirstAttempt();

            var context = ProjectContext.Instance;
            var boot = SceneManager.GetActiveScene();
            var transitions = context.Container.Resolve<ISceneLoadService>();
            LogAssert.Expect(LogType.Exception, new Regex($"InvalidOperationException: {FailureMessage}"));
            _step.Fail();
            yield return WaitFor(() => transitions.Current.Phase == SceneTransitionPhase.Failed, "Boot failure");

            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(boot));
            Assert.That(_step.Attempts, Is.EqualTo(1));

            var retry = transitions.RetryAsync(transitions.Current.TransitionId);
            yield return WaitFor(() => retry.Status != UniTaskStatus.Pending, "retried Boot to open the menu");
            Assert.That(retry.GetAwaiter().GetResult().Status, Is.EqualTo(SceneTransitionStatus.Ready));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MenuScene));

            Assert.That(ProjectContext.Instance, Is.SameAs(context));
            Assert.That(_step.Attempts, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator RetainedAddressablesFailureShowsRestartWithoutRetry()
        {
            const string primaryFailure = "Original Addressables initialization failure";
            const string restartMessage = "Could not initialize game resources. Restart the app.";

            void ArrangeRetainedFailure()
            {
                var manager = ProjectContext.Instance.Container.Resolve<IInitializableAsync>();
                Assert.That(manager, Is.TypeOf<AddressablesManager>());
                // Arrange IC-45's sticky state without changing Addressables for other tests.
                var retainedFailure = typeof(AddressablesManager).GetField("_initializationFailure",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                Assert.That(retainedFailure, Is.Not.Null);
                retainedFailure.SetValue(manager, ExceptionDispatchInfo.Capture(new InvalidOperationException(primaryFailure)));
            }

            ProjectContext.PostInstall += ArrangeRetainedFailure;
            try
            {
                LogAssert.Expect(LogType.Exception, new Regex($"InvalidOperationException: {primaryFailure}"));
                yield return OpenBoot();
            }
            finally
            {
                ProjectContext.PostInstall -= ArrangeRetainedFailure;
            }

            var context = ProjectContext.Instance;
            var transitions = context.Container.Resolve<ISceneLoadService>();
            VisualElement overlay = null;
            yield return WaitFor(() =>
            {
                overlay = context.GetComponentsInChildren<UIDocument>(true)
                    .Select(document => document.rootVisualElement?.Q("RunLoadingOverlay"))
                    .SingleOrDefault(element => element != null);
                var message = overlay?.Q<Label>("RunLoadingMessage");
                return transitions.Current.Phase == SceneTransitionPhase.Failed &&
                    message?.panel != null && message.worldBound.width > 0;
            }, "restart instructions on the Boot overlay");

            var failure = transitions.Current;
            Assert.That(failure.Reason, Is.EqualTo(restartMessage));
            Assert.That(failure.CanRetry, Is.False);
            Assert.That(overlay.Q<Label>("RunLoadingMessage").text, Is.EqualTo(restartMessage));
            Assert.That(overlay.Q<Button>("RetryButton").resolvedStyle.display, Is.EqualTo(DisplayStyle.None));

            var retry = transitions.RetryAsync(failure.TransitionId);
            Assert.That(retry.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            Assert.That(retry.GetAwaiter().GetResult().Status, Is.EqualTo(SceneTransitionStatus.Busy));
            Assert.That(transitions.Current, Is.SameAs(failure));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(BootScene));
        }

        [UnityTest]
        public IEnumerator ConcurrentWaitersShareAttemptAndRetainReadiness()
        {
            yield return OpenBoot(controlFirstAttempt: true);
            yield return WaitForFirstAttempt();

            var initialization = ProjectContext.Instance.Container.Resolve<BootInitialization>();
            var first = initialization.EnsureReadyAsync();
            var second = initialization.EnsureReadyAsync();
            Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(second.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(_step.Attempts, Is.EqualTo(1));

            _step.Succeed();
            yield return WaitFor(() => first.Status != UniTaskStatus.Pending && second.Status != UniTaskStatus.Pending,
                "both waiters to complete the same attempt");
            first.GetAwaiter().GetResult();
            second.GetAwaiter().GetResult();
            yield return WaitForMenu("ready Boot to open the menu");

            var ready = initialization.EnsureReadyAsync();
            Assert.That(ready.Status, Is.EqualTo(UniTaskStatus.Succeeded));
            ready.GetAwaiter().GetResult();
            Assert.That(_step.Attempts, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator DisabledBootDoesNotOpenMenuWhenInitializationCompletes()
        {
            var sceneLoads = new RecordingSceneTransport();
            void RecordSceneLoads() => ProjectContext.Instance.Container
                .Rebind<ISceneTransport>().FromInstance(sceneLoads);

            ProjectContext.PostInstall += RecordSceneLoads;
            try
            {
                yield return OpenBoot(controlFirstAttempt: true);
            }
            finally
            {
                ProjectContext.PostInstall -= RecordSceneLoads;
            }

            yield return WaitForFirstAttempt();
            var boot = SceneManager.GetActiveScene();
            var controller = Object.FindAnyObjectByType<StartSceneController>();
            Assert.That(controller, Is.Not.Null);
            Assert.That(controller.gameObject.scene, Is.EqualTo(boot));
            controller.enabled = false;

            var readiness = ProjectContext.Instance.Container.Resolve<BootInitialization>().EnsureReadyAsync();
            _step.Succeed();
            yield return WaitFor(() => readiness.Status != UniTaskStatus.Pending, "initialization after Boot was disabled");
            readiness.GetAwaiter().GetResult();

            Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(boot));
            Assert.That(sceneLoads.MenuLoads, Is.Zero);

            controller.enabled = true;
            yield return WaitForMenu("reenabled Boot to open the menu");
            Assert.That(sceneLoads.MenuLoads, Is.EqualTo(1));
            Assert.That(_step.Attempts, Is.EqualTo(1));
        }

        private IEnumerator OpenBoot(bool controlFirstAttempt = false)
        {
            Assert.That(ProjectContext.HasInstance, Is.False, "Expected a fresh Boot");
            _hadDispatcher = MainThreadDispatcher.IsInitialized;
            _started = true;
            if (controlFirstAttempt)
                ProjectContext.PostInstall += ControlFirstAttempt;

            yield return SceneManager.LoadSceneAsync(BootScene, LoadSceneMode.Single);
        }

        private IEnumerator WaitForFirstAttempt()
        {
            yield return WaitFor(() => _step?.Attempts > 0, "the first attempt to begin");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(BootScene));
        }

        private void ControlFirstAttempt()
        {
            ProjectContext.PostInstall -= ControlFirstAttempt;
            var container = ProjectContext.Instance.Container;
            _step = new ControlledFirstAttempt(container.Resolve<IInitializableAsync>());
            container.Rebind<IInitializableAsync>().FromInstance(_step);
        }

        private static T ResolveSingleBinding<T>(DiContainer container)
        {
            var services = container.ResolveAll<T>();
            Assert.That(services, Has.Count.EqualTo(1), typeof(T).FullName);
            Assert.That(container.Resolve<T>(), Is.SameAs(services[0]), typeof(T).FullName);
            return services[0];
        }

        private static IEnumerator WaitForMenu(string expected)
        {
            var transitions = ProjectContext.Instance.Container.Resolve<ISceneLoadService>();
            yield return WaitFor(() =>
            {
                var snapshot = transitions.Current;
                Assert.That(snapshot.Phase, Is.Not.EqualTo(SceneTransitionPhase.Failed), snapshot.Reason);
                return snapshot.Phase == SceneTransitionPhase.Idle &&
                    SceneManager.GetActiveScene().name == MenuScene;
            }, expected);
        }

        private static IEnumerator WaitFor(Func<bool> ready, string expected)
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 45;
            while (!ready())
            {
                if (Time.realtimeSinceStartupAsDouble >= deadline)
                    Assert.Fail($"Timed out waiting for {expected} in {SceneManager.GetActiveScene().name}");
                yield return null;
            }
        }

        [UnityTearDown]
        public IEnumerator UnloadBoot()
        {
            ProjectContext.PostInstall -= ControlFirstAttempt;
            if (!_started)
                yield break;

            _started = false;

            var controller = Object.FindAnyObjectByType<StartSceneController>();
            if (controller != null)
                controller.enabled = false;

            _step?.Cancel();
            _step = null;
            if (ProjectContext.HasInstance)
            {
                var transitions = ProjectContext.Instance.Container.Resolve<ISceneLoadService>();
                yield return WaitFor(() => transitions.Current.Phase is
                    SceneTransitionPhase.Idle or SceneTransitionPhase.Failed, "Boot navigation to settle");
            }

            var scene = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene(nameof(BootInitializationTests)));
            yield return SceneManager.UnloadSceneAsync(scene);
            if (ProjectContext.HasInstance)
                Object.Destroy(ProjectContext.Instance.gameObject);
            if (!_hadDispatcher && MainThreadDispatcher.IsInitialized)
                Object.Destroy(Object.FindAnyObjectByType<MainThreadDispatcher>().gameObject);
            yield return null;
        }
    }
}
