using System;
using GameLogic.Configuration;
using GameLogic.Interfaces;
using GameLogic.Services;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace IdleCampaign.Tests.EditMode
{
    public class RunCombatConfigurationTests
    {
        private sealed class SequentialRolls : System.Random
        {
            private int _roll;

            public override int Next(int maxValue)
            {
                Assert.That(maxValue, Is.EqualTo(100));
                return _roll++;
            }
        }

        private CombatCatalogAsset _asset;
        private CombatCatalogSource _source;

        [SetUp]
        public void SetUp()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CombatCatalogAsset>("Assets/Settings/Campaign/CombatCatalog.asset");
            Assert.That(catalog, Is.Not.Null);
            _asset = Object.Instantiate(catalog);
            _source = new CombatCatalogSource(_asset);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_asset);

        [TestCase(0)]
        [TestCase(80)]
        [TestCase(100)]
        public void PercentMatchesExactlyThatManyRolls(int chance)
        {
            var random = new RandomGeneration(new SequentialRolls());
            int successes = 0;
            for (int i = 0; i < 100; i++)
            {
                if (random.IsRandomEventSuccessful(chance))
                    successes++;
            }

            Assert.That(successes, Is.EqualTo(chance));
        }

        [TestCase(-1)]
        [TestCase(101)]
        public void InvalidEncounterChanceIsRejected(int chance)
        {
            using var serialized = new SerializedObject(_asset);
            serialized.FindProperty("_encounterChance").intValue = chance;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("Encounter chance"));
        }

        [TestCase("_maxHealth", "maxHealth")]
        [TestCase("_attackInterval", "attackInterval")]
        public void NonPositiveFighterStatIsRejected(string field, string parameter)
        {
            using var serialized = new SerializedObject(_asset);
            var player = serialized.FindProperty("_combatants").GetArrayElementAtIndex(0);
            player.FindPropertyRelative(field).floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains(parameter));
        }

        [Test]
        public void DuplicateCombatantIdIsRejected()
        {
            using var serialized = new SerializedObject(_asset);
            var rows = serialized.FindProperty("_combatants");
            var playerId = rows.GetArrayElementAtIndex(0).FindPropertyRelative("_id").stringValue;
            rows.GetArrayElementAtIndex(1).FindPropertyRelative("_id").stringValue = playerId;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("duplicated"));
        }

        [Test]
        public void UnknownEnemyIdIsRejected()
        {
            using var serialized = new SerializedObject(_asset);
            serialized.FindProperty("_enemyId").stringValue = "missing";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(() => _source.CreateSnapshot(),
                Throws.TypeOf<ArgumentException>().With.Message.Contains("enemy ID 'missing'"));
        }

        [Test]
        public void EditingTheCatalogOnlyChangesTheNextRun()
        {
            var chapters = new ChapterCatalogSnapshot(new[] { new ChapterDefinition("first", "forest", 0) });
            var firstRun = new RunSpec(Guid.NewGuid(), chapters, _source.CreateSnapshot());

            using var serialized = new SerializedObject(_asset);
            var player = serialized.FindProperty("_combatants").GetArrayElementAtIndex(0);
            player.FindPropertyRelative("_maxHealth").floatValue = 135f;
            player.FindPropertyRelative("_chaseRadius").floatValue = 300f;
            serialized.FindProperty("_encounterChance").intValue = 12;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var secondRun = new RunSpec(Guid.NewGuid(), chapters, _source.CreateSnapshot());

            Assert.That(firstRun.Combat.Player.Stats.MaxHealth, Is.EqualTo(100f));
            Assert.That(firstRun.Combat.Player.ChaseRadius, Is.EqualTo(235f));
            Assert.That(firstRun.Combat.EncounterChance, Is.EqualTo(80));

            Assert.That(secondRun.Combat.Player.Stats.MaxHealth, Is.EqualTo(135f));
            Assert.That(secondRun.Combat.Player.ChaseRadius, Is.EqualTo(300f));
            Assert.That(secondRun.Combat.EncounterChance, Is.EqualTo(12));
        }
    }
}
