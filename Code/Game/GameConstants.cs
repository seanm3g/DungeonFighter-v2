using System.IO;

namespace RPGGame
{
    /// <summary>
    /// Centralized constants for the game
    /// Eliminates duplication of hardcoded strings and paths across the codebase
    /// </summary>
    public static class GameConstants
    {
        // Level bounds
        public const int MAX_CHARACTER_LEVEL = 100;
        public const int MIN_CHARACTER_LEVEL = 1;
        public const int MAX_DUNGEON_LEVEL = 100;
        public const int MIN_DUNGEON_LEVEL = 1;

        public const int DISPLAY_BUFFER_MAX_LINES = 50000; // Large buffer to preserve all test output and allow full scrolling

        // Combo amplifier (AMP) curve defaults, used when CombatConfig values are zero
        public const double COMBO_AMPLIFIER_MAX = 2.0;
        public const int COMBO_AMPLIFIER_MAX_TECH = 110;
        /// <summary>INT below max where AMP finishes the last linear step to <see cref="COMBO_AMPLIFIER_MAX"/>.</summary>
        public const int COMBO_AMPLIFIER_KNEE_TECH_OFFSET = 11;
        /// <summary>AMP at the knee TECH (max − offset); last segment ramps knee → max.</summary>
        public const double COMBO_AMPLIFIER_KNEE_AMP_DELTA = 0.02;
        /// <summary>Power exponent for the slow early/mid INT AMP ramp (0 → knee).</summary>
        public const double COMBO_AMPLIFIER_CURVE_EXPONENT = 1.1;

        // File and Directory Constants
        public const string GameDataDirectory = "GameData";
        public const string SaveDirectory = "Saves";
        
        // JSON File Names
        public const string ActionsJson = "Actions.json";
        public const string EnemiesJson = "Enemies.json";
        public const string ArmorJson = "Armor.json";
        public const string WeaponsJson = "Weapons.json";
        public const string FlavorTextJson = "FlavorText.json";
        public const string TuningConfigJson = "TuningConfig.json";
        public const string GameSettingsJson = "GameSettings.json";
        public const string StatBonusesJson = "StatBonuses.json";
        public const string ModificationsJson = "Modifications.json";
        /// <summary>Quality / Material / Adjective prefix rows merged into loot with <see cref="ModificationsJson"/> at runtime.</summary>
        public const string PrefixMaterialQualityJson = "PrefixMaterialQuality.json";
        public const string TierDistributionJson = "TierDistribution.json";
        public const string DungeonConfigJson = "DungeonConfig.json";
        public const string RoomsJson = "Rooms.json";
        public const string DungeonsJson = "Dungeons.json";
        public const string RegionsJson = "Regions.json";
        public const string ItemModsJson = "ItemMods.json";
        public const string RarityTableJson = "RarityTable.json";
        public const string TravelEventsJson = "TravelEvents.json";
        /// <summary>CLASS ACTIONS sheet pull → class tier / path → combo action unlocks.</summary>
        public const string ClassActionsJson = "ClassActions.json";
        /// <summary>Class skill trees: Skill Point spend nodes, prereqs, and effect payloads.</summary>
        public const string SkillTreesJson = "SkillTrees.json";
        /// <summary>CONSUMABLES sheet pull → room-search food and potion definitions.</summary>
        public const string ConsumablesJson = "Consumables.json";
        public const string TriggersJson = "Triggers.json";
        /// <summary>MATERIAL BUILDS sheet pull → material-set synthesis / convert / feed rows.</summary>
        public const string MaterialBuildsJson = "MaterialBuilds.json";
        public const string CharmsJson = "Charms.json";
        public const string CharacterSaveJson = "character_save.json";
        /// <summary>Tombstone save for legacy single-slot flow when the hero dies (not loadable).</summary>
        public const string CharacterSaveDeadJson = "character_save_dead.json";
        
        // Common File Paths
        public static readonly string[] PossibleGameDataPaths = {
            // Relative to current working directory (most common case)
            Path.Combine(Directory.GetCurrentDirectory(), "..", GameDataDirectory),
            Path.Combine(Directory.GetCurrentDirectory(), GameDataDirectory),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", GameDataDirectory),
            
            // Relative to executable directory
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, GameDataDirectory),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", GameDataDirectory),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", GameDataDirectory),
            
