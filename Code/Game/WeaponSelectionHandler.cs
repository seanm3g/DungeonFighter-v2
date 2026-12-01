namespace RPGGame
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using RPGGame.UI.Avalonia;

    /// <summary>
    /// Handles weapon selection menu for new characters.
    /// Extracted from Game.cs to manage weapon selection flow.
    /// 
    /// Responsibilities:
    /// - Display available weapon options
    /// - Handle weapon selection input
    /// - Initialize character with selected weapon
    /// - Transition to the inventory (back from there goes to the game loop)
    /// </summary>
    public class WeaponSelectionHandler
    {
        private GameStateManager stateManager;
        private GameInitializationManager initializationManager;
        private IUIManager? customUIManager;
        private GameInitializer gameInitializer;
        private List<StartingWeapon>? availableWeapons;
        
        // Delegates
        public delegate void OnShowMessage(string message);
        
        public event OnShowMessage? ShowMessageEvent;

        public WeaponSelectionHandler(
            GameStateManager stateManager,
            GameInitializationManager initializationManager,
            IUIManager? customUIManager)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
            this.initializationManager = initializationManager ?? throw new ArgumentNullException(nameof(initializationManager));
            this.customUIManager = customUIManager;
            this.gameInitializer = new GameInitializer();
        }

        /// <summary>
        /// Display weapon selection screen.
        /// Uses GameScreenCoordinator for standardized screen transition.
        /// </summary>
        public void ShowWeaponSelection()
        {
            try
            {
                if (stateManager.CurrentPlayer == null)
                {
                    ShowMessageEvent?.Invoke("No character selected. Cannot show weapon selection.");
                    DebugLogger.Log("WeaponSelectionHandler", "CurrentPlayer is null");
                    return;
                }
                
                // Load weapons from starting gear
                availableWeapons = LoadStartingWeapons();
                
                if (availableWeapons == null || availableWeapons.Count == 0)
                {
                    ShowMessageEvent?.Invoke("No weapons available. Cannot show weapon selection.");
                    return;
                }
                
                // Use GameScreenCoordinator for standardized screen transition
                var screenCoordinator = new GameScreenCoordinator(stateManager);
                screenCoordinator.ShowWeaponSelection(availableWeapons);
            }
            catch (Exception ex)
            {
                ShowMessageEvent?.Invoke($"Error showing weapon selection: {ex.Message}");
                DebugLogger.Log("WeaponSelectionHandler", $"Error in ShowWeaponSelection: {ex}");
            }
        }

        /// <summary>
        /// Load starting weapons from game data
        /// </summary>
        private List<StartingWeapon> LoadStartingWeapons()
        {
            try
            {
                _ = GameConfiguration.Instance;
                return GameInitializer.BuildStarterWeaponsForMenu();
            }
            catch (Exception)
            {
                return GameInitializer.BuildStarterWeaponsForMenu();
            }
        }

        /// <summary>
        /// Handle weapon selection input (1-4 for weapons)
        /// </summary>
        /// <summary>Set by the handler wiring: starts the first dungeon when <see cref="FirstSixtySeconds.StraightIntoFirstDungeon"/> is on (off by default).</summary>
        public Func<Task>? StartFirstDungeon { get; set; }

        public async Task HandleMenuInput(string input)
        {
            if (stateManager.CurrentPlayer == null)
            {
                ShowMessageEvent?.Invoke("No character selected.");
                return;
            }
            int maxChoice = availableWeapons?.Count ?? 0;
            if (maxChoice == 0)
            {
                try
                {
                    _ = GameConfiguration.Instance;
                    maxChoice = GameInitializer.BuildStarterWeaponsForMenu().Count;
                }
                catch
                {
                    maxChoice = 0;
                }
            }

            if (int.TryParse(input?.Trim() ?? "", out int weaponChoice) && weaponChoice >= 1 && weaponChoice <= maxChoice && maxChoice > 0)
            {
                var player = stateManager.CurrentPlayer;
                if (!initializationManager.InitializeNewCharacter(player, weaponChoice))
                {
                    string detail = initializationManager.LastInitializationError?.Trim() ?? "";
                    ShowMessageEvent?.Invoke(string.IsNullOrEmpty(detail)
                        ? "Could not initialize your character with that weapon. Please try again."
                        : $"Could not initialize your character with that weapon: {detail}");
                    return;
                }

                if (player.Weapon == null)
                {
                    ShowMessageEvent?.Invoke("Your starter weapon could not be equipped. Please try again or restart.");
                    return;
                }

                // Ensure character is set in UI coordinator for persistent display
                if (customUIManager is CanvasUICoordinator canvasUI)
                {
                    canvasUI.SetCharacter(player);
                }

                if (FirstSixtySeconds.StraightIntoFirstDungeon && StartFirstDungeon != null)
                {
                    // Rebuild 1.8: no menus before the first fight. Weapon choice → the first room of the first dungeon.
                    await StartFirstDungeon();
                    return;
                }

                ShowMessageEvent?.Invoke(FirstSixtySeconds.RandomStartingArmor
                    ? $"You selected {player.Weapon.Name}. A random armor piece was added to your inventory."
                    : $"You selected {player.Weapon.Name}.");

                // Go straight to the inventory so the new hero can equip the starter armor; leaving it lands on the game loop.
                var screenCoordinator = new GameScreenCoordinator(stateManager);
                screenCoordinator.ShowInventory();
            }
            else
            {
                ShowMessageEvent?.Invoke(maxChoice > 0
                    ? $"Invalid choice. Please select 1-{maxChoice}."
                    : "Invalid choice. No starting weapons are configured.");
            }
        }
    }
}

