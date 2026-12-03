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
            Console.WriteLine("=== Cross Wires Tests ===\n");
            _run = _passed = _failed = 0;
            MaterialBuildsLoader.Reload();

            TestParse();
            TestSkillNodeCashMintsOtherStore();
            TestItemWireAndCondition();
            TestTargetConditionAndApply();
            TestCombatEventWire();
            TestDataHasWires();
            TestPersistenceCarriesHeroStores();
            TestContagionMovesStatuses();
            TestConversionTable();
            TestBotScoresAffixesAndNodes();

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
            var r = CrossWireRule.Parse("ONCASH:RAGE -> MINT CRISIS 50%");
            TestBase.AssertTrue(r != null && r.Verb == "ADD" && r.Store == "CRISIS" && r.Amount == 50 && r.Percent, "cash → mint percent", ref _run, ref _passed, ref _failed);
            var c = CrossWireRule.Parse("ONKILL IF CRISIS>=1 -> MINT TRIUMPH 2");
            TestBase.AssertTrue(c != null && c.IfStore == "CRISIS" && c.IfAtLeast == 1 && !c.Percent, "store condition", ref _run, ref _passed, ref _failed);
            var t = CrossWireRule.Parse("ONATTACK IF TARGET expose -> APPLY bleed 1");
            TestBase.AssertTrue(t != null && t.IfTargetStatus == "expose" && t.Verb == "APPLY", "target condition", ref _run, ref _passed, ref _failed);
            TestBase.AssertNull(CrossWireRule.Parse("NOTANEVENT -> MINT RAGE 1"), "unknown event rejected", ref _run, ref _passed, ref _failed);
            TestBase.AssertNull(CrossWireRule.Parse("ONCASH -> SHOUT RAGE 1"), "unknown verb rejected", ref _run, ref _passed, ref _failed);
        }

        private static void TestSkillNodeCashMintsOtherStore()
        {
            TestBase.SetCurrentTestName(nameof(TestSkillNodeCashMintsOtherStore));
            var hero = Hero("WireHero");
            hero.Progression.LearnedSkillRanks["b-x-bone"] = 1;
            // 2026-11-29 (material triggers): Pain to Execution was ONCASH:RAGE -> ADD CRISIS 50%; now taking a hit also
            // counts as the Iron trigger (a health milestone).
            TestBase.AssertTrue(CrossWires.Active(hero).Any(r => r.Verb == "COUNTAS" && r.When == "ONTAKEHIT" && r.Store == "ONHEALTHTHRESHOLD"),
                "Pain to Execution: a hit taken also counts as a health milestone", ref _run, ref _passed, ref _failed);
        }

        private static void TestItemWireAndCondition()
        {
            TestBase.SetCurrentTestName(nameof(TestItemWireAndCondition));
            var hero = Hero("ItemWireHero");
            hero.Equipment.Weapon!.Modifications.Add(new Modification { Name = "Gritted", Effect = CrossWires.AffixEffect, CrossWire = "ONCASH:GRIT -> ADD harden 1" });
            HeroEventHub.OnCash(hero, "GRIT", 2);
            TestBase.AssertEqual(1, hero.HardenStacks ?? 0, "item cross-wire grants Harden", ref _run, ref _passed, ref _failed);

            var gated = Hero("GatedHero");
            gated.Progression.LearnedSkillRanks["b-x-iron"] = 1;
            // 2026-11-29: Culling Glory reads the Iron trigger's tally and makes a kill count as a chain end.
            var glory = CrossWires.Active(gated).FirstOrDefault(r => r.Verb == "COUNTAS" && r.When == "ONKILL");
            TestBase.AssertTrue(glory != null && glory.Store == "ONCOMBOEND" && glory.Conditions.Any(c => c.Key == "COUNT:ONHEALTHTHRESHOLD"),
                "Culling Glory: after a health milestone this fight, a kill counts as a chain end", ref _run, ref _passed, ref _failed);
        }

        private static void TestTargetConditionAndApply()
        {
            TestBase.SetCurrentTestName(nameof(TestTargetConditionAndApply));
            var hero = Hero("MarkWireHero");
            hero.Progression.LearnedSkillRanks["r-x-glass"] = 1;
            // 2026-11-29: was ONCASH:GRAZE -> APPLY mark 1; now every third crit marks the target.
            var mark = CrossWires.Active(hero).FirstOrDefault(r => r.Verb == "APPLY" && r.Store == "mark");
            TestBase.AssertTrue(mark != null && mark.When == "ONCRITICAL" && mark.Every == 3, "every third crit marks the current target", ref _run, ref _passed, ref _failed);
        }

        private static void TestCombatEventWire()
        {
            TestBase.SetCurrentTestName(nameof(TestCombatEventWire));
            var hero = Hero("ShadowWireHero");
            hero.Progression.LearnedSkillRanks["r-x-shadow"] = 1;
            var foe = new Character("ShadowFoe", 5);
            HeroEventHub.SetTarget(hero, foe);
            var swing = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = new Action { Name = "STAB", Type = ActionType.Attack } };
            MaterialSetController.DispatchCombatEvent(hero, swing, swing.Action);
            TestBase.AssertEqual(0, foe.BleedIntensity, "no Expose: no bleed", ref _run, ref _passed, ref _failed);
            ExposeStatus.Apply(foe, 1, 3);
            MaterialSetController.DispatchCombatEvent(hero, swing, swing.Action);
            TestBase.AssertEqual(1, foe.BleedIntensity, "attack on an Exposed target adds 1 Bleed", ref _run, ref _passed, ref _failed);
        }

        private static void TestPersistenceCarriesHeroStores()
        {
            TestBase.SetCurrentTestName(nameof(TestPersistenceCarriesHeroStores));
            var hero = Hero("StrideHero");
            hero.Progression.LearnedSkillRanks["w-persist"] = 1;
            hero.Effects.MaterialConsecutiveConnects = 4;
            Stores.Add(hero, "focus", 2);
            Persistence.OnFightEnd(hero, null);
            MaterialSetController.ResetFightConnects(hero);
            Stores.SpendAll(hero, "focus");
            Persistence.OnFightStart(hero, null);
            TestBase.AssertEqual(4, hero.Effects.MaterialConsecutiveConnects, "hit streak carried", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(2, Stores.Get(hero, "focus"), "Focus carried", ref _run, ref _passed, ref _failed);

            var plain = Hero("PlainHero");
            plain.Effects.MaterialConsecutiveConnects = 4;
            Persistence.OnFightEnd(plain, null);
            MaterialSetController.ResetFightConnects(plain);
            Persistence.OnFightStart(plain, null);
            TestBase.AssertEqual(0, plain.Effects.MaterialConsecutiveConnects, "without the capstone nothing carries", ref _run, ref _passed, ref _failed);
        }

        private static void TestContagionMovesStatuses()
        {
            TestBase.SetCurrentTestName(nameof(TestContagionMovesStatuses));
            var hero = Hero("ContagionHero");
            hero.Progression.LearnedSkillRanks["r-persist"] = 1;
            var dead = new Character("DeadFoe", 5);
            ExposeStatus.Apply(dead, 2, 3);
            dead.BleedIntensity = 4;
            Persistence.OnFightEnd(hero, dead);
            var next = new Character("NextFoe", 5);
            Persistence.OnFightStart(hero, next);
            TestBase.AssertEqual(2, next.ExposeStacks ?? 0, "Expose jumped to the next enemy", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(4, next.BleedIntensity, "Bleed jumped too", ref _run, ref _passed, ref _failed);
        }

        private static void TestConversionTable()
        {
            TestBase.SetCurrentTestName(nameof(TestConversionTable));
            ConversionTable.Reload();
            var ids = ConversionTable.Rows.Select(r => r.Id).ToList();
            foreach (string id in new[] { "venom_mace", "envenomed_edge", "hemorrhage", "kindle", "thermal_shock" })
                TestBase.AssertTrue(ids.Contains(id), $"{id} row loads", ref _run, ref _passed, ref _failed);
            var edge = ConversionTable.Rows.First(r => r.Id == "envenomed_edge");
            var hero = Hero("EdgeHero");
            var foe = new Character("EdgeFoe", 5);
            foe.PoisonPercentOfMaxHealth = 3.0;
            int passes = ConversionTable.ApplyRow(hero, foe, edge, isCritical: true);
            TestBase.AssertEqual(2, passes, "a crit converts twice", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(4, foe.PendingBleedFromHits, "4 bleed queued (1:2)", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(Math.Abs(foe.PoisonPercentOfMaxHealth - 1.0) < 1e-9, "2% poison spent (4 units per pass)", ref _run, ref _passed, ref _failed);
            var thin = new Character("ThinFoe", 5);
            thin.PoisonPercentOfMaxHealth = 0.5;
            ConversionTable.ApplyRow(hero, thin, edge, isCritical: true);
            TestBase.AssertEqual(0.0, thin.PoisonPercentOfMaxHealth, "short poison is spent to 0, second pass stops", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(2, thin.PendingBleedFromHits, "one pass only once poison is gone", ref _run, ref _passed, ref _failed);
            var none = new Character("CleanFoe", 5);
            TestBase.AssertEqual(0, ConversionTable.ApplyRow(hero, none, edge, isCritical: false), "no poison, no conversion", ref _run, ref _passed, ref _failed);
        }

        private static void TestBotScoresAffixesAndNodes()
        {
            TestBase.SetCurrentTestName(nameof(TestBotScoresAffixesAndNodes));
            var w = RPGGame.Tuning.RulesSynergy.Data.AffixWeights;
            double rate = RPGGame.Tuning.Profiles.ItemValueModel.AdjectivePrefixRate;
            var cap = new HeadItem("Cap", 1, 1) { Material = "Bone" };
            cap.Modifications.Add(new Modification { Name = "Listening", Effect = ListenerAffix.EffectName });
            double inPlan = RPGGame.Tuning.RulesSynergy.AffixValue(cap, new[] { "Bone" });
            double offPlan = RPGGame.Tuning.RulesSynergy.AffixValue(cap, new[] { "Glass" });
            TestBase.AssertTrue(Math.Abs(inPlan - (w["LISTEN"] * rate - rate)) < 1e-9, "Listener on a planned set keeps its weight", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(Math.Abs(offPlan + rate) < 1e-9, "Listener off the plan is worth nothing", ref _run, ref _passed, ref _failed);

            var wired = new HeadItem("Hood", 1, 1) { Material = "Glass" };
            wired.Modifications.Add(new Modification { Name = "Spiteful", Effect = CrossWires.AffixEffect, CrossWire = "ONCASH:RAGE -> MINT GRAZE 50%" });
            TestBase.AssertTrue(RPGGame.Tuning.RulesSynergy.AffixValue(wired, new[] { "Bone" }) > RPGGame.Tuning.RulesSynergy.AffixValue(wired, new[] { "Glass" }),
                "a RAGE cross-wire is worth more while Bone (RAGE) is planned", ref _run, ref _passed, ref _failed);

            var nodes = SkillTreeService.Trees!.Trees.SelectMany(t => t.Nodes).ToDictionary(n => n.Id);
            var rage = RPGGame.Tuning.RulesSynergy.KeywordsOf(new[] { "Bone" });
            var none = RPGGame.Tuning.RulesSynergy.KeywordsOf(Array.Empty<string>());
            TestBase.AssertTrue(RPGGame.Tuning.RulesSynergy.NodeRuleBonus(nodes["b-x-bone"], rage) > 0, "Pain to Execution scores with a Bone set", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(RPGGame.Tuning.RulesSynergy.NodeRuleBonus(nodes["b-x-bone"], none) >= 0, "and needs no set since material triggers (2026-11-29)", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(RPGGame.Tuning.RulesSynergy.NodeRuleBonus(nodes["w-x-bronze"], none) > 0, "ONTURN EVERY 4 wire needs no store", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(RPGGame.Tuning.RulesSynergy.NodeRuleBonus(nodes["b-persist"], none) > 0, "Persistence capstone scores", ref _run, ref _passed, ref _failed);
        }

        private static void TestDataHasWires()
        {
            TestBase.SetCurrentTestName(nameof(TestDataHasWires));
            var trees = SkillTreeService.Trees;
            int nodes = trees?.Trees.SelectMany(t => t.Nodes).Count(n => n.Id.Contains("-x-") && CrossWireRule.Parse(n.CrossWire) != null) ?? 0;
            TestBase.AssertEqual(12, nodes, "12 class cross-wire nodes parse", ref _run, ref _passed, ref _failed);
            foreach (string fam in new[] { "-th-", "-al-", "-ex-" })
            {
                int n = trees?.Trees.SelectMany(t => t.Nodes).Count(x => x.Id.Contains(fam) && CrossWireRule.Parse(x.CrossWire) != null) ?? 0;
                TestBase.AssertEqual(4, n, $"4 {fam.Trim('-')} family nodes parse", ref _run, ref _passed, ref _failed);
            }
            // 2026-11-29: the 18 store-to-store cross-wires are trigger bridges now (COUNTAS, or EVERY n on the trigger).
            int mods = LootDataCache.Load().Modifications.Count(m => AffixTemplates.Is(m, CrossWires.RuleEffect)
                && (m.CrossWire.Contains("COUNTAS") || m.CrossWire.Contains("EVERY 3") || m.CrossWire.Contains("COUNT:")) && CrossWireRule.Parse(m.CrossWire.Replace("{n}", "1")) != null); // rolled value, as RuleLint does
            TestBase.AssertTrue(mods >= 18, $"18+ cross-wire RULE prefixes parse ({mods})", ref _run, ref _passed, ref _failed);
            int caps = trees?.Trees.SelectMany(t => t.Nodes).Count(n => !string.IsNullOrWhiteSpace(n.Persist)) ?? 0;
            TestBase.AssertEqual(4, caps, "4 class Persistence capstones", ref _run, ref _passed, ref _failed);
        }
    }
}
