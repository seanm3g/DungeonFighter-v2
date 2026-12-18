using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using RPGGame.Combat.Calculators;

namespace RPGGame.Combat
{
    /// <summary>
    /// <c>DF.exe ONCHAINTABLES [out.json]</c>: writes the curve tables the integer engine reads, as integers, for the
    /// Solana port to store instead of evaluating powers and logs (Codex 11-onchain/integer-math.md#precomputed-tables).
    /// Every value is exactly what the engine uses for the active data, patch and card set.
    /// </summary>
    public static class OnChainTables
    {
        public const int MaxLevel = 30;
        public const int MaxAgility = 400;

        public static string Write(string? path)
        {
            path ??= GameConstants.GetGameDataFilePath("OnChainTables.json");
            var cfg = GameConfiguration.Instance;
            var combat = cfg.Combat;

            var agi = new List<long>();
            for (int a = 0; a <= MaxAgility; a++)
                agi.Add(FixedMath.ToBp(SpeedCalculator.GetAgilitySpeedMultiplier(a)));

            var enemyDamage = new List<long>();
            var enemyHealth = new List<long>();
            var heroHealth = new List<long>();
            var xpToNext = new List<long>();
            for (int level = 1; level <= MaxLevel; level++)
            {
                enemyDamage.Add(FixedMath.ToBp(Calculators.DamageCalculator.GetEnemyBaseDamageCurveAt(level)));
                enemyHealth.Add(FixedMath.ToBp(cfg.EnemySystem?.HealthCurve?.MultiplierAt(level) ?? 1.0));
                var heroCurve = cfg.Character.HealthCurve;
                heroHealth.Add(FixedMath.ToBp(heroCurve != null && heroCurve.Enabled ? heroCurve.MultiplierAt(level) : 1.0));
                xpToNext.Add(CharacterProgression.GetXpRequiredToAdvanceFromLevel(level));
            }

            var doc = new Dictionary<string, object>
            {
                ["units"] = new Dictionary<string, object>
                {
                    ["bp"] = FixedMath.One,
                    ["ticksPerSecond"] = FixedMath.TicksPerSecond,
                    ["note"] = "Multipliers in basis points (10,000 = 1.0). Index 0 of a level table is level 1."
                },
                ["knobs"] = new Dictionary<string, object>
                {
                    ["armorK"] = ClassDefenseCalculator.GetKPoints(),
                    ["baseAttackTicks"] = FixedMath.ToTicks(combat.BaseAttackTime),
                    ["minimumAttackTicks"] = FixedMath.ToTicks(combat.MinimumAttackTime),
                    ["critBp"] = FixedMath.ToBp(cfg.CombatBalance.CriticalHitDamageMultiplier),
                    ["focusPerStackBp"] = FixedMath.ToBp(combat.StatusFocusDamagePerStack),
                    ["weakenBp"] = FixedMath.ToBp(combat.StatusWeakenDamageMultiplier),
                    ["hardenPerStackBp"] = FixedMath.ToBp(combat.StatusHardenDefensePerStack),
                    ["strengthPerPointBp"] = FixedMath.ToBp(combat.StrengthDamagePerPoint),
                    ["intelligencePerPointBp"] = FixedMath.ToBp(combat.IntelligenceAmpPerPoint),
                    ["chainGrowthBp"] = FixedMath.ToBp(cfg.ComboSystem.ComboChainGrowth),
                    ["dotIntervalTicks"] = FixedMath.ToTicks(cfg.Poison.TickInterval > 0 ? cfg.Poison.TickInterval : 5.0),
                    ["dotPerLevelBp"] = FixedMath.ToBp(combat.DotDamagePerLevel),
                    ["minimumDamage"] = Math.Max(1, combat.MinimumDamage),
                    ["maximumDamageCap"] = combat.MaximumDamageCap,
                },
                ["agilitySpeedBp"] = agi,
                // Armor needed for 1%, 2%, ... 100% at armorK 100 (index 0 = 1%).
                ["armorForPercent"] = ClassDefenseCalculator.ArmorForPercent,
                // Enemy BASE damage per level in basis points (points × 10,000), before the enemy's hit shape (2026-12-14).
                ["enemyBaseDamageBp"] = enemyDamage,
                ["enemyHealthCurveBp"] = enemyHealth,
                ["heroHealthCurveBp"] = heroHealth,
                ["xpToNextLevel"] = xpToNext,
            };
            if (FlatSpeed.Enabled)
            {
                // Whole-number SPEED replaces agilitySpeedBp: ticks = floor(numerator × 100 ÷ SPEED). Index = AGI.
                var agiSpeed = new List<int>();
                for (int a = 0; a <= MaxAgility; a++)
                    agiSpeed.Add(FlatSpeed.Agility(a));
                doc["flatSpeed"] = combat.FlatSpeed;
                doc["flatAgilitySpeed"] = agiSpeed;
                if (FlatSpeed.AgilityCurve)
                {
                    // AGI curve: the hero's time × this (bp), and flatAgilitySpeed is not added. Index = AGI.
                    var agiTime = new List<long>();
                    for (int a = 0; a <= Math.Max(MaxAgility, combat.FlatSpeed.AgilityCurveEnd); a++)
                        agiTime.Add(FlatSpeed.AgilityTimeBp(a));
                    doc["flatAgilityTimeBp"] = agiTime;
                }
            }
            File.WriteAllText(path, JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
            return path;
        }
    }
}
