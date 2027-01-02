using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models.Interfaces;
using Zenject;

namespace GameLogic.Services
{
    public sealed class RunSession : IRoadRunEntry, IDisposable
    {
        private readonly SceneLoader _loader;
        private readonly LazyInject<EnemyManager> _enemies;
        private readonly CancellationTokenSource _sceneEnd = new();

        private RunSpec _spec;
        private CancellationToken _attemptToken;
        private IUnit _preparedPlayer;
        private bool _disposed;

        public RunSession(SceneLoader loader, LazyInject<EnemyManager> enemies)
        {
            _loader = loader;
            _enemies = enemies;
        }

        public bool IsActive { get; private set; }

        public async UniTask PrepareAsync(RunSpec spec, CancellationToken token)
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(RunSession));
            if (_spec != null)
                throw new InvalidOperationException("The road already accepted a run.");

            _spec = spec ?? throw new ArgumentNullException(nameof(spec));
            _attemptToken = token;
            using var preparation = CancellationTokenSource.CreateLinkedTokenSource(token, _sceneEnd.Token);
            _preparedPlayer = await _loader.LoadPlayerAsync(spec, preparation.Token);
        }

        public bool TryActivate(Guid attemptId)
        {
            if (_disposed || IsActive || _spec?.AttemptId != attemptId || _attemptToken.IsCancellationRequested)
                return false;

            if (_preparedPlayer == null || _preparedPlayer.IsDead || _preparedPlayer.UnitObject == null ||
                !_preparedPlayer.UnitObject.activeInHierarchy)
                return false;

            var agent = _preparedPlayer.Agent;
            if (agent == null || !agent.isOnNavMesh)
                return false;

            var enemies = _enemies.Value;
            IsActive = true;
            enemies.StartSpawning();
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            IsActive = false;
            _sceneEnd.Cancel();
            _sceneEnd.Dispose();
        }
    }
}
