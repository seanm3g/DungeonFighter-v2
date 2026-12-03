using System;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Comprehensive tests for combat system pieces
    /// Tests damage calculation, hit/miss determination, status effects, and combat flow
    /// </summary>
    public static class CombatSystemTests
    {
        /// <summary>
        /// Runs all combat system tests
        /// Delegates to the split test classes (run from the MCP combat-system test tool):
        /// - CombatDamageTests (damage calculation)
        /// - CombatHitMissTests (hit/miss and critical hits)
        /// - CombatStatusEffectsTests (status effects)
        /// - CombatFlowTests (combat flow and action execution)
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== Combat System Tests ===\n");
            
            // Run split test classes
            CombatDamageTests.RunAllTests();
            Console.WriteLine();
            CombatHitMissTests.RunAllTests();
            Console.WriteLine();
            CombatStatusEffectsTests.RunAllTests();
            Console.WriteLine();
            CombatFlowTests.RunAllTests();
            
            Console.WriteLine("\n=== All Combat System Tests Complete ===");
        }
    }
}

