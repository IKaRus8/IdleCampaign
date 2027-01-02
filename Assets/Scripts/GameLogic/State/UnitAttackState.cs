using System.Collections;
using Combat;
using Data.Enums;
using Models;
using Models.Interfaces;
using UniRx;
using UnityEngine;

namespace GameLogic.State
{
    public class UnitAttackState : UnitBaseState
    {
        private readonly DeathNotifications _deaths;

        public UnitAttackState(DeathNotifications deaths) : base(GameState.Attack)
        {
            _deaths = deaths;
        }

        public override void RunCurrentState(IUnit unit)
        {
            if (unit.IsDead || unit.IsAttacking)
                return;

            var target = unit.TargetToPursue;
            if (target == null || !unit.Fighter.TryAttack(target.Fighter, out _, _deaths))
                return;

            unit.IsAttacking = true;
            MainThreadDispatcher.StartCoroutine(CompleteCooldown(unit));
        }

        private static IEnumerator CompleteCooldown(IUnit unit)
        {
            yield return new WaitForSeconds(unit.TimeBetweenAttack);
            unit.IsAttacking = false;
        }
    }
}
