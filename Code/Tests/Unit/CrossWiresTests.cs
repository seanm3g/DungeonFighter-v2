using System;
using System.Linq;
using RPGGame;
using RPGGame.Combat.Events;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>Cross-wire rules: parsing, skill-node and item sources, hub and combat events, IF conditions.</summary>
    public static class CrossWiresTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Cross Wires Tests ===" + System.Environment.NewLine);
            _run = _passed = _failed = 0;
            MaterialBuildsLoader.Reload();

            TestParse();
            TestLearnedNodeRulesAreActive();
            TestItemWireOnCash();
            TestCombatEventWire();
            TestBotScoresListenerAffix();

            TestBase.PrintSummary("Cross Wires Tests", _run, _passed, _failed);
        }

        private static Character Hero(string name)
        {
            var hero = new Character(name, 10);
            hero.Equipment.Weapon = new WeaponItem("Blade", 1, 10, 1.0, WeaponType.Mace) { Material = "Bone" };
            return hero;
        }

        private static void TestParse()
        {
            TestBase.SetCurrentTestName(nameof(TestParse));
            var r = CrossWireRule.Parse("ONCASH -> ADD harden 50%");
            TestBase.AssertTrue(r != null && r.Verb == "ADD" && r.Store == "harden" && r.Amount == 50 && r.Percent, "cash -> add percent", ref _run, ref _passed, ref _failed);
            var c = CrossWireRule.Parse("ONKILL IF focus>=1 -> ADD fortify 2");
            TestBase.AssertTrue(c != null && c.IfStore == "focus" && c.IfAtLeast == 1 && !c.Percent, "store condition", ref _run, ref _passed, ref _failed);
            var t = CrossWireRule.Parse("ONATTACK IF TARGET expose -> APPLY bleed 1");
            TestBase.AssertTrue(t != null && t.IfTargetStatus == "expose" && t.Verb == "APPLY", "target condition", ref _run, ref _passed, ref _failed);
            TestBase.AssertNull(CrossWireRule.Parse("NOTANEVENT -> ADD harden 1"), "unknown event rejected", ref _run, ref _passed, ref _failed);
            TestBase.AssertNull(CrossWireRule.Parse("ONCASH -> SHOUT harden 1"), "unknown verb rejected", ref _run, ref _passed, ref _failed);
        }

        /// <summary>A learned skill node's written rule joins the hero's active rules; an unlearned one does not.</summary>
        private static void TestLearnedNodeRulesAreActive()
        {
            TestBase.SetCurrentTestName(nameof(TestLearnedNodeRulesAreActive));
            var node = SkillTreeService.Trees?.Trees.SelectMany(t => t.Nodes)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n.CrossWire) && !n.CrossWire.Contains(';')
                                     && CrossWireRule.Parse(n.CrossWire) is { Verb: "APPLY" });
            TestBase.AssertTrue(node != null, "the shipped trees have a single-line APPLY rule node", ref _run, ref _passed, ref _failed);
            if (node == null)
                return;
            var rule = CrossWireRule.Parse(node.CrossWire)!;
            var hero = Hero("WireHero");
            TestBase.AssertFalse(CrossWires.Active(hero).Any(r => r.Verb == "APPLY" && r.Store == rule.Store && r.When == rule.When),
                $"{node.Id} unlearned: its rule is not active", ref _run, ref _passed, ref _failed);
            hero.Progression.LearnedSkillRanks[node.Id] = 1;
            TestBase.AssertTrue(CrossWires.Active(hero).Any(r => r.Verb == "APPLY" && r.Store == rule.Store && r.When == rule.When),
                $"{node.Id} learned: its rule is active", ref _run, ref _passed, ref _failed);
        }

        private static void TestItemWireOnCash()
        {
            TestBase.SetCurrentTestName(nameof(TestItemWireOnCash));
            var hero = Hero("ItemWireHero");
            hero.Equipment.Weapon!.Modifications.Add(new Modification { Name = "Gritted", Effect = CrossWires.AffixEffect, CrossWire = "ONCASH -> ADD harden 1" });
            HeroEventHub.OnCash(hero, "focus", 2);
            TestBase.AssertEqual(1, hero.HardenStacks ?? 0, "item cross-wire on a cash-in grants Harden", ref _run, ref _passed, ref _failed);
        }

        /// <summary>An item rule with a target-status condition fires on a combat event only while the target has it.</summary>
        private static void TestCombatEventWire()
        {
            TestBase.SetCurrentTestName(nameof(TestCombatEventWire));
            var hero = Hero("ShadowWireHero");
            hero.Equipment.Weapon!.Modifications.Add(new Modification { Name = "Shadowed", Effect = CrossWires.AffixEffect, CrossWire = "ONATTACK IF TARGET expose -> APPLY bleed 1" });
            var foe = new Character("ShadowFoe", 5);
            HeroEventHub.SetTarget(hero, foe);
            var swing = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = new Action { Name = "STAB", Type = ActionType.Attack } };
            MaterialSetController.DispatchCombatEvent(hero, swing, swing.Action);
            TestBase.AssertEqual(0, foe.BleedIntensity, "no Expose: no bleed", ref _run, ref _passed, ref _failed);
            ExposeStatus.Apply(foe, 1, 3);
            MaterialSetController.DispatchCombatEvent(hero, swing, swing.Action);
            TestBase.AssertEqual(1, foe.BleedIntensity, "attack on an Exposed target adds 1 Bleed", ref _run, ref _passed, ref _failed);
        }

        private static void TestBotScoresListenerAffix()
        {
            TestBase.SetCurrentTestName(nameof(TestBotScoresListenerAffix));
            var w = RPGGame.Tuning.RulesSynergy.Data.AffixWeights;
            double rate = RPGGame.Tuning.Profiles.ItemValueModel.AdjectivePrefixRate;
            var cap = new HeadItem("Cap", 1, 1) { Material = "Bone" };
            cap.Modifications.Add(new Modification { Name = "Listening", Effect = ListenerAffix.EffectName });
            double inPlan = RPGGame.Tuning.RulesSynergy.AffixValue(cap, new[] { "Bone" });
            double offPlan = RPGGame.Tuning.RulesSynergy.AffixValue(cap, new[] { "Glass" });
            TestBase.AssertTrue(Math.Abs(inPlan - (w["LISTEN"] * rate - rate)) < 1e-9, "Listener on a planned set keeps its weight", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(Math.Abs(offPlan + rate) < 1e-9, "Listener off the plan is worth nothing", ref _run, ref _passed, ref _failed);
        }
    }
}
