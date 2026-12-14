using System;
using RPGGame.World.Tags;

namespace RPGGame
{
    /// <summary>
    /// Per-enemy combat shape for <see cref="EnemyIdentityConfig"/> mode. Damage base, swing time and HP come
    /// from level references; the multipliers here only redistribute threat between speed, hit size and HP.
    /// </summary>
    public sealed class EnemyIdentityProfile
    {
        /// <summary>Swing time × this (below 1 = faster). Includes the archetype attack time.</summary>
        public double AttackTime { get; init; } = 1.0;
        /// <summary>Max HP × this.</summary>
        public double Health { get; init; } = 1.0;
        /// <summary>Damage per hit × this (AttackTime ÷ Health, so speed and HP shape do not change threat).</summary>
        public double HitDamage { get; init; } = 1.0;
        /// <summary>
        /// Per-enemy calibration from <see cref="EnemyIdentityConfig.Calibration"/> at this level. Not read by combat since
        /// 2026-12-14 (Documentation/ENEMY_DAMAGE_REWORK_2026-12-14.md); kept so older patches' tables still load.
        /// </summary>
        public double Calibration { get; init; } = 1.0;
    }

    public static class EnemyIdentity
    {
        /// <summary>Shape strength at <paramref name="level"/>: <see cref="EnemyIdentityConfig.IntensityAtLevel1"/> at L1, 1 from the full level on.</summary>
        public static double IntensityAt(int level, EnemyIdentityConfig config)
        {
            double start = Math.Clamp(config.IntensityAtLevel1, 0.0, 1.0);
            int full = Math.Max(2, config.FullIntensityLevel);
            double t = Math.Clamp((level - 1) / (double)(full - 1), 0.0, 1.0);
            return start + (1.0 - start) * t;
        }

        /// <summary>Null when identity mode is off.</summary>
        public static EnemyIdentityProfile? Resolve(EnemyData data, int level, EnemySystemConfig enemySystem)
        {
            var config = enemySystem.Identity;
            if (config == null || !config.Enabled)
                return null;

            double intensity = IntensityAt(level, config);

            var (str, agi, _, _) = EnemyStatCalculator.ComputeNormalizedAttributeGrowthPerLevel(
                data.GrowthPerLevel, enemySystem.AttributeGrowthBudgetPerLevel);
            double refRatio = config.ReferenceAgilityStrengthRatio > 0 ? config.ReferenceAgilityStrengthRatio : 1.0;
            double ratio = Math.Clamp((agi + 0.5) / (str + 0.5) / refRatio, 0.25, 4.0);
            double attackTime = Math.Pow(ratio, -config.SpeedExponent * intensity);

            TagDefinitions.TryParseEnemyArchetype(data.Archetype, out var archetype);
            var profile = ArchetypeManager.GetArchetypeProfile(archetype);
            attackTime *= Math.Pow(ArchetypeManager.GetArchetypeAttackTimeMultiplier(profile), intensity);
            // Authored tempo applies at full strength from L1 so slow/heavy and fast/swarm enemies feel different at once.
            attackTime *= EnemyTempo.AttackTimeMultiplier(data.Tempo);

            double refGrowth = config.ReferenceHealthGrowthPercent > 0 ? config.ReferenceHealthGrowthPercent : 1.0;
            double growth = data.HealthGrowthPercent ?? refGrowth;
            double healthPercent = (data.HealthPercent ?? 100.0) / 100.0;
            double healthShape = Math.Max(0.1, profile.HealthMultiplier * healthPercent * growth / refGrowth);
            double health = Math.Pow(healthShape, intensity);

            double calibration = 1.0;
            if (config.Calibration != null && config.Calibration.TryGetValue(data.Name, out var anchors) && anchors?.Count > 0)
                calibration = new EnemyDamageCurveConfig { Enabled = true, Anchors = anchors }.MultiplierAt(level);

            return new EnemyIdentityProfile
            {
                AttackTime = attackTime,
                Health = health,
                HitDamage = attackTime / health,
                Calibration = calibration
            };
        }
    }
}
