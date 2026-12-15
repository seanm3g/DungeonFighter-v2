using System;
using System.Collections.Generic;
using RPGGame.Tests;
using RPGGame.UI.Avalonia.Renderers;

namespace RPGGame.Tests.Unit.UI
{
    /// <summary>Text and row layout of <see cref="ActionCardFace"/> (no canvas).</summary>
    public static class ActionCardFaceTests
    {
        public static void RunAllTests()
        {
            Console.WriteLine("=== ActionCardFace Tests ===\n");
            int run = 0, passed = 0, failed = 0;

            var card = Card("barbarian", "mace", "setup");
            TestBase.AssertEqual("BARBARIAN", ActionCardFace.Header(null, card), "unranked action shows its class only", ref run, ref passed, ref failed);
            TestBase.AssertEqual("BARBARIAN+ROGUE", ActionCardFace.ClassLabel(null, Card("rogue", "barbarian")), "hybrid names both classes", ref run, ref passed, ref failed);
            TestBase.AssertEqual("ANY CLASS", ActionCardFace.ClassLabel(null, Card("setup")), "no class tag", ref run, ref passed, ref failed);
            TestBase.AssertEqual("setup", ActionCardFace.TagsText(card), "class and weapon tags are left to the header", ref run, ref passed, ref failed);

            card.DamageMultiplier = 0.6;
            card.Length = 0.8;
            card.BlockPercent = 1.0;
            TestBase.AssertEqual("60%", ActionCardFace.DamageText(card), "base damage", ref run, ref passed, ref failed);
            TestBase.AssertEqual("0.80", ActionCardFace.SpeedText(card), "base speed", ref run, ref passed, ref failed);
            TestBase.AssertEqual("100", ActionCardFace.BlockText(card), "base block", ref run, ref passed, ref failed);

            // Every size the game draws: the rows fill the card exactly and none goes negative.
            bool fits = true;
            for (int h = 3; h <= 20; h++)
                for (int lines = 0; lines <= 6; lines++)
                    foreach (bool art in new[] { false, true })
                    {
                        var r = ActionCardFace.Plan(h, lines, art);
                        int used = Math.Max(r.Header, r.Art) + r.Title + r.Body + r.Stats;
                        fits &= used == h - 2 && r.Body >= 0 && r.Stats >= 0 && (r.Art == 0 || r.Art >= 3);
                    }
            TestBase.AssertTrue(fits, "rows fill the card at every height", ref run, ref passed, ref failed);
            TestBase.AssertTrue(ActionCardFace.Plan(14, 3, true) is { Art: >= 4, Stats: 2 }, "a fight card keeps art and full stat boxes", ref run, ref passed, ref failed);

            TestBase.PrintSummary("ActionCardFace Tests", run, passed, failed);
        }

        private static Action Card(params string[] tags) => new() { Name = "CARD FACE FIXTURE", Tags = new List<string>(tags) };
    }
}
