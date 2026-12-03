using System;
using System.Collections.Generic;
using RPGGame;
using RPGGame.Actions.Execution;
using RPGGame.Actions.RollModification;
using RPGGame.Tests; // For TestBase

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Tests for IsCombo Flag (Bug Detection)
    /// </summary>
    public static class ComboDiceRollTestsIsComboFlag
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        public static void RunAllTests()
        {
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;
            Console.WriteLine("--- IsCombo Flag Tests (Bug Detection) ---");
            TestIsComboFlagOnComboAction();
            TestIsComboFlagBasedOnRoll();
            TestIsComboFlagWithForcedAction();
            TestBase.PrintSummary("IsCombo Flag Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestIsComboFlagOnComboAction()
        {
            Console.WriteLine("\n--- Testing IsCombo Flag on Combo Action ---");

            // A strip card combos only when the attack total reaches the combo threshold resolved for that swing.
            foreach (int natural in new[] { 10, 18 })
            {
                var character = CreateTestCharacter();
                var comboAction = new Action { Name = "TEST COMBO", IsComboAction = true, ComboOrder = 1 };
                character.AddAction(comboAction, 1.0);
                character.Actions.AddToCombo(comboAction);

                var result = ExecuteWithRoll(character, comboAction, natural);
                bool expected = result.SelectedAction != null
                    && result.SelectedAction.IsComboAction
                    && result.AttackRoll >= result.ResolvedComboThreshold;
                TestBase.AssertTrue(result.IsCombo == expected,
                    $"IsCombo should be {expected} for combo action with roll {result.AttackRoll} (threshold: {result.ResolvedComboThreshold}), got: {result.IsCombo}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestIsComboFlagBasedOnRoll()
        {
            Console.WriteLine("\n--- Testing IsCombo Flag Based on Roll ---");

            var character = CreateTestCharacter();
            var comboAction = new Action { Name = "TEST COMBO", IsComboAction = true, ComboOrder = 1 };
            character.AddAction(comboAction, 1.0);
            character.Actions.AddToCombo(comboAction);

            int comboThreshold = RollModificationManager.GetThresholdManager().GetComboThreshold(character);
            TestBase.AssertTrue(comboThreshold >= 14, $"Combo threshold should be >= 14, got: {comboThreshold}", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var high = ExecuteWithRoll(character, comboAction, 20);
            TestBase.AssertTrue(high.IsCombo,
                $"Natural 20 on a strip card should combo (roll {high.AttackRoll}, threshold {high.ResolvedComboThreshold})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestIsComboFlagWithForcedAction()
        {
            Console.WriteLine("\n--- Testing IsCombo Flag with Forced Action ---");

            // Only combo (strip) cards combo: a forced non-combo swing never sets IsCombo, whatever the roll.
            var character = CreateTestCharacter();
            var forcedAction = new Action { Name = "FORCED ACTION", IsComboAction = false };

            var result = ExecuteWithRoll(character, forcedAction, 18);
            bool expected = result.SelectedAction != null
                && result.SelectedAction.IsComboAction
                && result.AttackRoll >= result.ResolvedComboThreshold;
            TestBase.AssertTrue(result.IsCombo == expected,
                $"IsCombo should be {expected} for forced action {result.SelectedAction?.Name} with roll {result.AttackRoll} (threshold: {result.ResolvedComboThreshold}), got: {result.IsCombo}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (result.SelectedAction == forcedAction)
            {
                TestBase.AssertTrue(!result.IsCombo,
                    $"A forced non-combo action should not combo at roll {result.AttackRoll}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static ActionExecutionResult ExecuteWithRoll(Character character, Action forced, int natural)
        {
            var enemy = new Enemy("TestEnemy", 1, 100, 10, 10, 10, 10);
            try
            {
                Dice.SetTestRoll(natural);
                return ActionExecutionFlow.Execute(
                    character, enemy, null, null, forced, null,
                    new Dictionary<Actor, Action>(), new Dictionary<Actor, bool>());
            }
            finally
            {
                Dice.ClearTestRoll();
                ActionSelector.ClearStoredRolls();
            }
        }

        private static Character CreateTestCharacter()
        {
            var character = new Character("TestHero", 1);
            return character;
        }
    }
}

