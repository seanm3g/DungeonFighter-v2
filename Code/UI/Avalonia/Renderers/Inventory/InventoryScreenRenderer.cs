namespace RPGGame.UI.Avalonia.Renderers.Inventory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using global::Avalonia.Media;
    using RPGGame;
    using RPGGame.Handlers.Inventory;
    using RPGGame.UI;
    using RPGGame.UI.Avalonia;
    using RPGGame.UI.Avalonia.Help;
    using RPGGame.UI.Avalonia.Renderers.Helpers;
    using RPGGame.UI.Avalonia.Renderers.Text;
    using RPGGame.UI.Avalonia.Layout;
    using RPGGame.UI.ColorSystem;
    using RPGGame.UI.ColorSystem.Applications.ItemFormatting;
    using RPGGame.UI.ColorSystem.Themes;
    using RPGGame.Items.Helpers;
    using static RPGGame.UI.LeftPanelHoverState;

    public readonly struct InventoryDisplayEntry
    {
        public InventoryDisplayEntry(int inventoryIndex, Item item, int displayNumber = -1)
        {
            InventoryIndex = inventoryIndex;
            Item = item;
            DisplayNumber = displayNumber > 0 ? displayNumber : inventoryIndex + 1;
        }

        public int InventoryIndex { get; }
        public int DisplayNumber { get; }
        public Item Item { get; }

        public InventoryDisplayEntry WithDisplayNumber(int displayNumber)
        {
            return new InventoryDisplayEntry(InventoryIndex, Item, displayNumber);
        }
    }

    /// <summary>
    /// Renders the main inventory screen with items and actions
    /// </summary>
    public partial class InventoryScreenRenderer
    {
        public const string NumpadShortcutHint = "Numpad +: sort | Numpad -: filter unmet reqs | Numpad *: equip empty slots | Numpad /: slot filter | M: material filter";

        private readonly GameCanvasControl canvas;
        private readonly ColoredTextWriter textWriter;

        /// <summary>Columns the bottom Actions buttons occupy from the panel's left edge (two 28-wide columns at +2 and +32).</summary>
        private const int ActionsBlockWidth = 61;
        private const string MainMenuLabel = "Save & Main Menu";

        /// <summary>Separator column of a description pane that extended below the Actions header this frame; the shortcut hint stops short of it.</summary>
        private int? detailSeparatorXBesideActions;
        /// <summary>Equipped item chosen for the description pane this frame (paper-doll / left-panel gear click); null = bag selection.</summary>
        private Item? selectedEquippedItem;
        private string? selectedEquippedSlot;

        /// <summary>Bottom row for the description column: the extended bound when it starts right of the Actions buttons, else the bag's bound.</summary>
        private int ResolveDetailBottomY(int x, int separatorX, int bottomY, int extendedBottomY)
        {
            if (splitBand)
            {
                // The hero band takes the list side below the bag; the description owns the full height.
                InventoryHeroBand.ListColumn = (x, Math.Max(1, separatorX - x));
                return Math.Max(bottomY, extendedBottomY);
            }
            if (extendedBottomY <= bottomY || separatorX < x + ActionsBlockWidth)
                return bottomY;
            detailSeparatorXBesideActions = separatorX;
            return extendedBottomY;
        }
        private readonly List<ClickableElement> clickableElements;

        /// <summary>This frame's hub layout puts the hero band under the list (set per <see cref="RenderInventory"/>).</summary>
        private bool splitBand;

        public InventoryScreenRenderer(
            GameCanvasControl canvas,
            ColoredTextWriter textWriter,
            List<ClickableElement> clickableElements)
        {
            this.canvas = canvas;
            this.textWriter = textWriter;
            this.clickableElements = clickableElements;
        }
        
        /// <summary>
        /// Gets the slot name for an item, showing weapon class for weapons
        /// </summary>
        private static string GetSlotName(Item item)
        {
            if (item is WeaponItem weaponItem)
            {
                return weaponItem.WeaponType.ToString();
            }
            
            return item.Type switch
            {
                ItemType.Head => "Head",
                ItemType.Chest => "Body",
                ItemType.Legs => "Legs",
                ItemType.Feet => "Feet",
                ItemType.Charm => "Charm",
                _ => "Item"
            };
        }
        
        private static int CountItemDisplayLines(Item item, Character character, List<string> itemStats)
        {
            var itemActions = character.Equipment.GetGearActions(item);
            int n = 1;
            if (itemActions != null && itemActions.Count > 0)
                n++;
            n += itemStats.Count;
            return n;
        }

        private static string GetMutatingMenuActionTitle(string pendingChoice) => pendingChoice switch
        {
            "1" => UIConstants.MenuOptions.EquipItem,
            "2" => UIConstants.MenuOptions.UnequipItem,
            "3" => UIConstants.MenuOptions.DiscardItem,
            "4" => UIConstants.MenuOptions.TradeUpItems,
            _ => "This action"
        };

        /// <summary>
        /// Renders the inventory screen with items and actions
        /// </summary>
        public int RenderInventory(
            int x,
            int y,
            int width,
            int height,
            Character character,
            List<Item> inventory,
            string? pendingMutatingInventoryMenuAction = null,
            int itemScrollOffset = 0,
            InventoryItemSortMode sortMode = InventoryItemSortMode.InventoryOrder,
            bool hideRequirementBlockedItems = false,
            string? inventoryEquipSlotFilter = null,
            InventoryDetailViewState? detailView = null,
            string? inventoryMaterialFilter = null)
        {
            // Do not Clear() the shared clickables list: PersistentLayoutManager already cleared it this frame,
            // and CharacterPanelRenderer registered left-panel lphover targets before this callback. Clearing here
            // removed those targets so gear/stats tooltips never fired while inventory was open.
            int currentLineCount = 0;
            
            // Clear the center panel content area to ensure clean rendering
            canvas.ClearTextInArea(x, y, width, height);
            canvas.ClearProgressBarsInArea(x, y, width, height);
            
            int startY = y;
            // LastPaperDollBounds belongs to the left panel's GEAR figure (drawn before this callback).
            LastBagGridBounds = default;
            LastBagGridFreeTopY = 0;
            LastDetailPaneBounds = default;
            LastDetailTextTopY = 0;

            // Null check for inventory
            if (inventory == null)
            {
                canvas.AddText(x + 2, y, "ERROR: Inventory is null", AsciiArtAssets.Colors.Red);
                return 1;
            }
            
            // Inventory items section
            bool hubTabs = HubTabBar.IsActive && LayoutConstants.ActionStripAtBottom;
            // On the hub there is no Actions block (snapshot lives in the Esc menu), so the item list runs to the panel bottom.
            bool hubNoActions = hubTabs && pendingMutatingInventoryMenuAction == null;
            // Full-height frame (hub hero band under the list): the list stops above the band, the description runs on down.
            splitBand = hubNoActions && InventoryHeroBand.SplitTopY is int bandTop && bandTop > startY && bandTop < startY + height;
            int actionsStartY = splitBand
                ? InventoryHeroBand.SplitTopY!.Value
                : hubNoActions
                ? startY + height
                : InventoryItemScrollLayout.GetBottomMenuStartY(startY, height, pendingMutatingInventoryMenuAction != null);
            // The description column may run past the Actions header down to the panel bottom when it sits right of the buttons;
            // the confirmation block's long warning lines span the full width, so it keeps the short bound then.
            int detailExtendedBottomY = pendingMutatingInventoryMenuAction != null ? actionsStartY - 1 : startY + height;
            detailSeparatorXBesideActions = null;
            int itemsHeaderY = y;
            if (hubTabs)
                // Same origin as the Actions / Skills tabs (x + 1) so the strip doesn't jump when switching tabs.
                HubTabBar.Draw(canvas, clickableElements.Add, x + 1, y, width - 2, HubTab.Inventory, character: character);
            else
                canvas.AddText(x + 2, y, AsciiArtAssets.UIText.CreateHeader(UIConstants.Headers.InventoryItems), AsciiArtAssets.Colors.Gold);
            if (hubTabs && HubEscapeMenu.IsOpen)
            {
                HubEscapeMenu.Draw(canvas, clickableElements, x, y + 1, width, height - 1);
                return currentLineCount + 1;
            }
            bool gridView = detailView?.Grid == true;
            selectedEquippedItem = detailView?.SelectedEquippedSlot is string eqSlot ? character.Equipment.GetSlotItem(eqSlot) : null;
            selectedEquippedSlot = selectedEquippedItem != null ? detailView!.SelectedEquippedSlot : null;
            int viewToggleWidth = 0; // no old/new inventory toggle button; the grid view is the only one offered
            y += 2;
            currentLineCount += 2;
            var displayEntries = BuildDisplayEntries(inventory, character, sortMode, hideRequirementBlockedItems, inventoryEquipSlotFilter, inventoryMaterialFilter);
            var viewSummarySegments = BuildViewSummaryColoredSegments(
                inventory, character, sortMode, hideRequirementBlockedItems, inventoryEquipSlotFilter, inventoryMaterialFilter);
            if (viewSummarySegments.Count > 0)
            {
                textWriter.RenderSegments(viewSummarySegments, x + 2, y);
                y++;
                currentLineCount++;
            }
            // Header hover tooltip only when the plain header is drawn: on the hub this row holds the tab strip, and a later
            // (last-registered-wins) target here would swallow the tab clicks.
            if (!hubTabs)
            {
                clickableElements.Add(new ClickableElement
                {
                    X = x + 2,
                    Y = itemsHeaderY,
                    Width = Math.Max(1, width - 4 - viewToggleWidth),
                    Height = 1,
                    Type = ElementType.Text,
                    Value = Prefix + "center:itemsHeader",
                    DisplayText = "Inventory items"
                });
            }
            
            if (inventory.Count == 0)
            {
                canvas.AddText(x + 2, y, "No items in inventory", AsciiArtAssets.Colors.White);
                currentLineCount++;
            }
            else if (displayEntries.Count == 0)
            {
                string emptyMsg = !string.IsNullOrEmpty(inventoryMaterialFilter)
                    ? "No items match the current material filter."
                    : !string.IsNullOrEmpty(inventoryEquipSlotFilter)
                    ? "No items in inventory for this equipment slot."
                    : "No items match the current requirements filter";
                canvas.AddText(x + 2, y, emptyMsg, AsciiArtAssets.Colors.White);
                currentLineCount++;
            }
            else if (gridView)
            {
                var hoveredItem = InventoryDragState.IsActive
                    ? null
                    : InventoryAffixSynergy.ResolveHoveredItem(LeftPanelHoverState.Value, inventory, character);
                RenderGridView(x, y, width, actionsStartY, detailExtendedBottomY, character, displayEntries, itemScrollOffset,
                    detailView!.SelectedInventoryIndex, blockRowClicks: pendingMutatingInventoryMenuAction != null, hoveredItem, ref currentLineCount);
            }
            else if (detailView != null)
            {
                RenderDetailView(x, y, width, actionsStartY, detailExtendedBottomY, character, displayEntries, itemScrollOffset,
                    detailView.SelectedInventoryIndex, blockRowClicks: pendingMutatingInventoryMenuAction != null, ref currentLineCount);
            }
            else
            {
                int availableItemRows = Math.Max(0, actionsStartY - y - 1);
                var itemStatsByDisplayIndex = new List<string>[displayEntries.Count];
                var itemActionsByDisplayIndex = new List<string>?[displayEntries.Count];
                var itemLineCounts = new List<int>(displayEntries.Count);
                for (int displayIndex = 0; displayIndex < displayEntries.Count; displayIndex++)
                {
                    var item = displayEntries[displayIndex].Item;
                    var itemStats = ItemStatFormatter.GetItemStats(item, character);
                    var itemActions = character.Equipment.GetGearActions(item);
                    itemStatsByDisplayIndex[displayIndex] = itemStats;
                    itemActionsByDisplayIndex[displayIndex] = itemActions;
                    int rowLines = 1;
                    if (itemActions != null && itemActions.Count > 0)
                        rowLines++;
                    rowLines += itemStats.Count;
                    itemLineCounts.Add(Math.Max(1, rowLines));
                }

                int clampedScrollOffset = InventoryItemScrollLayout.ClampFirstVisibleIndex(itemScrollOffset, displayEntries.Count);
                bool showScrollStatus = InventoryItemScrollLayout.RequiresScrollStatus(itemLineCounts, availableItemRows, clampedScrollOffset);
                if (!showScrollStatus)
                    clampedScrollOffset = 0;
                int indicatorRowsReserved = InventoryItemScrollLayout.GetReservedIndicatorRows(clampedScrollOffset, showScrollStatus);
                int renderRowsAvailable = Math.Max(0, availableItemRows - indicatorRowsReserved);
                var visibleRange = InventoryItemScrollLayout.CalculateVisibleRange(itemLineCounts, clampedScrollOffset, renderRowsAvailable);
                bool blockRowClicks = pendingMutatingInventoryMenuAction != null;
                if (showScrollStatus && visibleRange.HasItemsAbove)
                {
                    string topHint = InventoryItemScrollLayout.BuildTopScrollHint(visibleRange.FirstIndex);
                    canvas.AddText(x + 2, y, topHint, AsciiArtAssets.Colors.Gray);
                    MenuMouseScrollHint.DrawRightAligned(canvas, x, width, y);
                    y++;
                    currentLineCount++;
                }

                for (int displayIndex = visibleRange.FirstIndex; displayIndex < visibleRange.LastExclusiveIndex; displayIndex++)
                {
                    var entry = displayEntries[displayIndex];
                    int inventoryIndex = entry.InventoryIndex;
                    var item = entry.Item;
                    var itemStats = itemStatsByDisplayIndex[displayIndex];
                    
                    // Get actions for this item
                    var itemActions = itemActionsByDisplayIndex[displayIndex];
                    
                    int rowLines = itemLineCounts[displayIndex];
                    string slotName = GetSlotName(item);
                    string rarity = item.Rarity?.Trim() ?? "Common";
                    int displayNumber = entry.DisplayNumber;
                    // During mutating-action confirmation, row Values are "1","2",… — same as Continue / menu
                    // digits and hijack clicks. Rows are display-only until the user confirms or cancels.
                    if (!blockRowClicks)
                    {
                        clickableElements.Add(InventoryButtonFactory.CreateButton(
                            x + 2,
                            y,
                            width - 4,
                            rowLines,
                            displayNumber.ToString(),
                            $"[{displayNumber}] [{rarity}] [{slotName}] {item.Name}",
                            Prefix + "inv:" + inventoryIndex));
                    }
                    
                    // Render item name (slot bracket goes red when attribute requirements block equip)
                    ItemRendererHelper.RenderItemName(textWriter, canvas, x + 2, y, displayNumber - 1, item, useColoredText: true, character: character);
                    y++;
                    currentLineCount++;
                    
                    // Render actions if available
                    if (itemActions != null && itemActions.Count > 0)
                    {
                        string actionsText = ItemStatFormatter.ItemDetailLineIndent + "Actions: " + string.Join(", ", itemActions);
                        // Truncate if too long to fit in available width (indent is part of the string)
                        int maxActionWidth = width - 8;
                        if (actionsText.Length > maxActionWidth)
                        {
                            actionsText = actionsText.Substring(0, maxActionWidth - 3) + "...";
                        }
                        var actionsColor = ItemRendererHelper.IsEquipBlockedForCharacter(item, character)
                            ? AsciiArtAssets.Colors.Red
                            : ItemNameFormatter.IsCommonRarity(item.Rarity)
                                ? AsciiArtAssets.Colors.White
                                : AsciiArtAssets.Colors.Cyan;
                        canvas.AddText(x + 2, y, actionsText, actionsColor);
                        y++;
                        currentLineCount++;
                    }
                    
                    // Render stats against currently equipped same-slot gear when comparable.
                    var equippedWeapon = character.Weapon as WeaponItem;
                    var equippedArmorBaseline = ItemRendererHelper.GetArmorComparisonBaseline(character, item);
                    ItemRendererHelper.RenderItemStats(textWriter, canvas, x + 2, y, itemStats, ref y, ref currentLineCount, useColoredText: true,
                        displayedItem: item, weaponSpeedBaseline: equippedWeapon, armorComparisonBaseline: equippedArmorBaseline,
                        characterForEquipRequirements: character);
                }

                if (showScrollStatus)
                {
                    int firstDisplay = visibleRange.VisibleItemCount > 0 ? visibleRange.FirstIndex + 1 : 0;
                    int lastDisplay = visibleRange.VisibleItemCount > 0 ? visibleRange.LastExclusiveIndex : 0;
                    string status = InventoryItemScrollLayout.BuildBottomScrollHint(visibleRange, firstDisplay, lastDisplay);
                    if (status.Length > width - 4)
                        status = status.Substring(0, Math.Max(0, width - 7)) + "...";
                    int statusY = actionsStartY - 2;
                    var statusColor = visibleRange.HasItemsBelow
                        ? AsciiArtAssets.Colors.Gray
                        : AsciiArtAssets.Colors.DarkGray;
                    canvas.AddText(x + 2, statusY, status, statusColor);
                    // Soft mouse + ↕ cues wheel scroll without the shouty yellow corner arrow.
                    MenuMouseScrollHint.DrawRightAligned(canvas, x, width, statusY);
                    currentLineCount++;
                }
            }
            
            // Actions / confirm section at bottom
            y = actionsStartY;
            if (pendingMutatingInventoryMenuAction != null)
            {
                string actionTitle = GetMutatingMenuActionTitle(pendingMutatingInventoryMenuAction);
                canvas.AddText(x + 2, y, "WARNING: " + actionTitle + " can change equipment or your bag.", AsciiArtAssets.Colors.Yellow);
                y++;
                currentLineCount++;
                canvas.AddText(x + 2, y, "Use Continue / Cancel below — item rows are inactive for now.", AsciiArtAssets.Colors.DarkGray);
                y++;
                currentLineCount++;
                canvas.AddText(x + 2, y, AsciiArtAssets.UIText.CreateHeader("CONFIRM"), AsciiArtAssets.Colors.Gold);
                y += 2;
                currentLineCount += 2;
                var continueBtn = InventoryButtonFactory.CreateButton(x + 2, y, width - 4, 1, "1", MenuOptionFormatter.Format(1, "Continue — " + actionTitle), tooltipHoverValue: null);
                var cancelBtn = InventoryButtonFactory.CreateButton(x + 2, y + 1, width - 4, 1, "0", MenuOptionFormatter.Format(0, "Cancel"), tooltipHoverValue: null);
                clickableElements.Add(continueBtn);
                clickableElements.Add(cancelBtn);
                canvas.AddMenuOption(x + 2, y, 1, "Continue — " + actionTitle, AsciiArtAssets.Colors.White, continueBtn.IsHovered);
                canvas.AddMenuOption(x + 2, y + 1, 0, "Cancel", AsciiArtAssets.Colors.White, cancelBtn.IsHovered);
                currentLineCount += 2;
                return currentLineCount;
            }

            if (hubNoActions)
                return currentLineCount;

            int actionsHeaderY = y;
            canvas.AddText(x + 2, y, AsciiArtAssets.UIText.CreateHeader(UIConstants.Headers.Actions), AsciiArtAssets.Colors.Gold);
            y += 2;
            currentLineCount += 2;
            clickableElements.Add(new ClickableElement
            {
                X = x + 2,
                Y = actionsHeaderY,
                Width = Math.Max(1, width - 4),
                Height = 1,
                Type = ElementType.Text,
                Value = Prefix + "center:actionsHeader",
                DisplayText = "Actions"
            });
            
            // Equip / unequip / discard happen on the items themselves (click, drag, right-click) and Trade Up is a hub
            // tab, so the list keeps only these. Keys 1-4 still work. On the hub, Main Menu lives in the Esc menu.
            // The Action Lab snapshot is a dev tool: player builds keep the row empty.
            if (DevBuild.IsEnabled)
            {
                var snapshotButton = InventoryButtonFactory.CreateButton(x + 2, y, 28, 1, "5", MenuOptionFormatter.Format(5, UIConstants.MenuOptions.SnapshotForActionLab), Prefix + "menu:snapshot");
                clickableElements.Add(snapshotButton);
                canvas.AddMenuOption(x + 2, y, 5, UIConstants.MenuOptions.SnapshotForActionLab, AsciiArtAssets.Colors.White, snapshotButton.IsHovered);
            }
            currentLineCount++;
            if (hubTabs)
            {
                canvas.AddText(x + 2, y + 1, "Esc: menu (settings, main menu, quit)", AsciiArtAssets.Colors.DarkGray);
            }
            else
            {
                var exitButton = InventoryButtonFactory.CreateButton(x + 2, y + 1, 28, 1, "0", MenuOptionFormatter.Format(0, MainMenuLabel), Prefix + "menu:exit");
                clickableElements.Add(exitButton);
                canvas.AddMenuOption(x + 2, y + 1, 0, MainMenuLabel, AsciiArtAssets.Colors.White, exitButton.IsHovered);
            }
            currentLineCount++;

            // DUNGEON SELECT (D): the hub's right column is the button (RightPanelRenderer.RenderHubDungeonPanel).

            int hintWidth = detailSeparatorXBesideActions is int sepX ? Math.Min(width - 4, sepX - 1 - (x + 2)) : width - 4;
            string shortcutHint = GetNumpadShortcutHint(hintWidth);
            if (!string.IsNullOrEmpty(shortcutHint))
            {
                canvas.AddText(x + 2, y + 3, shortcutHint, AsciiArtAssets.Colors.DarkGray);
                currentLineCount++;
            }
            
            return currentLineCount;
        }
    }
}

