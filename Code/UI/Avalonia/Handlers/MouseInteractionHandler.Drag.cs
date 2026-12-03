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
        /// While <see cref="GameStateManager.HasCurrentDungeon"/> is true, strip reorder is off for the whole run (including inventory).
        /// Without an active dungeon, <see cref="GameState.Inventory"/> allows reorder; otherwise see <see cref="ActionStripReorderPolicy"/>.
        /// </summary>
        private bool CanReorderComboOnStrip()
        {
            if (game?.StateManager == null || canvasUI == null)
                return false;
            var state = game.StateManager.CurrentState;
            var sm = game.StateManager;

            if (sm.HasCurrentDungeon)
                return false;
            if (state == GameState.Inventory)
                return true;
            // Action Lab: reorder the cloned character's combo (same as hub), not blocked like real combat.
            if (state == GameState.ActionInteractionLab)
                return true;
            if (state == GameState.Combat || sm.IsComboStripEncounterLocked)
                return false;
            return ActionStripReorderPolicy.AllowsReorder(state, null);
        }

        /// <summary>
        /// Strip rendering uses the lab clone in Action Lab; drag/hover must use that instance, not <see cref="GameCoordinator.CurrentPlayer"/>.
        /// </summary>
        private Character? GetCharacterForActionStrip()
        {
            if (game?.StateManager?.CurrentState == GameState.ActionInteractionLab)
            {
                var lab = ActionInteractionLabSession.Current;
                if (lab != null)
                    return lab.LabPlayer;
            }
            return game?.CurrentPlayer;
        }

        /// <summary>
        /// Right-click a filled action strip panel: in the Action Lab removes that action (sandbox rules);
        /// in <see cref="GameState.Inventory"/> removes that sequence slot (same behavior as right-panel <c>cpi:rm</c>).
        /// </summary>
        private bool TryHandleActionStripRightClickRemove(Point position)
        {
            if (canvasUI == null || game?.StateManager == null)
                return false;

            if (Renderers.Inventory.InventoryHeroBand.IsShown)
                return false;
            var player = GetCharacterForActionStrip();
            if (player == null)
                return false;
            var combo = player.GetComboActions();
            if (combo == null || combo.Count == 0)
                return false;

            var grid = ScreenToGrid(position);
            int displayCount = ActionInfoStripLayout.GetDisplayPanelCount(combo.Count);
            if (!ActionInfoStripLayout.TryGetPanelIndex(grid.X, grid.Y, displayCount, out int idx))
                return false;
            if (idx < 0 || idx >= combo.Count)
                return false;

            var state = game.StateManager.CurrentState;
            if (state == GameState.ActionInteractionLab)
            {
                var lab = ActionInteractionLabSession.Current;
                if (lab == null)
                    return false;
                lab.TryRemoveFromLabCombo(combo[idx]);
                canvasUI.RenderCombat(lab.LabPlayer, lab.LabEnemy, new List<string>());
                return true;
            }

            if (state == GameState.Inventory)
                return game.TryHandleInventoryStripRightClickRemove(idx);

            return false;
        }

        /// <summary>
        /// Inventory Actions tab: right-click a sequence card (<c>cpi:rm:N</c>) takes it out (a left click only inspects it).
        /// </summary>
        private bool TryHandleSequenceCardRightClickRemove(Point position)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.Inventory)
                return false;
            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null || string.IsNullOrEmpty(el.Value)
                || !ComboPointerInput.TryParse(el.Value, out var kind, out _)
                || kind != ComboPointerInput.Kind.SequenceRemove)
                return false;
            _ = game.HandleInput(el.Value);
            return true;
        }

        /// <summary>
        /// Starts drag when the user presses on an action-info strip panel (see <see cref="CanReorderComboOnStrip"/>).
        /// </summary>
        private bool TryBeginComboStripDrag(PointerPressedEventArgs e, Point position)
        {
            if (ActionSequenceEditorLayout.IsOpen) return false;
            if (!CanReorderComboOnStrip()) return false;
            if (Renderers.Inventory.InventoryHeroBand.IsShown) return false;
            var player = GetCharacterForActionStrip();
            if (player == null) return false;
            var combo = player.GetComboActions();
            if (combo == null || combo.Count == 0) return false;

            var grid = ScreenToGrid(position);
            int displayCount = ActionInfoStripLayout.GetDisplayPanelCount(combo.Count);
            if (!ActionInfoStripLayout.TryGetPanelIndex(grid.X, grid.Y, displayCount, out int idx))
                return false;
            // Must match strip rendering / release hit-test; ignore empty padded slots.
            if (idx < 0 || idx >= combo.Count)
                return false;

            _comboStripDragging = true;
            _comboStripDragFrom = idx;
            _comboStripSnapshot = new List<RPGGame.Action>(combo);
            e.Pointer.Capture(gameCanvas);
            e.Handled = true;
            return true;
        }

        private Point _actionSequenceDragPress;

        /// <summary>
        /// Action Sequence editor: a press on a library card (<c>cpi:pool:N</c>) or a sequence card (<c>cpi:rm:N</c>) arms a
        /// drag. The click is deferred to release so a press-and-release in place still adds (a sequence card click does nothing).
        /// </summary>
        private bool TryArmActionSequenceDrag(PointerPressedEventArgs e, Point position)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.Inventory || !ActionSequenceEditorLayout.IsOpen)
                return false;
            var player = game.CurrentPlayer;
            if (player == null)
                return false;
            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null || string.IsNullOrEmpty(el.Value) || !ComboPointerInput.TryParse(el.Value, out var kind, out int index))
                return false;

            if (kind == ComboPointerInput.Kind.PoolAdd)
            {
                var pool = player.GetActionPool();
                if (index < 0 || index >= pool.Count)
                    return false;
                ActionSequenceDragState.ArmFromLibrary(index, pool[index].Name, grid.X, grid.Y);
            }
            else if (kind == ComboPointerInput.Kind.SequenceRemove)
            {
                var combo = player.GetComboActions();
                if (index < 0 || index >= combo.Count)
                    return false;
                ActionSequenceDragState.ArmFromSequence(index, combo[index].Name, grid.X, grid.Y);
            }
            else
                return false;

            _actionSequenceDragPress = position;
            e.Pointer.Capture(gameCanvas);
            e.Handled = true;
            return true;
        }

        /// <summary>
        /// Release in the Action Sequence editor: no movement runs the deferred click. Dropped onto the middle of a sequence
        /// card, a library card replaces it and a sequence card swaps with it. Dropped between cards, a library card is added
        /// there and a sequence card moves there; a sequence card dropped off the sequence is taken out. A library card
        /// dropped elsewhere cancels.
        /// </summary>
        private void FinishActionSequenceDrag(Point releasePosition)
        {
            bool moved = ActionSequenceDragState.IsActive;
            int fromLibrary = ActionSequenceDragState.FromLibraryIndex;
            int fromSequence = ActionSequenceDragState.FromSequenceIndex;
            ActionSequenceDragState.Clear();

            if (!moved)
            {
                // Playtest 2026-11-21: a left click on a sequence card only inspects it (the details panel follows hover);
                // it is taken out by a right-click or by dragging it off the sequence. A library card click still adds.
                if (fromSequence >= 0)
                    game?.RefreshPersistentChromeAfterStatsToggle();
                else
                    HandleMouseClick(_actionSequenceDragPress);
                return;
            }
            if (game == null)
                return;

            var grid = ScreenToGrid(releasePosition);
            if (!ActionSequenceEditorLayout.DropTargetAt(grid.X, grid.Y, out int slot, out bool onto))
                slot = -1;
            string? token = null;
            if (onto && fromLibrary >= 0)
                token = ComboPointerInput.Replace(fromLibrary, slot);
            else if (onto && fromSequence >= 0)
                token = slot != fromSequence ? ComboPointerInput.Swap(fromSequence, slot) : null;
            else if (fromLibrary >= 0 && slot >= 0)
                token = ComboPointerInput.Insert(fromLibrary, slot);
            else if (fromSequence >= 0 && slot >= 0)
                token = ComboPointerInput.Move(fromSequence, slot);
            else if (fromSequence >= 0)
                token = $"{ComboPointerInput.Prefix}rm:{fromSequence}";

            if (token != null)
                _ = game.HandleInput(token);
            else
                game.RefreshPersistentChromeAfterStatsToggle();
        }

        /// <summary>
        /// New inventory: a press on a bag tile (<c>invsel:N</c>) or a filled paper-doll slot (<c>invslot:slot</c>) arms a drag.
        /// The click itself is deferred to release so a press-and-release in place still selects.
        /// </summary>
        private bool TryArmInventoryDrag(PointerPressedEventArgs e, Point position)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.Inventory || !canvasUI.IsInventoryGridViewEnabled)
                return false;
            var player = game.CurrentPlayer;
            if (player == null)
                return false;

            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null || string.IsNullOrEmpty(el.Value))
                return false;

            if (el.Value.StartsWith(InventoryDetailViewState.SelectInputPrefix, StringComparison.Ordinal))
            {
                var inventory = game.StateManager.CurrentInventory;
                if (!int.TryParse(el.Value.Substring(InventoryDetailViewState.SelectInputPrefix.Length), out int index)
                    || inventory == null || index < 0 || index >= inventory.Count)
                    return false;
                InventoryDragState.ArmFromBag(index, inventory[index], grid.X, grid.Y);
            }
            else if (el.Value.StartsWith(InventoryDetailViewState.SlotInputPrefix, StringComparison.Ordinal))
            {
                string slot = el.Value.Substring(InventoryDetailViewState.SlotInputPrefix.Length);
                var item = player.Equipment.GetSlotItem(slot);
                if (item == null)
                    return false;
                InventoryDragState.ArmFromSlot(slot, item, grid.X, grid.Y);
            }
            else
                return false;

            _inventoryDragPressPosition = position;
            e.Pointer.Capture(gameCanvas);
            e.Handled = true;
            return true;
        }

        /// <summary>
        /// Skill tree: a press inside the tree panel arms a pan. The click is deferred to release so a press-and-release
        /// in place still selects the box under the pointer.
        /// </summary>
        private bool TryArmSkillTreeDrag(PointerPressedEventArgs e, Point position)
        {
            if (game?.StateManager?.CurrentState != GameState.SkillTree)
                return false;
            var grid = ScreenToGrid(position);
            if (!SkillTreeRenderer.TreeBoundsContain(grid.X, grid.Y))
                return false;

            _skillTreeDragArmed = true;
            _skillTreeDragging = false;
            _skillTreeDragPress = position;
            _skillTreeDragRowsSent = 0;
            e.Pointer.Capture(gameCanvas);
            e.Handled = true;
            return true;
        }

        /// <summary>Grab-and-pull: dragging down reveals the canopy above, dragging up the roots below.</summary>
        private void DragSkillTree(Point position)
        {
            if (game == null)
                return;
            if (!_skillTreeDragging)
            {
                if (Math.Abs(position.Y - _skillTreeDragPress.Y) < SkillTreeDragThresholdPx)
                    return;
                _skillTreeDragging = true;
                canvasUI?.ClearHoverStates();
            }
            int rows = ScreenToGrid(_skillTreeDragPress).Y - ScreenToGrid(position).Y;
            int step = rows - _skillTreeDragRowsSent;
            if (step == 0)
                return;
            _skillTreeDragRowsSent = rows;
            _ = game.HandleInput(SkillTreeMenuHandler.ScrollByPrefix + step);
        }

        /// <summary>
        /// Release of an armed inventory drag: no movement runs the deferred click; a bag item dropped on the paper doll equips
        /// into its own slot; gear dropped on the bag unequips. Anything else cancels.
        /// </summary>
        private void FinishInventoryDrag(Point releasePosition)
        {
            bool moved = InventoryDragState.IsActive;
            int fromIndex = InventoryDragState.SourceInventoryIndex;
            string? fromSlot = InventoryDragState.SourceSlot;
            InventoryDragState.Clear();

            if (!moved)
            {
                HandleMouseClick(_inventoryDragPressPosition);
                return;
            }
            if (game == null)
                return;

            var grid = ScreenToGrid(releasePosition);
            string? token = null;
            // A bag item dropped anywhere on the left (hero) panel equips into its own slot, not only on the gear figure.
            if (fromIndex >= 0 && (InventoryScreenRenderer.BoundsContain(InventoryScreenRenderer.LastPaperDollBounds, grid.X, grid.Y)
                || LayoutConstants.ContainsLeftPanel(grid.X, grid.Y)))
                token = InventoryDetailViewState.DropEquipPrefix + fromIndex;
            else if (fromSlot != null && InventoryScreenRenderer.BoundsContain(InventoryScreenRenderer.LastBagGridBounds, grid.X, grid.Y))
                token = InventoryDetailViewState.DropUnequipPrefix + fromSlot;

            if (token != null)
                _ = game.HandleInput(token);
            else
                game.RefreshPersistentChromeAfterStatsToggle();
        }
    }
}
