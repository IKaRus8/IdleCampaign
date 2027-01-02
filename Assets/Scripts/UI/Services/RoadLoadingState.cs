using System;
using System.Threading;
using Core.Events.Interfaces;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using UnityEngine;

namespace UI.Services
{
    public enum RoadLoadingStatus
    {
        Loading,
        Ready,
        Failed,
        Canceled
    }

    public readonly struct RoadLoadingChanged
    {
        public RoadLoadingState State { get; }

        internal RoadLoadingChanged(RoadLoadingState state) => State = state;
    }

    public sealed class RoadLoadingState : IRoadRunEntry, IDisposable
    {
        private readonly IRoadRunEntry _run;
        private readonly IEventBus _events;
        private readonly UniTaskCompletionSource _completion = new();
        private bool _started;
        private bool _disposed;

        public RoadLoadingState(IRoadRunEntry run, IEventBus events)
        {
            _run = run;
            _events = events;
        }

        public RoadLoadingStatus Status { get; private set; } = RoadLoadingStatus.Loading;
        internal UniTask Completion => _completion.Task;

        public async UniTask PrepareAsync(RunSpec spec, CancellationToken token)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(RoadLoadingState));
            if (_started)
                throw new InvalidOperationException("The road already started preparation.");

            _started = true;
            try
            {
                await _run.PrepareAsync(spec, token);
            }
            catch (OperationCanceledException)
            {
                await UniTask.SwitchToMainThread();
                Complete(RoadLoadingStatus.Canceled);
                throw;
            }
            catch (Exception)
            {
                await UniTask.SwitchToMainThread();
                Complete(RoadLoadingStatus.Failed);
                throw;
            }
        }

        public bool TryActivate(Guid attemptId)
        {
            if (_disposed || !_run.TryActivate(attemptId))
                return false;

            Complete(RoadLoadingStatus.Ready);
            return true;
        }

        private void Complete(RoadLoadingStatus status)
        {
            if (_disposed)
                return;

            // Reopening synchronously during publication must read the committed outcome.
            Status = status;
            try
            {
                _events.Publish(new RoadLoadingChanged(this));
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                _completion.TrySetResult();
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            if (Status == RoadLoadingStatus.Loading)
                Status = RoadLoadingStatus.Canceled;

            _completion.TrySetResult();
        }
    }
}
