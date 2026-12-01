using System;
using System.Collections.Generic;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// The starter weapon's cards for the weapon-select screen, new games and the Action Lab. Item actions roll in
    /// <see cref="Data.ItemGeneration.ItemRoller"/>; the old ActionTables 80/20 selection that lived here is gone (2026-11-30).
    /// </summary>
    public class LootActionSelector
    {
        public LootActionSelector(Random random)
        {
        }

        /// <summary>The starter weapon's cards for <paramref name="weaponType"/> (<see cref="WeaponCards.StartingCards"/>).</summary>
        public List<string> GetStartingWeaponActions(string weaponType) =>
            WeaponCards.TryParse(weaponType, out var type) ? WeaponCards.StartingCards(type) : new List<string>();
    }
}
