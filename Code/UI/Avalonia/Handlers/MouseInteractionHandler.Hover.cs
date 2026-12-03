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
        /// Handles mouse hover at the given position.
        /// </summary>
        /// <param name="forceTooltipRefresh">When true (e.g. Alt toggled), redraw even if the hovered target did not change.</param>
        private void HandleMouseHover(Point position, bool forceTooltipRefresh = false)
        {
            if (canvasUI == null) return;
            if (_comboStripDragging) return;

            // Convert screen coordinates to character grid coordinates
            var gridPos = ScreenToGrid(position);

            // Combat log / framed center: clear menu and strip-adjacent hover highlights so nothing sticks
            // when reading the log (and ensure tooltip overlay can fully clear on the next draw).
            if (LayoutConstants.ContainsCenterPanelContent(gridPos.X, gridPos.Y)
                || LayoutConstants.ContainsCombatSequenceHud(gridPos.X, gridPos.Y))
                canvasUI.ClearHoverStates();

            // Update hover state for menu / clickable elements
            canvasUI.SetHoverPosition(gridPos.X, gridPos.Y);

            // Fighter roster (main menu / Stable mode): redraw when the hovered card or button changes, for the
            // highlight and the detail panel.
            var rosterState = game?.StateManager?.CurrentState;
            // New-fighter screens (Training Ground offer buttons, weapon cards) reuse the same hover-redraw path.
            if (rosterState == GameState.MainMenu
                || rosterState == GameState.TrainingGroundOffer
                || rosterState == GameState.WeaponSelection
                || (rosterState == GameState.Stable && Renderers.Menu.StableScreenRenderer.RosterVisible))
            {
                if (FighterRosterHoverState.Update(canvasUI.GetClickableElements(), gridPos.X, gridPos.Y))
                {
                    if (rosterState == GameState.Stable)
                        StableHandler.RefreshActive();
                    else
                        game?.RefreshPersistentChromeAfterStatsToggle();
                }
                return;
            }

            int newStripHover = -1;
            var player = GetCharacterForActionStrip();
            var combo = player?.GetComboActions();
            int filled = combo?.Count ?? 0;
            int displayCount = player != null ? ActionInfoStripLayout.GetDisplayPanelCount(filled) : 0;
            // The skill tree and region travel hide the strip, but its hit area would still sit at the top of the center
            // column (over the hub tabs there): hovering the Inventory tab armed a strip card whose tooltip then flashed
            // up on the inventory until the next pointer move.
            bool stripShown = rosterState is not (GameState.SkillTree or GameState.RegionTravel)
                && !Renderers.Inventory.InventoryHeroBand.IsShown;
            if (stripShown && player != null && displayCount > 0 && ActionInfoStripLayout.TryGetPanelIndex(gridPos.X, gridPos.Y, displayCount, out int stripIdx))
            {
                int stripCap = ComboSequenceMaxHelper.GetEffectiveMax(player);
                if (stripIdx < stripCap)
                    newStripHover = stripIdx;
            }

            bool stripHoverChanged = ActionStripHoverState.SetHoveredPanelIndex(newStripHover);

            bool inventoryActive = game?.StateManager?.CurrentState == GameState.Inventory;
            bool rpHoverChanged = RightPanelActionHoverState.UpdateFromClickables(canvasUI.GetClickableElements(), inventoryActive);
            bool lpHoverChanged = LeftPanelHoverState.UpdateFromClickables(canvasUI.GetClickableElements());
            bool logHoverChanged = CombatLogActionHoverState.UpdateFromPointer(gridPos.X, gridPos.Y);
            // The dungeon selection map reuses the travel map's hover targets for its dungeon tiles.
            bool travelMapHoverChanged = (game?.StateManager?.CurrentState == GameState.RegionTravel
                    || game?.StateManager?.CurrentState == GameState.DungeonSelection)
                && TravelMapHoverState.UpdateFromPointer(gridPos.X, gridPos.Y);

            bool tooltipStripOrPanel = newStripHover >= 0
                || RightPanelActionHoverState.HoveredSequenceIndex >= 0
                || RightPanelActionHoverState.HoveredPoolIndex >= 0
                || RightPanelActionHoverState.HoveredInventoryPoolIndex >= 0
                || LeftPanelHoverState.IsActive
                || CombatLogActionHoverState.IsActive;

            if (!stripHoverChanged && !rpHoverChanged && !lpHoverChanged && !logHoverChanged && !travelMapHoverChanged
                && !(forceTooltipRefresh && tooltipStripOrPanel))
                return;

            // PerformRender is suppressed in many menu states; re-invoke the active screen renderer like stats toggles.
            // GameLoop / inventory: strip-only redraw when a tooltip is visible. Hover-out needs full refresh to restore the center panel.
            bool inv = game?.StateManager?.CurrentState == GameState.Inventory;
            bool rpHovering = RightPanelActionHoverState.HoveredSequenceIndex >= 0
                || RightPanelActionHoverState.HoveredPoolIndex >= 0
                || RightPanelActionHoverState.HoveredInventoryPoolIndex >= 0;

            if (game != null)
            {
                if (game.StateManager?.CurrentState == GameState.GameLoop && player != null && tooltipStripOrPanel)
                    canvasUI.RefreshActionInfoStripOnly(player);
                else if (game.StateManager?.CurrentState == GameState.ActionInteractionLab && player != null && tooltipStripOrPanel)
                    canvasUI.RefreshActionInfoStripOnly(player);
                else if (game.StateManager?.CurrentState == GameState.Combat && player != null && tooltipStripOrPanel)
                    canvasUI.RefreshActionInfoStripOnly(player);
                else if (inv && player != null && tooltipStripOrPanel)
                {
                    // Right-panel rows use menu-option hover; full chrome redraw updates them.
                    // Center lphover (inventory rows, headers, etc.): strip-only redraw runs the strip tooltip path,
                    // which uses HoverTooltipDrawing.ClearTextInArea on the main layer and would erase inventory text
                    // without re-rendering the center content — full chrome refresh keeps list + tooltip consistent.
                    if (rpHovering || LeftPanelHoverState.IsActive)
                        game.RefreshPersistentChromeAfterStatsToggle();
                    else
                        canvasUI.RefreshActionInfoStripOnly(player);
                }
                else
                    game.RefreshPersistentChromeAfterStatsToggle();
            }
            else
                canvasUI.ForceRender();
        }

        /// <summary>
        /// Redraws the active item/action hover tooltip when Alt detail mode toggles without pointer movement.
        /// </summary>
        public void RefreshTooltipDetailModeIfHovered()
        {
            if (canvasUI == null) return;

            bool tooltipActive = ActionStripHoverState.HoveredPanelIndex >= 0
                || RightPanelActionHoverState.HoveredSequenceIndex >= 0
                || RightPanelActionHoverState.HoveredPoolIndex >= 0
                || RightPanelActionHoverState.HoveredInventoryPoolIndex >= 0
                || LeftPanelHoverState.IsActive
                || CombatLogActionHoverState.IsActive;
            if (!tooltipActive)
                return;

            RedrawHoverTooltipChrome();
        }

        /// <summary>
        /// Combat-log prose tip became visible after its delay, or was dismissed by click / leave via timer.
        /// </summary>
        private void RedrawAfterCombatLogHoverVisibilityChange()
        {
            if (canvasUI == null) return;
            RedrawHoverTooltipChrome();
        }

        private void RedrawHoverTooltipChrome()
        {
            if (canvasUI == null) return;

            var player = GetCharacterForActionStrip();
            bool inv = game?.StateManager?.CurrentState == GameState.Inventory;
            bool rpHovering = RightPanelActionHoverState.HoveredSequenceIndex >= 0
                || RightPanelActionHoverState.HoveredPoolIndex >= 0
                || RightPanelActionHoverState.HoveredInventoryPoolIndex >= 0;
            bool tooltipStripOrPanel = ActionStripHoverState.HoveredPanelIndex >= 0
                || rpHovering
                || LeftPanelHoverState.IsActive
                || CombatLogActionHoverState.IsActive;

            if (game != null)
            {
                if ((game.StateManager?.CurrentState == GameState.GameLoop
                     || game.StateManager?.CurrentState == GameState.ActionInteractionLab
                     || game.StateManager?.CurrentState == GameState.Combat)
                    && player != null
                    && tooltipStripOrPanel
                    && !rpHovering
                    && !LeftPanelHoverState.IsActive)
                {
                    canvasUI.RefreshActionInfoStripOnly(player);
                }
                else if (inv && player != null && tooltipStripOrPanel && !rpHovering && !LeftPanelHoverState.IsActive)
                    canvasUI.RefreshActionInfoStripOnly(player);
                else
                    game.RefreshPersistentChromeAfterStatsToggle();
            }
            else
                canvasUI.ForceRender();
        }

        /// <summary>
        /// Left-panel chrome toggles: menu states suppress display-buffer <c>PerformRender</c>, so we re-invoke the active CanvasRenderer screen.
        /// </summary>
        private void RefreshChromeAfterStatsToggle()
        {
            game?.RefreshPersistentChromeAfterStatsToggle();
        }
    }
}
