using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace UI.Interfaces
{
    public interface ISceneLoadService
    {
        SceneTransitionSnapshot Current { get; }
        event Action<SceneTransitionSnapshot> Changed;

        UniTask<SceneTransitionResult> LoadLevelSceneAsync();
        UniTask<SceneTransitionResult> LoadMenuSceneAsync(CancellationToken beforeLoadCancellation = default);
        UniTask<SceneTransitionResult> RetryAsync(Guid transitionId);
        UniTask<SceneTransitionResult> BackToMenuAsync(Guid transitionId);
        UniTask<SceneTransitionResult> CancelAsync(Guid transitionId);
    }

    public enum SceneTransitionPhase
    {
        Idle,
        LoadingBoot,
        LoadingMenu,
        LoadingRoad,
        Failed
    }

    public enum SceneTransitionStatus
    {
        Busy,
        Ready,
        Failed,
        Cancelled
    }

    public readonly struct SceneTransitionResult
    {
        public SceneTransitionStatus Status { get; }
        public string Reason { get; }

        public SceneTransitionResult(SceneTransitionStatus status, string reason = null)
        {
            Status = status;
            Reason = reason;
        }
    }

    public sealed class SceneTransitionSnapshot
    {
        public Guid TransitionId { get; }
        public SceneTransitionPhase Phase { get; }
        public string Reason { get; }
        public bool CanRetry { get; }
        public bool CanGoBackToMenu { get; }
        public bool CanCancel { get; }

        public SceneTransitionSnapshot(Guid transitionId, SceneTransitionPhase phase,
            string reason = null, bool canGoBackToMenu = false, bool canCancel = false, bool canRetry = false)
        {
            TransitionId = transitionId;
            Phase = phase;
            Reason = reason;
            CanGoBackToMenu = canGoBackToMenu;
            CanCancel = canCancel;
            CanRetry = phase == SceneTransitionPhase.Failed && canRetry;
        }
    }
}
