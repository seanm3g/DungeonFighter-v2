using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RPGGame.Data.ItemGeneration
{
    /// <summary>
    /// One affix in the user's format (2026-12-30): pool group, min loot level, min and max rarity, weight, modifier, range.
    /// Everything about it is in this one entry; nothing else has to be added for it to roll.
    /// </summary>
    public sealed class AffixMod
    {
        /// <summary>The word it adds to the item name ("Plated Bone").</summary>
        [JsonPropertyName("name")] public string Name { get; set; } = "";

        /// <summary>Versions of one affix share a family; an item holds at most one of them. Empty = its own.</summary>
        [JsonPropertyName("family")] public string Family { get; set; } = "";

        /// <summary>Pool group: material, prefix, suffix or mechanic (<see cref="AffixSlots"/>).</summary>
        [JsonPropertyName("pool")] public string Pool { get; set; } = AffixSlots.Material;

        /// <summary>Only rolls on this material; empty = any.</summary>
        [JsonPropertyName("material")] public string Material { get; set; } = "";

        /// <summary>Only rolls on these slots (weapon, head, chest, legs, feet); empty = any.</summary>
        [JsonPropertyName("slots")] public List<string> Slots { get; set; } = new();

        [JsonPropertyName("minLootLevel")] public int MinLootLevel { get; set; } = 1;
        [JsonPropertyName("minRarity")] public string MinRarity { get; set; } = "Common";

        /// <summary>Empty = no limit.</summary>
        [JsonPropertyName("maxRarity")] public string MaxRarity { get; set; } = "";

        /// <summary>Chance against the other affixes in its pool; 100 = as likely as a normal material affix.</summary>
        [JsonPropertyName("weight")] public double Weight { get; set; } = 100;

        /// <summary>What it does, in rule language; <c>{n}</c> is the rolled value. <c>BASE +{n}%</c> / <c>BASE +{n}</c> raise the piece's own damage or armor (<see cref="BaseStatAffix"/>).
        /// <c>LIFE +{n}%</c> is a % max health stat line: of the hero's own max health, strengthened by the health animals.
        /// <c>STR +{n}</c> (AGI, TEC, INT) is a flat attribute stat line, strengthened by that attribute's animals.</summary>
        [JsonPropertyName("modifier")] public string Modifier { get; set; } = "";

        /// <summary>Lowest and highest rolled value.</summary>
        [JsonPropertyName("range")] public double[] Range { get; set; } = { 1, 1 };
    }

    /// <summary>
    /// <c>AffixMods.json</c> (GameData, plus the active card set's own): affixes written as <see cref="AffixMod"/>. Each
    /// becomes an <see cref="ItemModFamily"/> with one tier and its rule template, so it rolls, saves and reads like the rest.
    /// One tier means no tier window and no roll-up: the loot level is a hard minimum.
    /// </summary>
    public static class AffixMods
    {
        public const string FileName = "AffixMods.json";

        /// <summary>Family weight of a normal material affix (Etched Bone and the like): weight 100 equals it.</summary>
        private const double NormalWeight = 3.0;

        /// <summary>True for a <c>LIFE +{n}%</c> modifier.</summary>
        public static bool IsLifePercent(string? modifier) =>
            string.Equals((modifier ?? "").Replace(" ", ""), "LIFE+{n}%", StringComparison.OrdinalIgnoreCase);

        /// <summary>The attribute of a <c>STR +{n}</c> modifier (STR, AGI, TEC, INT), or null.</summary>
        public static string? FlatAttribute(string? modifier)
        {
            string text = (modifier ?? "").Replace(" ", "").ToUpperInvariant();
            return text is "STR+{N}" or "AGI+{N}" or "TEC+{N}" or "INT+{N}" ? text[..3] : null;
        }

        private static string AttributeName(string code) => code switch
        {
            "STR" => "strength", "AGI" => "agility", "TEC" => "technique", _ => "intelligence"
        };

        public static List<AffixMod> Read()
        {
            var mods = new List<AffixMod>();
            foreach (string? path in new[] { JsonLoader.FindGameDataFile(FileName), CardSet.FilePath(FileName) }.Distinct())
            {
                if (path == null || !File.Exists(path))
                    continue;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(path));
                    if (doc.RootElement.TryGetProperty("mods", out var list))
                        mods.AddRange(list.Deserialize<List<AffixMod>>() ?? new List<AffixMod>());
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error loading {path}: {ex.Message}");
                }
            }
            return mods;
        }

        public static void AddTo(ItemModTable table, List<Modification> templates)
        {
            foreach (var m in Read())
            {
                if (string.IsNullOrWhiteSpace(m.Name) || m.Range.Length == 0 || table.Find(m.Name) != null)
                    continue;
                bool suffix = m.Pool.Equals(AffixSlots.Suffix, StringComparison.OrdinalIgnoreCase);
                bool stat = suffix || m.Pool.Equals(AffixSlots.Prefix, StringComparison.OrdinalIgnoreCase);
                double min = m.Range[0], max = Math.Max(min, m.Range[^1]);
                bool life = IsLifePercent(m.Modifier);
                string? attribute = FlatAttribute(m.Modifier);
                bool line = life || attribute != null;
                string? baseEffect = BaseStatAffix.EffectOf(m.Modifier);
                var tags = new List<string> { m.Pool.ToLowerInvariant() };
                if (baseEffect == null && !line)
                    tags.Add("rule");
                if (MaterialBuildsLoader.FindByMaterial(m.Material)?.AssociatedClass is { Length: > 0 } cls)
                    tags.Add(cls.ToLowerInvariant());
                table.Families.Add(new ItemModFamily
                {
                    Family = m.Name,
                    Group = m.Family,
                    Pool = stat ? ModPools.Stat : m.Pool.ToLowerInvariant(),
                    Affix = suffix ? "suffix" : "prefix",
                    SuffixKind = suffix ? SuffixKinds.Common : null,
                    Slots = m.Slots.Count > 0 ? m.Slots : null,
                    Kind = line ? "stat" : "mod",
                    StatType = life ? "Health" : attribute,
                    Flat = attribute != null,
                    Description = life ? "+{n}% max health" : attribute != null ? "+{n} " + AttributeName(attribute) : null,
                    Template = line ? null : m.Name,
                    Weight = NormalWeight * m.Weight / 100,
                    Integer = m.Range.All(v => v == Math.Floor(v)),
                    Tags = tags,
                    Materials = string.IsNullOrWhiteSpace(m.Material) ? null : new List<string> { m.Material },
                    Tiers = { new ItemModTier { Keyword = m.Name, Min = min, Max = max, Level = m.MinLootLevel, MinRarity = m.MinRarity, MaxRarity = m.MaxRarity } }
                });
                if (line)
                    continue;
                templates.Add(new Modification
                {
                    Name = m.Name,
                    ItemRank = m.MinRarity,
                    PrefixCategory = "ADJECTIVE",
                    Effect = baseEffect ?? CrossWires.RuleEffect,
                    CrossWire = baseEffect == null ? m.Modifier : "",
                    MinValue = min,
                    MaxValue = max
                });
            }
        }
    }
}
