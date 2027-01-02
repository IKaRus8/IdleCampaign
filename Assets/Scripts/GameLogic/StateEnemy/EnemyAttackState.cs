using System.Collections;
using Combat;
using Data.Enums;
using Models;
using Models.Interfaces;
using UniRx;
using UnityEngine;

namespace GameLogic.StateEnemy
{
    internal class EnemyAttackState : EnemyBaseState
    {
        private readonly DeathNotifications _deaths;

        public EnemyAttackState(DeathNotifications deaths) : base(GameState.Attack)
        {
            _deaths = deaths;
        }

        public override void RunState(IEnemy enemy)
        {
            if (enemy.IsDead || enemy.IsAttacking)
                return;

            var target = enemy.TargetToPursue;
            if (target == null || !enemy.Fighter.TryAttack(target.Fighter, out _, _deaths))
                return;

            enemy.IsAttacking = true;
            MainThreadDispatcher.StartCoroutine(CompleteCooldown(enemy));
        }

        private static IEnumerator CompleteCooldown(IEnemy enemy)
        {
            yield return new WaitForSeconds(enemy.TimeBetweenAttack);
            enemy.IsAttacking = false;
        }
    }
}
