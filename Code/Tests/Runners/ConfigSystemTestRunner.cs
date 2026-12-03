using System;
using RPGGame;
using RPGGame.Tests.Unit.Config;
using RPGGame.Tests.Unit.Editors;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for Config system tests
    /// </summary>
    public static class ConfigSystemTestRunner
    {
        /// <summary>
        /// Runs all Config system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  CONFIG SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("CharacterConfigTests", () => CharacterConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatConfigTests", () => CombatConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CharacterRevealRhythmCalculatorTests", () => CharacterRevealRhythmCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemConfigTests", () => ItemConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("VariableEditorTests", () => VariableEditorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnemyConfigTests", () => EnemyConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("UIConfigTests", () => UIConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SystemConfigTests", () => SystemConfigTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonConfigTests", () => DungeonConfigTests.RunAllTests());
        }
    }
}
