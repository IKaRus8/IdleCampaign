using Data.Enums;
using GameInfoModels.Interfaces;
using Models;
using UnityEngine;

namespace GameLogic.StateEnemy
{
    public class SquadEnemyChaseState : SquadEnemyBaseState
    {
        private const float Velocity = 10f;
        private readonly IEnemySquadsProvider _enemySquadsProvider;

        public SquadEnemyChaseState(IEnemySquadsProvider enemySquadsProvider) : base(GameState.Chase)
        {
            _enemySquadsProvider = enemySquadsProvider;
        }

        public override void RunState()
        {
            var squads = _enemySquadsProvider.EnemySquads;
            if (squads.Count == 0)
                return;

            foreach (var enemy in squads[0].Enemies)
            {
                if (!enemy.IsDead && enemy.EnemyObject != null)
                    enemy.Agent.Move(Vector3.back * (Velocity * Time.fixedDeltaTime));
            }
        }
    }
}
