using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data.ItemGeneration;
using RPGGame.UI;

namespace RPGGame.UI.Avalonia.Renderers.Helpers
{
    /// <summary>An item's affixes sorted into the five affix groups, each with what it does (Settings → Item Generation).</summary>
    public static class ItemAffixBreakdown
    {
        public sealed record Affix(string Group, string Name, string Text);

        /// <summary>The stat a material always gives ("Iron: +4 Strength"): part of the item, not a rolled affix.</summary>
        public const string BuiltIn = "built-in";

        /// <summary>Display order and heading of each group.</summary>
        public static readonly (string Group, string Title)[] Groups =
        {
            (AffixSlots.Action, "Action"),
            (AffixSlots.Material, "Material"),
            (AffixSlots.Prefix, "Prefix"),
            (AffixSlots.Suffix, "Suffix"),
            (AffixSlots.Mechanic, "Mechanic Change")
        };

        public static List<Affix> Of(Item item)
        {
            var stats = ItemStatContributionCollector.Collect(item);
            string StatText(string name) => string.Join(", ", stats
                .Where(s => s.SourceTag == name)
                .Select(s => s.IsRuleText ? s.Label : $"{s.ValueText} {s.Label}")
                .Distinct());

            var list = new List<Affix>();
            foreach (var action in item.ActionBonuses ?? new List<ActionBonus>())
                list.Add(new Affix(AffixSlots.Action, action.Name, ActionLoader.GetAction(action.Name)?.Description ?? ""));
            foreach (var mod in item.Modifications ?? new List<Modification>())
            {
                string text = RuleText.AffixLine(mod, item);
                string group = mod.ModLine == null && mod.GetPrefixCategory() == ModificationPrefixCategory.Material
                    ? BuiltIn
                    : mod.GetPrefixCategory() == ModificationPrefixCategory.Quality
                        ? AffixSlots.Prefix // old gear keeps its Quality prefix where it no longer rolls
                        : Shown(AffixSlots.GroupOf(mod.ModLine, isSuffix: false));
                list.Add(new Affix(group, mod.Name, text.Length > 0 ? text : StatText(mod.Name)));
            }
            foreach (var bonus in item.StatBonuses ?? new List<StatBonus>())
                list.Add(new Affix(Shown(AffixSlots.GroupOf(bonus.ModLine, isSuffix: true)), bonus.Name, StatText(bonus.Name)));
            return list.Distinct().ToList(); // a two-stat affix is stored as one entry per stat
        }

        /// <summary>Old gear can carry an affix that no longer rolls; it still shows.</summary>
        private static string Shown(string group) => group == AffixSlots.Unused ? AffixSlots.Mechanic : group;
    }
}
