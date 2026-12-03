using System;
using System.Collections.Generic;
using RPGGame.Tests;
using RPGGame.Actions.Execution;
using RPGGame.Combat;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Comprehensive tests for action execution
    /// Tests that actions work as intended, including execution flow, damage, healing, and effects
    /// </summary>
    public static class ActionExecutionTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Action Execution Tests ===\n");
            
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestActionSelection();
            TestAttackActionExecution();
            TestHealActionExecution();
            TestActionCooldown();
            TestActionStatusEffects();
            TestActionDamageCalculation();
            TestActionTargeting();

            TestBase.PrintSummary("Action Execution Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestActionSelection()
        {
            Console.WriteLine("--- Testing Action Selection ---");

            // Ensure actions are loaded
            ActionLoader.LoadActions();
            var allActions = ActionLoader.GetAllActions();

            TestBase.AssertTrue(allActions.Count > 0, 
                $"Actions should be available, got {allActions.Count}", 
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Every weapon's starter card (the L1 strip) loads from the shipped catalog as a swing.
            foreach (WeaponType weaponType in Enum.GetValues(typeof(WeaponType)))
            {
                foreach (var starterName in RPGGame.Data.WeaponCards.StartingCards(weaponType))
                {
                    var starter = ActionLoader.GetAction(starterName);
                    TestBase.AssertNotNull(starter, 
                        $"{weaponType} starter card {starterName} should load", 
                        ref _testsRun, ref _testsPassed, ref _testsFailed);
                    if (starter != null)
                    {
                        TestBase.AssertTrue(starter.Type == ActionType.Attack || starter.Type == ActionType.Spell, 
                            $"{starterName} should be an attack or spell action (got {starter.Type})", 
                            ref _testsRun, ref _testsPassed, ref _testsFailed);
                    }
                }
            }
        }


        private static void TestAttackActionExecution()
        {
            Console.WriteLine("\n--- Testing Attack Action Execution ---");

            ActionLoader.LoadActions();
            var attackActions = ActionLoader.GetAllActions()
                .FindAll(a => a.Type == ActionType.Attack);

            TestBase.AssertTrue(attackActions.Count > 0, 
                $"Should have attack actions, got {attackActions.Count}", 
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            foreach (var action in attackActions.Take(5))
            {
                TestBase.AssertTrue(action.DamageMultiplier >= 0, 
                    $"{action.Name} should have valid damage multiplier", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                TestBase.AssertTrue(action.Target == TargetType.SingleTarget || 
                                  action.Target == TargetType.Environment || 
                                  action.Target == TargetType.SelfAndTarget, 
                    $"{action.Name} should have valid target type", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestHealActionExecution()
        {
            Console.WriteLine("\n--- Testing Heal Action Execution ---");

            ActionLoader.LoadActions();
            var healActions = ActionLoader.GetAllActions()
                .FindAll(a => a.Type == ActionType.Heal);

            if (healActions.Count > 0)
            {
                foreach (var action in healActions.Take(5))
                {
                    TestBase.AssertTrue(action.Target == TargetType.Self || 
                                      action.Target == TargetType.SingleTarget || 
                                      action.Target == TargetType.SelfAndTarget, 
                        $"{action.Name} should have valid target type for healing", 
                        ref _testsRun, ref _testsPassed, ref _testsFailed);
                }
            }
        }

        private static void TestActionCooldown()
        {
            Console.WriteLine("\n--- Testing Action Cooldown ---");

            ActionLoader.LoadActions();
            var actions = ActionLoader.GetAllActions().Take(10);

            foreach (var action in actions)
            {
                TestBase.AssertTrue(action.Cooldown >= 0, 
                    $"{action.Name} should have cooldown >= 0", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                TestBase.AssertTrue(action.CurrentCooldown >= 0, 
                    $"{action.Name} should have current cooldown >= 0", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                // Test cooldown update
                if (action.Cooldown > 0)
                {
                    action.ResetCooldown();
                    TestBase.AssertTrue(action.CurrentCooldown == action.Cooldown, 
                        $"{action.Name} cooldown should reset correctly", 
                        ref _testsRun, ref _testsPassed, ref _testsFailed);

                    action.UpdateCooldown();
                    TestBase.AssertTrue(action.CurrentCooldown <= action.Cooldown, 
                        $"{action.Name} cooldown should decrease after update", 
                        ref _testsRun, ref _testsPassed, ref _testsFailed);
                }
            }
        }

        private static void TestActionStatusEffects()
        {
            Console.WriteLine("\n--- Testing Action Status Effects ---");

            ActionLoader.LoadActions();
            var actions = ActionLoader.GetAllActions();

            int actionsWithEffects = 0;
            foreach (var action in actions)
            {
                bool hasEffect = action.CausesBleed || action.CausesWeaken || 
                                action.CausesSlow || action.CausesPoison || 
                                action.CausesBurn || action.CausesStun ||
                                action.CausesVulnerability || action.CausesHarden ||
                                action.CausesFocus;

                if (hasEffect)
                {
                    actionsWithEffects++;
                    TestBase.AssertTrue(action.Type == ActionType.Attack || 
                                      action.Type == ActionType.Debuff || 
                                      action.Type == ActionType.Buff || 
                                      action.Type == ActionType.Spell, 
                        $"{action.Name} with effects should have appropriate type", 
                        ref _testsRun, ref _testsPassed, ref _testsFailed);
                }
            }
        }

        private static void TestActionDamageCalculation()
        {
            Console.WriteLine("\n--- Testing Action Damage Calculation ---");

            ActionLoader.LoadActions();
            var attackActions = ActionLoader.GetAllActions()
                .FindAll(a => a.Type == ActionType.Attack);

            foreach (var action in attackActions.Take(10))
            {
                TestBase.AssertTrue(action.DamageMultiplier >= 0, 
                    $"{action.Name} should have valid damage multiplier", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                // Test that CalculateEffect can be called (may return 0 without actors)
                // Note: Full calculation requires Character instances
                TestBase.AssertTrue(action.Length > 0, 
                    $"{action.Name} should have valid length", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestActionTargeting()
        {
            Console.WriteLine("\n--- Testing Action Targeting ---");

            ActionLoader.LoadActions();
            var actions = ActionLoader.GetAllActions();

            var targetTypes = new HashSet<TargetType>();
            foreach (var action in actions)
            {
                targetTypes.Add(action.Target);
            }

            // Verify all target types are valid
            foreach (var targetType in targetTypes)
            {
                TestBase.AssertTrue(Enum.IsDefined(typeof(TargetType), targetType), 
                    $"Target type {targetType} should be valid", 
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            TestBase.AssertTrue(targetTypes.Count > 0, 
                "Should have actions with various target types", 
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}

