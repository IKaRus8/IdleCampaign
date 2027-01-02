using System;

namespace Combat
{
    public readonly struct HitResult
    {
        public Guid AttackerId { get; }
        public Guid TargetId { get; }
        public float DamageDealt { get; }
        public float RemainingHealth { get; }
        public bool IsFirstDeath { get; }

        internal HitResult(Guid attackerId, Guid targetId, float damageDealt, float remainingHealth, bool isFirstDeath)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            DamageDealt = damageDealt;
            RemainingHealth = remainingHealth;
            IsFirstDeath = isFirstDeath;
        }
    }
}
