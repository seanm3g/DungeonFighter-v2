using RPGGame.World.DungeonMap;

namespace RPGGame
{
    public class Dungeon
    {
        public string Name { get; private set; }
        public int MinLevel { get; private set; }
        public int MaxLevel { get; private set; }
        public string Theme { get; private set; }
        public List<string> PossibleEnemies { get; private set; }
        public List<Environment> Rooms { get; private set; }
        public ColorOverride? ColorOverride { get; private set; }
        /// <summary>Player region id when the dungeon was generated; used for enemy spawn filtering.</summary>
        public string? SpawnRegionId { get; private set; }
        /// <summary>Seed used for <see cref="Generate"/> when provided; null means non-deterministic.</summary>
        public int? GenerationSeed { get; private set; }
        /// <summary>Automated traversal grid state built at the end of <see cref="Generate"/>.</summary>
        public DungeonTraversalState? TraversalState { get; private set; }
        private Random random;

        /// <summary>
        /// The run seed: every draw of one run of this dungeon (build, rooms, fights, loot) comes from named streams of
        /// it (Codex 11-onchain/randomness.md). Fixed by <see cref="BeginRun"/> when the dungeon is chosen; on chain it
        /// is the VRF output. Null until a run begins.
        /// </summary>
        public ulong? RunSeed { get; private set; }

        /// <summary>
        /// Starts a run: fixes <see cref="RunSeed"/> to <paramref name="seed"/> (the on-chain VRF output), or to one draw
        /// of the current stream (seeded sims replay; interactive play draws from entropy).
        /// </summary>
        public void BeginRun(ulong? seed = null)
        {
            RunSeed = seed ?? (RandomUtility.Current is DfRng d ? d.NextU64() : unchecked((ulong)RandomUtility.Current.NextInt64()));
        }

        /// <summary>
        /// Routes every draw to the run's <paramref name="scope"/> stream (seed' = mix(run seed XOR FNV-1a-64(scope)))
        /// until disposed. Null when no run has begun.
        /// </summary>
        public IDisposable? BeginRunStream(string scope) =>
            RunSeed is ulong seed ? RandomUtility.BeginSeededScope(DfRng.Stream(seed, scope)) : null;

        public Dungeon(string name, int minLevel, int maxLevel, string theme, List<string>? possibleEnemies = null, ColorOverride? colorOverride = null, string? spawnRegionId = null, int? generationSeed = null)
        {
            GenerationSeed = generationSeed;
            random = generationSeed.HasValue ? new RPGGame.DfRng(generationSeed.Value) : RandomUtility.Ambient;
            Name = name;
            MinLevel = minLevel;
            MaxLevel = maxLevel;
            Theme = theme;
            PossibleEnemies = possibleEnemies ?? new List<string>();
            Rooms = new List<Environment>();
            ColorOverride = colorOverride;
            SpawnRegionId = spawnRegionId;
            TraversalState = null;
        }

