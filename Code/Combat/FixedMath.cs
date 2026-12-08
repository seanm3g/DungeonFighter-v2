using System;

namespace RPGGame.Combat
{
    /// <summary>
    /// The integer number model the combat engine follows (on-chain port contract, 2026-12-08;
    /// Documentation/Codex/11-onchain/integer-math.md). Everything a Solana program must reproduce is here:
    /// <list type="bullet">
    /// <item><b>Basis points:</b> multipliers and percents are integers where 10,000 = 1.0 (1% = 100 bp).</item>
    /// <item><b>Ticks:</b> time is whole ticks, 100 per second.</item>
    /// <item><b>Accumulator:</b> a chain of multipliers runs on a value held at 1/10,000 of a point
    /// (<see cref="Acc"/>); each multiply truncates at that resolution; the whole number comes from one floor at the end.</item>
    /// <item><b>Reductions:</b> each % reduction is its own step, floored to a whole number, never summed with another.</item>
    /// <item><b>Rounding:</b> floor (toward −∞) everywhere in gameplay. Doubles appear only when data is converted
    /// (<see cref="ToBp"/>, <see cref="ToTicks"/>), which a port does once when data is published.</item>
    /// </list>
    /// Every intermediate fits a signed 64-bit integer for the game's ranges (damage &lt; 10^6, multipliers &lt; 10^6 bp).
    /// </summary>
    public static class FixedMath
    {
        /// <summary>1.0 in basis points.</summary>
        public const long One = 10_000;

        /// <summary>Clock resolution: 1 second = 100 ticks.</summary>
        public const long TicksPerSecond = 100;

        /// <summary>
        /// Data conversion: a decimal multiplier (1.5) to basis points (15,000), nearest. Used where authored data or a
        /// build-only curve becomes an integer; never on a value that depends on the swing.
        /// </summary>
        public static long ToBp(double multiplier)
        {
            if (double.IsNaN(multiplier) || double.IsInfinity(multiplier))
                return One;
            return (long)Math.Round(multiplier * One, MidpointRounding.AwayFromZero);
        }

        /// <summary>Data conversion: a percent (12.5) to basis points (1,250), nearest.</summary>
        public static long PctToBp(double percent) => ToBp(percent / 100.0);

        /// <summary>Basis points back to a decimal, for display only.</summary>
        public static double FromBp(long bp) => bp / (double)One;

        /// <summary>
        /// Data conversion: seconds to whole ticks, floored. A tiny epsilon absorbs binary error so an authored 1.5 s
        /// is 150 ticks, not 149.
        /// </summary>
        public static long ToTicks(double seconds)
        {
            if (double.IsNaN(seconds) || seconds <= 0)
                return 0;
            if (double.IsInfinity(seconds))
                return long.MaxValue / 4;
            return (long)Math.Floor(seconds * TicksPerSecond + 1e-6);
        }

        /// <summary>Ticks to seconds, for display and legacy double APIs.</summary>
        public static double TicksToSeconds(long ticks) => ticks / (double)TicksPerSecond;

        /// <summary>Floor division (toward −∞), for either sign.</summary>
        public static long FloorDiv(long a, long b)
        {
            long q = a / b;
            if ((a % b != 0) && ((a < 0) != (b < 0)))
                q--;
            return q;
        }

        /// <summary>value × bp / 10,000, floored: one standalone % step (a reduction, or a single multiplier).</summary>
        public static long ApplyBp(long value, long bp) => FloorDiv(value * bp, One);

        /// <summary>value × bp / 10,000, floored, as an int.</summary>
        public static int ApplyBp(int value, long bp) => (int)ApplyBp((long)value, bp);

        /// <summary>floor(value × percent / 100), percent as basis points: "n% of max HP", "% of the hit".</summary>
        public static int PctOf(long value, double percent) => (int)ApplyBp(value, PctToBp(percent));

        /// <summary>floor(value × percent / 100 × count): "n% of max HP per stack". 128-bit intermediate.</summary>
        public static int PctOf(long value, double percent, double count)
        {
            Int128 p = (Int128)value * PctToBp(percent) * ToBp(count);
            Int128 d = (Int128)One * One;
            Int128 q = p / d;
            if (p % d != 0 && p < 0)
                q--;
            return (int)q;
        }

        /// <summary>floor(value × multiplier), multiplier as basis points: a single standalone multiply.</summary>
        public static int Times(long value, double multiplier) => (int)ApplyBp(value, ToBp(multiplier));

        /// <summary>
        /// A rule or data amount as whole units, floored at basis-point precision: 2.5 → 2, 0.9999999 → 1. Use for
        /// authored amounts that arrive as doubles.
        /// </summary>
        public static int Units(double amount) => (int)FloorDiv(ToBp(amount), One);

        /// <summary>floor(amount × count) with amount in basis points: "n per stack", "n per step".</summary>
        public static int Units(double amount, double count) => (int)FloorDiv(ToBp(amount) * ToBp(count), One * One);

        /// <summary>
        /// A curve value published as a per-level table entry, floored: enemy HP and hero HP per level. The curve itself
        /// (powers, logs) is evaluated once when data is published; a port stores the table (DF.exe ONCHAINTABLES).
        /// </summary>
        public static long TableFloor(double curveValue) => (long)Math.Floor(curveValue + 1e-6);

        /// <summary>
        /// The accumulator for a chain of multipliers: a value held at 1/10,000 of a point. Each <see cref="Mul"/>
        /// truncates at that resolution; <see cref="Whole"/> floors once to a whole number. <see cref="Fraction"/> is the
        /// part below one point (carried into the next tick of a multi-hit swing).
        /// </summary>
        public struct Acc
        {
            /// <summary>The value × 10,000.</summary>
            public long Raw;

            public static Acc Of(long whole) => new Acc { Raw = whole * One };

            /// <summary>× bp / 10,000, truncating below 1/10,000 of a point (floor).</summary>
            public Acc Mul(long bp)
            {
                Raw = FloorDiv(Raw * bp, One);
                return this;
            }

            /// <summary>÷ bp / 10,000 (a "+X% faster" divisor), truncating below 1/10,000 (floor).</summary>
            public Acc Div(long bp)
            {
                Raw = FloorDiv(Raw * One, Math.Max(1, bp));
                return this;
            }

            /// <summary>Adds a fraction carried from an earlier tick (in 1/10,000 points).</summary>
            public Acc AddRaw(long raw)
            {
                Raw += raw;
                return this;
            }

            public long Whole => FloorDiv(Raw, One);
            public long Fraction => Raw - Whole * One;
        }
    }
}
