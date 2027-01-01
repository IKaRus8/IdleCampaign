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
        public List<IUnit> Units { get; set; } = new();
        public IUnit NearestUnitToEnemyZAxis => Units.Where(unit => !unit.IsDead)
            .OrderByDescending(unit => unit.UnitPosition.z).FirstOrDefault();

        public bool TryAddUnit(IUnit unit)
        {
            if (unit == null || unit.IsDead || unit.UnitObject == null || Units.Contains(unit))
                return false;

            Units.Add(unit);
            return true;
        }

        public void RemoveDeadUnits()
        {
            Units.RemoveAll(unit => unit.IsDead);
        }

        public void ResetUnitsPosition()
        {
            foreach (var unit in Units)
            {
                unit.UnitObject.transform.localPosition = Vector3.zero;
                unit.UnitObject.transform.localRotation = Quaternion.identity;
                unit.Agent.isStopped = true;
                unit.UnitState = GameState.Idle;
            }
        }
    }
}