        public void Generate()
        {
            // A dungeon builds from its run's "dungeon" stream; without a run, from a sub-stream of the current one.
            using var buildStream = GenerationSeed.HasValue ? null
                : BeginRunStream("dungeon") ?? RandomUtility.BeginSubStream("dungeon");
            Rooms.Clear();
            TraversalState = null;

            if (string.Equals(Name, GameConstants.TrainingGroundDungeonName, StringComparison.OrdinalIgnoreCase))
            {
                var room = new Environment(
                    name: GameConstants.TrainingGroundDungeonName,
                    description: "A practice yard with a lone training dummy. Strike freely—nothing here can end your journey.",
                    isHostile: true,
                    theme: "Generic");
                var dummy = new Enemy(
                    name: GameConstants.TrainingDummyEnemyName,
                    level: 1,
                    maxHealth: GameConstants.TrainingDummyMaxHealth,
                    damage: GameConstants.TrainingDummyDamage,
                    armor: 0,
                    attackSpeed: GameConstants.TrainingDummyBaseAttackSpeedSeconds,
                    PrimaryAttribute.Strength,
                    isLiving: true,
                    EnemyArchetype.Knight,
                    useDirectStats: true);
                PreWeaponTrainingFlow.SetTrainingDummyActions(dummy);
                room.GetEnemies().Add(dummy);
                Rooms.Add(room);
                TraversalState = DungeonMapGenerator.Generate(Rooms, random, trainingGround: true);
                return;
            }

            TravelRegion? spawnRegion = null;
            if (!string.IsNullOrWhiteSpace(SpawnRegionId))
                spawnRegion = new TravelRegionCatalog().GetById(SpawnRegionId);

            try
            {
                // Use TuningConfig for dungeon scaling
                var dungeonScaling = GameConfiguration.Instance.DungeonScaling;
                var dungeonConfig = GameCoordinator.GetDungeonGenerationConfig();
                
                // Room count grows smoothly with level: the fractional part is a chance of one more room.
                int roomCount = dungeonScaling.RollRoomCount(MinLevel, random);

                bool hasHostileRoom = false; // Track if we've generated at least one hostile room

            for (int i = 0; i < roomCount; i++)
            {
                Environment? room = null;
                try
                {
                    // Determine room type and difficulty
                    // The last room is always hostile: it holds the dungeon's Demon.
                    bool isHostile;
                    if (i == roomCount - 1 && (AffixFeatures.Demon || !hasHostileRoom))
                    {
                        isHostile = true;
                    }
                    else
                    {
                        isHostile = random.Chance(dungeonConfig.hostileRoomChance);
                    }
                    
                    if (isHostile)
                    {
                        hasHostileRoom = true;
                    }
                    
                    int roomLevel = random.Next(MinLevel, MaxLevel + 1);

                    // Use RoomGenerator to create theme-appropriate rooms
                    try
                    {
                        room = RoomGenerator.GenerateRoom(Theme, roomLevel, isHostile, random);
                    }
                    catch (Exception ex)
                    {
                        // Log error but continue with fallback
                        if (GameConfiguration.IsDebugEnabled)
                        {
                            System.Console.WriteLine($"RoomGenerator.GenerateRoom failed for {Theme} room {i}: {ex.Message}");
                        }
                        room = null; // Will trigger fallback below
                    }
                    
                    if (room == null)
                    {
                        // Fallback: create a basic room if RoomGenerator fails
                        room = new Environment(
                            name: $"{Theme} Room",
                            description: $"A {Theme.ToLower()} room.",
                            isHostile: isHostile,
                            theme: Theme
                        );
                    }

                    // Generate enemies with scaled levels and dungeon-specific enemy list
                    // Pass dungeon level bounds to ensure enemy levels stay within range
                    try
                    {
                        var spawnCtx = EnemySpawnFilter.BuildSpawnContext(room, SpawnRegionId, Theme);
                        room.GenerateEnemies(roomLevel, PossibleEnemies, MinLevel, MaxLevel, spawnCtx, spawnRegion, random);
                    }
                    catch (Exception ex)
                    {
                        // Log error but continue - room will be added without enemies if needed
                        if (GameConfiguration.IsDebugEnabled)
                        {
                            System.Console.WriteLine($"GenerateEnemies failed for room {i}: {ex.Message}");
                        }
                    }
                    
                    Rooms.Add(room);
                }
                catch (Exception ex)
                {
                    // If room creation completely fails, try to create a minimal fallback room
                    if (GameConfiguration.IsDebugEnabled)
                    {
                        System.Console.WriteLine($"Room generation failed for room {i}: {ex.Message}");
                    }
                    
                    // Try to create a minimal fallback room
                    try
                    {
                        int roomLevel = random.Next(MinLevel, MaxLevel + 1);
                        var fallbackRoom = new Environment(
                            name: $"{Theme} Room {i + 1}",
                            description: $"A {Theme.ToLower()} room.",
                            isHostile: true,
                            theme: Theme
                        );
                        try
                        {
                            var spawnCtx = EnemySpawnFilter.BuildSpawnContext(fallbackRoom, SpawnRegionId, Theme);
                            fallbackRoom.GenerateEnemies(roomLevel, PossibleEnemies, MinLevel, MaxLevel, spawnCtx, spawnRegion, random);
                        }
                        catch
                        {
                            // Room will be added even without enemies
                        }
                        Rooms.Add(fallbackRoom);
                        hasHostileRoom = true;
                    }
                    catch
                    {
                        // If even the fallback fails, continue to next room
                        // The final fallback at the end will ensure at least one room
                    }
                }
            }
            }
            catch (Exception)
            {
                // If initialization or generation fails completely, ensure we still create at least one room
            }
            
            // Final fallback: if no rooms were generated, create at least one
            if (Rooms.Count == 0)
            {
                try
                {
                    int roomLevel = random.Next(MinLevel, MaxLevel + 1);
                    var fallbackRoom = new Environment(
                        name: $"{Theme} Room",
                        description: $"A {Theme.ToLower()} room.",
                        isHostile: true,
                        theme: Theme
                    );
                    var spawnCtx = EnemySpawnFilter.BuildSpawnContext(fallbackRoom, SpawnRegionId, Theme);
                    fallbackRoom.GenerateEnemies(roomLevel, PossibleEnemies, MinLevel, MaxLevel, spawnCtx, spawnRegion, random);
                    Rooms.Add(fallbackRoom);
                }
                catch (Exception)
                {
                    // Even the fallback failed - create a minimal room without enemies
                    var minimalRoom = new Environment(
                        name: $"{Theme} Room",
                        description: $"A {Theme.ToLower()} room.",
                        isHostile: true,
                        theme: Theme
                    );
                    Rooms.Add(minimalRoom);
                }
            }

            if (Rooms.Count > 1 && GameConfiguration.Instance.DungeonScaling?.BossMergesRoom == true)
                MergeBossRoom(Rooms[^1]);
            CapFights(Rooms, GameConfiguration.Instance.DungeonScaling?.GetMaxFights(MinLevel) ?? 0);
            // Every dungeon's last enemy is its boss and always carries the boss prefix (Demon): the final room's
            // highest-level enemy, moved to the end of the room so it is fought last (even without the boss merge,
            // and in single-room dungeons).
            if (Rooms.Count > 0)
            {
                var finalEnemies = Rooms[^1].GetEnemies();
                var boss = finalEnemies.OrderByDescending(e => e.Level).FirstOrDefault();
                if (boss != null && !ReferenceEquals(finalEnemies[^1], boss))
                {
                    finalEnemies.Remove(boss);
                    finalEnemies.Add(boss);
                }
                EnemyPrefixRoller.ApplyBossPrefix(boss);
                // The Demon: the dungeon's signature kit, region affix a rank up, dungeon affix and a second phase.
                if (boss != null && AffixFeatures.Demon)
                {
                    boss.MarkAsFinalBoss();
                    EnemyAffixRuntime.MakeDemon(boss, Theme, spawnRegion);
                }
            }

            if (Rooms.Count > 0)
                TraversalState = DungeonMapGenerator.Generate(Rooms, random, trainingGround: false);
        }

