using System;
using System.Collections.Generic;
using RPGGame;

namespace RPGGame.Tests.Unit.Rebuild
{
    /// <summary>Rebuild 2.1 (D5.6): Commons are stats, a material and their base modifier (since 2026-11-30); the save migration strips the rest.</summary>
    public static class CommonItemRulesTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            using var lines = new RPGGame.Tests.Unit.AffixSlotSwitch(null);
            Console.WriteLine("=== CommonItemRules Tests ===\n");
            _run = _passed = _failed = 0;
            using var modifiersOn = new RPGGame.Tests.Unit.BaseModifierSwitch(true);

            // Save migration: a Common keeps its modifier and loses its action; an Uncommon keeps both; a starter keeps its action.
            var common = Loaded(new HeadItem("Old Cap", 1, 3) { Rarity = "Common", ImplicitRule = "WHILE -> DAMAGE 5%", GearAction = "BRACE",
                ActionBonuses = new List<ActionBonus> { new() { Name = "BRACE" } }, Material = "Iron" });
            TestBase.AssertFalse(string.IsNullOrEmpty(common.ImplicitRule), "A loaded Common keeps its modifier", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(common.ActionBonuses.Count == 0 && string.IsNullOrEmpty(common.GearAction), "A loaded Common loses its action", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Iron", common.Material, "A loaded Common keeps its material", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(3, ((HeadItem)common).Armor, "A loaded Common keeps its stats", ref _run, ref _passed, ref _failed);

            var uncommon = Loaded(new HeadItem("Good Cap", 1, 3) { Rarity = "Uncommon", ImplicitRule = "WHILE -> DAMAGE 5%",
                ActionBonuses = new List<ActionBonus> { new() { Name = "BRACE" } } });
            TestBase.AssertFalse(string.IsNullOrEmpty(uncommon.ImplicitRule), "An Uncommon keeps its modifier", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(1, uncommon.ActionBonuses.Count, "An Uncommon keeps its action", ref _run, ref _passed, ref _failed);

            var starter = Loaded(new HeadItem("Leather Helmet", 1, 1) { Rarity = "Common", Tags = new List<string> { "starter" }, ImplicitRule = "WHILE -> DAMAGE 5%",
                ActionBonuses = new List<ActionBonus> { new() { Name = "BRACE" } } });
            TestBase.AssertFalse(string.IsNullOrEmpty(starter.ImplicitRule), "A starter Common keeps its modifier", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(1, starter.ActionBonuses.Count, "A starter keeps its action (D5.6)", ref _run, ref _passed, ref _failed);

            // A new hero's starter gear carries its base modifier, an ONMATERIAL trigger (2026-11-30).
            var hero = new Character("Plain Starter", 1);
            new GameInitializer().InitializeNewGame(hero, new List<Dungeon>(), 1);
            foreach (var item in new Item?[] { hero.Weapon, hero.Head, hero.Body, hero.Legs, hero.Feet })
                if (item != null)
                    TestBase.AssertTrue((item.ImplicitRule ?? "").StartsWith("ONMATERIAL", StringComparison.OrdinalIgnoreCase),
                        $"Starter {item.Name} has its material trigger ({item.ImplicitRule})", ref _run, ref _passed, ref _failed);

            // A Common saved before 2026-11-30 (no modifier) gets its base's one on load.
            var oldSave = Loaded(new HeadItem("Leather Helmet", 1, 1) { Rarity = "Common", BaseName = "Helmet", ImplicitRule = "", Material = "Leather" });
            TestBase.AssertTrue((oldSave.ImplicitRule ?? "").StartsWith("ONMATERIAL", StringComparison.OrdinalIgnoreCase),
                $"An old plain Common gets its base modifier back ({oldSave.ImplicitRule})", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(hero.GetComboActions().Count >= 1, "The starter weapon still gives the strip its action", ref _run, ref _passed, ref _failed);

            // baseModifiers off (user 2026-12-30): starters and loaded items have no built-in effect; on again restores it.
            using (new RPGGame.Tests.Unit.BaseModifierSwitch(false))
            {
                var bare = new Character("Bare Starter", 1);
                new GameInitializer().InitializeNewGame(bare, new List<Dungeon>(), 1);
                foreach (var item in new Item?[] { bare.Weapon, bare.Head, bare.Body, bare.Legs, bare.Feet })
                    if (item != null)
                        TestBase.AssertTrue(string.IsNullOrEmpty(item.ImplicitRule), $"baseModifiers off: starter {item.Name} has no built-in effect", ref _run, ref _passed, ref _failed);
                TestBase.AssertTrue(LeatherSetBonus.HasLuckyStatus(bare), "baseModifiers off: starter Leather still gives Lucky", ref _run, ref _passed, ref _failed);
                oldSave = Loaded(oldSave);
                TestBase.AssertTrue(string.IsNullOrEmpty(oldSave.ImplicitRule), "baseModifiers off: a loaded item drops its built-in effect", ref _run, ref _passed, ref _failed);
            }
            TestBase.AssertFalse(string.IsNullOrEmpty(Loaded(oldSave).ImplicitRule), "baseModifiers on again: the built-in effect returns", ref _run, ref _passed, ref _failed);

            TestBase.PrintSummary("CommonItemRules Tests", _run, _passed, _failed);
        }

        private static Item Loaded(Item item) => ItemTypeConverter.ConvertItemToProperType(item)!;
    }
}
