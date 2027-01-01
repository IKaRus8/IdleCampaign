using System;
using System.Threading;
using Core.Events.Interfaces;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using UnityEngine;
using Zenject;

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

    public sealed class RoadLoadingState : IInitializable, IDisposable
    {
        private readonly IAsyncInitialization _initialization;
        private readonly IEventBus _events;
        private readonly CancellationTokenSource _observationEnd = new();
        private readonly UniTaskCompletionSource _completion = new();
        private bool _started;
        private bool _disposed;

        public RoadLoadingState(IAsyncInitialization initialization, IEventBus events)
        {
            _initialization = initialization;
            _events = events;
        }

        public RoadLoadingStatus Status { get; private set; } = RoadLoadingStatus.Loading;
        internal UniTask Completion => _completion.Task;

        public void Initialize()
        {
            if (_started || _disposed)
                return;

            _started = true;
            ObserveInitializationAsync(_observationEnd.Token).Forget();
        }

        private async UniTask ObserveInitializationAsync(CancellationToken sceneToken)
        {
            RoadLoadingStatus status;
            Exception failure = null;
            try
            {
                await _initialization.Initialization.Task.AttachExternalCancellation(sceneToken);
                status = RoadLoadingStatus.Ready;
            }
            catch (OperationCanceledException) when (sceneToken.IsCancellationRequested)
            {
                return;
            }
            catch (OperationCanceledException)
            {
                status = RoadLoadingStatus.Canceled;
            }
            catch (Exception exception)
            {
                status = RoadLoadingStatus.Failed;
                failure = exception;
            }

            await UniTask.SwitchToMainThread();
            if (_disposed)
                return;

            // Reopening synchronously during publication must read the committed outcome.
            Status = status;
            try
            {
                if (failure != null)
                    Debug.LogException(failure);
                if (!_disposed)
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

            try
            {
                _observationEnd.Cancel();
            }
            finally
            {
                _observationEnd.Dispose();
                _completion.TrySetResult();
            }
        }
    }
}
