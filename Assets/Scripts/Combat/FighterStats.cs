using System;

namespace Combat
{
    public sealed class FighterStats
    {
        public float MaxHealth { get; }
        public float Damage { get; }
        public float AttackInterval { get; }

        public FighterStats(float maxHealth, float damage, float attackInterval)
        {
            MaxHealth = RequirePositive(maxHealth, nameof(maxHealth));
            Damage = RequirePositive(damage, nameof(damage));
            AttackInterval = RequirePositive(attackInterval, nameof(attackInterval));
        }

        internal static bool IsFinitePositive(float value) => value > 0f && !float.IsInfinity(value);

        private static float RequirePositive(float value, string name)
        {
            if (!IsFinitePositive(value))
                throw new ArgumentOutOfRangeException(name, value, "A finite, positive value is required.");

            return value;
        }
    }
}
