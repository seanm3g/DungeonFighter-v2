using System;
using RPGGame;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Entity
{
    public static class ComboSequenceMaxHelperTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            // Rules under test use fixed numbers; keep the active balance patch out of them.
            using var codeDefaults = RPGGame.Tests.TestConfigScope.CodeDefaults();
            Console.WriteLine("=== ComboSequenceMaxHelper Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            TestEffectiveMaxBasePlusEquippedExtraSlots();
            TestClassTiersAddNoSlots();
            TestWeaponTierSetsStripLength();
            TestLevelCapNoLongerApplies();
            TestEffectiveMaxIncludesActionLabBonus();
            TestTrimRemovesNonRequiredWhenOverCap();

            TestBase.PrintSummary("ComboSequenceMaxHelper Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestEffectiveMaxBasePlusEquippedExtraSlots()
        {
            Console.WriteLine("--- Testing GetEffectiveMax base + equipped extra slots ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            try
            {
                cfg.LootSystem = new LootSystemConfig
                {
                    ComboSequenceBaseMax = 2,
                    ComboSequenceAbsoluteMax = 6
                };

                var c = TestDataBuilders.Character().WithName("CapTest").Build();
                TestBase.AssertEqual(2, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "no gear", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Feet = new FeetItem("Boots", 1, 1) { ExtraActionSlots = 2 };
                TestBase.AssertEqual(4, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "base 2 + 2 feet", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Body = new ChestItem("Vest", 1, 1) { ExtraActionSlots = 1 };
                TestBase.AssertEqual(5, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "feet + chest catalog slots", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Feet = new FeetItem("Boots", 1, 1) { ExtraActionSlots = 10 };
                c.Equipment.Body = null;
                TestBase.AssertEqual(12, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "no ceiling: base 2 + 10 feet (AbsoluteMax 6 ignored)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
            }
        }

        private static void TestClassTiersAddNoSlots()
        {
            Console.WriteLine("\n--- Testing class tiers add no strip slots (weapon sets length) ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            var backupClassPresentation = cfg.ClassPresentation;
            try
            {
                cfg.LootSystem = new LootSystemConfig { ComboSequenceBaseMax = 1 };
                cfg.ClassPresentation = new ClassPresentationConfig { TierThresholds = new[] { 2, 4, 6, 8 } };

                var c = TestDataBuilders.Character().WithName("ClassSlotTest").Build();
                c.Progression.WarriorPoints = 4;
                c.Progression.RoguePoints = 2;
                TestBase.AssertEqual(1, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "class tiers do not lengthen the strip", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
                cfg.ClassPresentation = backupClassPresentation;
            }
        }

        private static void TestWeaponTierSetsStripLength()
        {
            Console.WriteLine("\n--- Testing weapon tier sets strip length ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            try
            {
                cfg.LootSystem = new LootSystemConfig { ComboSequenceBaseMax = 1, ComboSlotsPerWeaponTier = 1 };

                var c = TestDataBuilders.Character().WithName("WeaponSlotTest").Build();
                TestBase.AssertEqual(1, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "no weapon: 1", ref _testsRun, ref _testsPassed, ref _testsFailed);

                var starter = new WeaponItem("Stick", 1, 5, 0.5, WeaponType.Wand);
                starter.Tags.Add("starter");
                c.Equipment.Weapon = starter;
                TestBase.AssertEqual(1, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "starter weapon: 1 (no Wand bonus)", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Weapon = new WeaponItem("Sword", 1, 5, 0.5, WeaponType.Sword);
                TestBase.AssertEqual(2, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "tier 1 weapon: 2", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Weapon = new WeaponItem("Wand", 3, 5, 0.5, WeaponType.Wand);
                TestBase.AssertEqual(4, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "tier 3 wand: 4", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.Equipment.Weapon = new WeaponItem("Blade", 5, 5, 0.5, WeaponType.Sword);
                c.Equipment.Feet = new FeetItem("Boots", 1, 1) { ExtraActionSlots = 1 };
                TestBase.AssertEqual(7, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "tier 5 weapon 6 + 1 gear slot", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
            }
        }

        private static void TestLevelCapNoLongerApplies()
        {
            Console.WriteLine("\n--- Testing comboSlotCapByLevel no longer caps hero slots ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            try
            {
                cfg.LootSystem = new LootSystemConfig
                {
                    ComboSequenceBaseMax = 1,
                    ComboSlotCapByLevel = new() { new[] { 1, 1 }, new[] { 10, 3 } }
                };

                var c = TestDataBuilders.Character().WithName("LevelCapTest").Build();
                c.Equipment.Weapon = new WeaponItem("Mace", 4, 5, 0.5, WeaponType.Mace);
                TestBase.AssertEqual(5, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "L1 hero with a tier 4 weapon gets 5", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
            }
        }

        private static void TestEffectiveMaxIncludesActionLabBonus()
        {
            Console.WriteLine("\n--- Testing GetEffectiveMax includes Action Lab slot bonus ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            try
            {
                cfg.LootSystem = new LootSystemConfig
                {
                    ComboSequenceBaseMax = 2,
                    ComboSequenceAbsoluteMax = 8
                };

                var c = TestDataBuilders.Character().WithName("LabSlotBonusTest").Build();
                TestBase.AssertEqual(2, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "no lab bonus", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.ActionLabActionSlotBonus = 3;
                TestBase.AssertEqual(5, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "base 2 + lab 3", ref _testsRun, ref _testsPassed, ref _testsFailed);

                c.ActionLabActionSlotBonus = 10;
                TestBase.AssertEqual(12, ComboSequenceMaxHelper.GetEffectiveMax(c),
                    "base 2 + lab 10, no ceiling", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
            }
        }

        private static void TestTrimRemovesNonRequiredWhenOverCap()
        {
            Console.WriteLine("\n--- Testing TrimComboSequenceToMax ---");
            var cfg = GameConfiguration.Instance;
            var backupLoot = cfg.LootSystem;
            try
            {
                cfg.LootSystem = new LootSystemConfig { ComboSequenceBaseMax = 2, ComboSequenceAbsoluteMax = 8 };

                var c = TestDataBuilders.Character().WithName("TrimTest").Build();
                var a1 = TestDataBuilders.CreateMockAction("A1");
                a1.IsComboAction = true;
                a1.ComboOrder = 1;
                c.AddAction(a1, 1.0);
                var a2 = TestDataBuilders.CreateMockAction("A2");
                a2.IsComboAction = true;
                a2.ComboOrder = 2;
                c.AddAction(a2, 1.0);
                var a3 = TestDataBuilders.CreateMockAction("A3");
                a3.IsComboAction = true;
                a3.ComboOrder = 3;
                c.AddAction(a3, 1.0);
                c.Actions.AddToCombo(a1, null);
                c.Actions.AddToCombo(a2, null);
                c.Actions.AddToCombo(a3, null);
                TestBase.AssertEqual(3, c.GetComboActions().Count, "setup 3", ref _testsRun, ref _testsPassed, ref _testsFailed);

                ComboSequenceMaxHelper.TrimComboSequenceToMax(c, 2);
                TestBase.AssertEqual(2, c.GetComboActions().Count, "trimmed to 2", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.LootSystem = backupLoot;
            }
        }
    }
}
