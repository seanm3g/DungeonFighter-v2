using System;
using RPGGame.Actions.Execution;
using RPGGame.Combat.Calculators;
using RPGGame.Entity;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>Armor overhaul (2026-12-16): signed curve, immunity, Pierce / acid below zero, dungeon wear, save conversion.</summary>
    public static class ArmorOverhaulTests
    {
        private static int _run, _pass, _fail;

        private static void Eq(int expected, int actual, string what) =>
            TestBase.AssertEqual(expected, actual, what, ref _run, ref _pass, ref _fail);

        public static void RunAllTests()
        {
            Console.WriteLine("=== Armor overhaul Tests ===\n");
            _run = _pass = _fail = 0;
            var combat = GameConfiguration.Instance.Combat;
            double k = combat.ArmorReductionFactor, harden = combat.StatusHardenDefensePerStack, expose = combat.StatusExposeDefensePerStack;
            int baseArmor = combat.PlayerBaseArmor, perLevel = combat.PlayerArmorPerLevel;
            combat.ArmorReductionFactor = 100;
            combat.StatusHardenDefensePerStack = combat.StatusExposeDefensePerStack = 0.1;
            combat.PlayerBaseArmor = combat.PlayerArmorPerLevel = 0;
            try
            {
                Curve();
                SignedHits();
                Wear();
                LiveWear();
                SaveConversion();
                LateGear();
            }
            finally
            {
                combat.ArmorReductionFactor = k;
                combat.StatusHardenDefensePerStack = harden;
                combat.StatusExposeDefensePerStack = expose;
                combat.PlayerBaseArmor = baseArmor;
                combat.PlayerArmorPerLevel = perLevel;
            }
            TestBase.PrintSummary("Armor overhaul Tests", _run, _pass, _fail);
        }

        private static void Curve()
        {
            foreach (var (armor, percent) in new[]
                     { (0, 0), (1, 2), (5, 6), (10, 10), (24, 20), (25, 21), (50, 34), (80, 45), (100, 50), (150, 61),
                       (200, 69), (300, 79), (500, 89), (750, 96), (928, 99), (999, 99), (1000, 100), (5000, 100) })
            {
                Eq(percent, ClassDefenseCalculator.ArmorPercent(armor), $"{armor} armor = {percent}%");
                Eq(-percent, ClassDefenseCalculator.ArmorPercent(-armor), $"-{armor} armor = -{percent}%");
            }

            // The table is the rounded-up formula, armor point by armor point.
            int wrong = 0;
            for (int a = 1; a < 1000; a++)
            {
                double y = Math.Pow(8, Math.Log10(a));
                int expected = Math.Min(99, (int)Math.Ceiling(700 * y / (6 * y + 512) - 1e-9));
                if (ClassDefenseCalculator.ArmorPercent(a) != expected) wrong++;
            }
            Eq(0, wrong, "table matches the formula for 1..999");
        }

        private static Enemy Foe(int armor) => new Enemy("Armored", 1, 5000, 5, 5, 5, 5, armor: armor, isLiving: true);

        private static void SignedHits()
        {
            Eq(90, ClassDefenseCalculator.ApplyIncoming(Foe(10), 100, false).Remaining, "10 armor: 100 -> 90");
            Eq(110, ClassDefenseCalculator.ApplyIncoming(Foe(-10), 100, false).Remaining, "-10 armor: 100 -> 110");
            Eq(0, ClassDefenseCalculator.ApplyIncoming(Foe(1000), 100, false).Remaining, "1000 armor: immune");
            Eq(200, ClassDefenseCalculator.ApplyIncoming(Foe(-1000), 100, false).Remaining, "-1000 armor: double damage");
            Eq(100, ClassDefenseCalculator.ApplyIncoming(Foe(500), 100, true).Remaining, "pierce ignores positive armor");
            Eq(110, ClassDefenseCalculator.ApplyIncoming(Foe(-10), 100, true).Remaining, "pierce keeps negative armor");

            var stance = Foe(900);
            stance.StandingBlockPercent = 1.5;
            Eq(1, ClassDefenseCalculator.ApplyIncoming(stance, 100, false).Remaining, "stance alone never reaches immunity");
            var negative = Foe(-10);
            negative.StandingBlockPercent = 0;
            Eq(110, ClassDefenseCalculator.ApplyIncoming(negative, 100, false).Remaining, "stance leaves negative armor alone");

            var exposed = Foe(0);
            exposed.ExposeStacks = 1;
            exposed.ExposeTurns = 3;
            Eq(110, ClassDefenseCalculator.ApplyIncoming(exposed, 100, false).Remaining, "one Expose = -10 armor");
            var hardened = Foe(0);
            hardened.HardenStacks = 1;
            hardened.HardenTurns = 3;
            Eq(90, ClassDefenseCalculator.ApplyIncoming(hardened, 100, false).Remaining, "one Harden = +10 armor");
        }

        private static void Wear()
        {
            Eq(0, ArmorWear.LossFor(0), "nothing reduced, nothing lost");
            Eq(0, ArmorWear.LossFor(-10), "armor that added damage loses nothing");
            Eq(1, ArmorWear.LossFor(1), "at least 1");
            Eq(1, ArmorWear.LossFor(19), "10% rounded down");
            Eq(10, ArmorWear.LossFor(100), "10% of 100");

            var hero = TestDataBuilders.Character().WithName("Worn").WithLevel(1).Build();
            hero.EquipItem(new ChestItem("Plate", 1, 10), "body");
            int full = hero.GetMaxArmor();
            Eq(1, ArmorWear.Apply(hero, 10), "100 hit at 10%: lose 1");
            Eq(full - 1, hero.GetMaxArmor(), "armor is 1 lower");
            hero.ClearEncounterTempEffects();
            Eq(full - 1, hero.GetMaxArmor(), "the next fight keeps the wear");
            ArmorWear.Apply(hero, 100000);
            Eq(0, hero.GetMaxArmor(), "wear stops at 0");
            hero.AcidArmorReduction = 5;
            Eq(-5, hero.GetMaxArmor(), "acid still goes below 0");
            Eq(0, ArmorWear.Apply(hero, 50), "no armor left to wear");
            hero.ClearDungeonRunTempEffects();
            Eq(0, hero.ArmorWear, "a new dungeon repairs it");

            var immune = Foe(1000);
            ArmorWear.Apply(immune, ClassDefenseCalculator.ApplyIncoming(immune, 100, false).ReducedAmount);
            Eq(990, immune.GetMaxArmor(), "a fully blocked 100 hit still costs 10");
        }

        private static void LiveWear()
        {
            var attacker = TestDataBuilders.Character().WithName("Swinger").WithLevel(1).Build();
            attacker.EquipItem(new WeaponItem("TestSword", 1, 200), "weapon");
            var foe = Foe(100);
            var action = new Action
            {
                Name = "Triple",
                Type = ActionType.Attack,
                DamageMultiplier = 1.0,
                Target = TargetType.SingleTarget,
                Advanced = new AdvancedMechanicsProperties { MultiHitCount = 3 }
            };
            int reduced = 0;
            for (int hit = 0; hit < 3; hit++)
            {
                CombatCalculator.CalculateDamage(attacker, foe, action, 1.0, 0, 10, true, null, 10, hit);
                reduced += DamageCalculator.LastArmorReduced;
            }
            Eq(100, foe.GetMaxArmor(), "calculating damage wears nothing");
            MultiHitProcessor.ProcessMultiHit(attacker, foe, action, 1.0, 10, 10, 0, 10, null, 0, null, 10);
            TestBase.AssertTrue(reduced > 0, "the swing was reduced", ref _run, ref _pass, ref _fail);
            Eq(100 - Math.Min(100, ArmorWear.LossFor(reduced)), foe.GetMaxArmor(), "a multi-hit wears once for its total");
            string footer = ClassDefenseCalculator.FormatCombatFooter(foe, pierce: false);
            TestBase.AssertTrue(footer == $"reduction: 50%, armor -{foe.ArmorWear}", $"the log shows the hit's reduction and wear: {footer}", ref _run, ref _pass, ref _fail);
            TestBase.AssertTrue(ClassDefenseCalculator.FormatArmor(foe) == $"{foe.GetMaxArmor()}/100", "panels show current/full", ref _run, ref _pass, ref _fail);
        }

        private static void LateGear()
        {
            var scaling = new EquipmentScalingConfig { ArmorMultiplier = 1, ArmorLatePerItemLevel = 0.5, ArmorLateStartLevel = 60 };
            Eq(10, scaling.ScalePieceArmor(10, ItemType.Chest, 60), "no late armor at item level 60");
            Eq(30, scaling.ScalePieceArmor(10, ItemType.Chest, 100), "item level 100: 40 levels x 0.5");
            Eq(20, scaling.LatePieceArmor(ItemType.Chest, 100), "the late part alone");
            var plain = new EquipmentScalingConfig { ArmorMultiplier = 1 };
            Eq(37, plain.ScalePieceArmor(37, ItemType.Chest, 100, 5), "with the armor knobs off, listed armor is the base armor");
        }

        private static void SaveConversion()
        {
            var old = new ChestItem("Old Plate", 3, 60) { DefenseRolled = true };
            SaveMigrations.ArmorScale(old);
            Eq(20, old.Armor, "rolled armor becomes a third");
            SaveMigrations.ArmorScale(old);
            Eq(20, old.Armor, "and converts only once");
            var json = System.Text.Json.JsonSerializer.Serialize(old);
            TestBase.AssertTrue(json.Contains("\"armorRescaled\":true"), "the marker is saved", ref _run, ref _pass, ref _fail);
            var catalog = new ChestItem("Catalog Plate", 3, 60);
            SaveMigrations.ArmorScale(catalog);
            Eq(60, catalog.Armor, "unrolled armor scales when read, not here");
        }
    }
}
