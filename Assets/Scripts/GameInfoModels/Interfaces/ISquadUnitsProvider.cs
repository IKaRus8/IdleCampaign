using System.Collections.Generic;
using Models.Interfaces;

namespace GameLogic.Interfaces
{
    public interface ISquadUnitsProvider
    {
        IReadOnlyList<IUnit> Units { get; }
        IUnit NearestUnitToEnemyZAxis { get; }
        bool TryAddUnit(IUnit unit);
        void RemoveDeadUnits();
        void ResetUnitsPosition();
    }
}
