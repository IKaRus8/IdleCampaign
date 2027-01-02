using Combat;
using Core.ModifierSystem;
using NUnit.Framework;

namespace IdleCampaign.Tests.EditMode
{
    public class CombatFighterTests
    {
        [Test]
        public void NormalHitReportsParticipantsAndRemainingHealth()
        {
            var attacker = MakeFighter(10f, 4f);
            var target = MakeFighter(12f, 2f);

            Assert.That(attacker.TryAttack(target, out var hit), Is.True);

            Assert.That(hit.AttackerId, Is.EqualTo(attacker.Id));
            Assert.That(hit.TargetId, Is.EqualTo(target.Id).And.Not.EqualTo(attacker.Id));
            Assert.That(hit.DamageDealt, Is.EqualTo(4f));
            Assert.That(hit.RemainingHealth, Is.EqualTo(8f));
            Assert.That(target.CurrentHealth, Is.EqualTo(8f));
            Assert.That(hit.IsFirstDeath, Is.False);
        }

        [Test]
        public void ExactLethalHitCommitsDeathBeforeNotification()
        {
            var attacker = MakeFighter(10f, 4f);
            var target = MakeFighter(4f, 2f);
            int deaths = 0;
            target.Died += hit =>
            {
                deaths++;
                Assert.That(target.IsDead, Is.True);
                Assert.That(target.CurrentHealth, Is.Zero);
                Assert.That(hit.TargetId, Is.EqualTo(target.Id));
                Assert.That(hit.DamageDealt, Is.EqualTo(4f));
                Assert.That(hit.RemainingHealth, Is.Zero);
                Assert.That(hit.IsFirstDeath, Is.True);
            };

            Assert.That(attacker.TryAttack(target, out var result), Is.True);

            Assert.That(result.IsFirstDeath, Is.True);
            Assert.That(deaths, Is.EqualTo(1));
        }

        [Test]
        public void OverkillReportsOnlyRemovedHealth()
        {
            var attacker = MakeFighter(10f, 15f);
            var target = MakeFighter(4f, 2f);

            Assert.That(attacker.TryAttack(target, out var hit), Is.True);

            Assert.That(hit.DamageDealt, Is.EqualTo(4f));
            Assert.That(hit.RemainingHealth, Is.Zero);
            Assert.That(hit.IsFirstDeath, Is.True);
        }

        [Test]
        public void RepeatedHitAndDeadAttackerCannotChangeCombatState()
        {
            var attacker = MakeFighter(10f, 4f);
            var target = MakeFighter(4f, 2f);
            int deaths = 0;
            target.Died += hit =>
            {
                deaths++;
                Assert.That(attacker.TryAttack(target, out _), Is.False);
                Assert.That(target.TryAttack(attacker, out _), Is.False);
            };

            Assert.That(attacker.TryAttack(target, out _), Is.True);
            Assert.That(attacker.TryAttack(target, out _), Is.False);
            Assert.That(target.TryAttack(attacker, out _), Is.False);

            Assert.That(target.CurrentHealth, Is.Zero);
            Assert.That(attacker.CurrentHealth, Is.EqualTo(10f));
            Assert.That(deaths, Is.EqualTo(1));
        }

        [Test]
        public void CoreModifierChangesDamageAndEffectsAreRemovedOnDeath()
        {
            var modifiers = new ModifierSystem<FighterStat>(_ => false);
            var effects = new Core.EffectSystem.EffectSystem();
            var attacker = new Fighter(new FighterStats(10f, 2f, 1f), modifiers, effects);
            var target = new Fighter(new FighterStats(6f, 2f, 1f), modifiers, effects);
            const string effect = "fixture-effect";
            string attackerId = attacker.Id.ToString("N");
            string targetId = target.Id.ToString("N");
            modifiers.AddModifier(attackerId, new StatModifierModel<FighterStat>(
                effect, 4f, FighterStat.Damage, ModifierOperation.AddFlat, ModifierSource.Effect, effect));
            modifiers.AddModifier(targetId, new StatModifierModel<FighterStat>(
                effect, 1f, FighterStat.Damage, ModifierOperation.AddFlat, ModifierSource.Effect, effect));
            effects.ApplyEffect(target.Id, effect, 1, 2, 1);
            target.Died += _ =>
            {
                Assert.That(effects.GetEffects(target.Id), Is.Empty);
                Assert.That(modifiers.HasModifier(targetId, effect), Is.False);
            };

            Assert.That(attacker.TryAttack(target, out var hit), Is.True);

            Assert.That(hit.IsFirstDeath, Is.True);
            Assert.That(hit.DamageDealt, Is.EqualTo(6f));
            Assert.That(modifiers.HasModifier(attackerId, effect), Is.True);
        }

        private static Fighter MakeFighter(float health, float damage) => new(new FighterStats(health, damage, 1f));
    }
}
