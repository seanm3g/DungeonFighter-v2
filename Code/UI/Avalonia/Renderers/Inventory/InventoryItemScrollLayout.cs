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

    public readonly struct InventoryItemVisibleRange
    {
        public InventoryItemVisibleRange(int firstIndex, int lastExclusiveIndex, int usedRows, int itemCount)
        {
            FirstIndex = firstIndex;
            LastExclusiveIndex = lastExclusiveIndex;
            UsedRows = usedRows;
            ItemCount = itemCount;
        }

        public int FirstIndex { get; }
        public int LastExclusiveIndex { get; }
        public int UsedRows { get; }
        public int ItemCount { get; }
        public int VisibleItemCount => Math.Max(0, LastExclusiveIndex - FirstIndex);
        public bool HasItemsAbove => FirstIndex > 0;
        public bool HasItemsBelow => LastExclusiveIndex < ItemCount;
    }

    public static class InventoryItemScrollLayout
    {
        public const int ScrollStepItems = 1;
        public const int PageScrollStepItems = 5;

        public static int GetBottomMenuStartY(int contentStartY, int contentHeight, bool hasConfirmationBlock)
        {
            int confirmationRows = hasConfirmationBlock ? 6 : 0;
            // Header + 4 action rows (equip/unequip, discard/trade-up, snapshot, exit) + shortcut hint padding.
            return contentStartY + contentHeight - 12 - confirmationRows;
        }

        public static int ClampFirstVisibleIndex(int requestedFirstIndex, int itemCount)
        {
            if (itemCount <= 0)
                return 0;
            return Math.Max(0, Math.Min(requestedFirstIndex, itemCount - 1));
        }

        public static bool RequiresScrollStatus(IReadOnlyList<int> itemLineCounts, int availableRows, int firstVisibleIndex)
        {
            if (itemLineCounts == null || itemLineCounts.Count == 0 || availableRows <= 0)
                return false;

            int totalRows = 0;
            for (int i = 0; i < itemLineCounts.Count; i++)
                totalRows += Math.Max(1, itemLineCounts[i]);

            return totalRows > availableRows;
        }

        /// <summary>Rows reserved for scroll hints: one at the bottom when scrolling is needed, plus one at the top when scrolled down.</summary>
        public static int GetReservedIndicatorRows(int firstVisibleIndex, bool requiresScrollStatus)
        {
            if (!requiresScrollStatus)
                return 0;

            return firstVisibleIndex > 0 ? 2 : 1;
        }

        public static string BuildTopScrollHint(int hiddenItemCount)
        {
            string arrow = AsciiArtAssets.UIElements.ArrowUp;
            return hiddenItemCount == 1
                ? $"{arrow} 1 item above — scroll up"
                : $"{arrow} {hiddenItemCount} items above — scroll up";
        }

        public static string BuildBottomScrollHint(InventoryItemVisibleRange visibleRange, int firstDisplay, int lastDisplay)
        {
            string arrowDown = AsciiArtAssets.UIElements.ArrowDown;
            string arrowUp = AsciiArtAssets.UIElements.ArrowUp;
            int hiddenBelow = visibleRange.ItemCount - visibleRange.LastExclusiveIndex;

            if (visibleRange.HasItemsBelow)
            {
                string hiddenText = hiddenBelow == 1 ? "1 more item below" : $"{hiddenBelow} more items below";
                return $"{arrowDown} {hiddenText} — scroll down ({firstDisplay}-{lastDisplay} of {visibleRange.ItemCount})";
            }

            if (visibleRange.HasItemsAbove)
                return $"{arrowUp} End of list ({firstDisplay}-{lastDisplay} of {visibleRange.ItemCount}) — scroll up";

            return $"Showing {firstDisplay}-{lastDisplay} of {visibleRange.ItemCount}";
        }

        public static InventoryItemVisibleRange CalculateVisibleRange(IReadOnlyList<int> itemLineCounts, int requestedFirstIndex, int availableRows)
        {
            if (itemLineCounts == null)
                return new InventoryItemVisibleRange(0, 0, 0, 0);

            int itemCount = itemLineCounts.Count;
            int firstIndex = ClampFirstVisibleIndex(requestedFirstIndex, itemCount);
            if (itemCount == 0 || availableRows <= 0)
                return new InventoryItemVisibleRange(firstIndex, firstIndex, 0, itemCount);

            int usedRows = 0;
            int index = firstIndex;
            while (index < itemCount)
            {
                int rowLines = Math.Max(1, itemLineCounts[index]);
                if (usedRows + rowLines > availableRows)
                    break;

                usedRows += rowLines;
                index++;
            }

            return new InventoryItemVisibleRange(firstIndex, index, usedRows, itemCount);
        }
    }
}
