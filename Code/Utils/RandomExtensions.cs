using System;
using System.Collections.Generic;
using RPGGame.Combat;

namespace RPGGame
{
    /// <summary>
    /// The integer draw shapes gameplay uses (Codex 11-onchain/integer-math.md and randomness.md). Every gameplay chance,
    /// weighted pick and value roll goes through one of these, so a port implements exactly these few mappings:
    /// <list type="bullet">
    /// <item><see cref="Chance"/>: one draw in [0, 10,000), success below the chance in basis points.</item>
    /// <item><see cref="PercentRoll"/>: one draw in [0, 10,000), read as a percent with two decimals.</item>
    /// <item><see cref="PickIndex"/>: weights to basis points, one draw in [0, total), walk the list in order.</item>
    /// <item><see cref="RollInt"/> / <see cref="RollCenti"/>: a uniform integer (or hundredth) between two bounds, inclusive.</item>
    /// </list>
    /// </summary>
    public static class RandomExtensions
    {
        /// <summary>True with probability <paramref name="p"/> (0..1), drawn as an integer in [0, 10,000) below p in bp.</summary>
        public static bool Chance(this Random r, double p) => r.Next(10_000) < FixedMath.ToBp(p);

        /// <summary>A percent in [0, 100) with two decimals: one integer draw in [0, 10,000) ÷ 100.</summary>
        public static double PercentRoll(this Random r) => r.Next(10_000) / 100.0;

        /// <summary>
        /// Weighted pick: each weight becomes basis points (negative = 0), one draw in [0, total), walk in list order.
        /// Uniform over the list when every weight is 0.
        /// </summary>
        public static int PickIndex(this Random r, IReadOnlyList<double> weights)
        {
            var bp = new List<long>(weights.Count);
            foreach (double w in weights)
                bp.Add(Math.Max(0, FixedMath.ToBp(w)));
            int i = RandomUtility.WeightedIndex(bp, r);
            return i >= 0 ? i : r.Next(weights.Count);
        }

        /// <summary>Weighted pick over <paramref name="options"/> (see <see cref="PickIndex"/>).</summary>
        public static T Pick<T>(this Random r, IReadOnlyList<T> options, Func<T, double> weight)
        {
            var w = new double[options.Count];
            for (int i = 0; i < options.Count; i++)
                w[i] = weight(options[i]);
            return options[r.PickIndex(w)];
        }

        /// <summary>A uniform integer between round(lo) and round(hi), both included.</summary>
        public static int RollInt(this Random r, double lo, double hi)
        {
            int a = (int)Math.Round(lo, MidpointRounding.AwayFromZero);
            int b = (int)Math.Round(hi, MidpointRounding.AwayFromZero);
            if (b <= a)
                return a;
            return r.Next(a, b + 1);
        }

        /// <summary>A uniform value on the hundredths grid between lo and hi, both included (rolled item values).</summary>
        public static double RollCenti(this Random r, double lo, double hi)
        {
            int a = (int)Math.Round(lo * 100, MidpointRounding.AwayFromZero);
            int b = (int)Math.Round(hi * 100, MidpointRounding.AwayFromZero);
            if (b <= a)
                return a / 100.0;
            return r.Next(a, b + 1) / 100.0;
        }
    }
}
