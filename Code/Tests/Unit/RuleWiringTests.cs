using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RPGGame;
using RPGGame.Actions.Conditional;
using RPGGame.Combat;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>Wiring audit 2026-11-27 (Documentation/WIRING_AUDIT_2026-11-27.md): new reads, events, verbs, gotcha fixes, tools.</summary>
    public static class RuleWiringTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Rule Wiring Tests ===\n");
            _run = _passed = _failed = 0;
            RetriggerScheduler.ResetForBattle();

            TestNewKeysParse();
            TestNewKeyValues();
            TestPrevNext();
            TestMissFiresUpCard();
            TestRuleAppliedStatusRaises();
            TestReplayQueue();
            TestGainAndSuffer();
            TestOwnerSwing();
            TestOwnerCashAndRelease();
            TestCashKeepsEvent();
            TestGrantAdvantage();
            TestLintClean();
            TestReferenceCurrent();

            RetriggerScheduler.ResetForBattle();
            TestBase.PrintSummary("Rule Wiring Tests", _run, _passed, _failed);
        }

        private static void Ok(bool cond, string msg) => TestBase.AssertTrue(cond, msg, ref _run, ref _passed, ref _failed);

        private static Action Card(string name, string rules = "", params string[] tags) =>
            new() { Name = name, Type = ActionType.Attack, IsComboAction = true, Rules = rules, Tags = tags.ToList() };

        private static Character Hero(string name, params Action[] strip)
        {
            var hero = new Character(name, 10);
            foreach (var a in strip)
                hero.Actions.AddToCombo(a, maxComboLength: null);
            return hero;
        }

        private static void Wear(Character hero, string rule)
        {
            hero.Equipment.Head ??= new HeadItem("Cap", 1, 1);
            hero.Equipment.Head.Modifications.Add(new Modification
            {
                Name = "Wired", Effect = CrossWires.RuleEffect, CrossWire = rule, RolledValue = 1, PrefixCategory = "ADJECTIVE"
            });
            RuleBook.Invalidate(hero);
        }

        private static void TestNewKeysParse()
        {
            TestBase.SetCurrentTestName(nameof(TestNewKeysParse));
            foreach (string line in new[]
            {
                "ONCONNECT IF RANK:b-lvl2>=1 -> ADD harden 1", "ONCONNECT IF BARBARIAN>=3 -> ADD harden 1",
                "ONCONNECT IF PRIMARY>=20 -> ADD harden 1", "ONCONNECT IF MARGIN>=0 AND COMBOAT<=15 -> ADD harden 1",
                "ONCONNECT IF HITAT<5 AND CRITAT<=19 -> ADD harden 1", "WHILE -> DAMAGE +1% PER WIZARD",
                "ONCONNECT IF PREV setup -> ADD harden 1", "ONCONNECT IF NEXT payoff -> ADD harden 1",
                "ONGAIN:harden -> ADD focus 1", "ONSUFFER:bleed -> ADD harden 1", "ONKILL -> CASH FULLEST 50",
                "ONCOMBO -> SWING DAMAGE 20%", "ONCOMBO -> RELEASE 10", "ONMISS -> GRANT ADVANTAGE 1 FOR rolls 1",
                "ONCONNECT -> DETONATE 100"
            })
                Ok(CrossWireRule.Parse(line, "t") != null, $"parses: {line}");
            var rank = CrossWireRule.Parse("ONCONNECT IF RANK:b-lvl2>=1 -> ADD harden 1", "t")!;
            Ok(rank.Conditions[0].Key == "RANK:b-lvl2", $"RANK key keeps the node id ({rank.Conditions[0].Key})");
        }

        private static void TestNewKeyValues()
        {
            TestBase.SetCurrentTestName(nameof(TestNewKeyValues));
            var hero = Hero("Keys");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            bool Holds(string line) => CrossWires.ConditionsHold(hero, foe, CrossWireRule.Parse(line, "t")!);
            Ok(Holds("ONCONNECT IF PRIMARY>=1 -> ADD harden 1"), "PRIMARY reads your top attribute");
            Ok(!Holds("ONCONNECT IF BARBARIAN>=1 -> ADD harden 1"), "a fresh hero has no Barbarian points");
            Ok(Holds("ONCONNECT IF COMBOAT>=1 AND CRITAT>=1 -> ADD harden 1"), "thresholds read");
            Ok(!Holds("ONCONNECT IF RANK:no-such-node>=1 -> ADD harden 1"), "an unlearned node has rank 0");
        }

        private static void TestPrevNext()
        {
            TestBase.SetCurrentTestName(nameof(TestPrevNext));
            var setup = Card("WIRE SETUP", "", "setup");
            var payoff = Card("WIRE PAYOFF", "", "payoff");
            var hero = Hero("Seq", setup, payoff);
            CrossWires.ResetFight(hero);
            var next = CrossWireRule.Parse("ONCONNECT IF NEXT payoff -> ADD harden 1", "t")!;
            Ok(CrossWires.ConditionsHold(hero, null, next, action: setup), "NEXT payoff holds on the setup before it");
            Ok(!CrossWires.ConditionsHold(hero, null, next, action: payoff), "NEXT wraps to the setup after the payoff");
            var prev = CrossWireRule.Parse("ONCONNECT IF PREV setup -> ADD harden 1", "t")!;
            using (ActionRules.BeginSwing(hero, setup)) { }
            using (ActionRules.BeginSwing(hero, payoff))
                Ok(CrossWires.ConditionsHold(hero, null, prev, action: payoff), "PREV setup holds on the payoff after it");
            CrossWires.ResetFight(hero);
            Ok(!CrossWires.ConditionsHold(hero, null, prev, action: payoff), "a new fight forgets the previous swing");
        }

        private static void TestMissFiresUpCard()
        {
            TestBase.SetCurrentTestName(nameof(TestMissFiresUpCard));
            var card = Card("WIRE MISSER", "ONMISS -> ADD harden 2");
            var hero = Hero("Misser", card);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            int before = Stores.Get(hero, "harden");
            var miss = new CombatEvent(CombatEventType.ActionMiss, hero) { Target = foe, IsMiss = true };
            bool fired = ActionRules.DispatchMissed(card, miss, hero, foe, new List<string>());
            Ok(fired && Stores.Get(hero, "harden") >= before + 2, "the card up on the strip hears the miss");
        }

        private static void TestRuleAppliedStatusRaises()
        {
            TestBase.SetCurrentTestName(nameof(TestRuleAppliedStatusRaises));
            var hero = Hero("Chainer");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "ONSTATUSAPPLY:bleed -> ADD harden 1");
            int h0 = Stores.Get(hero, "harden");
            HeroEventHub.OnRuleApplied(hero, foe, "bleed", 1);
            int h1 = Stores.Get(hero, "harden");
            Ok(h1 > h0, "a status a rule applies outside a hit raises ONSTATUSAPPLY");
            StatusApplySnapshot.Take(foe);
            HeroEventHub.OnRuleApplied(hero, foe, "bleed", 1);
            Ok(Stores.Get(hero, "harden") == h1, "inside a hit's snapshot the rule does not raise it twice");
            StatusApplySnapshot.Take(hero); // close the window on the foe
        }

        private static void TestReplayQueue()
        {
            TestBase.SetCurrentTestName(nameof(TestReplayQueue));
            var a = Card("WIRE A");
            var b = Card("WIRE B");
            var hero = Hero("Replayer", a, b);
            var log = new List<string>();
            RetriggerScheduler.TrySchedule("retrigger_finisher", null, "1", a, hero, log);
            RetriggerScheduler.TrySchedule("retrigger_opener", null, "1", a, hero, log);
            RetriggerScheduler.TryConsume(hero, out var first);
            RetriggerScheduler.TryConsume(hero, out var second);
            Ok(first?.Name == "WIRE B" && second?.Name == "WIRE A", $"replays queue in order ({first?.Name}, {second?.Name})");
            for (int i = 0; i < RetriggerScheduler.MaxQueued; i++)
                RetriggerScheduler.TrySchedule("retrigger_opener", null, "1", a, hero, log);
            Ok(!RetriggerScheduler.TrySchedule("retrigger_opener", null, "1", a, hero, log) && log.Any(l => l.Contains("dropped")),
                "past the cap a replay is dropped and logged");
            RetriggerScheduler.ResetForBattle();
        }

        private static void TestGainAndSuffer()
        {
            TestBase.SetCurrentTestName(nameof(TestGainAndSuffer));
            var hero = Hero("Gainer");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "ONGAIN:harden -> ADD focus 1");
            Wear(hero, "ONSUFFER:bleed -> ADD fortify 1");
            int f0 = Stores.Get(hero, "focus");
            Stores.Add(hero, "harden", 1);
            Ok(Stores.Get(hero, "focus") > f0, "gaining harden raises ONGAIN:harden");
            int fo0 = Stores.Get(hero, "fortify");
            HeroEventHub.OnStatusesApplied(foe, hero, new[] { "bleed" });
            Ok(Stores.Get(hero, "fortify") > fo0, "an enemy's bleed on you raises ONSUFFER:bleed");
        }

        private static void TestOwnerSwing()
        {
            TestBase.SetCurrentTestName(nameof(TestOwnerSwing));
            var card = Card("WIRE SWINGER");
            var hero = Hero("Swinger", card);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            Wear(hero, "ONCONNECT -> SWING DAMAGE 20%");
            double before = hero.Effects.ConsumedDamageModPercent;
            var hit = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = card };
            ActionRules.DispatchOwnedSwing(hero, foe, card, hit, new List<string>());
            Ok(Math.Abs(hero.Effects.ConsumedDamageModPercent - before - 20) < 1e-6, "an item SWING line adds to this swing");
            hero.Effects.ConsumedDamageModPercent = before;
        }

        private static void TestOwnerCashAndRelease()
        {
            TestBase.SetCurrentTestName(nameof(TestOwnerCashAndRelease));
            var hero = Hero("Casher");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            Stores.Add(hero, "harden", 3);
            var cash = CrossWireRule.Parse("ONKILL -> CASH harden 100", "t")!;
            int spent = VerbPresets.CashFromRule(hero, foe, cash);
            Ok(spent >= 3 && Stores.Get(hero, "harden") == 0, $"an item CASH spends the store ({spent})");
            VerbPresets.QueueRelease(hero, 25);
            Ok(VerbPresets.TryTakeRelease(hero, out double rate) && Math.Abs(rate - 25) < 1e-9 && !VerbPresets.TryTakeRelease(hero, out _),
                "an item RELEASE waits for the next swing, once");
        }

        private static void TestCashKeepsEvent()
        {
            TestBase.SetCurrentTestName(nameof(TestCashKeepsEvent));
            var r = CrossWireRule.Parse("ONKILL CHANCE 50% IF HP<50 -> CASH FULLEST 50", "t")!;
            Ok(r.When == "ONKILL" && r.Chance > 0 && r.Conditions.Count == 1, "CASH keeps its event, gate and condition");
            var bare = ActionRules.ParseWritten("-> CASH FULLEST 75", "card");
            Ok(bare.Count == 1 && bare[0].When == "ONCONNECT", "a card's bare CASH line is still ONCONNECT");
        }

        private static void TestGrantAdvantage()
        {
            TestBase.SetCurrentTestName(nameof(TestGrantAdvantage));
            var r = CrossWireRule.Parse("ONMISS -> GRANT ADVANTAGE 1 FOR rolls 1", "t");
            Ok(r != null && r.Store == "ADVANTAGE", "GRANT ADVANTAGE parses as a roll grant");
            Ok(CrossWireRule.NextStats.Contains("ADVANTAGE") && CrossWireRule.NextStats.Contains("DISADVANTAGE"), "advantage stats are grantable");
        }

        private static void TestLintClean()
        {
            TestBase.SetCurrentTestName(nameof(TestLintClean));
            var issues = RuleLint.Run();
            var errors = issues.Where(i => i.Severity == RuleLint.Error).ToList();
            Ok(errors.Count == 0, $"every rule in the data parses ({errors.Count} errors: {string.Join(" | ", errors.Take(3).Select(e => e.Owner + ": " + e.Line))})");
            Ok(RuleLint.LastScanned.Values.Sum() > 100, $"the linter scanned the data ({RuleLint.LastScanned.Values.Sum()} lines)");
        }

        private static void TestReferenceCurrent()
        {
            TestBase.SetCurrentTestName(nameof(TestReferenceCurrent));
            string? path = RuleReference.DefaultPath();
            if (path == null || !File.Exists(path))
            {
                Ok(true, "no Documentation folder next to GameData (skipped)");
                return;
            }
            string committed = File.ReadAllText(path).Replace("\r\n", "\n");
            Ok(committed == RuleReference.Generate(), "Documentation/RULES_REFERENCE.md is current (run DF.exe RULEREF)");
        }
    }
}
