using System;
using Core.EffectSystem.Interfaces;
using Core.ModifierSystem;
using Core.ModifierSystem.Interfaces;

namespace Combat
{
    public enum FighterStat
    {
        Damage
    }

    public sealed class Fighter
    {
        private readonly IModifierSystem<FighterStat> _modifiers;
        private readonly IEffectSystem _effects;
        private readonly string _modifierTargetId;

        public Guid Id { get; } = Guid.NewGuid();
        public FighterStats Stats { get; }
        public float CurrentHealth { get; private set; }
        public bool IsDead => CurrentHealth == 0f;
        public float Damage => _modifiers.Calculate(_modifierTargetId, FighterStat.Damage, Stats.Damage);

        public event Action<HitResult> Died;

        public Fighter(FighterStats stats)
            : this(stats, new ModifierSystem<FighterStat>(_ => false), new Core.EffectSystem.EffectSystem())
        {
        }

        public Fighter(FighterStats stats, IModifierSystem<FighterStat> modifiers, IEffectSystem effects)
        {
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            _modifiers = modifiers ?? throw new ArgumentNullException(nameof(modifiers));
            _effects = effects ?? throw new ArgumentNullException(nameof(effects));
            _modifierTargetId = Id.ToString("N");
            CurrentHealth = stats.MaxHealth;
        }

        public bool TryAttack(Fighter target, out HitResult result, DeathNotifications notifications = null)
        {
            result = default;
            if (IsDead || target == null || target.IsDead || ReferenceEquals(this, target))
                return false;

            float damage = Damage;
            if (!FighterStats.IsFinitePositive(damage))
                return false;

            float previousHealth = target.CurrentHealth;
            float remainingHealth = Math.Max(0f, previousHealth - damage);
            if (remainingHealth == previousHealth)
                return false;

            target.CurrentHealth = remainingHealth;
            result = new HitResult(Id, target.Id, previousHealth - remainingHealth, remainingHealth, target.IsDead);

            if (result.IsFirstDeath)
            {
                if (notifications == null)
                    target.CompleteDeath(result);
                else
                    notifications.Enqueue(target, result);
            }

            return true;
        }

        internal void CompleteDeath(HitResult result)
        {
            _effects.RemoveAllEffects(Id);
            _modifiers.ClearModifiers(_modifierTargetId);
            Died?.Invoke(result);
        }
    }
}
