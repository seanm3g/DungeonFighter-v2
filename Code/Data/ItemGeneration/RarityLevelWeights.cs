using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat;

namespace RPGGame
{
    /// <summary>One rarity's row in <c>lootSystem.itemGeneration.rarityByDungeonLevel</c>. Whole numbers only.</summary>
    public sealed class RarityLevelWeight
    {
        /// <summary>Weight before any dungeon level counts; negative keeps the rarity locked until levels make up for it.</summary>
        public int Start { get; set; }

        /// <summary>Share of the 100 weight per dungeon level this rarity gains, in basis points (10,000 = all of it).</summary>
        public int ScalerBp { get; set; }
    }

    /// <summary>
    /// Rarity weights that grow with the dungeon level (user 2026-12-29). Integer math only, one division:
    /// <c>weight = start + floor(level × scalerBp × (100 + magic find) / 10,000)</c>. A rarity can be picked by the first
    /// roll once its weight is 1 or more, so magic find also opens rarities earlier. The rarity roll-up ignores these locks
    /// and is not scaled by magic find. A patch without the rows keeps the fixed <c>RarityTable.json</c> weights.
    /// </summary>
    public static class RarityLevelWeights
    {
        public const int MaxMagicFind = 100;

        public static bool IsActive(ItemGenerationConfig? cfg) => cfg?.RarityByDungeonLevel is { Count: > 0 };

        /// <summary>Magic find as the whole number the weights use, 0 to <see cref="MaxMagicFind"/>.</summary>
        public static int WholeMagicFind(double magicFind) =>
            FixedMath.Units(Math.Clamp(double.IsNaN(magicFind) ? 0 : magicFind, 0, MaxMagicFind));

        /// <summary>The weight of one row; 0 while locked.</summary>
        public static long Weight(RarityLevelWeight row, int dungeonLevel, int magicFind)
        {
            long level = Math.Clamp(dungeonLevel, GameConstants.MIN_DUNGEON_LEVEL, GameConstants.MAX_DUNGEON_LEVEL);
            long find = 100 + Math.Clamp(magicFind, 0, MaxMagicFind);
            return Math.Max(0, row.Start + FixedMath.FloorDiv(level * row.ScalerBp * find, FixedMath.One));
        }

        /// <summary>The weight of a rarity by name; a rarity with no row is locked (0).</summary>
        public static long Weight(ItemGenerationConfig cfg, string? rarity, int dungeonLevel, int magicFind)
        {
            if (rarity != null && cfg.RarityByDungeonLevel != null)
                foreach (var kv in cfg.RarityByDungeonLevel)
                    if (kv.Value != null && string.Equals(kv.Key, rarity.Trim(), StringComparison.OrdinalIgnoreCase))
                        return Weight(kv.Value, dungeonLevel, magicFind);
            return 0;
        }

        /// <summary>First dungeon level whose first roll can pick <paramref name="rarity"/> with this magic find; 0 = none up to 100.</summary>
        public static int OpensAt(ItemGenerationConfig cfg, string? rarity, int magicFind)
        {
            for (int level = GameConstants.MIN_DUNGEON_LEVEL; level <= GameConstants.MAX_DUNGEON_LEVEL; level++)
                if (Weight(cfg, rarity, level, magicFind) > 0)
                    return level;
            return 0;
        }

        /// <summary>
        /// Percent of drops per rarity after the roll-up, for previews. <paramref name="firstRollPercent"/> is in rarity order.
        /// </summary>
        public static double[] AfterRollUp(IReadOnlyList<double> firstRollPercent, RollUpRule? rule)
        {
            var result = new double[firstRollPercent.Count];
            int last = result.Length - 1;
            for (int from = 0; from <= last; from++)
            {
                double remaining = firstRollPercent[from];
                double chance = Math.Clamp(rule?.Chance ?? 0, 0, 1);
                int at = from;
                for (int step = 0; step < (rule?.Max ?? 0) && at < last; step++)
                {
                    double up = remaining * chance;
                    result[at] += remaining - up;
                    remaining = up;
                    chance *= rule!.Decay;
                    at++;
                }
                result[at] += remaining;
            }
            return result;
        }
    }
}
