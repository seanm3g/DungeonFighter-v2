using System.Linq;
using System;
using RPGGame.Tests;
using RPGGame.Tests.Unit.Combat;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Rule nodes scale their amounts by learned rank x the node's <c>power</c> (<see cref="CrossWires"/>), passive
    /// TAGAS / attribute / AMP PER EXTRASLOTS lines read the hero, and a flat attribute line is a standing bonus that
    /// reaches effective stats and thresholds. Nodes are built in code (<see cref="TestSkillNodes"/>).
    /// </summary>
    public static class SkillEffectRankScalingTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        private const double AgiPower = 0.8, IntPower = 0.7, StrPower = 0.6;

        public static void RunAllTests()
        {
            Console.WriteLine("=== SkillEffectRankScaling Tests ===" + System.Environment.NewLine);
            _testsRun = _testsPassed = _testsFailed = 0;
            TestBase.ClearBalancePacingForTests(); // strips built on fresh L1 heroes; a config Reload brings back the slot cap

            using (TestSkillNodes.With(null,
                       TestSkillNodes.Rule("t-rank-tagas", "WHILE IF WEAPON mace -> TAGAS barbarian", maxRank: 1),
                       TestSkillNodes.Rule("t-rank-agi", "WHILE IF WEAPON sword -> AGI 1", power: AgiPower),
                       TestSkillNodes.Rule("t-rank-next", "ONCONNECT IF ROLL>=15 -> NEXT INT 1 FOR 2", power: IntPower),
                       TestSkillNodes.Rule("t-rank-chaos", "WHILE -> AMP 7% PER EXTRASLOTS", maxRank: 1),
                       TestSkillNodes.Rule("t-rank-str", "WHILE -> STR 10", maxRank: 1, power: StrPower),
                       TestSkillNodes.Rule("t-rank-agi10", "WHILE -> AGI 10", maxRank: 1),
                       TestSkillNodes.Rule("t-rank-tec10", "WHILE -> TEC 10", maxRank: 1),
                       TestSkillNodes.Rule("t-rank-int10", "WHILE -> INT 10", maxRank: 1)))
            {
                TestTagAsAndPassiveScalesWithRank();
                TestTriggeredRuleScalesWithRank();
                TestAmpPerExtraSlots();
                TestFlatStrengthIsStanding();
                TestFlatAttributesReachEffectiveStats();
            }

            TestBase.PrintSummary("SkillEffectRankScaling Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static Character MakeHero(string name, WeaponType weaponType)
        {
            var character = TestDataBuilders.Character().WithName(name).Build();
            character.Progression.BarbarianPoints = 50;
            character.Progression.WarriorPoints = 50;
            character.Progression.RoguePoints = 50;
            character.Progression.WizardPoints = 50;
            character.Progression.EnsureSkillTreeRootsGranted();

            var weapon = TestDataBuilders.Weapon()
                .WithName(name + "Weapon")
                .WithWeaponType(weaponType)
                .Build();
            if (weaponType == WeaponType.Mace)
            {
                weapon.Material = "Bone";
                weapon.Tags.Add("bone");
            }
            else if (weaponType == WeaponType.Sword)
            {
                weapon.Material = "Bronze";
                weapon.Tags.Add("bronze");
            }
            character.Equipment.Weapon = weapon;
            return character;
        }

        private static void SetRank(Character character, string nodeId, int rank)
        {
            character.Progression.LearnedSkillRanks[nodeId] = rank;
        }

        private static void TestTagAsAndPassiveScalesWithRank()
        {
            Console.WriteLine("--- TAGAS tags Mace swings Barbarian; a passive AGI line scales with rank x power ---");
            var swing = new Action { Name = "TEST_SWING", Type = ActionType.Attack };
            var mace = MakeHero("AgeTag", WeaponType.Mace);
            TestBase.AssertFalse(CrossWires.HasTag(mace, swing, "barbarian"), "unlearned: a Mace swing is not Barbarian",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            SetRank(mace, "t-rank-tagas", 1);
            TestBase.AssertTrue(CrossWires.HasTag(mace, swing, "barbarian"), "WHILE IF WEAPON mace -> TAGAS barbarian: a Mace swing counts as Barbarian",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            double Agi(int rank, string name)
            {
                var hero = MakeHero(name, WeaponType.Sword);
                double before = CrossWires.Passive(hero, "AGI");
                SetRank(hero, "t-rank-agi", rank);
                return CrossWires.Passive(hero, "AGI") - before;
            }
            double a1 = Agi(1, "March1"), a3 = Agi(3, "March3");
            TestBase.AssertTrue(Math.Abs(a1 - 1.0 * AgiPower) < 1e-6, $"rank 1: 1 x power AGI (got {a1})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(Math.Abs(a3 - a1 * 3) < 1e-6, "rank 3 triples it",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestTriggeredRuleScalesWithRank()
        {
            Console.WriteLine("--- a triggered rule (ONCONNECT IF ROLL>=15 -> NEXT INT 1 FOR 2) scales with rank ---");
            double Amount(Character hero) => CrossWires.LearnedNodeRules(hero)
                .Where(x => x.Node.Id == "t-rank-next").Select(x => x.Rule.Amount).DefaultIfEmpty(0).Sum();
            var r1 = MakeHero("OddsRank1", WeaponType.Wand);
            SetRank(r1, "t-rank-next", 1);
            var r2 = MakeHero("OddsRank2", WeaponType.Wand);
            SetRank(r2, "t-rank-next", 2);
            TestBase.AssertTrue(Math.Abs(Amount(r1) - 1 * IntPower) < 1e-6, "rank 1 rule grants 1 x power INT",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(Math.Abs(Amount(r2) - 2 * IntPower) < 1e-6, "rank 2 rule grants 2 x power INT",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestAmpPerExtraSlots()
        {
            Console.WriteLine("--- WHILE -> AMP 7% PER EXTRASLOTS reads filled strip slots ---");
            var r1 = MakeHero("Chaos1", WeaponType.Wand);
            int filled = FillStrip(r1);
            double before = CrossWires.Passive(r1, "AMP");
            SetRank(r1, "t-rank-chaos", 1);
            double amp = CrossWires.Passive(r1, "AMP") - before;
            var bare = MakeHero("Chaos0", WeaponType.Wand);
            while (bare.GetComboActions().Count > 1)
                bare.RemoveFromCombo(bare.GetComboActions()[^1], ignoreWeaponRequirement: true);
            double bareBefore = CrossWires.Passive(bare, "AMP");
            SetRank(bare, "t-rank-chaos", 1);

            TestBase.AssertTrue(filled >= 2, $"test strip holds 2+ actions (got {filled})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(Math.Abs(amp - 7.0 * (filled - 1)) < 1e-6,
                $"AMP 7% x extra slots (got {amp}, {filled} slots)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(Math.Abs(CrossWires.Passive(bare, "AMP") - bareBefore) < 1e-6, "a one-action strip grants no AMP",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>Puts three test actions in the strip (no slot cap).</summary>
        private static int FillStrip(Character hero)
        {
            for (int i = 0; i < 3; i++)
            {
                var action = new Action { Name = "TEST_FILL_" + i, Type = ActionType.Attack, IsComboAction = true, ComboOrder = 10 + i };
                hero.Actions.AddToCombo(action, maxComboLength: null);
            }
            return hero.GetComboActions().Count;
        }

        private static void TestFlatStrengthIsStanding()
        {
            Console.WriteLine("--- WHILE -> STR 10 grants a flat 10 x power standing STR ---");
            var hero = MakeHero("PubertyStr", WeaponType.Mace);
            hero.Level = 20;
            int before = hero.GetEffectiveStrength();
            TestBase.AssertEqual(0, SkillEffectRouter.Instance.GetSkillAttributeBonus(hero, "STR"),
                "no rank -> no skill STR",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            SetRank(hero, "t-rank-str", 1);
            int flat = (int)Math.Round(10 * StrPower);
            int after = hero.GetEffectiveStrength();
            TestBase.AssertEqual(flat, SkillEffectRouter.Instance.GetSkillAttributeBonus(hero, "STR"),
                "STR 10 is 10 x power STR",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(0, SkillEffectRouter.Instance.GetSkillAttributeBonus(hero, "AGI"),
                "it does not add Agility",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(before + flat, after,
                "GetEffectiveStrength includes it",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(hero.MeetsStatThreshold("STR", before + flat),
                "STR threshold uses it",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            hero.Level = 40;
            TestBase.AssertEqual(flat, SkillEffectRouter.Instance.GetSkillAttributeBonus(hero, "STR"),
                "it does not scale with level",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestFlatAttributesReachEffectiveStats()
        {
            Console.WriteLine("--- flat AGI / TEC / INT lines reach effective stats ---");
            var warrior = MakeHero("CommissionAgi", WeaponType.Sword);
            int agiBefore = warrior.GetEffectiveAgility();
            SetRank(warrior, "t-rank-agi10", 1);
            TestBase.AssertEqual(agiBefore + 10, warrior.GetEffectiveAgility(), "AGI 10 reaches effective AGI",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var rogue = MakeHero("InitiationTec", WeaponType.Dagger);
            int tecBefore = rogue.GetEffectiveTechnique();
            SetRank(rogue, "t-rank-tec10", 1);
            TestBase.AssertEqual(tecBefore + 10, rogue.GetEffectiveTechnique(), "TEC 10 reaches effective TEC",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var wizard = MakeHero("ApprenticeInt", WeaponType.Wand);
            int intBefore = wizard.GetEffectiveIntelligence();
            SetRank(wizard, "t-rank-int10", 1);
            TestBase.AssertEqual(intBefore + 10, wizard.GetEffectiveIntelligence(), "INT 10 reaches effective INT",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
