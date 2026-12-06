namespace RPGGame
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
    using RPGGame.UI.Avalonia;
    using RPGGame.UI.Avalonia.Renderers.Inventory;
    using RPGGame.Handlers.Inventory;
    using static RPGGame.Handlers.Inventory.ComboPointerInput;
    using static RPGGame.UI.Avalonia.UIConstants.MenuOptions;

    /// <summary>
    /// Handles inventory menu display and item management.
    /// Facade coordinator that delegates to specialized managers.
    /// 
    /// Responsibilities:
    /// - Display inventory
    /// - Coordinate item equipping/unequipping/discarding
    /// - Coordinate multi-step inventory actions
    /// - Coordinate combo management
    /// </summary>
    public class InventoryMenuHandler
    {
        private GameStateManager stateManager;
        private IUIManager? customUIManager;
        
        // Specialized managers using composition pattern
        private readonly InventoryStateManager stateTracker;

        /// <summary>MCP/agent: read-only view of which inventory prompt is open.</summary>
        public InventoryStateManager StateTracker => stateTracker;
        private readonly InventoryItemActionHandler itemActionHandler;
        private readonly InventoryItemComparisonHandler itemComparisonHandler;
        private readonly InventoryComboManager comboManager;
        private readonly InventoryTradeUpHandler tradeUpHandler;
        
        // Delegates
        public delegate void OnShowMessage(string message);
        public delegate void OnShowInventory();
        public delegate void OnShowGameLoop();
        
        public event OnShowMessage? ShowMessageEvent;
        public event OnShowInventory? ShowInventoryEvent;
        public event OnShowGameLoop? ShowGameLoopEvent;

        /// <summary>
        /// Inventory is the hub screen: its side buttons (Dungeon Select, Skill Tree, Main Menu, Settings) raise this with
        /// one of the <c>Hub*</c> commands. When unwired (tests / headless) those buttons do nothing and 0 keeps returning
        /// to the game loop.
        /// </summary>
        public event Func<string, Task>? HubCommandEvent;

        public const string HubDungeonSelect = "hub:dungeon";
        public const string HubSkillTree = "hub:skilltree";
        public const string HubTradeUp = "hub:tradeup";
        public const string HubEditSequence = "hub:sequence";
        public const string HubMainMenu = "hub:mainmenu";
        public const string HubSettings = "hub:settings";
        public const string HubQuit = "hub:quit";

        /// <summary>
        /// Keyboard shortcuts for the hub (D dungeon select; I / K / E / T switch to the Inventory / Skills / Actions /
        /// Trade Up tab). Number keys keep their old inventory meaning.
        /// </summary>
        private static string? HubCommandForKey(string input) => input.ToLowerInvariant() switch
        {
            "d" => HubDungeonSelect,
            "i" => HubTabBar.InventoryToken,
            "k" => HubTabBar.SkillsToken,
            "t" => HubTabBar.TradeUpToken,
            "e" => HubTabBar.ActionsToken,
            _ => null
        };

        public InventoryMenuHandler(GameStateManager stateManager, IUIManager? customUIManager)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
            this.customUIManager = customUIManager;
            
            // Initialize managers
            this.stateTracker = new InventoryStateManager();
            this.itemActionHandler = new InventoryItemActionHandler(stateManager, customUIManager, stateTracker);
            this.itemComparisonHandler = new InventoryItemComparisonHandler(stateManager, customUIManager, stateTracker);
            this.comboManager = new InventoryComboManager(stateManager, customUIManager, stateTracker, itemActionHandler);
            this.tradeUpHandler = new InventoryTradeUpHandler(stateManager, customUIManager, stateTracker);
            
            // Wire up events
            itemActionHandler.ShowMessageEvent += (msg) => ShowMessageEvent?.Invoke(msg);
            itemActionHandler.ShowInventoryEvent += () => ShowInventoryEvent?.Invoke();
            itemComparisonHandler.ShowMessageEvent += (msg) => ShowMessageEvent?.Invoke(msg);
            itemComparisonHandler.ShowInventoryEvent += () => ShowInventoryEvent?.Invoke();
            comboManager.ShowMessageEvent += (msg) => ShowMessageEvent?.Invoke(msg);
            comboManager.ShowInventoryEvent += () => ShowInventoryEvent?.Invoke();
            tradeUpHandler.ShowMessageEvent += (msg) => ShowMessageEvent?.Invoke(msg);
            tradeUpHandler.ShowInventoryEvent += () => ShowInventoryEvent?.Invoke();
        }

        /// <summary>
        /// Display the inventory menu.
        /// 
        /// NOTE: This method now delegates to Game.ShowInventory() via the
        /// ShowInventoryEvent, which uses GameScreenCoordinator for rendering.
        /// This keeps all screen rendering logic centralized.
        /// </summary>
        public void ShowInventory()
        {
            // Trigger the event, which will call Game.ShowInventory(),
            // which delegates to GameScreenCoordinator.ShowInventory().
            // This ensures all inventory screen rendering goes through
            // the centralized coordinator.
            ShowInventoryEvent?.Invoke();
        }

        /// <summary>
        /// Mouse: right-click a filled action strip card in inventory removes that sequence slot.
        /// Uses the same path as right-panel <see cref="ComboPointerInput.Kind.SequenceRemove"/> (<c>cpi:rm:N</c>):
        /// weapon-required basics stay protected; when not in combo management, equip/compare/trade flows block this
        /// (same as other <c>cpi:</c> tokens).
        /// </summary>
        /// <returns>True when the remove path ran (including when removal was refused for weapon rules).</returns>
        public bool TryHandleStripRightClickRemove(int slotIndex)
        {
            if (stateManager.CurrentState != GameState.Inventory || stateManager.CurrentPlayer == null)
                return false;

            var combo = stateManager.CurrentPlayer.GetComboActions();
            if (combo == null || combo.Count == 0 || slotIndex < 0 || slotIndex >= combo.Count)
                return false;

            if (!stateTracker.InComboManagement && stateTracker.IsAnySelectionActive())
                return false;

            comboManager.HandleComboPointerInput($"{Prefix}rm:{slotIndex}");
            return true;
        }

        /// <summary>
        /// Re-renders inventory or combo management after left-panel chrome changes (e.g. collapsing STATS).
        /// <see cref="RenderCoordinator.PerformRender"/> suppresses display-buffer rendering in <see cref="GameState.Inventory"/>,
        /// so <c>ForceFullLayoutRender</c> does not redraw CanvasRenderer content or the action-info strip.
        /// </summary>
        public void RefreshInventoryScreen()
        {
            var player = stateManager.CurrentPlayer ?? stateManager.GetActiveCharacter();
            if (player == null || customUIManager is not CanvasUICoordinator canvasUI)
                return;
            if (stateManager.CurrentState != GameState.Inventory)
                return;
            if (stateTracker.InComboManagement)
                canvasUI.RenderComboManagement(player);
            else if ((stateTracker.WaitingForTradeUpConfirmation || stateTracker.WaitingForRaritySelection)
                && tradeUpHandler.RefreshOpenPrompt())
            {
                // Trade Up stays open through hover / left-panel redraws (playtest 2026-11-21).
            }
            else
            {
                var inv = stateManager.CurrentInventory ?? player.Inventory ?? new List<Item>();
                if (stateTracker.WaitingForComparisonChoice
                    && stateTracker.SelectedItemIndex >= 0
                    && stateTracker.SelectedItemIndex < inv.Count
                    && !string.IsNullOrEmpty(stateTracker.SelectedSlot))
                {
                    var newItem = inv[stateTracker.SelectedItemIndex];
                    Item? currentItem = player.Equipment.GetSlotItem(stateTracker.SelectedSlot);
                    canvasUI.RenderItemComparison(player, newItem, currentItem, stateTracker.SelectedSlot, stateTracker.SelectedItemIndex);
                }
                else if (stateTracker.WaitingForItemSelection)
                {
                    string prompt = stateTracker.ItemSelectionAction == "discard"
                        ? "Select Item to Discard"
                        : "Select Item to Equip";
                    canvasUI.RenderItemSelectionPrompt(
                        player,
                        inv,
                        prompt,
                        stateTracker.ItemSelectionAction,
                        stateTracker.ItemSortMode,
                        stateTracker.HideRequirementBlockedItems,
                        stateTracker.InventoryEquipSlotFilter,
                        stateTracker.InventoryMaterialFilter);
                }
                else if (stateTracker.WaitingForSlotSelection)
                    canvasUI.RenderSlotSelectionPrompt(player);
                else
                    canvasUI.RenderInventory(
                        player,
                        inv,
                        stateTracker.WaitingForMenuMutatingActionConfirmation ? stateTracker.PendingMutatingMenuChoice : null,
                        stateTracker.ItemSortMode,
                        stateTracker.HideRequirementBlockedItems,
                        stateTracker.InventoryEquipSlotFilter,
                        stateTracker.InventoryMaterialFilter);
            }
        }

        /// <summary>
        /// Handle inventory menu input
        /// </summary>
        public void HandleMenuInput(string input)
        {
            if (!string.IsNullOrEmpty(input))
                input = input.Trim();
            if (string.IsNullOrEmpty(input))
                return;
            if (stateManager.CurrentPlayer == null) return;

            if (TryHandleEscapeMenuInput(input))
                return;

            // Action Sequence editor: F1 flips the sequence above / below the action library.
            if (stateTracker.InComboManagement && string.Equals(input, "f1", StringComparison.OrdinalIgnoreCase))
            {
                RPGGame.UI.ActionSequenceEditorLayout.ToggleSequenceBelow();
                RefreshInventoryScreen();
                return;
            }
            if (stateTracker.InComboManagement && TryGetInventoryItemScrollDelta(input, out int libraryDelta))
            {
                RPGGame.UI.ActionSequenceEditorLayout.LibraryScrollRow =
                    Math.Max(0, RPGGame.UI.ActionSequenceEditorLayout.LibraryScrollRow + Math.Sign(libraryDelta) * (Math.Abs(libraryDelta) > 1 ? 2 : 1));
                RefreshInventoryScreen();
                return;
            }

            if (TryHandleHubCommand(input))
                return;

            if (TryHandleInventoryViewShortcut(input))
                return;

            if (TryHandleInventoryItemScrollInput(input))
                return;

            if (TryHandleDetailViewInput(input))
                return;

            // Combo management screen: mouse tokens before keyboard handler
            if (stateTracker.InComboManagement)
            {
                if (!string.IsNullOrEmpty(input) && input.StartsWith(Prefix, StringComparison.Ordinal))
                {
                    comboManager.HandleComboPointerInput(input);
                    return;
                }
                comboManager.HandleComboManagementInput(input);
                return;
            }
            
            // Handle comparison choice (1=old item, 2=new item, 0=cancel)
            if (stateTracker.WaitingForComparisonChoice && int.TryParse(input, out int comparisonChoice))
            {
                itemComparisonHandler.HandleComparisonChoice(comparisonChoice, itemActionHandler);
                return;
            }
            
            // Handle multi-step actions (item selection, slot selection)
            if (stateTracker.WaitingForItemSelection && int.TryParse(input, out int itemChoice))
            {
                if (itemChoice == 0)
                {
                    stateTracker.WaitingForItemSelection = false;
                    ShowMessageEvent?.Invoke("Cancelled.");
                    ShowInventoryEvent?.Invoke();
                    return;
                }
                
                if (!TryResolveVisibleItemChoice(itemChoice, out int itemIndex, out string selectionError))
                {
                    ShowMessageEvent?.Invoke(selectionError);
                    RefreshInventoryScreen();
                    return;
                }
                stateTracker.WaitingForItemSelection = false;
                
                if (stateTracker.ItemSelectionAction == "equip")
                {
                    itemComparisonHandler.ShowItemComparison(itemIndex);
                }
                else if (stateTracker.ItemSelectionAction == "discard")
                {
                    itemActionHandler.DiscardItem(itemIndex);
                }
                
                stateTracker.ItemSelectionAction = "";
                return;
            }
            
            if (stateTracker.WaitingForSlotSelection && int.TryParse(input, out int slotChoice))
            {
                stateTracker.WaitingForSlotSelection = false;
                
                if (slotChoice == 0)
                {
                    ShowMessageEvent?.Invoke("Cancelled.");
                    ShowInventoryEvent?.Invoke();
                    return;
                }
                
                itemActionHandler.UnequipItem(slotChoice);
                return;
            }
            
            // Handle rarity selection for trade-up
            if (stateTracker.WaitingForRaritySelection && int.TryParse(input, out int rarityChoice))
            {
                stateTracker.WaitingForRaritySelection = false;
                
                // No cancel option - must complete trade-up once started
                if (rarityChoice == 0)
                {
                    ShowMessageEvent?.Invoke("You must select a rarity to trade up. Cannot cancel.");
                    stateTracker.WaitingForRaritySelection = true; // Keep waiting
                    return;
                }
                
                // Get available rarities
                var rarityGroups = stateManager.CurrentInventory
                    .Where(InventoryTradeUpHandler.IsTradeUpCandidate)
                    .GroupBy(item => item.Rarity ?? "Common")
                    .Where(group => group.Count() >= 5)
                    .OrderBy(group => GetRarityOrder(group.Key))
                    .Where(group => GetNextRarity(group.Key) != null)
                    .ToList();
                
                if (rarityChoice > 0 && rarityChoice <= rarityGroups.Count)
                {
                    var selectedRarity = rarityGroups[rarityChoice - 1].Key;
                    tradeUpHandler.ShowTradeUpPreview(selectedRarity);
                }
                else
                {
                    ShowMessageEvent?.Invoke("Invalid rarity selection.");
                    stateTracker.WaitingForRaritySelection = true; // Keep waiting
                }
                return;
            }
            
            // Handle trade-up confirmation
            if (stateTracker.WaitingForTradeUpConfirmation && int.TryParse(input, out int confirmationChoice))
            {
                if (confirmationChoice == 1 && !string.IsNullOrEmpty(stateTracker.SelectedTradeUpRarity))
                {
                    // Confirm trade-up
                    stateTracker.WaitingForTradeUpConfirmation = false;
                    tradeUpHandler.PerformTradeUp(stateTracker.SelectedTradeUpRarity);
                    stateTracker.SelectedTradeUpRarity = null;
                }
                else if (confirmationChoice == 0)
                {
                    // No cancel option - must complete trade-up once started
                    ShowMessageEvent?.Invoke("You must confirm the trade-up. Press 1 to confirm.");
                    // Keep waiting for confirmation
                }
                else
                {
                    ShowMessageEvent?.Invoke("Invalid choice. Press 1 to confirm the trade-up.");
                }
                return;
            }

            // Confirm equip / unequip / discard / trade-up menu choice before starting sub-flows
            if (stateTracker.WaitingForMenuMutatingActionConfirmation)
            {
                if (!int.TryParse(input, out int menuConfirmDigit))
                {
                    ShowMessageEvent?.Invoke("Press 1 to continue or 0 to cancel.");
                    return;
                }
                if (menuConfirmDigit == 0)
                {
                    stateTracker.WaitingForMenuMutatingActionConfirmation = false;
                    stateTracker.PendingMutatingMenuChoice = "";
                    ShowMessageEvent?.Invoke("Cancelled.");
                    ShowInventoryEvent?.Invoke();
                    return;
                }
                if (menuConfirmDigit != 1)
                {
                    ShowMessageEvent?.Invoke("Press 1 to continue or 0 to cancel.");
                    return;
                }
                string pendingMenu = stateTracker.PendingMutatingMenuChoice;
                stateTracker.WaitingForMenuMutatingActionConfirmation = false;
                stateTracker.PendingMutatingMenuChoice = "";
                switch (pendingMenu)
                {
                    case "1":
                        itemActionHandler.PromptEquipItem();
                        break;
                    case "2":
                        itemActionHandler.PromptUnequipItem();
                        break;
                    case "3":
                        itemActionHandler.PromptDiscardItem();
                        break;
                    case "4":
                        tradeUpHandler.PromptTradeUp();
                        break;
                }
                return;
            }

            // Mouse: right-panel sequence/pool (cpi:…) — ignore during equip/compare/trade flows
            if (!string.IsNullOrEmpty(input) && input.StartsWith(Prefix, StringComparison.Ordinal))
            {
                if (stateTracker.IsAnySelectionActive())
                    return;
                comboManager.HandleComboPointerInput(input);
                return;
            }
            
            // If waiting for item/slot selection or comparison choice but input is not numeric, ignore it
            // This prevents non-numeric keys from triggering normal menu actions
            if (stateTracker.IsAnySelectionActive())
            {
                // Only allow numeric input or cancel (0) when waiting for selection
                if (!stateTracker.IsValidSelectionInput(input, out string? errorMessage))
                {
                    if (errorMessage != null)
                    {
                        ShowMessageEvent?.Invoke(errorMessage);
                    }
                    return;
                }
            }
            
            // Normal menu actions: equip opens item selection immediately; other mutating actions use WaitingForMenuMutatingActionConfirmation.
            switch (input)
            {
                case "*":
                    itemActionHandler.AutoEquipEmptySlots();
                    break;
                case "1":
                case "2":
                case "3":
                case "4":
                    if (stateTracker.WaitingForComparisonChoice || stateTracker.WaitingForItemSelection
                        || stateTracker.WaitingForSlotSelection || stateTracker.WaitingForRaritySelection
                        || stateTracker.WaitingForTradeUpConfirmation)
                        return;
                    if (input == "1")
                    {
                        itemActionHandler.PromptEquipItem();
                        break;
                    }
                    stateTracker.WaitingForMenuMutatingActionConfirmation = true;
                    stateTracker.PendingMutatingMenuChoice = input;
                    ShowMessageEvent?.Invoke(GetMutatingMenuConfirmMessage(input));
                    ShowInventoryEvent?.Invoke();
                    break;
                case "5" when DevBuild.IsEnabled:
                    if (stateTracker.WaitingForComparisonChoice || stateTracker.WaitingForItemSelection
                        || stateTracker.WaitingForSlotSelection || stateTracker.WaitingForRaritySelection
                        || stateTracker.WaitingForTradeUpConfirmation)
                        return;
                    RequestLabSnapshotCapture();
                    break;
                case "0":
                    if (HubCommandEvent != null && IsHubLayout)
                    {
                        // Main Menu / Settings / Quit live in the Esc menu on the hub.
                        SetEscapeMenuOpen(true);
                        break;
                    }
                    stateManager.TransitionToState(GameState.GameLoop);
                    ShowGameLoopEvent?.Invoke();
                    break;
                default:
                    ShowMessageEvent?.Invoke($"Invalid choice. Press 1-{(DevBuild.IsEnabled ? 5 : 4)}, * (auto-equip), + (sort), - (requirements filter), / (cycle slot filter), M (cycle material filter), F1 (detail view), D (dungeons), K (skill tree), T (trade up), E (edit action sequence), or 0 / Esc (menu).");
                    break;
            }
        }

        /// <summary>True when the inventory is the game hub (canvas UI, not an MCP agent session).</summary>
        public bool IsHubLayout => customUIManager is CanvasUICoordinator && !RPGGame.MCP.MCPMode.IsActive;

        /// <summary>
        /// Hub buttons and their letter shortcuts. Only from the plain inventory (no equip / compare / trade prompt open,
        /// not inside the Action Sequence editor).
        /// </summary>
        private bool TryHandleHubCommand(string input)
        {
            string? command = input.StartsWith("hub:", StringComparison.Ordinal) ? input : (IsHubLayout ? HubCommandForKey(input) : null);
            if (command == null)
                return false;
            if (HubTabBar.ParseToken(command) is HubTab tab)
            {
                OpenTab(tab);
                return true;
            }
            if (command == HubSettings)
            {
                _ = HubCommandEvent?.Invoke(command);
                return true;
            }
            // The Enter Dungeon panel is on every hub tab (Actions, Trade Up and their prompts included): a click on it
            // leaves whatever is open, like a tab switch. Its D shortcut stays limited to the plain inventory.
            if (input == HubDungeonSelect && HubCommandEvent != null)
            {
                SetEscapeMenuOpen(false, refresh: false);
                if (stateTracker.IsAnySelectionActive() || stateTracker.WaitingForMenuMutatingActionConfirmation || stateTracker.WaitingForComparisonChoice)
                    stateTracker.ResetItemActionStates();
                stateTracker.InComboManagement = false;
                _ = HubCommandEvent.Invoke(command);
                return true;
            }
            if (stateTracker.InComboManagement || stateTracker.IsAnySelectionActive()
                || stateTracker.WaitingForMenuMutatingActionConfirmation || stateTracker.WaitingForComparisonChoice)
                return input.StartsWith("hub:", StringComparison.Ordinal);

            switch (command)
            {
                case HubTradeUp:
                    tradeUpHandler.PromptTradeUp();
                    return true;
                case HubEditSequence:
                    comboManager.ShowComboManagement();
                    return true;
                default:
                    if (HubCommandEvent != null)
                        _ = HubCommandEvent.Invoke(command);
                    return true;
            }
        }

        /// <summary>
        /// Switches the hub's center tab. Works from the inventory, the Action Sequence editor and (via
        /// <see cref="HandleHubInputFromOtherScreen"/>) the skill tree. A trade-up that has started must finish first, and
        /// an open equip / compare prompt is cancelled.
        /// </summary>
        public void OpenTab(HubTab tab)
        {
            // A trade-up only spends items on confirm, so leaving its screens just cancels it.
            SetEscapeMenuOpen(false, refresh: false);
            if (stateTracker.IsAnySelectionActive() || stateTracker.WaitingForMenuMutatingActionConfirmation || stateTracker.WaitingForComparisonChoice)
                stateTracker.ResetItemActionStates();

            if (tab == HubTab.Skills)
            {
                stateTracker.InComboManagement = false;
                if (stateManager.CurrentState != GameState.SkillTree)
                    _ = HubCommandEvent?.Invoke(HubSkillTree);
                return;
            }

            if (stateManager.CurrentState != GameState.Inventory)
            {
                stateTracker.InComboManagement = false;
                ShowInventoryEvent?.Invoke();
            }

            switch (tab)
            {
                case HubTab.Inventory:
                    if (!TryCloseActionSequenceEditor())
                        RefreshInventoryScreen();
                    break;
                case HubTab.Actions:
                    if (!stateTracker.InComboManagement)
                        comboManager.ShowComboManagement();
                    break;
                case HubTab.TradeUp:
                    stateTracker.InComboManagement = false;
                    tradeUpHandler.PromptTradeUp();
                    break;
            }
        }

        /// <summary>Hub tab / Dungeon Select clicks made while another hub screen (the skill tree) is up.</summary>
        public void HandleHubInputFromOtherScreen(string input)
        {
            if (HubTabBar.ParseToken(input) is HubTab tab)
                OpenTab(tab);
            else if (input.StartsWith("hub:", StringComparison.Ordinal) && HubCommandEvent != null)
                _ = HubCommandEvent.Invoke(input);
        }

        /// <summary>True while the hub's Esc menu (Resume / Settings / Main Menu / Quit) is showing.</summary>
        public bool IsEscapeMenuOpen => HubEscapeMenu.IsOpen;

        /// <summary>
        /// Re-renders the current screen when it is not the inventory (skill tree, dungeon select) so the Esc menu shows
        /// or hides there. Wired by <see cref="Game"/>; unset in tests / headless.
        /// </summary>
        public System.Action? RefreshOtherHubScreen { get; set; }

        /// <summary>Hub screens where Esc opens the Esc menu instead of going back.</summary>
        public static bool IsHubScreenState(GameState state) =>
            state == GameState.Inventory || state == GameState.SkillTree || state == GameState.DungeonSelection;

        private void SetEscapeMenuOpen(bool open, bool refresh = true)
        {
            if (HubEscapeMenu.IsOpen == open)
                return;
            HubEscapeMenu.IsOpen = open;
            if (!refresh)
                return;
            if (stateManager.CurrentState == GameState.Inventory)
                RefreshInventoryScreen();
            else
                RefreshOtherHubScreen?.Invoke();
        }

        /// <summary>
        /// Esc on any hub screen (inventory and its prompts, Actions, Trade Up, Skills, Dungeon Select) opens or closes
        /// the Esc menu; nothing underneath is cancelled, so Resume returns to the same screen. False when not on the hub
        /// layout (MCP / headless), where Esc keeps its old back behaviour.
        /// </summary>
        public bool TryToggleEscapeMenu()
        {
            if (!IsHubLayout || HubCommandEvent == null || !IsHubScreenState(stateManager.CurrentState))
                return false;
            SetEscapeMenuOpen(!HubEscapeMenu.IsOpen);
            return true;
        }

        /// <summary>
        /// While the Esc menu is open: its buttons and 1-5 act, anything else is ignored. Called for every hub screen
        /// (the router sends skill tree / dungeon select input here first).
        /// </summary>
        public bool TryHandleEscapeMenuInput(string input)
        {
            if (!HubEscapeMenu.IsOpen)
                return false;
            if (!IsHubScreenState(stateManager.CurrentState) || !IsHubLayout)
            {
                HubEscapeMenu.IsOpen = false;
                return false;
            }

            string? token = input;
            if (input.Length == 1 && char.IsDigit(input[0]))
            {
                int n = input[0] - '0';
                token = n >= 1 && n <= HubEscapeMenu.Options.Length ? HubEscapeMenu.Options[n - 1].Token : null;
            }

            switch (token)
            {
                case HubEscapeMenu.ResumeToken:
                    SetEscapeMenuOpen(false);
                    break;
                case HubSettings:
                    // Settings opens in its own window; the menu stays up behind it.
                    _ = HubCommandEvent?.Invoke(HubSettings);
                    break;
                case HubEscapeMenu.SnapshotToken when DevBuild.IsEnabled:
                    SetEscapeMenuOpen(false);
                    RequestLabSnapshotCapture();
                    break;
                case HubMainMenu:
                case HubQuit:
                    HubEscapeMenu.IsOpen = false;
                    _ = HubCommandEvent?.Invoke(token);
                    break;
            }
            return true;
        }

        /// <summary>Closes the Action Sequence editor back to the inventory (Esc). False when it was not open.</summary>
        public bool TryCloseActionSequenceEditor()
        {
            if (!stateTracker.InComboManagement)
                return false;
            comboManager.HandleComboPointerInput($"{Prefix}back");
            return true;
        }

        private bool TryHandleInventoryViewShortcut(string input)
        {
            string normalized = input.Trim();
            if (string.Equals(normalized, "m", StringComparison.OrdinalIgnoreCase))
                normalized = "m";
            if (normalized != "+" && normalized != "-" && normalized != "/" && normalized != "m")
                return false;

            bool allowSlotCycle = CanCycleInventorySlotFilterShortcut();
            bool allowSortAndReqFilter = IsMainInventoryListVisible();

            if (normalized == "/" || normalized == "m")
            {
                if (!allowSlotCycle)
                    return true;
            }
            else
            {
                if (!allowSortAndReqFilter)
                    return true;
            }

            if (customUIManager is CanvasUICoordinator canvasUI)
                canvasUI.ResetInventoryItemScroll();

            if (normalized == "+")
            {
                var sortMode = stateTracker.CycleItemSortMode();
                ShowMessageEvent?.Invoke($"Inventory sort: {GetInventorySortLabel(sortMode)}.");
            }
            else if (normalized == "-")
            {
                stateTracker.HideRequirementBlockedItems = !stateTracker.HideRequirementBlockedItems;
                ShowMessageEvent?.Invoke(stateTracker.HideRequirementBlockedItems
                    ? "Inventory filter: hiding items with unmet requirements."
                    : "Inventory filter: showing all items.");
            }
            else if (normalized == "m")
            {
                var player = stateManager.CurrentPlayer;
                var inv = stateManager.CurrentInventory ?? player?.Inventory;
                string? material = stateTracker.CycleInventoryMaterialFilter(inv);
                ShowMessageEvent?.Invoke(material == null
                    ? (InventoryStateManager.GetInventoryMaterials(inv).Count == 0
                        ? "Inventory material filter: no materials in bag."
                        : "Inventory material filter: off (all materials visible).")
                    : $"Inventory material filter: {material} only.");
            }
            else
            {
                stateTracker.CycleInventoryEquipSlotFilter();
                string? slot = stateTracker.InventoryEquipSlotFilter;
                ShowMessageEvent?.Invoke(slot == null
                    ? "Inventory bag slot filter: off (all equipment types visible)."
                    : $"Inventory bag slot filter: {InventoryScreenRenderer.GetInventoryEquipSlotFilterDisplayName(slot)} only.");
            }

            RefreshInventoryScreen();
            return true;
        }

        /// <summary>
        /// F1 toggles the detail view; <c>invgrid</c> (header button) switches between the new icon grid and the old list;
        /// <c>invsel:N</c> (detail-view row or grid tile click) picks the item described on the right.
        /// New inventory drag and drop: <c>invequip:N</c> equips a bag item into its own slot, <c>invunequip:slot</c> moves gear to the bag;
        /// <c>invslot:slot</c> (paper-doll or left-panel gear click) describes that equipped item in the pane.
        /// All only act on the main inventory list and are swallowed otherwise.
        /// </summary>
        private bool TryHandleDetailViewInput(string input)
        {
            bool isToggle = string.Equals(input, "f1", StringComparison.OrdinalIgnoreCase);
            bool isGridToggle = string.Equals(input, InventoryDetailViewState.ToggleGridInput, StringComparison.Ordinal);
            bool isSelect = input.StartsWith(InventoryDetailViewState.SelectInputPrefix, StringComparison.Ordinal);
            bool isSlotClick = input.StartsWith(InventoryDetailViewState.SlotInputPrefix, StringComparison.Ordinal);
            bool isDropEquip = input.StartsWith(InventoryDetailViewState.DropEquipPrefix, StringComparison.Ordinal);
            bool isDropUnequip = input.StartsWith(InventoryDetailViewState.DropUnequipPrefix, StringComparison.Ordinal);
            if (!isToggle && !isGridToggle && !isSelect && !isSlotClick && !isDropEquip && !isDropUnequip)
                return false;

            if (!IsMainInventoryListVisible() || customUIManager is not CanvasUICoordinator canvasUI)
                return true;

            if (isSlotClick)
            {
                if (canvasUI.IsInventoryDetailViewEnabled || canvasUI.IsInventoryGridViewEnabled)
                {
                    canvasUI.SelectInventoryDetailEquippedSlot(input.Substring(InventoryDetailViewState.SlotInputPrefix.Length));
                    RefreshInventoryScreen();
                }
                return true;
            }

            if (isDropEquip || isDropUnequip)
            {
                if (!canvasUI.IsInventoryGridViewEnabled)
                    return true;
                if (isDropEquip)
                    DropEquip(canvasUI, input.Substring(InventoryDetailViewState.DropEquipPrefix.Length));
                else
                    DropUnequip(canvasUI, input.Substring(InventoryDetailViewState.DropUnequipPrefix.Length));
            }
            else if (isGridToggle)
            {
                bool grid = canvasUI.ToggleInventoryGridView();
                ShowMessageEvent?.Invoke(grid
                    ? "New inventory: click an item to see its full description."
                    : "Old inventory.");
            }
            else if (isToggle)
            {
                if (canvasUI.IsInventoryGridViewEnabled)
                    return true;
                bool enabled = canvasUI.ToggleInventoryDetailView();
                ShowMessageEvent?.Invoke(enabled
                    ? "Detail view: click an item to see its full description. F1 to return."
                    : "List view.");
            }
            else
            {
                if (!(canvasUI.IsInventoryDetailViewEnabled || canvasUI.IsInventoryGridViewEnabled)
                    || !int.TryParse(input.Substring(InventoryDetailViewState.SelectInputPrefix.Length), out int inventoryIndex))
                    return true;
                canvasUI.SelectInventoryDetailItem(inventoryIndex);
            }

            RefreshInventoryScreen();
            return true;
        }

        /// <summary>Equips the dragged bag item into its own slot; a swapped-out piece lands at the end of the bag and becomes the selection.</summary>
        private void DropEquip(CanvasUICoordinator canvasUI, string indexText)
        {
            var inventory = stateManager.CurrentInventory;
            if (!int.TryParse(indexText, out int inventoryIndex) || inventoryIndex < 0 || inventoryIndex >= inventory.Count)
                return;
            string? slot = UI.Avalonia.Layout.InventoryActionPoolEntries.GetEquipSlotForItem(inventory[inventoryIndex]);
            if (slot == null)
            {
                ShowMessageEvent?.Invoke($"{inventory[inventoryIndex].Name} cannot be equipped.");
                return;
            }

            int countBefore = inventory.Count;
            if (!itemActionHandler.ConfirmEquipItem(inventoryIndex, slot, equipNew: true, refreshInventoryScreen: false, announce: true))
                return;
            // Equip removes the item; a swap appends the old piece, keeping the count.
            canvasUI.SelectInventoryDetailItem(inventory.Count == countBefore ? inventory.Count - 1 : -1);
        }

        /// <summary>Moves the dragged gear slot's item to the end of the bag and selects it.</summary>
        private void DropUnequip(CanvasUICoordinator canvasUI, string slot)
        {
            if (itemActionHandler.UnequipSlot(slot, refreshInventoryScreen: false) != null)
                canvasUI.SelectInventoryDetailItem(stateManager.CurrentInventory.Count - 1);
        }

        private bool IsMainInventoryListVisible()
        {
            return !stateTracker.InComboManagement
                && !stateTracker.WaitingForItemSelection
                && !stateTracker.WaitingForSlotSelection
                && !stateTracker.WaitingForComparisonChoice
                && !stateTracker.WaitingForRaritySelection
                && !stateTracker.WaitingForTradeUpConfirmation
                && !stateTracker.WaitingForMenuMutatingActionConfirmation;
        }

        /// <summary>
        /// Numpad / (slot) and M (material) may cycle the bag filters on the main inventory list and during equip/discard item pick (same filtered rows).
        /// </summary>
        private bool CanCycleInventorySlotFilterShortcut()
        {
            return !stateTracker.InComboManagement
                && !stateTracker.WaitingForSlotSelection
                && !stateTracker.WaitingForComparisonChoice
                && !stateTracker.WaitingForRaritySelection
                && !stateTracker.WaitingForTradeUpConfirmation
                && !stateTracker.WaitingForMenuMutatingActionConfirmation;
        }

        private bool TryResolveVisibleItemChoice(int visibleChoice, out int inventoryIndex, out string errorMessage)
        {
            inventoryIndex = -1;
            errorMessage = "";
            var player = stateManager.CurrentPlayer;
            var inventory = stateManager.CurrentInventory;
            if (player == null || inventory == null || visibleChoice <= 0)
            {
                errorMessage = "Invalid item selection. Choose an item shown above, or 0 to cancel.";
                return false;
            }

            var visibleSelectionEntries = InventoryScreenRenderer.BuildDisplayEntries(
                inventory,
                player,
                stateTracker.ItemSortMode,
                stateTracker.HideRequirementBlockedItems,
                stateTracker.InventoryEquipSlotFilter,
                stateTracker.InventoryMaterialFilter);

            int selectableCount = Math.Min(visibleSelectionEntries.Count, ItemSelectionRenderer.MaxSelectableItems);
            if (visibleChoice > selectableCount)
            {
                errorMessage = "Invalid item selection. Choose an item shown above, or 0 to cancel.";
                return false;
            }

            inventoryIndex = visibleSelectionEntries[visibleChoice - 1].InventoryIndex;
            if (inventoryIndex < 0 || inventoryIndex >= inventory.Count)
            {
                errorMessage = "Invalid item selection. Choose an item shown above, or 0 to cancel.";
                return false;
            }

            return true;
        }

        private static string GetInventorySortLabel(InventoryItemSortMode sortMode) => sortMode switch
        {
            InventoryItemSortMode.Rarity => "Rarity",
            InventoryItemSortMode.ItemSlot => "Item slot",
            _ => "Inventory order"
        };

        private bool TryHandleInventoryItemScrollInput(string input)
        {
            if (!TryGetInventoryItemScrollDelta(input, out int itemDelta))
                return false;

            bool mainInventoryListVisible =
                !stateTracker.InComboManagement
                && !stateTracker.WaitingForItemSelection
                && !stateTracker.WaitingForSlotSelection
                && !stateTracker.WaitingForComparisonChoice
                && !stateTracker.WaitingForRaritySelection
                && !stateTracker.WaitingForTradeUpConfirmation;

            if (mainInventoryListVisible && customUIManager is CanvasUICoordinator canvasUI)
            {
                // Up / Down arrows move the selected item (new inventory and F1 detail view); the wheel and Page keys scroll.
                string key = input.Trim().ToLowerInvariant();
                bool moved = (key == "up" || key == "down")
                    && stateManager.CurrentPlayer is { } hero
                    && canvasUI.MoveInventorySelection(key == "up" ? -1 : 1, InventoryScreenRenderer.BuildDisplayEntries(
                        stateManager.CurrentInventory ?? hero.Inventory ?? new List<Item>(),
                        hero,
                        stateTracker.ItemSortMode,
                        stateTracker.HideRequirementBlockedItems,
                        stateTracker.InventoryEquipSlotFilter,
                        stateTracker.InventoryMaterialFilter));
                if (!moved)
                    canvasUI.AdjustInventoryItemScroll(itemDelta);
                RefreshInventoryScreen();
            }

            return true;
        }

        /// <summary>Mouse wheel over the inventory center: scrolls the list (the Up / Down keys move the selection instead).</summary>
        public const string WheelScrollUpInput = "wheelup";
        public const string WheelScrollDownInput = "wheeldown";

        private static bool TryGetInventoryItemScrollDelta(string input, out int itemDelta)
        {
            itemDelta = 0;
            switch (input.Trim().ToLowerInvariant())
            {
                case "up":
                case WheelScrollUpInput:
                    itemDelta = -InventoryItemScrollLayout.ScrollStepItems;
                    return true;
                case "down":
                case WheelScrollDownInput:
                    itemDelta = InventoryItemScrollLayout.ScrollStepItems;
                    return true;
                case "pageup":
                    itemDelta = -InventoryItemScrollLayout.PageScrollStepItems;
                    return true;
                case "pagedown":
                    itemDelta = InventoryItemScrollLayout.PageScrollStepItems;
                    return true;
                default:
                    return false;
            }
        }

        private void RequestLabSnapshotCapture()
        {
            if (customUIManager is not CanvasUICoordinator canvasUI)
            {
                ShowMessageEvent?.Invoke("Snapshot requires the Avalonia UI.");
                return;
            }

            var game = canvasUI.GetGame();
            if (game == null)
            {
                ShowMessageEvent?.Invoke("Snapshot failed: game not available.");
                return;
            }

            _ = CaptureLabSnapshotSafeAsync(game, canvasUI);
        }

        private async Task CaptureLabSnapshotSafeAsync(GameCoordinator game, CanvasUICoordinator canvasUI)
        {
            try
            {
                await game.CaptureLabCharacterSnapshotAsync(canvasUI).ConfigureAwait(true);
            }
            catch (Exception ex)
            {
                ShowMessageEvent?.Invoke($"Snapshot failed: {ex.Message}");
                ShowInventoryEvent?.Invoke();
            }
        }

        /// <summary>
        /// When true, the user chose unequip / discard / trade-up and must press 1 to continue or 0/ESC to cancel (equip skips this step).
        /// </summary>
        public bool IsWaitingForMenuMutatingActionConfirmation => stateTracker.WaitingForMenuMutatingActionConfirmation;

        private static string GetMutatingMenuActionLabel(string choice) => choice switch
        {
            "1" => EquipItem,
            "2" => UnequipItem,
            "3" => DiscardItem,
            "4" => TradeUpItems,
            _ => "this action"
        };

        private static string GetMutatingMenuConfirmMessage(string choice)
        {
            string label = GetMutatingMenuActionLabel(choice);
            return $"{label} can change your equipment or inventory. Press 1 to continue or 0 to cancel.";
        }
        
        /// <summary>
        /// Checks if the player is currently in a trade-up flow (cannot go back)
        /// </summary>
        public bool IsInTradeUpFlow()
        {
            return stateTracker.WaitingForRaritySelection || stateTracker.WaitingForTradeUpConfirmation;
        }
        
        /// <summary>
        /// Gets the order index of a rarity (for sorting)
        /// </summary>
        private int GetRarityOrder(string rarity)
        {
            var rarityOrder = new[] { "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mythic" };
            int index = Array.IndexOf(rarityOrder, rarity);
            return index < 0 ? 0 : index;
        }
        
        /// <summary>
        /// Gets the next rarity tier in progression (only one tier higher)
        /// Returns null if already at maximum rarity
        /// </summary>
        private string? GetNextRarity(string currentRarity)
        {
            var rarityOrder = new[] { "Common", "Uncommon", "Rare", "Epic", "Legendary", "Mythic" };
            
            // Use case-insensitive comparison to find the current rarity
            int currentIndex = -1;
            for (int i = 0; i < rarityOrder.Length; i++)
            {
                if (string.Equals(rarityOrder[i], currentRarity, StringComparison.OrdinalIgnoreCase))
                {
                    currentIndex = i;
                    break;
                }
            }
            
            // Only return the next tier (one step up), or null if at max
            if (currentIndex < 0 || currentIndex >= rarityOrder.Length - 1)
            {
                return null; // Not found or already at max
            }
            
            return rarityOrder[currentIndex + 1];
        }

    }
}

