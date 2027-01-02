using System.Collections.Generic;
using System.Linq;
using GameInfoModels.Interfaces;
using Models.Interfaces;

namespace GameInfoModels
{
    internal sealed class EnemyProvider : IEnemyProvider
    {
        private readonly List<IEnemy> _enemies;

        public IReadOnlyList<IEnemy> Enemies { get; }

        public EnemyProvider(IEnemy enemy)
        {
            _enemies = new List<IEnemy> { enemy };
            Enemies = _enemies.AsReadOnly();
        }

        public IEnemy NearestEnemyToUnitZAxis => _enemies.Where(enemy => !enemy.IsDead && enemy.EnemyObject != null)
            .OrderBy(enemy => enemy.EnemyPosition.z).FirstOrDefault();

        public void RemoveDeadEnemies()
        {
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var enemy = _enemies[i];
                if (!enemy.IsDead)
                    continue;

                _enemies.RemoveAt(i);
                enemy.ReleaseDefeatedView();
            }
        }
    }
}
