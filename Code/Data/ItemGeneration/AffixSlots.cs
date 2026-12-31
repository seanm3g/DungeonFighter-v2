using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace RPGGame.Data.ItemGeneration
{
    /// <summary>
    /// Fixed affix slots (<c>lootSystem.itemGeneration.affixSlots</c>, user 2026-12-30; draft patch): each rarity rolls a set
    /// number of affixes from each group (action, material, prefix, suffix, mechanic) instead of weighted lines. Which
    /// family sits in which group is <c>GameData/AffixGroups.json</c>. An empty table = the weighted lines.
    /// </summary>
    public static class AffixSlots
    {
        public const string Action = "action";
        public const string Material = "material";
        public const string Prefix = "prefix";
        public const string Suffix = "suffix";
        public const string Mechanic = "mechanic";

        /// <summary>Families in this group exist but never roll.</summary>
        public const string Unused = "unused";

        /// <summary>Groups rolled from item mod families, in roll order. Actions roll last, so the lines can tilt them.</summary>
        public static readonly string[] FamilyGroups = { Material, Prefix, Suffix, Mechanic };

        private static Dictionary<string, string>? _groups;

        private static Dictionary<string, Dictionary<string, int[]>>? Table =>
            GameConfiguration.Instance?.LootSystem?.ItemGeneration?.AffixSlots;

        public static bool Enabled => Table is { Count: > 0 };

        /// <summary>Fewest and most affixes of <paramref name="group"/> on an item of <paramref name="rarity"/>.</summary>
        public static (int Min, int Max) Range(string? rarity, string group)
        {
            var row = Table?.FirstOrDefault(r => r.Key.Equals(rarity?.Trim(), StringComparison.OrdinalIgnoreCase)).Value;
            var range = row?.FirstOrDefault(g => g.Key.Equals(group, StringComparison.OrdinalIgnoreCase)).Value;
            if (range == null || range.Length == 0)
                return (0, 0);
            int min = Math.Max(0, range[0]);
            return (min, Math.Max(min, range[^1]));
        }

        /// <summary>How many affixes of a group this item gets: every count in the range is equally likely.</summary>
        public static int RollCount(string? rarity, string group, Random rng)
        {
            var (min, max) = Range(rarity, group);
            return max > min ? min + rng.Next(max - min + 1) : min;
        }

        /// <summary>The group a family rolls in: AffixGroups.json, else by its pool (material lines, stat prefixes and suffixes, mechanics).</summary>
        public static string GroupOf(ItemModFamily family) => GroupOf(family.Family, family.Pool, family.Affix);

        /// <summary>The group of a line already on an item; a line with no family record (old gear) goes by where its name sits.</summary>
        public static string GroupOf(ItemModLineInfo? line, bool isSuffix) => line == null
            ? (isSuffix ? Suffix : Prefix)
            : GroupOf(line.Family, line.Pool, line.Affix);

        private static string GroupOf(string family, string pool, string affix)
        {
            _groups ??= LoadGroups();
            if (_groups.TryGetValue(family, out string? group))
                return group;
            if (string.Equals(pool, ModPools.Stat, StringComparison.OrdinalIgnoreCase))
                return string.Equals(affix, "suffix", StringComparison.OrdinalIgnoreCase) ? Suffix : Prefix;
            return string.Equals(pool, ModPools.Material, StringComparison.OrdinalIgnoreCase) ? Material : Mechanic;
        }

        /// <summary>AffixGroups.json: group name → family names.</summary>
        public static Dictionary<string, List<string>> ReadGroupsFile()
        {
            var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            string? path = JsonLoader.FindGameDataFile("AffixGroups.json");
            if (path == null)
                return groups;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Array)
                    groups[p.Name] = p.Value.EnumerateArray().Select(v => v.GetString() ?? "").Where(v => v.Length > 0).ToList();
            return groups;
        }

        private static Dictionary<string, string> LoadGroups()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var (group, families) in ReadGroupsFile())
                    foreach (string family in families)
                        map[family] = group.ToLowerInvariant();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading AffixGroups.json: {ex.Message}");
            }
            return map;
        }
    }
}
