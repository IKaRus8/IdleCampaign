using System.Collections.Generic;
using Data.Enums;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using Models;
using UnityEngine;

namespace GameLogic.StateEnemy
{
    public class SquadEnemyStateManager : ISquadEnemyStateManager
    {
        private readonly IEnemySquadsProvider _enemySquadsProvider;
        private readonly ISquadUnitsProvider _squadUnitsProvider;
        private readonly IEnemyOptions _enemyOptions;
        private Dictionary<GameState, SquadEnemyBaseState> _allStates;
        private SquadEnemyBaseState _currentState;

        public SquadEnemyStateManager(IEnemyOptions enemyOptions, IEnemySquadsProvider enemySquadsProvider,
            ISquadUnitsProvider squadUnitsProvider)
        {
            _enemyOptions = enemyOptions;
            _enemySquadsProvider = enemySquadsProvider;
            _squadUnitsProvider = squadUnitsProvider;
        }

        public void RunState()
        {
            InitializeStates();
            _enemySquadsProvider.RemoveDeadEnemies();
            CheckUnit();
            _currentState.RunState();
        }

        private void InitializeStates()
        {
            if (_allStates != null)
                return;

            _allStates = new Dictionary<GameState, SquadEnemyBaseState>
            {
                { GameState.Idle, new SquadEnemyIdleState() },
                { GameState.Chase, new SquadEnemyChaseState(_enemySquadsProvider) },
                { GameState.Attack, new SquadEnemyAttackState(_enemySquadsProvider, _squadUnitsProvider,
                    _enemyOptions.EnemyAttackRadius, _enemyOptions.EnemySquadAttackRadius) }
            };
            _currentState = _allStates[GameState.Idle];
        }

        private void CheckUnit()
        {
            var squads = _enemySquadsProvider.EnemySquads;
            var nearestEnemy = squads.Count > 0 ? squads[0].NearestEnemyToUnitZAxis : null;
            var nearestUnit = _squadUnitsProvider.NearestUnitToEnemyZAxis;
            if (nearestEnemy == null || nearestUnit == null)
            {
                SwitchState(GameState.Idle);
                return;
            }

            float distance = Vector3.Distance(nearestUnit.UnitPosition, nearestEnemy.EnemyPosition);
            switch (_currentState.GameState)
            {
                case GameState.Idle:
                    if (distance <= _enemyOptions.EnemySquadChaseRadius)
                        SwitchState(GameState.Chase);
                    break;
                case GameState.Chase:
                    if (distance < _enemyOptions.EnemySquadAttackRadius)
                        SwitchState(GameState.Attack);
                    else if (distance >= _enemyOptions.EnemySquadChaseRadius)
                        SwitchState(GameState.Idle);
                    break;
                case GameState.Attack:
                    if (distance >= _enemyOptions.EnemySquadAttackRadius)
                        SwitchState(distance < _enemyOptions.EnemySquadChaseRadius ? GameState.Chase : GameState.Idle);
                    break;
            }
        }

        private void SwitchState(GameState state)
        {
            if (_currentState.GameState == state)
                return;

            _currentState.ExitState();
            _currentState = _allStates[state];
            _currentState.EnterState();
        }
    }
}
