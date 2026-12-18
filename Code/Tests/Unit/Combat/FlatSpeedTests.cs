using System;
using RPGGame;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.Formatting;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>Whole-number SPEED (Documentation/FLAT_SPEED.md).</summary>
    public static class FlatSpeedTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== FlatSpeed Tests ===\n");
            _run = _passed = _failed = 0;
            var combat = GameConfiguration.Instance.Combat;
            var flat = combat.FlatSpeed;
            double spread = combat.WeaponSpeedSpread;
            try
            {
                combat.WeaponSpeedSpread = 0.7;
                combat.FlatSpeed = new FlatSpeedConfig();
                Eq(false, FlatSpeed.Enabled, "off by default");
                combat.FlatSpeed = new FlatSpeedConfig { Enabled = true };

                foreach (var (agi, speed) in new[] { (1, 0), (10, 0), (20, 6), (50, 24), (100, 44), (130, 51), (200, 69), (300, 84), (500, 114) })
                    Eq(speed, FlatSpeed.Agility(agi), $"AGI {agi}");
                foreach (var (catalog, speed) in new[] { (1.4, 10), (1.5, 10), (1.3, 16), (1.07, 32), (0.61, 86), (0.1, 100) })
                    Eq(speed, FlatSpeed.Weapon(Weapon(catalog)), $"weapon {catalog}");
                Eq(35, FlatSpeed.Weapon(null), "unarmed");
                foreach (var (length, speed) in new[] { (1.0, 0), (0.5, 100), (0.8, 25), (1.5, -33), (2.5, -60) })
                    Eq(speed, FlatSpeed.Action(length), $"action length {length}");
                Eq(952L, FlatSpeed.Ticks(105), "1000 / 105 = 9.52s");

                HeroSwing();
                AgilityCurve();
                EnemyTypeScalesTime();
                LimitsHold();
            }
            finally
            {
                combat.FlatSpeed = flat;
                combat.WeaponSpeedSpread = spread;
            }
            TestBase.PrintSummary("FlatSpeed Tests", _run, _passed, _failed);
        }

        private static void AgilityCurve()
        {
            var saved = GameConfiguration.Instance.Combat.FlatSpeed;
            try
            {
                GameConfiguration.Instance.Combat.FlatSpeed = new FlatSpeedConfig { Enabled = true, AgilityCurvePower = 1.2, AgilityCurveEnd = 1000 };
                foreach (var (agi, bp) in new[] { (0, 10000L), (100, 8812L), (500, 4353L), (1000, 1L), (1500, 1L) })
                    Eq(bp, FlatSpeed.AgilityTimeBp(agi), $"AGI time bp at {agi}");
                True(FlatSpeed.AgilityTimeBp(10) - FlatSpeed.AgilityTimeBp(20) > FlatSpeed.AgilityTimeBp(500) - FlatSpeed.AgilityTimeBp(510),
                    "early AGI is worth more than late AGI");

                var hero = TestDataBuilders.Character().WithName("Curve").WithStats(10, 100, 10, 10).Build();
                hero.Weapon = Weapon(1.07);
                var b = SpeedCalculator.GetBreakdown(hero);
                Eq(0, b.FlatAgility, "AGI adds no SPEED on the curve");
                long expected = FlatSpeed.Ticks(FlatSpeed.Clamp(b.FlatTotal), FlatSpeed.AgilityTime(hero.GetEffectiveAgility()));
                Eq(Math.Max(FlatSpeed.FloorTicks, expected), b.FinalTicks, "AGI multiplies the swing time");
            }
            finally
            {
                GameConfiguration.Instance.Combat.FlatSpeed = saved;
            }
        }

        private static void HeroSwing()
        {
            var hero = TestDataBuilders.Character().WithName("Flat").WithStats(10, 10, 10, 10).Build();
            hero.Weapon = Weapon(1.07);
            var b = SpeedCalculator.GetBreakdown(hero);
            Eq(FlatSpeed.Clamp(100 + 32 + FlatSpeed.Agility(hero.GetEffectiveAgility()) + b.FlatBonus + 10 * b.WeaponSpeedPoints), b.DisplaySpeed, "hero SPEED is the sum");

            var slow = TestDataBuilders.CreateMockAction("Slow");
            slow.Length = 1.5;
            long expected = FlatSpeed.Ticks(FlatSpeed.Clamp(b.FlatTotal - 33));
            double shown = ActionSpeedCalculator.CalculateActualActionSpeed(hero, slow);
            var system = new ActionSpeedSystem();
            system.AddEntity(hero, hero.GetTotalAttackSpeed());
            double charged = system.ExecuteAction(hero, slow);
            Eq(RPGGame.Combat.FixedMath.TicksToSeconds(expected), charged, "a 1.5 length action takes 33 SPEED");
            Eq(charged, shown, "the shown time is the charged time");

            double normal = hero.GetTotalAttackSpeed();
            hero.Effects.SlowTurns = 2;
            hero.Effects.SlowMultiplier = 0.5;
            True(Math.Abs(hero.GetTotalAttackSpeed() - normal * 2) < 0.02, "Slow still multiplies the time");
        }

        private static void EnemyTypeScalesTime()
        {
            var enemy = TestDataBuilders.Enemy().WithName("FlatFoe").Build();
            var b = SpeedCalculator.GetBreakdown(enemy);
            Eq(135, b.FlatBase, "enemies start at 135");
            var quick = TestDataBuilders.CreateMockAction("Quick");
            quick.Length = 0.5;
            if (!enemy.UsesDirectCombatStats())
                Eq(Math.Max(FlatSpeed.FloorTicks, FlatSpeed.Ticks(FlatSpeed.Clamp(b.FlatTotal + 100), b.ArchetypeFactor)),
                    SpeedCalculator.FlatActionTicks(enemy, quick.Length, 0), "the action joins SPEED before the type scales the time");
        }

        private static void LimitsHold()
        {
            Eq(25, FlatSpeed.Clamp(-400), "lowest SPEED");
            Eq(500, FlatSpeed.Clamp(9000), "highest SPEED");
            var hero = TestDataBuilders.Character().WithName("Cap").WithStats(10, 10, 10, 10).Build();
            Eq(200L, SpeedCalculator.FlatActionTicks(hero, 1.0, 5000), "nothing goes under 2s");
        }

        private static WeaponItem Weapon(double speed) => new("Flat test", 1, 10, speed, WeaponType.Mace);

        private static void Eq<T>(T expected, T actual, string what) where T : System.IEquatable<T> =>
            TestBase.AssertEqual(expected, actual, what, ref _run, ref _passed, ref _failed);
        private static void True(bool ok, string what) =>
            TestBase.AssertTrue(ok, what, ref _run, ref _passed, ref _failed);
    }
}
