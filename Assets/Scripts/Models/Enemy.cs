using Combat;
using Data.Enums;
using Models.Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace Models
{
    public class Enemy : IEnemy
    {
        private readonly FighterPresentation _view;
        private IUnit _targetToPursue;

        public Fighter Fighter { get; }
        public GameState EnemyState { get; set; } = GameState.Idle;
        public GameObject EnemyObject => _view.Instance;
        public bool IsAttacking { get; set; }
        public bool IsDead => Fighter.IsDead;
        public float CurrentHealth => Fighter.CurrentHealth;
        public float MaxHealth => Fighter.Stats.MaxHealth;
        public float Damage => Fighter.Damage;
        public float TimeBetweenAttack => Fighter.Stats.AttackInterval;
        public NavMeshAgent Agent { get; }
        public Rigidbody Rigidbody { get; }
        public Vector3 EnemyPosition => EnemyObject != null ? EnemyObject.transform.position : Vector3.zero;

        public IUnit TargetToPursue
        {
            get
            {
                if (IsDead || _targetToPursue?.IsDead == true || _targetToPursue?.UnitObject == null)
                    _targetToPursue = null;

                return _targetToPursue;
            }
            set => _targetToPursue = value;
        }

        public Enemy(GameObject enemyObject, FighterStats stats)
        {
            Fighter = new Fighter(stats);
            _view = new FighterPresentation(enemyObject);
            Agent = enemyObject.GetComponent<NavMeshAgent>();
            Rigidbody = enemyObject.GetComponent<Rigidbody>();
        }

        void ICombatant.ReleaseDefeatedView()
        {
            if (IsDead)
                _view.Release();
        }
    }
}
