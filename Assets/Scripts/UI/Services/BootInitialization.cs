using System;
using Core.Initialization;
using Core.Initialization.Interfaces;
using Cysharp.Threading.Tasks;

namespace UI.Services
{
    public sealed class BootInitialization
    {
        private readonly IInitializableAsync _requiredStep;
        private UniTaskCompletionSource _attempt;
        private bool _ready;

        public BootInitialization(IInitializableAsync requiredStep)
        {
            _requiredStep = requiredStep;
        }

        internal bool IsReady => _ready;

        internal bool RequiresRestart(Exception failure)
            => _requiredStep is AddressablesManager addressables && addressables.RetainsFailure(failure);

        public async UniTask EnsureReadyAsync()
        {
            await UniTask.SwitchToMainThread();
            if (_ready)
                return;

            var attempt = _attempt;
            if (attempt == null)
            {
                attempt = new UniTaskCompletionSource();
                _attempt = attempt;
                InitializeAttemptAsync(attempt).Forget();
            }

            await attempt.Task;
        }

        private async UniTask InitializeAttemptAsync(UniTaskCompletionSource attempt)
        {
            Exception failure = null;
            try
            {
                var step = new InitializationStep(_requiredStep, isRequired: true);
                await new ProjectInitializer(new[] { step }).InitializeAsync();
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            await UniTask.SwitchToMainThread();
            // Completing the attempt can immediately resume a waiter.
            _attempt = null;
            _ready = failure == null;
            if (_ready)
                attempt.TrySetResult();
            else
                attempt.TrySetException(failure);
        }
    }
}
