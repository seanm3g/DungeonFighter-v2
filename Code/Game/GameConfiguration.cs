using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using RPGGame.Config;

namespace RPGGame
{
    /// <summary>
    /// Main game configuration class that aggregates all configuration domains
    /// Refactored from 1000+ lines to a clean orchestrator class
    /// </summary>
    public class GameConfiguration
    {
        private static GameConfiguration? _instance;
        private static readonly object _lock = new object();
        /// <summary>Absolute path to TuningConfig.json once discovered or created; keeps Save and Load on the same file.</summary>
        private static string? _cachedTuningConfigPath;
        
        /// <summary>
        /// The card set (cards + skill trees) this patch is played with, or null. Kept here so Save As carries it over;
        /// <see cref="RPGGame.Data.CardSet.ActiveId"/> reads <see cref="PatchCardSet"/>.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? CardSet { get; set; }

        // Character-related configurations
        public CharacterConfig Character { get; set; } = new();
        public AttributesConfig Attributes { get; set; } = new();
        public ProgressionConfig Progression { get; set; } = new();
        public XPRewardsConfig XPRewards { get; set; } = new();
        public ExperienceSystemConfig ExperienceSystem { get; set; } = new();
        public ClassBalanceConfig ClassBalance { get; set; } = new();
        public ClassPresentationConfig ClassPresentation { get; set; } = new();
        public EarlyGameConfig EarlyGame { get; set; } = new();

        /// <summary>CLASS ACTIONS sheet / ClassActions.json — not written by <see cref="SaveToFile"/>.</summary>
        [JsonIgnore]
        public ClassActionsUnlockConfig ClassActionsUnlock { get; set; } = ClassActionsUnlockConfig.CreateBuiltInDefaults();

        /// <summary>Loaded from GameData/SkillTrees.json (not patched via TuningConfig).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public SkillTreesConfig SkillTrees { get; set; } = SkillTreesConfig.CreateEmpty();

        // Combat-related configurations
        public CombatConfig Combat { get; set; } = new();
        public CombatBalanceConfig CombatBalance { get; set; } = new();
        public RollSystemConfig RollSystem { get; set; } = new();
        public ComboSystemConfig ComboSystem { get; set; } = new();
        public PoisonConfig Poison { get; set; } = new();
        public StatusEffectsConfig StatusEffects { get; set; } = new();

        // Enemy-related configurations (Legacy - kept for backward compatibility)
        
        // Unified enemy system configuration (New improved system)
        public EnemySystemConfig EnemySystem { get; set; } = new();

        // Item-related configurations
        public ItemScalingConfig? ItemScaling { get; set; } = new();
        public WeaponScalingConfig? WeaponScaling { get; set; } = new();
        public RarityScalingConfig? RarityScaling { get; set; } = new();
        public EquipmentScalingConfig EquipmentScaling { get; set; } = new();
        public LootSystemConfig LootSystem { get; set; } = new();
        /// <summary>Per-rarity affix min/max/chance tuning for item generation (see <see cref="ItemAffixByRaritySettings"/>).</summary>
        public ItemAffixByRaritySettings ItemAffixByRarity { get; set; } = new();
        public StartingGearConfig StartingGear { get; set; } = new();

        // Dungeon-related configurations
        public DungeonScalingConfig DungeonScaling { get; set; } = new();
        public DungeonGenerationConfig DungeonGeneration { get; set; } = new();

        // System-related configurations
        public GameSpeedConfig GameSpeed { get; set; } = new();
        public GameDataConfig GameData { get; set; } = new();
        public DebugConfig Debug { get; set; } = new();
        public BalanceAnalysisConfig BalanceAnalysis { get; set; } = new();
        public BalanceTuningGoalsConfig BalanceTuningGoals { get; set; } = new();
        public DifficultySettingsConfig DifficultySettings { get; set; } = new();

        // UI-related configurations
        public UICustomizationConfig UICustomization { get; set; } = new();
        
        // Modification-related configurations
        public ModificationRarityConfig ModificationRarity { get; set; } = new();

