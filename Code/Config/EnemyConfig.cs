using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame
{

    /// <summary>
    /// Pool configuration for enemy attributes
    /// </summary>
    public class PoolConfig
    {
        public int BasePointsAtLevel1 { get; set; }
        public int PointsPerLevel { get; set; }
    }

    /// <summary>
    /// Archetype configuration
    /// </summary>
    public class ArchetypeConfig
    {
        public double AttributePoolRatio { get; set; }
        public double SUSTAINPoolRatio { get; set; }
        public double StrengthRatio { get; set; }
        public double AgilityRatio { get; set; }
        public double TechniqueRatio { get; set; }
        public double IntelligenceRatio { get; set; }
        public double SUSTAINHealthRatio { get; set; }
        public double SUSTAINArmorRatio { get; set; }
        public Level1Modifiers? Level1Modifiers { get; set; }
        public ArchetypeBonuses? ArchetypeBonuses { get; set; }
    }

    /// <summary>
    /// Archetype bonuses configuration
    /// </summary>
    public class ArchetypeBonuses
    {
        public double StrengthMultiplier { get; set; } = 1.0;
        public double AgilityMultiplier { get; set; } = 1.0;
        public double HealthMultiplier { get; set; } = 1.0;
        public double ArmorMultiplier { get; set; } = 1.0;
        public double AttackSpeedMultiplier { get; set; } = 1.0;
    }

    /// <summary>
    /// Base enemy configuration
    /// </summary>
    public class BaseEnemyConfig
    {
        public int BaseLevel { get; set; }
        public double HealthRatio { get; set; } = 1.0;
        public BaseEnemyStats BaseStats { get; set; } = new();
        public int BaseArmor { get; set; }
        public string PrimaryAttribute { get; set; } = "Strength";
        public bool IsLiving { get; set; } = true;
        public List<string> Actions { get; set; } = new();
    }

    /// <summary>
    /// Base enemy stats configuration
    /// </summary>
    public class BaseEnemyStats
    {
        public int Strength { get; set; }
        public int Agility { get; set; }
        public int Technique { get; set; }
        public int Intelligence { get; set; }
    }

    /// <summary>
    /// Level 1 modifiers configuration
    /// </summary>
    public class Level1Modifiers
    {
        public int HealthBonus { get; set; }
        public int StrengthBonus { get; set; }
        public int AgilityBonus { get; set; }
        public int TechniqueBonus { get; set; }
        public int IntelligenceBonus { get; set; }
        public int ArmorBonus { get; set; }
    }












    /// <summary>
    /// Scaling per level configuration
    /// </summary>
    public class ScalingPerLevelConfig
    {
        public int Health { get; set; }
        public double Attributes { get; set; }
        public double Armor { get; set; }
    }




    /// <summary>
    /// Global scales applied to enemy level curves before <see cref="GlobalMultipliersConfig"/> (per-stat) multipliers.
    /// Persisted under <c>TuningConfig.json</c> → <c>enemySystem.progressionScales</c>.
    /// </summary>
    public class EnemyProgressionScalesConfig
    {
        /// <summary>Multiplies level-1 (and explicit) base health contribution.</summary>
        public double BaseHealthScale { get; set; } = 1.0;
        /// <summary>Multiplies HP gained per level (explicit <c>healthGrowthPerLevel</c> or tuning default).</summary>
        public double HealthGrowthScale { get; set; } = 1.0;
        /// <summary>Multiplies STR/AGI/TEC/INT per-level growth after the 6-point budget normalization.</summary>
        public double AttributeGrowthScale { get; set; } = 1.0;

        /// <summary>Uniform multiplier on enemy max HP (fight tempo / duration).</summary>
        public double CombatTempoScale { get; set; } = 1.0;

        /// <summary>0 = early/base-dominated HP curve; 1 = late/growth-dominated.</summary>
        public double ProgressionShape { get; set; } = 0.5;

        /// <summary>+1 = hero relatively tougher; −1 = hero relatively weaker (player max HP).</summary>
        public double PlayerEnemyParity { get; set; }

        /// <summary>Level where growth weight reaches full strength (design pivot).</summary>
        public int ProgressionPivotLevel { get; set; } = 30;

        public void EnsurePositiveScales()
        {
            if (BaseHealthScale <= 0)
                BaseHealthScale = 1.0;
            if (HealthGrowthScale <= 0)
                HealthGrowthScale = 1.0;
            if (AttributeGrowthScale <= 0)
                AttributeGrowthScale = 1.0;
            if (CombatTempoScale <= 0)
                CombatTempoScale = 1.0;
            ProgressionShape = Math.Clamp(ProgressionShape, 0, 1);
            PlayerEnemyParity = Math.Clamp(PlayerEnemyParity, -1, 1);
            // Floor matches EnemyProgressionCurveEvaluator's Clamp(pivot, 2, 100); 2 = linear growth from level 2.
            if (ProgressionPivotLevel < 2)
                ProgressionPivotLevel = 2;
            if (ProgressionPivotLevel > 100)
                ProgressionPivotLevel = 100;
        }
    }

    /// <summary>Percent chance for each spawn tier (should sum to 100).</summary>
    public class EnemySpawnTierWeightsConfig
    {
        public int CommonPercent { get; set; } = 50;
        public int UncommonBiomePercent { get; set; } = 10;
        public int UncommonRegionPercent { get; set; } = 15;
        public int UncommonLocationPercent { get; set; } = 15;
        public int RareLocationPercent { get; set; } = 5;
        public int AnywherePercent { get; set; } = 5;

        public int TotalPercent =>
            CommonPercent + UncommonBiomePercent + UncommonRegionPercent +
            UncommonLocationPercent + RareLocationPercent + AnywherePercent;

        public static EnemySpawnTierWeightsConfig CreateDefaults() => new();

        public void EnsureSanitized()
        {
            CommonPercent = Math.Clamp(CommonPercent, 0, 100);
            UncommonBiomePercent = Math.Clamp(UncommonBiomePercent, 0, 100);
            UncommonRegionPercent = Math.Clamp(UncommonRegionPercent, 0, 100);
            UncommonLocationPercent = Math.Clamp(UncommonLocationPercent, 0, 100);
            RareLocationPercent = Math.Clamp(RareLocationPercent, 0, 100);
            AnywherePercent = Math.Clamp(AnywherePercent, 0, 100);

            int sum = TotalPercent;
            if (sum <= 0)
            {
                var defaults = CreateDefaults();
                CommonPercent = defaults.CommonPercent;
                UncommonBiomePercent = defaults.UncommonBiomePercent;
                UncommonRegionPercent = defaults.UncommonRegionPercent;
                UncommonLocationPercent = defaults.UncommonLocationPercent;
                RareLocationPercent = defaults.RareLocationPercent;
                AnywherePercent = defaults.AnywherePercent;
                return;
            }

            if (sum == 100)
                return;

            NormalizeProportionally();
        }

        private void NormalizeProportionally()
        {
            int[] raw =
            {
                CommonPercent,
                UncommonBiomePercent,
                UncommonRegionPercent,
                UncommonLocationPercent,
                RareLocationPercent,
                AnywherePercent
            };

            int sum = raw.Sum();
            if (sum <= 0)
                return;

            int[] normalized = new int[6];
            int allocated = 0;
            for (int i = 0; i < raw.Length - 1; i++)
            {
                normalized[i] = (int)Math.Round(raw[i] * 100.0 / sum);
                allocated += normalized[i];
            }

            normalized[^1] = Math.Max(0, 100 - allocated);

            CommonPercent = normalized[0];
            UncommonBiomePercent = normalized[1];
            UncommonRegionPercent = normalized[2];
            UncommonLocationPercent = normalized[3];
            RareLocationPercent = normalized[4];
            AnywherePercent = normalized[5];
        }
    }

    /// <summary>Spawn tier weights keyed by settlement density (Rural / Town / City).</summary>
    public class EnemySpawnTierWeightsBySettlementConfig
    {
        public EnemySpawnTierWeightsConfig Rural { get; set; } = EnemySpawnTierWeightsConfig.CreateDefaults();
        public EnemySpawnTierWeightsConfig Town { get; set; } = EnemySpawnTierWeightsConfig.CreateDefaults();
        public EnemySpawnTierWeightsConfig City { get; set; } = EnemySpawnTierWeightsConfig.CreateDefaults();

        public EnemySpawnTierWeightsConfig Get(SettlementType settlementType) => settlementType switch
        {
            SettlementType.Town => Town ??= EnemySpawnTierWeightsConfig.CreateDefaults(),
            SettlementType.City => City ??= EnemySpawnTierWeightsConfig.CreateDefaults(),
            _ => Rural ??= EnemySpawnTierWeightsConfig.CreateDefaults()
        };

        public void EnsureFromLegacy(EnemySpawnTierWeightsConfig? legacy)
        {
            Rural ??= EnemySpawnTierWeightsConfig.CreateDefaults();
            Town ??= EnemySpawnTierWeightsConfig.CreateDefaults();
            City ??= EnemySpawnTierWeightsConfig.CreateDefaults();

            if (legacy == null || !LegacyDiffersFromDefaults(legacy))
                return;

            if (ProfilesMatchDefaults(Rural) && ProfilesMatchDefaults(Town) && ProfilesMatchDefaults(City))
            {
                Rural = Clone(legacy);
                Town = Clone(legacy);
                City = Clone(legacy);
            }
        }

        public void EnsureSanitized()
        {
            Rural ??= EnemySpawnTierWeightsConfig.CreateDefaults();
            Town ??= EnemySpawnTierWeightsConfig.CreateDefaults();
            City ??= EnemySpawnTierWeightsConfig.CreateDefaults();
            Rural.EnsureSanitized();
            Town.EnsureSanitized();
            City.EnsureSanitized();
        }

        private static bool LegacyDiffersFromDefaults(EnemySpawnTierWeightsConfig legacy)
        {
            var defaults = EnemySpawnTierWeightsConfig.CreateDefaults();
            return legacy.CommonPercent != defaults.CommonPercent
                   || legacy.UncommonBiomePercent != defaults.UncommonBiomePercent
                   || legacy.UncommonRegionPercent != defaults.UncommonRegionPercent
                   || legacy.UncommonLocationPercent != defaults.UncommonLocationPercent
                   || legacy.RareLocationPercent != defaults.RareLocationPercent
                   || legacy.AnywherePercent != defaults.AnywherePercent;
        }

        private static bool ProfilesMatchDefaults(EnemySpawnTierWeightsConfig profile) =>
            !LegacyDiffersFromDefaults(profile);

        private static EnemySpawnTierWeightsConfig Clone(EnemySpawnTierWeightsConfig source) => new()
        {
            CommonPercent = source.CommonPercent,
            UncommonBiomePercent = source.UncommonBiomePercent,
            UncommonRegionPercent = source.UncommonRegionPercent,
            UncommonLocationPercent = source.UncommonLocationPercent,
            RareLocationPercent = source.RareLocationPercent,
            AnywherePercent = source.AnywherePercent
        };
    }

    /// <summary>
    /// Unified enemy system configuration that consolidates all enemy-related tuning
    /// </summary>
    /// <summary>
    /// Enemy raw damage × <see cref="BaseMultiplier"/> × (1 + <see cref="GrowthPerLevel"/> × (level − 1)^<see cref="Exponent"/>).
    /// Disabled by default so existing patches are unchanged. (Note: <c>globalMultipliers.damageMultiplier</c> is not read by combat.)
    /// </summary>
    public class EnemyDamageCurveConfig
    {
        public bool Enabled { get; set; }
        public double BaseMultiplier { get; set; } = 1.0;
        public double GrowthPerLevel { get; set; }
        public double Exponent { get; set; } = 1.0;

        /// <summary>
        /// Optional level → multiplier table. When present it replaces the growth formula: multipliers are interpolated
        /// in log space between anchors and held flat past the ends (then × <see cref="BaseMultiplier"/>).
        /// Flat per 5-level region band; solve with Scripts/bo-solve.py for a dungeon clear rate.
        /// </summary>
        public List<EnemyDamageCurveAnchor> Anchors { get; set; } = new();

        /// <summary>
        /// Step values by level range: the form balance solves use (one value per 5-level region band). When present it
        /// replaces <see cref="Anchors"/>; a level outside every band takes the nearest band's value. × <see cref="BaseMultiplier"/>.
        /// </summary>
        public List<CurveBand> Bands { get; set; } = new();

        public double MultiplierAt(int level)
        {
            if (!Enabled)
                return Math.Max(0.0, BaseMultiplier); // the base is a global scale; Enabled only switches the per-level shape
            if (Bands != null && Bands.Count > 0)
                return Math.Max(0.0, BaseMultiplier) * BandValueAt(level);
            if (Anchors != null && Anchors.Count > 0)
                return Math.Max(0.0, BaseMultiplier) * InterpolateAnchors(level);
            double lv = Math.Max(0, level - 1);
            double exp = Exponent > 0 ? Exponent : 1.0;
            return Math.Max(0.0, BaseMultiplier) * (1.0 + GrowthPerLevel * Math.Pow(lv, exp));
        }

        private double BandValueAt(int level)
        {
            CurveBand? nearest = null;
            int best = int.MaxValue;
            foreach (var b in Bands)
            {
                if (level >= b.From && level <= b.To)
                    return b.Multiplier;
                int d = level < b.From ? b.From - level : level - b.To;
                if (d < best) { best = d; nearest = b; }
            }
            return nearest?.Multiplier ?? 1.0;
        }

        private double InterpolateAnchors(int level)
        {
            var sorted = Anchors.Where(a => a.Multiplier > 0).OrderBy(a => a.Level).ToList();
            if (sorted.Count == 0)
                return 1.0;
            if (level <= sorted[0].Level)
                return sorted[0].Multiplier;
            if (level >= sorted[^1].Level)
                return sorted[^1].Multiplier;
            for (int i = 1; i < sorted.Count; i++)
            {
                var hi = sorted[i];
                if (level > hi.Level)
                    continue;
                var lo = sorted[i - 1];
                double t = (level - lo.Level) / (double)Math.Max(1, hi.Level - lo.Level);
                return Math.Exp(Math.Log(lo.Multiplier) + t * (Math.Log(hi.Multiplier) - Math.Log(lo.Multiplier)));
            }
            return sorted[^1].Multiplier;
        }
    }

    /// <summary>One step of a level curve: levels <see cref="From"/>..<see cref="To"/> (inclusive) take <see cref="Multiplier"/>.</summary>
    public class CurveBand
    {
        public int From { get; set; }
        public int To { get; set; }
        public double Multiplier { get; set; } = 1.0;
    }

    public class EnemyDamageCurveAnchor
    {
        public int Level { get; set; }
        public double Multiplier { get; set; } = 1.0;
    }

    /// <summary>One dungeon theme's enemy damage / HP multipliers (<see cref="EnemySystemConfig.DungeonScale"/>).</summary>
    public class DungeonScaleConfig
    {
        public double Damage { get; set; } = 1.0;
        public double Health { get; set; } = 1.0;
    }

    public class EnemySystemConfig
    {
        /// <summary>
        /// Scales enemy STR / TEC / INT after level growth (accuracy, combo strength, displayed strength). With identity
        /// mode on, hit damage comes from the identity reference and the damage curve, not from STR. Was
        /// <c>globalMultipliers.damageMultiplier</c>.
        /// </summary>
        public double AttributeScale { get; set; } = 1.0;
        /// <summary>Scales enemy armor after level growth (the roll-feel setting writes it). Was <c>globalMultipliers.armorMultiplier</c>.</summary>
        public double ArmorScale { get; set; } = 1.0;
        /// <summary>
        /// Legacy block, read from old patches only and migrated by <see cref="EnsureSanitizedDefaults"/>: damage → <see cref="AttributeScale"/>,
        /// armor → <see cref="ArmorScale"/>, health → <see cref="HealthCurve"/> base multiplier; speed was 1.0 in every patch and is dropped.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public GlobalMultipliersConfig? GlobalMultipliers { get; set; }
        public EnemyProgressionScalesConfig ProgressionScales { get; set; } = new();
        public BaselineStatsConfig BaselineStats { get; set; } = new();
        /// <summary>
        /// Retired 2026-12-14 (Documentation/ENEMY_DAMAGE_REWORK_2026-12-14.md): combat no longer reads it. Kept so older
        /// patches that carry it still load; <see cref="BaseDamageCurve"/> replaced it.
        /// </summary>
        public EnemyDamageCurveConfig DamageCurve { get; set; } = new();

        /// <summary>
        /// Enemy BASE damage by level (2026-12-14): the flat damage an enemy's swing starts from, before CARD, STAT (STR),
        /// INCREASED, ROLL and DUNGEON. Read as a value, not a multiplier: <see cref="EnemyDamageCurveConfig.MultiplierAt"/>
        /// gives points (kept in basis points, so 3.1 stays 3.1). Each enemy's identity hit shape multiplies it.
        /// Default anchors: fit so enemy damage per second is 2× the 2026-12-14 plan-v1 numbers at hero L1 swing speed.
        /// </summary>
        public EnemyDamageCurveConfig BaseDamageCurve { get; set; } = DefaultBaseDamageCurve();

        public static EnemyDamageCurveConfig DefaultBaseDamageCurve() => new()
        {
            Enabled = true,
            Anchors =
            {
                new EnemyDamageCurveAnchor { Level = 1, Multiplier = 3.1 },
                new EnemyDamageCurveAnchor { Level = 5, Multiplier = 7.3 },
                new EnemyDamageCurveAnchor { Level = 10, Multiplier = 12.6 },
                new EnemyDamageCurveAnchor { Level = 20, Multiplier = 23.6 },
                new EnemyDamageCurveAnchor { Level = 30, Multiplier = 41.2 },
                new EnemyDamageCurveAnchor { Level = 40, Multiplier = 77.2 },
                new EnemyDamageCurveAnchor { Level = 50, Multiplier = 141.2 },
                new EnemyDamageCurveAnchor { Level = 100, Multiplier = 1487.0 },
            }
        };
        /// <summary>Enemy max HP × multiplier by level (same anchor table format as <see cref="DamageCurve"/>; off by default).</summary>
        public EnemyDamageCurveConfig HealthCurve { get; set; } = new();

        /// <summary>
        /// Rebuild 1.9 (D0.4): level 1 fights last about 2 hero swings. A floor on the level 1 enemy HP multiplier
        /// (after <see cref="HealthCurve"/>): the active patch's level 1 band (0.026) makes 3-HP enemies that die to one
        /// swing. 0.2 puts the level 1 roster at roughly 12–38 HP against hero hits of about 9–15 (14 typical). A data knob, not a solve:
        /// only level 1 changes; level 2+ keep the patch's curve (it already ramps). 0 = off.
        /// </summary>
        public double LevelOneHealthMultiplierFloor { get; set; } = 0.2;
        /// <summary>
        /// Pack body count × multiplier by level (same anchor format; off by default). The pack's HP is unchanged, only
        /// split over fewer bodies, so early packs need fewer swings. See <see cref="RPGGame.Combat.PackCombat.BodiesAtLevel"/>.
        /// </summary>
        public EnemyDamageCurveConfig PackSizeCurve { get; set; } = new();
        public ScalingPerLevelConfig ScalingPerLevel { get; set; } = new();
        public Dictionary<string, ArchetypeMultipliersConfig> Archetypes { get; set; } = new();
        /// <summary>Per-archetype combat overrides (attack time / outgoing damage), keyed by <see cref="EnemyArchetype"/> name.
        /// Missing archetypes use <see cref="ArchetypeManager.GetArchetypeProfile"/> defaults.</summary>
        public Dictionary<string, ArchetypeCombatConfig> ArchetypeCombat { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Opt-in: level sets enemy power, growth shape sets identity (see <see cref="EnemyIdentity"/>).</summary>
        public EnemyIdentityConfig Identity { get; set; } = new();
        /// <summary>
        /// Enemy mechanic kits: flavor action names in Enemies.json resolve through <c>GameData/EnemyActions.json</c>
        /// (Venom, Scorch, Crush, Shell, Disrupt …) instead of becoming plain attacks. false = legacy plain attacks.
        /// </summary>
        public bool ActionKits { get; set; }
        /// <summary>
        /// Per dungeon theme (enemy home dungeon: Den, Labyrinth, ...): damage and HP multipliers that even out the 12
        /// dungeons inside a region band (Scripts/dungeon-calibrate.py). Missing theme = 1.
        /// </summary>
        public Dictionary<string, DungeonScaleConfig> DungeonScale { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Damage / HP multiplier for enemies whose home dungeon is <paramref name="theme"/>.</summary>
        public (double damage, double health) DungeonScaleFor(string? theme)
        {
            if (string.IsNullOrWhiteSpace(theme) || DungeonScale == null)
                return (1.0, 1.0);
            foreach (var kv in DungeonScale)
            {
                if (string.Equals(kv.Key, theme.Trim(), StringComparison.OrdinalIgnoreCase) && kv.Value != null)
                    return (kv.Value.Damage > 0 ? kv.Value.Damage : 1.0, kv.Value.Health > 0 ? kv.Value.Health : 1.0);
            }
            return (1.0, 1.0);
        }
        public double AttributeGrowthBudgetPerLevel { get; set; } = 6.0;
        public int LevelVariance { get; set; } = 1;
        public string Description { get; set; } = "";

        /// <summary>Gold/XP multipliers by enemy rarity name (e.g. Rare → 1.5).</summary>
        public Dictionary<string, double> RarityRewardMultipliers { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Extra magic-find fraction when rolling loot from a defeated enemy of that rarity.</summary>
        public Dictionary<string, double> RarityLootMagicFindBonus { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Percent weights for tiered enemy spawn rolls (legacy single profile; mirrors Rural on save).</summary>
        public EnemySpawnTierWeightsConfig SpawnTierWeights { get; set; } = new();

        /// <summary>Spawn tier weights per settlement type (Rural / Town / City).</summary>
        public EnemySpawnTierWeightsBySettlementConfig SpawnTierWeightsBySettlement { get; set; } = new();

        /// <summary>Optional location name → Rural/Town/City overrides for spawn tier weight selection.</summary>
        public Dictionary<string, string> LocationSettlementOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        public EnemySpawnTierWeightsConfig GetSpawnTierWeights(SettlementType settlementType)
        {
            SpawnTierWeightsBySettlement ??= new EnemySpawnTierWeightsBySettlementConfig();
            return SpawnTierWeightsBySettlement.Get(settlementType);
        }

        public void EnsureSanitizedDefaults()
        {
            if (GlobalMultipliers != null)
            {
                var g = GlobalMultipliers;
                g.EnsurePositiveMultipliers();
                AttributeScale = g.DamageMultiplier;
                ArmorScale = g.ArmorMultiplier;
                if (Math.Abs(g.HealthMultiplier - 1.0) > 1e-9)
                {
                    HealthCurve ??= new EnemyDamageCurveConfig();
                    if (!HealthCurve.Enabled) { HealthCurve.Enabled = true; HealthCurve.Anchors = new(); HealthCurve.Bands = new(); HealthCurve.GrowthPerLevel = 0; HealthCurve.BaseMultiplier = 1.0; }
                    HealthCurve.BaseMultiplier *= g.HealthMultiplier;
                }
                GlobalMultipliers = null;
            }
            if (AttributeScale <= 0) AttributeScale = 1.0;
            if (ArmorScale <= 0) ArmorScale = 1.0;
            ProgressionScales ??= new EnemyProgressionScalesConfig();
            ProgressionScales.EnsurePositiveScales();
            SpawnTierWeights ??= new EnemySpawnTierWeightsConfig();
            SpawnTierWeightsBySettlement ??= new EnemySpawnTierWeightsBySettlementConfig();
            SpawnTierWeightsBySettlement.EnsureFromLegacy(SpawnTierWeights);
            SpawnTierWeightsBySettlement.EnsureSanitized();
            SpawnTierWeights = CloneSpawnWeights(SpawnTierWeightsBySettlement.Rural);
            LocationSettlementOverrides ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            BaselineStats ??= new BaselineStatsConfig();
            BaselineStats.EnsureValidNonEmptyBaseline();
            ScalingPerLevel ??= new ScalingPerLevelConfig();
            Archetypes ??= new Dictionary<string, ArchetypeMultipliersConfig>();
            ArchetypeCombat = new Dictionary<string, ArchetypeCombatConfig>(
                ArchetypeCombat ?? new Dictionary<string, ArchetypeCombatConfig>(), StringComparer.OrdinalIgnoreCase);
            PackSizeCurve ??= new EnemyDamageCurveConfig();
            if (BaseDamageCurve == null || !BaseDamageCurve.Enabled
                || ((BaseDamageCurve.Anchors?.Count ?? 0) == 0 && (BaseDamageCurve.Bands?.Count ?? 0) == 0 && BaseDamageCurve.GrowthPerLevel == 0))
                BaseDamageCurve = DefaultBaseDamageCurve();
            Identity ??= new EnemyIdentityConfig();
            Identity.Calibration = new Dictionary<string, List<EnemyDamageCurveAnchor>>(
                Identity.Calibration ?? new Dictionary<string, List<EnemyDamageCurveAnchor>>(), StringComparer.OrdinalIgnoreCase);
            if (LevelVariance <= 0)
                LevelVariance = 1;
            if (AttributeGrowthBudgetPerLevel <= 0)
                AttributeGrowthBudgetPerLevel = 6.0;
            EnsureDefaultArchetypes();
        }

        private void EnsureDefaultArchetypes()
        {
            Archetypes ??= new Dictionary<string, ArchetypeMultipliersConfig>();
            EnsureArchetype("Berserker", 0.8, 1.5, 0.9, 0.9, 0.8, 0.5);
            EnsureArchetype("Guardian", 1.0, 0.8, 0.8, 0.8, 0.8, 1.8);
            EnsureArchetype("Assassin", 0.7, 1.0, 1.6, 1.2, 1.0, 0.4);
            EnsureArchetype("Brute", 1.6, 1.0, 0.7, 0.7, 0.7, 0.8);
            EnsureArchetype("Mage", 0.6, 0.6, 0.8, 0.8, 1.8, 0.3);
            EnsureArchetype("Acrobat", 0.75, 0.9, 1.5, 1.3, 0.9, 0.35);
        }

        private void EnsureArchetype(string name, double health, double str, double agi, double tec, double intel, double armor)
        {
            if (!Archetypes.ContainsKey(name))
            {
                Archetypes[name] = new ArchetypeMultipliersConfig
                {
                    Health = health,
                    Strength = str,
                    Agility = agi,
                    Technique = tec,
                    Intelligence = intel,
                    Armor = armor
                };
            }
        }

        private static EnemySpawnTierWeightsConfig CloneSpawnWeights(EnemySpawnTierWeightsConfig source) => new()
        {
            CommonPercent = source.CommonPercent,
            UncommonBiomePercent = source.UncommonBiomePercent,
            UncommonRegionPercent = source.UncommonRegionPercent,
            UncommonLocationPercent = source.UncommonLocationPercent,
            RareLocationPercent = source.RareLocationPercent,
            AnywherePercent = source.AnywherePercent
        };
    }

    /// <summary>
    /// Global multipliers applied to all enemies
    /// </summary>
    /// <summary>Legacy (pre-2026-11-05 patches): see <see cref="EnemySystemConfig.GlobalMultipliers"/>.</summary>
    public class GlobalMultipliersConfig
    {
        public double HealthMultiplier { get; set; } = 1.0;
        public double DamageMultiplier { get; set; } = 1.0;
        public double ArmorMultiplier { get; set; } = 1.0;
        public double SpeedMultiplier { get; set; } = 1.0;
        public string Description { get; set; } = "";

        public void EnsurePositiveMultipliers()
        {
            if (HealthMultiplier <= 0)
                HealthMultiplier = 1.0;
            if (DamageMultiplier <= 0)
                DamageMultiplier = 1.0;
            if (ArmorMultiplier <= 0)
                ArmorMultiplier = 1.0;
            if (SpeedMultiplier <= 0)
                SpeedMultiplier = 1.0;
        }
    }

    /// <summary>
    /// Baseline stats that all enemies start with
    /// </summary>
    public class BaselineStatsConfig
    {
        public int Health { get; set; } = 50;
        public int Strength { get; set; } = 3;
        public int Agility { get; set; } = 3;
        public int Technique { get; set; } = 3;
        public int Intelligence { get; set; } = 3;
        public int Armor { get; set; } = 2;
        /// <summary>
        /// Enemy weapon base damage. 0 = legacy behavior (enemy weapons copy the hero's
        /// <c>weaponScaling.startingWeaponDamage</c>, which couples enemy damage to hero damage).
        /// </summary>
        public int WeaponDamage { get; set; }
        public string Description { get; set; } = "";

        public void EnsureValidNonEmptyBaseline()
        {
            if (Health <= 0)
                Health = 50;
            if (Strength <= 0)
                Strength = 3;
            if (Agility <= 0)
                Agility = 3;
            if (Technique <= 0)
                Technique = 3;
            if (Intelligence <= 0)
                Intelligence = 3;
            if (Armor < 0)
                Armor = 0;
        }
    }


    /// <summary>
    /// Stat multipliers for each archetype
    /// </summary>
    public class ArchetypeMultipliersConfig
    {
        public double Health { get; set; } = 1.0;
        public double Strength { get; set; } = 1.0;
        public double Agility { get; set; } = 1.0;
        public double Technique { get; set; } = 1.0;
        public double Intelligence { get; set; } = 1.0;
        public double Armor { get; set; } = 1.0;
        public string Description { get; set; } = "";
    }

    /// <summary>
    /// Archetype combat tuning: <see cref="AttackTime"/> multiplies swing time (below 1 = faster),
    /// <see cref="Damage"/> multiplies outgoing damage. Null keeps the archetype default.
    /// </summary>
    public class ArchetypeCombatConfig
    {
        public double? AttackTime { get; set; }
        public double? Damage { get; set; }
    }

    /// <summary>
    /// Enemy identity mode. When enabled, an enemy's damage base, swing time and HP come from level references
    /// (every enemy is equally dangerous at its level) and its growth row only sets its shape: AGI-leaning enemies
    /// swing faster and hit lighter, STR-leaning ones swing slower and hit harder, tanky ones have more HP and hit
    /// lighter. Shape strength rises from <see cref="IntensityAtLevel1"/> to 1 at <see cref="FullIntensityLevel"/>.
    /// <see cref="Calibration"/> (enemy name → level anchors, solved by ENEMYCAL) evens out what each enemy's actions add.
    /// </summary>
    public class EnemyIdentityConfig
    {
        public bool Enabled { get; set; }
        public double IntensityAtLevel1 { get; set; } = 0.5;
        public int FullIntensityLevel { get; set; } = 50;
        /// <summary>Swing time = (AGI/STR growth ratio ÷ reference)^(−exponent × intensity).</summary>
        public double SpeedExponent { get; set; } = 0.3;
        public double ReferenceAgilityStrengthRatio { get; set; } = 2.15;
        public double ReferenceHealthGrowthPercent { get; set; } = 4.29;
        /// <summary>Reference L1 attribute value; references grow by the attribute growth budget ÷ 4 per level.</summary>
        public double ReferenceBaseAttribute { get; set; } = 3.0;
        public Dictionary<string, List<EnemyDamageCurveAnchor>> Calibration { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

}
