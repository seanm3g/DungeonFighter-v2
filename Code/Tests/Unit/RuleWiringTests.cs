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

        private static void Connect(Character hero, Actor foe, Action card) =>
            CrossWires.OnCombatEvent(hero, w => w == "ONCONNECT", false,
                new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = card });

        private static void TestRankFromEvent()
        {
            TestBase.SetCurrentTestName(nameof(TestRankFromEvent));
            var hero = Hero("Ranker");
            hero.Progression.LearnedSkillRanks["b-stun"] = 1;
            CrossWires.ResetFight(hero);
            Ok(CrossWireRule.Parse("ONKILL -> RANK b-stun 2 FOR dungeon", "t") is { Verb: "RANK", Scope: "dungeon", IsPassive: false }, "RANK from an event parses");
            int r0 = CrossWires.EffectiveSkillRank(hero, "b-stun");
            CrossWires.AddTempRank(hero, "b-stun", 2, "fight");
            Ok(CrossWires.EffectiveSkillRank(hero, "b-stun") == r0 + 2, "a fight rank adds to the node");
            CrossWires.ResetFight(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "b-stun") == r0, "and ends with the fight");
            CrossWires.AddTempRank(hero, "b-stun", 1, "dungeon");
            CrossWires.ResetFight(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "b-stun") == r0 + 1, "a dungeon rank survives the fight");
            CrossWires.ClearDungeonRuleState(hero);
            Ok(CrossWires.EffectiveSkillRank(hero, "b-stun") == r0, "and ends with the dungeon");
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
            Ok(!RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "GRANT", passive: false) && RuleCapabilities.VerbAllowed(RuleOwnerKind.Enemy, "APPLY", passive: false),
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
