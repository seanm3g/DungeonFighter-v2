using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
namespace RPGGame
{
    /// <summary>
    /// Simplified dungeon manager using environmental effect registry
    /// Replaces the original DungeonManager with cleaner, more maintainable code
    /// </summary>
    public class DungeonManagerWithRegistry
    {
        private readonly Random random = RandomUtility.Ambient;
        private readonly EnvironmentalEffectRegistry environmentalRegistry;
        private List<DungeonData>? allDungeons = null;

        public DungeonManagerWithRegistry()
        {
            this.environmentalRegistry = new EnvironmentalEffectRegistry();
        }

        /// <summary>
        /// Loads all dungeons from Dungeons.json file (public for Action Lab seeded dungeon tooling).
        /// </summary>
        /// <returns>List of all available dungeons</returns>
        public List<DungeonData> LoadAllDungeons()
        {
            if (allDungeons != null) return allDungeons;

            try
            {
                // Use FileManager to get the correct path (handles multiple possible locations)
                string jsonPath = FileManager.GetGameDataFilePath("Dungeons.json");
                string jsonContent = File.ReadAllText(jsonPath);
                allDungeons = JsonSerializer.Deserialize<List<DungeonData>>(jsonContent) ?? new List<DungeonData>();
                if (allDungeons.Count == 0)
                    allDungeons = CreateFallbackDungeons();
                return allDungeons;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading dungeons: {ex.Message}");
                // Return fallback dungeons if loading fails
                allDungeons = CreateFallbackDungeons();
                return allDungeons;
            }
        }

        /// <summary>
        /// Creates fallback dungeons when loading fails
        /// </summary>
        private List<DungeonData> CreateFallbackDungeons()
        {
            return new List<DungeonData>
            {
                new DungeonData { name = "Ancient Forest", theme = "Forest", minLevel = 1, maxLevel = 100, possibleEnemies = new List<string> { "Goblin", "Wolf", "Bear" } },
                new DungeonData { name = "Lava Caves", theme = "Lava", minLevel = 2, maxLevel = 100, possibleEnemies = new List<string> { "Fire Elemental", "Lava Golem" } },
                new DungeonData { name = "Haunted Crypt", theme = "Crypt", minLevel = 3, maxLevel = 100, possibleEnemies = new List<string> { "Skeleton", "Zombie", "Wraith" } }
            };
        }

        /// <summary>
        /// Headless sims (DUNGEONSIM): when set, level-banded regions offer every dungeon at this level instead of a
        /// random level inside the band, so a run measures exactly the level it was asked for.
        /// </summary>
        public static int? HeadlessFixedDungeonLevel { get; set; }

        /// <summary>
        /// Headless playthroughs (DUNGEONSIM / PLAYTODEATH bots): offer level-banded dungeons at hero level -1..+1
        /// clamped into the band, as before 2026-11-21, so sim numbers stay comparable. Players get a random level
        /// anywhere in the region's band instead.
        /// </summary>
        public static bool HeadlessHeroRelativeBandLevels => System.Threading.Volatile.Read(ref heroRelativeBandDepth) > 0;

        private static int heroRelativeBandDepth;

        /// <summary>Turns on <see cref="HeadlessHeroRelativeBandLevels"/> until the returned scope is disposed (nests; safe across parallel runs).</summary>
        public static IDisposable BeginHeadlessHeroRelativeBandLevels()
        {
            System.Threading.Interlocked.Increment(ref heroRelativeBandDepth);
            return new HeroRelativeBandScope();
        }

        private sealed class HeroRelativeBandScope : IDisposable
        {
            private int disposed;
            public void Dispose()
            {
                if (System.Threading.Interlocked.Exchange(ref disposed, 1) == 0)
                    System.Threading.Interlocked.Decrement(ref heroRelativeBandDepth);
            }
        }

