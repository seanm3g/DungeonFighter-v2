using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RPGGame;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Data
{
    /// <summary>
    /// Comprehensive tests for spreadsheet-imported actions
    /// Tests format detection, loading, conversion, and game mechanics compatibility
    /// </summary>
    public static class SpreadsheetImportTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        /// <summary>
        /// Runs all spreadsheet import tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== Spreadsheet Import Tests ===\n");
            
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestFormatDetection();
            TestContextRowFiltering();
            TestLoadingFromSpreadsheetFormat();
            TestConversionAccuracy();
            TestRarityCategoryCadenceRoundTrip();
            TestPropertyValidation();
            TestMultiDiceRollMapperLuckUnluck();
            TestGameMechanicsCompatibility();
            SpreadsheetDurationSemanticsTests.RunAll();
            ActionMechanicsRegistryTests.RunAll();
            ActionMechanicsCadenceMatrixTests.RunAll();

            TestBase.PrintSummary("Spreadsheet Import Tests", _testsRun, _testsPassed, _testsFailed);
        }

        #region Format Detection Tests

        private static void TestFormatDetection()
        {
            Console.WriteLine("--- Testing Format Detection ---");

            // Find Actions.json file
            var possiblePaths = GameConstants.GetPossibleGameDataFilePaths(GameConstants.ActionsJson);
            string? filePath = null;
            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    filePath = path;
                    break;
                }
            }

            if (filePath == null)
            {
                TestBase.AssertTrue(false,
                    "Actions.json file not found - cannot test format detection",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            // Read JSON content
            string jsonContent = File.ReadAllText(filePath);
            
            // Test detection logic
            bool isSpreadsheetFormat = DetectSpreadsheetFormat(jsonContent);
            
            TestBase.AssertTrue(!string.IsNullOrWhiteSpace(jsonContent),
                "JSON content should not be empty",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify format is detected (should be spreadsheet format if we just imported)
            Console.WriteLine($"  Detected format: {(isSpreadsheetFormat ? "Spreadsheet" : "Legacy")}");
            
            // Test that we can load regardless of format
            ActionLoader.LoadActions();
            var allActions = ActionLoader.GetAllActions();
            
            TestBase.AssertTrue(allActions.Count > 0,
                $"Actions should load successfully, got {allActions.Count} actions",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static bool DetectSpreadsheetFormat(string jsonContent)
        {
            if (string.IsNullOrWhiteSpace(jsonContent))
                return false;
            
            try
            {
                using (var doc = JsonDocument.Parse(jsonContent))
                {
                    if (doc.RootElement.ValueKind == JsonValueKind.Array && doc.RootElement.GetArrayLength() > 0)
                    {
                        var firstElement = doc.RootElement[0];
                        if (firstElement.ValueKind == JsonValueKind.Object)
                        {
                            if (firstElement.TryGetProperty("action", out _))
                            {
                                return true;
                            }
                            if (firstElement.TryGetProperty("name", out _))
                            {
                                return false;
                            }
                        }
                    }
                }
            }
            catch
            {
                return false;
            }
            
            return false;
        }

        #endregion

        #region Context Row Filtering

        private static void TestContextRowFiltering()
        {
            Console.WriteLine("\n--- Testing Context/Header Row Filtering ---");

            // Rows that look like spreadsheet context should be rejected as actions
            var contextLikeNames = new[]
            {
                "(RESET CHAIN)",
                "(ON FAIL NO RESET)",
                "(RESET CHAIN),GRACE",
                "LOOP CHAIN",
                "SHUFFLE",
                "GRACE",
                "REPLACE ACTION",
                "CHAIN LENGTH",
                "MODIFY ROOM",
                "LAYER 2 ACTIONS",
            };

            foreach (var name in contextLikeNames)
            {
                TestBase.AssertTrue(SpreadsheetActionData.IsHeaderOrContextRow(name),
                    $"'{name}' should be detected as context/header",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var row = new SpreadsheetActionData { Action = name };
                TestBase.AssertTrue(!row.IsValid(),
                    $"Row with action '{name}' should not be valid",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            // Real action names should pass through
            var realActionNames = new[] { "QUICK JAB", "HEAVY BLOW", "GUARD UP", "CASH IN", "SECOND WIND" };
            foreach (var name in realActionNames)
            {
                TestBase.AssertTrue(!SpreadsheetActionData.IsHeaderOrContextRow(name),
                    $"'{name}' should not be detected as context/header",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var row = new SpreadsheetActionData { Action = name };
                TestBase.AssertTrue(row.IsValid(),
                    $"Row with action '{name}' should be valid",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            Console.WriteLine("  Context row filtering behaves correctly");
        }

        #endregion

        #region Loading Tests

        private static void TestLoadingFromSpreadsheetFormat()
        {
            Console.WriteLine("\n--- Testing Loading from Spreadsheet Format ---");

            // Clear and reload actions
            ActionLoader.LoadActions();
            var allActions = ActionLoader.GetAllActions();

            TestBase.AssertTrue(allActions.Count > 0,
                $"Actions should be loaded, got {allActions.Count} actions",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Verify expected actions from spreadsheet are present
            // Shipped card set (groundup-2026-11-29): the four plain cards and the four class starters.
            var expectedActions = new[] { "QUICK JAB", "HEAVY BLOW", "DOUBLE STRIKE", "GUARDED SWING",
                "BRUTE SWING", "LONG CUT", "GUT STAB", "ARCANE BLAST" };
            
            int foundCount = 0;
            foreach (var expectedAction in expectedActions)
            {
                if (ActionLoader.HasAction(expectedAction))
                {
                    foundCount++;
                }
            }

            TestBase.AssertEqual(expectedActions.Length, foundCount,
                $"Every expected shipped card should load, found {foundCount}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            Console.WriteLine($"  Loaded {allActions.Count} actions total");
            Console.WriteLine($"  Found {foundCount}/{expectedActions.Length} expected actions");
        }

        #endregion

        #region Conversion Tests

        private static void TestConversionAccuracy()
        {
            Console.WriteLine("\n--- Testing Conversion Accuracy ---");

            // Shipped rows: damage "60%" / speed "0.40" etc. convert to DamageMultiplier / Length; numberOfHits to MultiHitCount.
            var testActions = new[]
            {
                ("QUICK JAB", 0.6, 0.4, 1),
                ("HEAVY BLOW", 1.7, 1.5, 1),
                ("DOUBLE STRIKE", 0.6, 0.9, 2),
            };

            foreach (var (actionName, expectedDamage, expectedSpeed, expectedHits) in testActions)
            {
                var action = ActionLoader.GetAction(actionName);
                TestBase.AssertNotNull(action, $"{actionName} loads", ref _testsRun, ref _testsPassed, ref _testsFailed);
                if (action == null)
                    continue;
                TestBase.AssertTrue(Math.Abs(action.DamageMultiplier - expectedDamage) < 0.01,
                    $"{actionName} damage {expectedDamage:F2} (got {action.DamageMultiplier:F2})",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertTrue(Math.Abs(action.Length - expectedSpeed) < 0.01,
                    $"{actionName} speed {expectedSpeed:F2} (got {action.Length:F2})",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertEqual(expectedHits, action.Advanced.MultiHitCount,
                    $"{actionName} hits", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        #endregion

        #region Rarity/Category/Cadence Round-Trip Tests

        private static void TestRarityCategoryCadenceRoundTrip()
        {
            System.Console.WriteLine("\n--- Testing Rarity/Category/Cadence on converted ActionData ---");

            ActionLoader.LoadActions();
            var allData = ActionLoader.GetAllActionData();
            if (allData.Count == 0)
            {
                TestBase.AssertTrue(true, "No actions to check (skip)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }
            int withRarity = allData.Count(a => !string.IsNullOrWhiteSpace(a.Rarity));
            int withCategory = allData.Count(a => !string.IsNullOrWhiteSpace(a.Category));
            int withCadence = allData.Count(a => !string.IsNullOrWhiteSpace(a.Cadence));
            if (ActionLoader.IsSpreadsheetFormat())
            {
                TestBase.AssertTrue(withRarity > 0 || withCategory > 0 || withCadence > 0,
                    "When spreadsheet format, at least one ActionData should have Rarity, Category, or Cadence set",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            else
            {
                TestBase.AssertTrue(true, "Legacy format (Rarity/Category/Cadence optional)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        #endregion

        #region Property Validation Tests

        private static void TestPropertyValidation()
        {
            Console.WriteLine("\n--- Testing Property Validation ---");

            ActionLoader.LoadActions();
            var allActions = ActionLoader.GetAllActions();

            int validActions = 0;
            int actionsWithNames = 0;
            int actionsWithValidDamage = 0;
            int actionsWithValidSpeed = 0;
            int actionsWithStatusEffects = 0;
            int actionsWithBonuses = 0;

            foreach (var action in allActions)
            {
                bool isValid = true;

                // Check name
                if (!string.IsNullOrEmpty(action.Name))
                {
                    actionsWithNames++;
                }
                else
                {
                    isValid = false;
                }

                // Check damage multiplier (should be >= 0)
                if (action.DamageMultiplier >= 0)
                {
                    actionsWithValidDamage++;
                }
                else
                {
                    isValid = false;
                }

                // Check speed/length (should be > 0)
                if (action.Length > 0)
                {
                    actionsWithValidSpeed++;
                }
                else
                {
                    isValid = false;
                }

                // Check status effects
                if (action.CausesStun || action.CausesPoison || action.CausesBurn || 
                    action.CausesBleed || action.CausesWeaken || action.CausesSlow ||
                    action.CausesVulnerability || action.CausesHarden || action.CausesExpose)
                {
                    actionsWithStatusEffects++;
                }

                // Check ACTION/ATTACK bonuses
                if (action.ActionAttackBonuses != null && 
                    action.ActionAttackBonuses.BonusGroups != null &&
                    action.ActionAttackBonuses.BonusGroups.Count > 0)
                {
                    actionsWithBonuses++;
                }

                if (isValid)
                {
                    validActions++;
                }
            }

            TestBase.AssertTrue(actionsWithNames == allActions.Count,
                $"All actions should have names, {actionsWithNames}/{allActions.Count} have names",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(actionsWithValidDamage == allActions.Count,
                $"All actions should have valid damage multipliers, {actionsWithValidDamage}/{allActions.Count} are valid",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.AssertTrue(actionsWithValidSpeed == allActions.Count,
                $"All actions should have valid speed values, {actionsWithValidSpeed}/{allActions.Count} are valid",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            Console.WriteLine($"  Actions with names: {actionsWithNames}/{allActions.Count}");
            Console.WriteLine($"  Actions with valid damage: {actionsWithValidDamage}/{allActions.Count}");
            Console.WriteLine($"  Actions with valid speed: {actionsWithValidSpeed}/{allActions.Count}");
            Console.WriteLine($"  Actions with status effects: {actionsWithStatusEffects}");
            Console.WriteLine($"  Actions with ACTION/ATTACK bonuses: {actionsWithBonuses}");
        }

        #endregion

        #region ACTION/ATTACK Bonuses Tests

        private static void TestMultiDiceRollMapperLuckUnluck()
        {
            Console.WriteLine("\n--- Testing MultiDiceRollMapper (LUCK / UNLUCK) ---");

            var luckRow = new SpreadsheetActionData
            {
                Action = "LUCK",
                Description = "ROLL FROM ADVANTAGE",
                Cadence = "ACTION",
                Duration = "1"
            };
            var luckData = SpreadsheetToActionDataConverter.Convert(luckRow);
            TestBase.AssertTrue(
                luckData.ActionAttackBonuses?.BonusGroups?.Any(g =>
                    g.Bonuses?.Any(b => b.Type == MultiDiceRollMapper.AdvantageBonusType) == true) == true,
                "LUCK row maps to ACTION cadence ADVANTAGE bonus",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var unluckRow = new SpreadsheetActionData
            {
                Action = "UNLUCK",
                Description = "ROLL WITH DISADVANTAGE",
                Cadence = "ACTION",
                Duration = "1"
            };
            var unluckData = SpreadsheetToActionDataConverter.Convert(unluckRow);
            TestBase.AssertTrue(
                unluckData.ActionAttackBonuses?.BonusGroups?.Any(g =>
                    g.Bonuses?.Any(b => b.Type == MultiDiceRollMapper.DisadvantageBonusType) == true) == true,
                "UNLUCK row maps to ACTION cadence DISADVANTAGE bonus",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var columnRow = new SpreadsheetActionData
            {
                Action = "FORTUNE",
                Description = "Lucky strike",
                Cadence = "ACTION",
                Duration = "2",
                DiceRolls = "2",
                HighestLowestRoll = "HIGHEST"
            };
            var columnData = SpreadsheetToActionDataConverter.Convert(columnRow);
            var advGroup = columnData.ActionAttackBonuses?.BonusGroups?.FirstOrDefault(g =>
                g.Bonuses?.Any(b => b.Type == MultiDiceRollMapper.AdvantageBonusType) == true);
            TestBase.AssertTrue(advGroup != null && advGroup.Count == 2,
                "highestLowestRoll/diceRolls columns map to ACTION ADVANTAGE with duration",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        #endregion

        #region Game Mechanics Tests

        private static void TestGameMechanicsCompatibility()
        {
            Console.WriteLine("\n--- Testing Game Mechanics Compatibility ---");

            ActionLoader.LoadActions();
            
            // Test that actions can be retrieved
            var jabAction = ActionLoader.GetAction("QUICK JAB");
            TestBase.AssertNotNull(jabAction,
                "QUICK JAB action should be retrievable for game mechanics",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            if (jabAction != null)
            {
                // Test that action has required properties for execution
                TestBase.AssertTrue(jabAction.DamageMultiplier >= 0,
                    "QUICK JAB should have valid damage multiplier",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                TestBase.AssertTrue(jabAction.Length > 0,
                    "QUICK JAB should have valid length/speed",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                // Test that action type is valid
                TestBase.AssertTrue(Enum.IsDefined(typeof(ActionType), jabAction.Type),
                    $"QUICK JAB should have valid ActionType: {jabAction.Type}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                // Test that target type is valid
                TestBase.AssertTrue(Enum.IsDefined(typeof(TargetType), jabAction.Target),
                    $"QUICK JAB should have valid TargetType: {jabAction.Target}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            // Test multiple actions for compatibility
            var testActionNames = new[] { "QUICK JAB", "CRUSH", "SUNDER", "BRACE" };
            int compatibleActions = 0;

            foreach (var actionName in testActionNames)
            {
                var action = ActionLoader.GetAction(actionName);
                if (action != null && 
                    action.DamageMultiplier >= 0 && 
                    action.Length > 0 &&
                    Enum.IsDefined(typeof(ActionType), action.Type) &&
                    Enum.IsDefined(typeof(TargetType), action.Target))
                {
                    compatibleActions++;
                }
            }

            TestBase.AssertEqual(testActionNames.Length, compatibleActions,
                $"All shipped sample actions should be compatible with game mechanics, {compatibleActions}/{testActionNames.Length} are compatible",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            Console.WriteLine($"  Compatible actions: {compatibleActions}/{testActionNames.Length}");
        }

        #endregion
    }
}
