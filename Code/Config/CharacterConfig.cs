using System;
using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>
    /// Character-related configuration settings
    /// </summary>
    public class CharacterConfig
    {
        public const int RuntimeFallbackBaseHealth = 60;
        public const int TuningPanelMinBaseHealth = 20;

        public int PlayerBaseHealth { get; set; }
        public int HealthPerLevel { get; set; }
        public int EnemyHealthPerLevel { get; set; }

        /// <summary>
        /// Hero max-HP multiplier by level (same band/anchor form as the enemy curves). Off by default (×1).
        /// Hero max HP at level L = base + Σ step(l), step(l) = T(l) − T(l−1), T(l) = (base + perLevel·class·(l−1)) × curve(l),
        /// so saves, level-down and <see cref="Tuning.PlayerTuningApplier"/> stay consistent. Keep the multipliers non-decreasing.
        /// Used to keep hero HP on the same growth as enemy HP (enemy damage bands then scale by the same ratio).
        /// </summary>
        public EnemyDamageCurveConfig HealthCurve { get; set; } = new();

        /// <summary>
        /// Hero outgoing damage multiplier by level (same band/anchor form as the enemy curves). Off by default (×1).
        /// Applied in the SIDE bucket of <see cref="Combat.Calculators.DamageCalculator"/>, so it scales every hero hit
        /// (gear, cards, combos) without touching item generation. Lets a patch set the hero's damage growth per level.
        /// </summary>
        public EnemyDamageCurveConfig DamageCurve { get; set; } = new();

        /// <summary>
        /// When tuning JSON has non-positive values, <see cref="Character"/> uses <see cref="RuntimeFallbackBaseHealth"/> at runtime.
        /// Applying them after load keeps <see cref="GameConfiguration"/>, tools, and the variable editor aligned with gameplay.
        /// </summary>
        /// <param name="minimumWhenInvalid">Floor used when stored value is ≤0 (load uses 60; combat tuning UI uses 20).</param>
        public void EnsureValidPlayerHealthDefaults(int minimumWhenInvalid = RuntimeFallbackBaseHealth)
        {
            if (PlayerBaseHealth <= 0)
                PlayerBaseHealth = minimumWhenInvalid;
            if (HealthPerLevel <= 0)
                HealthPerLevel = 3;
        }

        /// <summary>Read-only effective base health for previews without mutating stored config.</summary>
        public int GetEffectivePlayerBaseHealth(int fallback = RuntimeFallbackBaseHealth) =>
            PlayerBaseHealth > 0 ? PlayerBaseHealth : fallback;
    }

    /// <summary>
    /// Character attributes configuration
    /// </summary>
    public class AttributesConfig
    {
        public AttributeSet PlayerBaseAttributes { get; set; } = new();
        public int PlayerAttributesPerLevel { get; set; }
        public int PlayerPrimaryStatPerLevel { get; set; } = 3;
        public int PlayerSecondaryStatPerLevel { get; set; } = 1;
        public int EnemyAttributesPerLevel { get; set; }
        public int EnemyPrimaryAttributeBonus { get; set; }
        public int IntelligenceRollBonusPer { get; set; }

        /// <summary>
        /// When <see cref="IntelligenceRollBonusPer"/> is omitted or zero in tuning JSON, roll bonus from INT is disabled.
        /// Legacy flat roll bonus per INT (unused; TECH milestone thresholds handle roll bands).
        /// </summary>
        public void EnsureValidIntelligenceRollBonusDefaults()
        {
            if (IntelligenceRollBonusPer <= 0)
                IntelligenceRollBonusPer = 10;
        }

        /// <summary>
        /// When all four base stats are zero or points-per-level is invalid, <see cref="CharacterStats"/> uses these fallbacks.
        /// Keeps loaded tuning consistent with new character creation.
        /// </summary>
        public void EnsureValidPlayerBaseStatDefaults()
        {
            PlayerBaseAttributes ??= new AttributeSet();
            var a = PlayerBaseAttributes;
            if (a.Strength == 0 && a.Agility == 0 && a.Technique == 0 && a.Intelligence == 0)
            {
                a.Strength = 10;
                a.Agility = 10;
                a.Technique = 10;
                a.Intelligence = 10;
            }
            if (PlayerAttributesPerLevel <= 0)
                PlayerAttributesPerLevel = 2;
            if (PlayerPrimaryStatPerLevel <= 0)
                PlayerPrimaryStatPerLevel = 3;
            if (PlayerSecondaryStatPerLevel <= 0)
                PlayerSecondaryStatPerLevel = 1;
        }
    }

    /// <summary>
    /// Base attribute set for characters
    /// </summary>
    public class AttributeSet
    {
        public int Strength { get; set; }
        public int Agility { get; set; }
        public int Technique { get; set; }
        public int Intelligence { get; set; }
    }

    /// <summary>
    /// Character progression and experience configuration
    /// </summary>
    public class ProgressionConfig
    {
        /// <summary>When &gt; 0, XP to go from level 1 to 2 is set to this value (whole curve scales proportionally). When 0, the L1→2 bar equals one full level-1 dungeon run.</summary>
        public int BaseXPToLevel2 { get; set; }
        /// <summary>Global multiplier on every level’s XP bar. When ≤0, treated as 1.0. (Bar shape is dungeon-paced: 1 at-level dungeon run at L1, 2 at L5, 3 at L20, 4 at L35… — see <see cref="CharacterProgression.GetXpRequiredToAdvanceFromLevel"/>.)</summary>
        public double XPScalingFactor { get; set; }
        public int EnemyXPBase { get; set; }
        public int EnemyXPPerLevel { get; set; }
        public int EnemyGoldBase { get; set; }
        public int EnemyGoldPerLevel { get; set; }

        /// <summary>
        /// Same numeric fallbacks as Enemy reward construction and XPRewardSystem when JSON stores non-positive values.
        /// </summary>
        public void EnsureValidEnemyXpAndGoldDefaults()
        {
            if (EnemyXPBase <= 0)
                EnemyXPBase = 25;
            if (EnemyXPPerLevel <= 0)
                EnemyXPPerLevel = 5;
            if (EnemyGoldBase <= 0)
                EnemyGoldBase = 10;
            if (EnemyGoldPerLevel <= 0)
                EnemyGoldPerLevel = 3;
        }
    }

    /// <summary>
    /// Experience system configuration
    /// </summary>
    public class ExperienceSystemConfig
    {
        public string BaseXPFormula { get; set; } = "";
        public int LevelCap { get; set; }
        public int StatPointsPerLevel { get; set; }
        public int SkillPointsPerLevel { get; set; }
        public int AttributeCap { get; set; }
        public string Description { get; set; } = "";
    }

    /// <summary>
    /// XP rewards configuration
    /// </summary>
    public class XPRewardsConfig
    {
        public string BaseXPFormula { get; set; } = "";
        public Dictionary<string, LevelDifficultyMultiplier> LevelDifferenceMultipliers { get; set; } = new();
        public DungeonCompletionBonusConfig DungeonCompletionBonus { get; set; } = new();
        public int MinimumXP { get; set; }
        public double MaximumXPMultiplier { get; set; }
    }

    /// <summary>
    /// Level difficulty multiplier configuration
    /// </summary>
    public class LevelDifficultyMultiplier
    {
        public int LevelDifference { get; set; }
        public double Multiplier { get; set; }
        public string Description { get; set; } = "";
    }

    /// <summary>
    /// Dungeon completion bonus configuration
    /// </summary>
    public class DungeonCompletionBonusConfig
    {
    }

    /// <summary>
    /// Class balance configuration
    /// </summary>
    public class ClassBalanceConfig
    {
        public ClassMultipliers Barbarian { get; set; } = new();
        public ClassMultipliers Warrior { get; set; } = new();
        public ClassMultipliers Rogue { get; set; } = new();
        public ClassMultipliers Wizard { get; set; } = new();
        public string Description { get; set; } = "";

        /// <summary>
        /// Non-positive multipliers are skipped at level-up health scaling; 1.0 matches the intended neutral multiplier so the variable editor reflects behavior.
        /// </summary>
        public void EnsureNonDegenerateClassMultipliers()
        {
            Barbarian.EnsurePositiveMultipliersOrOne();
            Warrior.EnsurePositiveMultipliersOrOne();
            Rogue.EnsurePositiveMultipliersOrOne();
            Wizard.EnsurePositiveMultipliersOrOne();
        }
    }

    /// <summary>
    /// Class multipliers configuration
    /// </summary>
    public class ClassMultipliers
    {
        public double HealthMultiplier { get; set; }
        /// <summary>Retired 2026-11-30 (as is <see cref="HealthMultiplier"/>): classes don't scale damage or HP. Kept so old
        /// patches load; nothing reads it.</summary>
        public double DamageMultiplier { get; set; }
        public double SpeedMultiplier { get; set; }

        /// <summary>Retired 2026-11-30 with <see cref="DamageMultiplier"/>: loaded from old patches, never applied.</summary>
        public EnemyDamageCurveConfig DamageCurve { get; set; } = new();

        public void EnsurePositiveMultipliersOrOne()
        {
            if (HealthMultiplier <= 0)
                HealthMultiplier = 1.0;
            if (DamageMultiplier <= 0)
                DamageMultiplier = 1.0;
            if (SpeedMultiplier <= 0)
                SpeedMultiplier = 1.0;
        }
    }
}
