using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace RPGGame.MCP.Tools.LootTuning
{
    /// <summary>
    /// MCP tool: rarity table read-out (weights, unlock level, line counts per pool)
    /// Extracted from LootTuningTools to separate rarity tuning logic
    /// </summary>
    public static class RarityTuningTools
    {
        [McpServerTool(Name = "get_rarity_distribution", Title = "Get Rarity Distribution")]
        [Description("Gets rarity weights and odds (first roll, and after the rarity roll-up) for a dungeon level and magic find.")]
        public static Task<string> GetRarityDistribution(
            [Description("Dungeon level (default: 1)")] int dungeonLevel = 1,
            [Description("Magic find, 0-100 (default: 0)")] double magicFind = 0.0)
        {
            return McpToolExecutor.ExecuteAsync(() =>
            {
                var dataCache = LootDataCache.Load();
                var odds = LootRarityProcessor.GetRollDistribution(dataCache, dungeonLevel, dungeonLevel, magicFind)
                    .ToDictionary(o => o.Name);
                double totalWeight = odds.Values.Sum(o => o.Weight);

                var distributions = dataCache.RarityData.Select(r => new
                {
                    name = r.Name,
                    weight = odds.GetValueOrDefault(r.Name).Weight,
                    probability = odds.GetValueOrDefault(r.Name).FirstRollPercent,
                    probabilityAfterRollUp = odds.GetValueOrDefault(r.Name).FinalPercent,
                    minLevel = r.MinLevel,
                    minLines = r.MinLines,
                    maxLines = r.MaxLines,
                    explode = r.Explode
                }).ToList();

                return new
                {
                    dungeonLevel,
                    magicFind,
                    byDungeonLevel = RarityLevelWeights.IsActive(GameConfiguration.Instance.LootSystem.ItemGeneration),
                    totalWeight = totalWeight,
                    rarities = distributions
                };
            }, writeIndented: true);
        }
    }
}

