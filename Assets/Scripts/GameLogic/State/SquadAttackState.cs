using Combat;
using Data.Enums;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using Models;

namespace GameLogic.State
{
    public class SquadAttackState : SquadUnitBaseState
    {
        private readonly ISquadUnitsProvider _squadUnitsProvider;
        private readonly IEnemySquadsProvider _enemySquadsProvider;
        private readonly UnitStateManager _unitStateManager;
        private readonly DeathNotifications _deaths = new();

        public SquadAttackState(IEnemySquadsProvider enemySquadsProvider, ISquadUnitsProvider squadUnitsProvider,
            float unitAttackRadius, float chaseRadius) : base(GameState.Attack)
        {
            _squadUnitsProvider = squadUnitsProvider;
            _enemySquadsProvider = enemySquadsProvider;
            _unitStateManager = new UnitStateManager(enemySquadsProvider, unitAttackRadius, chaseRadius, _deaths);
        }

        public override void RunCurrentState()
        {
            try
            {
                foreach (var unit in _squadUnitsProvider.Units)
                    _unitStateManager.UnitState(unit);
            }
            finally
            {
                try
                {
                    _deaths.Publish();
                }
                finally
                {
                    _enemySquadsProvider.RemoveDeadEnemies();
                }
            }
        }
    }
}
