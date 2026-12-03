using System;
using RPGGame;
using RPGGame.Actions.RollModification;
using RPGGame.Tests; // For TestBase

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Tests for Action Selection Based on Dice Rolls
    /// </summary>
    public static class ComboDiceRollTestsActionSelection
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        public static void RunAllTests()
        {
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;
            Console.WriteLine("--- Action Selection Based on Dice Rolls Tests ---");
            TestActionSelectionEmptyPoolSelectsNothing();
            TestActionSelectionWithStripCard();
            TestBase.PrintSummary("Action Selection Based on Dice Rolls", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestActionSelectionEmptyPoolSelectsNothing()
        {
            Console.WriteLine("\n--- Testing Action Selection with an empty pool ---");
            
            var character = CreateTestCharacter();
            ActionSelector.ClearStoredRolls();
            
            // A hero with no pool and no strip has nothing to swing, whatever the roll
            // (roll-band selection is covered with fixed dice in ActionSelectorRollBasedTests).
            var action = ActionSelector.SelectActionByEntityType(character);
            
            TestBase.AssertTrue(action == null, "No action should be selected from an empty pool", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }


        private static void TestActionSelectionWithStripCard()
        {
            Console.WriteLine("\n--- Testing Action Selection with a strip card ---");
            
            var character = CreateTestCharacter();
            var comboAction = new Action 
            { 
                Name = "TEST COMBO", 
                IsComboAction = true,
                ComboOrder = 1
            };
            character.AddAction(comboAction, 1.0);
            character.Actions.AddToCombo(comboAction);
            
            ActionSelector.ClearStoredRolls();
            
            // A hero with a strip card always has something to swing
            var action = ActionSelector.SelectActionByEntityType(character);
            
            TestBase.AssertTrue(action != null, "Action should be selected when the strip has a card", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }



        private static Character CreateTestCharacter()
        {
            var character = new Character("TestHero", 1);
            return character;
        }
    }
}

