using Data.Enums;
using UnityEngine;
using UnityEngine.AI;

namespace Models.Interfaces
{
    public interface IUnit : ICombatant
    {
        IEnemy TargetToPursue { get; set; }
        GameState UnitState { get; set; }
        GameObject UnitObject { get; }
        NavMeshAgent Agent { get; }
        Vector3 UnitPosition { get; }
    }
}
