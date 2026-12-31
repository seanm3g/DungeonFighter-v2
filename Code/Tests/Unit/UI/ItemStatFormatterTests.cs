using System;
using System.Linq;
using Avalonia.Media;
using RPGGame;
using RPGGame.Tests;
using RPGGame.UI.Avalonia.Renderers.Helpers;
using RPGGame.UI.ColorSystem;

namespace RPGGame.Tests.Unit.UI
{
    /// <summary>
    /// Tests for <see cref="ItemStatFormatter.FormatStatLine"/> weapon speed and damage comparison coloring.
    /// </summary>
    public static class ItemStatFormatterTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== ItemStatFormatter Tests ===\n");
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestSpeedFasterThanBaselineGreen();
            TestSpeedSlowerThanBaselineRed();
            TestSpeedEqualBaselineWhite();
            TestSpeedNoBaselineWhite();
            TestSpeedNonWeaponDisplayedStaysWhite();
            TestAttackSpeedLabelFasterThanBaselineGreen();

            TestDamageHigherThanBaselineGreen();
            TestDamageLowerThanBaselineRed();
            TestDamageEqualBaselineWhite();
            TestDamageNoBaselineUsesDamagePalette();

            TestCommonRarityWeaponDamageComparisonStillColored();
            TestCommonRarityWeaponSpeedComparisonStillColored();

            TestArmorHigherThanBaselineGreen();
            TestArmorLowerThanBaselineRed();
            TestArmorEqualBaselineWhite();
            TestArmorNoBaselineUsesSuccessPalette();

            TestFeetStatsIncludeZeroActionSlots();
            TestFeetStatsIncludePositiveActionSlots();
            TestNonFeetStatsOmitZeroActionSlots();
            TestWandSlotsComeFromWeaponTierOnly();
            TestActionSlotHigherThanBaselineGreen();

            TestCatalogAttributesCollected();
            TestContributionLineHighlightsValue();
            TestSpeedPointsShowPercentAndSwingTime();

            TestStatLinesUseTwoSpaceIndentMatchingActions();
            TestAttributeStyleStatLineKeepsTwoSpaceIndent();

