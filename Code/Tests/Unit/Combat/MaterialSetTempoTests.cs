using System;
using System.Collections.Generic;
using RPGGame;
using RPGGame.Combat.Calculators;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>Material set tempo/defense knobs: speed, damage reduction and attribute per worn piece; hero AGI soft cap.</summary>
    public static class MaterialSetTempoTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Material Set Tempo Tests ===" + System.Environment.NewLine);
            _run = _passed = _failed = 0;
            MaterialBuildsLoader.Reload();

            var combat = GameConfiguration.Instance.Combat;
            var oldPiece = combat.MaterialSetSpeedPercentPerPiece;
            try
            {
                combat.MaterialSetSpeedPercentPerPiece = new(StringComparer.OrdinalIgnoreCase) { ["Iron"] = 6 };

                TestSpeedPerPieceNeedsUnlockedSet();
                TestSpeedFeedsSwingBreakdown();
                TestOffWhenConfigEmpty();
                TestHeroAgilitySoftCap();
                TestSetDamageReductionAndAttributePerPiece();
            }
            finally
            {
                combat.MaterialSetSpeedPercentPerPiece = oldPiece;
            }

            TestBase.PrintSummary("Material Set Tempo Tests", _run, _passed, _failed);
        }

        private static Character EquipMaterial(string material, int count)
        {
            var hero = new Character("Hero", 1);
            var slots = new Item[]
            {
                new HeadItem("Helm", 1, 1),
                new ChestItem("Mail", 1, 1),
                new LegsItem("Greaves", 1, 1),
                new FeetItem("Boots", 1, 1),
                new WeaponItem("Mace", 1, 5, 1.0, WeaponType.Mace)
            };
            for (int i = 0; i < count; i++)
            {
                var item = slots[i];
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

        private static void TestSpeedPerPieceNeedsUnlockedSet()
        {
            TestBase.SetCurrentTestName(nameof(TestSpeedPerPieceNeedsUnlockedSet));
            TestBase.AssertEqual(0.0, MaterialSetController.GetSetSpeedPercent(EquipMaterial("Iron", 1)), "1 Iron piece: set locked, no speed", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(18.0, MaterialSetController.GetSetSpeedPercent(EquipMaterial("Iron", 3)), "3 Iron pieces x 6%", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(0.0, MaterialSetController.GetSetSpeedPercent(EquipMaterial("Bone", 3)), "Bone has no per-piece speed", ref _run, ref _passed, ref _failed);
        }

        private static void TestSpeedFeedsSwingBreakdown()
        {
            TestBase.SetCurrentTestName(nameof(TestSpeedFeedsSwingBreakdown));
            var hero = EquipMaterial("Iron", 5);
            double pct = MaterialSetController.GetSetSpeedPercent(hero);
            var breakdown = SpeedCalculator.GetBreakdown(hero);
            TestBase.AssertTrue(breakdown.SetSpeedPercent >= pct - 0.001, "swing breakdown carries the Iron set speed %", ref _run, ref _passed, ref _failed);
            var bare = EquipMaterial("Leather", 5);
            TestBase.AssertTrue(SpeedCalculator.GetBreakdown(bare).RawSeconds > breakdown.RawSeconds, "Iron set swings faster than the same gear in Leather", ref _run, ref _passed, ref _failed);
        }

        private static void TestHeroAgilitySoftCap()
        {
            TestBase.SetCurrentTestName(nameof(TestHeroAgilitySoftCap));
            var combat = GameConfiguration.Instance.Combat;
            int oldCap = combat.HeroAgilitySpeedSoftCap;
            double oldEff = combat.HeroAgilitySpeedOverCapEfficiency;
            bool oldExempt = combat.HeroAgilitySoftCapExemptsSets;
            try
            {
                combat.HeroAgilitySoftCapExemptsSets = false;
                combat.HeroAgilitySpeedSoftCap = 0;
                TestBase.AssertEqual(235, SpeedCalculator.GetHeroSpeedAgility(235), "cap off: AGI unchanged", ref _run, ref _passed, ref _failed);
                combat.HeroAgilitySpeedSoftCap = 120;
                combat.HeroAgilitySpeedOverCapEfficiency = 0.5;
                TestBase.AssertEqual(100, SpeedCalculator.GetHeroSpeedAgility(100), "under the cap: unchanged", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(177, SpeedCalculator.GetHeroSpeedAgility(235), "over the cap: 120 + floor(115 x 0.5)", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(177, SpeedCalculator.GetHeroSpeedAgility(235, 40), "exemption off: set AGI still capped", ref _run, ref _passed, ref _failed);
                combat.HeroAgilitySoftCapExemptsSets = true;
                TestBase.AssertEqual(197, SpeedCalculator.GetHeroSpeedAgility(235, 40), "exempt: 120 + floor(75 x 0.5) + 40 set AGI", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(140, SpeedCalculator.GetHeroSpeedAgility(140, 40), "exempt: under the cap without set AGI", ref _run, ref _passed, ref _failed);
            }
            finally
            {
                combat.HeroAgilitySpeedSoftCap = oldCap;
                combat.HeroAgilitySpeedOverCapEfficiency = oldEff;
                combat.HeroAgilitySoftCapExemptsSets = oldExempt;
            }
        }

        private static void TestSetDamageReductionAndAttributePerPiece()
        {
            TestBase.SetCurrentTestName(nameof(TestSetDamageReductionAndAttributePerPiece));
            var combat = GameConfiguration.Instance.Combat;
            var oldDr = combat.MaterialSetDamageReductionPercentPerPiece;
            var oldAttr = combat.MaterialSetAttributePerPiece;
            try
            {
                combat.MaterialSetDamageReductionPercentPerPiece = new(StringComparer.OrdinalIgnoreCase) { ["Bronze"] = 4 };
                combat.MaterialSetAttributePerPiece = new(StringComparer.OrdinalIgnoreCase) { ["Bone"] = 5 };
                TestBase.AssertEqual(1.0, MaterialSetController.GetIncomingDamageMultiplier(EquipMaterial("Bronze", 1)), "1 Bronze piece: set locked", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(0.88, Math.Round(MaterialSetController.GetIncomingDamageMultiplier(EquipMaterial("Bronze", 3)), 4), "3 Bronze x 4% DR", ref _run, ref _passed, ref _failed);

                var bone = EquipMaterial("Bone", 3);
                TestBase.AssertEqual(15, MaterialSetController.GetSetAttributeBonus(bone, "STR"), "3 Bone x 5 STR (Barbarian stat)", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(0, MaterialSetController.GetSetAttributeBonus(bone, "INT"), "Bone pays no INT", ref _run, ref _passed, ref _failed);
                var plain = EquipMaterial("Leather", 3);
                TestBase.AssertEqual(plain.GetEffectiveStrength() + 15, bone.GetEffectiveStrength(), "set STR reaches effective STR", ref _run, ref _passed, ref _failed);
            }
            finally
            {
                combat.MaterialSetDamageReductionPercentPerPiece = oldDr;
                combat.MaterialSetAttributePerPiece = oldAttr;
            }
        }

        private static void TestOffWhenConfigEmpty()
        {
            TestBase.SetCurrentTestName(nameof(TestOffWhenConfigEmpty));
            var combat = GameConfiguration.Instance.Combat;
            var piece = combat.MaterialSetSpeedPercentPerPiece;
            var dr = combat.MaterialSetDamageReductionPercentPerPiece;
            combat.MaterialSetSpeedPercentPerPiece = new();
            combat.MaterialSetDamageReductionPercentPerPiece = new();
            try
            {
                var hero = EquipMaterial("Iron", 5);
                TestBase.AssertEqual(0.0, MaterialSetController.GetSetSpeedPercent(hero), "no knobs: no speed", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(1.0, MaterialSetController.GetIncomingDamageMultiplier(hero), "no knobs: full damage", ref _run, ref _passed, ref _failed);
            }
            finally
            {
                combat.MaterialSetSpeedPercentPerPiece = piece;
                combat.MaterialSetDamageReductionPercentPerPiece = dr;
            }
        }
    }
}
