using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;
using RPGGame.Data;
using RPGGame.Tests;
using RPGGame.UI.Avalonia.Managers;

namespace RPGGame.Tests.Unit.UI
{
    /// <summary>
    /// Action-card lines for standing skill-rule bonuses (shipped skill trees).
    /// </summary>
    public static class ActionCardExternalBonusCollectorTests
    {
        public static void RunAllTests()
        {
            // Rules under test use fixed numbers; keep the active balance patch out of them.
            using var codeDefaults = RPGGame.Tests.TestConfigScope.CodeDefaults();
            Console.WriteLine("=== ActionCardExternalBonusCollector Tests ===\n");
            int run = 0, passed = 0, failed = 0;

            EnsureTreesLoaded();
            MaterialBuildsLoader.Reload();

            TestUnaffectedActionHasNoLines(ref run, ref passed, ref failed);
            TestSkillDamageLineOnAffectedAction(ref run, ref passed, ref failed);

            TestBase.PrintSummary("ActionCardExternalBonusCollector Tests", run, passed, failed);
        }

        private static void EnsureTreesLoaded()
        {
            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            if (trees != null)
                GameConfiguration.Instance.SkillTrees = trees;
        }

        private static Character MakeBareHero(string name)
        {
            var character = TestDataBuilders.Character().WithName(name).WithStats(10, 10, 10, 10).Build();
            return character;
        }

        private static void AddCombo(Character character, Action action)
        {
            character.AddAction(action, 1.0);
            character.Actions.AddToCombo(action);
        }

        private static void TestUnaffectedActionHasNoLines(ref int run, ref int passed, ref int failed)
        {
            TestBase.SetCurrentTestName(nameof(TestUnaffectedActionHasNoLines));
            var hero = MakeBareHero("Plain");
            var swing = TestDataBuilders.CreateMockAction("Test Swing");
            swing.IsComboAction = true;
            AddCombo(hero, swing);

            var lines = ActionCardExternalBonusCollector.BuildLines(hero, swing, 0);
            TestBase.AssertEqual(0, lines.Count, "no class/material/gear bonus → no card lines",
                ref run, ref passed, ref failed);
        }

        /// <summary>
        /// A learned WHILE DAMAGE skill (shipped Warrior node Guarded Strikes, w-guarded:
        /// "WHILE IF fortify>=1 -> DAMAGE 5%", 3 ranks) shows as a dmg line on the card, in the panel
        /// damage % and in the tooltip Stats.
        /// </summary>
        private static void TestSkillDamageLineOnAffectedAction(ref int run, ref int passed, ref int failed)
        {
            TestBase.SetCurrentTestName(nameof(TestSkillDamageLineOnAffectedAction));
            var node = GameConfiguration.Instance.SkillTrees.GetNode("w-guarded");
            TestBase.AssertTrue(node != null, "shipped Warrior tree has Guarded Strikes (w-guarded)",
                ref run, ref passed, ref failed);
            if (node == null)
                return;

            var hero = MakeBareHero("GuardHero");
            hero.Progression.WarriorPoints = 50;
            hero.Progression.EnsureSkillTreeRootsGranted();
            hero.Progression.LearnedSkillRanks["w-guarded"] = 3;
            Stores.Add(hero, "fortify", 1);

            var weapon = TestDataBuilders.Weapon()
                .WithName("GuardBlade")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            hero.Equipment.Weapon = weapon;

            var swing = TestDataBuilders.CreateMockAction("Test Swing");
            swing.IsComboAction = true;
            swing.DamageMultiplier = 1.0;
            AddCombo(hero, swing);

            // 5% per rank x the node's power (SkillTrees.json).
            string nodeName = node.Name ?? "Guarded Strikes";
            double pct = 5.0 * 3 * node.Power;
            var lines = ActionCardExternalBonusCollector.BuildLines(hero, swing, 0);
            TestBase.AssertTrue(lines.Any(l =>
                    l.Text.IndexOf(nodeName, StringComparison.OrdinalIgnoreCase) >= 0
                    && l.Text.IndexOf("dmg", StringComparison.OrdinalIgnoreCase) >= 0),
                $"{nodeName} dmg line on affected action card",
                ref run, ref passed, ref failed);

            var panels = CombatActionStripBuilder.BuildPanelData(hero);
            TestBase.AssertTrue(panels.Count >= 1 && Math.Abs(panels[0].DamageModified - (100.0 + pct)) < 0.01,
                $"panel damage % includes {nodeName} (+{pct}%)",
                ref run, ref passed, ref failed);

            var tooltip = CombatActionStripBuilder.BuildActionTooltipLines(hero, 0, 80, 20);
            TestBase.AssertTrue(tooltip.Any(l =>
                    l.IndexOf(nodeName, StringComparison.OrdinalIgnoreCase) >= 0),
                $"action tooltip Stats include {nodeName}",
                ref run, ref passed, ref failed);

            Stores.SpendAll(hero, "fortify");
            var linesOff = ActionCardExternalBonusCollector.BuildLines(hero, swing, 0);
            TestBase.AssertTrue(!linesOff.Any(l => l.Text.IndexOf(nodeName, StringComparison.OrdinalIgnoreCase) >= 0),
                $"no {nodeName} line once Fortify is gone (its IF fails)",
                ref run, ref passed, ref failed);
        }

    }
}
