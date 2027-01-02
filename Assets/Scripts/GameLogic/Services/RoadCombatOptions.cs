using GameInfoModels.Interfaces;
using UnityEngine;

namespace GameLogic.Services
{
    public sealed class RoadCombatOptions : IUnitOptions, IEnemyOptions
    {
        private readonly RunSession _run;

        public RoadCombatOptions(RunSession run, Rigidbody squadRigidbody)
        {
            _run = run;
            SquadRigidbody = squadRigidbody;
        }

        public Rigidbody SquadRigidbody { get; }
        public float SquadChaseRadius => _run.Combat.Player.ChaseRadius;
        public float SquadAttackRadius => _run.Combat.Player.SquadAttackRadius;
        public float UnitAttackRadius => _run.Combat.Player.AttackRadius;
        public float Velocity => 30f;

        public float EnemySquadChaseRadius => _run.Combat.Enemy.ChaseRadius;
        public float EnemySquadAttackRadius => _run.Combat.Enemy.SquadAttackRadius;
        public float EnemyAttackRadius => _run.Combat.Enemy.AttackRadius;
    }
}
