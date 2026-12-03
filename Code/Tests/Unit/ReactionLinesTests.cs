using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RPGGame;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>Item reaction lines (card redesign §7c): PLAY card, RETRIGGER tag:x, and items firing cards.</summary>
    public static class ReactionLinesTests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "redesign-2026-11-27";

        public static void RunAllTests()
        {
            Console.WriteLine("=== Reaction Lines Tests ===\n");
            _run = _passed = _failed = 0;
            RetriggerScheduler.ResetForBattle();

            TestParse();
            TestSetReactionLinesParse();
            TestRetriggerByTag();
            TestPlayOffStrip();
            TestItemFiresCardOnHub();
            TestItemAnswersSetupHit();

            RetriggerScheduler.ResetForBattle();
            TestBase.PrintSummary("Reaction Lines Tests", _run, _passed, _failed);
        }

        private static void TestParse()
        {
            TestBase.SetCurrentTestName(nameof(TestParse));
            var play = CrossWireRule.Parse("ONSTOREFULL -> PLAY FAN OF KNIVES", "t");
            TestBase.AssertTrue(play != null && play.Verb == "RETRIGGER" && play.Store == "retrigger_play:FAN OF KNIVES",
                $"PLAY takes a card name with spaces ({play?.Store})", ref _run, ref _passed, ref _failed);
            var tag = CrossWireRule.Parse("ONCONNECT CHANCE 30% IF TAG setup -> RETRIGGER tag:payoff", "t");
            TestBase.AssertTrue(tag != null && tag.Store == "retrigger_tag:payoff" && Math.Abs(tag.Chance - 0.3) < 1e-9
                && tag.Conditions.Any(c => c.Subject == "tag" && c.Key == "setup"), "RETRIGGER tag:payoff with CHANCE and IF TAG", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("ONKILL -> PLAY", "t") == null, "PLAY needs a card", ref _run, ref _passed, ref _failed);
            string text = play == null ? "" : RuleDescriber.Describe(play);
            TestBase.AssertTrue(text.Contains("plays FAN OF KNIVES"), $"describes as playing the card ('{text}')", ref _run, ref _passed, ref _failed);
        }

        private static void TestSetReactionLinesParse()
        {
            TestBase.SetCurrentTestName(nameof(TestSetReactionLinesParse));
            string path = GameConstants.GetGameDataFilePath(Path.Combine(CardSet.Folder, SetId, "Modifications.json"));
            TestBase.AssertTrue(File.Exists(path), "set reaction templates present", ref _run, ref _passed, ref _failed);
            if (!File.Exists(path))
                return;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            int n = 0;
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                string name = row.GetProperty("Name").GetString() ?? "";
                string rule = (row.GetProperty("crossWire").GetString() ?? "").Replace("{n}", "20");
                TestBase.AssertTrue(CrossWireRule.Parse(rule, name) != null, $"{name}: '{rule}' parses", ref _run, ref _passed, ref _failed);
                n++;
            }
            TestBase.AssertTrue(n >= 10, $"set has its reaction lines ({n})", ref _run, ref _passed, ref _failed);
        }

        private static Action Card(string name, params string[] tags) =>
            new() { Name = name, Type = ActionType.Attack, IsComboAction = true, Tags = tags.ToList() };

        private static Character HeroWithStrip(string name, params Action[] strip)
        {
            var hero = new Character(name, 10);
            foreach (var a in strip)
                hero.Actions.AddToCombo(a, maxComboLength: null);
            return hero;
        }

        private static void TestRetriggerByTag()
        {
            TestBase.SetCurrentTestName(nameof(TestRetriggerByTag));
            var setup = Card("REACT SETUP", "setup");
            var payoff = Card("REACT PAYOFF", "payoff");
            var hero = HeroWithStrip("Tagger", setup, payoff);
            var log = new List<string>();
            bool scheduled = RetriggerScheduler.TrySchedule("retrigger_tag", "payoff", "1", setup, hero, log);
            bool got = RetriggerScheduler.TryConsume(hero, out var forced, out var kind, out int slot);
            TestBase.AssertTrue(scheduled && got && forced?.Name == "REACT PAYOFF" && kind == RetriggerScheduler.RetriggerKind.Tag,
                $"tag:payoff plays the payoff card ({forced?.Name}, slot {slot})", ref _run, ref _passed, ref _failed);
            RetriggerScheduler.TrySchedule("retrigger_tag", "notatag", "1", setup, hero, log);
            TestBase.AssertTrue(!RetriggerScheduler.TryConsume(hero, out _), "no card with the tag: nothing plays", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(!RetriggerScheduler.TryConsume(hero, out _), "and the replay is spent", ref _run, ref _passed, ref _failed);
        }

        private static string AnyLoadedCard(string notName) =>
            ActionLoader.GetAllActions().FirstOrDefault(a => !string.IsNullOrEmpty(a.Name) && a.Name != notName)?.Name ?? "";

        private static void TestPlayOffStrip()
        {
            TestBase.SetCurrentTestName(nameof(TestPlayOffStrip));
            var only = Card("REACT ONLY", "setup");
            var hero = HeroWithStrip("Player", only);
            var log = new List<string>();
            string card = AnyLoadedCard("REACT ONLY");
            TestBase.AssertTrue(card.Length > 0, "a loaded card to play", ref _run, ref _passed, ref _failed);
            bool scheduled = RetriggerScheduler.TrySchedule("retrigger_play", card, "1", only, hero, log);
            bool got = RetriggerScheduler.TryConsume(hero, out var forced);
            TestBase.AssertTrue(scheduled && got && string.Equals(forced?.Name, card, StringComparison.OrdinalIgnoreCase),
                $"PLAY swings a card that is not on the strip ({card})", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(!RetriggerScheduler.TrySchedule("retrigger_play", "NO SUCH CARD", "1", only, hero, log),
                "an unknown card does not schedule", ref _run, ref _passed, ref _failed);
        }

        private static Modification RuleMod(string name, string rule) =>
            new() { Name = name, Effect = CrossWires.RuleEffect, CrossWire = rule, RolledValue = 1, PrefixCategory = "ADJECTIVE" };

        private static void TestItemFiresCardOnHub()
        {
            TestBase.SetCurrentTestName(nameof(TestItemFiresCardOnHub));
            var hero = HeroWithStrip("Brimmer", Card("REACT ONLY 2", "setup"));
            string card = AnyLoadedCard("REACT ONLY 2");
            hero.Equipment.Head = new HeadItem("Cap", 1, 1);
            hero.Equipment.Head.Modifications.Add(RuleMod("Brimming", $"ONSTOREFULL -> PLAY {card}"));
            RuleBook.Invalidate(hero);
            RuleEngine.DispatchHub(hero, "ONSTOREFULL", "harden", 0);
            bool got = RetriggerScheduler.TryConsume(hero, out var forced);
            TestBase.AssertTrue(got && string.Equals(forced?.Name, card, StringComparison.OrdinalIgnoreCase),
                $"an item line on ONSTOREFULL plays {card}", ref _run, ref _passed, ref _failed);
        }

        private static void TestItemAnswersSetupHit()
        {
            TestBase.SetCurrentTestName(nameof(TestItemAnswersSetupHit));
            var setup = Card("REACT SETUP 2", "setup");
            var payoff = Card("REACT PAYOFF 2", "payoff");
            var hero = HeroWithStrip("Answerer", setup, payoff);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            hero.Equipment.Head = new HeadItem("Cap", 1, 1);
            hero.Equipment.Head.Modifications.Add(RuleMod("Answering", "ONCONNECT IF TAG setup -> RETRIGGER tag:payoff"));
            RuleBook.Invalidate(hero);

            var onPayoff = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = payoff };
            RuleEngine.DispatchCombat(hero, w => w == "ONCONNECT", false, onPayoff);
            TestBase.AssertTrue(!RetriggerScheduler.TryConsume(hero, out _), "a payoff hit does not answer itself", ref _run, ref _passed, ref _failed);

            var onSetup = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = setup };
            RuleEngine.DispatchCombat(hero, w => w == "ONCONNECT", false, onSetup);
            bool got = RetriggerScheduler.TryConsume(hero, out var forced);
            TestBase.AssertTrue(got && forced?.Name == "REACT PAYOFF 2", $"a setup hit makes the item play the payoff ({forced?.Name})", ref _run, ref _passed, ref _failed);
        }
    }
}
