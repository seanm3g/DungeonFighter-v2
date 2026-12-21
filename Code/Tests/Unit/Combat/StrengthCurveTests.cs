using System;
using RPGGame;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>STR → damage curve (CombatConfig.StrengthCurvePower, 2026-12-18).</summary>
    public static class StrengthCurveTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== StrengthCurve Tests ===\n");
            _run = _passed = _failed = 0;
            var c = GameConfiguration.Instance.Combat;
            double perPoint = c.StrengthDamagePerPoint, power = c.StrengthCurvePower, max = c.StrengthCurveMaxBonus;
            int end = c.StrengthCurveEnd;
            try
            {
                c.StrengthDamagePerPoint = 0.015;
                c.StrengthCurvePower = 0;
                Near(1.5, CharacterFacade.StrengthDamageBonus(100), "curve off: linear 100 × 0.015");

                c.StrengthCurvePower = 1.5;
                c.StrengthCurveEnd = 1000;
                c.StrengthCurveMaxBonus = 8;
                Near(0, CharacterFacade.StrengthDamageBonus(0), "nothing at 0");
                Near(8 * (1 - Math.Pow(0.866, 1.5)), CharacterFacade.StrengthDamageBonus(134), "curve at 134");
                Near(8, CharacterFacade.StrengthDamageBonus(1000), "full bonus at the end");
                Near(8, CharacterFacade.StrengthDamageBonus(1500), "nothing past the end");
                True(CharacterFacade.StrengthDamageBonus(100) - CharacterFacade.StrengthDamageBonus(0)
                     > CharacterFacade.StrengthDamageBonus(1000) - CharacterFacade.StrengthDamageBonus(900),
                    "early STR gives more than late STR");
                True(CharacterFacade.StrengthDamageBonus(134) < 134 * 0.015, "curve sits under the old linear line");

                var hero = TestDataBuilders.Character().WithName("StrCurve").WithStats(60, 10, 10, 10).Build();
                int s = hero.GetEffectiveStrength() + hero.GetEffectivePrimaryAttributeValue();
                Near(1 + CharacterFacade.StrengthDamageBonus(s) * CharacterFacade.StatDamageBoost(hero),
                    hero.GetStrengthDamageMultiplier(), "hero multiplier uses the curve");
            }
            finally
            {
                c.StrengthDamagePerPoint = perPoint;
                c.StrengthCurvePower = power;
                c.StrengthCurveEnd = end;
                c.StrengthCurveMaxBonus = max;
            }
            TestBase.PrintSummary("StrengthCurve Tests", _run, _passed, _failed);
        }

        private static void Near(double expected, double actual, string what) =>
            TestBase.AssertTrue(Math.Abs(expected - actual) < 1e-9, $"{what} (expected {expected}, got {actual})", ref _run, ref _passed, ref _failed);
        private static void True(bool ok, string what) =>
            TestBase.AssertTrue(ok, what, ref _run, ref _passed, ref _failed);
    }
}
