using System;
using System.Globalization;
using System.Text.RegularExpressions;
using RPGGame.Combat;

namespace RPGGame
{
    /// <summary>
    /// Affixes that raise a piece's own base stat: a weapon's damage or an armor piece's armor (user 2026-12-30). Written
    /// in AffixMods.json as <c>BASE +{n}%</c> or <c>BASE +{n}</c>. Each one works from the original base, so they add up and
    /// never multiply each other, and each gives at least 1.
    /// </summary>
    public static class BaseStatAffix
    {
        public const string PercentEffect = "BASEPERCENT";
        public const string FlatEffect = "BASEFLAT";
        private const string QualityEffect = "gearPrimaryStatMultiplier";

        private static readonly Regex Pattern = new(@"^\s*BASE\s+\+?\{n\}\s*(%?)\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>The effect id of a <c>BASE</c> modifier, or null when the text is an ordinary rule.</summary>
        public static string? EffectOf(string? modifier)
        {
            var match = Pattern.Match(modifier ?? "");
            return !match.Success ? null : match.Groups[1].Length > 0 ? PercentEffect : FlatEffect;
        }

        public static bool Is(Modification? mod) => AffixTemplates.Is(mod, PercentEffect) || AffixTemplates.Is(mod, FlatEffect);

        /// <summary>What the piece's base-stat affixes add to <paramref name="baseValue"/>.</summary>
        public static int Bonus(Item item, int baseValue)
        {
            long sum = 0;
            foreach (var mod in item.Modifications)
            {
                if (AffixTemplates.Is(mod, PercentEffect))
                    sum += Math.Max(1, FixedMath.PctOf(baseValue, mod.RolledValue));
                else if (AffixTemplates.Is(mod, FlatEffect))
                    sum += Math.Max(1, FixedMath.Units(mod.RolledValue));
            }
            return (int)Math.Min(int.MaxValue / 2, sum);
        }

        /// <summary>The piece's damage or armor: base × Quality, plus its base-stat affixes.</summary>
        public static int Total(Item item, int baseValue)
        {
            long total = (long)FixedMath.Times(baseValue, ItemPrefixHelper.GetGearPrimaryStatMultiplier(item)) + Bonus(item, baseValue);
            return (int)Math.Clamp(total, int.MinValue + 1L, int.MaxValue - 1L);
        }

        /// <summary>"base damage" on a weapon, "base armor" on armor, both when the piece is unknown.</summary>
        public static string StatName(Item? item) => item switch
        {
            null => "base damage or armor",
            WeaponItem => "base damage",
            _ => "base armor"
        };

        /// <summary>The signed amount ("+15%", "+2"), for a base-stat affix or an old Quality prefix; null for anything else.</summary>
        public static string? ValueText(Modification? mod)
        {
            if (mod == null)
                return null;
            if (AffixTemplates.Is(mod, PercentEffect))
                return "+" + mod.RolledValue.ToString("0.##", CultureInfo.InvariantCulture) + "%";
            if (AffixTemplates.Is(mod, FlatEffect))
                return "+" + FixedMath.Units(mod.RolledValue).ToString(CultureInfo.InvariantCulture);
            if (AffixTemplates.Is(mod, QualityEffect) && mod.RolledValue > 0)
                return ((mod.RolledValue - 1.0) * 100).ToString("+0.#;-0.#;+0", CultureInfo.InvariantCulture) + "%";
            return null;
        }

        /// <summary>"+15% base damage"; null for a mod that doesn't touch the base stat.</summary>
        public static string? Describe(Modification? mod, Item? item) =>
            ValueText(mod) is { } value ? $"{value} {StatName(item)}" : null;
    }
}
