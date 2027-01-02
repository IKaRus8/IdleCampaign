using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using UI.Interfaces;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityEngine.SceneManagement;
using Zenject;

namespace UI.Services
{
    public sealed class SceneLoadService : ISceneLoadService
    {
        private const string RoadSceneKey = "RoadScene";
        private const string MenuSceneKey = "StartMenuScene";
        private const string InitializationFailure = "Could not initialize game resources.";
        private const string RestartRequired = InitializationFailure + " Restart the app.";
        private const string MenuFailure = "Could not load the main menu.";
        private const string RoadFailure = "Could not load the road.";
        private const string FighterFailure = "Could not prepare your fighter.";
        private const string ChapterFailure = "Could not load the chapter settings.";
        private const string CombatFailure = "Could not load the combat settings.";

        private enum Destination
        {
            Menu,
            Road
        }

        private sealed class Transition
        {
            public readonly Guid Id = Guid.NewGuid();
            public readonly CancellationTokenSource Cancellation = new();
            public readonly UniTaskCompletionSource<SceneTransitionResult> Completion = new();
            public readonly Destination Destination;
            public bool IsCancelling;
            public bool IsCommitting;

            public Transition(Destination destination) => Destination = destination;
        }

        private readonly BootInitialization _boot;
        private readonly IChapterCatalogSource _chapters;
        private readonly ICombatCatalogSource _combat;
        private readonly ISceneTransport _transport;
        private readonly SceneContextRegistry _contexts;
        private Transition _active;
        private Destination _retryDestination;
        private Scene _menu;
        private Exception _lastInitializationFailure;
        private int _publishing;

        public SceneLoadService(BootInitialization boot, IChapterCatalogSource chapters, ICombatCatalogSource combat,
            ISceneTransport transport, SceneContextRegistry contexts)
        {
            _boot = boot;
            _chapters = chapters;
            _combat = combat;
            _transport = transport;
            _contexts = contexts;
        }

        public SceneTransitionSnapshot Current { get; private set; } = new(Guid.Empty, SceneTransitionPhase.Idle);
        public event Action<SceneTransitionSnapshot> Changed;

        public UniTask<SceneTransitionResult> LoadLevelSceneAsync() => Begin(Destination.Road);

        public UniTask<SceneTransitionResult> LoadMenuSceneAsync(CancellationToken beforeLoadCancellation = default)
            => Begin(Destination.Menu, beforeLoadCancellation);

        public UniTask<SceneTransitionResult> RetryAsync(Guid transitionId)
            => Current.TransitionId == transitionId && Current.CanRetry
                ? Begin(_retryDestination)
                : Busy();

        public UniTask<SceneTransitionResult> BackToMenuAsync(Guid transitionId)
            => Current.TransitionId == transitionId && Current.CanGoBackToMenu
                ? Begin(Destination.Menu, reuseMenu: true)
                : Busy();

        public UniTask<SceneTransitionResult> CancelAsync(Guid transitionId)
        {
            var transition = _active;
            if (_publishing != 0 || transition == null || transition.Id != transitionId ||
                !Current.CanCancel || transition.IsCommitting || transition.IsCancelling)
            {
                return Busy();
            }

            transition.IsCancelling = true;
            // The scene operation keeps the reservation. Cancellation interrupts preparation.
            try
            {
                transition.Cancellation.Cancel();
            }
            catch (AggregateException exception)
            {
                Debug.LogException(exception);
            }

            if (Current.Phase != SceneTransitionPhase.LoadingMenu)
                Publish(new SceneTransitionSnapshot(transition.Id, SceneTransitionPhase.LoadingMenu));

            return transition.Completion.Task;
        }

