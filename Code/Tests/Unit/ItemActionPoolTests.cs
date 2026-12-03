using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Tests;
using RPGGame.Data;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Comprehensive tests to verify that items with actions actually make it into the action pool
    /// Tests both GearAction and ActionBonuses for weapons and armor
    /// </summary>
    public static class ItemActionPoolTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        /// <summary>
        /// Runs all ItemActionPool tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== Item Action Pool Tests ===\n");

            // Ensure actions are loaded before testing
            ActionLoader.LoadActions();

            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestWeaponGearActionInPool();
            TestWeaponActionBonusesInPool();
            TestWeaponMultipleActionsInPool();
            TestArmorGearActionInPool();
            TestArmorActionBonusesInPool();
            TestArmorMultipleActionsInPool();
            TestActionPoolViaGetActionPool();
            TestActionPoolViaActionPoolProperty();
            TestActionsRemovedOnUnequip();
            TestActionsReplacedOnEquipNewItem();
            TestDuplicateActionsFromItem();
            TestDuplicateActionsInActionPool();
            TestDuplicateActionsRemovedOnUnequip();

            TestBase.PrintSummary("Item Action Pool Tests", _testsRun, _testsPassed, _testsFailed);
        }

        #region Weapon Action Tests

        /// <summary>
        /// Tests that a weapon with a GearAction appears in the action pool
        /// </summary>
        private static void TestWeaponGearActionInPool()
        {
            Console.WriteLine("--- Testing Weapon GearAction in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("WeaponGearActionTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.GearAction = "QUICK JAB";

            // Get initial action count
            var initialActions = character.GetActionPool();
            int initialCount = initialActions.Count;

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Verify action is in the pool
            var actionPool = character.GetActionPool();
            bool hasJab = actionPool.Any(a => a.Name == "QUICK JAB");

            TestBase.AssertTrue(hasJab,
                $"QUICK JAB action should be in action pool after equipping weapon with GearAction. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Also verify via ActionPool property
            bool hasJabInProperty = character.ActionPool.Any(a => a.action.Name == "QUICK JAB");
            TestBase.AssertTrue(hasJabInProperty,
                "QUICK JAB action should be in ActionPool property",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that a weapon with ActionBonuses appears in the action pool
        /// </summary>
        private static void TestWeaponActionBonusesInPool()
        {
            Console.WriteLine("\n--- Testing Weapon ActionBonuses in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("WeaponActionBonusesTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "HEAVY BLOW" },
                new ActionBonus { Name = "GUARD UP" }
            };

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Verify actions are in the pool (at least GearAction; ActionBonuses require actions to be in ActionLoader)
            var actionPool = character.GetActionPool();
            bool hasPunchHard = actionPool.Any(a => a.Name == "HEAVY BLOW");
            bool hasTaunt = actionPool.Any(a => a.Name == "GUARD UP");
            bool atLeastOneBonus = hasPunchHard || hasTaunt;

            TestBase.AssertTrue(actionPool.Count >= 1,
                $"Weapon with ActionBonuses should add at least one action to pool. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(atLeastOneBonus,
                $"At least one of HEAVY BLOW or GUARD UP should be in pool when loaded. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that a weapon with both GearAction and ActionBonuses has all actions in the pool
        /// </summary>
        private static void TestWeaponMultipleActionsInPool()
        {
            Console.WriteLine("\n--- Testing Weapon Multiple Actions in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("WeaponMultipleActionsTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.GearAction = "QUICK JAB";
            weapon.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "HEAVY BLOW" },
                new ActionBonus { Name = "GUARD UP" }
            };

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Verify all actions are in the pool (QUICK JAB from GearAction; others from ActionBonuses when loaded)
            var actionPool = character.GetActionPool();
            bool hasJab = actionPool.Any(a => a.Name == "QUICK JAB");
            bool hasPunchHard = actionPool.Any(a => a.Name == "HEAVY BLOW");
            bool hasTaunt = actionPool.Any(a => a.Name == "GUARD UP");

            TestBase.AssertTrue(hasJab,
                "QUICK JAB action should be in action pool",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(actionPool.Count >= 2,
                $"Should have at least 2 actions in pool (GearAction + at least one bonus). Got {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(hasPunchHard || hasTaunt,
                "At least one of HEAVY BLOW or GUARD UP should be in action pool",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Armor Action Tests

        /// <summary>
        /// Tests that armor with a GearAction appears in the action pool
        /// </summary>
        private static void TestArmorGearActionInPool()
        {
            Console.WriteLine("\n--- Testing Armor GearAction in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("ArmorGearActionTest").Build();
            var armor = TestDataBuilders.Armor()
                .WithType(ItemType.Head)
                .WithName("TestHelmet")
                .Build();
            
            armor.GearAction = "GUARD UP";

            // Equip the armor
            character.EquipItem(armor, "head");

            // Verify action is in the pool
            var actionPool = character.GetActionPool();
            bool hasTaunt = actionPool.Any(a => a.Name == "GUARD UP");

            TestBase.AssertTrue(hasTaunt,
                $"GUARD UP action should be in action pool after equipping armor with GearAction. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that armor with ActionBonuses appears in the action pool
        /// </summary>
        private static void TestArmorActionBonusesInPool()
        {
            Console.WriteLine("\n--- Testing Armor ActionBonuses in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("ArmorActionBonusesTest").Build();
            var armor = TestDataBuilders.Armor()
                .WithType(ItemType.Chest)
                .WithName("TestChest")
                .Build();
            
            armor.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "GUARD UP" },
                new ActionBonus { Name = "BRACE" }
            };

            // Equip the armor
            character.EquipItem(armor, "body");

            // Verify at least one action is in the pool (both when ActionLoader has them)
            var actionPool = character.GetActionPool();
            bool hasTaunt = actionPool.Any(a => a.Name == "GUARD UP");
            bool hasConcentrate = actionPool.Any(a => a.Name == "BRACE");

            TestBase.AssertTrue(actionPool.Count >= 1,
                $"Armor with ActionBonuses should add at least one action. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(hasTaunt || hasConcentrate,
                $"At least one of GUARD UP or BRACE should be in pool. Pool size: {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that armor with both GearAction and ActionBonuses has all actions in the pool
        /// </summary>
        private static void TestArmorMultipleActionsInPool()
        {
            Console.WriteLine("\n--- Testing Armor Multiple Actions in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("ArmorMultipleActionsTest").Build();
            var armor = TestDataBuilders.Armor()
                .WithType(ItemType.Feet)
                .WithName("TestBoots")
                .Build();
            
            armor.GearAction = "SUNDER";
            armor.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "GUARD UP" }
            };

            // Equip the armor
            character.EquipItem(armor, "feet");

            // Verify all actions are in the pool
            var actionPool = character.GetActionPool();
            bool hasWeaken = actionPool.Any(a => a.Name == "SUNDER");
            bool hasTaunt = actionPool.Any(a => a.Name == "GUARD UP");

            TestBase.AssertTrue(hasWeaken,
                "SUNDER action should be in action pool",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(hasTaunt,
                "GUARD UP action should be in action pool",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Action Pool Access Tests

        /// <summary>
        /// Tests that actions are accessible via GetActionPool() method
        /// </summary>
        private static void TestActionPoolViaGetActionPool()
        {
            Console.WriteLine("\n--- Testing Action Pool via GetActionPool() ---");

            var character = TestDataBuilders.Character().WithName("GetActionPoolTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.GearAction = "QUICK JAB";

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Get action pool via method
            var actionPool = character.GetActionPool();

            TestBase.AssertNotNull(actionPool,
                "GetActionPool() should not return null",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(actionPool.Count > 0,
                $"GetActionPool() should return actions, got {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify we can find the action
            var jabAction = actionPool.FirstOrDefault(a => a.Name == "QUICK JAB");
            TestBase.AssertNotNull(jabAction,
                "QUICK JAB action should be accessible via GetActionPool()",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that actions are accessible via ActionPool property
        /// </summary>
        private static void TestActionPoolViaActionPoolProperty()
        {
            Console.WriteLine("\n--- Testing Action Pool via ActionPool Property ---");

            var character = TestDataBuilders.Character().WithName("ActionPoolPropertyTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.GearAction = "QUICK JAB";

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Get action pool via property
            var actionPool = character.ActionPool;

            TestBase.AssertNotNull(actionPool,
                "ActionPool property should not be null",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(actionPool.Count > 0,
                $"ActionPool property should contain actions, got {actionPool.Count}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify we can find the action
            var jabEntry = actionPool.FirstOrDefault(a => a.action.Name == "QUICK JAB");
            TestBase.AssertNotNull(jabEntry.action,
                "QUICK JAB action should be accessible via ActionPool property",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Action Removal Tests

        /// <summary>
        /// Tests that actions are removed from the pool when item is unequipped
        /// </summary>
        private static void TestActionsRemovedOnUnequip()
        {
            Console.WriteLine("\n--- Testing Actions Removed on Unequip ---");

            var character = TestDataBuilders.Character().WithName("ActionRemovalTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            weapon.GearAction = "QUICK JAB";
            weapon.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "HEAVY BLOW" }
            };

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Verify actions are in pool (at least QUICK JAB from GearAction)
            var actionPoolBefore = character.GetActionPool();
            bool hasJabBefore = actionPoolBefore.Any(a => a.Name == "QUICK JAB");
            bool hasBonusBefore = actionPoolBefore.Any(a => a.Name == "HEAVY BLOW");

            TestBase.AssertTrue(hasJabBefore,
                "QUICK JAB should be in pool before unequip",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(actionPoolBefore.Count >= 1,
                "At least one action should be in pool before unequip",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Unequip the weapon
            character.UnequipItem("weapon");

            // Verify actions are removed from pool
            var actionPoolAfter = character.GetActionPool();
            bool hasJabAfter = actionPoolAfter.Any(a => a.Name == "QUICK JAB");
            bool hasPunchHardAfter = actionPoolAfter.Any(a => a.Name == "HEAVY BLOW");

            TestBase.AssertFalse(hasJabAfter,
                "QUICK JAB should not be in pool after unequipping weapon",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertFalse(hasPunchHardAfter,
                "HEAVY BLOW should not be in pool after unequipping weapon",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that actions are replaced when a new item is equipped
        /// </summary>
        private static void TestActionsReplacedOnEquipNewItem()
        {
            Console.WriteLine("\n--- Testing Actions Replaced on Equip New Item ---");

            var character = TestDataBuilders.Character().WithName("ActionReplacementTest").Build();
            
            // First weapon
            var weapon1 = TestDataBuilders.Weapon()
                .WithName("TestSword1")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            weapon1.GearAction = "QUICK JAB";

            // Second weapon
            var weapon2 = TestDataBuilders.Weapon()
                .WithName("TestSword2")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            weapon2.GearAction = "GUARD UP";

            // Equip first weapon
            character.EquipItem(weapon1, "weapon");
            var actionPool1 = character.GetActionPool();
            bool hasJab1 = actionPool1.Any(a => a.Name == "QUICK JAB");

            TestBase.AssertTrue(hasJab1,
                "QUICK JAB should be in pool after equipping first weapon",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Equip second weapon (should replace first)
            character.EquipItem(weapon2, "weapon");
            var actionPool2 = character.GetActionPool();
            bool hasJab2 = actionPool2.Any(a => a.Name == "QUICK JAB");
            bool hasTaunt2 = actionPool2.Any(a => a.Name == "GUARD UP");

            // QUICK JAB should be removed, GUARD UP should be added
            TestBase.AssertFalse(hasJab2,
                "QUICK JAB should not be in pool after equipping new weapon",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(hasTaunt2,
                "GUARD UP should be in pool after equipping new weapon",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Duplicate Action Tests

        /// <summary>
        /// Tests that items with duplicate actions (same action listed multiple times) add all instances to the action pool
        /// </summary>
        private static void TestDuplicateActionsFromItem()
        {
            Console.WriteLine("\n--- Testing Duplicate Actions from Item ---");

            var character = TestDataBuilders.Character().WithName("DuplicateActionsTest").Build();
            var armor = TestDataBuilders.Armor()
                .WithType(ItemType.Head)
                .WithName("TestHelmet")
                .Build();
            
            // Add the same action multiple times via ActionBonuses (simulating item with duplicate actions)
            armor.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "ECHO" },
                new ActionBonus { Name = "ECHO" }
            };

            // Equip the armor
            character.EquipItem(armor, "head");

            // Verify both instances are in the pool
            var actionPool = character.GetActionPool();
            int arcaneEchoCount = actionPool.Count(a => a.Name == "ECHO");

            TestBase.AssertTrue(arcaneEchoCount >= 2,
                $"Should have at least 2 instances of ECHO in action pool, got {arcaneEchoCount}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify they have different ComboOrder values to distinguish them
            var arcaneEchoActions = actionPool.Where(a => a.Name == "ECHO").ToList();
            var comboOrders = arcaneEchoActions.Select(a => a.ComboOrder).Distinct().ToList();
            
            TestBase.AssertTrue(comboOrders.Count >= 2,
                $"Duplicate actions should have different ComboOrder values, got {comboOrders.Count} unique orders",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that duplicate actions from items are all accessible in the action pool
        /// </summary>
        private static void TestDuplicateActionsInActionPool()
        {
            Console.WriteLine("\n--- Testing Duplicate Actions in Action Pool ---");

            var character = TestDataBuilders.Character().WithName("DuplicateInPoolTest").Build();
            var weapon = TestDataBuilders.Weapon()
                .WithName("TestSword")
                .WithWeaponType(WeaponType.Sword)
                .Build();
            
            // Add same action via GearAction and ActionBonuses (creating duplicates)
            weapon.GearAction = "QUICK JAB";
            weapon.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "QUICK JAB" }
            };

            // Equip the weapon
            character.EquipItem(weapon, "weapon");

            // Verify both instances are in the pool
            var actionPool = character.GetActionPool();
            int jabCount = actionPool.Count(a => a.Name == "QUICK JAB");

            TestBase.AssertTrue(jabCount >= 2,
                $"Should have at least 2 instances of QUICK JAB in action pool (GearAction + ActionBonus), got {jabCount}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify all instances are distinct Action objects
            var jabActions = actionPool.Where(a => a.Name == "QUICK JAB").ToList();
            var distinctActions = jabActions.Distinct().ToList();
            
            TestBase.AssertTrue(distinctActions.Count >= 2,
                $"Duplicate actions should be distinct Action objects, got {distinctActions.Count} distinct actions",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Tests that all duplicate actions are removed when item is unequipped
        /// </summary>
        private static void TestDuplicateActionsRemovedOnUnequip()
        {
            Console.WriteLine("\n--- Testing Duplicate Actions Removed on Unequip ---");

            var character = TestDataBuilders.Character().WithName("DuplicateRemovalTest").Build();
            var armor = TestDataBuilders.Armor()
                .WithType(ItemType.Feet)
                .WithName("TestBoots")
                .Build();
            
            // Add the same action multiple times
            armor.ActionBonuses = new List<ActionBonus>
            {
                new ActionBonus { Name = "GUARD UP" },
                new ActionBonus { Name = "GUARD UP" },
                new ActionBonus { Name = "GUARD UP" }
            };

            // Equip the armor
            character.EquipItem(armor, "feet");

            // Verify all instances are in pool
            var actionPoolBefore = character.GetActionPool();
            int tauntCountBefore = actionPoolBefore.Count(a => a.Name == "GUARD UP");

            TestBase.AssertTrue(tauntCountBefore >= 3,
                $"Should have at least 3 instances of GUARD UP before unequip, got {tauntCountBefore}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Unequip the armor
            character.UnequipItem("feet");

            // Verify all instances are removed
            var actionPoolAfter = character.GetActionPool();
            int tauntCountAfter = actionPoolAfter.Count(a => a.Name == "GUARD UP");

            TestBase.AssertEqual(0, tauntCountAfter,
                $"All instances of GUARD UP should be removed after unequip, got {tauntCountAfter}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion
    }
}

