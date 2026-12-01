using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame.Data
{
    /// <summary>
    /// The cards that belong to a weapon type, read from the active card set's tags (user 2026-11-30). One place answers:
    /// <list type="bullet">
    /// <item><see cref="StartingCards"/>: the cards a new hero's starter weapon grants (tag <c>startingweapon</c>). The
    /// ground-up set has one per weapon, the plain hit (BRUTE SWING, LONG CUT, GUT STAB, ARCANE BLAST).</item>
    /// <item><see cref="Required"/>: the card the strip must keep while the weapon path is new; the starting card tagged
    /// <c>required</c> / <c>weapon_basic</c> (older data), else the first starting card.</item>
    /// <item><see cref="FirstCard"/>: the first card the hero finds (tag <c>firstcard</c>; CRUSH, STRIKE, STAB, BOLT).</item>
    /// </list>
    /// A row belongs to a weapon by its weapon tag (<c>mace</c>, <c>sword</c>, <c>dagger</c>, <c>wand</c>) or its
    /// <see cref="ActionData.WeaponTypes"/> column. There are no built-in card names: a set without these tags has none.
    /// </summary>
    public static class WeaponCards
    {
        public const string StarterTag = "startingweapon";
        public const string FirstCardTag = "firstcard";

        /// <summary>Older spellings of the starter tag: <c>weapon_basic</c> / <c>required</c> mark the required card.</summary>
        public static readonly string[] RequiredTags = { "required", ActionTagSyncHelper.WeaponBasicTag };

        /// <summary>True for a starter card (any of the starter tags). Starters never roll on gear.</summary>
        public static bool IsStarter(IEnumerable<string>? tags) =>
            Has(tags, StarterTag) || RequiredTags.Any(t => Has(tags, t));

        public static bool IsFirstCard(IEnumerable<string>? tags) => Has(tags, FirstCardTag);

        /// <summary>True when the row belongs to <paramref name="weaponType"/> (weapon tag or WeaponTypes column).</summary>
        public static bool IsFor(ActionData? data, WeaponType weaponType)
        {
            if (data == null)
                return false;
            string name = weaponType.ToString();
            return (data.WeaponTypes?.Any(w => w.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? false) || Has(data.Tags, name);
        }

        /// <summary>The starter weapon's cards, in data order.</summary>
        public static List<string> StartingCards(WeaponType weaponType) =>
            Rows(weaponType).Where(a => IsStarter(a.Tags)).Select(a => a.Name).ToList();

        /// <summary>The strip's required card for this weapon, or null when the set has no starter for it.</summary>
        public static string? Required(WeaponType weaponType)
        {
            var starters = Rows(weaponType).Where(a => IsStarter(a.Tags)).ToList();
            return (starters.FirstOrDefault(a => RequiredTags.Any(t => Has(a.Tags, t))) ?? starters.FirstOrDefault())?.Name;
        }

        /// <summary>The first card a hero with this weapon finds, or null when the set has none.</summary>
        public static string? FirstCard(WeaponType weaponType) =>
            Rows(weaponType).FirstOrDefault(a => IsFirstCard(a.Tags))?.Name;

        public static bool TryParse(string? weaponType, out WeaponType type) =>
            Enum.TryParse(weaponType?.Trim(), ignoreCase: true, out type);

        private static IEnumerable<ActionData> Rows(WeaponType weaponType) =>
            ActionLoader.GetActiveSetActionData().Where(a => !string.IsNullOrWhiteSpace(a.Name) && IsFor(a, weaponType));

        private static bool Has(IEnumerable<string>? tags, string tag) =>
            tags != null && tags.Any(t => string.Equals(t?.Trim(), tag, StringComparison.OrdinalIgnoreCase));
    }
}
