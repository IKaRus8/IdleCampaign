using Combat;
using Data.Enums;
using Models.Interfaces;
using UnityEngine;
using UnityEngine.AI;

namespace Models
{
    public class Unit : IUnit
    {
        private readonly FighterPresentation _view;
        private IEnemy _targetToPursue;

        public Fighter Fighter { get; }
        public GameState UnitState { get; set; } = GameState.Idle;
        public GameObject UnitObject => _view.Instance;
        public bool IsAttacking { get; set; }
        public bool IsDead => Fighter.IsDead;
        public float CurrentHealth => Fighter.CurrentHealth;
        public float MaxHealth => Fighter.Stats.MaxHealth;
        public float Damage => Fighter.Damage;
        public float TimeBetweenAttack => Fighter.Stats.AttackInterval;
        public NavMeshAgent Agent { get; }
        public Vector3 UnitPosition => UnitObject != null ? UnitObject.transform.position : Vector3.zero;

        public IEnemy TargetToPursue
        {
            get
            {
                if (IsDead || _targetToPursue?.IsDead == true || _targetToPursue?.EnemyObject == null)
                    _targetToPursue = null;

                return _targetToPursue;
            }
            set => _targetToPursue = value;
        }

        public Unit(GameObject unitObject, FighterStats stats)
        {
            Fighter = new Fighter(stats);
            _view = new FighterPresentation(unitObject);
            Agent = unitObject.GetComponent<NavMeshAgent>();
        }

        void ICombatant.ReleaseDefeatedView()
        {
            if (IsDead)
                _view.Release();
        }
    }
}
