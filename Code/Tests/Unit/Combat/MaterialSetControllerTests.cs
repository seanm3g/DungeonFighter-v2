using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;
using RPGGame.Combat.Events;
using RPGGame.Data;
using RPGGame.Tests;
using RPGGame.UI.ColorSystem;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>Equipped material counts (Unknown as a wildcard), forming-set HUD lines and set hover lines.</summary>
    public static class MaterialSetControllerTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Material Set Controller Tests ===" + System.Environment.NewLine);
            _run = _passed = _failed = 0;
            using var luckSet = new RPGGame.Tests.Unit.LeatherLuckSwitch(false);
            using var setCards = new RPGGame.Tests.Unit.MaterialSetSwitch(true);

            MaterialBuildsLoader.Reload();

            TestCountEquipped();
            TestClasslessMaterialBuilds();
            TestUnknownIsWildcardForWornMaterials();
            TestFormingSetHudRequiresTwoPieces();

            TestBase.PrintSummary("Material Set Controller Tests", _run, _passed, _failed);
        }

        private static Character EquipPieces(params (Item item, string material)[] pieces)
        {
            var hero = new Character("Hero", 1);
            foreach (var (item, material) in pieces)
            {
                item.Material = material;
                switch (item.Type)
                {
                    case ItemType.Head: hero.Equipment.Head = item; break;
                    case ItemType.Chest: hero.Equipment.Body = item; break;
                    case ItemType.Legs: hero.Equipment.Legs = item; break;
                    case ItemType.Feet: hero.Equipment.Feet = item; break;
                    case ItemType.Weapon: hero.Equipment.Weapon = item; break;
                }
            }
            return hero;
        }

        private static Character EquipIron(int count)
        {
            var slots = new Item[]
            {
                new HeadItem("Helm", 1, 1),
                new ChestItem("Mail", 1, 1),
                new LegsItem("Greaves", 1, 1),
                new FeetItem("Boots", 1, 1),
                new WeaponItem("Mace", 1, 5, 1.0, WeaponType.Mace)
            };
            var pairs = new (Item, string)[count];
            for (int i = 0; i < count; i++)
                pairs[i] = (slots[i], "Iron");
            return EquipPieces(pairs);
        }

        private static void TestCountEquipped()
        {
            TestBase.SetCurrentTestName(nameof(TestCountEquipped));
            TestBase.AssertEqual(1, MaterialSetController.CountEquipped(EquipIron(1), "Iron"), "1 iron", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(2, MaterialSetController.CountEquipped(EquipIron(2), "Iron"), "2 iron", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(5, MaterialSetController.CountEquipped(EquipIron(5), "Iron"), "5 iron", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, MaterialSetController.CountEquipped(EquipIron(5), "Bone"), "no bone", ref _run, ref _passed, ref _failed);
        }

        private static void TestUnknownIsWildcardForWornMaterials()
        {
            TestBase.SetCurrentTestName(nameof(TestUnknownIsWildcardForWornMaterials));
            var mixed = EquipPieces(
                (new HeadItem("Helm", 1, 1), "Iron"),
                (new ChestItem("Mail", 1, 1), "Unknown"),
                (new LegsItem("Greaves", 1, 1), "Unknown"),
                (new FeetItem("Boots", 1, 1), "Leather"));
            TestBase.AssertEqual(3, MaterialSetController.CountEquipped(mixed, "Iron"),
                "1 iron + 2 unknown counts 3 iron", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(3, MaterialSetController.CountEquipped(mixed, "Leather"),
                "1 leather + 2 unknown counts 3 leather", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(LeatherSetBonus.HasLuckyStatus(mixed),
                "unknown completes the Leather Lucky set", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, MaterialSetController.CountEquipped(mixed, "Gold"),
                "unknown does not count toward unworn Gold", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(2, MaterialSetController.CountEquipped(mixed, "Unknown"),
                "unknown counts itself once", ref _run, ref _passed, ref _failed);
        }

        private static void TestClasslessMaterialBuilds()
        {
            TestBase.SetCurrentTestName(nameof(TestClasslessMaterialBuilds));
            var cloth = EquipPieces(
                (new HeadItem("Hood", 1, 1), "Cloth"),
                (new ChestItem("Robe", 1, 1), "Cloth"));
            var clothLines = MaterialSetController.FormatSetStatusLines(cloth, cloth.Equipment.Head).ToList();
            TestBase.AssertTrue(clothLines.Count > 0 && clothLines[0] == "Cloth 2/5",
                "class-less Cloth tooltip shows its set", ref _run, ref _passed, ref _failed);

            var leather = EquipPieces(
                (new HeadItem("Cap", 1, 1), "Leather"),
                (new ChestItem("Vest", 1, 1), "Leather"),
                (new FeetItem("Boots", 1, 1), "Leather"));
            var leatherLines = MaterialSetController.FormatSetStatusLines(leather, leather.Equipment.Head).ToList();
            TestBase.AssertTrue(leatherLines.Any(l => l.Contains("Lucky", StringComparison.OrdinalIgnoreCase)),
                "Leather tooltip describes Lucky status", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Leather 3/5", leatherLines[0],
                "Leather HUD quantity is n/3", ref _run, ref _passed, ref _failed);
        }

        private static void TestFormingSetHudRequiresTwoPieces()
        {
            TestBase.SetCurrentTestName(nameof(TestFormingSetHudRequiresTwoPieces));
            var one = EquipIron(1);
            TestBase.AssertEqual(0, MaterialSetController.GetFormingSets(one).Count,
                "1 piece is not a forming set", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0, MaterialSetController.FormatFormingSetHudLines(one).Count(),
                "1 piece has no HUD line", ref _run, ref _passed, ref _failed);

            var two = EquipIron(2);
            var forming = MaterialSetController.GetFormingSets(two);
            TestBase.AssertEqual(1, forming.Count, "2 iron is forming", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Iron", forming[0].Material, "forming material is Iron", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(2, forming[0].Count, "forming count is 2", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Iron 2/5", MaterialSetController.FormatFormingSetHudLine("Iron", 2),
                "2-stack HUD is Iron 2/5", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Iron 3/5", MaterialSetController.FormatFormingSetHudLine("Iron", 3),
                "3-stack HUD is Iron 3/5", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Iron 5/5", MaterialSetController.FormatFormingSetHudLine("Iron", 5),
                "5-stack HUD is Iron 5/5", ref _run, ref _passed, ref _failed);

            var hover = MaterialSetController.FormatSetStatusLines(two, two.Equipment.Head).ToList();
            TestBase.AssertTrue(hover.Count > 0 && hover[0] == "Iron 2/5",
                "hover quantity line is Iron 2/5", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(hover.Any(l => l.StartsWith("Trigger: ", StringComparison.Ordinal)),
                "hover names the set's material trigger", ref _run, ref _passed, ref _failed);
            TestBase.AssertFalse(hover.Any(l => l.StartsWith("Now: +", StringComparison.Ordinal)),
                "hover no longer shows a currency mint (removed 2026-12-03)", ref _run, ref _passed, ref _failed);

            var leatherTwo = EquipPieces(
                (new HeadItem("Cap", 1, 1), "Leather"),
                (new ChestItem("Vest", 1, 1), "Leather"));
            TestBase.AssertEqual(1, MaterialSetController.GetFormingSets(leatherTwo).Count,
                "2 Leather pieces form the luck set HUD", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Leather 2/5", MaterialSetController.FormatFormingSetHudLine("Leather", 2),
                "Leather HUD counts out of 5", ref _run, ref _passed, ref _failed);
            TestBase.AssertFalse(LeatherSetBonus.HasLuckAdvantage(leatherTwo),
                "2 Leather does not unlock luck yet", ref _run, ref _passed, ref _failed);

            var leatherThree = EquipPieces(
                (new HeadItem("Cap", 1, 1), "Leather"),
                (new ChestItem("Vest", 1, 1), "Leather"),
                (new FeetItem("Boots", 1, 1), "Leather"));
            TestBase.AssertTrue(LeatherSetBonus.HasLuckAdvantage(leatherThree),
                "3 Leather unlocks luck", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual("Leather 3/5", MaterialSetController.FormatFormingSetHudLine("Leather", 3),
                "3 Leather HUD is Leather 3/5", ref _run, ref _passed, ref _failed);

            var mixed = EquipPieces(
                (new HeadItem("G1", 1, 1), "Gold"),
                (new ChestItem("G2", 1, 1), "Gold"),
                (new LegsItem("G3", 1, 1), "Gold"),
                (new FeetItem("M1", 1, 1), "Mithril"),
                (new WeaponItem("M2", 1, 5, 1.0, WeaponType.Sword), "Mithril"));
            var mixedSets = MaterialSetController.GetFormingSets(mixed);
            TestBase.AssertEqual(2, mixedSets.Count, "Gold 3 and Mithril 2 both form", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(mixedSets.Any(s => s.Material == "Gold" && s.Count == 3),
                "Gold 3/5 listed", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(mixedSets.Any(s => s.Material == "Mithril" && s.Count == 2),
                "Mithril 2/5 listed", ref _run, ref _passed, ref _failed);
        }
    }
}
