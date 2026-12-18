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
    /// <summary>
    /// Handles mouse interactions for the game canvas.
    /// Extracted from MainWindow to separate concerns.
    /// </summary>
    public partial class MouseInteractionHandler
    {
        private readonly GameCanvasControl gameCanvas;
        private readonly CanvasUICoordinator? canvasUI;
        private readonly GameCoordinator? game;

        private bool _comboStripDragging;
        private int _comboStripDragFrom = -1;
        private List<RPGGame.Action>? _comboStripSnapshot;

        private Point _inventoryDragPressPosition;

        // Skill tree: press in the tree panel arms a drag; moving past a few pixels pans the tree by rows.
        private const double SkillTreeDragThresholdPx = 4;
        private bool _skillTreeDragArmed;
        private bool _skillTreeDragging;
        private Point _skillTreeDragPress;
        private int _skillTreeDragRowsSent;

        public MouseInteractionHandler(
            GameCanvasControl gameCanvas,
            CanvasUICoordinator? canvasUI,
            GameCoordinator? game)
        {
            this.gameCanvas = gameCanvas;
            this.canvasUI = canvasUI;
            this.game = game;
            this.gameCanvas.InteractiveHitRegionsProvider = () => this.canvasUI?.GetClickableElements();
            CombatLogActionHoverState.SetVisibilityChangedCallback(RedrawAfterCombatLogHoverVisibilityChange);
        }

        /// <summary>
        /// Must match the active <see cref="CanvasTextManager.DisplayManager"/> stats instance (per-character display managers each have their own).
        /// </summary>
        private StatsPanelStateManager? GetActiveStatsPanelState() => canvasUI?.GetStatsPanelStateManager();

        /// <summary>
        /// Handles pointer pressed events (mouse clicks).
        /// </summary>
        public void HandlePointerPressed(PointerPressedEventArgs e)
        {
            if (game == null) return;

            var point = e.GetCurrentPoint(gameCanvas);
            if (point.Properties.IsRightButtonPressed)
            {
                if (TryHandleActionStripRightClickRemove(point.Position))
                {
                    e.Handled = true;
                    return;
                }
                if (TryHandleSequenceCardRightClickRemove(point.Position))
                {
                    e.Handled = true;
                    return;
                }
                if (TryApplyActionLabHeroHpRightClick(point.Position))
                {
                    e.Handled = true;
                    return;
                }
                if (TryScheduleActionLabGearEdit(point.Position))
                {
                    e.Handled = true;
                    return;
                }
                if (TryApplyActionLabLeftPanelStatAt(point.Position, -1))
                {
                    e.Handled = true;
                    return;
                }
                if (TryApplyActionLabRightPanelEnemyLevelAt(point.Position, -1))
                {
                    e.Handled = true;
                    return;
                }
            }

            if (point.Properties.IsLeftButtonPressed)
            {
                // Visual click-burst is additive; never blocks or steals UI clicks.
                gameCanvas.NotifyPointerClick(point.Position);
                if (TryArmActionSequenceDrag(e, point.Position))
                    return;
                if (TryBeginComboStripDrag(e, point.Position))
                    return;
                if (TryArmInventoryDrag(e, point.Position))
                    return;
                if (TryArmSkillTreeDrag(e, point.Position))
                    return;
                HandleMouseClick(point.Position);
            }
        }

        /// <summary>
        /// Handles pointer moved events (mouse hover).
        /// </summary>
        public void HandlePointerMoved(PointerEventArgs e)
        {
            bool altChanged = HoverTooltipDetailState.SetFromModifiers(e.KeyModifiers);
            var point = e.GetCurrentPoint(gameCanvas);
            gameCanvas.NotifyPointerWind(point.Position);
            if (ActionSequenceDragState.IsArmed)
            {
                if (!point.Properties.IsLeftButtonPressed)
                {
                    // Release never arrived (capture lost): cancel.
                    bool wasDragging = ActionSequenceDragState.IsActive;
                    ActionSequenceDragState.Clear();
                    if (wasDragging)
                        game?.RefreshPersistentChromeAfterStatsToggle();
                }
                else
                {
                    var dragGrid = ScreenToGrid(point.Position);
                    if (ActionSequenceDragState.MoveTo(dragGrid.X, dragGrid.Y))
                        game?.RefreshPersistentChromeAfterStatsToggle();
                    return;
                }
            }
            if (InventoryDragState.IsArmed && !point.Properties.IsLeftButtonPressed)
            {
                // Release never arrived (capture lost): cancel instead of leaving the ghost stuck to the pointer.
                bool wasActive = InventoryDragState.IsActive;
                InventoryDragState.Clear();
                if (wasActive)
                    game?.RefreshPersistentChromeAfterStatsToggle();
            }
            if (InventoryDragState.IsArmed)
            {
                var grid = ScreenToGrid(point.Position);
                bool wasActive = InventoryDragState.IsActive;
                if (InventoryDragState.MoveTo(grid.X, grid.Y))
                {
                    if (!wasActive && canvasUI != null)
                    {
                        // The pressed tile's item tooltip would otherwise sit over the paper doll for the whole drag.
                        canvasUI.ClearHoverStates();
                        LeftPanelHoverState.UpdateFromClickables(canvasUI.GetClickableElements());
                    }
                    game?.RefreshPersistentChromeAfterStatsToggle();
                }
                return;
            }
            if (_skillTreeDragArmed)
            {
                if (!point.Properties.IsLeftButtonPressed)
                    _skillTreeDragArmed = false; // release never arrived (capture lost)
                else
                {
                    DragSkillTree(point.Position);
                    return;
                }
            }
            HandleMouseHover(point.Position, forceTooltipRefresh: altChanged);
        }

        /// <summary>
        /// Handles pointer released events.
        /// </summary>
        public void HandlePointerReleased(PointerReleasedEventArgs e)
        {
            try
            {
                e.Pointer.Capture(null);
            }
            catch
            {
                // ignore capture release failures
            }

            if (ActionSequenceDragState.IsArmed)
            {
                FinishActionSequenceDrag(e.GetCurrentPoint(gameCanvas).Position);
                return;
            }

            if (InventoryDragState.IsArmed)
            {
                FinishInventoryDrag(e.GetCurrentPoint(gameCanvas).Position);
                return;
            }

            if (_skillTreeDragArmed)
            {
                _skillTreeDragArmed = false;
                // Press and release in place is a normal click (select a box, learn, back).
                if (!_skillTreeDragging)
                    HandleMouseClick(_skillTreeDragPress);
                _skillTreeDragging = false;
                return;
            }

            if (!_comboStripDragging)
                return;

            _comboStripDragging = false;
            var snapshot = _comboStripSnapshot;
            var fromIdx = _comboStripDragFrom;
            _comboStripSnapshot = null;
            _comboStripDragFrom = -1;

            if (snapshot == null || snapshot.Count == 0 || fromIdx < 0 || game == null || canvasUI == null)
                return;

            if (!CanReorderComboOnStrip())
                return;

            var releasePoint = e.GetCurrentPoint(gameCanvas);
            var grid = ScreenToGrid(releasePoint.Position);
            int displayCount = ActionInfoStripLayout.GetDisplayPanelCount(snapshot.Count);
            if (!ActionInfoStripLayout.TryGetPanelIndex(grid.X, grid.Y, displayCount, out int toIdx))
                return;
            if (toIdx >= snapshot.Count)
                return;

            if (toIdx == fromIdx)
                return;

            var player = GetCharacterForActionStrip();
            if (player != null && ComboReorderer.ApplyReorderMove(player, snapshot, fromIdx, toIdx))
            {
                if (game.StateManager?.CurrentState == GameState.ActionInteractionLab
                    && ActionInteractionLabSession.Current is { } labSession)
                {
                    // Sequence edit: always return the strip highlight to slot 1.
                    labSession.ResetLabStripPositionToFirstSlot();
                }
                else
                {
                    // ForceRender() only refreshes the center display buffer; it does not redraw RenderWithLayout chrome
                    // (including the action-info strip). Use the same path as stats-panel toggles.
                    game.RefreshPersistentChromeAfterStatsToggle();
                    canvasUI.Refresh();
                }
            }
        }

        /// <summary>
        /// Handles pointer wheel events over the left character panel or the framed combat log.
        /// </summary>
        public void HandlePointerWheelChanged(PointerWheelEventArgs e)
        {
            if (canvasUI == null) return;

            var point = e.GetCurrentPoint(gameCanvas).Position;
            var grid = ScreenToGrid(point);

            double delta = e.Delta.Y;
            if (Math.Abs(delta) < 0.01) return;

            // Match keyboard scroll step (see <see cref="GameCoordinator"/> combat scroll); scale a bit for large DIPs-per-notch values.
            int lines = Math.Max(2, Math.Min(18, (int)Math.Ceiling(Math.Abs(delta) / 40.0) * 3));

            if (LayoutConstants.ContainsLeftPanel(grid.X, grid.Y))
            {
                var stats = GetActiveStatsPanelState();
                // STATUS EFFECTS list scrolls on its own, one effect per notch; at either end the whole panel scrolls.
                if (stats != null && stats.IsOverScrollableStatusEffects(grid.Y)
                    && stats.TryScrollStatusEffects(delta > 0 ? 1 : -1))
                {
                    RefreshChromeAfterStatsToggle();
                    e.Handled = true;
                    return;
                }
                if (stats != null && stats.TryScrollLeftPanel(delta > 0 ? lines : -lines))
                    RefreshChromeAfterStatsToggle();
                e.Handled = true;
                return;
            }

            // Enemy STATUS EFFECTS list on the right panel scrolls one effect per notch, like the hero's.
            if (LayoutConstants.ContainsRightPanel(grid.X, grid.Y))
            {
                var stats = GetActiveStatsPanelState();
                if (stats != null && stats.IsOverScrollableEnemyStatusEffects(grid.Y))
                {
                    if (stats.TryScrollEnemyStatusEffects(delta > 0 ? 1 : -1))
                        RefreshChromeAfterStatsToggle();
                    e.Handled = true;
                    return;
                }
            }

            var gameRef = game;
            bool skillTree = gameRef?.StateManager?.CurrentState == GameState.SkillTree;
            bool inventory = gameRef?.StateManager?.CurrentState == GameState.Inventory;
            bool inCenter = LayoutConstants.ContainsCombatLogScrollRegion(grid.X, grid.Y)
                || ((skillTree || inventory) && LayoutConstants.ContainsCenterColumnFull(grid.X, grid.Y));
            if (!inCenter)
                return;

            if (gameRef?.StateManager?.CurrentState == GameState.Inventory)
            {
                _ = gameRef.HandleInput(delta > 0 ? InventoryMenuHandler.WheelScrollUpInput : InventoryMenuHandler.WheelScrollDownInput);
                e.Handled = true;
                return;
            }

            if (skillTree)
            {
                _ = gameRef!.HandleInput(SkillTreeMenuHandler.ScrollByPrefix + (delta > 0 ? -lines : lines));
                e.Handled = true;
                return;
            }

            if (delta > 0)
                canvasUI.ScrollUp(lines);
            else
                canvasUI.ScrollDown(lines);

            e.Handled = true;
        }

        /// <summary>
        /// Handles a mouse click at the given position.
        /// </summary>
        private void HandleMouseClick(Point position)
        {
            if (canvasUI == null || game == null) return;

            // "Press any key to continue" path intro: a click anywhere advances it too.
            if (game.StateManager?.CurrentState == GameState.PreWeaponPathIntro)
            {
                _ = game.HandleInput("1");
                return;
            }

            // Convert screen coordinates to character grid coordinates
            var gridPos = ScreenToGrid(position);

            // Esc menu over a dungeon run: it owns every click while open.
            if (CombatEscapeMenu.TryHandleClick(gridPos.X, gridPos.Y, out string? escToken))
            {
                if (escToken != null)
                    _ = game.HandleInput(escToken);
                return;
            }

            // Timed popups play on their own; a click on one only makes it go faster.
            if (LootRevealPopupPainter.TryHandleClick(gridPos.X, gridPos.Y, out string? lootToken))
            {
                if (lootToken != null)
                    _ = game.HandleInput(lootToken);
                return;
            }
            if (DamageCalcPopupPainter.TryHandleClick(gridPos.X, gridPos.Y))
                return;

            // Training Ground coach popup: its box is the NEXT control, and it owns clicks while up.
            if (TutorialCoachPopup.TryHandleClick(gridPos.X, gridPos.Y))
                return;

            // Combat board: clicking between the health bars swaps combo cards <-> combat log.
            if (CombatBoardLayout.ContainsMiddle(gridPos.X, gridPos.Y))
            {
                CombatBoardLayout.ToggleMiddleView();
                canvasUI.ForceRenderDisplayBuffer();
                return;
            }

            // Clicking a hovered narrative prose tip dismisses the mechanical action-block overlay.
            if (CombatLogActionHoverState.TryDismissFromClick(gridPos.X, gridPos.Y))
                RedrawAfterCombatLogHoverVisibilityChange();

            // Check if click is on a clickable element
            var clickedElement = canvasUI.GetElementAt(gridPos.X, gridPos.Y);
            if (clickedElement != null)
            {
                // Process the click
                ProcessElementClick(clickedElement);
            }
            else
            {
                // If no clickable element was clicked, check if we're in Settings state
                // and prevent accidental settings menu opening after tests
                if (game.StateManager != null && game.StateManager.CurrentState == GameState.Settings)
                {
                    // If clicking on empty space while in Settings state, don't do anything
                    // This prevents the settings menu from opening again
                    return;
                }
            }
        }

        /// <summary>
        /// Converts pointer coordinates (relative to the game canvas) to character grid indices.
        /// Must match rendering: text is drawn at content-origin + (gridX * charWidth, gridY * charHeight).
        /// </summary>
        private (int X, int Y) ScreenToGrid(Point screenPosition) =>
            gameCanvas.ScreenToGrid(screenPosition);
    }
}
