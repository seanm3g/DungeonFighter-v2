using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame
{
    /// <summary>
    /// Rarity table helpers for previews (Item Generation lab). The roll itself lives in
    /// <see cref="Data.ItemGeneration.ItemRoller"/>: weighted pick among rarities unlocked at the item level
    /// (<see cref="RarityData.MinLevel"/>), then the rarity roll-up.
    /// </summary>
    public static class LootRarityProcessor
    {

        /// <summary>Base roll weight: the balance patch's rarity weights when set, else <c>RarityTable.json</c>.</summary>
        public static double RollWeight(RarityData rarity) =>
            GameConfiguration.Instance?.ItemAffixByRarity?.ResolveRarityWeight(rarity) ?? rarity.Weight;

        /// <summary>
        /// Rarity odds before the rarity roll-up, unlocked rarities only. With <c>rarityByDungeonLevel</c> set they follow
        /// <paramref name="dungeonLevel"/> (default: the item level) and <paramref name="magicFind"/>.
        /// </summary>
        public static IReadOnlyList<(string Name, double Weight, double ProbabilityPercent)> GetBaseRollDistribution(
            LootDataCache cache, int itemLevel, int? dungeonLevel = null, double magicFind = 0) =>
            GetRollDistribution(cache, itemLevel, dungeonLevel, magicFind)
                .Where(r => r.Weight > 0)
                .Select(r => (r.Name, r.Weight, r.FirstRollPercent))
                .ToList();

        /// <summary>Every rarity (locked ones at weight 0): first-roll odds and the odds after the rarity roll-up.</summary>
        public static IReadOnlyList<(string Name, double Weight, double FirstRollPercent, double FinalPercent)> GetRollDistribution(
            LootDataCache cache, int itemLevel, int? dungeonLevel = null, double magicFind = 0)
        {
            var none = Array.Empty<(string, double, double, double)>();
            if (cache.RarityData == null || cache.RarityData.Count == 0)
                return none;

            var cfg = GameConfiguration.Instance?.LootSystem?.ItemGeneration ?? new ItemGenerationConfig();
            bool byLevel = RarityLevelWeights.IsActive(cfg);
            int find = RarityLevelWeights.WholeMagicFind(magicFind);
            var rows = cache.RarityData.OrderBy(r => Data.ItemGeneration.RarityOrder.IndexOf(r.Name)).ToList();
            var weights = rows.Select(r => byLevel
                ? RarityLevelWeights.Weight(cfg, r.Name, dungeonLevel ?? itemLevel, find)
                : r.MinLevel <= itemLevel ? Math.Max(0, RollWeight(r)) : 0).ToList();
            double total = weights.Sum();
            if (total <= 0)
                return none;

            var first = weights.Select(w => 100.0 * w / total).ToList();
            var rule = cfg.RarityRollUp;
            if (!byLevel && rule != null)
                rule = new RollUpRule(rule.Chance * (1 + find / 100.0 * Math.Max(0, cfg.MagicFindRollUpScale)), rule.Decay, rule.Max);
            var final = RarityLevelWeights.AfterRollUp(first, rule);
            return rows.Select((r, i) => (r.Name, weights[i], first[i], final[i])).ToList();
        }
    }
}
