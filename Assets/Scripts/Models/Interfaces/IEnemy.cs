using Data.Enums;
using UnityEngine;
using UnityEngine.AI;

namespace Models.Interfaces
{
    public interface IEnemy : ICombatant
    {
        IUnit TargetToPursue { get; set; }
        GameState EnemyState { get; set; }
        GameObject EnemyObject { get; }
        NavMeshAgent Agent { get; }
        Rigidbody Rigidbody { get; }
        Vector3 EnemyPosition { get; }
    }
}