            // Project root GameData (preferred: Code\bin\Debug\net8.0 -> project root)
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", GameDataDirectory),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", GameDataDirectory),
            // Common project structure variations
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", GameDataDirectory),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", GameDataDirectory),
            
            // Legacy paths for backward compatibility
            GameDataDirectory,
            Path.Combine("..", GameDataDirectory),
            Path.Combine("..", "..", GameDataDirectory)
        };
        
        // UI Constants - Now configurable via TuningConfig.UICustomization
        public static string MenuSeparator => GameConfiguration.Instance.UICustomization.MenuSeparator;
        public static string SubMenuSeparator => GameConfiguration.Instance.UICustomization.SubMenuSeparator;
        public static string InvalidChoiceMessage => GameConfiguration.Instance.UICustomization.InvalidChoiceMessage;
        public static string PressAnyKeyMessage => GameConfiguration.Instance.UICustomization.PressAnyKeyMessage;
        
        // Separator Constants - Standardized separator lines for consistent UI formatting
        /// <summary>
        /// Standard length for separator lines (matches TuningConfig.json menuSeparator length)
        /// </summary>
        public const int StandardSeparatorLength = 42;
        
        /// <summary>
        /// Generates a separator line of the standard length using the specified character
        /// </summary>
        /// <param name="character">The character to use for the separator (default: '=')</param>
        /// <returns>A string of StandardSeparatorLength characters</returns>
        public static string GetSeparator(char character = '=')
        {
            return new string(character, StandardSeparatorLength);
        }
        
        /// <summary>
        /// Generates a separator line of the standard length using equals signs
        /// This is the primary separator used throughout the game UI
        /// </summary>
        public static string StandardSeparator => GetSeparator('=');
        
        /// <summary>
        /// Generates a separator line of the standard length using dashes
        /// Used for sub-menu separators
        /// </summary>
        public static string StandardDashSeparator => GetSeparator('-');
        
        // Game Constants
        public const int DefaultLevel = 1;
        public const int DefaultHealth = 100;
        public const int DefaultMana = 50;
        public const int MaxLevel = 100;
        public const int MinTier = 1;
        public const int MaxTier = 5;

        /// <summary>
        /// Dungeon selection list row that prompts for an arbitrary dungeon level (must match dungeon regeneration).
        /// </summary>
        public const string DungeonCustomLevelMenuName = "Custom difficulty";

        /// <summary>
        /// Dungeon selection list row that clears a custom difficulty anchor and restores the hero's level.
        /// </summary>
        public const string DungeonResetDifficultyMenuName = "Reset to default level";

        /// <summary>
        /// True for dungeon-selection rows that are menu commands rather than enterable dungeons.
        /// </summary>
        public static bool IsDungeonSelectionUtilityOption(string? name) =>
            name == DungeonCustomLevelMenuName || name == DungeonResetDifficultyMenuName;

        /// <summary>Legacy/default character region. Matches the Ancient Forest entry in Regions.json.</summary>
        public const string DefaultRegionId = "forest";

        /// <summary>Pre-weapon tutorial dungeon (not listed in Dungeons.json).</summary>
        public const string TrainingGroundDungeonName = "Training Ground";

        /// <summary>Fixed opponent in the pre-weapon Training Ground.</summary>
        public const string TrainingDummyEnemyName = "Training Dummy";

        /// <summary>Forced baseline action used by the pre-weapon Training Ground tutorial.</summary>
        public const string TrainingGroundTutorialActionName = "PUNCH";

        public const int TrainingDummyMaxHealth = 9; // playtest 2026-11-18: survives the early beats (hit, combo, its own counters); the last scripted crit finishes it
        public const int TrainingDummyDamage = 1;

        /// <summary>Direct-stat dummy: <see cref="Enemy.GetTotalAttackSpeed"/> seconds baseline (scaled by action length in combat).</summary>
        public const double TrainingDummyBaseAttackSpeedSeconds = 8.0;

        /// <summary>Pre-weapon Training Ground: multiply normal combat log delays by this factor (2 = twice as long as default pacing).</summary>
        public const double TutorialCombatDelayMultiplier = 2.0;

        /// <summary>Live sequence HUD beat gap vs combat-log <c>MessageDelayMs</c> (1.5 = 50% slower).</summary>
        public const double SequenceHudDelayMultiplier = 1.5;

        /// <summary>
        /// Action board playback speed relative to the combat speed setting (0.5 = half speed at 1x).
        /// Scales HUD beats and board animations only; combat-log text pacing is unchanged.
        /// </summary>
        public const double ActionBoardSpeed = 1.0;

        /// <summary>
        /// Center-panel lines (room entry, exploration, prompts, status lines) type in at about this many ms per
        /// character at 1x, split sentence → word → character like the F7 narrative log.
        /// </summary>
        public const int TextRevealMsPerChar = 12;

        /// <summary>F7 narrative combat-log typewriter delay per character at battle start (ms).</summary>
        public const int NarrativeCharRevealMs = 3;

        /// <summary>Add 1ms to narrative char delay every this many characters typed in the battle.</summary>
        public const int NarrativeCharRevealRampChars = 200;

        /// <summary>Ceiling for F7 narrative char delay after rhythm + pacing ramp (ms).</summary>
        public const int NarrativeCharRevealMaxMs = 40;

        /// <summary>Pause between F7 narrative sentences (ms).</summary>
        public const int NarrativeSentencePauseMs = 250;

        /// <summary>
        /// Target wall time (ms) for typing the full open F7 narrative paragraph (char delays only;
        /// sentence pauses are additive on top). Subdivided equally sentence → word → character.
        /// </summary>
        public const int NarrativeParagraphTargetMs = 8000;
        
        // Combat Constants
        public const double DefaultNarrativeBalance = 0.5;
        public const double DefaultCombatSpeed = 0.5;
        public const double MinNarrativeBalance = 0.0;
        public const double MaxNarrativeBalance = 1.0;
        public const double MinCombatSpeed = 0.1;
        public const double MaxCombatSpeed = 2.0;
        
        // Item Constants - Now configurable via TuningConfig.UICustomization
        public static string BasicGearPrefix => "Basic";
        public static string LegendaryPrefix => GameConfiguration.Instance.UICustomization.RarityPrefixes.Legendary;
        public static string EpicPrefix => GameConfiguration.Instance.UICustomization.RarityPrefixes.Epic;
        public static string RarePrefix => GameConfiguration.Instance.UICustomization.RarityPrefixes.Rare;
        public static string UncommonPrefix => GameConfiguration.Instance.UICustomization.RarityPrefixes.Uncommon;
        public static string CommonPrefix => GameConfiguration.Instance.UICustomization.RarityPrefixes.Common;
        
        // Action Constants - Now configurable via TuningConfig.UICustomization
        public static string BasicAttackName => GameConfiguration.Instance.UICustomization.ActionNames.BasicAttackName;
        public static string DefaultActionDescription => GameConfiguration.Instance.UICustomization.ActionNames.DefaultActionDescription;
        
        // Error Messages - Now configurable via TuningConfig.UICustomization
        public static string FileNotFoundError => GameConfiguration.Instance.UICustomization.ErrorMessages.FileNotFoundError;
        public static string JsonDeserializationError => GameConfiguration.Instance.UICustomization.ErrorMessages.JsonDeserializationError;
        public static string InvalidDataError => GameConfiguration.Instance.UICustomization.ErrorMessages.InvalidDataError;
        public static string SaveError => GameConfiguration.Instance.UICustomization.ErrorMessages.SaveError;
        public static string LoadError => GameConfiguration.Instance.UICustomization.ErrorMessages.LoadError;
        
        // Debug Messages - Now configurable via TuningConfig.UICustomization
        public static string DebugPrefix => GameConfiguration.Instance.UICustomization.DebugMessages.DebugPrefix;
        public static string WarningPrefix => GameConfiguration.Instance.UICustomization.DebugMessages.WarningPrefix;
        public static string ErrorPrefix => GameConfiguration.Instance.UICustomization.DebugMessages.ErrorPrefix;
        public static string InfoPrefix => GameConfiguration.Instance.UICustomization.DebugMessages.InfoPrefix;
        
        // Character Constants - Now configurable via TuningConfig.DungeonGeneration
        public static string DefaultCharacterName => GameConfiguration.Instance.DungeonGeneration.DefaultCharacterName;
        public const int DefaultStrength = 10;
        public const int DefaultAgility = 10;
        public const int DefaultTechnique = 10;
        public const int DefaultIntelligence = 10;
        /// <summary>
        /// Effective INT at or above this value follows the combo strip order (ComboStep).
        /// Below this value, combo-slot actions are chosen at random among the strip.
        /// </summary>
        public const int ComboSequenceIntelligenceThreshold = 10;
        
        // Dungeon Constants - Now configurable via TuningConfig.DungeonGeneration
        public static string DefaultDungeonTheme => GameConfiguration.Instance.DungeonGeneration.DefaultTheme;
        public static string DefaultRoomType => GameConfiguration.Instance.DungeonGeneration.DefaultRoomType;
        public static int DefaultDungeonLevels => GameConfiguration.Instance.DungeonGeneration.DefaultDungeonLevels;
        public static int DefaultRoomCount => GameConfiguration.Instance.DungeonGeneration.DefaultRoomCount;
        
        // Equipment Slots - Now configurable via TuningConfig.DungeonGeneration
        public static string HeadSlot => GameConfiguration.Instance.DungeonGeneration.EquipmentSlots[0];
        public static string ChestSlot => GameConfiguration.Instance.DungeonGeneration.EquipmentSlots[1];
        public static string FeetSlot => GameConfiguration.Instance.DungeonGeneration.EquipmentSlots[2];
        public static string WeaponSlot => GameConfiguration.Instance.DungeonGeneration.EquipmentSlots[3];
        
        // Status Effects - Now configurable via TuningConfig.DungeonGeneration
        public static string BleedEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[0];
        public static string PoisonEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[1];
        public static string BurnEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[2];
        public static string SlowEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[3];
        public static string WeakenEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[4];
        public static string StunEffect => GameConfiguration.Instance.DungeonGeneration.StatusEffectTypes[5];
        
        // Utility Methods
        /// <summary>
        /// Gets the project-root GameData directory when running from the repo (e.g. Code\bin\Debug\net8.0).
        /// Used for settings so load and save always use the same physical folder regardless of launch (VS vs batch).
        /// </summary>
        /// <returns>Full path to project root GameData if it exists; otherwise null.</returns>
        public static string? GetSettingsDirectory()
        {
            // Explicit override (tools, CI, alternate data sets).
            string? envDir = System.Environment.GetEnvironmentVariable("DF_GAMEDATA_DIR");
            if (!string.IsNullOrWhiteSpace(envDir) && Directory.Exists(envDir))
                return Path.GetFullPath(envDir);

            // Repo root = first ancestor holding both GameData/ and Code/Code.csproj. Fixed "four levels up" broke for any
            // build output not at Code/bin/Debug/net8.0 (e.g. Code/bin/_agent_build picked up a stale ../GameData).
            string? repoGameData = FindRepoRootGameData(AppDomain.CurrentDomain.BaseDirectory)
                ?? FindRepoRootGameData(Directory.GetCurrentDirectory());
            if (repoGameData != null)
                return repoGameData;

            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            // From Code\bin\Debug\net8.0, four levels up then GameData = project root GameData
            string projectRootGameData = Path.Combine(baseDir, "..", "..", "..", "..", GameDataDirectory);
            try
            {
                string fullPath = Path.GetFullPath(projectRootGameData);
                if (Directory.Exists(fullPath))
                    return fullPath;
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Path under the game's GameData folder (DF_GAMEDATA_DIR, else the repo root's GameData). Use instead of
        /// cwd-relative "GameData/..." so tools launched from Code/ or a build folder never read or write a stray copy.
        /// </summary>
        public static string ResolveGameDataPath(params string[] parts)
        {
            if (parts.Length == 1 && RPGGame.Data.CardSet.Replacement(parts[0]) is { } setCopy)
                return setCopy;
            string root = GetSettingsDirectory() ?? GameDataDirectory;
            return parts.Length == 0 ? root : Path.Combine(root, Path.Combine(parts));
        }

        private static string? FindRepoRootGameData(string startDir)
        {
            try
            {
                var dir = new DirectoryInfo(Path.GetFullPath(startDir));
                while (dir != null)
                {
                    string gameData = Path.Combine(dir.FullName, GameDataDirectory);
                    if (Directory.Exists(gameData) && File.Exists(Path.Combine(dir.FullName, "Code", "Code.csproj")))
                        return gameData;
                    dir = dir.Parent;
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Gets a file path for a JSON file in the GameData directory
        /// Uses robust path resolution to find the correct GameData directory
        /// </summary>
        /// <param name="fileName">The JSON file name</param>
        /// <returns>The full path to the file</returns>
        public static string GetGameDataFilePath(string fileName)
        {
            // A card set that replaces this file outright (CardSet.Replacement, set.json "replaces").
            if (RPGGame.Data.CardSet.Replacement(fileName) is { } setCopy)
                return setCopy;
            // Prefer project-root GameData first (same folder for dotnet run / terminal)
            string? projectRoot = GetSettingsDirectory();
            if (projectRoot != null)
                return Path.Combine(projectRoot, fileName);
            // Then try to find an existing GameData directory
            string? existingGameDataDir = FindGameDataDirectory();
            if (existingGameDataDir != null)
            {
                return Path.Combine(existingGameDataDir, fileName);
            }

            // If no existing GameData directory found, create one in the most appropriate location
            string executableDir = AppDomain.CurrentDomain.BaseDirectory;
            string currentDir = Directory.GetCurrentDirectory();
            
            // Prioritize the root GameData directory (project root level)
            string[] preferredLocations = {
                // Try to find/create GameData at project root level first
                Path.Combine(currentDir, "..", GameDataDirectory),
                Path.Combine(executableDir, "..", GameDataDirectory),
                Path.Combine(currentDir, "..", "..", GameDataDirectory),
                Path.Combine(executableDir, "..", "..", GameDataDirectory),
                // Then try other locations
                Path.Combine(executableDir, GameDataDirectory),
                Path.Combine(currentDir, GameDataDirectory),
                Path.Combine(GameDataDirectory)
            };

            foreach (string location in preferredLocations)
            {
                try
                {
                    // Ensure the directory exists
                    Directory.CreateDirectory(location);
                    return Path.Combine(location, fileName);
                }
                catch
                {
                    // Continue to next location if this one fails
                    continue;
                }
            }

            // Fallback to current directory
            return Path.Combine(GameDataDirectory, fileName);
        }
        
        /// <summary>
        /// Finds an existing GameData directory by checking common locations
        /// Uses case-insensitive matching to handle different directory naming conventions
        /// </summary>
        /// <returns>The path to an existing GameData directory, or null if none found</returns>
        private static string? FindGameDataDirectory()
        {
            // Prefer project-root GameData so all consumers use the same folder
            string? projectRoot = GetSettingsDirectory();
            if (projectRoot != null)
                return projectRoot;
            string executableDir = AppDomain.CurrentDomain.BaseDirectory;
            string currentDir = Directory.GetCurrentDirectory();
            
            // Check all possible GameData directory locations
            foreach (string possiblePath in PossibleGameDataPaths)
            {
                if (Directory.Exists(possiblePath))
                {
                    return possiblePath;
                }
            }
            
            // If no exact match found, try case-insensitive search
            // This handles cases where the directory might be "Code" vs "code"
            string[] searchPaths = {
                Path.Combine(currentDir, "..", "GameData"),
                Path.Combine(executableDir, "..", "GameData"),
                Path.Combine(currentDir, "..", "..", "GameData"),
                Path.Combine(executableDir, "..", "..", "GameData"),
                Path.Combine(executableDir, "GameData"),
                Path.Combine(currentDir, "GameData")
            };
            
            foreach (string searchPath in searchPaths)
            {
                try
                {
                    // Get the parent directory to search in
                    string parentDir = Path.GetDirectoryName(searchPath) ?? "";
                    string targetDirName = Path.GetFileName(searchPath);
                    
                    if (Directory.Exists(parentDir))
                    {
                        // Look for directories with case-insensitive matching
                        string[] subdirs = Directory.GetDirectories(parentDir);
                        foreach (string subdir in subdirs)
                        {
                            string dirName = Path.GetFileName(subdir);
                            if (string.Equals(dirName, targetDirName, StringComparison.OrdinalIgnoreCase))
                            {
                                return subdir;
                            }
                        }
                    }
                }
                catch
                {
                    // Continue searching if this path fails
                    continue;
                }
            }
            
            return null;
        }

        /// <summary>
        /// Returns the first absolute path where <paramref name="fileName"/> exists under a candidate GameData folder
        /// (project root, cwd, executable-relative, etc.). Use for optional files like SheetsPushConfig.json so pushes work
        /// when <see cref="GetGameDataFilePath"/> would otherwise target a newly created empty GameData folder.
        /// </summary>
        public static string? TryGetExistingGameDataFilePath(string fileName)
        {
            foreach (var p in GetPossibleGameDataFilePaths(fileName))
            {
                try
                {
                    string full = Path.GetFullPath(p);
                    if (File.Exists(full))
                        return full;
                }
                catch
                {
                    // ignore invalid path combinations
                }
            }
            return null;
        }

        /// <summary>
        /// Gets all possible paths for a file in the GameData directory
        /// </summary>
        /// <param name="fileName">The file name</param>
        /// <returns>Array of possible file paths</returns>
        public static string[] GetPossibleGameDataFilePaths(string fileName)
        {
            // Repo (or DF_GAMEDATA_DIR) GameData only: falling back to other folders silently read stale copies
            // (e.g. a 2025 GameData one level above the repo) for any file missing here.
            if (RPGGame.Data.CardSet.Replacement(fileName) is { } setCopy)
                return new[] { setCopy };
            string? projectRoot = GetSettingsDirectory();
            if (projectRoot != null)
                return new[] { Path.Combine(projectRoot, fileName) };
            var pathsOnly = new string[PossibleGameDataPaths.Length];
            for (int i = 0; i < PossibleGameDataPaths.Length; i++)
                pathsOnly[i] = Path.Combine(PossibleGameDataPaths[i], fileName);
            return pathsOnly;
        }
    }
}
