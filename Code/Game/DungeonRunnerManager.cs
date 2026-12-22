namespace RPGGame
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using RPGGame.UI.Avalonia;
    using RPGGame.GameCore.Helpers;

    /// <summary>
    /// Facade for dungeon execution, room processing, and enemy encounters.
    /// Coordinates specialized managers for dungeon orchestration.
    /// 
    /// Refactored from 709 lines to ~200 lines using Facade + Manager pattern.
    /// Delegates to:
    /// - DungeonOrchestrator: Main dungeon flow
    /// - RoomProcessor: Room processing logic
    /// - EnemyEncounterHandler: Enemy encounter logic
    /// - DungeonRewardManager: Reward calculation and distribution
    /// </summary>
    public class DungeonRunnerManager
    {
        private readonly GameStateManager stateManager;
        private readonly GameNarrativeManager narrativeManager;
        private readonly CombatManager? combatManager;
        private readonly IUIManager? customUIManager;
        private readonly DungeonDisplayManager displayManager;
        private readonly DungeonExitChoiceHandler? exitChoiceHandler;
        private readonly ExplorationManager? explorationManager;
        
        private DungeonRunScope.Run? activeRun;
        private bool waitingForAbandonedRun;

        // Specialized managers
        private readonly DungeonOrchestrator orchestrator;
        private readonly RoomProcessor roomProcessor;
        private readonly EnemyEncounterHandler enemyEncounterHandler;
        private readonly DungeonRewardManager rewardManager;
        
        // Delegates for dungeon completion with reward data
        public delegate void DungeonCompletedHandler(int xpGained, Item? lootReceived, List<LevelUpInfo> levelUpInfos, List<Item> itemsFoundDuringRun);
        public delegate void ShowDeathScreenHandler(Character player);
        public delegate void DungeonExitedEarlyHandler();
        
        public event DungeonCompletedHandler? DungeonCompletedEvent;
        public event ShowDeathScreenHandler? ShowDeathScreenEvent;
        public event DungeonExitedEarlyHandler? DungeonExitedEarlyEvent;

        /// <summary>Pre-weapon Training Ground finished successfully; navigate to weapon selection.</summary>
        public event System.Action? PreWeaponTrainingCompleteNavigateToWeaponSelection;

        /// <summary>Player left the pre-weapon Training Ground early; show the offer screen again.</summary>
        public event System.Action? PreWeaponTrainingEarlyExitReturnToOffer;
        
        // Store last reward data for completion screen
        private int lastXPGained;
        private Item? lastLootReceived;
        private List<LevelUpInfo> lastLevelUpInfos = new List<LevelUpInfo>();

        public DungeonRunnerManager(
            GameStateManager stateManager,
            GameNarrativeManager narrativeManager,
            CombatManager? combatManager,
            IUIManager? customUIManager)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
            this.narrativeManager = narrativeManager ?? throw new ArgumentNullException(nameof(narrativeManager));
            this.combatManager = combatManager;
            this.customUIManager = customUIManager;
            this.displayManager = new DungeonDisplayManager(narrativeManager, customUIManager, stateManager);
            this.exitChoiceHandler = new DungeonExitChoiceHandler(stateManager, customUIManager, displayManager);
            this.explorationManager = new ExplorationManager();
            
            // Initialize specialized managers
            this.rewardManager = new DungeonRewardManager(stateManager);
            this.enemyEncounterHandler = new EnemyEncounterHandler(
                stateManager,
                combatManager,
                customUIManager,
                displayManager,
                OnPlayerDeath);
            this.roomProcessor = new RoomProcessor(
                stateManager,
                combatManager,
                customUIManager,
                displayManager,
                explorationManager,
                enemyEncounterHandler);
            this.orchestrator = new DungeonOrchestrator(
                stateManager,
                customUIManager,
                displayManager,
                roomProcessor,
                rewardManager,
                exitChoiceHandler,
                (System.Action<int, Item?, List<LevelUpInfo>, List<Item>>)OnDungeonCompleted,
                (System.Action)OnDungeonExitedEarly,
                () => PreWeaponTrainingCompleteNavigateToWeaponSelection?.Invoke(),
                () => PreWeaponTrainingEarlyExitReturnToOffer?.Invoke());

            stateManager.StateChanged += (_, e) =>
            {
                if (e.NewState == GameState.MainMenu)
                    AbandonActiveRun();
            };
        }

        /// <summary>
        /// Stops the run in progress (the player went to the main menu) and takes its combat overlays off the screen.
        /// The run unwinds on its own flow; see <see cref="DungeonRunScope"/>.
        /// </summary>
        private void AbandonActiveRun()
        {
            if (activeRun is not { IsAbandoned: false } run)
                return;
            run.Abandon();
            RPGGame.CombatTurnQueue.Unbind();
            RPGGame.CombatTurnAnnouncement.Reset();
            RPGGame.Combat.UI.DamageCalcPopup.Reset();
            RPGGame.Combat.Sequence.CombatSequencePresenter.CancelPlaybackHolds();
        }

        /// <summary>
        /// Fights share one <see cref="CombatManager"/>, so a new run waits for an abandoned one's last turn to finish
        /// (a second or two at most). False when the player moved on meanwhile and the new run should not start.
        /// </summary>
        private async Task<bool> WaitForAbandonedRunAsync()
        {
            if (activeRun is not { IsAbandoned: true } abandoned)
                return true;
            if (waitingForAbandonedRun)
                return false;
            var state = stateManager.CurrentState;
            var player = stateManager.CurrentPlayer;
            waitingForAbandonedRun = true;
            try { await abandoned.Finished; }
            finally { waitingForAbandonedRun = false; }
            return stateManager.CurrentState == state && ReferenceEquals(stateManager.CurrentPlayer, player);
        }

        /// <summary>Leaves an abandoned run's hero as leaving the dungeon does: healed, no run effects, no rewards.</summary>
        private static void CleanUpAbandonedRun(Character hero, CharacterContext? context)
        {
            RPGGame.Combat.Rules.DungeonContext.End(hero);
            RoomScouting.Clear(hero);
            hero.ResetCombo();
            RPGGame.Actions.RollModification.RollModificationManager.GetThresholdManager().ResetThresholds(hero);
            DungeonRunRecovery.RestoreAfterLeavingDungeon(hero);
            RPGGame.Combat.Narrative.VictoryLimerickService.Instance.ClearPrefetch();
            RPGGame.Combat.Narrative.VictoryLimerickService.Instance.SetFinaleRoomPrefetchAllowed(false);
            context?.ClearDungeonState();
        }
        
        /// <summary>
        /// Get the exit choice handler for input routing
        /// </summary>
        public DungeonExitChoiceHandler? GetExitChoiceHandler() => exitChoiceHandler;

        /// <summary>
        /// Run the entire dungeon
        /// </summary>
        /// <param name="character">Optional character to run dungeon with. If null, uses active character from stateManager.</param>
        public async Task RunDungeon(Character? character = null)
        {
            DebugLogger.Log("DungeonRunnerManager", $"CombatManager: {(combatManager != null ? "initialized" : "null")}");
            
            if (!await WaitForAbandonedRunAsync())
                return;

            // Use provided character or fallback to active character
            var activeCharacter = character ?? stateManager.CurrentPlayer;
            
            if (activeCharacter == null || stateManager.CurrentDungeon == null || combatManager == null)
            {
                DungeonErrorHandler.HandleMissingComponents(stateManager, customUIManager);
                return;
            }
            
            // Store dungeon state in character context for multi-character support
            var context = stateManager.GetActiveCharacterContext();
            if (context != null && stateManager.CurrentDungeon != null)
            {
                context.ActiveDungeon = stateManager.CurrentDungeon;
                context.SnapshotInventory();
            }
            
            var run = new DungeonRunScope.Run();
            activeRun = run;
            DungeonRunScope.Enter(run);
            try
            {
                await orchestrator.RunDungeon();
            }
            catch (OperationCanceledException) when (run.IsAbandoned)
            {
                CleanUpAbandonedRun(activeCharacter, context);
                return;
            }
            finally
            {
                if (ReferenceEquals(activeRun, run))
                    activeRun = null;
                run.Finish();
            }
            
            // Clear dungeon state from character context when dungeon completes or exits
            if (context != null)
            {
                // Only clear if we're no longer in dungeon state
                if (stateManager.CurrentState != GameState.Dungeon && stateManager.CurrentState != GameState.Combat)
                {
                    context.ClearDungeonState();
                }
            }
        }
        
        /// <summary>
        /// Get the last reward data from dungeon completion
        /// </summary>
        public (int xpGained, Item? lootReceived, List<LevelUpInfo> levelUpInfos) GetLastRewardData()
        {
            return (lastXPGained, lastLootReceived, lastLevelUpInfos);
        }
        
        /// <summary>
        /// Event handler for dungeon completion
        /// </summary>
        private void OnDungeonCompleted(int xpGained, Item? lootReceived, List<LevelUpInfo> levelUpInfos, List<Item> itemsFoundDuringRun)
        {
            lastXPGained = xpGained;
            lastLootReceived = lootReceived;
            lastLevelUpInfos = levelUpInfos ?? new List<LevelUpInfo>();
            DungeonCompletedEvent?.Invoke(xpGained, lootReceived, levelUpInfos ?? new List<LevelUpInfo>(), itemsFoundDuringRun);
        }
        
        /// <summary>
        /// Event handler for player death
        /// </summary>
        private void OnPlayerDeath(Character player)
        {
            ShowDeathScreenEvent?.Invoke(player);
        }
        
        /// <summary>
        /// Event handler for early dungeon exit
        /// </summary>
        private void OnDungeonExitedEarly()
        {
            DungeonExitedEarlyEvent?.Invoke();
        }
    }
}

