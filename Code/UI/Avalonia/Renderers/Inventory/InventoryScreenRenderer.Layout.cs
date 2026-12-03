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
        /// <summary>Grid tile height in rows; the width is chosen per frame so tiles come out square in pixels.</summary>
        internal const int GridTileRows = 4;

        /// <summary>Narrowest description pane beside the grid.</summary>
        private const int GridDetailMinWidth = 34;

        /// <summary>Last scroll row that still fills the grid (set every grid render; the coordinator caps scrolling at it).</summary>
        public static int LastGridMaxFirstRow { get; private set; }

        /// <summary>Items the last grid / detail list render showed at once (Up / Down keep the selection inside it).</summary>
        public static int LastListVisibleCount { get; private set; } = 1;

        /// <summary>Square-in-pixels tile width (columns) for <paramref name="tileRows"/> rows of the current font.</summary>
        internal static int GridTileColumns(double charWidth, double charHeight, int tileRows)
        {
            if (charWidth <= 0 || charHeight <= 0)
                return tileRows * 2;
            return Math.Max(3, (int)Math.Round(tileRows * charHeight / charWidth));
        }

        /// <summary>Square-in-pixels tile height (rows) for <paramref name="columns"/> columns of the current font.</summary>
        internal static int GridRowsForColumns(double charWidth, double charHeight, int columns)
        {
            if (columns <= 0)
                return 0;
            if (charWidth <= 0 || charHeight <= 0)
                return Math.Max(1, (columns + 1) / 2);
            return Math.Max(1, (int)Math.Round(columns * charWidth / charHeight));
        }

        /// <summary>
        /// Selected-item icon in the detail pane. Square in pixels, up to the pane width, and short enough
        /// to leave <paramref name="textRows"/> for the description. When that square would crowd the text,
        /// both axes shrink together. (0, 0) when the pane cannot hold a 4-row picture and that text.
        /// </summary>
        internal static (int Columns, int Rows) DetailHeroIconSize(double charWidth, double charHeight, int detailWidth, int paneRows, int textRows = 12)
        {
            if (detailWidth < 4 || paneRows < 8)
                return (0, 0);
            int maxRows = paneRows - textRows;
            if (maxRows < 4)
                return (0, 0);

            int fullRows = GridRowsForColumns(charWidth, charHeight, detailWidth);
            if (fullRows >= 4 && fullRows <= maxRows)
                return (detailWidth, fullRows);

            if (fullRows < 4)
                return (0, 0);

            // A full-width square is taller than the text budget. Narrow it with the height so the
            // picture stays square instead of stretching across the pane.
            int columns = Math.Min(detailWidth, GridTileColumns(charWidth, charHeight, maxRows));
            int rows = GridRowsForColumns(charWidth, charHeight, columns);
            while (columns > 3 && rows > maxRows)
            {
                columns--;
                rows = GridRowsForColumns(charWidth, charHeight, columns);
            }

            if (rows < 4 || rows > maxRows || columns > detailWidth)
                return (0, 0);
            return (columns, rows);
        }

        /// <summary>Left column of the detail icon. A picture narrower than the pane is centered in it.</summary>
        internal static int DetailHeroIconX(int detailX, int detailWidth, int iconColumns)
        {
            int slack = detailWidth - iconColumns;
            if (slack <= 0)
                return detailX;
            return detailX + slack / 2;
        }

        /// <summary>
        /// Rows the detail description needs, matching <see cref="RenderDetailPane"/>: wrapped name, actions,
        /// one row per stat, then <see cref="EstimateDetailTailRows"/>.
        /// </summary>
        internal static int EstimateDetailTextRows(Item item, Character character, int width)
        {
            if (item == null || character == null)
                return 0;

            // Name, the item level line, then a blank row (as RenderDetailPane draws them).
            int rows = WrappedLineCount(ItemRendererHelper.BuildItemNameSegments(-1, item, character), width) + 2;
            var itemActions = character.Equipment.GetGearActions(item);
            if (itemActions != null && itemActions.Count > 0)
                rows += WrappedLineCount(BuildActionsLine(itemActions), width);
            rows += ItemStatFormatter.GetItemStats(item, character).Count;
            rows += EstimateDetailTailRows(item, character, width);
            return rows;
        }

        /// <summary>
        /// Rows after the stat block: mods, requirement note, trade-up lock, and the full vs-equipped table.
        /// Stat lines give these up first when the pane is short.
        /// </summary>
        internal static int EstimateDetailTailRows(Item item, Character character, int width)
        {
            if (item == null || character == null)
                return 0;

            int rows = 0;
            foreach (var triggerLine in BuildTriggerLines(item))
                rows += WrappedLineCount(triggerLine, width);

            if (item.Modifications.Count > 0)
            {
                rows += WrappedLineCount(
                    ItemComparisonRenderer.BuildModsLineSegments(item.Modifications, ColorPalette.Cyan.GetColor(), AsciiArtAssets.Colors.White, item),
                    width);
            }

            if (ItemTagSynergy.GetDisplayTags(item).Count > 0)
                rows += WrappedLineCount(ItemTagSynergy.BuildTagsLineSegments(item, character, ColorPalette.Cyan.GetColor()), width);

            if (!item.MeetsRequirements(character))
            {
                rows += 1;
                string reason = item.GetEquipBlockedReason(character) ?? "Attribute requirements not met.";
                rows += WrappedLineCount(new List<ColoredText> { new ColoredText(reason, AsciiArtAssets.Colors.Red) }, width);
            }

            if (item.ExcludeFromTradeUp)
                rows += 2;

            rows += EstimateComparisonRows(item, character, width);
            return rows;
        }

        /// <summary>Rows <see cref="RenderEquippedComparison"/> draws, including the blank row above the rule.</summary>
        internal static int EstimateComparisonRows(Item selectedItem, Character character, int width)
        {
            string? slot = InventoryActionPoolEntries.GetEquipSlotForItem(selectedItem);
            if (slot == null)
                return 0;

            var equipped = character.Equipment.GetSlotItem(slot);
            if (ReferenceEquals(equipped, selectedItem))
                return 0;

            int rows = 2; // gap, then the rule
            if (equipped == null)
                return rows + 1;

            rows += WrappedLineCount(ItemRendererHelper.BuildItemNameSegments(-1, equipped, character), width) + 1;
            rows += 1; // New / Worn / Change
            rows += ItemComparisonTable.Build(
                ItemStatFormatter.GetStatContributions(selectedItem, character),
                ItemStatFormatter.GetStatContributions(equipped, character)).Count;
            rows += 1; // gap before the action diff

            var (gained, lost) = ItemComparisonTable.DiffActions(
                character.Equipment.GetGearActions(selectedItem),
                character.Equipment.GetGearActions(equipped));
            if (gained.Count == 0 && lost.Count == 0)
                return rows + 1;

            if (gained.Count > 0)
            {
                var b = new ColoredTextBuilder();
                b.Add("+ Gain: ", ColorPalette.Success.GetColor());
                b.Add(string.Join(", ", gained), AsciiArtAssets.Colors.White);
                rows += WrappedLineCount(b.Build(), width);
            }

            if (lost.Count > 0)
            {
                var b = new ColoredTextBuilder();
                b.Add("- Lose: ", ColorPalette.Error.GetColor());
                b.Add(string.Join(", ", lost), AsciiArtAssets.Colors.White);
                rows += WrappedLineCount(b.Build(), width);
            }

            return rows;
        }

        private static int WrappedLineCount(List<ColoredText> segments, int width)
        {
            int n = TextWrappingHelper.WrapColoredSegments(segments, Math.Max(1, width)).Count;
            return Math.Max(1, n);
        }

        /// <summary>The item's own mechanics for the detail pane: "Triggers:" (combat) and "While equipped:" lines.</summary>
        private static List<List<ColoredText>> BuildTriggerLines(Item item)
        {
            var result = new List<List<ColoredText>>();
            // The trigger reads as the piece's material ("Obsidian (every 2): ..."), drawn in the material's color.
            var modifier = ModifierTooltipFormatter.ModifierSegments(item, AsciiArtAssets.Colors.White);
            if (modifier.Count > 0)
            {
                var line = new List<ColoredText> { new ColoredText("Modifier: ", ColorPalette.Cyan.GetColor()) };
                line.AddRange(modifier);
                result.Add(line);
            }
            return result;
        }

        /// <summary>"Item Level 12": the level the item rolled at (<see cref="Item.Level"/>), shown under the detail pane header.</summary>
        internal static string ItemLevelLine(Item item) => $"Item Level {Math.Max(1, item?.Level ?? 1)}";

        private static List<ColoredText> BuildActionsLine(IReadOnlyList<string> itemActions)
        {
            var actionsBuilder = new ColoredTextBuilder();
            actionsBuilder.Add("Actions: ", ColorPalette.Cyan.GetColor());
            actionsBuilder.Add(string.Join(", ", itemActions), AsciiArtAssets.Colors.White);
            return actionsBuilder.Build();
        }
    }
}
