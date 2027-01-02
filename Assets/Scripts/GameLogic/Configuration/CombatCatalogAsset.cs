using System;
using System.Collections.Generic;
using Combat;
using GameLogic.Interfaces;
using UnityEngine;

namespace GameLogic.Configuration
{
    [CreateAssetMenu(menuName = "IdleCampaign/Combat Catalog", fileName = "CombatCatalog")]
    public sealed class CombatCatalogAsset : ScriptableObject
    {
        [Serializable]
        private sealed class CombatantRow
        {
            [SerializeField] private string _id;
            [SerializeField] private string _prefabKey;
            [SerializeField] private float _maxHealth;
            [SerializeField] private float _damage;
            [SerializeField] private float _attackInterval;
            [SerializeField] private float _chaseRadius;
            [SerializeField] private float _squadAttackRadius;
            [SerializeField] private float _attackRadius;

            public CombatantDefinition ToDefinition()
            {
                try
                {
                    return new CombatantDefinition(_id, _prefabKey, new FighterStats(_maxHealth, _damage, _attackInterval),
                        _chaseRadius, _squadAttackRadius, _attackRadius);
                }
                catch (ArgumentException exception)
                {
                    throw new ArgumentException($"Invalid combatant '{_id}': {exception.Message}", exception);
                }
            }
        }

        [SerializeField] private CombatantRow[] _combatants = Array.Empty<CombatantRow>();
        [SerializeField] private string _playerId;
        [SerializeField] private string _enemyId;
        [SerializeField, Range(0, 100)] private int _encounterChance;

        internal CombatCatalogSnapshot CreateSnapshot()
        {
            var byId = new Dictionary<string, CombatantDefinition>(StringComparer.Ordinal);
            foreach (var row in _combatants)
            {
                if (row == null)
                    throw new ArgumentException("A combatant entry is missing.");

                var definition = row.ToDefinition();
                if (!byId.TryAdd(definition.Id, definition))
                    throw new ArgumentException($"Combatant ID '{definition.Id}' is duplicated.");
            }

            var player = Resolve(_playerId, "player");
            var enemy = Resolve(_enemyId, "enemy");
            return new CombatCatalogSnapshot(player, enemy, _encounterChance);

            CombatantDefinition Resolve(string id, string role)
            {
                if (string.IsNullOrWhiteSpace(id) || !byId.TryGetValue(id, out var definition))
                    throw new ArgumentException($"Combat catalog {role} ID '{id}' does not refer to a combatant.");

                return definition;
            }
        }
    }
}
