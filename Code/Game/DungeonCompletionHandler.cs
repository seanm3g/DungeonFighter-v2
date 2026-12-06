namespace RPGGame
{
    using System;
    using System.Threading.Tasks;
    using RPGGame.UI;

    /// <summary>
    /// Handles dungeon completion screen and post-dungeon options.
    /// Extracted from Game.cs to manage dungeon completion flow.
    /// </summary>
    public class DungeonCompletionHandler
    {
        private GameStateManager stateManager;
        
        // Delegates
        public delegate Task OnStartDungeonSelection();
        public delegate void OnShowInventory();
        public delegate void OnShowSkillTree();
        public delegate void OnShowRegionTravel();
        public delegate void OnShowMainMenu();
        public delegate Task OnSaveGame();
        public delegate void OnShowMessage(string message);
        
        public event OnStartDungeonSelection? StartDungeonSelectionEvent;
        public event OnShowInventory? ShowInventoryEvent;
        public event OnShowSkillTree? ShowSkillTreeEvent;
        public event OnShowRegionTravel? ShowRegionTravelEvent;
        public event OnShowMainMenu? ShowMainMenuEvent;
        public event OnSaveGame? SaveGameEvent;
        public event OnShowMessage? ShowMessageEvent;

        public DungeonCompletionHandler(GameStateManager stateManager)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
        }

        /// <summary>
        /// Handle dungeon completion input
        /// </summary>
        public async Task HandleMenuInput(string input)
        {
            if (stateManager.CurrentPlayer == null) return;
            
            // Clear dungeon state
            stateManager.SetCurrentDungeon(null!);
            stateManager.SetCurrentRoom(null!);

            // The loot popup plays on its own clock; a key press only moves it to its next step. Once every item has
            // played it holds with the CONTINUE button: Continue closes it and goes on to the hub below.
            if (RPGGame.LootReveal.LootRevealPopup.Current is { } popup)
            {
                bool continuePressed = input == "1" || input == "enter" || input == "continue";
                if (!popup.AwaitingContinue || !continuePressed)
                {
                    RPGGame.LootReveal.LootRevealPopup.Skip();
                    return;
                }
                popup.Continue();
            }

            // Rebuild 2.4 (D4.5): the summary is up; now the loot reveals item by item, then Continue (the item stays in the bag).
            if (RPGGame.LootReveal.LootRevealSession.Active is { } reveal)
            {
                // Q5: a press while a beat is still animating finishes it first.
                if (UIManager.GetCustomUIManager() is RPGGame.UI.Avalonia.CanvasUICoordinator animCanvas && animCanvas.IsLootRevealAnimating)
                {
                    animCanvas.FinishLootRevealAnimation();
                    return;
                }
                if (!reveal.HandleInput(input))
                    ShowMessageEvent?.Invoke(reveal.AwaitingChoice
                        ? "Press Continue: the item goes to your bag."
                        : "Press Continue to see the rest of this item.");
                if (UIManager.GetCustomUIManager() is RPGGame.UI.Avalonia.CanvasUICoordinator revealCanvas && stateManager.CurrentPlayer != null)
                    revealCanvas.AppendLootRevealLines(stateManager.CurrentPlayer, reveal.TakeNewLines());
                return;
            }

            // Windowed game: the completion screen has a single Continue button that opens the inventory hub
            // (Dungeon Select, Skill Tree, Travel, Main Menu live there). MCP agents / headless bots keep the numeric menu.
            if (!RPGGame.MCP.MCPMode.IsActive)
            {
                if (input == "1" || input == "enter" || input == "continue")
                {
                    ShowInventoryEvent?.Invoke();
                }
                return;
            }

            switch (input)
            {
                case "1":
                    // Go to Dungeon Selection - clear display when leaving dungeon completion
                    ClearDisplayIfNeeded();
                    if (StartDungeonSelectionEvent != null)
                        await StartDungeonSelectionEvent.Invoke();
                    break;
                case "2":
                    // Show Inventory Menu - clear display when leaving dungeon completion
                    ClearDisplayIfNeeded();
                    // Let GameScreenCoordinator / ScreenTransitionProtocol transition to Inventory when the
                    // wired ShowInventory callback runs (avoids entering Inventory before that path, which
                    // would force a strip-only refresh instead of a full screen transition).
                    ShowInventoryEvent?.Invoke();
                    break;
                case "3":
                    ClearDisplayIfNeeded();
                    ShowSkillTreeEvent?.Invoke();
                    break;
                case "4":
                    // Travel to another region (level bands are fixed per region).
                    ClearDisplayIfNeeded();
                    ShowRegionTravelEvent?.Invoke();
                    break;
                case "0":
                    // Save and Exit - do NOT clear display (going to main menu).
                    // Await async save only; sync GetResult deadlocks Avalonia (same as Game Loop "0").
                    try
                    {
                        if (SaveGameEvent != null)
                            await SaveGameEvent.Invoke();
                    }
                    catch (Exception)
                    {
                        // Error already reported by save path; still return to main menu.
                    }
                    stateManager.TransitionToState(GameState.MainMenu);
                    ShowMainMenuEvent?.Invoke();
                    break;
                default:
                    ShowMessageEvent?.Invoke("Invalid choice. Please select 1, 2, 3, 4, or 0.");
                    break;
            }
        }
        
        /// <summary>
        /// Clears the display buffer when transitioning from dungeon completion.
        /// DisplayBufferManager and ScreenTransitionProtocol will handle suppression/restoration automatically.
        /// </summary>
        private void ClearDisplayIfNeeded()
        {
            // Display buffer management is now handled automatically by DisplayBufferManager
            // and ScreenTransitionProtocol, so no manual calls needed here
        }
    }
}

