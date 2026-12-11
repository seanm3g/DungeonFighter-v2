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
    /// <summary>Wiring audit 2026-11-27 (Documentation/RULE_WIRING.md): new reads, events, verbs, gotcha fixes, tools.</summary>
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
            TestRankFromEvent();
            TestAmplify();
            TestChargesAndSelfAmplify();
            TestAttributeGain();
            TestEnemyWrittenRules();
            TestLongChainRuns();
            TestStateEvents();
            TestRunOutAndWearOff();
            TestEnemyPassivesAndTurns();
            TestOrNotConditions();
            TestRateLimits();
            TestEachHitLayer();
            TestWardAndLethal();
            TestStatusGuards();
            TestMute();
            TestEnemyGrants();
            TestTargetsAndFlowEvents();
            TestMoveVerbs();
            TestTakenAndTicks();
            TestAfterDelay();
            TestMaxHp();
            TestValueConditions();
            TestGridDecided();
            TestCorpus();
            TestFoeKeys();
            TestRoomAndDungeon();
            TestLootPassives();
            TestRewrite();
            TestShuffle();
            TestCleanseAndSpendPaths();
            TestTurnSpans();
            TestTargetKeysAndTallies();
            TestDamagePayThen();
            TestOnDeath();
            TestMaterialTriggers();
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
            RuleEngine.DispatchOwnedSwing(hero, foe, card, hit, new List<string>());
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

        private static void Connect(Character hero, Actor foe, Action card) =>
            RuleEngine.DispatchCombat(hero, w => w == "ONCONNECT", false,
                new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = card });

        private static void TestRankFromEvent()
        {
            TestBase.SetCurrentTestName(nameof(TestRankFromEvent));
            var hero = Hero("Ranker");
            hero.Progression.LearnedSkillRanks["t-wire-rank"] = 1;
            CrossWires.ResetFight(hero);
            Ok(CrossWireRule.Parse("ONKILL -> RANK t-wire-rank 2 FOR dungeon", "t") is { Verb: "RANK", Scope: "dungeon", IsPassive: false }, "RANK from an event parses");
            int r0 = CrossWires.EffectiveSkillRank(hero, "t-wire-rank");
            RuleState.For(hero).AddTempRank("t-wire-rank", 2, "fight");
            Ok(CrossWires.EffectiveSkillRank(hero, "t-wire-rank") == r0 + 2, "a fight rank adds to the node");
            CrossWires.ResetFight(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "t-wire-rank") == r0, "and ends with the fight");
            RuleState.For(hero).AddTempRank("t-wire-rank", 1, "dungeon");
            CrossWires.ResetFight(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "t-wire-rank") == r0 + 1, "a dungeon rank survives the fight");
            CrossWires.ClearDungeonRuleState(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "t-wire-rank") == r0, "and ends with the dungeon");
        }

        private static void TestAmplify()
        {
            TestBase.SetCurrentTestName(nameof(TestAmplify));
            var card = Card("WIRE AMP");
            var hero = Hero("Amplifier", card);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            CrossWires.ResetFight(hero);
            Wear(hero, "ONCONNECT -> ADD harden 2");
            int h0 = Stores.Get(hero, "harden");
            Connect(hero, foe, card);
            int plain = Stores.Get(hero, "harden") - h0;
            Wear(hero, "WHILE -> AMPLIFY ITEMS 100%");
            int h1 = Stores.Get(hero, "harden");
            Connect(hero, foe, card);
            int amped = Stores.Get(hero, "harden") - h1;
            Ok(plain >= 2 && amped == plain * 2, $"AMPLIFY ITEMS 100% doubles item lines ({plain} -> {amped})");
        }

        private static void TestChargesAndSelfAmplify()
        {
            TestBase.SetCurrentTestName(nameof(TestChargesAndSelfAmplify));
            var card = Card("WIRE CHARGE");
            var hero = Hero("Charger", card);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            CrossWires.ResetFight(hero);
            Wear(hero, "ONCONNECT -> CHARGE 1; ONCONNECT IF CHARGES>=2 -> ADD focus 1");
            int f0 = Stores.Get(hero, "focus");
            Connect(hero, foe, card);
            Connect(hero, foe, card);
            int afterTwo = Stores.Get(hero, "focus");
            Connect(hero, foe, card);
            Ok(afterTwo == f0 && Stores.Get(hero, "focus") > f0, "a piece's charges grow during the fight and unlock its line");
            CrossWires.ResetFight(hero);
            var hero2 = Hero("SelfAmp", card);
            HeroEventHub.SetTarget(hero2, foe);
            CrossWires.ResetFight(hero2);
            Wear(hero2, "ONCONNECT -> ADD harden 1; ONCONNECT -> AMPLIFY SELF 100%");
            int a = Stores.Get(hero2, "harden");
            Connect(hero2, foe, card);
            int first = Stores.Get(hero2, "harden") - a;
            int b = Stores.Get(hero2, "harden");
            Connect(hero2, foe, card);
            int second = Stores.Get(hero2, "harden") - b;
            Ok(second > first, $"AMPLIFY SELF grows the piece's own lines during the fight ({first} -> {second})");
        }

        private static void TestAttributeGain()
        {
            TestBase.SetCurrentTestName(nameof(TestAttributeGain));
            var card = Card("WIRE STR");
            var hero = Hero("Strong", card);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "ONCONNECT -> GRANT STR 2 FOR fight; ONGAIN:STR -> ADD focus 1");
            int f0 = Stores.Get(hero, "focus");
            Connect(hero, foe, card);
            Ok(Stores.Get(hero, "focus") > f0, "gaining STR raises ONGAIN:STR");
        }

        private static void TestEnemyWrittenRules()
        {
            TestBase.SetCurrentTestName(nameof(TestEnemyWrittenRules));
            var hero = Hero("Foe Of");
            var enemy = new Enemy("Wired Goblin", 10, 500, 10, 5, 5, 5);
            enemy.Affixes.Add(new RPGGame.Data.EnemyAffixDef
            {
                Name = "Wired", Rules = "ONCONNECT -> ADD harden 1; ONTAKEHIT -> ADD fortify 1; ONSUFFER:bleed -> ADD focus 1; ONCONNECT -> CHARGE 1"
            });
            RuleBook.Invalidate(enemy);
            Ok(RuleBook.For(enemy).Count == 4, $"the enemy's written lines are in its rule book ({RuleBook.For(enemy).Count})");
            int h0 = Stores.Get(enemy, "harden");
            EnemyRules.OnEvent(enemy, new CombatEvent(CombatEventType.ActionHit, enemy) { Target = hero, Action = Card("JAB") }, takeHit: false);
            Ok(Stores.Get(enemy, "harden") > h0, "an enemy line fires on its own hit");
            int f0 = Stores.Get(enemy, "fortify");
            EnemyRules.OnEvent(enemy, new CombatEvent(CombatEventType.ActionHit, hero) { Target = enemy, Action = Card("STRIKE") }, takeHit: true);
            Ok(Stores.Get(enemy, "fortify") > f0, "an enemy line fires when it is hit (ONTAKEHIT)");
            int fo0 = Stores.Get(enemy, "focus");
            HeroEventHub.OnStatusesApplied(hero, enemy, new[] { "bleed" });
            Ok(Stores.Get(enemy, "focus") > fo0, "an enemy hears ONSUFFER when the hero statuses it");
            Ok(!RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "STRIP", passive: false) && RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "APPLY", passive: false),
                "the linter knows which verbs enemies use");
        }

        private static void TestLongChainRuns()
        {
            TestBase.SetCurrentTestName(nameof(TestLongChainRuns));
            var hero = Hero("Chainer Long");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            // Five different rules, each fed by the one before: generation 0 .. 4.
            Wear(hero, "ONSELFCOST -> ADD harden 1; ONGAIN:harden -> ADD focus 1; ONGAIN:focus -> ADD fortify 1; "
                + "ONGAIN:fortify -> ADD haste 1; ONGAIN:haste -> ADD temphp 3");
            int t0 = Stores.Get(hero, "temphp");
            long stopped = RuleEngine.ChainsStopped;
            HeroEventHub.Raise(hero, "ONSELFCOST");
            Ok(Stores.Get(hero, "temphp") > t0, "a chain of five different rules runs to the end (past the old 2-step cap)");
            Ok(RuleEngine.ChainsStopped == stopped, "nothing repeated, nothing stopped");
            // A loop: bleed adds burn, burn adds bleed; each line fires once per chain.
            var hero2 = Hero("Looper");
            HeroEventHub.SetTarget(hero2, foe);
            Wear(hero2, "ONSTATUSAPPLY:bleed -> APPLY burn 1; ONSTATUSAPPLY:burn -> APPLY bleed 1");
            int b0 = foe.BurnIntensity + foe.PendingBurnFromHits, l0 = foe.BleedIntensity + foe.PendingBleedFromHits;
            HeroEventHub.OnStatusesApplied(hero2, foe, new[] { "bleed" });
            int burn = foe.BurnIntensity + foe.PendingBurnFromHits - b0, bleed = foe.BleedIntensity + foe.PendingBleedFromHits - l0;
            Ok(burn == 1 && bleed == 1, $"a loop runs each line once, then stops ({burn} burn, {bleed} bleed)");
            Ok(!RuleEngine.Resolving, "no scope is left open");
        }

        private static void TestStateEvents()
        {
            TestBase.SetCurrentTestName(nameof(TestStateEvents));
            var hero = Hero("Stater");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "ONHPBELOW:50 -> ADD harden 1; ONHEAL -> ADD focus 1; ONDODGE -> ADD fortify 1");
            int max = hero.GetEffectiveMaxHealth();
            hero.CurrentHealth = max;
            int h0 = Stores.Get(hero, "harden");
            hero.TakeDamage((int)(max * 0.3));
            Ok(Stores.Get(hero, "harden") == h0, "ONHPBELOW:50 stays quiet above half HP");
            hero.TakeDamage((int)(max * 0.3));
            int h1 = Stores.Get(hero, "harden");
            Ok(h1 > h0, "dropping below half HP raises ONHPBELOW:50");
            hero.TakeDamage(1);
            Ok(Stores.Get(hero, "harden") == h1, "it fires on the crossing, not on every hit below the line");
            int f0 = Stores.Get(hero, "focus");
            hero.Heal(5);
            Ok(Stores.Get(hero, "focus") > f0, "healing raises ONHEAL");
            int fo0 = Stores.Get(hero, "fortify");
            StateEvents.OnMissed(foe, hero);
            Ok(Stores.Get(hero, "fortify") > fo0, "an enemy missing you raises ONDODGE");
            int fo1 = Stores.Get(hero, "fortify");
            StateEvents.OnMissed(hero, foe);
            Ok(Stores.Get(hero, "fortify") == fo1, "your own miss is not your dodge");
            foe.CurrentHealth = 0;
            int f1 = Stores.Get(hero, "focus");
            hero.Heal(5);
            Ok(Stores.Get(hero, "focus") == f1, "between fights (foe dead) heals raise nothing");
        }

        private static void TestRunOutAndWearOff()
        {
            TestBase.SetCurrentTestName(nameof(TestRunOutAndWearOff));
            var hero = Hero("Runner");
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            HeroEventHub.SetTarget(foe, hero);
            Wear(hero, "ONLOSE:temphp -> ADD focus 1; ONWEAROFF:expose -> ADD fortify 1");
            Stores.Add(hero, "temphp", 3);
            Stores.Add(foe, "expose", 1);
            StateEvents.CheckBoth(hero, foe);
            int f0 = Stores.Get(hero, "focus"), fo0 = Stores.Get(hero, "fortify");
            StateEvents.CheckBoth(hero, foe);
            Ok(Stores.Get(hero, "focus") == f0 && Stores.Get(hero, "fortify") == fo0, "nothing runs out while stores hold");
            Stores.SpendAll(hero, "temphp");
            foe.ExposeStacks = null;
            foe.ExposeTurns = 0;
            StateEvents.CheckBoth(hero, foe);
            Ok(Stores.Get(hero, "focus") > f0, "spending temp HP to 0 raises ONLOSE:temphp");
            Ok(Stores.Get(hero, "fortify") > fo0, "Expose ending on the foe raises ONWEAROFF:expose for you");
            StateEvents.ResetFight(hero);
            StateEvents.ResetFight(foe);
        }

        private static void TestEnemyPassivesAndTurns()
        {
            TestBase.SetCurrentTestName(nameof(TestEnemyPassivesAndTurns));
            var hero = Hero("Facing");
            var plain = new Enemy("Plain Goblin", 10, 500, 10, 5, 5, 5, armor: 10);
            var wired = new Enemy("Wired Goblin", 10, 500, 10, 5, 5, 5, armor: 10);
            wired.Affixes.Add(new RPGGame.Data.EnemyAffixDef
            {
                Name = "Wired", Rules = "WHILE -> ARMOR 50%; WHILE IF HP<50 -> DAMAGE 20%; WHILE -> SPEED 25%; ONTURN -> ADD harden 1; ONENEMYACT -> ADD focus 1"
            });
            RuleBook.Invalidate(wired);
            HeroEventHub.SetTarget(wired, hero);
            Ok(wired.Health.GetEffectiveArmor() > plain.Health.GetEffectiveArmor(),
                $"an enemy's WHILE -> ARMOR line raises its armor ({plain.Health.GetEffectiveArmor()} -> {wired.Health.GetEffectiveArmor()})");
            Ok(CrossWires.Passive(wired, "DAMAGE") == 0, "a conditional enemy passive waits for its condition");
            wired.CurrentHealth = wired.GetEffectiveMaxHealth() / 3;
            Ok(Math.Abs(CrossWires.Passive(wired, "DAMAGE") - 20) < 1e-9, "below half HP the enemy's DAMAGE line holds");
            Ok(RPGGame.Combat.Calculators.SpeedCalculator.CalculateAttackSpeed(wired) < RPGGame.Combat.Calculators.SpeedCalculator.CalculateAttackSpeed(plain), "an enemy's WHILE -> SPEED line makes it faster");
            int h0 = Stores.Get(wired, "harden");
            EnemyRules.OnTurnStart(wired);
            Ok(Stores.Get(wired, "harden") > h0, "an enemy hears its own turn start (ONTURN)");
            int f0 = Stores.Get(wired, "focus");
            EnemyRules.OnFoeAct(wired);
            Ok(Stores.Get(wired, "focus") > f0, "an enemy hears the hero acting (ONENEMYACT)");
            Ok(RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "DAMAGE", passive: true)
                && !RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "TAGAS", passive: true),
                "the linter allows enemy DAMAGE / ARMOR / SPEED / HIT / CRIT passives only");
        }

        private static Enemy Foe(string name, string rules = "")
        {
            var foe = new Enemy(name, 10, 500, 10, 5, 5, 5);
            if (rules.Length > 0)
                foe.Affixes.Add(new RPGGame.Data.EnemyAffixDef { Name = name + " lines", Rules = rules });
            RuleBook.Invalidate(foe);
            return foe;
        }

        private static void TestOrNotConditions()
        {
            TestBase.SetCurrentTestName(nameof(TestOrNotConditions));
            var hero = Hero("Logic");
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "WHILE IF NOT TARGET expose -> DAMAGE 10; WHILE IF TARGET bleed OR TARGET burn -> DAMAGE 5");
            Ok(Math.Abs(CrossWires.Passive(hero, "DAMAGE", foe) - 10) < 1e-9, "NOT TARGET expose holds on a clean target, the OR clause does not");
            Stores.Add(foe, "burn", 1);
            Ok(Math.Abs(CrossWires.Passive(hero, "DAMAGE", foe) - 15) < 1e-9, "TARGET bleed OR TARGET burn holds on burn alone");
            Stores.Add(foe, "expose", 1);
            Ok(Math.Abs(CrossWires.Passive(hero, "DAMAGE", foe) - 5) < 1e-9, "NOT TARGET expose fails once the target is exposed");
            var r = CrossWireRule.Parse("ONCONNECT IF NOT HP<50 OR TARGET bleed AND STEP>=2 -> ADD focus 1");
            Ok(r != null && r.Conditions.Count == 2 && r.Conditions[0].Not && r.Conditions[0].Or?.Count == 1,
                "OR binds tighter than AND: (NOT HP<50 OR TARGET bleed) AND STEP>=2");
            Ok(CrossWireRule.Parse("ONCONNECT IF HP<50 OR -> ADD focus 1") == null, "a dangling OR does not parse");
        }

        private static void TestRateLimits()
        {
            TestBase.SetCurrentTestName(nameof(TestRateLimits));
            var hero = Hero("Limiter");
            CrossWires.ResetFight(hero);
            HeroEventHub.ResetFight(hero);
            var perTurn = CrossWireRule.Parse("ONKILL ONCE PER TURN -> ADD harden 1", "t")!;
            Ok(perTurn.Once && perTurn.OncePer == "turn" && perTurn.Text.Contains("PER TURN"), "ONCE PER TURN parses (text kept whole)");
            Ok(RuleVerbs.PassesGates(hero, perTurn, "t#perTurn") && !RuleVerbs.PassesGates(hero, perTurn, "t#perTurn"), "ONCE PER TURN: the second match in a turn is held");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok(RuleVerbs.PassesGates(hero, perTurn, "t#perTurn"), "ONCE PER TURN: a new turn frees it");

            var cd = CrossWireRule.Parse("ONKILL COOLDOWN 2 -> ADD harden 1", "t")!;
            Ok(RuleVerbs.PassesGates(hero, cd, "t#cd"), "COOLDOWN 2 fires the first time");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok(!RuleVerbs.PassesGates(hero, cd, "t#cd"), "COOLDOWN 2 waits a turn later");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok(RuleVerbs.PassesGates(hero, cd, "t#cd"), "COOLDOWN 2 fires again two turns later");

            var lim = CrossWireRule.Parse("ONKILL LIMIT 2 -> ADD harden 1", "t")!;
            Ok(RuleVerbs.PassesGates(hero, lim, "t#lim") && RuleVerbs.PassesGates(hero, lim, "t#lim") && !RuleVerbs.PassesGates(hero, lim, "t#lim"),
                "LIMIT 2 fires twice a fight");
            CrossWires.ResetFight(hero);
            Ok(RuleVerbs.PassesGates(hero, lim, "t#lim"), "LIMIT resets with the fight");

            var swing = CrossWireRule.Parse("ONKILL ONCE PER SWING -> ADD harden 1", "t")!;
            var card = Card("JAB");
            using (ActionRules.BeginSwing(hero, card))
                Ok(RuleVerbs.PassesGates(hero, swing, "t#swing") && !RuleVerbs.PassesGates(hero, swing, "t#swing"), "ONCE PER SWING holds within a swing");
            using (ActionRules.BeginSwing(hero, card))
                Ok(RuleVerbs.PassesGates(hero, swing, "t#swing"), "ONCE PER SWING frees on the next swing");

            var dungeon = CrossWireRule.Parse("ONKILL ONCE PER DUNGEON -> ADD harden 1", "t")!;
            Ok(RuleVerbs.PassesGates(hero, dungeon, "t#dungeon"), "ONCE PER DUNGEON fires once");
            CrossWires.ResetFight(hero);
            Ok(!RuleVerbs.PassesGates(hero, dungeon, "t#dungeon"), "ONCE PER DUNGEON survives a new fight");
            CrossWires.ClearDungeonRuleState(hero);
            Ok(RuleVerbs.PassesGates(hero, dungeon, "t#dungeon"), "ONCE PER DUNGEON frees at dungeon end");
            Ok(CrossWireRule.Parse("WHILE COOLDOWN 2 -> DAMAGE 5") == null && CrossWireRule.Parse("ONKILL LIMIT 0 -> ADD harden 1") == null,
                "gates on a passive line, or LIMIT 0, do not parse");

            // Rule identity (2026-12-08): counters key on owner slot + line index, never on text, so the same line on
            // two pieces (or twice on one) counts on its own.
            CrossWires.ResetFight(hero);
            var every = CrossWireRule.Parse("ONCONNECT EVERY 2 -> ADD harden 1", "t")!;
            var head = new RuleOwner(RuleOwnerKind.Item, "Helm", RuleBook.ItemOrder + 1);
            var feet = new RuleOwner(RuleOwnerKind.Item, "Helm", RuleBook.ItemOrder + 4);
            string h0 = CrossWires.RuleId(head, 0), h1 = CrossWires.RuleId(head, 1), f0 = CrossWires.RuleId(feet, 0);
            Ok(h0 == "ITEM:1#0" && h1 != h0 && f0 != h0, "rule ids are owner slot + line index");
            Ok(!RuleVerbs.PassesGates(hero, every, h0) && !RuleVerbs.PassesGates(hero, every, f0) && !RuleVerbs.PassesGates(hero, every, h1)
               && RuleVerbs.PassesGates(hero, every, h0), "EVERY counts per rule instance, not per line text");
            CrossWires.ResetFight(hero);
        }

        private static void TestEachHitLayer()
        {
            TestBase.SetCurrentTestName(nameof(TestEachHitLayer));
            var hero = Hero("Flurry");
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            Wear(hero, "ONEACHHIT -> ADD focus 1; ONEACHHIT IF HIT=2 -> ADD fortify 1; ONEACHHIT IF DEALT>=50 -> ADD harden 1");
            int f0 = Stores.Get(hero, "focus"), fo0 = Stores.Get(hero, "fortify"), h0 = Stores.Get(hero, "harden");
            for (int i = 0; i < 3; i++)
                HitEvents.Landed(hero, foe, i, 10);
            Ok(Stores.Get(hero, "focus") - f0 == 3, "a 3-hit swing raises ONEACHHIT 3 times (each hit its own chain)");
            Ok(Stores.Get(hero, "fortify") - fo0 == 1, "IF HIT=2 fires on the second hit only");
            Ok(Stores.Get(hero, "harden") == h0, "IF DEALT>=50 waits for a big hit");
            HitEvents.Landed(hero, foe, 0, 60);
            Ok(Stores.Get(hero, "harden") > h0, "DEALT reads the hit's damage");

            var cardHero = Hero("Carded");
            var cardFoe = Foe("Goblin");
            HeroEventHub.SetTarget(cardHero, cardFoe);
            var flurry = Card("FLURRY", "ONEACHHIT -> APPLY bleed 1");
            int b0 = Stores.Get(cardFoe, "bleed");
            using (ActionRules.BeginSwing(cardHero, flurry))
            {
                HitEvents.Landed(cardHero, cardFoe, 0, 5);
                HitEvents.Landed(cardHero, cardFoe, 1, 5);
            }
            Ok(Stores.Get(cardFoe, "bleed") - b0 == 2, "a card's ONEACHHIT line applies on every hit of its swing");

            var taker = Hero("Taker");
            var hitter = Foe("Ogre");
            HeroEventHub.SetTarget(taker, hitter);
            Wear(taker, "ONEACHHITTAKEN IF TAKEN>=5 -> ADD harden 1");
            int t0 = Stores.Get(taker, "harden");
            HitEvents.Landed(hitter, taker, 0, 6);
            HitEvents.Landed(hitter, taker, 1, 6);
            Ok(Stores.Get(taker, "harden") - t0 == 2, "ONEACHHITTAKEN fires per hit taken, TAKEN reads it");
        }

        private static void TestWardAndLethal()
        {
            TestBase.SetCurrentTestName(nameof(TestWardAndLethal));
            var hero = Hero("Warded");
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            Stores.Add(hero, HitEvents.WardStore, 1);
            Ok(HitEvents.Ward(foe, hero, 30) == 0, "a ward charge blocks a hit");
            Ok(HitEvents.Ward(foe, hero, 30) == 30, "and is spent");
            Ok(HitEvents.Ward(hero, hero, 30) == 30, "your own damage ignores your ward");

            var saved = Hero("Saved");
            var killer = Foe("Ogre");
            HeroEventHub.SetTarget(saved, killer);
            HeroEventHub.SetTarget(killer, saved);
            CrossWires.ResetFight(saved);
            Wear(saved, "ONLETHAL ONCE -> HEAL 20");
            saved.CurrentHealth = saved.GetEffectiveMaxHealth();
            saved.TakeDamage(saved.GetEffectiveMaxHealth() * 5);
            Ok(saved.IsAlive && saved.CurrentHealth > 1, $"ONLETHAL cheats death and its heal lands ({saved.CurrentHealth} HP)");
            saved.TakeDamage(saved.GetEffectiveMaxHealth() * 5);
            Ok(!saved.IsAlive, "ONCE: the second lethal blow kills");

            var plain = Hero("Plain");
            HeroEventHub.SetTarget(plain, Foe("Goblin"));
            plain.TakeDamage(plain.GetEffectiveMaxHealth() * 5);
            Ok(!plain.IsAlive, "with no ONLETHAL line a lethal blow kills");

            var boss = Foe("Lich", "ONLETHAL ONCE -> ADD harden 2");
            var slayer = Hero("Slayer");
            HeroEventHub.SetTarget(boss, slayer);
            boss.TakeDamage(boss.GetEffectiveMaxHealth() * 5);
            Ok(boss.IsAlive && boss.CurrentHealth == 1, "an enemy's ONLETHAL line keeps it at 1 HP");
            CrossWires.ResetFight(saved);
        }

        private static void TestStatusGuards()
        {
            TestBase.SetCurrentTestName(nameof(TestStatusGuards));
            var hero = Hero("Applier");
            var immune = Foe("Golem", "WHILE -> IMMUNE bleed");
            Stores.Add(immune, "bleed", 2);
            HeroEventHub.OnRuleApplied(hero, immune, "bleed", 2);
            Ok(Stores.Get(immune, "bleed") == 0, "IMMUNE bleed: a rule's bleed does not land");

            var resister = Hero("Resister");
            var foe = Foe("Goblin");
            Stores.Add(resister, StatusGuard.ResistStore, 1);
            Stores.Add(resister, "expose", 1);
            HeroEventHub.OnRuleApplied(foe, resister, "expose", 1);
            Ok(Stores.Get(resister, "expose") == 0 && Stores.Get(resister, StatusGuard.ResistStore) == 0,
                "a resist charge cancels one status and is spent");

            var converter = Hero("Converter");
            Wear(converter, "WHILE -> CONVERT bleed INTO burn");
            var victim = Foe("Goblin");
            Stores.Add(victim, "bleed", 2);
            HeroEventHub.OnRuleApplied(converter, victim, "bleed", 2);
            Ok(Stores.Get(victim, "bleed") == 0 && Stores.Get(victim, "burn") > 0, "CONVERT bleed INTO burn (a rule's apply)");

            var hitVictim = Foe("Goblin");
            var snap = StatusApplySnapshot.Take(hitVictim);
            Stores.Add(hitVictim, "bleed", 2);
            var gained = snap.PublishGained(converter, hitVictim, null);
            Ok(gained.Contains("burn") && !gained.Contains("bleed") && Stores.Get(hitVictim, "bleed") == 0 && Stores.Get(hitVictim, "burn") > 0,
                "CONVERT inside a hit: the snapshot reports burn, the bleed is taken back");
            Ok(CrossWireRule.Parse("WHILE -> CONVERT bleed bleed") == null && CrossWireRule.Parse("ONKILL -> IMMUNE bleed") == null,
                "CONVERT to itself, or a triggered IMMUNE, do not parse");
        }

        private static void TestMute()
        {
            TestBase.SetCurrentTestName(nameof(TestMute));
            var hero = Hero("Muted");
            Wear(hero, "WHILE -> DAMAGE 10");
            var silencer = Foe("Banshee", "WHILE IF HP<50 -> MUTE HEAD");
            Ok(Math.Abs(CrossWires.Passive(hero, "DAMAGE") - 10) < 1e-9, "no foe: the head piece's line holds");
            HeroEventHub.SetTarget(hero, silencer);
            Ok(Math.Abs(CrossWires.Passive(hero, "DAMAGE") - 10) < 1e-9, "the foe's MUTE waits for its condition");
            silencer.CurrentHealth = silencer.GetEffectiveMaxHealth() / 3;
            Ok(CrossWires.Passive(hero, "DAMAGE") == 0, "WHILE IF HP<50 -> MUTE HEAD silences the hero's head piece");

            var hero2 = Hero("Muted2");
            Wear(hero2, "WHILE -> DAMAGE 10");
            var shouter = Foe("Harpy", "ONTURN -> MUTE ITEMS");
            HeroEventHub.SetTarget(hero2, shouter);
            HeroEventHub.SetTarget(shouter, hero2);
            EnemyRules.OnTurnStart(shouter);
            Ok(CrossWires.Passive(hero2, "DAMAGE") == 0, "an enemy's ONTURN -> MUTE ITEMS silences gear for the fight");
            CrossWires.ResetFight(hero2);
            Ok(Math.Abs(CrossWires.Passive(hero2, "DAMAGE") - 10) < 1e-9, "a new fight lifts it");

            var card = Card("HUSHED", "-> ADD focus 1");
            Ok(!Mutes.IsCardMuted(hero2, card), "cards are not muted by an ITEMS mute");
            Mutes.Add(hero2, "CARDS", "fight");
            Ok(Mutes.IsCardMuted(hero2, card), "MUTE CARDS silences card rules");
            CrossWires.ResetFight(hero2);
        }

        private static void TestEnemyGrants()
        {
            TestBase.SetCurrentTestName(nameof(TestEnemyGrants));
            var hero = Hero("Facing2");
            var brute = Foe("Brute", "ONTURN -> SWING DAMAGE 30%; ONTURN ONCE -> GRANT HIT 2 FOR fight");
            HeroEventHub.SetTarget(brute, hero);
            EnemyRules.OnTurnStart(brute);
            EnemyBonuses.BeginSwing(brute);
            Ok(Math.Abs(CrossWires.Passive(brute, "DAMAGE") - 30) < 1e-9, "an enemy's ONTURN -> SWING DAMAGE lands on that swing");
            Ok(Math.Abs(CrossWires.Passive(brute, "HIT") - 2) < 1e-9, "GRANT HIT FOR fight on an enemy");
            EnemyBonuses.EndSwing(brute);
            Ok(CrossWires.Passive(brute, "DAMAGE") == 0 && Math.Abs(CrossWires.Passive(brute, "HIT") - 2) < 1e-9,
                "the swing bonus is used up, the fight bonus stays");

            var casher = Foe("Hoarder", "ONENEMYACT -> CASH harden 100");
            HeroEventHub.SetTarget(casher, hero);
            Stores.Add(casher, "harden", 2);
            EnemyRules.OnFoeAct(casher);
            Ok(Stores.Get(casher, "harden") == 0, "an enemy's CASH spends its store");
            Ok(RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "SWING", passive: false)
                && RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "IMMUNE", passive: true)
                && !RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "STRIP", passive: false),
                "the linter allows enemy SWING / GRANT / CASH / MUTE / IMMUNE, not STRIP");
        }

        private static void TestTargetsAndFlowEvents()
        {
            TestBase.SetCurrentTestName(nameof(TestTargetsAndFlowEvents));
            var all = CrossWireRule.Parse("ONCONNECT -> APPLY bleed 2 ALL");
            Ok(all != null && all.TargetMode == "all" && all.Verb == "APPLY" && all.Amount == 2, "APPLY bleed 2 ALL parses");
            Ok(CrossWireRule.Parse("ONCONNECT -> APPLY bleed 2 LOWEST")?.TargetMode == "lowest", "APPLY ... LOWEST parses");
            var hero = Hero("Spreader");
            var foe = Foe("Goblin");
            Ok(RuleTargets.Resolve(hero, foe, "all").Count == 1, "outside a room, ALL is the target alone");
            Ok(RuleTargets.Resolve(foe, hero, "all").Count == 1, "an enemy's ALL is its one foe");

            var flow = Hero("Walker");
            Wear(flow, "ONFIGHTEND -> ADD focus 1; ONROOMENTER -> ADD fortify 1");
            int f0 = Stores.Get(flow, "focus"), fo0 = Stores.Get(flow, "fortify");
            HeroEventHub.Raise(flow, "ONFIGHTEND");
            HeroEventHub.Raise(flow, "ONROOMENTER");
            Ok(Stores.Get(flow, "focus") > f0 && Stores.Get(flow, "fortify") > fo0, "ONFIGHTEND and ONROOMENTER reach the hero's rules");
            Ok(!RuleCapabilities.EventReachable(RuleOwnerKind.Action, "ONLETHAL")
                && !RuleCapabilities.EventReachable(RuleOwnerKind.Enemy, "ONFIGHTEND")
                && RuleCapabilities.EventReachable(RuleOwnerKind.Action, "ONEACHHIT"),
                "cards hear ONEACHHIT, not ONLETHAL; enemies do not hear ONFIGHTEND");
        }

        private static void TestMoveVerbs()
        {
            TestBase.SetCurrentTestName(nameof(TestMoveVerbs));
            (Character hero, Enemy foe) Pair(string name, string rule)
            {
                var h = Hero(name);
                var f = Foe("Goblin");
                HeroEventHub.SetTarget(h, f);
                Wear(h, rule);
                return (h, f);
            }
            var (purger, p) = Pair("Purger", "ONFIGHTEND -> PURGE harden all");
            Stores.Add(p, "harden", 3);
            HeroEventHub.Raise(purger, "ONFIGHTEND");
            Ok(Stores.Get(p, "harden") == 0, "PURGE harden all strips the target's harden");

            var (stealer, s) = Pair("Stealer", "ONFIGHTEND -> STEAL harden 2");
            Stores.Add(s, "harden", 3);
            int h0 = Stores.Get(stealer, "harden");
            HeroEventHub.Raise(stealer, "ONFIGHTEND");
            Ok(Stores.Get(s, "harden") == 1 && Stores.Get(stealer, "harden") - h0 == 2, "STEAL harden 2 moves two from the target to you");

            var (passer, v) = Pair("Passer", "ONFIGHTEND -> PASS bleed 2");
            Stores.Add(passer, "bleed", 3);
            int vb0 = Stores.Get(v, "bleed");
            HeroEventHub.Raise(passer, "ONFIGHTEND");
            Ok(Stores.Get(passer, "bleed") == 1 && Stores.Get(v, "bleed") - vb0 == 2, "PASS bleed 2 moves your bleed onto the target");

            var immune = Foe("Golem", "WHILE -> IMMUNE bleed");
            var passer2 = Hero("Passer2");
            HeroEventHub.SetTarget(passer2, immune);
            Wear(passer2, "ONFIGHTEND -> PASS bleed 2");
            Stores.Add(passer2, "bleed", 2);
            HeroEventHub.Raise(passer2, "ONFIGHTEND");
            Ok(Stores.Get(immune, "bleed") == 0, "PASS respects IMMUNE");

            var drained = Hero("Drained");
            var leech = Foe("Leech", "ONENEMYACT -> STEAL focus 1");
            HeroEventHub.SetTarget(leech, drained);
            Stores.Add(drained, "focus", 2);
            int d0 = Stores.Get(drained, "focus");
            EnemyRules.OnFoeAct(leech);
            Ok(Stores.Get(drained, "focus") == d0 - 1, "an enemy's STEAL focus drains the hero's focus");
            Ok(RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "STEAL", passive: false)
                && RuleCapabilities.VerbAllowed(RuleOwnerKind.Action, "PURGE", passive: false),
                "enemies and cards may use STEAL / PURGE");
            Ok(CrossWireRule.Parse("ONKILL -> PURGE harden 0") == null && CrossWireRule.Parse("ONKILL -> STEAL harden 1 PER RAGE") == null,
                "PURGE 0, or PER on a move verb, do not parse");
        }

        private static void TestTakenAndTicks()
        {
            TestBase.SetCurrentTestName(nameof(TestTakenAndTicks));
            var hero = Hero("Tough");
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            HeroEventHub.SetTarget(foe, hero);
            Wear(hero, "WHILE -> TAKEN -25%");
            Ok(CrossWires.ScaleTaken(hero, foe, 100) == 75, "TAKEN -25%: a 100-damage hit lands for 75");
            Ok(TickEvents.Scale(hero, 40) == 30, "TAKEN also cuts damage-over-time ticks");
            var shell = Foe("Shell", "WHILE IF HP<50 -> TAKEN -50%");
            Ok(CrossWires.ScaleTaken(shell, hero, 100) == 100, "an enemy's TAKEN waits for its condition");
            shell.CurrentHealth = shell.GetEffectiveMaxHealth() / 3;
            Ok(CrossWires.ScaleTaken(shell, hero, 100) == 50, "an enemy's WHILE IF HP<50 -> TAKEN -50% halves hits below half HP");

            var ticker = Hero("Ticker");
            var bleeder = Foe("Goblin");
            HeroEventHub.SetTarget(ticker, bleeder);
            HeroEventHub.SetTarget(bleeder, ticker);
            Wear(ticker, "ONTICK:bleed -> ADD focus 1; ONTICK IF DEALT>=10 -> ADD fortify 1");
            int f0 = Stores.Get(ticker, "focus"), fo0 = Stores.Get(ticker, "fortify");
            TickEvents.Ticked(bleeder, "bleed", 5);
            TickEvents.Ticked(bleeder, "burn", 12);
            Ok(Stores.Get(ticker, "focus") - f0 == 1, "ONTICK:bleed hears a bleed tick on your foe, not a burn");
            Ok(Stores.Get(ticker, "fortify") - fo0 == 1, "DEALT reads the tick's damage");

            var sufferer = Hero("Sufferer");
            HeroEventHub.SetTarget(sufferer, Foe("Goblin"));
            Wear(sufferer, "ONTICKTAKEN -> ADD harden 1");
            int s0 = Stores.Get(sufferer, "harden");
            TickEvents.Ticked(sufferer, "poison", 3);
            Ok(Stores.Get(sufferer, "harden") - s0 == 1, "ONTICKTAKEN hears a tick on you");
            Ok(!RuleCapabilities.EventReachable(RuleOwnerKind.Action, "ONTICK"), "cards do not hear ticks (off their swing)");
        }

        private static void TestAfterDelay()
        {
            TestBase.SetCurrentTestName(nameof(TestAfterDelay));
            var hero = Hero("Patient");
            HeroEventHub.SetTarget(hero, Foe("Goblin"));
            CrossWires.ResetFight(hero);
            HeroEventHub.ResetFight(hero);
            Wear(hero, "ONFIGHTEND AFTER 2 -> ADD focus 1");
            int f0 = Stores.Get(hero, "focus");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(hero, "focus") == f0 && DelayedRules.PendingCount(hero) == 1, "AFTER 2: nothing lands at once");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok(Stores.Get(hero, "focus") == f0, "AFTER 2: not after one turn");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok(Stores.Get(hero, "focus") - f0 == 1 && DelayedRules.PendingCount(hero) == 0, "AFTER 2: lands at the start of the second turn");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            CrossWires.ResetFight(hero);
            Ok(DelayedRules.PendingCount(hero) == 0, "a new fight drops what has not landed");

            var carder = Hero("Carder");
            HeroEventHub.SetTarget(carder, Foe("Goblin"));
            CrossWires.ResetFight(carder);
            HeroEventHub.ResetFight(carder);
            var slow = Card("SLOW FUSE", "ONGAIN:harden AFTER 1 -> ADD focus 1");
            int c0 = Stores.Get(carder, "focus");
            using (ActionRules.BeginSwing(carder, slow))
                Stores.Add(carder, "harden", 1);
            Ok(Stores.Get(carder, "focus") == c0 && DelayedRules.PendingCount(carder) == 1, "a card's AFTER line waits too");
            HeroEventHub.OnHeroTurnStart(carder);
            Ok(Stores.Get(carder, "focus") - c0 == 1, "and lands on the holder's next turn");
            Ok(CrossWireRule.Parse("WHILE AFTER 1 -> DAMAGE 5") == null && CrossWireRule.Parse("ONKILL AFTER 0 -> ADD focus 1") == null,
                "AFTER on a passive line, or AFTER 0, do not parse");
            CrossWires.ResetFight(carder);
        }

        private static void TestMaxHp()
        {
            TestBase.SetCurrentTestName(nameof(TestMaxHp));
            var hero = Hero("Big");
            int m = hero.GetEffectiveMaxHealth();
            Wear(hero, "WHILE -> MAXHP 50");
            Ok(hero.GetEffectiveMaxHealth() == m + 50, $"WHILE -> MAXHP 50 adds 50 max HP ({m} -> {hero.GetEffectiveMaxHealth()})");
            Wear(hero, "WHILE -> MAXHP 10%");
            Ok(hero.GetEffectiveMaxHealth() == m + 50 + m / 10, "MAXHP 10% adds a tenth of max HP");
            Wear(hero, "WHILE IF HP<50 -> MAXHP 20");
            Ok(hero.GetEffectiveMaxHealth() == m + 50 + m / 10, "an HP condition on MAXHP reads without looping");

            var grown = Hero("Grown");
            CrossWires.ResetFight(grown);
            HeroEventHub.SetTarget(grown, Foe("Goblin"));
            Wear(grown, "ONFIGHTEND -> GRANT MAXHP 30 FOR fight");
            int g = grown.GetEffectiveMaxHealth();
            grown.CurrentHealth = g - 40;
            HeroEventHub.Raise(grown, "ONFIGHTEND");
            Ok(grown.GetEffectiveMaxHealth() == g + 30 && grown.CurrentHealth == g - 10, "GRANT MAXHP 30 raises the cap and heals the 30");
            CrossWires.ResetFight(grown);
            Ok(grown.GetEffectiveMaxHealth() == g, "the fight's grant ends with the fight");
            Ok(CrossWireRule.Parse("ONKILL -> GRANT MAXHP 10 FOR rolls 1") == null && CrossWireRule.Parse("ONKILL -> MAXHP 10") == null,
                "MAXHP grants need FOR fight|dungeon; MAXHP alone is passive");
            Ok(Foe("Giant", "WHILE -> MAXHP 50").GetEffectiveMaxHealth() == Foe("Goblin").GetEffectiveMaxHealth(),
                "enemy max HP stays spawn data");
        }

        private static void TestValueConditions()
        {
            TestBase.SetCurrentTestName(nameof(TestValueConditions));
            var hero = Hero("Compare");
            var foe = Foe("Goblin");
            bool Holds(string line) => CrossWires.ConditionsHold(hero, foe, CrossWireRule.Parse(line, "t")!);
            Ok(CrossWireRule.Parse("ONCONNECT IF HP<TARGET HP -> ADD focus 1") is { } r && r.Conditions[0].RefSubject == "target"
                && r.Conditions[0].RefKey == "HP", "IF HP<TARGET HP parses as a value-to-value condition");
            Ok(!Holds("ONCONNECT IF HP<TARGET HP -> ADD focus 1"), "both at full HP: not lower");
            foe.CurrentHealth = foe.GetEffectiveMaxHealth() / 2;
            Ok(Holds("ONCONNECT IF HP>TARGET HP -> ADD focus 1"), "your HP % above the target's");
            Stores.Add(hero, "harden", 2);
            Stores.Add(foe, "bleed", 1);
            Ok(Holds("ONCONNECT IF harden>TARGET bleed -> ADD focus 1"), "your harden above the target's bleed");
            Ok(!Holds("ONCONNECT IF TARGET bleed>=harden -> ADD focus 1"), "TARGET x op key reads your store on the right");
            Ok(Holds("ONCONNECT IF STR>=STR -> ADD focus 1") && Holds("ONCONNECT IF NOT STR>STR -> ADD focus 1"), "self keys on both sides");
            string text = RuleDescriber.Describe(CrossWireRule.Parse("ONCONNECT IF HP<TARGET HP -> ADD focus 1", "t")!);
            Ok(text.Contains("the target's HP"), $"described: {text}");
        }

        private static void TestGridDecided()
        {
            TestBase.SetCurrentTestName(nameof(TestGridDecided));
            var broken = RuleGrid.BrokenSamples().ToList();
            Ok(broken.Count == 0, $"every grid sample parses ({string.Join(", ", broken)})");
            var undecided = RuleGrid.Undecided().ToList();
            Ok(undecided.Count == 0, $"every \"no\" cell of the rule grid is decided in RuleGrid.Decisions ({undecided.Count}: {string.Join(", ", undecided.Take(8).Select(c => c.Key))})");
            var stale = RuleGrid.Decisions.Keys.Where(k => RuleGrid.Cells().All(c => c.Yes || !c.Key.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList();
            Ok(stale.Count == 0, $"no decision is left for a cell that is now yes or gone ({string.Join(", ", stale.Take(8))})");
            string? path = RuleGrid.DefaultPath();
            if (path != null && File.Exists(path))
                Ok(File.ReadAllText(path).Replace("\r\n", "\n") == RuleGrid.Generate(), "Documentation/RULE_GRID.md is current (run DF.exe RULEREF)");
        }

        private static void TestCorpus()
        {
            TestBase.SetCurrentTestName(nameof(TestCorpus));
            var entries = RuleCorpus.Load();
            if (entries.Count == 0)
            {
                Ok(true, "no Documentation/rule-corpus.json next to GameData (skipped)");
                return;
            }
            var problems = entries.SelectMany(RuleCorpus.Problems).ToList();
            Ok(problems.Count == 0, $"every corpus line parses and its owner can use it ({problems.Count}: {string.Join(" | ", problems.Take(5))})");
            Ok(RuleCorpus.Problems(new RuleCorpus.Entry { Id = "probe", Owner = "card", Line = "ONTAKEHIT -> ADD harden 1", Verdict = "ok" }).Any()
                && RuleCorpus.Problems(new RuleCorpus.Entry { Id = "probe", Owner = "enemy", Line = "ONKILL -> STRIP repeat", Verdict = "ok" }).Any()
                && RuleCorpus.Problems(new RuleCorpus.Entry { Id = "probe", Owner = "item", Line = "ONKILL -> NOPE 1", Verdict = "ok" }).Any(),
                "the corpus check catches an unreachable event, a forbidden verb and a line that does not parse");
            var dupes = entries.GroupBy(e => e.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            Ok(dupes.Count == 0, $"corpus ids are unique ({string.Join(", ", dupes)})");
            string? report = RuleCorpus.DefaultPath(RuleCorpus.ReportName);
            if (report != null && File.Exists(report))
                Ok(File.ReadAllText(report).Replace("\r\n", "\n") == RuleCorpus.Report(entries), "Documentation/RULE_CORPUS.md is current (run DF.exe RULEREF)");
        }

        private static void TestFoeKeys()
        {
            TestBase.SetCurrentTestName(nameof(TestFoeKeys));
            var hero = Hero("Watcher");
            var foe = Foe("Goblin", "ONTURN IF FOE HITSTREAK>=2 -> ADD harden 1");
            HeroEventHub.SetTarget(hero, foe);
            HeroEventHub.SetTarget(foe, hero);
            var r = CrossWireRule.Parse("ONCONNECT IF FOE STEP>=1 -> ADD focus 1");
            Ok(r != null && r.Conditions[0].Subject == "foe", "IF FOE STEP>=1 parses as a foe condition");
            Ok(CrossWireRule.Parse("ONCONNECT IF HITSTREAK>FOE HITSTREAK -> ADD focus 1")?.Conditions[0].RefSubject == "foe",
                "a foe value on the right side parses");
            Ok(CrossWireRule.Parse("WHILE -> DAMAGE 1% PER FOE TURN")?.Per?.Kind == "foe", "PER FOE key parses");
            hero.Effects.MaterialConsecutiveConnects = 3;
            int h0 = Stores.Get(foe, "harden");
            EnemyRules.OnTurnStart(foe);
            Ok(Stores.Get(foe, "harden") > h0, "an enemy line reads the hero's hit streak through FOE");
            hero.Effects.MaterialConsecutiveConnects = 0;
            int h1 = Stores.Get(foe, "harden");
            EnemyRules.OnTurnStart(foe);
            Ok(Stores.Get(foe, "harden") == h1, "and waits while the hero's streak is short");
        }

        private static void TestRoomAndDungeon()
        {
            TestBase.SetCurrentTestName(nameof(TestRoomAndDungeon));
            var dungeon = new Dungeon("Test Halls", 5, 6, "Forest", generationSeed: 7);
            dungeon.Generate();
            var hero = Hero("Delver");
            Wear(hero, "ONDUNGEONSTART -> GRANT STR 2 FOR dungeon; ONDUNGEONCLEAR -> GRANT AGI 1 FOR dungeon");
            int str0 = (int)hero.GetEffectiveStrength();
            DungeonContext.Begin(dungeon, hero);
            Ok((int)hero.GetEffectiveStrength() - str0 == 2, "ONDUNGEONSTART fires when the dungeon begins");
            DungeonContext.EnterRoom(hero, null, 2, dungeon.Rooms.Count);
            bool Holds(string line) => CrossWires.ConditionsHold(hero, null, CrossWireRule.Parse(line, "t")!);
            Ok(Holds("ONCONNECT IF DEPTH=2 -> ADD focus 1") && Holds($"ONCONNECT IF ROOMS={dungeon.Rooms.Count} -> ADD focus 1")
                && Holds("ONCONNECT IF DLEVEL=5 -> ADD focus 1"), "DEPTH, ROOMS and DLEVEL read the dungeon");
            Ok(Holds("ONCONNECT IF DUNGEON forest -> ADD focus 1") && !Holds("ONCONNECT IF DUNGEON lava -> ADD focus 1"),
                "DUNGEON x reads the dungeon's theme");
            DungeonContext.RoomCleared(hero);
            Ok(Holds("ONCONNECT IF CLEARED=1 -> ADD focus 1"), "CLEARED counts rooms cleared");
            Ok(Holds("ONCONNECT IF LEVEL>=1 -> ADD focus 1"), "LEVEL reads your level");

            var next = DungeonContext.NextRoom(hero);
            if (next != null)
            {
                var affix = RPGGame.Data.AffixDataLoader.Room.Affixes.FirstOrDefault();
                if (affix != null)
                {
                    var nr = CrossWireRule.Parse($"ONKILL -> NEXTROOM AFFIX {affix.Name.Replace(' ', '_')}", "t")!;
                    Ok(RuleVerbs.FireMeta(hero, null, nr) && ReferenceEquals(next.RoomAffix, affix), "NEXTROOM AFFIX sets the next room's affix");
                }
                int before = next.GetEnemies().Count;
                var less = CrossWireRule.Parse("ONKILL -> NEXTROOM ENEMIES -9", "t")!;
                RuleVerbs.FireMeta(hero, null, less);
                Ok(next.GetEnemies().Count == Math.Min(before, 1), $"NEXTROOM ENEMIES -n removes enemies, one stays ({before} -> {next.GetEnemies().Count})");
                Ok(RuleVerbs.FireMeta(hero, null, CrossWireRule.Parse("ONKILL -> SKIPROOM 2", "t")!) && DungeonContext.TakeSkips(hero) == 2,
                    "SKIPROOM queues rooms to pass by");
            }
            else
                Ok(true, "one-room dungeon: next-room verbs skipped");

            int agi0 = (int)hero.GetEffectiveAgility();
            DungeonContext.Clear(hero);
            Ok((int)hero.GetEffectiveAgility() - agi0 == 1 && DungeonContext.Current(hero) == null, "ONDUNGEONCLEAR fires, then the context ends");
            Ok(CrossWires.ConditionsHold(hero, null, CrossWireRule.Parse("ONCONNECT IF DEPTH=0 -> ADD focus 1", "t")!), "outside a dungeon the keys read 0");

            // A dungeon identity's hero lines join the hero's rule book while the hero is there.
            var identity = RPGGame.Data.AffixDataLoader.Enemy.Dungeons.FirstOrDefault();
            if (identity != null)
            {
                string saved = identity.HeroRules;
                identity.HeroRules = "WHILE -> DAMAGE 7";
                try
                {
                    var themed = new Dungeon("Themed", 3, 3, identity.Theme, generationSeed: 3);
                    themed.Generate();
                    var visitor = Hero("Visitor");
                    double outside = CrossWires.Passive(visitor, "DAMAGE");
                    DungeonContext.Begin(themed, visitor);
                    Ok(Math.Abs(CrossWires.Passive(visitor, "DAMAGE") - outside - 7) < 1e-9, "a dungeon's heroRules hold while the hero is in it");
                    DungeonContext.End(visitor);
                    RuleBook.Invalidate(visitor);
                    Ok(Math.Abs(CrossWires.Passive(visitor, "DAMAGE") - outside) < 1e-9, "and stop when the dungeon ends");
                }
                finally
                {
                    identity.HeroRules = saved;
                    // (visitor's context ended above)
                }
            }
            CrossWires.ClearDungeonRuleState(hero);
        }

        private static void TestLootPassives()
        {
            TestBase.SetCurrentTestName(nameof(TestLootPassives));
            var hero = Hero("Finder");
            int mf = hero.GetMagicFind();
            Wear(hero, "WHILE -> FIND 15");
            Ok(hero.GetMagicFind() - mf == 15, "WHILE -> FIND 15 adds magic find");
            var longStrip = Hero("Weaver");
            int slots0 = ComboSequenceMaxHelper.GetEffectiveMax(longStrip);
            Wear(longStrip, "WHILE -> STRIPSLOT 1");
            int slots1 = ComboSequenceMaxHelper.GetEffectiveMax(longStrip);
            Ok(slots1 == slots0 + 1,
                $"WHILE -> STRIPSLOT 1 adds a strip slot past the level cap ({slots0} -> {slots1})");
            var brute = Hero("Bruiser");
            double boost0 = CharacterFacade.StatDamageBoostPercent(brute);
            Wear(brute, "WHILE -> STATDMG 25%");
            double boost1 = CharacterFacade.StatDamageBoostPercent(brute);
            Ok(Math.Abs(boost1 - boost0 - 25) < 0.001,
                $"WHILE -> STATDMG 25% adds to the stat damage boost ({boost0} -> {boost1})");
            var granted = Hero("Roarer");
            CrossWires.ResetFight(granted);
            HeroEventHub.SetTarget(granted, Foe("Goblin"));
            Wear(granted, "ONFIGHTEND -> GRANT STATDMG 30% FOR fight");
            double g0 = CharacterFacade.StatDamageBoostPercent(granted);
            HeroEventHub.Raise(granted, "ONFIGHTEND");
            double g1 = CharacterFacade.StatDamageBoostPercent(granted);
            Ok(Math.Abs(g1 - g0 - 30) < 0.001, $"GRANT STATDMG 30% FOR fight adds to the stat damage boost ({g0} -> {g1})");
            granted.ClearEncounterTempEffects();
            Ok(Math.Abs(CharacterFacade.StatDamageBoostPercent(granted) - g0) < 0.001, "the fight's STATDMG grant ends with the fight");
            Ok(CrossWireRule.Parse("ONCONNECT -> GRANT STATDMG 20% FOR rolls 2") != null, "GRANT STATDMG n% FOR rolls parses");
            granted.Effects.AccumulateConsumedModifierBonuses(new List<RPGGame.Data.ActionAttackBonusItem> { new() { Type = "STATDMG_MOD", Value = 15 } });
            Ok(Math.Abs(CharacterFacade.StatDamageBoostPercent(granted) - g0 - 15) < 0.001, "a consumed STATDMG roll grant adds to this swing's boost");
            granted.Effects.ClearConsumedModifierBonuses();

            Ok(CrossWireRule.Parse("WHILE -> LOOTLEVEL 2") != null && CrossWireRule.Parse("ONKILL -> LOOTLEVEL 2") == null,
                "LOOTLEVEL is a passive");
            Ok(CrossWires.ConditionsHold(hero, null, CrossWireRule.Parse("ONCONNECT IF MAXHP>=1 AND ARMOR>=0 -> ADD focus 1", "t")!),
                "MAXHP and ARMOR read as keys");
        }

        private static void TestRewrite()
        {
            TestBase.SetCurrentTestName(nameof(TestRewrite));
            var hero = Hero("Scribe");
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            HeroEventHub.SetTarget(foe, hero);
            CrossWires.ResetFight(hero);
            Wear(hero, "ONFIGHTEND -> APPLY bleed 2");
            Ok(CrossWireRule.Parse("ONKILL -> REWRITE ITEMS STORE FROM bleed INTO burn") is { } rw && rw.Into == "STORE|bleed|burn",
                "REWRITE parses its part, from and to");
            Ok(CrossWireRule.Parse("ONKILL -> REWRITE ITEMS COLOR INTO red") == null && CrossWireRule.Parse("ONKILL -> REWRITE ITEMS EVENT INTO ONNOPE") == null
                && CrossWireRule.Parse("WHILE -> REWRITE ITEMS IF INTO NONE") == null, "unknown parts, bad values and passive REWRITE do not parse");

            RuleVerbs.FireMeta(hero, foe, CrossWireRule.Parse("ONKILL -> REWRITE ITEMS STORE FROM bleed INTO burn", "t")!);
            int b0 = Stores.Get(foe, "bleed"), u0 = Stores.Get(foe, "burn");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(foe, "bleed") == b0 && Stores.Get(foe, "burn") > u0, "REWRITE STORE: the item's bleed line applies burn");

            RuleVerbs.FireMeta(hero, foe, CrossWireRule.Parse("ONKILL -> REWRITE ITEMS EVENT FROM ONFIGHTEND INTO ONROOMENTER", "t")!);
            int u1 = Stores.Get(foe, "burn");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(foe, "burn") == u1, "REWRITE EVENT: the line no longer hears its old event");
            HeroEventHub.Raise(hero, "ONROOMENTER");
            Ok(Stores.Get(foe, "burn") > u1, "and hears the new one");
            CrossWires.ResetFight(hero);
            int b2 = Stores.Get(foe, "bleed");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(foe, "bleed") > b2, "a new fight drops fight-long rewrites");

            var gated = Hero("Gated");
            HeroEventHub.SetTarget(gated, foe);
            CrossWires.ResetFight(gated);
            Wear(gated, "ONFIGHTEND IF HP<10 -> ADD focus 1; ONROOMENTER ONCE -> ADD fortify 1");
            RuleVerbs.FireMeta(gated, foe, CrossWireRule.Parse("ONKILL -> REWRITE ITEMS IF INTO NONE", "t")!);
            RuleVerbs.FireMeta(gated, foe, CrossWireRule.Parse("ONKILL -> REWRITE ITEMS GATE INTO NONE", "t")!);
            int f0 = Stores.Get(gated, "focus"), fo0 = Stores.Get(gated, "fortify");
            HeroEventHub.Raise(gated, "ONFIGHTEND");
            HeroEventHub.Raise(gated, "ONROOMENTER");
            HeroEventHub.Raise(gated, "ONROOMENTER");
            Ok(Stores.Get(gated, "focus") > f0, "REWRITE IF INTO NONE drops the line's conditions");
            Ok(Stores.Get(gated, "fortify") - fo0 >= 2, "REWRITE GATE INTO NONE drops ONCE");

            // FOE: the hero rewrites an enemy's written line; an enemy rewrites the hero's card.
            var brute = Foe("Brute", "ONTURN -> ADD harden 1");
            var scribe = Hero("Scribe2");
            HeroEventHub.SetTarget(scribe, brute);
            HeroEventHub.SetTarget(brute, scribe);
            RuleVerbs.FireMeta(scribe, brute, CrossWireRule.Parse("ONKILL -> REWRITE FOE ENEMY STORE FROM harden INTO fortify", "t")!);
            int bh = Stores.Get(brute, "harden"), bf = Stores.Get(brute, "fortify");
            EnemyRules.OnTurnStart(brute);
            Ok(Stores.Get(brute, "harden") == bh && Stores.Get(brute, "fortify") > bf, "REWRITE FOE ENEMY changes the enemy's own line");

            var card = Card("FOCUSER", "ONGAIN:harden -> ADD focus 1");
            var carder = Hero("Carder2");
            HeroEventHub.SetTarget(carder, brute);
            RuleVerbs.FireMeta(brute, carder, CrossWireRule.Parse("ONKILL -> REWRITE FOE CARDS STORE FROM focus INTO fortify", "t")!);
            int cf = Stores.Get(carder, "focus"), cfo = Stores.Get(carder, "fortify");
            using (ActionRules.BeginSwing(carder, card))
                Stores.Add(carder, "harden", 1);
            Ok(Stores.Get(carder, "focus") == cf && Stores.Get(carder, "fortify") > cfo, "an enemy's REWRITE FOE CARDS changes the hero's card line");
            CrossWires.ResetFight(carder);
        }

        private static void TestShuffle()
        {
            TestBase.SetCurrentTestName(nameof(TestShuffle));
            var hero = Hero("Shuffled");
            CrossWires.ResetFight(hero);
            Wear(hero, "ONFIGHTEND -> ADD focus 1; ONROOMENTER -> ADD fortify 1");
            Ok(CrossWireRule.Parse("ONKILL -> SHUFFLE ITEMS EVENT") != null && CrossWireRule.Parse("ONKILL -> SHUFFLE ITEMS VERB") == null,
                "SHUFFLE takes EVENT, STORE or AMOUNT");
            bool moved = false;
            for (int i = 0; i < 20 && !moved; i++)
            {
                CrossWires.ResetFight(hero);
                moved = Rewrites.Shuffle(hero, "ITEMS", "STORE", "fight");
            }
            Ok(moved, "SHUFFLE STORE deals the stores out again (two lines: a swap)");
            int f0 = Stores.Get(hero, "focus"), fo0 = Stores.Get(hero, "fortify");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(hero, "fortify") > fo0 && Stores.Get(hero, "focus") == f0, "after the swap the ONFIGHTEND line adds fortify");
            CrossWires.ResetFight(hero);
            Ok(!Rewrites.Any(hero), "a new fight drops the shuffle");
        }

        private static (Character Hero, Enemy Foe) Facing(string name, string rule = "")
        {
            var hero = Hero(name);
            var foe = Foe("Goblin");
            HeroEventHub.SetTarget(hero, foe);
            HeroEventHub.SetTarget(foe, hero);
            CrossWires.ResetFight(hero);
            HeroEventHub.ResetFight(hero);
            if (rule.Length > 0)
                Wear(hero, rule);
            return (hero, foe);
        }

        private static void TestCleanseAndSpendPaths()
        {
            TestBase.SetCurrentTestName(nameof(TestCleanseAndSpendPaths));
            var (hero, foe) = Facing("Cleanser", "ONFIGHTEND -> CLEANSE stun; ONCASH -> ADD focus 1");
            Stores.Add(hero, "stun", 2);
            int f0 = Stores.Get(hero, "focus");
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(Stores.Get(hero, "stun") == 0 && !hero.IsStunned, "CLEANSE stun takes the stun off you");
            Ok(Stores.Get(hero, "focus") == f0, "CLEANSE does not raise ONCASH");
            foreach (string status in new[] { "weaken", "slow", "acid", "mark" })
            {
                Stores.Add(foe, status, 3);
                int spent = Stores.Spend(foe, status, 99);
                Ok(spent > 0 && Stores.Get(foe, status) == 0, $"{status} can be spent now (spent {spent})");
            }
            var (h2, f2) = Facing("Washer", "ONFIGHTEND -> CLEANSE all");
            Stores.Add(h2, "bleed", 2);
            Stores.Add(h2, "weaken", 2);
            HeroEventHub.Raise(h2, "ONFIGHTEND");
            Ok(Stores.Get(h2, "bleed") == 0 && Stores.Get(h2, "weaken") == 0, "CLEANSE all clears every status on you");
            Ok(CrossWireRule.Parse("ONKILL -> CLEANSE harden") == null, "CLEANSE takes statuses only");
        }

        private static void TestTurnSpans()
        {
            TestBase.SetCurrentTestName(nameof(TestTurnSpans));
            var (hero, foe) = Facing("Brief", "ONFIGHTEND -> GRANT STR 3 FOR turns 2");
            int s0 = (int)hero.GetEffectiveStrength();
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok((int)hero.GetEffectiveStrength() - s0 == 3, "GRANT STR 3 FOR turns 2 lands now");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok((int)hero.GetEffectiveStrength() - s0 == 3, "and holds after one turn");
            HeroEventHub.OnHeroTurnStart(hero);
            Ok((int)hero.GetEffectiveStrength() == s0, "and is taken back at the start of the second turn");

            var muted = Hero("Hushed");
            Wear(muted, "WHILE -> DAMAGE 10");
            var harpy = Foe("Harpy", "ONTURN ONCE -> MUTE ITEMS FOR turns 1");
            HeroEventHub.SetTarget(muted, harpy);
            HeroEventHub.SetTarget(harpy, muted);
            EnemyRules.OnTurnStart(harpy);
            Ok(CrossWires.Passive(muted, "DAMAGE") == 0, "an enemy's MUTE ITEMS FOR turns 1 silences gear");
            EnemyRules.OnTurnStart(harpy);
            Ok(Math.Abs(CrossWires.Passive(muted, "DAMAGE") - 10) < 1e-9, "and lifts at the enemy's next turn");

            var (warded, f3) = Facing("Steady", "ONFIGHTEND -> IMMUNE stun FOR turns 1");
            HeroEventHub.Raise(warded, "ONFIGHTEND");
            Ok(StatusGuard.Blocks(f3, warded, "stun"), "IMMUNE stun FOR turns 1 blocks a stun");
            HeroEventHub.OnHeroTurnStart(warded);
            Ok(!StatusGuard.Blocks(f3, warded, "stun"), "and wears off after a turn");
            Ok(CrossWireRule.Parse("ONKILL -> IMMUNE stun") == null && CrossWireRule.Parse("ONKILL -> GRANT MAXHP 5 FOR turns 2") == null,
                "a triggered IMMUNE needs FOR turns n; MAXHP has no turn span");
            CrossWires.ResetFight(warded);
        }

        private static void TestTargetKeysAndTallies()
        {
            TestBase.SetCurrentTestName(nameof(TestTargetKeysAndTallies));
            var (hero, foe) = Facing("Reader");
            Stores.Add(foe, "bleed", 2);
            Stores.Add(foe, "burn", 1);
            bool Holds(string line) => CrossWires.ConditionsHold(hero, foe, CrossWireRule.Parse(line, "t")!);
            Ok(Holds("ONCONNECT IF TARGET DISTINCT=2 -> ADD focus 1"), "TARGET DISTINCT counts the target's statuses");
            Ok(Holds("ONCONNECT IF TARGET UNITS>=3 -> ADD focus 1"), "TARGET UNITS sums them");
            foe.CurrentHealth = foe.GetEffectiveMaxHealth() / 4;
            var per = CrossWireRule.Parse("WHILE -> DAMAGE 1% PER TARGET MISSINGHP 10", "t")!;
            Ok(Math.Abs(CrossWires.PerValue(hero, foe, per.Per!) - 7) < 1e-9, $"PER TARGET MISSINGHP reads the target's missing HP % ({CrossWires.PerValue(hero, foe, per.Per!)})");
            Ok(!Holds("ONCONNECT IF TARGET MUTED -> ADD focus 1"), "TARGET MUTED reads 0 on an unmuted foe");
            Mutes.Add(foe, "ENEMY", "fight");
            Ok(Holds("ONCONNECT IF TARGET MUTED -> ADD focus 1"), "and holds once something mutes it");
            CrossWires.ResetFight(foe);

            HitEvents.Landed(hero, foe, 0, 10);
            HitEvents.Landed(hero, foe, 1, 15);
            Ok(Holds("ONCONNECT IF HITS=2 AND DEALTSUM=25 -> ADD focus 1"), "HITS and DEALTSUM count this fight's hits");
            Ok(CrossWires.ConditionsHold(foe, hero, CrossWireRule.Parse("ONCONNECT IF HITSTAKEN=2 AND TAKENSUM=25 -> ADD focus 1", "t")!),
                "HITSTAKEN and TAKENSUM count the hits taken");
            CrossWires.ResetFight(hero);
            Ok(!Holds("ONCONNECT IF HITS>=1 -> ADD focus 1"), "a new fight resets the tallies");
            var victim = Foe("Victim");
            HeroEventHub.SetTarget(victim, hero);
            victim.TakeDamage(victim.GetEffectiveMaxHealth() + 15);
            Ok(Holds("ONCONNECT IF KILLS>=1 -> ADD focus 1"), "KILLS counts the foe that fell");
            Ok(Holds("ONCONNECT IF OVERKILL=15 -> ADD focus 1"), $"OVERKILL reads the damage past the kill ({Tallies.LastOverkill})");
            hero.CurrentHealth = hero.GetEffectiveMaxHealth() - 5;
            hero.Heal(20);
            Ok(Holds("ONCONNECT IF OVERHEAL=15 -> ADD focus 1"), $"OVERHEAL reads the heal past max HP ({Tallies.LastOverheal})");
            CrossWires.ClearDungeonRuleState(hero);
        }

        private static void TestDamagePayThen()
        {
            TestBase.SetCurrentTestName(nameof(TestDamagePayThen));
            var (hero, foe) = Facing("Striker", "ONFIGHTEND -> DAMAGE 25");
            int hp0 = foe.CurrentHealth;
            HeroEventHub.Raise(hero, "ONFIGHTEND");
            Ok(hp0 - foe.CurrentHealth == 25, $"DAMAGE 25 deals 25 ({hp0} -> {foe.CurrentHealth})");
            Ok(CrossWireRule.Parse("ONKILL -> DAMAGE 10 ALL")?.TargetMode == "all", "DAMAGE takes a target word");
            Ok(CrossWireRule.Parse("WHILE -> DAMAGE 5%")?.IsPassive == true, "WHILE -> DAMAGE stays the passive bonus");

            var (payer, f2) = Facing("Payer", "ONFIGHTEND -> PAY 10 THEN ADD harden 2");
            payer.CurrentHealth = payer.GetEffectiveMaxHealth();
            int p0 = payer.CurrentHealth, h0 = Stores.Get(payer, "harden");
            HeroEventHub.Raise(payer, "ONFIGHTEND");
            Ok(p0 - payer.CurrentHealth == 10 && Stores.Get(payer, "harden") - h0 == 2, "PAY 10 THEN ADD harden 2: pays, then gains");
            payer.CurrentHealth = 1;
            int h1 = Stores.Get(payer, "harden");
            HeroEventHub.Raise(payer, "ONFIGHTEND");
            Ok(payer.CurrentHealth == 1 && Stores.Get(payer, "harden") == h1, "at 1 HP the cost cannot be paid, so THEN does not land");

            var (saver, f3) = Facing("Saver", "ONFIGHTEND IF focus>=2 -> SPEND focus 2 THEN ADD fortify 1");
            Stores.Add(saver, "focus", 2);
            int fo0 = Stores.Get(saver, "fortify");
            HeroEventHub.Raise(saver, "ONFIGHTEND");
            Ok(Stores.Get(saver, "focus") == 0 && Stores.Get(saver, "fortify") - fo0 == 1, "SPEND ... THEN: the spend pays for the effect");
            Ok(CrossWireRule.Parse("ONKILL -> PAY 5 THEN") == null && CrossWireRule.Parse("ONKILL -> THEN ADD focus 1") == null,
                "a THEN with nothing on one side does not parse");
            Ok(CrossWireRule.Parse("ONKILL -> CASH FULLEST 50 PER RAGE") == null, "CASH no longer reads a stray word as its store");
        }

        private static void TestOnDeath()
        {
            TestBase.SetCurrentTestName(nameof(TestOnDeath));
            var hero = Hero("Bystander");
            hero.CurrentHealth = hero.GetEffectiveMaxHealth();
            var bomber = Foe("Bomber", "ONDEATH -> DAMAGE 30; ONDEATH -> HEAL 50");
            HeroEventHub.SetTarget(bomber, hero);
            HeroEventHub.SetTarget(hero, bomber);
            int hp0 = hero.CurrentHealth;
            bomber.TakeDamage(bomber.GetEffectiveMaxHealth() * 3);
            Ok(hp0 - hero.CurrentHealth == 30, "an enemy's ONDEATH line resolves when it dies");
            Ok(!bomber.IsAlive, "and a heal there does not keep it alive");
            Ok(!RuleCapabilities.EventReachable(RuleOwnerKind.Action, "ONDEATH"), "cards do not hear ONDEATH");
        }

        private static void TestMaterialTriggers()
        {
            TestBase.SetCurrentTestName(nameof(TestMaterialTriggers));
            try
            {
                Ok(MaterialTrigger.EventOf("Bone") == "ONTAKEHIT" && MaterialTrigger.EventOf("Glass") == "ONCRITICAL"
                    && MaterialTrigger.EventOf("Willow") == "ONCOMBO", $"materials name their trigger (Bone {MaterialTrigger.EventOf("Bone")})");
                var line = CrossWireRule.Parse("ONMATERIAL -> ADD harden 1", "t")!;
                Ok(MaterialTrigger.Bind(line, "Bone").When == "ONTAKEHIT" && MaterialTrigger.Bind(line, null).When == "ONCONNECT",
                    "ONMATERIAL binds to the material's event (ONCONNECT with no material)");

                var hero = Hero("Boneclad");
                hero.Equipment.Head = new HeadItem("Bone Cap", 1, 1) { Material = "Bone" };
                Wear(hero, "ONMATERIAL -> ADD harden 1");
                var entry = RuleBook.For(hero).FirstOrDefault(e => e.Rule.Verb == "ADD" && e.Rule.Store == "harden");
                Ok(entry?.Rule.When == "ONTAKEHIT", $"a Bone piece's ONMATERIAL line fires on taking a hit ({entry?.Rule.When})");
                var foe = Foe("Goblin");
                HeroEventHub.SetTarget(hero, foe);
                int h0 = Stores.Get(hero, "harden");
                MaterialSetController.DispatchCombatEvent(hero, new CombatEvent(CombatEventType.ActionHit, foe) { Target = hero, Damage = 5 }, takeHitOnly: true);
                Ok(Stores.Get(hero, "harden") > h0, "and it fires when a foe's hit lands");

                Ok(!RuleBook.For(hero).Any(e => e.Owner.Kind == RuleOwnerKind.Set), "with currencies off, sets add no earn rules");
                Ok(Stores.Add(hero, "RAGE", 3) == 0 || Stores.Get(hero, "RAGE") == 0, "and nothing mints a currency");
                Stores.Add(hero, "fortify", 4);
                bool Holds(string l) => CrossWires.ConditionsHold(hero, foe, CrossWireRule.Parse(l, "t")!);
                Ok(Holds("ONCONNECT IF FULLEST>=4 -> ADD focus 1"), "FULLEST reads your fullest resource instead");

                var counter = Hero("Counter");
                Wear(counter, "ONFIGHTEND IF COUNT:ONFIGHTEND>=2 -> ADD focus 1");
                HeroEventHub.SetTarget(counter, Foe("Goblin"));
                CrossWires.ResetFight(counter);
                int f0 = Stores.Get(counter, "focus");
                HeroEventHub.Raise(counter, "ONFIGHTEND");
                Ok(Stores.Get(counter, "focus") == f0, "COUNT:ONFIGHTEND is 1 on the first firing");
                HeroEventHub.Raise(counter, "ONFIGHTEND");
                Ok(Stores.Get(counter, "focus") > f0, "and 2 on the second");
                // A card that reads a count gets its events counted even when no gear or skill reads one.
                var plain = Hero("Plain Counter", Card("RETALIATE", "-> SWING DAMAGE 2% PER COUNT:ONCRITICALMISS"));
                var pfoe = Foe("Goblin");
                HeroEventHub.SetTarget(plain, pfoe);
                CrossWires.ResetFight(plain);
                MaterialSetController.DispatchCombatEvent(plain, new CombatEvent(CombatEventType.ActionMiss, plain) { Target = pfoe, IsCriticalMiss = true, Action = Card("JAB") });
                Ok(Tallies.Get(plain, "COUNT:ONCRITICALMISS") >= 1, $"a card's COUNT key is tallied without gear reading it ({Tallies.Get(plain, "COUNT:ONCRITICALMISS")})");
                Ok(CrossWireRule.Parse("ONKILL IF COUNT:ON_TAKE_HIT>=3 -> ADD focus 1")?.Conditions[0].Key == "COUNT:ONTAKEHIT",
                    "COUNT:event names its event canonically");
                // 2026-12-03: the parser registers nothing; rule books and card rules register the events they COUNT.
                bool dodgeCounted = CrossWireRule.CountedEvents.ContainsKey("ONDODGE");
                try
                {
                    CrossWireRule.CountedEvents.TryRemove("ONDODGE", out _);
                    Ok(CrossWireRule.Parse("ONKILL IF COUNT:ONDODGE>=1 -> ADD focus 1", "t") != null
                        && !CrossWireRule.CountedEvents.ContainsKey("ONDODGE"), "parsing a COUNT key registers nothing");
                    ActionRules.ParseWritten("-> SWING DAMAGE 2% PER COUNT:ONDODGE", "count-registration " + Guid.NewGuid());
                    Ok(CrossWireRule.CountedEvents.ContainsKey("ONDODGE"), "a card's written rules register the events they COUNT");
                    CrossWireRule.CountedEvents.TryRemove("ONDODGE", out _);
                    var wearer = Hero("Count Wearer");
                    Wear(wearer, "ONKILL -> ADD focus 1 THEN ADD harden 1 PER COUNT:ONDODGE");
                    Ok(RuleBook.For(wearer).Any(e => e.Rule.Then != null) && CrossWireRule.CountedEvents.ContainsKey("ONDODGE"),
                        "a rule book build registers the events its rules COUNT (THEN included)");
                }
                finally
                {
                    if (dodgeCounted)
                        CrossWireRule.CountedEvents.TryAdd("ONDODGE", 0);
                    else
                        CrossWireRule.CountedEvents.TryRemove("ONDODGE", out _);
                }

                var listen = new Modification { Name = "Listening", Effect = ListenerAffix.EffectName, TriggerWhen = "ONMISS", RolledValue = 1 };
                var glassHelm = new HeadItem("Glass Helm", 1, 1) { Material = "Glass" };
                var lr = AffixTemplates.Rules(glassHelm, listen).ToList();
                Ok(lr.Count == 1 && lr[0].Verb == "COUNTAS" && lr[0].Store == "ONCRITICAL", "LISTEN makes its event count as the material's trigger");
                var tune = new Modification { Name = "Attuned", Effect = AffixTemplates.Tune, RolledValue = 2 };
                var tr = AffixTemplates.Rules(glassHelm, tune).ToList();
                Ok(tr.Count == 1 && tr[0].Verb == "AMPLIFY" && tr[0].Store == "HEAD", "TUNE makes the piece's own lines stronger");
                Ok(!RuleCapabilities.EventReachable(RuleOwnerKind.Action, "ONMATERIAL") && RuleCapabilities.EventReachable(RuleOwnerKind.Item, "ONMATERIAL"),
                    "ONMATERIAL is for worn pieces and skill nodes");
            }
            finally
            {
            }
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
