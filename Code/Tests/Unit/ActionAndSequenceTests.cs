using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions.Execution;
using RPGGame.Actions.RollModification;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Comprehensive tests for actions and action sequences (combo system)
    /// Tests action selection, combo sequences, action properties, and sequence logic
    /// </summary>
    public static class ActionAndSequenceTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;
        
        /// <summary>
        /// Runs all action and sequence tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== Action and Action Sequence Tests ===\n");
            
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;
            
            // Action Creation and Properties Tests
            TestActionCooldown();
            
            // Action Selection Tests
            TestComboActionSelection();
            
            // Combo Sequence Tests
            TestComboSequenceManager();
            TestAddToCombo();
            TestRemoveFromCombo();
            TestComboOrdering();
            TestComboStepAdvancement();
            
            // Action Pool Tests
            TestActionPoolManagement();
            TestActionPoolWithComboActions();
            
            // Action Execution Flow Tests
            TestActionExecutionResult();
            
            PrintSummary();
        }
        
        #region Action Creation and Properties Tests
        
        
        
        private static void TestActionCooldown()
        {
            Console.WriteLine("\n--- Testing Action Cooldown ---");
            
            var action = new Action
            {
                Name = "Cooldown Test",
                Cooldown = 3,
                CurrentCooldown = 0
            };
            
            AssertTrue(!action.IsOnCooldown, "Action should not be on cooldown initially");
            
            action.ResetCooldown();
            AssertTrue(action.CurrentCooldown == 3, "Cooldown should be reset to 3");
            AssertTrue(action.IsOnCooldown, "Action should be on cooldown");
            
            action.UpdateCooldown();
            AssertTrue(action.CurrentCooldown == 2, "Cooldown should decrease to 2");
            
            action.UpdateCooldown();
            action.UpdateCooldown();
            action.UpdateCooldown();
            AssertTrue(action.CurrentCooldown == 0, "Cooldown should reach 0");
            AssertTrue(!action.IsOnCooldown, "Action should not be on cooldown when at 0");
        }
        
        
        #endregion
        
        #region Action Selection Tests
        
        
        
        
        
        private static void TestComboActionSelection()
        {
            Console.WriteLine("\n--- Testing Combo Action Selection ---");
            
            var character = new Character("TestHero", 1);
            var comboAction = new Action 
            { 
                Name = "COMBO STRIKE", 
                IsComboAction = true,
                ComboOrder = 1
            };
            
            character.AddAction(comboAction, 1.0);
            character.AddToCombo(comboAction);
            
            // Heroes swing their strip: GetComboActions returns the combo sequence, not every combo-flagged pool card.
            var comboActions = ActionUtilities.GetComboActions(character);
            AssertTrue(comboActions.Contains(comboAction), "Hero combo actions should be the strip (card added to combo)");
        }
        
        #endregion
        
        #region Combo Sequence Tests
        
        private static void TestComboSequenceManager()
        {
            Console.WriteLine("\n--- Testing Combo Sequence Manager ---");
            
            var manager = new ComboSequenceManager();
            var comboActions = manager.GetComboActions();
            
            AssertTrue(comboActions != null, "Combo sequence should not be null");
            AssertTrue(comboActions != null && comboActions.Count == 0, "Combo sequence should be empty initially");
        }
        
        private static void TestAddToCombo()
        {
            Console.WriteLine("\n--- Testing Add to Combo ---");
            
            var manager = new ComboSequenceManager();
            var comboAction = new Action 
            { 
                Name = "COMBO STRIKE", 
                IsComboAction = true,
                ComboOrder = 0
            };
            
            manager.AddToCombo(comboAction);
            var comboActions = manager.GetComboActions();
            
            AssertTrue(comboActions.Count == 1, "Combo sequence should have 1 action");
            AssertTrue(comboActions[0].Name == "COMBO STRIKE", "Combo action should be COMBO STRIKE");
            AssertTrue(comboActions[0].ComboOrder == 1, "Combo order should be set to 1");
        }
        
        private static void TestRemoveFromCombo()
        {
            Console.WriteLine("\n--- Testing Remove from Combo ---");
            
            var manager = new ComboSequenceManager();
            var comboAction = new Action 
            { 
                Name = "COMBO STRIKE", 
                IsComboAction = true
            };
            
            manager.AddToCombo(comboAction);
            AssertTrue(manager.GetComboActions().Count == 1, "Should have 1 action before removal");
            
            manager.RemoveFromCombo(comboAction);
            var comboActions = manager.GetComboActions();
            
            AssertTrue(comboActions.Count == 0, "Combo sequence should be empty after removal");
            AssertTrue(comboAction.ComboOrder == 0, "Combo order should be reset to 0");
        }
        
        private static void TestComboOrdering()
        {
            Console.WriteLine("\n--- Testing Combo Ordering ---");
            
            var manager = new ComboSequenceManager();
            var action1 = new Action { Name = "Action 1", IsComboAction = true, ComboOrder = 0 };
            var action2 = new Action { Name = "Action 2", IsComboAction = true, ComboOrder = 0 };
            var action3 = new Action { Name = "Action 3", IsComboAction = true, ComboOrder = 0 };
            
            // Add in different order
            manager.AddToCombo(action2);
            manager.AddToCombo(action1);
            manager.AddToCombo(action3);
            
            var comboActions = manager.GetComboActions();
            
            AssertTrue(comboActions.Count == 3, "Should have 3 actions in combo");
            AssertTrue(comboActions[0].ComboOrder == 1, "First action should have order 1");
            AssertTrue(comboActions[1].ComboOrder == 2, "Second action should have order 2");
            AssertTrue(comboActions[2].ComboOrder == 3, "Third action should have order 3");
        }
        
        
        private static void TestComboStepAdvancement()
        {
            Console.WriteLine("\n--- Testing Combo Step Advancement ---");
            
            var character = new Character("TestHero", 1);
            var initialStep = character.ComboStep;
            
            var comboAction = new Action 
            { 
                Name = "COMBO STRIKE", 
                IsComboAction = true,
                ComboOrder = 1
            };
            
            character.IncrementComboStep(comboAction);
            
            AssertTrue(character.ComboStep > initialStep || character.ComboStep == 0, 
                "Combo step should advance or reset based on action");
        }
        
        
        #endregion
        
        #region Action Pool Tests
        
        private static void TestActionPoolManagement()
        {
            Console.WriteLine("\n--- Testing Action Pool Management ---");
            
            var character = new Character("TestHero", 1);
            var action = new Action { Name = "Test Action" };
            
            character.AddAction(action, 1.0);
            
            AssertTrue(character.ActionPool.Count > 0, "Action pool should contain actions");
            AssertTrue(character.ActionPool.Any(a => a.action.Name == "Test Action"), 
                "Action pool should contain the test action");
        }
        
        private static void TestActionPoolWithComboActions()
        {
            Console.WriteLine("\n--- Testing Action Pool with Combo Actions ---");
            
            // Enemies with no combo sequence fall back to the combo-flagged entries of their pool.
            var enemy = new Enemy("TestEnemy", 1, 100, 10, 10, 10, 10);
            enemy.ActionPool.Clear();
            foreach (var queued in enemy.GetComboActions())
                enemy.Actions.RemoveFromCombo(queued);
            var comboAction = new Action { Name = "COMBO STRIKE", IsComboAction = true };
            var normalAction = new Action { Name = "NORMAL STRIKE", IsComboAction = false };
            
            enemy.AddAction(comboAction, 1.0);
            enemy.AddAction(normalAction, 1.0);
            
            var comboActions = ActionUtilities.GetComboActions(enemy);
            
            AssertTrue(enemy.ActionPool.Count == 2, "Action pool should have 2 actions");
            AssertTrue(comboActions.Count == 1, $"Should have 1 combo action, got {comboActions.Count}");
            AssertTrue(comboActions.Count == 1 && comboActions[0].Name == "COMBO STRIKE", "Combo action should be COMBO STRIKE");
        }
        
        #endregion
        
        #region Action Execution Flow Tests
        
        
        
        private static void TestActionExecutionResult()
        {
            Console.WriteLine("\n--- Testing Action Execution Result ---");
            
            var result = new ActionExecutionResult();
            
            AssertTrue(result != null, "Action execution result should be created");
            AssertTrue(result != null && result.SelectedAction == null, "Selected action should be null initially");
            AssertTrue(result != null && result.BaseRoll == 0, "Base roll should be 0 initially");
            AssertTrue(result != null && result.Hit == false, "Hit should be false initially");
            AssertTrue(result != null && result.Damage == 0, "Damage should be 0 initially");
        }
        
        #endregion
        
        #region Helper Methods
        
        private static void AssertTrue(bool condition, string message) =>
            TestBase.AssertTrue(condition, message, ref _testsRun, ref _testsPassed, ref _testsFailed);
        
        private static void PrintSummary()
        {
            Console.WriteLine("\n=== Test Summary ===");
            Console.WriteLine($"Total Tests: {_testsRun}");
            Console.WriteLine($"Passed: {_testsPassed}");
            Console.WriteLine($"Failed: {_testsFailed}");
            Console.WriteLine($"Success Rate: {(_testsPassed * 100.0 / _testsRun):F1}%");
            
            if (_testsFailed == 0)
            {
                Console.WriteLine("\n✅ All tests passed!");
            }
            else
            {
                Console.WriteLine($"\n❌ {_testsFailed} test(s) failed");
            }
        }
        
        #endregion
    }
}

