using System.Collections.Generic;
using Models.Interfaces;

namespace GameInfoModels.Interfaces
{
    public interface IEnemySquadsProvider
    {
        List<IEnemyProvider> EnemySquads { get; set; }
        bool TryAddSquad(IEnemy enemy);
        void RemoveSquadEnemy(IEnemyProvider enemyProvider);
    }
}
