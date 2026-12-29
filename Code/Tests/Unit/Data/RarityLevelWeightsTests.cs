using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data.ItemGeneration;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Data
{
    /// <summary>Rarity weights by dungeon level and magic find (<see cref="RarityLevelWeights"/>). Runs inside ItemRollerTests.</summary>
    public static class RarityLevelWeightsTests
    {
        public static Dictionary<string, RarityLevelWeight> Rows() => new()
        {
            ["Common"] = new() { Start = 900, ScalerBp = 10000 },
            ["Uncommon"] = new() { Start = -100, ScalerBp = 5000 },
            ["Rare"] = new() { Start = -100, ScalerBp = 1100 },
            ["Epic"] = new() { Start = -100, ScalerBp = 340 },
            ["Legendary"] = new() { Start = -100, ScalerBp = 205 },
            ["Mythic"] = new() { Start = -100, ScalerBp = 107 },
        };

        /// <summary>Runs <paramref name="body"/> with these rows (null = fixed table weights), whatever patch is active.</summary>
        public static T With<T>(Dictionary<string, RarityLevelWeight>? rows, Func<T> body)
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            var saved = cfg.RarityByDungeonLevel;
            cfg.RarityByDungeonLevel = rows ?? new();
            try { return body(); }
            finally { cfg.RarityByDungeonLevel = saved; }
        }

        public static void RunAll(ref int run, ref int passed, ref int failed)
        {
            var rows = Rows();
            // Opening dungeon level per magic find: the last level is locked, this one is not.
            foreach (var (name, find, opens) in new[]
            {
                ("Uncommon", 0, 3), ("Rare", 0, 10), ("Epic", 0, 30), ("Legendary", 0, 50), ("Mythic", 0, 95),
                ("Rare", 50, 7), ("Epic", 50, 20), ("Legendary", 50, 33), ("Mythic", 50, 63),
                ("Rare", 100, 5), ("Epic", 100, 15), ("Legendary", 100, 25), ("Mythic", 100, 48),
            })
            {
                bool ok = RarityLevelWeights.Weight(rows[name], opens - 1, find) == 0 && RarityLevelWeights.Weight(rows[name], opens, find) >= 1;
                TestBase.AssertTrue(ok, $"{name} opens at dungeon level {opens} with {find} magic find", ref run, ref passed, ref failed);
            }

            string top = string.Join(",", RarityOrder.Names.Select(n => RarityLevelWeights.Weight(rows[n], 100, 100)));
            TestBase.AssertEqual("20900,9900,2100,580,310,114", top, "weights at level 100 with 100 magic find", ref run, ref passed, ref failed);
            // 2 x 100 x 0.5 x 1.16 in doubles is 115.99999999999999, which would floor to 115 and give 15.
            TestBase.AssertEqual(16L, RarityLevelWeights.Weight(rows["Uncommon"], 2, 16), "integer math, no float slip", ref run, ref passed, ref failed);
            TestBase.AssertEqual(RarityLevelWeights.Weight(rows["Mythic"], 100, 100), RarityLevelWeights.Weight(rows["Mythic"], 100, 500),
                "magic find caps at 100", ref run, ref passed, ref failed);

            var cache = LootDataCache.Load();
            List<ItemRollSpec> Roll(int hero, int dungeon, double find, bool ups, int count) => With(rows, () =>
            {
                var roller = new ItemRoller(cache);
                var specs = new List<ItemRollSpec>();
                for (int i = 0; i < count; i++)
                {
                    roller.Roll(new ItemRollRequest { HeroLevel = hero, DungeonLevel = dungeon, MagicFind = find, AllowRollUps = ups, Seed = 5000 + i }, null, out var spec);
                    specs.Add(spec);
                }
                return specs;
            });

            var low = Roll(9, 9, 0, false, 1500);
            TestBase.AssertTrue(low.All(s => RarityOrder.IndexOf(s.Rarity) <= 1) && low.Any(s => s.Rarity == "Uncommon"),
                "level 9 first rolls stop at Uncommon", ref run, ref passed, ref failed);

            // Hero 35 in dungeon 30 gets item level 25; the rarity still follows the dungeon.
            var over = Roll(35, 30, 100, false, 4000);
            TestBase.AssertTrue(over.Any(s => s.Rarity == "Epic") && over.All(s => s.ItemLevel == 25),
                "rarity follows the dungeon level, not the item level", ref run, ref passed, ref failed);

            var high = Roll(100, 100, 100, false, 8000);
            double mythic = 100.0 * high.Count(s => s.Rarity == "Mythic") / high.Count;
            double rare = 100.0 * high.Count(s => s.Rarity == "Rare") / high.Count;
            TestBase.AssertTrue(mythic > 0.1 && mythic < 0.7, $"about 0.34% Mythic at the top ({mythic:0.00}%)", ref run, ref passed, ref failed);
            TestBase.AssertTrue(rare > 5.0 && rare < 7.4, $"about 6.2% Rare at the top ({rare:0.00}%)", ref run, ref passed, ref failed);

            foreach (int find in new[] { 0, 100 })
            {
                var stepped = Roll(1, 1, find, true, 6000);
                double up = 100.0 * stepped.Count(s => s.DropRarity != "") / stepped.Count;
                TestBase.AssertTrue(up > 1.3 && up < 2.7 && stepped.Any(s => s.DropRarity == "Common" && s.Rarity == "Uncommon"),
                    $"2% step up into locked rarities with {find} magic find ({up:0.00}%)", ref run, ref passed, ref failed);
            }

            // Certain steps: a Common at level 1 climbs all five locked tiers.
            var upRule = GameConfiguration.Instance.LootSystem.ItemGeneration;
            var savedRule = upRule.RarityRollUp;
            upRule.RarityRollUp = new RollUpRule(1, 1, 5);
            try
            {
                TestBase.AssertTrue(Roll(1, 1, 0, true, 20).All(s => s.DropRarity == "Common" && s.Rarity == "Mythic"),
                    "the step-up can climb from Common to Mythic at level 1", ref run, ref passed, ref failed);
            }
            finally { upRule.RarityRollUp = savedRule; }

            var odds = With(rows, () => LootRarityProcessor.GetRollDistribution(cache, 100, 100, 100));
            TestBase.AssertTrue(Math.Abs(odds.Sum(o => o.FirstRollPercent) - 100) < 1e-6 && Math.Abs(odds.Sum(o => o.FinalPercent) - 100) < 1e-6,
                "preview odds sum to 100", ref run, ref passed, ref failed);
            TestBase.AssertTrue(Math.Abs(odds[5].FirstRollPercent - 0.336) < 0.001 && Math.Abs(odds[5].FinalPercent - 0.355) < 0.001,
                $"preview Mythic odds ({odds[5].FirstRollPercent:0.000}% / {odds[5].FinalPercent:0.000}%)", ref run, ref passed, ref failed);
        }
    }
}