            TestBase.PrintSummary("ItemStatFormatter Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static Color ExpectedPaletteColor(ColorPalette palette) =>
            new ColoredText("x", palette.GetColor()).Color;

        private static ColoredText? FindSpeedValueSegment(System.Collections.Generic.List<ColoredText> segments)
        {
            return segments.FirstOrDefault(s => s.Text.Contains('×'));
        }

        private static ColoredText? FindValueAfterLabel(System.Collections.Generic.List<ColoredText> segments, string label)
        {
            for (int i = 0; i < segments.Count; i++)
            {
                if (!segments[i].Text.Contains(label, StringComparison.Ordinal))
                    continue;
                for (int j = i + 1; j < segments.Count; j++)
                {
                    string t = segments[j].Text ?? "";
                    if (t.Length > 0 && !string.IsNullOrWhiteSpace(t))
                        return segments[j];
                }
            }
            return null;
        }

        private static ColoredText? FindDamageValueSegment(System.Collections.Generic.List<ColoredText> segments) =>
            FindValueAfterLabel(segments, "Damage:");

        private static ColoredText? FindArmorValueSegment(System.Collections.Generic.List<ColoredText> segments) =>
            FindValueAfterLabel(segments, "Armor:");

        private static ColoredText? FindActionSlotValueSegment(System.Collections.Generic.List<ColoredText> segments) =>
            FindValueAfterLabel(segments, "Action slots:");

        private static void Check(bool ok, string message)
            => TestBase.AssertTrue(ok, message, ref _testsRun, ref _testsPassed, ref _testsFailed);

        private static void TestSpeedFasterThanBaselineGreen()
        {
            Console.WriteLine("--- TestSpeedFasterThanBaselineGreen ---");
            var faster = new WeaponItem("Fast", 1, 10, 0.5, WeaponType.Sword) { Rarity = "Rare" };
            var slower = new WeaponItem("Slow", 1, 10, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Speed: {faster.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, faster, slower);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected success color for faster weapon");
        }

        private static void TestSpeedSlowerThanBaselineRed()
        {
            Console.WriteLine("--- TestSpeedSlowerThanBaselineRed ---");
            var faster = new WeaponItem("Fast", 1, 10, 0.5, WeaponType.Sword) { Rarity = "Rare" };
            var slower = new WeaponItem("Slow", 1, 10, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Speed: {slower.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, slower, faster);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Error);
            Check(ok, "expected error color for slower weapon");
        }

        private static void TestSpeedEqualBaselineWhite()
        {
            Console.WriteLine("--- TestSpeedEqualBaselineWhite ---");
            var a = new WeaponItem("A", 1, 10, 0.75, WeaponType.Sword) { Rarity = "Rare" };
            var b = new WeaponItem("B", 1, 8, 0.75, WeaponType.Dagger) { Rarity = "Rare" };
            string stat = $"Speed: {a.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, a, b);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == new ColoredText("x", Colors.White).Color;
            Check(ok, "expected white when speeds match");
        }

        private static void TestSpeedNoBaselineWhite()
        {
            Console.WriteLine("--- TestSpeedNoBaselineWhite ---");
            var w = new WeaponItem("W", 1, 10, 0.6, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Speed: {w.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, w, weaponSpeedBaseline: null);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == new ColoredText("x", Colors.White).Color;
            Check(ok, "expected white with no baseline");
        }

        private static void TestSpeedNonWeaponDisplayedStaysWhite()
        {
            Console.WriteLine("--- TestSpeedNonWeaponDisplayedStaysWhite ---");
            var baseline = new WeaponItem("B", 1, 10, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            var head = new HeadItem("H", 1, armor: 2) { Rarity = "Rare" };
            string stat = "Speed: 9.99×";
            var segments = ItemStatFormatter.FormatStatLine(stat, head, baseline);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == new ColoredText("x", Colors.White).Color;
            Check(ok, "non-weapon line should not apply weapon compare");
        }

        private static void TestAttackSpeedLabelFasterThanBaselineGreen()
        {
            Console.WriteLine("--- TestAttackSpeedLabelFasterThanBaselineGreen ---");
            var faster = new WeaponItem("Fast", 1, 10, 0.5, WeaponType.Sword) { Rarity = "Rare" };
            var slower = new WeaponItem("Slow", 1, 10, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Attack speed: {faster.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, faster, slower);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected success color for faster weapon with Attack speed label");
        }

        private static void TestDamageHigherThanBaselineGreen()
        {
            Console.WriteLine("--- TestDamageHigherThanBaselineGreen ---");
            var high = new WeaponItem("High", 1, 15, 1.0, WeaponType.Wand) { Rarity = "Rare" };
            var low = new WeaponItem("Low", 1, 5, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Damage: {high.GetTotalDamage()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, high, low);
            var valueSeg = FindDamageValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected success color when new damage is higher");
        }

        private static void TestDamageLowerThanBaselineRed()
        {
            Console.WriteLine("--- TestDamageLowerThanBaselineRed ---");
            var high = new WeaponItem("High", 1, 15, 1.0, WeaponType.Sword) { Rarity = "Rare" };
            var low = new WeaponItem("Low", 1, 5, 1.0, WeaponType.Wand) { Rarity = "Rare" };
            string stat = $"Damage: {low.GetTotalDamage()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, low, high);
            var valueSeg = FindDamageValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Error);
            Check(ok, "expected error color when new damage is lower");
        }

        private static void TestDamageEqualBaselineWhite()
        {
            Console.WriteLine("--- TestDamageEqualBaselineWhite ---");
            var a = new WeaponItem("A", 1, 10, 0.5, WeaponType.Sword) { Rarity = "Rare" };
            var b = new WeaponItem("B", 1, 10, 1.0, WeaponType.Dagger) { Rarity = "Rare" };
            string stat = $"Damage: {a.GetTotalDamage()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, a, b);
            var valueSeg = FindDamageValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == new ColoredText("x", Colors.White).Color;
            Check(ok, "expected white when damage matches");
        }

        private static void TestDamageNoBaselineUsesDamagePalette()
        {
            Console.WriteLine("--- TestDamageNoBaselineUsesDamagePalette ---");
            var w = new WeaponItem("W", 1, 12, 0.6, WeaponType.Sword) { Rarity = "Rare" };
            string stat = $"Damage: {w.GetTotalDamage()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, w, weaponSpeedBaseline: null);
            var valueSeg = FindDamageValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Damage);
            Check(ok, "expected default damage palette with no baseline");
        }

        /// <summary>
        /// Regression: Common items must not skip FormatStatLine styling (inventory is mostly Common).
        /// </summary>
        private static void TestCommonRarityWeaponDamageComparisonStillColored()
        {
            Console.WriteLine("--- TestCommonRarityWeaponDamageComparisonStillColored ---");
            var high = new WeaponItem("High", 1, 15, 1.0, WeaponType.Wand) { Rarity = "Common" };
            var low = new WeaponItem("Low", 1, 5, 1.0, WeaponType.Sword) { Rarity = "Common" };
            string stat = $"Damage: {high.GetTotalDamage()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, high, low);
            var valueSeg = FindDamageValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "Common rarity must still get compare colors for damage");
        }

        private static void TestCommonRarityWeaponSpeedComparisonStillColored()
        {
            Console.WriteLine("--- TestCommonRarityWeaponSpeedComparisonStillColored ---");
            var faster = new WeaponItem("Fast", 1, 10, 0.5, WeaponType.Sword) { Rarity = "Common" };
            var slower = new WeaponItem("Slow", 1, 10, 1.0, WeaponType.Sword) { Rarity = "Common" };
            string stat = $"Speed: {faster.GetTotalAttackSpeed():F2}×";
            var segments = ItemStatFormatter.FormatStatLine(stat, faster, slower);
            var valueSeg = FindSpeedValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "Common rarity must still get compare colors for speed");
        }

        private static void TestArmorHigherThanBaselineGreen()
        {
            Console.WriteLine("--- TestArmorHigherThanBaselineGreen ---");
            var high = new ChestItem("Plate", tier: 1, armor: 10) { Rarity = "Rare" };
            var low = new ChestItem("Coat", tier: 1, armor: 4) { Rarity = "Common" };
            string stat = $"Armor: +{high.GetTotalArmor()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, high, weaponSpeedBaseline: null, armorComparisonBaseline: low);
            var valueSeg = FindArmorValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected success color when armor is higher than baseline");
        }

        private static void TestArmorLowerThanBaselineRed()
        {
            Console.WriteLine("--- TestArmorLowerThanBaselineRed ---");
            var high = new ChestItem("Plate", tier: 1, armor: 10) { Rarity = "Rare" };
            var low = new ChestItem("Coat", tier: 1, armor: 4) { Rarity = "Common" };
            string stat = $"Armor: +{low.GetTotalArmor()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, low, weaponSpeedBaseline: null, armorComparisonBaseline: high);
            var valueSeg = FindArmorValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Error);
            Check(ok, "expected error color when armor is lower than baseline");
        }

        private static void TestArmorEqualBaselineWhite()
        {
            Console.WriteLine("--- TestArmorEqualBaselineWhite ---");
            var a = new ChestItem("A", tier: 1, armor: 8) { Rarity = "Rare" };
            var b = new ChestItem("B", tier: 1, armor: 8) { Rarity = "Rare" };
            string stat = $"Armor: +{a.GetTotalArmor()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, a, weaponSpeedBaseline: null, armorComparisonBaseline: b);
            var valueSeg = FindArmorValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == new ColoredText("x", Colors.White).Color;
            Check(ok, "expected white when armor matches baseline");
        }

        private static void TestArmorNoBaselineUsesSuccessPalette()
        {
            Console.WriteLine("--- TestArmorNoBaselineUsesSuccessPalette ---");
            var chest = new ChestItem("Solo", tier: 1, armor: 6) { Rarity = "Common" };
            string stat = $"Armor: +{chest.GetTotalArmor()}";
            var segments = ItemStatFormatter.FormatStatLine(stat, chest, weaponSpeedBaseline: null, armorComparisonBaseline: null);
            var valueSeg = FindArmorValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected default success palette with no armor baseline");
        }

        private static void TestFeetStatsIncludeZeroActionSlots()
        {
            Console.WriteLine("--- TestFeetStatsIncludeZeroActionSlots ---");
            var hero = new Character("Stats", 1);
            var feet = new FeetItem("Shoes", tier: 1, armor: 0) { ExtraActionSlots = 0 };
            var stats = ItemStatFormatter.GetItemStats(feet, hero);
            var ok = stats.Contains("Action slots: +0");
            Check(ok, "feet stats should show +0 action slots");
        }

        private static void TestFeetStatsIncludePositiveActionSlots()
        {
            Console.WriteLine("--- TestFeetStatsIncludePositiveActionSlots ---");
            var hero = new Character("Stats", 1);
            var feet = new FeetItem("Striders", tier: 1, armor: 1) { ExtraActionSlots = 2 };
            var stats = ItemStatFormatter.GetItemStats(feet, hero);
            var ok = stats.Contains("Action slots: +2");
            Check(ok, "feet stats should show positive action slots");
        }

        private static void TestNonFeetStatsOmitZeroActionSlots()
        {
            Console.WriteLine("--- TestNonFeetStatsOmitZeroActionSlots ---");
            var hero = new Character("Stats", 1);
            var chest = new ChestItem("Vest", tier: 1, armor: 1) { ExtraActionSlots = 0 };
            var stats = ItemStatFormatter.GetItemStats(chest, hero);
            var ok = !stats.Any(s => s.StartsWith("Action slots:", StringComparison.Ordinal));
            Check(ok, "zero-slot non-feet gear should not add an action-slot row");
        }

        private static void TestWandSlotsComeFromWeaponTierOnly()
        {
            Console.WriteLine("--- TestWandSlotsComeFromWeaponTierOnly ---");
            // Since 2026-11-30 a weapon's strip slots come from its tier (comboSlotsPerWeaponTier x tier); the Wand
            // no longer adds a hero slot of its own, so a wand reads the same as a sword of the same tier.
            var hero = new Character("Stats", 1);
            var wand = new WeaponItem("Stick", tier: 2, baseDamage: 5, baseAttackSpeed: 0.5, WeaponType.Wand);
            var sword = new WeaponItem("Blade", tier: 2, baseDamage: 5, baseAttackSpeed: 0.5, WeaponType.Sword);
            int tierSlots = ComboSequenceMaxHelper.WeaponTierSlots(wand);
            var wandStats = ItemStatFormatter.GetItemStats(wand, hero);
            var swordStats = ItemStatFormatter.GetItemStats(sword, hero);
            string WandSlotLine(System.Collections.Generic.IEnumerable<string> stats) => stats.FirstOrDefault(x => x.StartsWith("Action slots: +", StringComparison.Ordinal)) ?? "";
            Check(tierSlots == ComboSequenceMaxHelper.WeaponTierSlots(sword), "Wand and sword of one tier add the same strip slots");
            Check(tierSlots == 0 ? WandSlotLine(wandStats) == "" : WandSlotLine(wandStats) == $"Action slots: +{tierSlots}",
                $"Wand shows its tier slots (+{tierSlots}), got '{WandSlotLine(wandStats)}'");
            Check(WandSlotLine(wandStats) == WandSlotLine(swordStats), "Wand slot line matches a same-tier sword (no Wand bonus)");
        }

        private static void TestCatalogAttributesCollected()
        {
            using var baseAttributes = new BaseAttributesSwitch(true);
            Console.WriteLine("--- TestCatalogAttributesCollected ---");
            var feet = new FeetItem("Moccassins", 1, 0)
            {
                BaseAgility = 5,
                BaseTechnique = 1
            };
            var contribs = ItemStatContributionCollector.Collect(feet);
            bool hasAgi = contribs.Exists(c =>
                c.Label == "Agility" && c.ValueText == "+5" && c.SourceTag == "Item base");
            bool hasTec = contribs.Exists(c => c.Label == "Technique" && c.ValueText == "+1");
            Check(hasAgi && hasTec, "catalog STR/AGI/TEC should appear in contributions");
        }

        private static void TestSpeedPointsShowPercentAndSwingTime()
        {
            Console.WriteLine("--- TestSpeedPointsShowPercentAndSwingTime ---");
            var hero = new Character("Stats", 1);
            var feet = new FeetItem("Fleet", tier: 1, armor: 0) { CatalogAttackSpeed = 1 };
            double pct = GameConfiguration.Instance.Combat.GetWeaponSpeedPercentPerPoint();
            var contribs = ItemStatContributionCollector.Collect(feet, hero);
            bool hasPct = contribs.Exists(c => c.Label == "Weapon speed" && c.ValueText == $"+1 (+{pct:0.#}% speed)");
            var swing = contribs.FirstOrDefault(c => c.Label == "Swing time");
            var expected = RPGGame.Combat.Calculators.SpeedCalculator.GetItemSpeedPointSwing(hero, feet);
            bool hasSwing = expected != null && expected.Value.WithSeconds < expected.Value.WithoutSeconds &&
                            swing.ValueText.Contains("s → ", StringComparison.Ordinal) && !swing.IsDebuff;
            bool bareHasNoSwing = !ItemStatContributionCollector.Collect(feet).Exists(c => c.Label == "Swing time");
            Check(hasPct && hasSwing && bareHasNoSwing, $"speed points should read as % and swing seconds (pct={hasPct}, swing='{swing.ValueText}', bare={bareHasNoSwing})");
        }

        private static void TestContributionLineHighlightsValue()
        {
            Console.WriteLine("--- TestContributionLineHighlightsValue ---");
            var c = new ItemStatContribution("Damage", "42");
            var segments = ItemStatFormatter.FormatContributionLine(c);
            var valueSeg = segments.LastOrDefault(s => s.Text == "42");
            var highlight = ExpectedPaletteColor(ColorPalette.Highlight);
            Check(valueSeg != null && valueSeg.Color == highlight, "contribution value should use Highlight color");
        }

        private static void TestActionSlotHigherThanBaselineGreen()
        {
            Console.WriteLine("--- TestActionSlotHigherThanBaselineGreen ---");
            var high = new FeetItem("Striders", tier: 1, armor: 1) { ExtraActionSlots = 2 };
            var low = new FeetItem("Shoes", tier: 1, armor: 1) { ExtraActionSlots = 0 };
            var segments = ItemStatFormatter.FormatStatLine("Action slots: +2", high, weaponSpeedBaseline: null, armorComparisonBaseline: low);
            var valueSeg = FindActionSlotValueSegment(segments);
            var ok = valueSeg != null && valueSeg.Color == ExpectedPaletteColor(ColorPalette.Success);
            Check(ok, "expected success color when action slots are higher than baseline");
        }

        private static void TestStatLinesUseTwoSpaceIndentMatchingActions()
        {
            Console.WriteLine("--- TestStatLinesUseTwoSpaceIndentMatchingActions ---");
            var legs = new LegsItem("Trousers", tier: 2, armor: 0);
            var segments = ItemStatFormatter.FormatStatLine("Armor: +0", legs);
            string joined = string.Concat(segments.Select(s => s.Text ?? ""));
            bool ok = joined.StartsWith(ItemStatFormatter.ItemDetailLineIndent, StringComparison.Ordinal)
                && !joined.StartsWith("   ", StringComparison.Ordinal)
                && joined.StartsWith("  Armor:", StringComparison.Ordinal);
            Check(ok, $"expected two-space indent before Armor, got '{joined}'");
        }

        private static void TestAttributeStyleStatLineKeepsTwoSpaceIndent()
        {
            Console.WriteLine("--- TestAttributeStyleStatLineKeepsTwoSpaceIndent ---");
            string stat = "Item base — Agility: +3";
            var segments = ItemStatFormatter.FormatStatLine(stat);
            string joined = string.Concat(segments.Select(s => s.Text ?? ""));
            bool ok = joined.StartsWith(ItemStatFormatter.ItemDetailLineIndent + "Item base", StringComparison.Ordinal);
            Check(ok, $"expected two-space indent on attribute line, got '{joined}'");
        }
    }
}
