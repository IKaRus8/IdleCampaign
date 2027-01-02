using System.Collections.Generic;
using System.Linq;
using Data.Enums;
using GameLogic.Interfaces;
using Models.Interfaces;
using UnityEngine;

namespace GameInfoModels
{
    public class SquadUnitsProvider : ISquadUnitsProvider
    {
        private readonly List<IUnit> _units = new();

        public IReadOnlyList<IUnit> Units { get; }

        public SquadUnitsProvider() => Units = _units.AsReadOnly();

        public IUnit NearestUnitToEnemyZAxis => _units.Where(unit => !unit.IsDead && unit.UnitObject != null)
            .OrderByDescending(unit => unit.UnitPosition.z).FirstOrDefault();

        public bool TryAddUnit(IUnit unit)
        {
            if (unit == null || unit.IsDead || unit.UnitObject == null || _units.Contains(unit))
                return false;

            _units.Add(unit);
            return true;
        }

        public void RemoveDeadUnits()
        {
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                if (!unit.IsDead)
                    continue;

                _units.RemoveAt(i);
                unit.ReleaseDefeatedView();
            }
        }

        public void ResetUnitsPosition()
        {
            foreach (var unit in _units)
            {
                if (unit.IsDead || unit.UnitObject == null)
                    continue;

                unit.UnitObject.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                unit.Agent.isStopped = true;
                unit.UnitState = GameState.Idle;
            }
        }
    }
}
