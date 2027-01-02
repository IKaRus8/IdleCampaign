using Combat;
using Data.Enums;
using GameInfoModels.Interfaces;
using Models;
using Models.Interfaces;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace GameLogic.State
{
	public class UnitStateManager
	{
		private readonly IEnemySquadsProvider _enemySquadsProvider;

		private readonly float _attackRadius;
		private readonly float _chaseRadius;

		private Dictionary<GameState, UnitBaseState> _allStates;

		public UnitStateManager(IEnemySquadsProvider enemySquadsProvider, float unitAttackRadius, float chaseRadius, DeathNotifications deaths)
		{
			_enemySquadsProvider = enemySquadsProvider;
			_chaseRadius = chaseRadius;
			_attackRadius = unitAttackRadius;

			_allStates = new Dictionary<GameState, UnitBaseState>
			{
				{GameState.Idle, new UnitIdleState()},
				{GameState.Walk, new UnitWalkState()},
				{GameState.Chase, new UnitChaseState()},
				{GameState.Attack, new UnitAttackState(deaths)}
			};
		}
		public void UnitState(IUnit unit)
		{
			if (unit.IsDead || unit.UnitObject == null)
				return;

			switch (unit.UnitState)
			{
				case GameState.Idle:
					CheckEnemyForIdleState(unit);
					break;
				case GameState.Walk:
					CheckEnemyForWalkState(unit);
					break;
				case GameState.Chase:
					CheckEnemyForChaseState(unit);
					break;
				case GameState.Attack:
					CheckEnemyForAttackState(unit);
					break;
				default:
					break;
			}
			RunCurrentStateUnit(unit);
		}
		private void RunCurrentStateUnit(IUnit unit)
		{
			_allStates[unit.UnitState].RunCurrentState(unit);
		}

		private void CheckEnemyForIdleState(IUnit unit)
		{
			unit.UnitState = GameState.Walk;
		}
		private void CheckEnemyForWalkState(IUnit unit)
		{
			var unitNavMesh = unit.Agent;
			var nearestEnemy = FindNearestEnemy(unitNavMesh);
			if (nearestEnemy == null || nearestEnemy.EnemyPosition == Vector3.zero)
			{
				return;
			}
			unit.UnitState = GameState.Chase;
			unit.TargetToPursue = nearestEnemy;

		}
		private void CheckEnemyForChaseState(IUnit unit)
		{
			var unitNavMesh = unit.Agent;
			if (unit.TargetToPursue != null)
			{
				if (Vector3.Distance(unit.UnitPosition, unit.TargetToPursue.EnemyPosition) < _attackRadius)
				{
					unit.UnitState = GameState.Attack;
					unit.Agent.isStopped = true;
					return;
				}
				return;
			}
			unitNavMesh.isStopped = true;
			unit.UnitState = GameState.Walk;
		}
		private void CheckEnemyForAttackState(IUnit unit)
		{
			if (unit.TargetToPursue != null)
			{
				if (Vector3.Distance(unit.TargetToPursue.EnemyPosition, unit.UnitPosition) > _attackRadius)
				{
					unit.UnitState = GameState.Chase;
				}
				return;
			}
			unit.UnitState = GameState.Idle;

		}

		private IEnemy FindNearestEnemy(NavMeshAgent unit)
		{
			IEnemy nearestEnemy = null;
			float nearestDistance = Mathf.Infinity;
			var unitPos = unit.transform.position;

			var squads = _enemySquadsProvider.EnemySquads;
			if (squads.Count == 0)
				return null;

			foreach (IEnemy enemy in squads[0].Enemies)
			{
				if (enemy.IsDead || enemy.EnemyObject == null)
				{
					continue;
				}
				var enemyPos = enemy.EnemyPosition;
				float distanceToEnemy = Vector3.Distance(unitPos, enemyPos);
				if (distanceToEnemy > _chaseRadius)
				{
					continue;
				}
				if (distanceToEnemy < nearestDistance)
				{
					nearestDistance = distanceToEnemy;
					nearestEnemy = enemy;
				}
			}
			return nearestEnemy;
		}

	}
}
