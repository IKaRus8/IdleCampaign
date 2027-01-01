using System.Collections.Generic;
using System.Linq;
using GameInfoModels.Interfaces;
using Models.Interfaces;

namespace GameInfoModels
{
    public class EnemySquadsProvider : IEnemySquadsProvider
    {
        public List<IEnemyProvider> EnemySquads { get; set; } = new();

        public bool TryAddSquad(IEnemy enemy)
        {
            if (enemy == null || enemy.IsDead || enemy.EnemyObject == null
                || EnemySquads.Any(squad => squad.Enemies.Contains(enemy)))
                return false;

            var squad = new EnemyProvider();
            squad.Enemies.Add(enemy);
            EnemySquads.Add(squad);
            return true;
        }

        public void RemoveSquadEnemy(IEnemyProvider enemyProvider)
        {
            EnemySquads.Remove(enemyProvider);
        }
    }
}
