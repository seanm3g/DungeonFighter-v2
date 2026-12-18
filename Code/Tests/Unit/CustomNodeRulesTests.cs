using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;
using RPGGame.Tests.Unit.Combat;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Rule grammar that replaced custom router code on 2026-11-18, run from learned skill nodes: DROP, COMBO PER TAGS,
    /// ARMOR PER LASTROLL, the Loaded store + NEXTROLL, HEAL / ADD PER store / SPEND on combo end, the salvage store and
    /// PER EXTRAHITS. The nodes are built in code (<see cref="TestSkillNodes"/>) from the rule lines those class nodes
    /// had, so the tests do not depend on which nodes the shipped trees carry.
    /// </summary>
    public static class CustomNodeRulesTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== CustomNodeRules Tests ===" + System.Environment.NewLine);
            _run = _passed = _failed = 0;

            using (TestSkillNodes.With(null,
                       TestSkillNodes.Rule("t-cnr-loot", "WHILE -> DROP barbarian 50%"),
                       TestSkillNodes.Rule("t-cnr-cadence", "WHILE -> COMBO 1 PER TAGS rogue 2"),
                       TestSkillNodes.Rule("t-cnr-lastroll", "WHILE -> ARMOR 1 PER LASTROLL 3"),
                       TestSkillNodes.Rule("t-cnr-snake", "ONATTACK IF ROLL=2 -> ADD loaded 1; ONATTACK IF ROLL=12 -> ADD loaded 1; ONATTACK IF loaded>=2 -> NEXTROLL 20; ONATTACK IF loaded>=2 -> SPEND loaded 2"),
                       TestSkillNodes.Rule("t-cnr-wind", "ONCOMBOEND -> HEAL 8; ONCOMBOEND -> ADD fortify 1 PER focus; ONCOMBOEND -> SPEND focus all"),
                       TestSkillNodes.Rule("t-cnr-salvage", "ONCRITICALMISS IF WEAPON dagger -> ADD salvage 1"),
                       TestSkillNodes.Rule("t-cnr-mastery", "ONCONNECT IF WEAPON dagger -> APPLY bleed 1 PER EXTRAHITS")))
            {
                TestNewGrammarParses();
                TestMarketDrop();
                TestCadenceCombo();
                TestLastRollArmor();
                TestSnakeEyes();
                TestSecondWind();
                TestSecondChance();
                TestComboEndReadsStepReached();
                TestDaggerMastery();
            }

            TestBase.PrintSummary("CustomNodeRules Tests", _run, _passed, _failed);
        }

        private static Character Hero(string name, WeaponType weapon, params string[] nodes)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            hero.Progression.RoguePoints = hero.Progression.BarbarianPoints = hero.Progression.WarriorPoints = 50;
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(weapon).Build();
            foreach (string id in nodes)
                hero.Progression.LearnedSkillRanks[id] = 1;
            CrossWires.ResetFight(hero);
            return hero;
        }

        private static CombatEvent Swing(Character hero, Actor foe, CombatEventType type, int roll, Action? action = null) =>
            new(type, hero)
            {
                Target = foe,
                Action = action ?? new Action { Name = "TEST_SWING", Type = ActionType.Attack },
                NaturalRollValue = roll,
                IsMiss = type == CombatEventType.ActionMiss
            };

        private static void Fire(Character hero, CombatEvent evt) => MaterialSetController.DispatchCombatEvent(hero, evt, evt.Action);

        private static void TestNewGrammarParses()
        {
            TestBase.AssertTrue(CrossWireRule.Parse("ONKILL -> SPEND focus all")?.Amount >= CrossWireRule.SpendAllAmount,
                "SPEND store all parses", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("ONKILL -> SPEND focus 3")?.Amount == 3, "SPEND store n parses",
                ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("ONKILL -> NEXTROLL 21") == null, "NEXTROLL rejects faces past 20",
                ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("WHILE -> SPEND focus 1") == null, "SPEND is triggered only",
                ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("WHILE -> DROP iron 10%") is { Verb: "DROP", Store: "iron" },
                "DROP names a material too", ref _run, ref _passed, ref _failed);
        }

        private static void TestMarketDrop()
        {
            var hero = Hero("DropHero", WeaponType.Mace, "t-cnr-loot");
            TestBase.AssertTrue(Math.Abs(CrossWires.DropChances(hero).GetValueOrDefault("barbarian") - 0.5) < 1e-9,
                "DROP barbarian 50%: half of armor drops are Barbarian materials", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, CrossWires.DropChances(Hero("NoDrop", WeaponType.Mace)).Count, "no DROP rule, no bias",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestCadenceCombo()
        {
            var hero = Hero("CadenceHero", WeaponType.Dagger);
            for (int i = 0; i < 4; i++)
            {
                var a = TestDataBuilders.CreateMockAction("ROGUE_" + i);
                a.Tags = new List<string> { "rogue" };
                hero.AddAction(a, 1.0);
                hero.Actions.AddToCombo(a);
            }
            double before = CrossWires.Passive(hero, "COMBO");
            hero.Progression.LearnedSkillRanks["t-cnr-cadence"] = 1;
            int tags = ClassTags.Count(hero, ClassTags.Rogue);
            TestBase.AssertEqual(tags / 2, (int)Math.Round(CrossWires.Passive(hero, "COMBO") - before),
                "COMBO 1 PER TAGS rogue 2: +1 Combo per 2 Rogue tags", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(tags / 2, ClassCadence.RuleSteps(hero), "the threshold tooltip reads the same steps",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestLastRollArmor()
        {
            var hero = Hero("HideHero", WeaponType.Mace, "t-cnr-lastroll");
            var foe = new Character("HideFoe", 5);
            int before = hero.GetMaxArmor();
            Fire(hero, Swing(hero, foe, CombatEventType.ActionHit, 14));
            TestBase.AssertEqual(before + 4, hero.GetMaxArmor(), "ARMOR 1 PER LASTROLL 3: armor = a third of the last natural roll",
                ref _run, ref _passed, ref _failed);
            Fire(hero, Swing(hero, foe, CombatEventType.ActionMiss, 3));
            TestBase.AssertEqual(before + 1, hero.GetMaxArmor(), "the next roll replaces it",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestSnakeEyes()
        {
            var hero = Hero("SnakeHero", WeaponType.Dagger, "t-cnr-snake");
            var foe = new Character("SnakeFoe", 5);
            Fire(hero, Swing(hero, foe, CombatEventType.ActionMiss, 2));
            TestBase.AssertEqual(1, Stores.Get(hero, "loaded"), "a natural 2 adds Loaded", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(!CombatTriggerContext.TryConsumePendingReplaceRollFace(hero, out _), "one Loaded: no forced roll yet",
                ref _run, ref _passed, ref _failed);
            Fire(hero, Swing(hero, foe, CombatEventType.ActionHit, 12));
            TestBase.AssertTrue(CombatTriggerContext.TryConsumePendingReplaceRollFace(hero, out int face) && face == 20,
                "at 2 Loaded the next roll is a 20", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, Stores.Get(hero, "loaded"), "Loaded is spent", ref _run, ref _passed, ref _failed);
        }

        private static void TestSecondWind()
        {
            var hero = Hero("WindHero", WeaponType.Sword, "t-cnr-wind");
            var foe = new Character("WindFoe", 5);
            hero.CurrentHealth = hero.GetEffectiveMaxHealth() / 2;
            int hp = hero.CurrentHealth;
            Stores.Add(hero, "focus", 3);
            int fortify = Stores.Get(hero, "fortify");
            Fire(hero, new CombatEvent(CombatEventType.ComboEnded, hero) { Target = foe, Action = new Action { Name = "END", Type = ActionType.Attack } });
            TestBase.AssertTrue(hero.CurrentHealth > hp, "ONCOMBOEND -> HEAL heals when the combo ends", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(fortify + 3, Stores.Get(hero, "fortify"), "Focus becomes Fortify", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, Stores.Get(hero, "focus"), "Focus is spent", ref _run, ref _passed, ref _failed);
        }

        private static void TestComboEndReadsStepReached()
        {
            // ComboEnded fires after the step resets to 0; STEP must read the step the chain reached.
            var hero = Hero("EndHero", WeaponType.Mace);
            var foe = new Character("EndFoe", 5);
            var rule = CrossWireRule.Parse("ONCOMBOEND IF STEP>=3 -> ADD harden 1", "test")!;
            hero.ComboStep = 0;
            var ended = new CombatEvent(CombatEventType.ComboEnded, hero) { Target = foe, ComboStepReached = 4 };
            TestBase.AssertTrue(CrossWires.ConditionsHold(hero, foe, rule, 0, ended), "a chain that reached step 4 passes STEP>=3",
                ref _run, ref _passed, ref _failed);
            var shortEnd = new CombatEvent(CombatEventType.ComboEnded, hero) { Target = foe, ComboStepReached = 2 };
            TestBase.AssertTrue(!CrossWires.ConditionsHold(hero, foe, rule, 0, shortEnd), "a chain that reached step 2 fails STEP>=3",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestSecondChance()
        {
            var hero = Hero("ChanceHero", WeaponType.Dagger, "t-cnr-salvage");
            var foe = new Character("ChanceFoe", 5);
            int before = Stores.Get(hero, "salvage");
            var miss = Swing(hero, foe, CombatEventType.ActionMiss, 1);
            miss.IsCriticalMiss = true;
            Fire(hero, miss);
            TestBase.AssertEqual(before + 1, Stores.Get(hero, "salvage"), "a Dagger crit miss banks one miss salvage",
                ref _run, ref _passed, ref _failed);
            Stores.SpendAll(hero, "salvage");
        }

        private static void TestDaggerMastery()
        {
            var hero = Hero("MasteryHero", WeaponType.Dagger, "t-cnr-mastery");
            var foe = new Character("MasteryFoe", 5);
            var flurry = new Action { Name = "TEST_FLURRY", Type = ActionType.Attack };
            flurry.Advanced.MultiHitCount = 3;
            TestBase.AssertEqual(2, CrossWires.ExtraHits(hero, flurry), "a 3-hit action has 2 extra hits", ref _run, ref _passed, ref _failed);
            int bleed = 0;
            for (int i = 0; i < 20; i++)
            {
                foe.BleedIntensity = 0;
                Fire(hero, Swing(hero, foe, CombatEventType.ActionHit, 10, flurry));
                bleed += foe.BleedIntensity;
            }
            TestBase.AssertTrue(bleed > 0, "APPLY bleed PER EXTRAHITS: multi-hit Dagger actions add Bleed", ref _run, ref _passed, ref _failed);
            foe.BleedIntensity = 0;
            Fire(hero, Swing(hero, foe, CombatEventType.ActionHit, 10));
            TestBase.AssertEqual(0, foe.BleedIntensity, "single-hit actions add none", ref _run, ref _passed, ref _failed);
        }
    }
}
