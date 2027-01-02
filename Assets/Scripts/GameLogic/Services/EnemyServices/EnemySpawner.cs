using System.Threading;
using Cysharp.Threading.Tasks;
using GameLogic.Interfaces;
using Models.Interfaces;
using UnityEngine;

namespace GameLogic.Services
{
    public class EnemySpawner : IEnemySpawner
    {
        private const float Chance = 80f;

        private readonly RandomGeneration _randomGeneration;
        private readonly IEnemyFactory _enemyFactory;

        public EnemySpawner(RandomGeneration randomGeneration, IEnemyFactory enemyFactory)
        {
            _randomGeneration = randomGeneration;
            _enemyFactory = enemyFactory;
        }

        public UniTask<IEnemy> Spawn(Vector3 enemyPosition, string enemyKey, CancellationToken cancellationToken)
        {
            if (!_randomGeneration.IsRandomEventSuccessful(Chance))
                return UniTask.FromResult<IEnemy>(null);

            return _enemyFactory.CreateEnemy(enemyPosition, enemyKey, cancellationToken);
        }
    }
}
