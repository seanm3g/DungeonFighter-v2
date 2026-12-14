using System;
using System.Linq;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// Overnight build pass (2026-10-12): enemy mechanic kits, DoT mod mapping, SPEED_MOD reaching swing time,
    /// percent converts, take-hit-only minting, speed overflow and INT potency.
    /// </summary>
    public static class BuildGlueTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== BuildGlue Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            TestEnemyKitKeepsFlavorName();
            TestUnknownEnemyKitIsNull();
            TestKitSlotNamesMatchTheirTemplate();
            TestDotModEffectNames();
            TestLastSwingSpeedModIsTakenOnce();
            TestSpeedOverflowTurnsIntoDamage();
            TestIntelligenceAmp();
            TestRepeatedStripActionAdvancesFromItsOwnSlot();
            TestStripReplacementAdvancesFromReplacedSlot();
            TestComboSlotCapByLevel();
            TestComboSlotFloorByLevel();
            TestDungeonFightCap();

            TestBase.PrintSummary("BuildGlue Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestEnemyKitKeepsFlavorName()
        {
            EnemyActionCatalog.Reload();
            string? template = EnemyActionCatalog.ResolveTemplateName("POISON BITE");
            TestBase.AssertEqual("ENEMY VENOM", template, "POISON BITE resolves to the Venom kit",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            var action = EnemyActionCatalog.TryCreate("POISON BITE");
            TestBase.AssertNotNull(action, "kit action is created", ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (action == null) return;
            TestBase.AssertEqual("POISON BITE", action.Name, "kit action keeps the flavor name",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            // Kits apply DoTs through trigger bundles (sheet DoT columns are item-only): a connect poisons the hero.
            var foe = TestDataBuilders.Enemy().WithName("VenomFoe").Build();
            var hero = TestDataBuilders.Character().WithName("VenomHero").Build();
            var hit = new CombatEvent(CombatEventType.ActionHit, foe) { Target = hero, Action = action };
            RPGGame.Combat.Rules.ActionRules.Dispatch(action, hit, foe, hero, new System.Collections.Generic.List<string>());
            TestBase.AssertTrue(hero.PoisonPercentOfMaxHealth > 0, "Venom kit poisons the hero on connect",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestUnknownEnemyKitIsNull()
        {
            TestBase.AssertNull(EnemyActionCatalog.TryCreate("NOT A REAL ENEMY MOVE"), "unknown flavor name has no kit",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// A signature kit slot keeps its flavor name, so the name must alias to the same template the slot runs
        /// ("Bark Fortify" running Rend read as a harden that never came). Also keeps kits-off play on the same mechanics.
        /// </summary>
        private static void TestKitSlotNamesMatchTheirTemplate()
        {
            EnemyActionCatalog.Reload();
            EnemyLoader.LoadEnemies();
            var mismatches = new System.Collections.Generic.List<string>();
            foreach (var data in EnemyLoader.GetAllEnemyData())
            {
                if (data.Kit == null) continue;
                for (int slot = 0; slot < data.Kit.Count && slot < data.Actions.Count; slot++)
                {
                    string? aliased = EnemyActionCatalog.ResolveTemplateName(data.Actions[slot]);
                    if (!string.Equals(aliased, data.Kit[slot], StringComparison.OrdinalIgnoreCase))
                        mismatches.Add($"{data.Name}: {data.Actions[slot]} -> {aliased ?? "none"}, kit {data.Kit[slot]}");
                }
            }
            TestBase.AssertTrue(mismatches.Count == 0,
                "every kit slot's action name aliases to its kit template" + (mismatches.Count > 0 ? ": " + string.Join("; ", mismatches.Take(5)) : ""),
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestDotModEffectNames()
        {
            TestBase.AssertEqual("weaponBurn", CombatEffectsSimplified.NormalizeWeaponDotEffect("BURN"), "BURN maps to weaponBurn",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("weaponPoison", CombatEffectsSimplified.NormalizeWeaponDotEffect("Poison"), "POISON maps to weaponPoison",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("weaponBleed", CombatEffectsSimplified.NormalizeWeaponDotEffect("weaponBleed"), "weaponBleed unchanged",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("DAMAGE", CombatEffectsSimplified.NormalizeWeaponDotEffect("DAMAGE"), "other effects unchanged",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestLastSwingSpeedModIsTakenOnce()
        {
            var hero = TestDataBuilders.Character().WithName("SpeedHero").Build();
            hero.Effects.LastSwingSpeedModPercent = 20;
            TestBase.AssertTrue(Math.Abs(hero.Effects.TakeLastSwingSpeedModPercent() - 20) < 1e-9, "swing speed mod is read",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(Math.Abs(hero.Effects.TakeLastSwingSpeedModPercent()) < 1e-9, "and only once",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static Character HeroWithMaterial(string name, string material, int pieces)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(WeaponType.Mace).Build();
            var slots = new Item?[] { hero.Equipment.Weapon, hero.Equipment.Head, hero.Equipment.Body, hero.Equipment.Legs, hero.Equipment.Feet };
            for (int i = 0; i < pieces && i < slots.Length; i++)
                if (slots[i] != null)
                    slots[i]!.Material = material;
            return hero;
        }

        private static void TestSpeedOverflowTurnsIntoDamage()
        {
            var combat = GameConfiguration.Instance.Combat;
            double oldEff = combat.SpeedOverflowDamageEfficiency;
            double oldMin = combat.MinimumAttackTime;
            try
            {
                var hero = TestDataBuilders.Character().WithName("FastHero").Build();
                combat.SpeedOverflowDamageEfficiency = 0;
                TestBase.AssertTrue(Math.Abs(SpeedCalculator.GetSpeedOverflowDamageMultiplier(hero) - 1.0) < 1e-9, "overflow off = 1.0",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                combat.SpeedOverflowDamageEfficiency = 1.0;
                combat.MinimumAttackTime = 1000;
                TestBase.AssertTrue(SpeedCalculator.GetSpeedOverflowDamageMultiplier(hero) > 1.0, "swing below the floor becomes damage",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                var foe = TestDataBuilders.Enemy().WithName("FastFoe").Build();
                TestBase.AssertTrue(Math.Abs(SpeedCalculator.GetSpeedOverflowDamageMultiplier(foe) - 1.0) < 1e-9, "enemies get no overflow",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                combat.SpeedOverflowDamageEfficiency = oldEff;
                combat.MinimumAttackTime = oldMin;
            }
        }

        private static void TestIntelligenceAmp()
        {
            var combat = GameConfiguration.Instance.Combat;
            double old = combat.IntelligenceAmpPerPoint;
            // Rebuild 1.3 (D2.3) switched INT potency off; this covers the legacy path behind the switch.
            bool oldSingle = GameConfiguration.Instance.ComboSystem.SingleAmpFormula;
            GameConfiguration.Instance.ComboSystem.SingleAmpFormula = false;
            try
            {
                var hero = TestDataBuilders.Character().WithName("IntHero").Build();
                combat.IntelligenceAmpPerPoint = 0;
                TestBase.AssertTrue(Math.Abs(hero.GetIntelligenceAmpMultiplier() - 1.0) < 1e-9, "INT potency off = 1.0",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                combat.IntelligenceAmpPerPoint = 0.01;
                double expected = 1.0 + hero.GetEffectiveIntelligence() * 0.01;
                TestBase.AssertTrue(Math.Abs(hero.GetIntelligenceAmpMultiplier() - expected) < 1e-9, "INT potency = 1 + INT x rate",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                hero.Stats.Intelligence = 400;
                TestBase.AssertTrue(Math.Abs(hero.GetIntelligenceAmpMultiplier() - (1.0 + hero.GetEffectiveIntelligence() * 0.01)) < 1e-9,
                    "INT has no cap (removed 2026-11-18)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                GameConfiguration.Instance.ComboSystem.SingleAmpFormula = oldSingle;
                combat.IntelligenceAmpPerPoint = old;
            }
        }

        private static Character HeroWithStrip(string name, params string[] actions)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            hero.ActionLabActionSlotBonus = actions.Length; // base strip is 1 slot
            for (int i = 0; i < actions.Length; i++)
                hero.AddToCombo(new Action(actions[i], comboOrder: i + 1, damageMultiplier: 1.0, length: 1.0, isComboAction: true));
            return hero;
        }

        private static void TestRepeatedStripActionAdvancesFromItsOwnSlot()
        {
            // STAB > MISDIRECT > EXPOSE > STAB > STAB: the slot-3 STAB must hand off to slot 4, not jump back to slot 1.
            var hero = HeroWithStrip("RepeatHero", "GLUE STAB", "GLUE MIS", "GLUE EXPOSE", "GLUE STAB", "GLUE STAB");
            var strip = hero.GetComboActions();
            TestBase.AssertEqual(5, strip.Count, "test strip has 5 slots", ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (strip.Count != 5) return;
            hero.ComboStep = 3;
            hero.IncrementComboStep(strip[3]);
            TestBase.AssertEqual(4, hero.ComboStep % 5, "repeated action advances from its own slot (3 -> 4)",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestStripReplacementAdvancesFromReplacedSlot()
        {
            // MISDIRECT turns the EXPOSE swing (slot 2) into STAB (which sits at slot 0): the strip continues at slot 3.
            var hero = HeroWithStrip("ReplaceHero", "GLUE STAB", "GLUE MIS", "GLUE EXPOSE", "GLUE NICK");
            var strip = hero.GetComboActions();
            if (strip.Count != 4)
            {
                TestBase.AssertEqual(4, strip.Count, "test strip has 4 slots", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }
            hero.ComboStep = 2;
            hero.ReplacedStripSlot = 2;
            hero.IncrementComboStep(strip[0]);
            TestBase.AssertEqual(3, hero.ComboStep % 4, "replaced swing advances from the replaced slot (2 -> 3)",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(hero.ReplacedStripSlot == null, "replaced slot is used once",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestComboSlotCapByLevel()
        {
            var loot = GameConfiguration.Instance.LootSystem;
            var old = loot.ComboSlotCapByLevel;
            try
            {
                loot.ComboSlotCapByLevel = new System.Collections.Generic.List<int[]> { new[] { 1, 1 }, new[] { 10, 3 } };
                TestBase.AssertEqual(1, loot.GetComboSlotCapForLevel(1), "L1 cap is 1", ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertEqual(1, loot.GetComboSlotCapForLevel(9), "L9 keeps the L1 cap", ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertEqual(3, loot.GetComboSlotCapForLevel(40), "L40 uses the L10 anchor", ref _testsRun, ref _testsPassed, ref _testsFailed);
                var hero = TestDataBuilders.Character().WithName("CapHero").WithLevel(1).Build();
                hero.Equipment.Feet = new FeetItem("SlotBoots", 1, 1) { ExtraActionSlots = 3 };
                TestBase.AssertEqual(4, ComboSequenceMaxHelper.GetEffectiveMax(hero), "gear slots bypass the level cap",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                hero.ActionLabActionSlotBonus = 2;
                TestBase.AssertEqual(6, ComboSequenceMaxHelper.GetEffectiveMax(hero), "lab sandbox slots bypass the cap",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                hero.Equipment.Feet = null;
                hero.ActionLabActionSlotBonus = 0;
                TestBase.AssertEqual(1, ComboSequenceMaxHelper.GetEffectiveMax(hero), "base slots respect the level cap",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                loot.ComboSlotCapByLevel = old;
            }
        }

        private static void TestComboSlotFloorByLevel()
        {
            var loot = GameConfiguration.Instance.LootSystem;
            var old = loot.ComboSlotFloorByLevel;
            try
            {
                loot.ComboSlotFloorByLevel = new System.Collections.Generic.List<int[]> { new[] { 2, 2 } };
                var hero = TestDataBuilders.Character().WithName("FloorHero").WithLevel(1).Build();
                hero.Equipment.Weapon = null;
                TestBase.AssertEqual(1, ComboSequenceMaxHelper.GetEffectiveMax(hero), "L1: one slot",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                hero.Level = 2;
                TestBase.AssertEqual(2, ComboSequenceMaxHelper.GetEffectiveMax(hero), "L2: two slots",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                hero.Equipment.Feet = new FeetItem("SlotBoots", 1, 1) { ExtraActionSlots = 1 };
                TestBase.AssertEqual(3, ComboSequenceMaxHelper.GetEffectiveMax(hero), "gear slots add on top of the floor",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                loot.ComboSlotFloorByLevel = old;
            }
        }

        private static void TestDungeonFightCap()
        {
            var scaling = new DungeonScalingConfig
            {
                MaxFightsBands = new System.Collections.Generic.List<CurveBand> { new CurveBand { From = 1, To = 1, Multiplier = 2 } }
            };
            TestBase.AssertEqual(2, scaling.GetMaxFights(1), "L1 caps at 2 fights", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(0, scaling.GetMaxFights(2), "L2 has no cap", ref _testsRun, ref _testsPassed, ref _testsFailed);

            RPGGame.Environment Room(int enemies)
            {
                var room = new RPGGame.Environment("Room", "A room.", isHostile: true, theme: "Forest");
                for (int i = 0; i < enemies; i++)
                    room.GetEnemies().Add(TestDataBuilders.Enemy().WithName($"Foe{i}").Build());
                return room;
            }
            // A Crowded first room (2 enemies) + the boss room: the first room drops its extra enemy.
            var rooms = new System.Collections.Generic.List<RPGGame.Environment> { Room(2), Room(1) };
            Dungeon.CapFights(rooms, 2);
            TestBase.AssertEqual(1, rooms[0].GetEnemies().Count, "extra enemy dropped from the first room", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1, rooms[1].GetEnemies().Count, "boss room keeps its enemy", ref _testsRun, ref _testsPassed, ref _testsFailed);
            rooms = new System.Collections.Generic.List<RPGGame.Environment> { Room(1), Room(1), Room(1) };
            Dungeon.CapFights(rooms, 2);
            TestBase.AssertEqual(2, rooms.Sum(r => r.GetEnemies().Count), "three rooms trim to two fights", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1, rooms[2].GetEnemies().Count, "the boss is kept", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
