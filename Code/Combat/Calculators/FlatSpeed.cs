using System;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// The whole-number SPEED math (<see cref="FlatSpeedConfig"/>): what each source adds, and the time a total gives.
    /// <see cref="SpeedCalculator"/> gathers the sources; everything here is plain arithmetic.
    /// </summary>
    public static class FlatSpeed
    {
        private static FlatSpeedConfig Cfg => GameConfiguration.Instance.Combat.FlatSpeed ??= new FlatSpeedConfig();

        public static bool Enabled => Cfg.Enabled;

        /// <summary>The weapon's own SPEED, never negative: its catalog time against the slowest weapon's, then clamped.</summary>
        public static int Weapon(WeaponItem? w)
        {
            var c = Cfg;
            if (w == null)
                return c.Unarmed;
            double slowest = 1.0 + (c.SlowestWeaponAttackSpeed - 1.0) * Math.Max(0.0, GameConfiguration.Instance.Combat.WeaponSpeedSpread);
            double speed = 100.0 * slowest / SpeedCalculator.GetWeaponAttackTimeMultiplier(w) - 100.0 + c.WeaponMinimum;
            return Math.Clamp(Nearest(speed), c.WeaponMinimum, Math.Max(c.WeaponMinimum, c.WeaponMaximum));
        }

        /// <summary>SPEED from AGI, never negative: each bracket's points × its rate, floored once.</summary>
        public static int Agility(int agility)
        {
            var c = Cfg;
            long bp = 0;
            int from = c.AgilityStart;
            foreach (var b in c.GetAgilityBrackets())
            {
                int to = b.UpTo <= 0 ? agility : Math.Min(agility, b.UpTo);
                if (to > from)
                {
                    bp += (to - from) * FixedMath.ToBp(b.PerPoint);
                    from = to;
                }
            }
            return (int)FixedMath.FloorDiv(bp, FixedMath.One);
        }

        /// <summary>True when AGI multiplies swing time on a curve (<see cref="FlatSpeedConfig.AgilityCurvePower"/>) instead of adding SPEED.</summary>
        public static bool AgilityCurve => Cfg.AgilityCurvePower > 0;

        /// <summary>
        /// AGI's swing-time multiplier in basis points: (1 − AGI ÷ end)^power, 10,000 at AGI 0 down to 1 at the end
        /// (never 0, so a swing always takes time). 10,000 when the curve is off.
        /// </summary>
        public static long AgilityTimeBp(int agility)
        {
            var c = Cfg;
            if (c.AgilityCurvePower <= 0)
                return FixedMath.One;
            int end = Math.Max(1, c.AgilityCurveEnd);
            double left = 1.0 - Math.Clamp(agility, 0, end) / (double)end;
            return Math.Max(1, FixedMath.ToBp(Math.Pow(left, c.AgilityCurvePower)));
        }

        /// <summary><see cref="AgilityTimeBp"/> as a multiplier (1.0 = no change).</summary>
        public static double AgilityTime(int agility) => FixedMath.FromBp(AgilityTimeBp(agility));

        /// <summary>An action's SPEED: 1.0 length = 0, shorter is positive, longer is negative.</summary>
        public static int Action(double length) => length <= 0 ? 0 : Nearest(100.0 / length - 100.0);

        /// <summary>SPEED from weapon speed points.</summary>
        public static double Points(double points) => points * Cfg.PerWeaponSpeedPoint;

        public static int Clamp(double total) =>
            (int)Math.Clamp(Math.Floor(total + 1e-6), Math.Max(1, Cfg.Minimum), Math.Max(Cfg.Minimum, Cfg.Maximum));

        /// <summary>Ticks for <paramref name="speed"/>, × <paramref name="timeFactor"/> (Slow, enemy type), one floor.</summary>
        public static long Ticks(long speed, double timeFactor = 1.0) =>
            Math.Max(1, FixedMath.FloorDiv(
                Cfg.SecondsNumerator * FixedMath.TicksPerSecond * FixedMath.ToBp(timeFactor),
                Math.Max(1, speed) * FixedMath.One));

        /// <summary>Time at the top SPEED.</summary>
        public static long FloorTicks => Ticks(Math.Max(Cfg.Minimum, Cfg.Maximum));

        /// <summary>The SPEED that an authored swing time equals (lab dummies with direct stats).</summary>
        public static int FromSeconds(double seconds) =>
            seconds <= 0 ? Cfg.Maximum : Nearest(Cfg.SecondsNumerator / seconds);

        public static int Base => Cfg.Base;
        public static int EnemyBase => Cfg.EnemyBase;

        /// <summary>"+25" / "-33" / "+0".</summary>
        public static string Signed(double speed) =>
            Nearest(speed).ToString("+0;-0;+0", System.Globalization.CultureInfo.InvariantCulture);

        private static int Nearest(double v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
    }
}
