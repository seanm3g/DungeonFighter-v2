using System;
using RPGGame;
using RPGGame.Tests.Unit;
using RPGGame.Tests.Unit.Entity;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for Entity system tests
    /// </summary>
    public static class EntitySystemTestRunner
    {
        /// <summary>
        /// Runs all Entity system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  ENTITY SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("CharacterTests", () => CharacterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboSequenceManagerTests", () => ComboSequenceManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboSequenceMaxHelperTests", () => ComboSequenceMaxHelperTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("WeaponRequiredComboActionTests", () => WeaponRequiredComboActionTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnemyTests", () => EnemyTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnemyAttributeGrowthTests", () => EnemyAttributeGrowthTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EquipmentManagerTests", () => EquipmentManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("LevelUpManagerTests", () => LevelUpManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CharacterHealthManagerTests", () => CharacterHealthManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CharacterCombatCalculatorTests", () => CharacterCombatCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("GearModEffectTests", () => GearModEffectTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CharacterBuilderTests", () => CharacterBuilderTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActorClearTempEffectsTests", () => ActorClearTempEffectsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CharacterEnvironmentActionPoolTests", () => CharacterEnvironmentActionPoolTests.RunAllTests());
        }
    }
}
