using System.Collections.Generic;
using Models.Interfaces;

namespace GameInfoModels.Interfaces
{
    public interface IEnemyProvider
    {
        IReadOnlyList<IEnemy> Enemies { get; }
        IEnemy NearestEnemyToUnitZAxis { get; }
        void RemoveDeadEnemies();
    }
}
