using System;
using RPGGame;
using RPGGame.Tests.Unit;
using RPGGame.Tests.Unit.Combat;
using RPGGame.Tests.Unit.Actions;
using RPGGame.Tests.Unit.Entity;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for manager and calculator classes
    /// Executes all tests for ClassActionManager, ComboSequenceManager, GearActionManager,
    /// DefaultActionManager, CombatCalculator, and UIMessageBuilder
    /// </summary>
    public static class ManagerAndCalculatorTestRunner
    {
        /// <summary>
        /// Runs all manager and calculator tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("Manager and Calculator Test Suite");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            try
            {
                // Run manager tests
                Console.WriteLine("\n[MANAGER TESTS]");
                Console.WriteLine($"{GameConstants.StandardSeparator}\n");
                
                ComprehensiveTestRunner.RunSuiteSafely("ClassActionManagerTests", () => ClassActionManagerTests.RunAllTests());
                Console.WriteLine();
                
                ComprehensiveTestRunner.RunSuiteSafely("ComboSequenceManagerTests", () => ComboSequenceManagerTests.RunAllTests());
                Console.WriteLine();
                
                ComprehensiveTestRunner.RunSuiteSafely("GearActionManagerTests", () => GearActionManagerTests.RunAllTests());
                Console.WriteLine();

                ComprehensiveTestRunner.RunSuiteSafely("GearActionNamesTests", () => GearActionNamesTests.RunAllTests());
                Console.WriteLine();

                ComprehensiveTestRunner.RunSuiteSafely("RebuildCharacterActionsComboTests", () => RebuildCharacterActionsComboTests.RunAllTests());
                Console.WriteLine();
                
                ComprehensiveTestRunner.RunSuiteSafely("DefaultActionManagerTests", () => DefaultActionManagerTests.RunAllTests());
                Console.WriteLine();

                // Run calculator tests
                Console.WriteLine("\n[CALCULATOR TESTS]");
                Console.WriteLine($"{GameConstants.StandardSeparator}\n");
                
                ComprehensiveTestRunner.RunSuiteSafely("CombatCalculatorTests", () => CombatCalculatorTests.RunAllTests());
                Console.WriteLine();

                ComprehensiveTestRunner.RunSuiteSafely("ChainPositionBonusTests", () => ChainPositionBonusTests.RunAllTests());
                Console.WriteLine();

                ComprehensiveTestRunner.RunSuiteSafely("TechniqueMilestoneThresholdBonusesTests", () => TechniqueMilestoneThresholdBonusesTests.RunAllTests());
                Console.WriteLine();

                // Run UI builder tests
                Console.WriteLine("\n[UI BUILDER TESTS]");
                Console.WriteLine($"{GameConstants.StandardSeparator}\n");
                
                ComprehensiveTestRunner.RunSuiteSafely("UIMessageBuilderTests", () => UIMessageBuilderTests.RunAllTests());
                Console.WriteLine();

                Console.WriteLine($"\n{GameConstants.StandardSeparator}");
                Console.WriteLine("All Manager and Calculator Tests Complete");
                Console.WriteLine($"{GameConstants.StandardSeparator}\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"\n❌ ERROR: Test suite failed with exception: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
            }
        }

        /// <summary>
        /// Runs only manager tests
        /// </summary>
        public static void RunManagerTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("Manager Test Suite");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("ClassActionManagerTests", () => ClassActionManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboSequenceManagerTests", () => ComboSequenceManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("GearActionManagerTests", () => GearActionManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DefaultActionManagerTests", () => DefaultActionManagerTests.RunAllTests());
        }

        /// <summary>
        /// Runs only calculator tests
        /// </summary>
        public static void RunCalculatorTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("Calculator Test Suite");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("CombatCalculatorTests", () => CombatCalculatorTests.RunAllTests());
        }

        /// <summary>
        /// Runs only UI builder tests
        /// </summary>
        public static void RunUIBuilderTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("UI Builder Test Suite");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("UIMessageBuilderTests", () => UIMessageBuilderTests.RunAllTests());
        }
    }
}

