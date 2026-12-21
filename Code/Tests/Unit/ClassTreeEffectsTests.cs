using System;
using System.Linq;
using RPGGame.Combat.Events;
using RPGGame.Tests.Unit.Combat;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Class-tree node mechanics: the tier point gate, and rule-node hooks (ONENEMYACT, PER SELF MISSINGHP,
    /// IF TURN) that run from a learned node. Nodes are built in code (<see cref="TestSkillNodes"/>) so the tests
    /// do not depend on the shipped trees' content.
    /// </summary>
    public static class ClassTreeEffectsTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== ClassTreeEffects Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            TestTierGate();
            TestHookRules();

            TestBase.PrintSummary("ClassTreeEffects Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static Character MakeHero(string name, WeaponType weaponType, int points)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            switch (weaponType)
            {
                case WeaponType.Mace: hero.Progression.BarbarianPoints = points; break;
                case WeaponType.Sword: hero.Progression.WarriorPoints = points; break;
                case WeaponType.Dagger: hero.Progression.RoguePoints = points; break;
                case WeaponType.Wand: hero.Progression.WizardPoints = points; break;
            }
            hero.Progression.EnsureSkillTreeRootsGranted();
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(weaponType).Build();
            return hero;
        }

        /// <summary>The highest tier of the Warrior tree is closed one point below its gate and opens at it (the shipped
        /// Barbarian tree may be a short test tree whose top tier has no gate).</summary>
        private static void TestTierGate()
        {
            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            var tree = trees?.Trees.FirstOrDefault(t => t.ClassKey == "Warrior");
            TestBase.AssertTrue(tree != null && tree.Nodes.Count > 0, "the shipped trees have a Warrior tree",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (tree == null || tree.Nodes.Count == 0)
                return;
            var node = tree.Nodes.OrderByDescending(n => n.Tier).First();
            var low = new CharacterProgression { WarriorPoints = SkillTreesConfig.TierPointGate(node.Tier) - 1 };
            var high = new CharacterProgression { WarriorPoints = SkillTreesConfig.TierPointGate(node.Tier) };
            TestBase.AssertTrue(!SkillTreePrerequisites.IsTierOpen(low, tree, node), "top tier closed below its point gate",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(SkillTreePrerequisites.IsTierOpen(high, tree, node), "top tier opens at its point gate",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>Events and keys a learned rule node can use: ONENEMYACT EVERY n, PER SELF MISSINGHP, IF TURN.</summary>
        private static void TestHookRules()
        {
            using var _ = TestSkillNodes.With("Barbarian",
                TestSkillNodes.Rule("t-cte-phalanx", "ONENEMYACT EVERY 3 -> ADD fortify 1"),
                TestSkillNodes.Rule("t-cte-trance", "WHILE -> DAMAGE 1% PER SELF MISSINGHP 10"),
                TestSkillNodes.Rule("t-cte-cadence", "WHILE IF TURN>=6 -> SPEED 10%"),
                TestSkillNodes.Rule("t-cte-two", "ONSELFCOST -> ADD harden 1; WHILE -> DAMAGE 2%"));

            var two = MakeHero("HookTwo", WeaponType.Mace, 100);
            two.Progression.LearnedSkillRanks["t-cte-two"] = 1;
            TestBase.AssertEqual(2, CrossWires.LearnedNodeRules(two).Count(x => x.Node.Id == "t-cte-two"),
                "a two-line node parses both rules", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var phalanx = MakeHero("Phalanx", WeaponType.Mace, 100);
            phalanx.Progression.LearnedSkillRanks["t-cte-phalanx"] = 1;
            int fortifyBefore = Stores.Get(phalanx, "fortify");
            for (int i = 0; i < 2; i++)
                HeroEventHub.Raise(phalanx, "ONENEMYACT");
            TestBase.AssertEqual(fortifyBefore, Stores.Get(phalanx, "fortify"), "ONENEMYACT EVERY 3: nothing on the 2nd enemy action",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            HeroEventHub.Raise(phalanx, "ONENEMYACT");
            TestBase.AssertEqual(fortifyBefore + 1, Stores.Get(phalanx, "fortify"), "ONENEMYACT EVERY 3: the 3rd enemy action adds Fortify",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var trance = MakeHero("Trance", WeaponType.Mace, 100);
            trance.Progression.LearnedSkillRanks["t-cte-trance"] = 1;
            double fullHp = CrossWires.Passive(trance, "DAMAGE");
            trance.CurrentHealth = trance.MaxHealth / 2;
            double halfHp = CrossWires.Passive(trance, "DAMAGE");
            TestBase.AssertTrue(halfHp - fullHp >= 4.5, $"PER SELF MISSINGHP 10: +1% damage per 10% HP missing ({fullHp} -> {halfHp})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var keeper = MakeHero("Keeper", WeaponType.Mace, 100);
            keeper.Progression.LearnedSkillRanks["t-cte-cadence"] = 1;
            HeroEventHub.ResetFight(keeper);
            double early = CrossWires.Passive(keeper, "SPEED");
            for (int i = 0; i < 6; i++)
                HeroEventHub.OnHeroTurnStart(keeper);
            double late = CrossWires.Passive(keeper, "SPEED");
            TestBase.AssertTrue(late > early, $"IF TURN>=6: faster from turn 6 ({early} -> {late})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