        /// <summary>One region visit's offer: the picked dungeon rows and their rolled levels.</summary>
        private sealed class BandOffer
        {
            public WeakReference<Character> Player = null!;
            public string RegionId = "";
            public List<(DungeonData Data, int Level)> Picks = new();
        }

        private BandOffer? bandOffer;

        /// <summary>
        /// Drops the current region visit's offer so the next <see cref="RegenerateDungeons"/> rolls new dungeons and
        /// levels (called when a dungeon run starts; travelling to another region also starts a new offer).
        /// </summary>
        public void InvalidateDungeonOffer() => bandOffer = null;

        /// <summary>
        /// Regenerates available dungeons based on the current difficulty anchor using Dungeons.json.
        /// Randomly selects 3 dungeons (scaled to the anchor ±1), then appends a "custom difficulty" option
        /// and a "reset to default level" option. The anchor is a stored custom level, or the hero's level.
        /// </summary>
        /// <param name="player">The player character</param>
        /// <param name="availableDungeons">List to populate with available dungeons</param>
        public void RegenerateDungeons(Character player, List<Dungeon> availableDungeons)
        {
            availableDungeons.Clear();
            int playerLevel = player.Level;
            int anchorLevel = DungeonLevelMath.ResolveSelectionAnchorLevel(playerLevel, player.DungeonDifficultyAnchorLevel);
            
            // Load all dungeons from Dungeons.json
            var allDungeons = LoadAllDungeons();

            // Region travel: offer dungeons whose theme is in this region's linked pool (not only the primary Theme).
            var currentRegion = new TravelRegionCatalog().GetRegionForCharacter(player);
            var themePool = currentRegion.ResolveLinkedDungeonThemePool().ToList();
            var regionDungeons = allDungeons
                .Where(dungeon => themePool.Any(theme =>
                    string.Equals(dungeon.theme, theme, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (regionDungeons.Count == 0)
                regionDungeons = allDungeons.ToList();
            if (regionDungeons.Count == 0)
                regionDungeons = CreateFallbackDungeons();

            // Level-banded region: one area per level of the region's band (5 for a 5-level region), drawn from the
            // region's biomes (each once, then repeats), with the levels shuffled across the areas each visit (the
            // hero's level doesn't pick them). The picks hold for the visit: reopening the screen shows the same
            // dungeons until a run starts or the hero travels. Harder dungeons require travelling to a higher region.
            if (currentRegion.HasLevelRange)
            {
                int bandLow = currentRegion.MinLevel;
                int bandHigh = currentRegion.MaxLevel;
                if (HeadlessHeroRelativeBandLevels)
                {
                    bandLow = Math.Clamp(player.Level - 1, currentRegion.MinLevel, currentRegion.MaxLevel);
                    bandHigh = Math.Clamp(player.Level + 1, currentRegion.MinLevel, currentRegion.MaxLevel);
                }

                bool reuse = !HeadlessHeroRelativeBandLevels && HeadlessFixedDungeonLevel == null
                    && bandOffer != null
                    && bandOffer.Player.TryGetTarget(out var offerPlayer) && ReferenceEquals(offerPlayer, player)
                    && string.Equals(bandOffer.RegionId, currentRegion.Id, StringComparison.OrdinalIgnoreCase)
                    && bandOffer.Picks.Count > 0;
                if (!reuse)
                {
                    var picks = new List<(DungeonData Data, int Level)>();
                    var biomes = themePool.Distinct(StringComparer.OrdinalIgnoreCase)
                        .Where(theme => regionDungeons.Any(d => string.Equals(d.theme, theme, StringComparison.OrdinalIgnoreCase)))
                        .ToList();
                    DungeonData PickRow(string theme)
                    {
                        var candidates = regionDungeons
                            .Where(d => string.Equals(d.theme, theme, StringComparison.OrdinalIgnoreCase))
                            .ToList();
                        return candidates[random.Next(candidates.Count)];
                    }

                    if (HeadlessHeroRelativeBandLevels || HeadlessFixedDungeonLevel != null)
                    {
                        // Sims keep the pre-2026-11-30 offer (one dungeon per biome, hero-relative or fixed level)
                        // so their numbers stay comparable.
                        foreach (var theme in biomes)
                        {
                            int rolled = HeadlessFixedDungeonLevel ?? random.Next(bandLow, bandHigh + 1);
                            picks.Add((PickRow(theme), rolled));
                        }
                    }
                    else if (biomes.Count > 0)
                    {
                        // One area per band level (a 5-level region offers 5 areas). Every biome appears once,
                        // the rest repeat biomes, and the levels are shuffled across the areas each visit.
                        var levels = Enumerable.Range(bandLow, bandHigh - bandLow + 1).ToList();
                        var areaThemes = new List<string>(levels.Count);
                        while (areaThemes.Count < levels.Count)
                            areaThemes.AddRange(RandomUtility.Shuffled(biomes, random));
                        areaThemes = areaThemes.Take(levels.Count).ToList();
                        var shuffledLevels = RandomUtility.Shuffled(levels, random).ToList();
                        for (int i = 0; i < areaThemes.Count; i++)
                            picks.Add((PickRow(areaThemes[i]), shuffledLevels[i]));
                    }
                    bandOffer = new BandOffer
                    {
                        Player = new WeakReference<Character>(player),
                        RegionId = currentRegion.Id,
                        Picks = picks
                    };
                }

                foreach (var (data, level) in bandOffer!.Picks)
                {
                    availableDungeons.Add(new Dungeon(
                        data.name,
                        level,
                        level,
                        data.theme,
                        data.possibleEnemies,
                        data.colorOverride,
                        player.CurrentRegionId));
                }
                if (availableDungeons.Count > 0)
                {
                    var byLevel = availableDungeons.OrderBy(d => d.MinLevel).ToList();
                    availableDungeons.Clear();
                    availableDungeons.AddRange(byLevel);
                    return;
                }
            }

            // One entry per slot: cycle a shuffled theme pool so the three picks usually show different themes
            // when the pool has more than one theme and matching dungeon rows exist.
            var shuffledThemes = RandomUtility.Shuffled(themePool, random).ToList();
            var selectedDungeons = new List<DungeonData>(3);
            for (int i = 0; i < 3; i++)
            {
                string slotTheme = shuffledThemes[i % shuffledThemes.Count];
                var candidates = regionDungeons
                    .Where(d => string.Equals(d.theme, slotTheme, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                if (candidates.Count == 0)
                    candidates = regionDungeons;
                if (candidates.Count == 0)
                    continue;
                selectedDungeons.Add(candidates[random.Next(candidates.Count)]);
            }
            
            if (selectedDungeons.Count == 0)
            {
                foreach (var fallback in CreateFallbackDungeons().Take(3))
                    selectedDungeons.Add(fallback);
            }

            // Create Dungeon objects with appropriate level scaling around the difficulty anchor
            // First dungeon: anchor - 1 (easier)
            // Second dungeon: anchor (current difficulty)
            // Third dungeon: anchor + 1 (harder)
            for (int i = 0; i < selectedDungeons.Count; i++)
            {
                var dungeonData = selectedDungeons[i];
                int dungeonLevel = DungeonLevelMath.ResolveDungeonLevelAroundAnchor(anchorLevel, i - 1);
                
                availableDungeons.Add(new Dungeon(
                    dungeonData.name,
                    dungeonLevel,
                    dungeonLevel,
                    dungeonData.theme,
                    dungeonData.possibleEnemies,
                    dungeonData.colorOverride,
                    player.CurrentRegionId
                ));
            }
            
            // Sort the three scaled dungeons by level (lowest to highest)
            var sortedDungeons = availableDungeons.OrderBy(d => d.MinLevel).ToList();
            availableDungeons.Clear();
            availableDungeons.AddRange(sortedDungeons);

            var customTemplate = regionDungeons[random.Next(regionDungeons.Count)];
            availableDungeons.Add(new Dungeon(
                GameConstants.DungeonCustomLevelMenuName,
                Math.Max(RPGGame.GameConstants.MIN_DUNGEON_LEVEL, playerLevel),
                Math.Max(RPGGame.GameConstants.MIN_DUNGEON_LEVEL, playerLevel),
                customTemplate.theme,
                customTemplate.possibleEnemies,
                customTemplate.colorOverride,
                player.CurrentRegionId));

            int defaultLevel = Math.Max(RPGGame.GameConstants.MIN_DUNGEON_LEVEL, playerLevel);
            availableDungeons.Add(new Dungeon(
                GameConstants.DungeonResetDifficultyMenuName,
                defaultLevel,
                defaultLevel,
                string.Empty,
                spawnRegionId: player.CurrentRegionId));
        }

        /// <summary>
        /// Awards loot and XP for dungeon completion (delegates to RewardManager)
        /// </summary>
        /// <param name="player">The player character</param>
        /// <param name="inventory">Player's inventory</param>
        /// <param name="availableDungeons">Available dungeons to determine dungeon level</param>
        public async System.Threading.Tasks.Task AwardLootAndXPAsync(Character player, List<Item> inventory, List<Dungeon> availableDungeons)
        {
            // Determine current dungeon level
            int dungeonLevel = GetCurrentDungeonLevel(player, availableDungeons);
            
            // Delegate to RewardManager
            var rewardManager = new RewardManager();
            await rewardManager.AwardLootAndXPAsync(player, inventory, dungeonLevel);
        }
        
        /// <summary>
        /// Awards loot and XP for dungeon completion and returns the rewards
        /// </summary>
        /// <param name="player">The player character</param>
        /// <param name="inventory">Player's inventory</param>
        /// <param name="availableDungeons">Available dungeons to determine dungeon level</param>
        /// <returns>Tuple containing XP gained, loot received, and level-up information</returns>
        public async System.Threading.Tasks.Task<(int xpGained, Item? lootReceived, List<LevelUpInfo> levelUpInfos)> AwardLootAndXPWithReturnsAsync(Character player, List<Item> inventory, List<Dungeon> availableDungeons)
        {
            // Determine current dungeon level
            int dungeonLevel = GetCurrentDungeonLevel(player, availableDungeons);
            
            // Delegate to RewardManager
            var rewardManager = new RewardManager();
            return await rewardManager.AwardLootAndXPWithReturnsAsync(player, inventory, dungeonLevel);
        }

        /// <summary>
        /// Gets the current dungeon level
        /// </summary>
        private int GetCurrentDungeonLevel(Character player, List<Dungeon> availableDungeons)
        {
            int dungeonLevel = player.Level;
            if (availableDungeons.Count > 0)
            {
                var lastDungeon = availableDungeons.Find(d => d.Rooms.Count > 0);
                if (lastDungeon != null)
                    dungeonLevel = lastDungeon.MinLevel;
            }
            return dungeonLevel;
        }

        // NOTE: RunDungeon method removed - use DungeonRunnerManager.RunDungeon() instead
        // This method was legacy code that used the old DungeonRunner class with chunked text methods

        /// <summary>
        /// Applies environmental debuffs to entities using the effect registry
        /// </summary>
        /// <param name="source">The source of the debuff (usually environment)</param>
        /// <param name="target">The target Actor</param>
        /// <param name="action">The action causing the debuff</param>
        /// <param name="debuffType">Type of debuff to apply</param>
        /// <param name="results">List to add effect messages to</param>
        /// <returns>True if debuff was applied</returns>
        public bool ApplyEnvironmentalDebuff(Actor source, Actor target, Action action, string debuffType, List<string> results)
        {
            // Use the environmental effect registry to apply effects
            return environmentalRegistry.ApplyEnvironmentalEffect(debuffType, target, action, results);
        }
    }
}

