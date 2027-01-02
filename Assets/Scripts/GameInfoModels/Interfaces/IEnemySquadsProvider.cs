using System.Collections.Generic;
using Models.Interfaces;

namespace GameInfoModels.Interfaces
{
    public interface IEnemySquadsProvider
    {
        IReadOnlyList<IEnemyProvider> EnemySquads { get; }
        bool TryAddSquad(IEnemy enemy);
        void RemoveDeadEnemies();
    }
}
