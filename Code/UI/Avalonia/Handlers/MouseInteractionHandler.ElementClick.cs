using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using RPGGame;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.ActionInteractionLab;
using RPGGame.Handlers.Inventory;
using RPGGame.UI;
using RPGGame.UI.Avalonia;
using RPGGame.UI.Avalonia.ActionInteractionLab;
using RPGGame.UI.Avalonia.Layout;
using RPGGame.UI.Avalonia.Managers;
using RPGGame.UI.Avalonia.Renderers;
using RPGGame.UI.Avalonia.Renderers.Inventory;
using RPGGame.UI.Avalonia.Settings;

namespace RPGGame.UI.Avalonia.Handlers
{

    public partial class MouseInteractionHandler
    {
        /// <summary>
        /// Processes a click on a clickable element.
        /// </summary>
        private async void ProcessElementClick(ClickableElement element)
        {
            if (game == null) return;

            try
            {
                if (element.Value.StartsWith("lab_", StringComparison.Ordinal))
                {
                    await ActionLabInputCoordinator.HandleLabControlAsync(element.Value, canvasUI, game).ConfigureAwait(true);
                    return;
                }

                if (game.StateManager?.CurrentState == GameState.ActionInteractionLab
                    && ActionInteractionLabSession.Current is { } labHpSession
                    && string.Equals(element.Value, ActionLabLeftPanelStatAdjustment.HeroHpHoverId, StringComparison.Ordinal))
                {
                    ActionLabLeftPanelStatAdjustment.ApplyHeroHpClickDamagePercent(labHpSession.LabPlayer);
                    if (canvasUI != null)
                        canvasUI.RenderCombat(labHpSession.LabPlayer, labHpSession.LabEnemy, new List<string>());
                    return;
                }

                if (TryApplyActionLabRightPanelEnemyLevelFromElement(element, +1))
                    return;

                if (TryApplyActionLabLeftPanelStatFromElement(element, +1))
                    return;

                var statsPanelStateManager = GetActiveStatsPanelState();
                if (statsPanelStateManager != null)
                {
                    if (element.Value.StartsWith(LeftPanelHoverState.Prefix + "thresh:", StringComparison.Ordinal))
                    {
                        statsPanelStateManager.ToggleThresholdsDisplayMode();
                        RefreshChromeAfterStatsToggle();
                        return;
                    }

                    // Inventory: clicking an equipped GEAR row shows that item in the description pane like a bag item.
                    if (game.StateManager?.CurrentState == GameState.Inventory
                        && element.Value.StartsWith(LeftPanelHoverState.Prefix + "gear:", StringComparison.Ordinal))
                    {
                        string gearSlot = element.Value.Substring((LeftPanelHoverState.Prefix + "gear:").Length);
                        await game.HandleInput(InventoryDetailViewState.SlotInputPrefix + gearSlot);
                        return;
                    }

                    // Elsewhere: clicking a GEAR icon or name row swaps the figure for the item names (and back).
                    if (element.Value.StartsWith(LeftPanelHoverState.Prefix + "gear:", StringComparison.Ordinal))
                    {
                        statsPanelStateManager.ToggleGearNames();
                        RefreshChromeAfterStatsToggle();
                        return;
                    }

                    // Sets rows: a click opens / closes the set's details inline under the row.
                    // Class tag rows use "classtag:{tag}" as their expanded-state key (materials use the bare material name).
                    if (element.Value.StartsWith(LeftPanelHoverState.Prefix + "set:", StringComparison.Ordinal)
                        || element.Value.StartsWith(LeftPanelHoverState.Prefix + "classtag:", StringComparison.Ordinal)
                        || element.Value.StartsWith(CharacterPanelRenderer.ExpandedSetPrefix, StringComparison.Ordinal))
                    {
                        string expandKey = element.Value.StartsWith(CharacterPanelRenderer.ExpandedSetPrefix, StringComparison.Ordinal)
                            ? element.Value.Substring(CharacterPanelRenderer.ExpandedSetPrefix.Length)
                            : element.Value.StartsWith(LeftPanelHoverState.Prefix + "set:", StringComparison.Ordinal)
                                ? element.Value.Substring((LeftPanelHoverState.Prefix + "set:").Length)
                                : element.Value.Substring(LeftPanelHoverState.Prefix.Length);
                        statsPanelStateManager.ToggleSetExpanded(expandKey);
                        LeftPanelHoverState.Clear();
                        RefreshChromeAfterStatsToggle();
                        return;
                    }

                    if (LeftPanelAttributeOrder.IsAttributeHoverId(element.Value))
                    {
                        statsPanelStateManager.ToggleAttributeSort();
                        RefreshChromeAfterStatsToggle();
                        return;
                    }

                    switch (element.Value)
                    {
                        case "toggle_section_hero":
                            statsPanelStateManager.ToggleHeroCollapsed();
                            RefreshChromeAfterStatsToggle();
                            return;
                        case "toggle_section_stats":
                            statsPanelStateManager.ToggleStatsCollapsed();
                            RefreshChromeAfterStatsToggle();
                            return;
                        case "toggle_section_gear":
                            statsPanelStateManager.ToggleGearCollapsed();
                            RefreshChromeAfterStatsToggle();
                            return;
                        case "toggle_section_thresholds":
                            statsPanelStateManager.ToggleThresholdsCollapsed();
                            RefreshChromeAfterStatsToggle();
                            return;
                    }
                }
                
                switch (element.Type)
                {
                    case ElementType.MenuOption:
                        await game.HandleInput(element.Value);
                        break;
                    case ElementType.Item:
                        // Handle item selection
                        if (canvasUI != null)
                        {
                            canvasUI.UpdateStatus($"Selected item: {element.Value}");
                        }
                        break;
                    case ElementType.Button:
                        // Handle button click
                        await game.HandleInput(element.Value);
                        break;
                    case ElementType.Text:
                        // Text elements can have custom handlers via Value
                        // Stats expansion is handled above
                        break;
                }
            }
            catch (Exception ex)
            {
                // Log error and show message to user
                System.Diagnostics.Debug.WriteLine($"Error processing element click: {ex.Message}\n{ex.StackTrace}");
                if (canvasUI != null)
                {
                    canvasUI.UpdateStatus($"Error: {ex.Message}");
                }
            }
        }
    }
}
