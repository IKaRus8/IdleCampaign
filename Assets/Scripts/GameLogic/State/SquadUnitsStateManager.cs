using System.Collections.Generic;
using Data.Enums;
using GameInfoModels.Interfaces;
using GameLogic.Interfaces;
using Models;
using UnityEngine;

namespace GameLogic.State
{
    public class SquadUnitsStateManager : ISquadUnitsStateManager
    {
        private readonly ISquadUnitsProvider _squadUnitsProvider;
        private readonly IEnemySquadsProvider _enemySquadsProvider;
        private readonly IUnitOptions _unitOptions;
        private Dictionary<GameState, SquadUnitBaseState> _allStates;
        private SquadUnitBaseState _currentState;

        public SquadUnitsStateManager(IUnitOptions unitOptions, IEnemySquadsProvider enemySquadsProvider,
            ISquadUnitsProvider squadUnitsProvider)
        {
            _enemySquadsProvider = enemySquadsProvider;
            _squadUnitsProvider = squadUnitsProvider;
            _unitOptions = unitOptions;
        }

        public void RunState()
        {
            InitializeStates();
            _squadUnitsProvider.RemoveDeadUnits();
            CheckEnemy();
            _currentState.RunCurrentState();
        }

        private void InitializeStates()
        {
            if (_allStates != null)
                return;

            var velocity = _unitOptions.Velocity;
            var rigidbody = _unitOptions.SquadRigidbody;
            _allStates = new Dictionary<GameState, SquadUnitBaseState>
            {
                { GameState.Idle, new SquadIdleState() },
                { GameState.Walk, new SquadWalkState(velocity, rigidbody) },
                { GameState.Chase, new SquadChaseState(velocity, rigidbody) },
                { GameState.Attack, new SquadAttackState(_enemySquadsProvider, _squadUnitsProvider,
                    _unitOptions.UnitAttackRadius, _unitOptions.SquadAttackRadius) }
            };
            _currentState = _allStates[GameState.Walk];
        }

        private void CheckEnemy()
        {
            var nearestUnit = _squadUnitsProvider.NearestUnitToEnemyZAxis;
            if (nearestUnit == null)
            {
                SwitchState(GameState.Idle);
                return;
            }

            var squads = _enemySquadsProvider.EnemySquads;
            var nearestEnemy = squads.Count > 0 ? squads[0].NearestEnemyToUnitZAxis : null;
            if (nearestEnemy == null)
            {
                SwitchState(GameState.Walk);
                return;
            }

            float distance = Vector3.Distance(nearestEnemy.EnemyPosition, nearestUnit.UnitPosition);
            switch (_currentState.GameState)
            {
                case GameState.Walk:
                    if (distance <= _unitOptions.SquadChaseRadius)
                        SwitchState(GameState.Chase);
                    break;
                case GameState.Chase:
                    if (distance < _unitOptions.SquadAttackRadius)
                        SwitchState(GameState.Attack);
                    else if (distance >= _unitOptions.SquadChaseRadius)
                        SwitchState(GameState.Walk);
                    break;
                case GameState.Attack:
                    if (distance >= _unitOptions.SquadAttackRadius)
                        SwitchState(GameState.Walk);
                    break;
            }
        }

        private void SwitchState(GameState state)
        {
            if (_currentState.GameState == state)
                return;

            _currentState = _allStates[state];
            switch (state)
            {
                case GameState.Walk:
                    _squadUnitsProvider.ResetUnitsPosition();
                    break;
                case GameState.Attack:
                    _unitOptions.SquadRigidbody.linearVelocity = Vector3.forward;
                    break;
            }
        }
    }
}
