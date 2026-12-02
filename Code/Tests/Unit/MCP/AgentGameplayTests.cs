using System.Collections.Generic;
using System;
using System.Linq;
using System.Threading.Tasks;
using RPGGame.Data;
using RPGGame.MCP;
using RPGGame.MCP.Tools;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.MCP
{
    /// <summary>
    /// Tests for MCP agent gameplay interface (context, choices, enemy path resolution).
    /// </summary>
    public static class AgentGameplayTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Agent Gameplay Tests ===\n");
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestEnemiesJsonPathResolution();
            TestTrainingGroundOfferLabeledChoices();
            TestCustomLevelModeHints();

            TestBase.PrintSummary("Agent Gameplay Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void TestEnemiesJsonPathResolution()
        {
            Console.WriteLine("--- Testing Enemies.json path resolution ---");

            var path = JsonLoader.FindGameDataFile(GameConstants.EnemiesJson)
                ?? GameConstants.TryGetExistingGameDataFilePath(GameConstants.EnemiesJson);

            TestBase.AssertNotNull(path, "Enemies.json should resolve via JsonLoader/GameConstants", ref _testsRun, ref _testsPassed, ref _testsFailed);

            if (path != null)
            {
                TestBase.AssertTrue(System.IO.File.Exists(path),
                    $"Resolved Enemies.json path should exist: {path}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestTrainingGroundOfferLabeledChoices()
        {
            Console.WriteLine("\n--- Testing TrainingGroundOffer labeled choices ---");

            try
            {
                var wrapper = new GameWrapper();
                McpToolState.GameWrapper = wrapper;
                wrapper.InitializeGame();
                wrapper.ShowMainMenu();

                var game = wrapper.Game!;
                StartNewGameFromMenu(game).GetAwaiter().GetResult();

                TestBase.AssertTrue(game.CurrentState == GameState.TrainingGroundOffer,
                    $"Expected TrainingGroundOffer after new game, got {game.CurrentState}",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var ctx = AgentContextBuilder.Build(game, wrapper.OutputCapture);
                TestBase.AssertTrue(ctx.Choices.Count >= 2,
                    "TrainingGroundOffer should expose at least 2 labeled choices",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var skip = ctx.Choices.FirstOrDefault(c => c.Input == "2");
                TestBase.AssertNotNull(skip, "Choice '2' (skip training) should be present", ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertTrue(!string.IsNullOrWhiteSpace(skip!.Label),
                    "Skip training choice should have a non-empty label",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                wrapper.DisposeGame();
            }
            catch (Exception ex)
            {
                TestBase.AssertTrue(false, $"TrainingGroundOffer test failed: {ex.Message}", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestCustomLevelModeHints()
        {
            Console.WriteLine("\n--- Testing custom level mode hints ---");

            try
            {
                var wrapper = new GameWrapper();
                McpToolState.GameWrapper = wrapper;
                wrapper.InitializeGame();
                AdvanceToDungeonSelection(wrapper).GetAwaiter().GetResult();

                var game = wrapper.Game!;
                TestBase.AssertTrue(game.CurrentState == GameState.DungeonSelection,
                    $"Reaches DungeonSelection (got {game.CurrentState} via {string.Join(" > ", _trail)})",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                int customInput = FindCustomDungeonMenuInput(game);
                if (customInput < 0)
                {
                    TestBase.AssertTrue(true, "Custom level mode test skipped (no custom dungeon in list)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                    wrapper.DisposeGame();
                    return;
                }

                game.HandleInput(customInput.ToString()).GetAwaiter().GetResult();

                var inputContext = AgentChoiceBuilder.ResolveInputContext(game);
                TestBase.AssertTrue(inputContext.PendingInputMode == AgentChoiceBuilder.ModeCustomDungeonLevel,
                    "Option 4 should enter CustomDungeonLevel pending input mode",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var hints = AgentChoiceBuilder.BuildHints(inputContext, game.CurrentState);
                TestBase.AssertTrue(hints.Any(h => h.Contains("Custom dungeon level", StringComparison.OrdinalIgnoreCase)),
                    "Custom level mode should produce a warning hint",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                var choices = AgentChoiceBuilder.BuildChoices(game, inputContext);
                TestBase.AssertTrue(choices.Any(c => c.Input == "enter"),
                    "Custom level mode should list 'enter' as a choice",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertFalse(choices.Any(c => c.Label.Contains("Ancient Forest", StringComparison.OrdinalIgnoreCase)),
                    "Custom level mode should not list normal dungeon picks",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);

                wrapper.DisposeGame();
            }
            catch (Exception ex)
            {
                TestBase.AssertTrue(false, $"Custom level mode test failed: {ex.Message}", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static async Task StartNewGameFromMenu(GameCoordinator game)
        {
            await game.HandleInput(MainMenuHandler.NewFighterKey);
            if (game.CurrentState == GameState.MainMenu)
                await game.HandleInput(MainMenuHandler.NewFighterKey);
        }

        /// <summary>States <see cref="AdvanceToDungeonSelection"/> passed through (shown when it ends somewhere else).</summary>
        private static readonly List<string> _trail = new();

        private static async Task AdvanceToDungeonSelection(GameWrapper wrapper)
        {
            var game = wrapper.Game!;
            _trail.Clear();
            await StartNewGameFromMenu(game);
            _trail.Add(game.CurrentState.ToString());
            await game.HandleInput("2"); // skip training (Rebuild 1.8: no path intro)
            _trail.Add(game.CurrentState.ToString());
            await game.HandleInput("1"); // weapon (then the inventory hub, or the first dungeon on older flows)
            _trail.Add(game.CurrentState.ToString());
            // Rebuild 2.4: the loot reveal runs first (Continue walks it, applying each pre-marked choice).
            for (int guard = 0; guard < 60 && RPGGame.LootReveal.LootRevealSession.Active != null; guard++)
                await game.HandleInput("1");
            _trail.Add(game.CurrentState.ToString());
            if (game.CurrentState == GameState.DungeonCompletion)
                await game.HandleInput("1"); // dungeon selection
            else if (game.CurrentState == GameState.GameLoop)
                await game.HandleInput("1"); // enter dungeons
            if (game.CurrentState == GameState.Inventory)
                await game.HandleInput(InventoryMenuHandler.HubDungeonSelect); // the weapon pick lands on the inventory hub
            _trail.Add(game.CurrentState.ToString());
        }

        private static int FindCustomDungeonMenuInput(GameCoordinator game)
        {
            var dungeons = game.AvailableDungeons;
            if (dungeons == null)
                return -1;
            for (int i = 0; i < dungeons.Count; i++)
            {
                if (dungeons[i].Name == GameConstants.DungeonCustomLevelMenuName)
                    return i + 1;
            }
            return -1;
        }
    }
}
