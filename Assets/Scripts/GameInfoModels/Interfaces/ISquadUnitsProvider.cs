using System.Collections.Generic;
using Models.Interfaces;

namespace GameLogic.Interfaces
{
    public interface ISquadUnitsProvider
    {
        List<IUnit> Units { get; set; }
        IUnit NearestUnitToEnemyZAxis { get; }
        bool TryAddUnit(IUnit unit);
        void RemoveDeadUnits();
        void ResetUnitsPosition();
    }
}
