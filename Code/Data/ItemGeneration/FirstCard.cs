using System;
using System.Linq;

namespace RPGGame.Data.ItemGeneration
{
    /// <summary>
    /// The first card a hero finds (user 2026-11-30): a hero starts with only the weapon's plain hit (BRUTE SWING, LONG CUT,
    /// GUT STAB, ARCANE BLAST), and the first item that reaches them carrying an action carries their class's
    /// <see cref="WeaponCards.FirstCard"/> card (CRUSH, STRIKE, STAB, BOLT in the ground-up set). Sets without a first card roll as before.
    /// </summary>
    public static class FirstCard
    {
        /// <summary>Seen key (<see cref="SystemUnlocks.SeenKey"/>) set once an item with an action has reached the hero.</summary>
        public const string SeenKind = "card";
        public const string SeenName = "first";

        /// <summary>The <c>firstcard</c> card for <paramref name="hero"/>'s weapon, or null when the hero already found an action
        /// (or holds a non-starter item with one, as an older save does) or the active set has none.</summary>
        public static string? Due(Character? hero)
        {
            if (hero == null || hero.Unlocks.HasSeen(SeenKind, SeenName))
                return null;
            if (hero.Equipment.Weapon is not WeaponItem weapon)
                return null;
            var owned = new[] { hero.Equipment.Head, hero.Equipment.Body, hero.Equipment.Legs, hero.Equipment.Feet, hero.Equipment.Weapon }
                .Concat(hero.Equipment.Inventory ?? new())
                .Where(i => i != null);
            if (owned.Any(i => HasFoundCard(i!)))
                return null;
            return WeaponCards.FirstCard(weapon.WeaponType);
        }

        /// <summary>True when <paramref name="item"/> carries a card other than a starting card (a found card), whatever its base.</summary>
        public static bool HasFoundCard(Item item)
        {
            var names = (item.ActionBonuses ?? new()).Select(a => a.Name).Append(item.GearAction);
            return names.Any(n => !string.IsNullOrWhiteSpace(n) && !WeaponCards.IsStarter(ActionLoader.GetActionData(n!)?.Tags));
        }
    }
}
