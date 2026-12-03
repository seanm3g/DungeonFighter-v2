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

    public partial class InventoryScreenRenderer
    {
        /// <summary>Width of the detail view's left list: selection marker + "[NN] " + truncated name.</summary>
        private const int DetailViewListWidth = 2 + 5 + InventoryDetailViewState.ListNameMaxChars + 3;

        /// <summary>
        /// F1 detail view: one line per item on the left (names cut at <see cref="InventoryDetailViewState.ListNameMaxChars"/>),
        /// full description of the selected item on the right. Rows click as <c>invsel:{inventoryIndex}</c>.
        /// </summary>
        private void RenderDetailView(
            int x,
            int y,
            int width,
            int actionsStartY,
            int detailExtendedBottomY,
            Character character,
            List<InventoryDisplayEntry> displayEntries,
            int itemScrollOffset,
            int selectedInventoryIndex,
            bool blockRowClicks,
            ref int currentLineCount)
        {
            int listX = x + 2;
            int listWidth = Math.Min(DetailViewListWidth, Math.Max(1, (width - 4) / 2));
            int separatorX = listX + listWidth + 1;
            int detailX = separatorX + 2;
            int detailWidth = Math.Max(1, x + width - 2 - detailX);
            int topY = y;
            int bottomY = actionsStartY - 1;
            int availableRows = Math.Max(0, bottomY - topY);

            var lineCounts = Enumerable.Repeat(1, displayEntries.Count).ToList();
            int firstIndex = InventoryItemScrollLayout.ClampFirstVisibleIndex(itemScrollOffset, displayEntries.Count);
            bool showScrollStatus = InventoryItemScrollLayout.RequiresScrollStatus(lineCounts, availableRows, firstIndex);
            if (!showScrollStatus)
                firstIndex = 0;
            int indicatorRows = InventoryItemScrollLayout.GetReservedIndicatorRows(firstIndex, showScrollStatus);
            var visibleRange = InventoryItemScrollLayout.CalculateVisibleRange(lineCounts, firstIndex, Math.Max(0, availableRows - indicatorRows));

            var selected = ResolveDetailViewSelection(displayEntries, selectedInventoryIndex, visibleRange.FirstIndex);
            LastListVisibleCount = Math.Max(1, visibleRange.VisibleItemCount);

            int rowY = topY;
            if (showScrollStatus && visibleRange.HasItemsAbove)
            {
                canvas.AddText(listX, rowY, $"{AsciiArtAssets.UIElements.ArrowUp} {visibleRange.FirstIndex} more above", AsciiArtAssets.Colors.Gray);
                rowY++;
                currentLineCount++;
            }

            for (int displayIndex = visibleRange.FirstIndex; displayIndex < visibleRange.LastExclusiveIndex; displayIndex++)
            {
                var entry = displayEntries[displayIndex];
                bool isSelected = selectedEquippedItem == null && entry.InventoryIndex == selected.InventoryIndex;
                textWriter.RenderSegments(BuildDetailViewListRowSegments(entry, character, isSelected), listX, rowY);
                if (!blockRowClicks)
                {
                    clickableElements.Add(InventoryButtonFactory.CreateButton(
                        listX,
                        rowY,
                        listWidth,
                        1,
                        InventoryDetailViewState.SelectInputPrefix + entry.InventoryIndex,
                        $"[{entry.DisplayNumber}] {entry.Item.Name}",
                        tooltipHoverValue: null));
                }
                rowY++;
                currentLineCount++;
            }

            if (showScrollStatus)
            {
                int hiddenBelow = visibleRange.ItemCount - visibleRange.LastExclusiveIndex;
                string status = hiddenBelow > 0
                    ? $"{AsciiArtAssets.UIElements.ArrowDown} {hiddenBelow} more below"
                    : $"{visibleRange.ItemCount} items";
                canvas.AddText(listX, bottomY - 1, status, hiddenBelow > 0 ? AsciiArtAssets.Colors.Gray : AsciiArtAssets.Colors.DarkGray);
                currentLineCount++;
            }

            int detailBottomY = ResolveDetailBottomY(x, separatorX, bottomY, detailExtendedBottomY);
            for (int sepY = topY; sepY < detailBottomY; sepY++)
                canvas.AddText(separatorX, sepY, "│", AsciiArtAssets.Colors.DarkGray);

            var paneItem = selectedEquippedItem ?? selected.Item;
            if (paneItem != null)
                RenderDetailPane(detailX, topY, detailWidth, detailBottomY, paneItem, character, ref currentLineCount);
        }

        private static string TruncateTo(string? text, int max)
        {
            string s = text ?? "";
            if (max <= 0)
                return "";
            return s.Length <= max ? s : s.Substring(0, max);
        }

        /// <summary>Selected entry when it is still listed; otherwise the first visible row.</summary>
        internal static InventoryDisplayEntry ResolveDetailViewSelection(List<InventoryDisplayEntry> displayEntries, int selectedInventoryIndex, int firstVisibleIndex)
        {
            foreach (var entry in displayEntries)
            {
                if (entry.InventoryIndex == selectedInventoryIndex)
                    return entry;
            }

            if (displayEntries.Count == 0)
                return default;
            return displayEntries[Math.Clamp(firstVisibleIndex, 0, displayEntries.Count - 1)];
        }

        /// <summary>Cuts names longer than <see cref="InventoryDetailViewState.ListNameMaxChars"/> and appends "...".</summary>
        internal static string TruncateDetailViewListName(string? name)
        {
            string full = name ?? "";
            int max = InventoryDetailViewState.ListNameMaxChars;
            return full.Length <= max ? full : full.Substring(0, max).TrimEnd() + "...";
        }

        internal static List<ColoredText> BuildDetailViewListRowSegments(InventoryDisplayEntry entry, Character character, bool isSelected)
        {
            var item = entry.Item;
            bool blocked = ItemRendererHelper.IsEquipBlockedForCharacter(item, character);
            Color nameColor = blocked ? AsciiArtAssets.Colors.Red : ItemThemeProvider.GetRarityColor(item.Rarity?.Trim() ?? "Common");

            var builder = new ColoredTextBuilder();
            builder.Add(isSelected ? "> " : "  ", AsciiArtAssets.Colors.Gold);
            builder.Add($"[{entry.DisplayNumber}] ", isSelected ? AsciiArtAssets.Colors.White : AsciiArtAssets.Colors.Gray);
            builder.Add(TruncateDetailViewListName(item.Name), nameColor);
            return builder.Build();
        }

        /// <summary>Right-hand description: full name, actions, stats, mods, requirement and trade-up lock notes.</summary>
        private void RenderDetailPane(int x, int y, int width, int bottomY, Item item, Character character, ref int currentLineCount)
        {
            int written = textWriter.WriteLineColoredWrapped(ItemRendererHelper.BuildItemNameSegments(-1, item, character), x, y, width);
            y += written;
            currentLineCount += written;
            // The item level (from item generation) sits right under the rarity / type header.
            canvas.AddText(x, y, ItemLevelLine(item), AsciiArtAssets.Colors.Gray);
            y += 2;
            currentLineCount += 2;

            var itemActions = character.Equipment.GetGearActions(item);
            if (itemActions != null && itemActions.Count > 0 && y < bottomY)
            {
                written = textWriter.WriteLineColoredWrapped(BuildActionsLine(itemActions), x, y, width);
                y += written;
                currentLineCount += written;
            }

            var itemStats = ItemStatFormatter.GetItemStats(item, character);
            // Keep the mods line and the vs-equipped table. Stat lines are the part that can shrink.
            int tailRows = EstimateDetailTailRows(item, character, width);
            int statsBudget = Math.Max(0, bottomY - y - tailRows);
            if (statsBudget > 0 && itemStats.Count > 0)
            {
                var cappedStats = itemStats.Count > statsBudget ? itemStats.GetRange(0, statsBudget) : itemStats;
                ItemRendererHelper.RenderItemStats(textWriter, canvas, x, y, cappedStats, ref y, ref currentLineCount, useColoredText: true,
                    displayedItem: item, weaponSpeedBaseline: character.Weapon as WeaponItem,
                    armorComparisonBaseline: ItemRendererHelper.GetArmorComparisonBaseline(character, item),
                    characterForEquipRequirements: character);
            }

            foreach (var triggerLine in BuildTriggerLines(item))
            {
                if (y >= bottomY) break;
                written = textWriter.WriteLineColoredWrapped(triggerLine, x, y, width);
                y += written;
                currentLineCount += written;
            }

            if (item.Modifications.Count > 0 && y < bottomY)
            {
                written = textWriter.WriteLineColoredWrapped(
                    ItemComparisonRenderer.BuildModsLineSegments(item.Modifications, ColorPalette.Cyan.GetColor(), AsciiArtAssets.Colors.White, item),
                    x, y, width);
                y += written;
                currentLineCount += written;
            }

            if (ItemTagSynergy.GetDisplayTags(item).Count > 0 && y < bottomY)
            {
                written = textWriter.WriteLineColoredWrapped(
                    ItemTagSynergy.BuildTagsLineSegments(item, character, ColorPalette.Cyan.GetColor()),
                    x, y, width);
                y += written;
                currentLineCount += written;
            }

            if (!item.MeetsRequirements(character) && y + 1 < bottomY)
            {
                y++;
                string reason = item.GetEquipBlockedReason(character) ?? "Attribute requirements not met.";
                written = textWriter.WriteLineColoredWrapped(new List<ColoredText> { new ColoredText(reason, AsciiArtAssets.Colors.Red) }, x, y, width);
                // Hovering the line explains the attribute it names (e.g. Finesse = AGI + TEC).
                string? blockingKey = item.GetEquipBlockingRequirementKey(character);
                if (blockingKey != null)
                {
                    clickableElements.Add(new ClickableElement
                    {
                        X = x,
                        Y = y,
                        Width = Math.Max(1, Math.Min(width, reason.Length)),
                        Height = Math.Max(1, written),
                        Type = ElementType.Text,
                        Value = Prefix + "attr:" + blockingKey,
                        DisplayText = reason
                    });
                }
                y += written;
                currentLineCount += written;
            }

            if (item.ExcludeFromTradeUp && y + 1 < bottomY)
            {
                y++;
                canvas.AddText(x, y, "Locked: not used in trade-ups", AsciiArtAssets.Colors.Gray);
                y++;
                currentLineCount++;
            }

            RenderEquippedComparison(x, y + 1, width, bottomY, item, character, ref currentLineCount);
        }

        /// <summary>
        /// Below the selected item: one table of stat totals (this item, the piece worn in its slot, and the change from
        /// swapping), then the actions the swap would gain and lose.
        /// </summary>
        private void RenderEquippedComparison(int x, int y, int width, int bottomY, Item selectedItem, Character character, ref int currentLineCount)
        {
            string? slot = InventoryActionPoolEntries.GetEquipSlotForItem(selectedItem);
            if (slot == null || y + 1 >= bottomY)
                return;

            var equipped = character.Equipment.GetSlotItem(slot);
            if (ReferenceEquals(equipped, selectedItem))
                return;

            string rule = "── vs Equipped ";
            canvas.AddText(x, y, TruncateTo(rule + new string('─', Math.Max(0, width - rule.Length)), width), AsciiArtAssets.Colors.DarkGray);
            y++;
            currentLineCount++;

            if (equipped == null)
            {
                canvas.AddText(x, y, "(empty slot - everything here is a gain)", AsciiArtAssets.Colors.DarkGray);
                currentLineCount++;
                return;
            }

            int written = textWriter.WriteLineColoredWrapped(ItemRendererHelper.BuildItemNameSegments(-1, equipped, character), x, y, width);
            y += written + 1;
            currentLineCount += written + 1;

            const int valueCol = 7;
            int labelCol = Math.Max(8, width - valueCol * 3);
            Color headerColor = AsciiArtAssets.Colors.Gray;
            if (y < bottomY)
            {
                canvas.AddText(x + labelCol, y, "New".PadLeft(valueCol), headerColor);
                canvas.AddText(x + labelCol + valueCol, y, "Worn".PadLeft(valueCol), headerColor);
                canvas.AddText(x + labelCol + valueCol * 2, y, "Change".PadLeft(valueCol), headerColor);
                y++;
                currentLineCount++;
            }

            var rows = ItemComparisonTable.Build(
                ItemStatFormatter.GetStatContributions(selectedItem, character),
                ItemStatFormatter.GetStatContributions(equipped, character));
            foreach (var row in rows)
            {
                if (y >= bottomY)
                    return;
                Color changeColor = row.Verdict switch
                {
                    ItemComparisonVerdict.Better => ColorPalette.Success.GetColor(),
                    ItemComparisonVerdict.Worse => ColorPalette.Error.GetColor(),
                    _ => AsciiArtAssets.Colors.DarkGray
                };
                canvas.AddText(x, y, TruncateTo(row.Label, labelCol - 1), ColorPalette.Info.GetColor());
                canvas.AddText(x + labelCol, y, TruncateTo(row.NewText, valueCol - 1).PadLeft(valueCol), AsciiArtAssets.Colors.White);
                canvas.AddText(x + labelCol + valueCol, y, TruncateTo(row.WornText, valueCol - 1).PadLeft(valueCol), AsciiArtAssets.Colors.Gray);
                canvas.AddText(x + labelCol + valueCol * 2, y, TruncateTo(row.ChangeText, valueCol - 1).PadLeft(valueCol), changeColor);
                y++;
                currentLineCount++;
            }

            var (gained, lost) = ItemComparisonTable.DiffActions(
                character.Equipment.GetGearActions(selectedItem),
                character.Equipment.GetGearActions(equipped));
            y++;
            if (gained.Count == 0 && lost.Count == 0)
            {
                if (y < bottomY)
                {
                    canvas.AddText(x, y, "Actions: same", AsciiArtAssets.Colors.DarkGray);
                    currentLineCount += 2;
                }
                return;
            }

            if (gained.Count > 0 && y < bottomY)
            {
                var b = new ColoredTextBuilder();
                b.Add("+ Gain: ", ColorPalette.Success.GetColor());
                b.Add(string.Join(", ", gained), AsciiArtAssets.Colors.White);
                written = textWriter.WriteLineColoredWrapped(b.Build(), x, y, width);
                y += written;
                currentLineCount += written + 1;
            }

            if (lost.Count > 0 && y < bottomY)
            {
                var b = new ColoredTextBuilder();
                b.Add("- Lose: ", ColorPalette.Error.GetColor());
                b.Add(string.Join(", ", lost), AsciiArtAssets.Colors.White);
                written = textWriter.WriteLineColoredWrapped(b.Build(), x, y, width);
                currentLineCount += written;
            }
        }
    }
}
