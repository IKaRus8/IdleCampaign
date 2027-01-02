using Combat;
using Data.Enums;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using Models;

namespace GameLogic.StateEnemy
{
    public class SquadEnemyAttackState : SquadEnemyBaseState
    {
        private readonly IEnemySquadsProvider _enemySquadsProvider;
        private readonly ISquadUnitsProvider _squadUnitsProvider;
        private readonly EnemyStateManager _enemyStateManager;
        private readonly DeathNotifications _deaths = new();

        public SquadEnemyAttackState(IEnemySquadsProvider enemySquadsProvider, ISquadUnitsProvider squadUnitsProvider,
            float attackRadius, float chaseRadius) : base(GameState.Attack)
        {
            _enemySquadsProvider = enemySquadsProvider;
            _squadUnitsProvider = squadUnitsProvider;
            _enemyStateManager = new EnemyStateManager(squadUnitsProvider, attackRadius, chaseRadius, _deaths);
        }

        public override void EnterState()
        {
            var squads = _enemySquadsProvider.EnemySquads;
            if (squads.Count == 0)
                return;

            foreach (var enemy in squads[0].Enemies)
            {
                if (!enemy.IsDead && enemy.EnemyObject != null)
                    enemy.Agent.ResetPath();
            }
        }

        public override void RunState()
        {
            var squads = _enemySquadsProvider.EnemySquads;
            if (squads.Count == 0)
                return;

            try
            {
                foreach (var enemy in squads[0].Enemies)
                    _enemyStateManager.EnemyState(enemy);
            }
            finally
            {
                try
                {
                    _deaths.Publish();
                }
                finally
                {
                    _squadUnitsProvider.RemoveDeadUnits();
                }
            }
        }
    }
}
