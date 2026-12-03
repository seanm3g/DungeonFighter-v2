using System;
using System.Linq;
using RPGGame;
using RPGGame.Tests;
using RPGGame.UI;
using RPGGame.UI.ColorSystem;

namespace RPGGame.Tests.Unit.UI
{
    public static class StatTooltipFormatterTests
    {
        public static void RunAllTests()
        {
            // Rules under test use fixed numbers; keep the active balance patch out of them.
            using var codeDefaults = RPGGame.Tests.TestConfigScope.CodeDefaults();
            Console.WriteLine("=== StatTooltipFormatter Tests ===\n");
            int run = 0, passed = 0, failed = 0;

            TestBase.AssertTrue(StatTooltipFormatter.TryBuild(null, "stat:str", 12) == null,
                "null character -> null",
                ref run, ref passed, ref failed);

            var c = new Character("T", 1);
            var str = StatTooltipFormatter.TryBuild(c, "stat:str", 20)!;
            string strFlat = string.Join("\n", str.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(strFlat.Contains("Strength (STR)", StringComparison.Ordinal),
                "STR title",
                ref run, ref passed, ref failed);
            int expectedStr = c.GetEffectiveStrength();
            TestBase.AssertTrue(strFlat.Contains("Effective:", StringComparison.Ordinal)
                    && strFlat.Contains(expectedStr.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal),
                "STR effective highlight",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(strFlat.Contains("Character", StringComparison.Ordinal) && strFlat.Contains("Base", StringComparison.Ordinal),
                "STR character section",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(strFlat.Contains("Sum:", StringComparison.Ordinal),
                "STR sum line",
                ref run, ref passed, ref failed);

            var dmg = StatTooltipFormatter.TryBuild(c, "stat:damage", 32)!;
            string dmgFlat = string.Join("\n", dmg.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(dmgFlat.Contains("Base attack total", StringComparison.Ordinal),
                "damage base attack total label",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(dmgFlat.Contains("Attributes (STR + primary)", StringComparison.Ordinal)
                    && dmgFlat.Contains("Damage scale", StringComparison.Ordinal),
                "damage attributes section includes scale",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(dmgFlat.Contains("Equation:", StringComparison.Ordinal),
                "damage equation line",
                ref run, ref passed, ref failed);

            // Keep STR as primary (tie-break prefers STR when equal; raise STR above others).
            c.Stats.Strength = 12;
            c.Stats.Agility = 8;
            c.Stats.Technique = 8;
            c.Stats.Intelligence = 8;
            c.EquipItem(new WeaponItem("Log", 1, 6), "weapon");
            var dmgBarb = StatTooltipFormatter.TryBuild(c, "stat:damage", 32)!;
            string dmgBarbFlat = string.Join("\n", dmgBarb.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(dmgBarbFlat.Contains("Strength (always)", StringComparison.Ordinal)
                    && dmgBarbFlat.Contains("Primary (STR)", StringComparison.Ordinal)
                    && dmgBarbFlat.Contains("Attribute subtotal", StringComparison.Ordinal),
                "damage shows STR + primary breakdown",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(dmgBarbFlat.Contains("STR is your primary", StringComparison.Ordinal),
                "damage notes when STR is primary",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(dmgBarbFlat.Contains("floor((", StringComparison.Ordinal)
                    && dmgBarbFlat.Contains("STR 12", StringComparison.Ordinal)
                    && dmgBarbFlat.Contains(" + 6", StringComparison.Ordinal),
                "damage equation shows scaled STR+primary plus weapon",
                ref run, ref passed, ref failed);

            var armor = StatTooltipFormatter.TryBuild(c, "stat:armor", 20)!;
            string armorFlat = string.Join("\n", armor.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(armorFlat.Contains("Equipped pieces", StringComparison.Ordinal) && armorFlat.Contains("Head", StringComparison.Ordinal),
                "armor per-slot breakdown",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(armorFlat.Contains("Damage reduction", StringComparison.Ordinal)
                    && armorFlat.Contains("Current", StringComparison.Ordinal)
                    && armorFlat.Contains("Stance", StringComparison.Ordinal)
                    && armorFlat.Contains("Level", StringComparison.Ordinal)
                    && !armorFlat.Contains("Class layer", StringComparison.Ordinal)
                    && !armorFlat.Contains("Leftover energy", StringComparison.Ordinal),
                "armor tooltip highlights live DR and lists Current + Stance + Level",
                ref run, ref passed, ref failed);

            c.StandingBlockPercent = 1.80;
            var armorLive = StatTooltipFormatter.TryBuild(c, "stat:armor", 24)!;
            string armorLiveFlat = string.Join("\n", armorLive.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(armorLiveFlat.Contains("defensive", StringComparison.Ordinal)
                    && armorLiveFlat.Contains("180%", StringComparison.Ordinal),
                "armor tooltip stance matches standing 180%",
                ref run, ref passed, ref failed);
            c.StandingBlockPercent = 1.0;

            c.Stats.Agility = 10;
            c.Stats.TempAgilityBonus = 2;
            var helm = new HeadItem("Agile Helm", tier: 1, armor: 1) { BaseAgility = 4 };
            helm.StatBonuses.Add(new StatBonus { Name = "of Alacrity", StatType = "AGI", Value = 10 });
            c.EquipItem(helm, "head");

            var agi = StatTooltipFormatter.TryBuild(c, "stat:agi", 24)!;
            string agiFlat = string.Join("\n", agi.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(agiFlat.Contains("After character mods", StringComparison.Ordinal) && agiFlat.Contains("12", StringComparison.Ordinal),
                "AGI after character mods",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(agiFlat.Contains("Gear", StringComparison.Ordinal) && agiFlat.Contains("+5", StringComparison.Ordinal),
                "AGI gear section when bonuses present",
                ref run, ref passed, ref failed);

            var speed = StatTooltipFormatter.TryBuild(c, "stat:speed", 30)!;
            string speedFlat = string.Join("\n", speed.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(speedFlat.Contains("Attack time", StringComparison.Ordinal) && speedFlat.Contains("Final", StringComparison.Ordinal),
                "speed title and final highlight",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(speedFlat.Contains("AGI (feeds speed)", StringComparison.Ordinal) && speedFlat.Contains("Calculation", StringComparison.Ordinal),
                "speed AGI and calculation sections",
                ref run, ref passed, ref failed);

            var amp = StatTooltipFormatter.TryBuild(c, "stat:amp", 24)!;
            string ampFlat = string.Join("\n", amp.Select(ColoredTextRenderer.RenderAsPlainText));
            TestBase.AssertTrue(ampFlat.Contains("Base per combo step", StringComparison.Ordinal) && ampFlat.Contains("INT (feeds AMP)", StringComparison.Ordinal),
                "amp highlight and TECH section",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(ampFlat.Contains("Scaling:", StringComparison.Ordinal)
                    && ampFlat.Contains("Base", StringComparison.Ordinal)
                    && ampFlat.Contains("Combo 4", StringComparison.Ordinal),
                "amp scaling example through combo 4",
                ref run, ref passed, ref failed);
            TestBase.AssertTrue(ampFlat.Contains("Slot 1", StringComparison.Ordinal) && ampFlat.Contains('×'),
                "amp strip slot rows",
                ref run, ref passed, ref failed);

            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            TestBase.AssertTrue(trees != null, "SkillTrees.json loads for the skill-bonus tooltip",
                ref run, ref passed, ref failed);
            var mightNode = trees?.GetNode("b-might");
            TestBase.AssertTrue(mightNode != null, "shipped Barbarian tree has Might (b-might, WHILE -> STR 2)",
                ref run, ref passed, ref failed);
            if (trees != null && mightNode != null)
            {
                var previousTrees = GameConfiguration.Instance.SkillTrees;
                try
                {
                    GameConfiguration.Instance.SkillTrees = trees;
                    c.Level = 30;
                    c.Progression.LearnedSkillRanks["b-might"] = 1;
                    int might = (int)Math.Round(2 * mightNode.Power);
                    var strSkill = StatTooltipFormatter.TryBuild(c, "stat:str", 24)!;
                    string strSkillFlat = string.Join("\n", strSkill.Select(ColoredTextRenderer.RenderAsPlainText));
                    TestBase.AssertTrue(strSkillFlat.Contains("Skill tree", StringComparison.Ordinal)
                            && strSkillFlat.Contains("+" + might, StringComparison.Ordinal),
                        $"STR tooltip lists the Might skill bonus (+{might})",
                        ref run, ref passed, ref failed);
                }
                finally
                {
                    GameConfiguration.Instance.SkillTrees = previousTrees;
                }
            }

            TestBase.PrintSummary("StatTooltipFormatter Tests", run, passed, failed);
        }
    }
}
