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
