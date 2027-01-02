using System.Collections.Generic;
using System.Linq;
using GameInfoModels.Interfaces;
using Models.Interfaces;

namespace GameInfoModels
{
    public class EnemySquadsProvider : IEnemySquadsProvider
    {
        private readonly List<IEnemyProvider> _squads = new();

        public IReadOnlyList<IEnemyProvider> EnemySquads { get; }

        public EnemySquadsProvider() => EnemySquads = _squads.AsReadOnly();

        public bool TryAddSquad(IEnemy enemy)
        {
            if (enemy == null || enemy.IsDead || enemy.EnemyObject == null
                || _squads.Any(squad => squad.Enemies.Contains(enemy)))
                return false;

            _squads.Add(new EnemyProvider(enemy));
            return true;
        }

        public void RemoveDeadEnemies()
        {
            for (int i = _squads.Count - 1; i >= 0; i--)
            {
                var squad = _squads[i];
                squad.RemoveDeadEnemies();
                if (squad.Enemies.Count == 0)
                    _squads.RemoveAt(i);
            }
        }
    }
}