        public static GameConfiguration Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            _instance = new GameConfiguration();
                            _instance.LoadFromFile();
                        }
                    }
                }
                return _instance;
            }
        }

        public static bool IsDebugEnabled => Instance.Debug.EnableDebugOutput;

        /// <summary>Resolves the active balance patch file (absolute path). Caches so Save writes the same file Load reads.</summary>
        /// <summary>Process-wide balance patch override from <see cref="UseBalancePatchFile"/>; survives <see cref="ResetInstance"/>.</summary>
        private static string? _balancePatchOverridePath;

        private static string ResolveTuningConfigPathForRead()
        {
            if (_balancePatchOverridePath != null)
                return _balancePatchOverridePath;
            if (_cachedTuningConfigPath != null && File.Exists(_cachedTuningConfigPath))
                return _cachedTuningConfigPath;

            PatchProfileService.EnsureBootstrapped();
            string patchPath = PatchProfileService.GetActivePatchFilePath(PatchCategory.Balance);
            _cachedTuningConfigPath = Path.GetFullPath(patchPath);
            return _cachedTuningConfigPath;
        }

        /// <summary>Path to write the active balance patch (creates patch folder if needed).</summary>
        private static string ResolveTuningConfigPathForCreate()
        {
            if (_balancePatchOverridePath != null)
                return _balancePatchOverridePath;
            PatchProfileService.EnsureBootstrapped();
            string patchPath = PatchProfileService.GetActivePatchFilePath(PatchCategory.Balance);
            _cachedTuningConfigPath = Path.GetFullPath(patchPath);
            return _cachedTuningConfigPath;
        }

        private static (string Path, string? CardSet)? _patchCardSet;
        [ThreadStatic] private static bool _resolvingPatchCardSet;

        /// <summary>
        /// The card set the active balance patch names, or null. Read from the patch file, not <see cref="Instance"/>:
        /// the config load itself needs the card set (skill trees).
        /// </summary>
        public static string? PatchCardSet
        {
            get
            {
                // Finding the patch can look up data files, which ask for the card set again.
                if (_resolvingPatchCardSet)
                    return null;
                _resolvingPatchCardSet = true;
                try
                {
                    string path = ResolveTuningConfigPathForRead();
                    if (_patchCardSet is { } known && known.Path == path)
                        return known.CardSet;
                    string? cardSet = BalancePatchOverlay.GetCardSet(path);
                    _patchCardSet = (path, cardSet);
                    return cardSet;
                }
                finally
                {
                    _resolvingPatchCardSet = false;
                }
            }
        }

        /// <summary>Why the balance patch failed to load (the game then runs on default values), or null when it loaded.</summary>
        public static string? LoadError { get; private set; }

        private void LoadFromFile()
        {
            LoadError = null;
            _patchCardSet = null;
            try
            {
                string configPath = ResolveTuningConfigPathForRead();

                if (File.Exists(configPath))
                {
                    // Overlay patches ("base": "<patch>") resolve to their full config first.
                    string jsonContent = RPGGame.Config.BalancePatchOverlay.ResolveJson(configPath);
                    var config = JsonSerializer.Deserialize<GameConfiguration>(jsonContent, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    
                    if (config != null)
                    {
                        CardSet = config.CardSet;

                        // Character-related configurations
                        Character = config.Character;
                        Attributes = config.Attributes;
                        Progression = config.Progression;
                        XPRewards = config.XPRewards;
                        ExperienceSystem = config.ExperienceSystem;
                        ClassBalance = config.ClassBalance;
                        EarlyGame = config.EarlyGame;
                        ClassPresentation = config.ClassPresentation != null
                            ? config.ClassPresentation.EnsureNormalized()
                            : new ClassPresentationConfig().EnsureNormalized();

                        // Combat-related configurations
                        Combat = config.Combat;
                        CombatBalance = config.CombatBalance;
                        RollSystem = config.RollSystem;
                        ComboSystem = config.ComboSystem;
                        Poison = config.Poison;
                        StatusEffects = config.StatusEffects;
                        
                        // Migrate status effects from old format to new dictionary format if needed
                        MigrateStatusEffects();

                        // Enemy-related configurations (Legacy)
                        
                        // Unified enemy system configuration (New improved system)
                        EnemySystem = config.EnemySystem;

                        // Item-related configurations
                        ItemScaling = config.ItemScaling;
                        WeaponScaling = config.WeaponScaling;
                        RarityScaling = config.RarityScaling;
                        EquipmentScaling = config.EquipmentScaling;
                        LootSystem = config.LootSystem;
                        ItemAffixByRarity = config.ItemAffixByRarity ?? new ItemAffixByRaritySettings();
                        StartingGear = config.StartingGear;

                        // Dungeon-related configurations
                        DungeonScaling = config.DungeonScaling;
                        DungeonGeneration = config.DungeonGeneration;

                        // System-related configurations
                        GameSpeed = config.GameSpeed;
                        GameData = config.GameData;
                        Debug = config.Debug;
                        BalanceAnalysis = config.BalanceAnalysis;
                        DifficultySettings = config.DifficultySettings;
                        BalanceTuningGoals = config.BalanceTuningGoals ?? BalanceTuningGoals;

                        // UI-related configurations
                        UICustomization = config.UICustomization;
                        
                        // Modification-related configurations
                        ModificationRarity = config.ModificationRarity;
                    }
                }
                else
                {
                    LoadError = $"balance patch not found at {ResolveTuningConfigPathForRead()}";
                    UIManager.WriteSystemLine($"Warning: {LoadError}, using default values.");
                }
            }
            catch (Exception ex)
            {
                LoadError = ex.Message;
                UIManager.WriteSystemLine($"Error loading tuning config: {ex.Message}");
                UIManager.WriteSystemLine("Using default values");
            }

            NormalizeAfterLoad();
        }

        /// <summary>Fills omitted sections, sanitizes defaults and reloads the data-file sections (class unlocks, skill trees).</summary>
        private void NormalizeAfterLoad()
        {
            // JSON may omit nested objects; restore so sanitizer methods never null-ref.
            Character ??= new CharacterConfig();
            CombatBalance ??= new CombatBalanceConfig();
            RollSystem ??= new RollSystemConfig();
            EnemySystem ??= new EnemySystemConfig();
            LootSystem ??= new LootSystemConfig();
            ItemAffixByRarity ??= new ItemAffixByRaritySettings();
            EquipmentScaling ??= new EquipmentScalingConfig();
            WeaponScaling ??= new WeaponScalingConfig();
            ItemScaling ??= new ItemScalingConfig();
            Progression ??= new ProgressionConfig();
            ClassBalance ??= new ClassBalanceConfig();
            EarlyGame ??= new EarlyGameConfig();
            DungeonScaling ??= new DungeonScalingConfig();
            RarityScaling ??= new RarityScalingConfig();
            RarityScaling.MagicFindScaling ??= new MagicFindScalingConfig();

            Combat.EnsureValidCombatTimingDefaults();
            Combat.EnsureValidCombatCriticalAndDamageDefaults();
            CombatBalance.EnsureValidRollDamageAndCritDefaults();
            CombatBalance.ActionMechanics ??= new ActionMechanicsConfig();
            CombatBalance.ActionMechanics.EnsureValidDefaults();
            RollSystem.EnsureValidDefaultThresholdBands();
            Progression.EnsureValidEnemyXpAndGoldDefaults();
            Attributes.EnsureValidIntelligenceRollBonusDefaults();
            Character.EnsureValidPlayerHealthDefaults();
            Attributes.EnsureValidPlayerBaseStatDefaults();
            ComboSystem.EnsureValidComboAmplifierDefaults();
            EnemySystem.EnsureSanitizedDefaults();
            LootSystem.EnsureSensibleLootDefaults();
            EquipmentScaling.EnsureSensibleDefaults();
            WeaponScaling.EnsureSanitizedDefaults();
            ItemScaling.EnsureSanitizedWeaponScalingDefaults();
            ClassBalance.EnsureNonDegenerateClassMultipliers();
            EarlyGame.EnsureValidDefaults();
            DungeonScaling.EnsureSensibleDefaults();

            ReloadClassActionsUnlockFromDisk();
            ReloadSkillTreesFromDisk();
        }

        private void ReloadClassActionsUnlockFromDisk()
        {
            ClassActionsUnlock = ClassActionsUnlockConfig.TryLoadFromGameDataFile()
                ?? ClassActionsUnlockConfig.CreateBuiltInDefaults();
        }

        private void ReloadSkillTreesFromDisk()
        {
            SkillTrees = SkillTreesConfig.TryLoadFromGameDataFile()
                ?? SkillTreesConfig.CreateEmpty();
        }

        public void Reload()
        {
            LoadFromFile();
        }

        /// <summary>
        /// Test hook: makes <see cref="Instance"/> a config built from code defaults only (no balance patch), the same state
        /// a missing patch file loads, and returns the previous instance for <see cref="RestoreInstanceForTests"/>. Tests of
        /// rules (armor, attribute scale, slot caps, ...) use it so the active patch's tuning does not change their numbers.
        /// </summary>
        internal static GameConfiguration? UseCodeDefaultsForTests()
        {
            var defaults = new GameConfiguration();
            defaults.NormalizeAfterLoad();
            lock (_lock)
            {
                var previous = _instance;
                _instance = defaults;
                return previous;
            }
        }

        /// <summary>Puts back the instance <see cref="UseCodeDefaultsForTests"/> returned (null = load lazily again).</summary>
        internal static void RestoreInstanceForTests(GameConfiguration? previous)
        {
            lock (_lock)
                _instance = previous;
        }

        /// <summary>
        /// Loads <paramref name="patchFilePath"/> as the balance config for this process only (tools: <c>--patch</c>).
        /// Does not change the active patch in PatchProfile.json.
        /// </summary>
        public static void UseBalancePatchFile(string patchFilePath)
        {
            string full = Path.GetFullPath(patchFilePath);
            if (!File.Exists(full))
                throw new FileNotFoundException($"Balance patch not found: {full}", full);
            _balancePatchOverridePath = full;
            _cachedTuningConfigPath = full;
            Instance.Reload();
        }

        /// <summary>Balance patch file the live config was read from.</summary>
        public static string LoadedBalancePatchPath => ResolveTuningConfigPathForRead();

        /// <summary>
        /// Migrates status effects from old property-based format to new dictionary format
        /// Handles JSON deserialization where effects are stored as direct properties
        /// </summary>
        private void MigrateStatusEffects()
        {
            // If Effects dictionary is empty, try to migrate from legacy properties or JSON
            if (StatusEffects.Effects.Count == 0)
            {
                // Try to read from raw JSON file to handle old format
                try
                {
                    string? configPath = ResolveTuningConfigPathForRead();
                    
                    if (configPath != null)
                    {
                        string jsonContent = RPGGame.Config.BalancePatchOverlay.ResolveJson(configPath);
                        using (var doc = System.Text.Json.JsonDocument.Parse(jsonContent))
                        {
                            if (doc.RootElement.TryGetProperty("statusEffects", out var statusEffectsElement))
                            {
                                // Try to read from "effects" dictionary first (new format)
                                if (statusEffectsElement.TryGetProperty("effects", out var effectsElement))
                                {
                                    foreach (var prop in effectsElement.EnumerateObject())
                                    {
                                        var effectConfig = System.Text.Json.JsonSerializer.Deserialize<StatusEffectConfig>(
                                            prop.Value.GetRawText(),
                                            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                        if (effectConfig != null)
                                        {
                                            StatusEffects.Effects[prop.Name] = effectConfig;
                                        }
                                    }
                                }
                                else
                                {
                                    // Old format: effects are direct properties of statusEffects
                                    var knownEffects = new[] { "bleed", "burn", "freeze", "stun", "poison" };
                                    foreach (var effectName in knownEffects)
                                    {
                                        if (statusEffectsElement.TryGetProperty(effectName, out var effectElement))
                                        {
                                            var effectConfig = System.Text.Json.JsonSerializer.Deserialize<StatusEffectConfig>(
                                                effectElement.GetRawText(),
                                                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                                            if (effectConfig != null)
                                            {
                                                // Capitalize first letter for dictionary key
                                                string key = char.ToUpper(effectName[0]) + effectName.Substring(1);
                                                StatusEffects.Effects[key] = effectConfig;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                catch (Exception)
                {
                    // If migration fails, continue to default initialization
                }
                
                // If still empty after migration, initialize defaults
                if (StatusEffects.Effects.Count == 0)
                {
                    StatusEffects.InitializeDefaults();
                }
            }
        }

        /// <summary>Absolute path to the active balance patch file, or null if missing.</summary>
        public static string? TryGetExistingTuningConfigFilePath()
        {
            try
            {
                string path = ResolveTuningConfigPathForRead();
                return File.Exists(path) ? path : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Path to use when writing tuning JSON (existing file, or create path).</summary>
        public static string GetTuningConfigFilePathForWrite() =>
            TryGetExistingTuningConfigFilePath() ?? ResolveTuningConfigPathForCreate();

        /// <summary>
        /// Resets the singleton instance, forcing a reload on next access
        /// Used by tuner to reload configuration after balance adjustments
        /// </summary>
        public static void ResetInstance()
        {
            lock (_lock)
            {
                _instance = null;
                _cachedTuningConfigPath = null;
                _patchCardSet = null;
            }
        }

        /// <summary>
        /// Save current configuration to TuningConfig.json
        /// </summary>
        public bool SaveToFile()
        {
            try
            {
                string configPath = ResolveTuningConfigPathForRead() ?? ResolveTuningConfigPathForCreate();
                
                ClassPresentation = ClassPresentation.EnsureNormalized();

                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };
                
                string json = JsonSerializer.Serialize(this, options);
                if (File.Exists(configPath))
                {
                    // Write onto the patch as it is, so keys this class doesn't model (description, _doc, knobs read
                    // elsewhere) survive a Settings save; before 2026-12-03 a save dropped them (bal-v93 lost its doc).
                    if (System.Text.Json.Nodes.JsonNode.Parse(RPGGame.Config.BalancePatchOverlay.ResolveJson(configPath)) is System.Text.Json.Nodes.JsonObject existing
                        && System.Text.Json.Nodes.JsonNode.Parse(json) is System.Text.Json.Nodes.JsonObject fresh)
                    {
                        RPGGame.Config.BalancePatchOverlay.Merge(existing, fresh);
                        json = existing.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
                    }
                    // An overlay patch keeps only its differences from its base.
                    json = RPGGame.Config.BalancePatchOverlay.ToStoredJson(configPath, json, options);
                }
                File.WriteAllText(configPath, json);
                
                return true;
            }
            catch (Exception ex)
            {
                UIManager.WriteSystemLine($"Error saving tuning config: {ex.Message}");
                return false;
            }
        }
    }
}