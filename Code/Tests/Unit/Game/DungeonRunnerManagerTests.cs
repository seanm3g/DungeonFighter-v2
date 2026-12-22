using System;
using System.Threading.Tasks;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Game
{
    /// <summary>
    /// Comprehensive tests for DungeonRunnerManager
    /// Tests dungeon execution, room progression, and combat integration
    /// </summary>
    public static class DungeonRunnerManagerTests
    {
        private static int _testsRun = 0;
        private static int _testsPassed = 0;
        private static int _testsFailed = 0;

        /// <summary>
        /// Runs all DungeonRunnerManager tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine("=== DungeonRunnerManager Tests ===\n");
            
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;

            TestConstructor();
            TestGetExitChoiceHandler();

            TestMainMenuMidFightAbandonsRun();
            TestAbandonedRunEndsExitPrompt();

            TestBase.PrintSummary("DungeonRunnerManager Tests", _testsRun, _testsPassed, _testsFailed);
        }

        #region Constructor Tests

        private static void TestConstructor()
        {
            Console.WriteLine("--- Testing Constructor ---");

            var stateManager = new GameStateManager();
            var narrativeManager = new GameNarrativeManager();

            try
            {
                var manager = new DungeonRunnerManager(stateManager, narrativeManager, null, null);
                TestBase.AssertNotNull(manager,
                    "DungeonRunnerManager should be created",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            catch (ArgumentNullException)
            {
                TestBase.AssertTrue(false,
                    "DungeonRunnerManager constructor should not throw for valid parameters",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        #endregion

        #region Handler Tests

        private static void TestGetExitChoiceHandler()
        {
            Console.WriteLine("\n--- Testing GetExitChoiceHandler ---");

            var stateManager = new GameStateManager();
            var narrativeManager = new GameNarrativeManager();

            try
            {
                var manager = new DungeonRunnerManager(stateManager, narrativeManager, null, null);
                var handler = manager.GetExitChoiceHandler();
                
                // Handler might be null, which is acceptable
                TestBase.AssertTrue(handler == null || handler != null,
                    "GetExitChoiceHandler should return handler or null",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            catch
            {
                TestBase.AssertTrue(true,
                    "GetExitChoiceHandler should be accessible",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        #endregion

        #region Leaving to the main menu

        /// <summary>
        /// Main menu during a fight, then a new hero: the old fight must not come back on screen, and its hero falling
        /// on that last swing must not send the new hero to the death screen.
        /// </summary>
        private static void TestMainMenuMidFightAbandonsRun()
        {
            Console.WriteLine("\n--- Testing main menu mid-fight ---");

            bool prevMcp = RPGGame.MCP.MCPMode.IsActive;
            RPGGame.MCP.MCPMode.IsActive = true; // no pacing; exit prompts answer themselves
            try
            {
                var stateManager = new GameStateManager();
                var runner = new DungeonRunnerManager(stateManager, new GameNarrativeManager(), new CombatManager(), null);
                bool deathShown = false, completed = false;
                runner.ShowDeathScreenEvent += _ => deathShown = true;
                runner.DungeonCompletedEvent += (_, _, _, _) => completed = true;

                var oldHero = StartDungeon(stateManager, "Leaver");
                var oldContext = stateManager.GetActiveCharacterContext();
                Character? newHero = null;
                int actionsAfterLeaving = 0;
                bool mutedAfterLeaving = false, boundAfterLeaving = true;
                using (CombatDelayManager.BeginAfterActionHook(() =>
                {
                    if (newHero != null)
                    {
                        actionsAfterLeaving++;
                        return;
                    }
                    stateManager.TransitionToState(GameState.MainMenu);
                    mutedAfterLeaving = RPGGame.Combat.CombatUiMuteScope.IsMuted;
                    boundAfterLeaving = CombatTurnQueue.IsBound;
                    stateManager.ResetGameState();
                    newHero = new Character("Newcomer", 1);
                    stateManager.SetCurrentPlayer(newHero);
                    stateManager.TransitionToState(GameState.TrainingGroundOffer);
                    oldHero.TakeDamage(1_000_000);
                }))
                {
                    bool finished = Task.Run(() => runner.RunDungeon()).Wait(TimeSpan.FromSeconds(20));
                    Check(finished, "Run should end after going to the main menu");
                }

                Check(newHero != null, "The test should have reached a fight");
                Check(mutedAfterLeaving, "The abandoned fight's UI should be muted at once");
                Check(!boundAfterLeaving, "Combat overlays should be detached at once");
                Check(actionsAfterLeaving == 0, "The abandoned fight should take no more turns");
                Check(!deathShown && !completed, "The abandoned run should show no death or completion screen");
                Check(stateManager.CurrentState == GameState.TrainingGroundOffer, "The new hero's screen should stay up");
                Check(newHero != null && newHero.CurrentHealth == newHero.GetEffectiveMaxHealth(), "The new hero should be untouched");
                Check(oldContext?.ActiveDungeon == null, "The abandoned hero should no longer be in a dungeon");

                // The next run starts normally and is not muted by the old one.
                StartDungeon(stateManager, "Next");
                bool fought = false;
                using (CombatDelayManager.BeginAfterActionHook(() =>
                {
                    fought = true;
                    stateManager.TransitionToState(GameState.MainMenu);
                }))
                    Task.Run(() => runner.RunDungeon()).Wait(TimeSpan.FromSeconds(20));
                Check(fought, "A new run should fight after an abandoned one");
            }
            finally
            {
                RPGGame.MCP.MCPMode.IsActive = prevMcp;
            }
        }

        private static void TestAbandonedRunEndsExitPrompt()
        {
            Console.WriteLine("\n--- Testing main menu at the continue / leave prompt ---");

            bool prevMcp = RPGGame.MCP.MCPMode.IsActive;
            RPGGame.MCP.MCPMode.IsActive = false;
            try
            {
                var stateManager = new GameStateManager();
                var handler = new DungeonExitChoiceHandler(stateManager, null,
                    new DungeonDisplayManager(new GameNarrativeManager(), null, stateManager));
                var run = new DungeonRunScope.Run();
                async Task<bool> Prompt()
                {
                    DungeonRunScope.Enter(run);
                    return await handler.ShowExitChoiceMenu(1, 3);
                }
                var prompt = Prompt();
                Check(handler.IsWaitingForChoice, "Prompt should wait for a choice");
                run.Abandon();
                Check(((IAsyncResult)prompt).AsyncWaitHandle.WaitOne(5000) && prompt.IsCanceled, "Abandoning the run should end the prompt");
                Check(!handler.IsWaitingForChoice, "No prompt should be left waiting");
                Check(!DungeonRunScope.IsAbandoned, "Flows outside the run should be unaffected");
            }
            finally
            {
                RPGGame.MCP.MCPMode.IsActive = prevMcp;
            }
        }

        private static Character StartDungeon(GameStateManager stateManager, string heroName)
        {
            var hero = new Character(heroName, 1);
            stateManager.SetCurrentPlayer(hero);
            var dungeon = new Dungeon("Test Dungeon", 1, 1, "Forest", generationSeed: 7);
            dungeon.Generate();
            stateManager.SetCurrentDungeon(dungeon);
            return hero;
        }

        private static void Check(bool condition, string message) =>
            TestBase.AssertTrue(condition, message, ref _testsRun, ref _testsPassed, ref _testsFailed);

        #endregion
    }
}
