using System;
using System.Collections.Generic;
using RPGGame.Combat.Rules;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// A card line that starts with GRANT and carries a THEN lands the THEN once (2026-12-03: it landed twice, once through
    /// the owned pipeline and once as a card line).
    /// </summary>
    public static class CardGrantThenTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Card Grant THEN Tests ===\n");
            _run = _passed = _failed = 0;
            TestGrantThenLandsOnce();
            TestBase.PrintSummary("Card Grant THEN Tests", _run, _passed, _failed);
        }

        private static void TestGrantThenLandsOnce()
        {
            TestBase.SetCurrentTestName(nameof(TestGrantThenLandsOnce));
            var hero = new Character("Granter", 10);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            var card = new Action { Name = "GRANT THEN TEST", Type = ActionType.Attack, Rules = "-> GRANT DAMAGE 10% FOR rolls 1 THEN ADD loaded 1" };
            var evt = new RPGGame.Combat.Events.CombatEvent(RPGGame.Combat.Events.CombatEventType.ActionHit, hero) { Target = foe, Action = card };
            int before = Stores.Get(hero, "loaded");
            ActionRules.Dispatch(card, evt, hero, foe, new List<string>());
            TestBase.AssertEqual(before + 1, Stores.Get(hero, "loaded"), "a GRANT line's THEN lands once", ref _run, ref _passed, ref _failed);
        }
    }
}
