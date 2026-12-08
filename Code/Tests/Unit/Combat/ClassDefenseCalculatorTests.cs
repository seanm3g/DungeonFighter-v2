using System;
using RPGGame;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.Formatting;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Combat
{
    public static class ClassDefenseCalculatorTests
    {
        private static int _run, _pass, _fail;

        public static void RunAllTests()
        {
            // Rules under test use fixed numbers; keep the active balance patch out of them.
            using var codeDefaults = RPGGame.Tests.TestConfigScope.CodeDefaults();
            Console.WriteLine("=== ClassDefenseCalculator / StandingBlock Tests ===\n");
            _run = _pass = _fail = 0;

            TestParsePercentPoints();
            TestApplyFromActionHeroAndEnemy();
            TestUnnamedSwingSetsBaseDefense();
            TestResolvedSwingSetsStanceFromHit();
            TestNamedSwingReplacesPriorStandingBlock();
            TestResetOpensAtOneHundred();
            TestHitConsumesComboBonusToBase();
            TestDisplayedDefenseScalesWithStandingBlock();
            TestEnemyUsesWowDr();
            TestWowDrTableAtK100();
            TestRatingZeroAlwaysZeroDr();
            TestPierceSkipsDr();
            TestMultiHitIndexUsesBaseAfterFirstTick();
            TestUnnamedSyntheticResolvesToOne();

            TestBase.PrintSummary("ClassDefenseCalculator / StandingBlock Tests", _run, _pass, _fail);
        }

        private static void TestParsePercentPoints()
        {
            Console.WriteLine("--- parse percent points ---");
            TestBase.AssertEqual(1.80, StandingBlock.ParsePercentPoints("180"), "180 → 1.80", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(1.0, StandingBlock.ParsePercentPoints("100"), "100 → 1.0", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(0.0, StandingBlock.ParsePercentPoints("0"), "0 → 0", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(5.0, StandingBlock.ParsePercentPoints("500"), "500 → 5.0", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(5.0, StandingBlock.ParsePercentPoints("999"), "over 500 clamps to 5", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(StandingBlock.DefaultBlockPercent, StandingBlock.ParsePercentPoints(""), "empty → default", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(1.80, StandingBlock.FromLegacyEnergyCost(1), "legacy energy 1 → 180%", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(1.0, StandingBlock.FromLegacyEnergyCost(2), "legacy energy 2 → 100%", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(0.0, StandingBlock.FromLegacyEnergyCost(3), "legacy energy 3 → 0%", ref _run, ref _pass, ref _fail);
        }

        private static void TestApplyFromActionHeroAndEnemy()
        {
            Console.WriteLine("--- ApplyFromAction hero and enemy ---");
            var hero = TestDataBuilders.Character().WithName("EHero").WithLevel(1).Build();
            var enemy = TestDataBuilders.Enemy().WithName("EFoe").Build();
            var swing = TestDataBuilders.CreateMockAction("JAB");
            swing.BlockPercent = 1.80;
            StandingBlock.ApplyFromAction(hero, swing);
            StandingBlock.ApplyFromAction(enemy, swing);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(1.80), hero.StandingBlockPercent, "hero standing = defensive stance block", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(1.80), enemy.StandingBlockPercent, "enemy standing = defensive stance block", ref _run, ref _pass, ref _fail);
        }

        private static void TestUnnamedSwingSetsBaseDefense()
        {
            Console.WriteLine("--- unnamed hit/miss sets 100% ---");
            var hero = TestDataBuilders.Character().WithName("ClearHero").WithLevel(1).Build();
            var named = TestDataBuilders.CreateMockAction("SLAM");
            named.IsComboAction = true;
            named.BlockPercent = 1.80;
            StandingBlock.ApplyFromAction(hero, named);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(1.80), hero.StandingBlockPercent, "named slam sets defensive stance block", ref _run, ref _pass, ref _fail);

            var unnamed = TestDataBuilders.CreateMockAction("");
            unnamed.IsComboAction = false;
            unnamed.BlockPercent = 0;
            StandingBlock.ApplyFromAction(hero, unnamed);
            TestBase.AssertEqual(1.0, hero.StandingBlockPercent, "unnamed sets 100%", ref _run, ref _pass, ref _fail);
            TestBase.AssertTrue(StandingBlock.IsUnnamedSwing(unnamed), "unnamed helper", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(1.0, StandingBlock.ResolveFromAction(unnamed), "resolve unnamed 1.0", ref _run, ref _pass, ref _fail);
        }

        private static void TestResolvedSwingSetsStanceFromHit()
        {
            Console.WriteLine("--- resolved swing: named hit sets stance; miss and normal hit are neutral ---");
            var hero = TestDataBuilders.Character().WithName("StanceHero").WithLevel(1).Build();
            var named = TestDataBuilders.CreateMockAction("SLAM");
            named.IsComboAction = true;
            named.BlockPercent = 1.80;
            StandingBlock.ApplyFromResolvedSwing(hero, named, hit: true);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(1.80), hero.StandingBlockPercent, "named hit sets defensive", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual("defensive", StandingBlock.GetStanceName(hero.StandingBlockPercent), "180% is defensive", ref _run, ref _pass, ref _fail);

            StandingBlock.ApplyFromResolvedSwing(hero, named, hit: false);
            TestBase.AssertEqual(1.0, hero.StandingBlockPercent, "named miss sets neutral", ref _run, ref _pass, ref _fail);

            var aggressive = TestDataBuilders.CreateMockAction("RUSH");
            aggressive.IsComboAction = true;
            aggressive.BlockPercent = 0;
            StandingBlock.ApplyFromResolvedSwing(hero, aggressive, hit: true);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(0), hero.StandingBlockPercent, "named hit sets aggressive", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual("result: aggressive stance", StandingBlock.FormatCardLine(aggressive.BlockPercent), "card line", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual("", StandingBlock.FormatCardLine(1.0), "neutral card line is blank", ref _run, ref _pass, ref _fail);

            var unnamed = TestDataBuilders.CreateMockAction("");
            unnamed.IsComboAction = false;
            unnamed.BlockPercent = 1.80;
            StandingBlock.ApplyFromResolvedSwing(hero, unnamed, hit: true);
            TestBase.AssertEqual(1.0, hero.StandingBlockPercent, "normal hit sets neutral", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual("neutral", StandingBlock.GetStanceName(1.0), "100% is neutral", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual("Defensive", StandingBlock.FormatStanceLabel(1.80), "editor label", ref _run, ref _pass, ref _fail);
        }

        private static void TestNamedSwingReplacesPriorStandingBlock()
        {
            Console.WriteLine("--- last named action wins standing BLOCK ---");
            var hero = TestDataBuilders.Character().WithName("LastNamed").WithLevel(1).Build();
            var first = TestDataBuilders.CreateMockAction("JAB");
            first.IsComboAction = true;
            first.BlockPercent = 1.0;
            var second = TestDataBuilders.CreateMockAction("SLAM");
            second.IsComboAction = true;
            second.BlockPercent = 1.80;
            StandingBlock.ApplyFromAction(hero, first);
            StandingBlock.ApplyFromAction(hero, second);
            TestBase.AssertEqual(StandingBlock.ResolveAuthoredMultiplier(1.80), hero.StandingBlockPercent, "second named overwrites first", ref _run, ref _pass, ref _fail);
        }

        private static void TestResetOpensAtOneHundred()
        {
            Console.WriteLine("--- Reset standing to 100% ---");
            var hero = TestDataBuilders.Character().WithName("ResetHero").WithLevel(1).Build();
            hero.StandingBlockPercent = 1.80;
            StandingBlock.Reset(hero);
            TestBase.AssertEqual(1.0, hero.StandingBlockPercent, "reset standing 1.0", ref _run, ref _pass, ref _fail);
        }

        private static void TestHitConsumesComboBonusToBase()
        {
            Console.WriteLine("--- incoming hit resets standing BLOCK to 100% ---");
            var attacker = TestDataBuilders.Enemy().WithName("HitAtk").WithHealth(100).Build();
            var hero = UnarmedHeroWithDefense(8);
            hero.StandingBlockPercent = 1.80;
            var action = TestDataBuilders.CreateMockAction("JAB");
            action.DamageMultiplier = 1.0;
            DamageCalculator.CalculateDamage(attacker, hero, action, 1.0, 1.0, 0, 10);
            TestBase.AssertEqual(1.80, hero.StandingBlockPercent, "calc does not consume (HUD still reads stance)", ref _run, ref _pass, ref _fail);
            StandingBlock.ConsumeAfterHit(hero);
            TestBase.AssertEqual(1.0, hero.StandingBlockPercent, "after hit standing is base 100%", ref _run, ref _pass, ref _fail);
        }

        private static void TestDisplayedDefenseScalesWithStandingBlock()
        {
            Console.WriteLine("--- displayed Defense is rating × BLOCK ---");
            var hero = UnarmedHeroWithDefense(8);
            int rating = 8 + hero.Level + Math.Max(0, GameConfiguration.Instance.Combat.PlayerBaseArmor);
            hero.StandingBlockPercent = 1.0;
            TestBase.AssertEqual(rating, ClassDefenseCalculator.GetDisplayedDefense(hero), "100% = gear + level + character base", ref _run, ref _pass, ref _fail);
            hero.StandingBlockPercent = 1.80;
            int defensive = (int)Math.Round(rating * 1.80, MidpointRounding.AwayFromZero);
            TestBase.AssertEqual(defensive, ClassDefenseCalculator.GetDisplayedDefense(hero), "180% of gear + level + character base", ref _run, ref _pass, ref _fail);
            hero.StandingBlockPercent = 0;
            TestBase.AssertEqual(0, ClassDefenseCalculator.GetDisplayedDefense(hero), "0% = 0", ref _run, ref _pass, ref _fail);
        }

        private static void TestEnemyUsesWowDr()
        {
            Console.WriteLine("--- enemy incoming uses WoW DR ---");
            double kSnap = GameConfiguration.Instance.Combat.ArmorReductionFactor;
            GameConfiguration.Instance.Combat.ArmorReductionFactor = 100;
            try
            {
                var attacker = TestDataBuilders.Character().WithName("VsFoe").WithLevel(1).Build();
                attacker.EquipItem(new WeaponItem("TestSword", 1, 20), "weapon");
                var foe = new Enemy("ArmoredFoe", 1, 200, 5, 5, 5, 5, armor: 100, isLiving: true);
                foe.StandingBlockPercent = 1.0;
                var action = TestDataBuilders.CreateMockAction("JAB");
                action.DamageMultiplier = 1.0;
                int raw = DamageCalculator.CalculateRawDamage(attacker, action, 1.0, 1.0, 10);
                int dmg = DamageCalculator.CalculateDamage(attacker, foe, action, 1.0, 1.0, 0, 10);
                // Integer DR: floor(raw × (10,000 − floor(100 × 10,000 / (100 + K))) / 10,000).
                int expected = RPGGame.Combat.FixedMath.ApplyBp(raw, RPGGame.Combat.FixedMath.One - ClassDefenseCalculator.ComputeDrBp(100, 100));
                int min = Math.Max(1, GameConfiguration.Instance.Combat.MinimumDamage);
                if (expected > 0)
                    expected = Math.Max(min, expected);
                TestBase.AssertEqual(expected, dmg, "enemy 100 defense at 100% uses WoW DR", ref _run, ref _pass, ref _fail);
                StandingBlock.ConsumeAfterHit(foe);
                TestBase.AssertEqual(1.0, foe.StandingBlockPercent, "enemy standing reset after hit", ref _run, ref _pass, ref _fail);

                foe.StandingBlockPercent = 1.80;
                TestBase.AssertEqual(180, ClassDefenseCalculator.GetDisplayedDefense(foe), "enemy displayed 180", ref _run, ref _pass, ref _fail);
            }
            finally
            {
                GameConfiguration.Instance.Combat.ArmorReductionFactor = kSnap;
            }
        }

        private static void TestWowDrTableAtK100()
        {
            Console.WriteLine("--- WoW DR table K=100 rating=100 ---");
            double kSnap = GameConfiguration.Instance.Combat.ArmorReductionFactor;
            int baseSnap = GameConfiguration.Instance.Combat.PlayerBaseArmor;
            GameConfiguration.Instance.Combat.ArmorReductionFactor = 100;
            GameConfiguration.Instance.Combat.PlayerBaseArmor = 0;
            try
            {
                var hero = UnarmedHeroWithDefense(100);
                hero.StandingBlockPercent = 0;
                var glass = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false);
                TestBase.AssertEqual(100, glass.Remaining, "0% → 0 DR", ref _run, ref _pass, ref _fail);

                hero.StandingBlockPercent = 1.0;
                var mid = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false);
                TestBase.AssertEqual(49, mid.Remaining, "100% → 50% DR (floor)", ref _run, ref _pass, ref _fail);

                hero.StandingBlockPercent = 1.80;
                var high = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false);
                TestBase.AssertEqual(35, high.Remaining, "180% of gear 100 + level 1 → remaining 35", ref _run, ref _pass, ref _fail);

                hero.StandingBlockPercent = 2.0;
                var twice = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false);
                TestBase.AssertEqual(33, twice.Remaining, "200% → remaining 33", ref _run, ref _pass, ref _fail);

                hero.StandingBlockPercent = 5.0;
                var cap = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false);
                TestBase.AssertEqual(16, cap.Remaining, "500% → remaining 16 (floor)", ref _run, ref _pass, ref _fail);
            }
            finally
            {
                GameConfiguration.Instance.Combat.ArmorReductionFactor = kSnap;
                GameConfiguration.Instance.Combat.PlayerBaseArmor = baseSnap;
            }
        }

        private static void TestRatingZeroAlwaysZeroDr()
        {
            Console.WriteLine("--- rating 0 always 0 DR ---");
            double kSnap = GameConfiguration.Instance.Combat.ArmorReductionFactor;
            int baseSnap = GameConfiguration.Instance.Combat.PlayerBaseArmor;
            GameConfiguration.Instance.Combat.ArmorReductionFactor = 100;
            GameConfiguration.Instance.Combat.PlayerBaseArmor = 0;
            try
            {
                var hero = TestDataBuilders.Character().WithName("Naked").WithLevel(1).Build();
                hero.StandingBlockPercent = 5.0;
                var mit = ClassDefenseCalculator.ApplyIncoming(hero, 40, pierce: false);
                TestBase.AssertEqual(1, mit.Rating, "no gear still includes level 1", ref _run, ref _pass, ref _fail);
                TestBase.AssertEqual(38, mit.Remaining, "level 1 at 500% still reduces a little", ref _run, ref _pass, ref _fail);
            }
            finally
            {
                GameConfiguration.Instance.Combat.ArmorReductionFactor = kSnap;
                GameConfiguration.Instance.Combat.PlayerBaseArmor = baseSnap;
            }
        }

        private static void TestPierceSkipsDr()
        {
            Console.WriteLine("--- pierce skips DR ---");
            var hero = UnarmedHeroWithDefense(100);
            hero.StandingBlockPercent = 1.80;
            var mit = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: true);
            TestBase.AssertEqual(100, mit.Remaining, "pierce full hit", ref _run, ref _pass, ref _fail);
            TestBase.AssertEqual(0.0, mit.DrPercent, "pierce DR 0", ref _run, ref _pass, ref _fail);
        }

        private static void TestMultiHitIndexUsesBaseAfterFirstTick()
        {
            Console.WriteLine("--- multi-hit tick 1 uses 1.0× even if standing is 0 or 1.8 ---");
            double kSnap = GameConfiguration.Instance.Combat.ArmorReductionFactor;
            int baseSnap = GameConfiguration.Instance.Combat.PlayerBaseArmor;
            GameConfiguration.Instance.Combat.ArmorReductionFactor = 100;
            GameConfiguration.Instance.Combat.PlayerBaseArmor = 0;
            try
            {
                var hero = UnarmedHeroWithDefense(100);
                hero.StandingBlockPercent = 0;
                var tick0 = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false, mitigationHitIndex: 0);
                var tick1 = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false, mitigationHitIndex: 1);
                TestBase.AssertEqual(100, tick0.Remaining, "tick 0 glass", ref _run, ref _pass, ref _fail);
                TestBase.AssertEqual(49, tick1.Remaining, "tick 1 base 100% (floor)", ref _run, ref _pass, ref _fail);

                hero.StandingBlockPercent = 1.80;
                var first = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false, 0);
                var later = ClassDefenseCalculator.ApplyIncoming(hero, 100, pierce: false, 1);
                TestBase.AssertEqual(35, first.Remaining, "tick 0 at 180% of gear 100 + level 1", ref _run, ref _pass, ref _fail);
                TestBase.AssertEqual(49, later.Remaining, "tick 1 at 100% (floor)", ref _run, ref _pass, ref _fail);
            }
            finally
            {
                GameConfiguration.Instance.Combat.ArmorReductionFactor = kSnap;
                GameConfiguration.Instance.Combat.PlayerBaseArmor = baseSnap;
            }
        }

        private static void TestUnnamedSyntheticResolvesToOne()
        {
            Console.WriteLine("--- unnamed synthetic resolves to 100% ---");
            var unnamed = TestDataBuilders.CreateMockAction("");
            unnamed.IsComboAction = false;
            unnamed.BlockPercent = 0;
            TestBase.AssertEqual(1.0, StandingBlock.ResolveFromAction(unnamed), "resolve unnamed 1.0", ref _run, ref _pass, ref _fail);
        }

        private static Character UnarmedHeroWithDefense(int rating)
        {
            var hero = TestDataBuilders.Character().WithName("Unarmed").WithLevel(1).Build();
            hero.EquipItem(new ChestItem("Plate", 1, rating), "body");
            return hero;
        }
    }
}