        private UniTask<SceneTransitionResult> Begin(Destination destination,
            CancellationToken beforeLoadCancellation = default, bool reuseMenu = false)
        {
            if (_active != null || _publishing != 0)
                return Busy();

            if (beforeLoadCancellation.IsCancellationRequested)
                return UniTask.FromResult(new SceneTransitionResult(SceneTransitionStatus.Cancelled));

            var transition = new Transition(destination);
            _active = transition;
            RunAsync(transition, beforeLoadCancellation, reuseMenu).Forget();
            return transition.Completion.Task;
        }

        private async UniTask RunAsync(Transition transition, CancellationToken beforeLoadCancellation, bool reuseMenu)
        {
            var retryDestination = transition.Destination;
            bool loadRoad = transition.Destination == Destination.Road;
            var cancellation = loadRoad ? transition.Cancellation.Token : beforeLoadCancellation;
            var result = new SceneTransitionResult(SceneTransitionStatus.Ready);
            string failureReason = InitializationFailure;
            bool requiresRestart = false;
            try
            {
                if (loadRoad)
                    Publish(new SceneTransitionSnapshot(transition.Id, SceneTransitionPhase.LoadingRoad, canCancel: true));
                else if (!_boot.IsReady)
                    Publish(new SceneTransitionSnapshot(transition.Id, SceneTransitionPhase.LoadingBoot));

                await _boot.EnsureReadyAsync().AttachExternalCancellation(cancellation);
                cancellation.ThrowIfCancellationRequested();

                if (loadRoad)
                {
                    failureReason = ChapterFailure;
                    var chapters = _chapters.CreateSnapshot();
                    failureReason = CombatFailure;
                    var spec = new RunSpec(transition.Id, chapters, _combat.CreateSnapshot());
                    cancellation.ThrowIfCancellationRequested();

                    failureReason = RoadFailure;
                    var scene = await _transport.LoadSingleAsync(RoadSceneKey);
                    cancellation.ThrowIfCancellationRequested();
                    var container = await GetSceneContainerAsync(scene, cancellation);
                    var entry = container.Resolve<IRoadRunEntry>();
                    cancellation.ThrowIfCancellationRequested();

                    failureReason = FighterFailure;
                    await entry.PrepareAsync(spec, cancellation).AttachExternalCancellation(cancellation);
                    cancellation.ThrowIfCancellationRequested();
                    RequireActiveScene(scene);

                    // TryActivate can synchronously publish readiness through Core.
                    transition.IsCommitting = true;
                    if (!entry.TryActivate(spec.AttemptId))
                        throw new InvalidOperationException($"Road rejected the prepared attempt {spec.AttemptId}.");
                }
                else
                {
                    // Boot owns the request only until the project starts opening the menu.
                    cancellation = default;
                    failureReason = MenuFailure;
                    await OpenMenuAsync(transition.Id, reuseMenu);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                result = new SceneTransitionResult(SceneTransitionStatus.Cancelled);
            }
            catch (Exception exception)
            {
                transition.IsCommitting = true;
                result = Failure(exception, failureReason, out requiresRestart);
            }

            if (transition.IsCancelling)
            {
                // A token callback can resume the wait inline inside CancelAsync.
                await UniTask.Yield();
                retryDestination = Destination.Menu;
                try
                {
                    failureReason = InitializationFailure;
                    await _boot.EnsureReadyAsync();
                    failureReason = MenuFailure;
                    await OpenMenuAsync(transition.Id, reuseMenu: true);
                    result = new SceneTransitionResult(SceneTransitionStatus.Cancelled);
                }
                catch (Exception exception)
                {
                    result = Failure(exception, failureReason, out requiresRestart);
                }
            }

            Complete(transition, result, retryDestination, requiresRestart);
        }

        private async UniTask OpenMenuAsync(Guid transitionId, bool reuseMenu)
        {
            if (reuseMenu && _menu.IsValid() && _menu.isLoaded && _menu == SceneManager.GetActiveScene())
                return;

            if (Current.Phase != SceneTransitionPhase.LoadingMenu)
                Publish(new SceneTransitionSnapshot(transitionId, SceneTransitionPhase.LoadingMenu));

            var scene = await _transport.LoadSingleAsync(MenuSceneKey);
            await GetSceneContainerAsync(scene);
            _menu = scene;
        }

        private async UniTask<DiContainer> GetSceneContainerAsync(Scene scene, CancellationToken cancellation = default)
        {
            RequireActiveScene(scene);
            var context = _contexts.TryGetSceneContextForScene(scene);
            if (context == null)
            {
                // The Single operation can finish before SceneKernel registers the context in Start.
                await UniTask.NextFrame(PlayerLoopTiming.LastPostLateUpdate, cancellation);
                RequireActiveScene(scene);
                context = _contexts.TryGetSceneContextForScene(scene);
            }

            if (context == null)
                throw new InvalidOperationException($"Scene '{scene.name}' has no registered SceneContext.");

            return context.Container;
        }

        private static void RequireActiveScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || scene != SceneManager.GetActiveScene())
                throw new InvalidOperationException($"Loaded scene '{scene.name}' is no longer the active scene.");
        }

