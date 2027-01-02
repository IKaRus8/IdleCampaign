using System.Collections;
using System.Collections.Generic;
using Combat;
using Data.Enums;
using GameInfoModels;
using GameLogic.State;
using GameLogic.StateEnemy;
using Models;
using NUnit.Framework;
using MainThreadDispatcher = UniRx.MainThreadDispatcher;
using UnityEngine;
using UnityEngine.TestTools;

namespace IdleCampaign.Tests.PlayMode
{
    public class CombatSquadTests
    {
        private readonly List<GameObject> _views = new();
        private MainThreadDispatcher _createdDispatcher;

        [UnityTest]
        public IEnumerator DeathNotificationsAllowCleanupAfterTheWholeSquadActs()
        {
            var units = new SquadUnitsProvider();
            var enemies = new EnemySquadsProvider();
            var firstView = MakeView("First unit", 6f);
            var lastView = MakeView("Last unit", 5f);
            var defeatedEnemyView = MakeView("First opponent", 7f);
            var remainingEnemyView = MakeView("Second opponent", 8f);
            var first = new Unit(firstView, new FighterStats(5f, 4f, 0.1f));
            var last = new Unit(lastView, new FighterStats(5f, 3f, 0.1f));
            var defeatedEnemy = new Enemy(defeatedEnemyView, new FighterStats(4f, 5f, 0.1f));
            var remainingEnemy = new Enemy(remainingEnemyView, new FighterStats(10f, 5f, 0.1f));

            Assert.That(units.TryAddUnit(first), Is.True);
            Assert.That(units.TryAddUnit(last), Is.True);
            Assert.That(enemies.TryAddSquad(defeatedEnemy), Is.True);
            Assert.That(enemies.TryAddSquad(remainingEnemy), Is.True);

            first.UnitState = GameState.Attack;
            first.TargetToPursue = defeatedEnemy;
            last.UnitState = GameState.Attack;
            last.TargetToPursue = remainingEnemy;
            remainingEnemy.EnemyState = GameState.Attack;
            remainingEnemy.TargetToPursue = first;
            var unitTurn = new SquadAttackState(enemies, units, 10f, 10f);
            var enemyTurn = new SquadEnemyAttackState(enemies, units, 10f, 10f);

            int firstDeaths = 0;
            int lastDeaths = 0;
            int enemyDeaths = 0;

            first.Fighter.Died += hit =>
            {
                firstDeaths++;
                Assert.That(first.IsDead, Is.True);
                Assert.That(hit.TargetId, Is.EqualTo(first.Fighter.Id));
                Assert.That(units.Units, Has.Count.EqualTo(2));
                Assert.That(units.NearestUnitToEnemyZAxis, Is.SameAs(last));
                Assert.That(remainingEnemy.TargetToPursue, Is.Null);
                Assert.That(first.Fighter.TryAttack(remainingEnemy.Fighter, out _), Is.False);
            };

            defeatedEnemy.Fighter.Died += hit =>
            {
                enemyDeaths++;
                Assert.That(hit.TargetId, Is.EqualTo(defeatedEnemy.Fighter.Id));
                Assert.That(defeatedEnemy.IsDead, Is.True);
                Assert.That(first.TargetToPursue, Is.Null);
                Assert.That(enemies.EnemySquads[0].NearestEnemyToUnitZAxis, Is.Null);
                Assert.That(remainingEnemy.CurrentHealth, Is.EqualTo(7f));
                Assert.That(remainingEnemy.Fighter.TryAttack(first.Fighter, out _), Is.True);
                units.RemoveDeadUnits();
            };

            last.Fighter.Died += hit =>
            {
                lastDeaths++;
                Assert.That(last.IsDead, Is.True);
                Assert.That(hit.TargetId, Is.EqualTo(last.Fighter.Id));
                Assert.That(units.Units, Has.Count.EqualTo(1));
                Assert.That(units.NearestUnitToEnemyZAxis, Is.Null);
                Assert.That(remainingEnemy.TargetToPursue, Is.Null);
            };

            bool hadDispatcher = MainThreadDispatcher.IsInitialized;
            try
            {
                unitTurn.RunCurrentState();
            }
            finally
            {
                if (!hadDispatcher && MainThreadDispatcher.IsInitialized)
                    _createdDispatcher = Object.FindAnyObjectByType<MainThreadDispatcher>();
            }

            Assert.That(units.Units, Is.EqualTo(new[] { last }));
            Assert.That(enemies.EnemySquads, Has.Count.EqualTo(1));
            Assert.That(enemies.EnemySquads[0].Enemies[0], Is.SameAs(remainingEnemy));
            Assert.That(first.UnitObject, Is.Null);
            Assert.That(defeatedEnemy.EnemyObject, Is.Null);

            remainingEnemy.TargetToPursue = last;
            enemyTurn.RunState();
            unitTurn.RunCurrentState();
            enemyTurn.RunState();

            Assert.That(units.Units, Is.Empty);
            Assert.That(last.UnitObject, Is.Null);
            Assert.That(remainingEnemy.Fighter.TryAttack(last.Fighter, out _), Is.False);
            Assert.That(firstDeaths, Is.EqualTo(1));
            Assert.That(lastDeaths, Is.EqualTo(1));
            Assert.That(enemyDeaths, Is.EqualTo(1));
            Assert.That(remainingEnemy.CurrentHealth, Is.EqualTo(7f));

            yield return null;
            Assert.That(firstView == null && lastView == null && defeatedEnemyView == null, Is.True);
            Assert.That(remainingEnemyView != null, Is.True);
        }

        [UnityTearDown]
        public IEnumerator DestroyFixtureViews()
        {
            foreach (var view in _views)
            {
                if (view != null)
                    Object.Destroy(view);
            }

            _views.Clear();
            if (_createdDispatcher != null)
                Object.Destroy(_createdDispatcher.gameObject);

            _createdDispatcher = null;
            yield return null;
        }

        private GameObject MakeView(string viewName, float z)
        {
            var view = new GameObject(viewName);
            view.transform.position = new Vector3(1f, 0f, z);
            _views.Add(view);
            return view;
        }
    }
}
