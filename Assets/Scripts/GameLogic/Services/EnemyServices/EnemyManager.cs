using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using Models.Interfaces;
using UniRx;
using UnityEngine;

namespace GameLogic.Services
{
    public class EnemyManager : IDisposable
    {
        private const string EnemyKey = "DogPolyart";

        private readonly ISegmentContainer _segmentContainer;
        private readonly SingleAssignmentDisposable _segmentSubscription = new();
        private readonly IEnemySpawner _enemySpawner;
        private readonly IEnemySquadsProvider _enemySquadsProvider;
        private readonly CancellationTokenSource _sceneEnd = new();
        private readonly CancellationToken _sceneToken;
        private bool _spawning;

        public EnemyManager(ISegmentContainer segmentContainer, IEnemySpawner enemySpawner,
            IEnemySquadsProvider enemySquadsProvider)
        {
            _segmentContainer = segmentContainer;
            _enemySquadsProvider = enemySquadsProvider;
            _enemySpawner = enemySpawner;
            _sceneToken = _sceneEnd.Token;
        }

        public void StartSpawning()
        {
            if (_spawning || _sceneToken.IsCancellationRequested)
                return;

            _spawning = true;
            _segmentSubscription.Disposable = _segmentContainer.EdgeSegmentPos.Subscribe(OnSegmentMoved);
        }

        private void OnSegmentMoved(float edgeSegmentPos)
        {
            if (edgeSegmentPos != 0 && !_sceneToken.IsCancellationRequested)
                SpawnEnemyAsync(edgeSegmentPos).Forget();
        }

        private async UniTask SpawnEnemyAsync(float edgeSegmentPos)
        {
            IEnemy enemy = null;
            var registered = false;
            try
            {
                enemy = await _enemySpawner.Spawn(new Vector3(0, 0, edgeSegmentPos), EnemyKey, _sceneToken);
                if (enemy == null)
                    return;

                _sceneToken.ThrowIfCancellationRequested();
                registered = _enemySquadsProvider.TryAddSquad(enemy);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                if (!registered && enemy?.EnemyObject != null)
                    UnityEngine.Object.Destroy(enemy.EnemyObject);
            }
        }

        public void Dispose()
        {
            if (_sceneToken.IsCancellationRequested)
                return;

            _segmentSubscription.Dispose();
            _sceneEnd.Cancel();
            _sceneEnd.Dispose();
        }
    }
}
