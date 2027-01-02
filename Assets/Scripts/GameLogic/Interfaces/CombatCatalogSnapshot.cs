using System;

namespace GameLogic.Interfaces
{
    public sealed class CombatCatalogSnapshot
    {
        public CombatCatalogSnapshot(CombatantDefinition player, CombatantDefinition enemy, int encounterChance)
        {
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Enemy = enemy ?? throw new ArgumentNullException(nameof(enemy));
            if (string.Equals(Player.Id, Enemy.Id, StringComparison.Ordinal))
                throw new ArgumentException("The player and enemy must refer to different combatant IDs.");
            if (encounterChance < 0 || encounterChance > 100)
                throw new ArgumentOutOfRangeException(nameof(encounterChance), "Encounter chance must be between 0 and 100.");

            EncounterChance = encounterChance;
        }

        public CombatantDefinition Player { get; }
        public CombatantDefinition Enemy { get; }
        public int EncounterChance { get; }
    }
}
