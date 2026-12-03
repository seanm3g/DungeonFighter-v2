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

        private static async Task StartNewGameFromMenu(GameCoordinator game)
        {
            await game.HandleInput(MainMenuHandler.NewFighterKey);
            if (game.CurrentState == GameState.MainMenu)
                await game.HandleInput(MainMenuHandler.NewFighterKey);
        }
    }
}
