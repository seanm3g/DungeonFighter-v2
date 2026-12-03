using System;
using RPGGame;
using RPGGame.Tests.Unit.World;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for World system tests
    /// </summary>
    public static class WorldSystemTestRunner
    {
        /// <summary>
        /// Runs all World system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  WORLD SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("DungeonTests", () => DungeonTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonMapGeneratorTests", () => DungeonMapGeneratorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonTraversalStrategyTests", () => DungeonTraversalStrategyTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonManagerTests", () => DungeonManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TravelSystemTests", () => TravelSystemTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnvironmentTests", () => EnvironmentTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("RoomGeneratorTests", () => RoomGeneratorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnemyGenerationManagerTests", () => EnemyGenerationManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EnemyRoomAffixTests", () => EnemyRoomAffixTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonEnemyGenerationTests", () => RPGGame.Tests.Unit.DungeonEnemyGenerationTests.RunAllTests());
            Console.WriteLine();
            int run = 0, pass = 0, fail = 0;
            TagDefinitionsTests.RunAll(ref run, ref pass, ref fail);
            Console.WriteLine($"TagDefinitions: {pass}/{run} passed\n");
        }
    }
}
