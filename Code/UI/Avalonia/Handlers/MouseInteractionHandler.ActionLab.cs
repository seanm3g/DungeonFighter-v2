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
        /// Action Lab: hero HP bar — right-click heals +5 (capped at max). Left-click damage is handled in <see cref="ProcessElementClick"/>.
        /// </summary>
        private bool TryApplyActionLabHeroHpRightClick(Point position)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.ActionInteractionLab)
                return false;
            var session = ActionInteractionLabSession.Current;
            if (session == null)
                return false;
            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null || !string.Equals(el.Value, ActionLabLeftPanelStatAdjustment.HeroHpHoverId, StringComparison.Ordinal))
                return false;
            ActionLabLeftPanelStatAdjustment.ApplyHeroHpRightClickHeal(session.LabPlayer);
            canvasUI.RenderCombat(session.LabPlayer, session.LabEnemy, new List<string>());
            return true;
        }

        /// <summary>
        /// Action Lab: left-click increases STATS row values and level (HERO line); right-click decreases (see <see cref="ActionLabLeftPanelStatAdjustment"/>).
        /// Hero HP bar: left-click applies 5% max HP damage; right-click heals +5 (see <see cref="TryApplyActionLabHeroHpRightClick"/>).
        /// </summary>
        private bool TryApplyActionLabLeftPanelStatFromElement(ClickableElement element, int delta)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.ActionInteractionLab)
                return false;
            var session = ActionInteractionLabSession.Current;
            if (session == null)
                return false;
            if (!ActionLabLeftPanelStatAdjustment.TryApply(session.LabPlayer, element.Value, delta))
                return false;
            canvasUI.RenderCombat(session.LabPlayer, session.LabEnemy, new List<string>());
            return true;
        }

        /// <summary>
        /// Action Lab: left-click increases enemy level; right-click decreases (right panel <c>rphover:enemy:level</c>).
        /// </summary>
        private bool TryApplyActionLabRightPanelEnemyLevelFromElement(ClickableElement element, int delta)
        {
            if (canvasUI == null || game?.StateManager?.CurrentState != GameState.ActionInteractionLab)
                return false;
            var session = ActionInteractionLabSession.Current;
            if (session == null)
                return false;
            if (!ActionLabRightPanelEnemyAdjustment.TryApply(session, element.Value, delta))
                return false;
            canvasUI.RenderCombat(session.LabPlayer, session.LabEnemy, new List<string>());
            return true;
        }

        /// <summary>
        /// Hit-test grid cell for enemy level row (used for right-click decrease).
        /// </summary>
        private bool TryApplyActionLabRightPanelEnemyLevelAt(Point position, int delta)
        {
            if (canvasUI == null)
                return false;
            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null)
                return false;
            return TryApplyActionLabRightPanelEnemyLevelFromElement(el, delta);
        }

        /// <summary>
        /// Hit-test grid cell for a STATS <c>lphover:stat:*</c> row and apply delta (used for right-click).
        /// </summary>
        private bool TryApplyActionLabLeftPanelStatAt(Point position, int delta)
        {
            if (canvasUI == null)
                return false;
            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null)
                return false;
            return TryApplyActionLabLeftPanelStatFromElement(el, delta);
        }

        /// <summary>
        /// Action Lab: right-click a GEAR row for a menu (change gear in the editor, or None to unequip).
        /// </summary>
        private bool TryScheduleActionLabGearEdit(Point position)
        {
            if (game?.StateManager?.CurrentState != GameState.ActionInteractionLab)
                return false;
            if (canvasUI == null)
                return false;
            var lab = ActionInteractionLabSession.Current;
            if (lab == null)
                return false;

            var grid = ScreenToGrid(position);
            var el = canvasUI.GetElementAt(grid.X, grid.Y);
            if (el == null || string.IsNullOrEmpty(el.Value))
                return false;

            string prefix = LeftPanelHoverState.Prefix + "gear:";
            if (!el.Value.StartsWith(prefix, StringComparison.Ordinal))
                return false;

            string slotKey = el.Value.Substring(prefix.Length);
            if (!TryMapGearHoverToEditSlot(slotKey, out ActionLabGearEditSlot editSlot, out string equipSlot))
                return false;

            var owner = canvasUI.GetMainWindow();
            var player = lab.LabPlayer;

            var flyout = new MenuFlyout();
            var changeItem = new MenuItem { Header = "Change gear…" };
            changeItem.Click += async (_, _) =>
            {
                flyout.Hide();
                var item = await ActionLabWeaponEditDialog.ShowGearEditAsync(owner, player, editSlot).ConfigureAwait(true);
                if (item != null)
                {
                    if (!lab.TryApplyLabGear(item, equipSlot, out var labEquipFail))
                    {
                        string msg = string.IsNullOrEmpty(labEquipFail)
                            ? "Cannot equip that item on the lab hero."
                            : labEquipFail;
                        canvasUI?.ShowInvalidKeyMessage(msg);
                    }
                }
            };
            var noneItem = new MenuItem { Header = "None" };
            noneItem.Click += (_, _) =>
            {
                flyout.Hide();
                lab.ClearLabGear(equipSlot);
            };
            flyout.Items.Add(changeItem);
            flyout.Items.Add(noneItem);
            flyout.ShowAt(gameCanvas, showAtPointer: true);
            return true;
        }

        private static bool TryMapGearHoverToEditSlot(string slotKey, out ActionLabGearEditSlot editSlot, out string equipSlot)
        {
            switch (slotKey.ToLowerInvariant())
            {
                case "weapon": editSlot = ActionLabGearEditSlot.Weapon; break;
                case "head": editSlot = ActionLabGearEditSlot.Head; break;
                case "body": editSlot = ActionLabGearEditSlot.Body; break;
                case "legs": editSlot = ActionLabGearEditSlot.Legs; break;
                case "feet": editSlot = ActionLabGearEditSlot.Feet; break;
                default:
                    editSlot = default;
                    equipSlot = "";
                    return false;
            }

            equipSlot = ActionLabWeaponEditDialog.GetEquipSlotName(editSlot);
            return true;
        }
    }
}
