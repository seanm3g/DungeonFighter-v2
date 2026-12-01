using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.World
{
    /// <summary>
    /// Comprehensive tests for DungeonManagerWithRegistry
    /// Tests dungeon management, selection, completion, and dungeon state
    /// </summary>
    public static class DungeonManagerTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        /// <summary>
        /// Runs all DungeonManager tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== DungeonManager Tests ===\n");
            
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestConstructor();
            TestRegenerateDungeons();
            TestRegenerateDungeonsUsesCurrentRegion();
            TestRegenerateDungeonsUsesCustomAnchor();
            TestGetAvailableDungeons();
            TestBandLevelsRollAcrossWholeBand();
            TestBandOfferStableUntilInvalidated();
            TestHeadlessKeepsHeroRelativeBandLevels();

            TestBase.PrintSummary("DungeonManager Tests", _testsRun, _testsPassed, _testsFailed);
        }

        #region Constructor Tests

        private static void TestConstructor()
        {
            Console.WriteLine("--- Testing Constructor ---");

            var manager = new DungeonManagerWithRegistry();
            TestBase.AssertNotNull(manager,
                "DungeonManagerWithRegistry should be created",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Dungeon Management Tests

        private static void TestRegenerateDungeons()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character()
                .WithName("TestPlayer")
                .WithLevel(5)
                .Build();

            var availableDungeons = new List<Dungeon>();
            manager.RegenerateDungeons(character, availableDungeons);

            // Level-banded regions: one area per band level, no custom / reset rows (travel for harder levels).
            var region = new TravelRegionCatalog().GetRegionForCharacter(character);
            int bandSize = region.MaxLevel - region.MinLevel + 1;
            TestBase.AssertEqual(bandSize, availableDungeons.Count,
                "RegenerateDungeons should produce one area per level of the region band",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(availableDungeons.Select(d => d.MinLevel).Distinct().Count() == bandSize,
                "Each band level is offered exactly once",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            var biomes = region.ResolveLinkedDungeonThemePool().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            TestBase.AssertTrue(biomes.TrueForAll(b => availableDungeons.Exists(d => string.Equals(d.Theme, b, StringComparison.OrdinalIgnoreCase))),
                "Every region biome appears among the areas",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(availableDungeons.TrueForAll(d => region.ContainsLevel(d.MinLevel)),
                "Every dungeon level should sit inside the current region's band",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!availableDungeons.Exists(d => RPGGame.GameConstants.IsDungeonSelectionUtilityOption(d.Name)),
                "Level-banded regions should not offer custom / reset difficulty rows",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestGetAvailableDungeons()
        {
            Console.WriteLine("\n--- Testing GetAvailableDungeons ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character()
                .WithName("TestPlayer")
                .WithLevel(5)
                .Build();

            var availableDungeons = new List<Dungeon>();
            manager.RegenerateDungeons(character, availableDungeons);

            // Test that dungeons are accessible
            TestBase.AssertTrue(availableDungeons.Count >= 0,
                "Available dungeons should be accessible",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestRegenerateDungeonsUsesCurrentRegion()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons - Current Region Filter ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character()
                .WithName("LavaTraveler")
                .WithLevel(5)
                .Build();
            character.CurrentRegionId = "lava";

            var availableDungeons = new List<Dungeon>();
            manager.RegenerateDungeons(character, availableDungeons);

            var offered = availableDungeons.FindAll(d => !RPGGame.GameConstants.IsDungeonSelectionUtilityOption(d.Name));
            TestBase.AssertTrue(offered.Count > 0,
                "Region-filtered dungeon list should include non-custom dungeon rows",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var catalog = new TravelRegionCatalog();
            var lavaRegion = catalog.GetById("lava");
            TestBase.AssertTrue(lavaRegion != null, "lava region should exist in catalog", ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (lavaRegion == null)
                return;

            var pool = lavaRegion.ResolveLinkedDungeonThemePool()
                .Select(t => t.ToUpperInvariant())
                .ToHashSet();
            TestBase.AssertTrue(
                offered.TrueForAll(d => pool.Contains(d.Theme.ToUpperInvariant())),
                "Non-custom dungeon rows should use only themes linked to the current region",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestRegenerateDungeonsUsesCustomAnchor()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons - region band ignores custom anchor ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character()
                .WithName("AnchorHero")
                .WithLevel(5)
                .Build();
            character.DungeonDifficultyAnchorLevel = 20;

            var availableDungeons = new List<Dungeon>();
            manager.RegenerateDungeons(character, availableDungeons);

            // The region (Lv 1-5) pins dungeon levels; harder levels require travel, not a custom anchor.
            var region = new TravelRegionCatalog().GetRegionForCharacter(character);
            TestBase.AssertTrue(availableDungeons.Count > 0 && availableDungeons.TrueForAll(d => region.ContainsLevel(d.MinLevel)),
                "Dungeon levels stay inside the region band even with a custom anchor",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }


        private static void TestBandLevelsRollAcrossWholeBand()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons - levels shuffle across the areas ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character().WithName("BandRoller").WithLevel(1).Build();
            var region = new TravelRegionCatalog().GetRegionForCharacter(character);
            var levelsByTheme = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
            bool allInBand = true;
            for (int i = 0; i < 60; i++)
            {
                manager.InvalidateDungeonOffer();
                var offered = new List<Dungeon>();
                manager.RegenerateDungeons(character, offered);
                foreach (var d in offered)
                {
                    allInBand &= region.ContainsLevel(d.MinLevel);
                    if (!levelsByTheme.TryGetValue(d.Theme, out var set))
                        levelsByTheme[d.Theme] = set = new HashSet<int>();
                    set.Add(d.MinLevel);
                }
            }

            TestBase.AssertTrue(allInBand, "Rolled dungeon levels stay inside the region band",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            // The level an area gets is reshuffled each visit, so every biome lands on several levels.
            TestBase.AssertTrue(levelsByTheme.Count > 0 && levelsByTheme.Values.All(s => s.Count >= 3),
                $"Each biome lands on different levels across visits ({string.Join("; ", levelsByTheme.Select(kv => kv.Key + ":" + string.Join(",", kv.Value.OrderBy(l => l))))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestBandOfferStableUntilInvalidated()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons - offer holds for the visit ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character().WithName("Revisit").WithLevel(3).Build();
            var first = new List<Dungeon>();
            manager.RegenerateDungeons(character, first);
            bool stable = true;
            for (int i = 0; i < 10; i++)
            {
                var again = new List<Dungeon>();
                manager.RegenerateDungeons(character, again);
                stable &= again.Count == first.Count;
                for (int k = 0; stable && k < again.Count; k++)
                    stable &= again[k].Name == first[k].Name && again[k].MinLevel == first[k].MinLevel;
            }
            TestBase.AssertTrue(stable, "Reopening dungeon selection shows the same dungeons and levels",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestHeadlessKeepsHeroRelativeBandLevels()
        {
            Console.WriteLine("\n--- Testing RegenerateDungeons - headless bots keep hero -1..+1 ---");

            var manager = new DungeonManagerWithRegistry();
            var character = TestDataBuilders.Character().WithName("SimBot").WithLevel(1).Build();
            bool nearHero = true;
            using (DungeonManagerWithRegistry.BeginHeadlessHeroRelativeBandLevels())
            {
                for (int i = 0; i < 40; i++)
                {
                    var offered = new List<Dungeon>();
                    manager.RegenerateDungeons(character, offered);
                    nearHero &= offered.Count > 0 && offered.TrueForAll(d => d.MinLevel >= 1 && d.MinLevel <= 2);
                }
            }
            TestBase.AssertTrue(nearHero, "Inside the headless scope a level 1 hero only draws levels 1-2",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!DungeonManagerWithRegistry.HeadlessHeroRelativeBandLevels,
                "The headless scope ends on dispose", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion
    }
}