        /// <summary>
        /// Drops enemies until the dungeon has at most <paramref name="maxFights"/> (0 = no cap). The final room keeps
        /// its enemies (the boss); earlier rooms lose extras first (a room keeps one while it can), then whole rooms'
        /// enemies, front to back.
        /// </summary>
        public static void CapFights(List<Environment> rooms, int maxFights)
        {
            if (maxFights <= 0 || rooms.Count == 0)
                return;
            int total = rooms.Sum(r => r.GetEnemies().Count);
            var earlier = rooms.Take(rooms.Count - 1).ToList();
            foreach (var room in earlier)
            {
                var enemies = room.GetEnemies();
                while (total > maxFights && enemies.Count > 1)
                {
                    enemies.RemoveAt(enemies.Count - 1);
                    total--;
                }
            }
            foreach (var room in earlier)
            {
                var enemies = room.GetEnemies();
                while (total > maxFights && enemies.Count > 0)
                {
                    enemies.RemoveAt(enemies.Count - 1);
                    total--;
                }
            }
        }

        /// <summary>
        /// The final (Boss) room's enemies become one boss that runs all their mechanics in one sequence
        /// (<see cref="Enemy.AbsorbAsBoss"/>). The highest-level enemy leads; the room keeps one enemy.
        /// </summary>
        private static void MergeBossRoom(Environment room)
        {
            var enemies = room.GetEnemies();
            if (enemies.Count < 2)
                return;
            var boss = enemies.OrderByDescending(e => e.Level).First();
            var scaling = GameConfiguration.Instance.DungeonScaling;
            boss.AbsorbAsBoss(enemies, scaling?.BossDamageMultiplier ?? 1.0, scaling?.BossHealthMultiplier ?? 1.0);
            enemies.RemoveAll(e => !ReferenceEquals(e, boss));
        }

        /// <summary>
        /// Builds or rebuilds <see cref="TraversalState"/> from the current <see cref="Rooms"/> list.
        /// </summary>
        public void EnsureTraversalState(bool trainingGround = false)
        {
            if (Rooms == null || Rooms.Count == 0)
            {
                TraversalState = null;
                return;
            }

            TraversalState = DungeonMapGenerator.Generate(Rooms, random, trainingGround);
        }

        /// <summary>
        /// Scales the dungeon level up by the specified amount
        /// Used for dynamic difficulty adjustment (e.g., when player one-shots enemies)
        /// </summary>
        /// <param name="levelIncrease">The amount to increase the dungeon level (default: 1)</param>
        public void ScaleLevelUp(int levelIncrease = 1)
        {
            MinLevel = Math.Min(MinLevel + levelIncrease, GameConstants.MAX_DUNGEON_LEVEL);
            MaxLevel = Math.Min(MaxLevel + levelIncrease, GameConstants.MAX_DUNGEON_LEVEL);
        }
    }
}
