using System;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Hybrid trees: secondary attribute (sum of the parents' stats) as primary attribute and hybrid attribute
    /// gear requirements.
    /// </summary>
    public static class HybridTreesTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== HybridTrees Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            if (trees != null)
                GameConfiguration.Instance.SkillTrees = trees;

            TestSecondaryAttributeIsPrimary();
            TestBodyRequirementOnGear();

            TestBase.PrintSummary("HybridTrees Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static Character MakeWarbrute(string name)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            hero.Progression.BarbarianPoints = 40;
            hero.Progression.WarriorPoints = 40;
            hero.Progression.EnsureSkillTreeRootsGranted();
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Mace").WithWeaponType(WeaponType.Mace).Build();
            return hero;
        }

        private static HybridInfo Warbrute => HybridTrees.ByKey("Warbrute")!;

        private static void TestSecondaryAttributeIsPrimary()
        {
            var hero = MakeWarbrute("BodyHero");
            int body = hero.GetEffectiveStrength() + hero.GetEffectiveAgility();
            TestBase.AssertEqual(body, HybridTrees.SecondaryAttribute(hero, Warbrute), "Body = STR + AGI",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            hero.Progression.LearnedSkillRanks["wb-attr"] = 1;
            TestBase.AssertEqual(body, hero.Facade.GetEffectivePrimaryAttributeValue(), "learned Body becomes the primary attribute",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            var rows = RPGGame.UI.Avalonia.Layout.LeftPanelAttributeOrder.Build(hero, sortByValue: false);
            TestBase.AssertEqual("STR,AGI,TECH,INT,BODY", string.Join(",", rows.ConvertAll(r => r.Label)),
                "stats panel keeps the four base stats and lists BODY below them", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(body, rows[4].Value, "BODY row shows STR + AGI",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestBodyRequirementOnGear()
        {
            var hero = MakeWarbrute("GearHero");
            int body = HybridTrees.SecondaryAttribute(hero, Warbrute);
            var item = new Item(ItemType.Head, "Test Helm", 1, 0);
            item.AttributeRequirements = new AttributeRequirements { ["body"] = body };
            TestBase.AssertTrue(item.MeetsRequirements(hero), "Body requirement met at exactly STR + AGI",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            item.AttributeRequirements = new AttributeRequirements { ["body"] = body + 1 };
            TestBase.AssertTrue(!item.MeetsRequirements(hero), "Body requirement fails one point short",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(hero.MeetsStatThreshold("Body", body), "stat thresholds understand Body",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