        private void Complete(Transition transition, SceneTransitionResult result, Destination retryDestination,
            bool requiresRestart)
        {
            if (result.Status == SceneTransitionStatus.Failed)
            {
                _retryDestination = retryDestination;
                Publish(new SceneTransitionSnapshot(transition.Id, SceneTransitionPhase.Failed,
                    result.Reason, canGoBackToMenu: !requiresRestart && retryDestination == Destination.Road,
                    canRetry: !requiresRestart));
            }
            else
            {
                Publish(new SceneTransitionSnapshot(transition.Id, SceneTransitionPhase.Idle));
            }

            transition.Cancellation.Dispose();
            _active = null;
            transition.Completion.TrySetResult(result);
        }

        private SceneTransitionResult Failure(Exception exception, string reason, out bool requiresRestart)
        {
            bool initializationFailed = reason == InitializationFailure;
            requiresRestart = initializationFailed && _boot.RequiresRestart(exception);
            if (!initializationFailed || !ReferenceEquals(_lastInitializationFailure, exception))
            {
                if (initializationFailed)
                    _lastInitializationFailure = exception;

                Debug.LogException(exception);
            }

            return new SceneTransitionResult(SceneTransitionStatus.Failed, requiresRestart ? RestartRequired : reason);
        }

        private void Publish(SceneTransitionSnapshot snapshot)
        {
            Current = snapshot;
            var subscribers = Changed?.GetInvocationList();
            if (subscribers == null)
                return;

            _publishing++;
            try
            {
                foreach (Action<SceneTransitionSnapshot> subscriber in subscribers)
                {
                    try
                    {
                        subscriber(snapshot);
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception);
                    }
                }
            }
            finally
            {
                _publishing--;
            }
        }

        private static UniTask<SceneTransitionResult> Busy()
            => UniTask.FromResult(new SceneTransitionResult(SceneTransitionStatus.Busy));
    }

    public interface ISceneTransport
    {
        UniTask<Scene> LoadSingleAsync(string sceneKey);
    }

    public sealed class AddressableSceneTransport : ISceneTransport
    {
        public async UniTask<Scene> LoadSingleAsync(string sceneKey)
        {
            var handle = Addressables.LoadSceneAsync(sceneKey, LoadSceneMode.Single,
                SceneReleaseMode.ReleaseSceneWhenSceneUnloaded);
            bool sceneOwnsHandle = false;
            try
            {
                if (!handle.IsDone)
                    await UniTask.WaitUntil(() => handle.IsDone);

                if (handle.Status != AsyncOperationStatus.Succeeded)
                    throw handle.OperationException ?? new InvalidOperationException($"Scene '{sceneKey}' failed to load.");

                sceneOwnsHandle = true;
                return handle.Result.Scene;
            }
            finally
            {
                if (!sceneOwnsHandle && handle.IsValid())
                    Addressables.Release(handle);
            }
        }
    }
}
