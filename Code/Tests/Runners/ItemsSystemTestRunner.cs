using System;
using RPGGame;
using RPGGame.Tests.Unit.Items;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for Items system tests
    /// </summary>
    public static class ItemsSystemTestRunner
    {
        /// <summary>
        /// Runs all Items system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  ITEMS SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("InventoryManagerTests", () => InventoryManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemTests", () => ItemTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboManagerTests", () => ComboManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryOperationsTests", () => InventoryOperationsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("AttributeRequirementTests", () => AttributeRequirementTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("WeaponItemQualityMultiplierTests", () => WeaponItemQualityMultiplierTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemFormattingComponentsTest", () => RPGGame.Tests.Unit.ItemFormattingComponentsTest.RunAllTests());
        }
    }
}
