using System;
using RPGGame;
using RPGGame.Tests.Unit.Actions;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for Actions system tests
    /// </summary>
    public static class ActionsSystemTestRunner
    {
        /// <summary>
        /// Runs all Actions system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  ACTIONS SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("ActionSelectorTests", () => ActionSelectorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionSelectorRollBasedTests", () => ActionSelectorRollBasedTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionSpeedSystemTests", () => ActionSpeedSystemTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionUtilitiesTests", () => ActionUtilitiesTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("RollModificationManagerTests", () => RollModificationManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionTests", () => ActionTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SpreadsheetImportTests", () => RPGGame.Tests.Unit.Data.SpreadsheetImportTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionMechanicsTests", () => RPGGame.Tests.Unit.Data.ActionMechanicsTests.RunAllTests());
        }
    }
}
