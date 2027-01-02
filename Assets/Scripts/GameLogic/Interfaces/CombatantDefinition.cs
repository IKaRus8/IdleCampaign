using System;
using Combat;

namespace GameLogic.Interfaces
{
    public sealed class CombatantDefinition
    {
        public CombatantDefinition(string id, string prefabKey, FighterStats stats, float chaseRadius,
            float squadAttackRadius, float attackRadius)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("A combatant must have an ID.", nameof(id));
            if (string.IsNullOrWhiteSpace(prefabKey))
                throw new ArgumentException($"Combatant '{id}' must have a prefab address.", nameof(prefabKey));

            Id = id;
            PrefabKey = prefabKey;
            Stats = stats ?? throw new ArgumentNullException(nameof(stats));
            ChaseRadius = RequireRadius(chaseRadius, nameof(chaseRadius));
            SquadAttackRadius = RequireRadius(squadAttackRadius, nameof(squadAttackRadius));
            AttackRadius = RequireRadius(attackRadius, nameof(attackRadius));
        }

        public string Id { get; }
        public string PrefabKey { get; }
        public FighterStats Stats { get; }
        public float ChaseRadius { get; }
        public float SquadAttackRadius { get; }
        public float AttackRadius { get; }

        private static float RequireRadius(float radius, string parameter)
        {
            if (radius <= 0f || float.IsNaN(radius) || float.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(parameter, "A combat radius must be positive and finite.");

            return radius;
        }
    }
}
