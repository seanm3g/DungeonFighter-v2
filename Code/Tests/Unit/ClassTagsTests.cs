using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;
using RPGGame.Tests.Unit.Combat;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Class tags from strip actions, the DROP rule feeding LootContext, and a CHANCE-gated ONCRITICAL rule.
    /// Nodes are built in code (<see cref="Combat.TestSkillNodes"/>).
    /// </summary>
    public static class ClassTagsTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== ClassTags Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            using (TestSkillNodes.With(null,
                       TestSkillNodes.Rule("t-ct-market", "WHILE -> DROP warrior 50%", maxRank: 1),
                       TestSkillNodes.Rule("t-ct-stun", "ONCRITICAL CHANCE 35% IF WEAPON mace -> APPLY stun 1", maxRank: 1)))
            {
                TestStripActionTagsCount();
                TestMarketChanceInLootContext();
                TestConcussiveCritStuns();
            }

            TestBase.PrintSummary("ClassTags Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static Character MakeHero(string name, WeaponType weaponType, int classPoints)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            switch (weaponType)
            {
                case WeaponType.Mace: hero.Progression.BarbarianPoints = classPoints; break;
                case WeaponType.Sword: hero.Progression.WarriorPoints = classPoints; break;
                case WeaponType.Dagger: hero.Progression.RoguePoints = classPoints; break;
                case WeaponType.Wand: hero.Progression.WizardPoints = classPoints; break;
            }
            hero.Progression.EnsureSkillTreeRootsGranted();
            var weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(weaponType).Build();
            hero.Equipment.Weapon = weapon;
            return hero;
        }

        private static void AddStrip(Character hero, string name, params string[] tags)
        {
            var action = TestDataBuilders.CreateMockAction(name);
            action.Tags = new List<string>(tags);
            hero.AddAction(action, 1.0);
            hero.Actions.AddToCombo(action);
        }

        private static void TestStripActionTagsCount()
        {
            var hero = MakeHero("Strip", WeaponType.Dagger, 5);
            AddStrip(hero, "TAG_A", "rogue");
            AddStrip(hero, "TAG_B", "rogue", "dagger");
            AddStrip(hero, "TAG_C", "warrior");
            TestBase.AssertEqual(2, ClassTags.Count(hero, ClassTags.Rogue), "strip actions with the Rogue tag count",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestMarketChanceInLootContext()
        {
            var hero = MakeHero("Market", WeaponType.Sword, 20);
            TestBase.AssertEqual(0, LootContext.Create(hero).ClassMaterialChance.Count, "no market rule, no material bias",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            hero.Progression.LearnedSkillRanks["t-ct-market"] = 1;
            var ctx = LootContext.Create(hero);
            TestBase.AssertTrue(ctx.ClassMaterialChance.TryGetValue(ClassTags.Warrior, out double chance)
                    && Math.Abs(chance - 0.5) < 1e-9,
                "a WHILE -> DROP warrior 50% node biases drops toward Warrior materials",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void Publish(Character hero, CombatEventType type, Actor? target, int naturalRoll, bool critical, Action? action = null)
        {
            MaterialSetController.DispatchCombatEvent(hero, new CombatEvent(type, hero)
            {
                Target = target,
                Action = action ?? new Action { Name = "TEST_SWING", Type = ActionType.Attack },
                NaturalRollValue = naturalRoll,
                IsCritical = critical,
                Damage = 10
            });
        }

        private static void TestConcussiveCritStuns()
        {
            var hero = MakeHero("Concuss", WeaponType.Mace, 50);
            hero.Progression.LearnedSkillRanks["t-ct-stun"] = 1;
            var foe = TestDataBuilders.Enemy().WithName("Dummy").Build();
            // Rule node: ONCRITICAL CHANCE 35% IF WEAPON mace -> APPLY stun 1 (combat events reach rules via the mint path).
            var swing = new Action { Name = "TEST_SWING", Type = ActionType.Attack };
            for (int i = 0; i < 60 && !foe.IsStunned; i++)
                MaterialSetController.DispatchCombatEvent(hero, new CombatEvent(CombatEventType.ActionHit, hero)
                {
                    Target = foe, Action = swing, NaturalRollValue = 20, IsCritical = true, Damage = 10
                }, swing);
            TestBase.AssertTrue(foe.IsStunned && foe.StunTurnsRemaining >= 1, "ONCRITICAL CHANCE 35% IF WEAPON mace -> APPLY stun 1: Mace crits stun",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
