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
        /// <summary>Rows per bag item in the new inventory list (icon height).</summary>
        internal const int ListRowHeight = 4;

        /// <summary>Item names in the new inventory list draw this much larger than the grid font.</summary>
        internal const double ListNameFontScale = 1.5;

        /// <summary>Grid rows between scaled name lines (a 1.5× line needs two rows).</summary>
        private const int ListNameLineStride = 2;

        /// <summary>
        /// New inventory: one row per bag item down the left (icon and name only), rarity-coloured names,
        /// the selected row framed gold; the selected item's large icon and full description on the right. Rows click as
        /// <c>invsel:{inventoryIndex}</c>, drag onto the left panel to equip, and hover the item tooltip.
        /// Scroll offset counts items. While <paramref name="hoveredItem"/> is set, rows sharing one of its affixes glow cyan.
        /// </summary>
        private void RenderGridView(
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
            Item? hoveredItem,
            ref int currentLineCount)
        {
            // Only the selected item lights partners, and only by material (hover no longer drives the glow).
            hoveredItem = InventoryAffixSynergy.ResolveInventorySource();
            var hoveredAffixes = InventoryAffixSynergy.GetMaterialKeys(hoveredItem);
            // A hovered set row in the left panel's Sets list overrides the selection: every bag item joining that set glows.
            string? hoveredSetMaterial = InventoryAffixSynergy.ResolveHoveredSetMaterial();
            int rowH = ListRowHeight;
            int iconCols = GridTileColumns(canvas.GetCharWidth(), canvas.GetCharHeight(), rowH);

            int topY = y;
            int bottomY = actionsStartY - 1;

            int listX = x + 2;
            int innerWidth = Math.Max(1, x + width - 2 - listX);
            int listWidth = Math.Max(24, Math.Min(innerWidth - GridDetailMinWidth - 3, innerWidth * 3 / 5));
            int separatorX = listX + listWidth + 1;
            int detailX = separatorX + 2;
            int detailWidth = Math.Max(1, x + width - 2 - detailX);
            LastBagGridBounds = (listX, topY, listWidth, bottomY - topY);

            const int statusRows = 1;
            int visibleRows = Math.Max(1, (bottomY - topY - statusRows) / rowH);
            int maxFirst = Math.Max(0, displayEntries.Count - visibleRows);
            LastGridMaxFirstRow = maxFirst;
            LastListVisibleCount = visibleRows;
            int firstIndex = Math.Clamp(itemScrollOffset, 0, maxFirst);

            var selected = ResolveDetailViewSelection(displayEntries, selectedInventoryIndex, firstIndex);
            bool haveArt = ItemArtAtlas.IsAvailable;
            int textX = listX + 2 + iconCols + 1;
            int textWidth = Math.Max(4, listX + listWidth - textX);

            int lastExclusive = Math.Min(displayEntries.Count, firstIndex + visibleRows);
            for (int displayIndex = firstIndex; displayIndex < lastExclusive; displayIndex++)
            {
                int ry = topY + (displayIndex - firstIndex) * rowH;
                var entry = displayEntries[displayIndex];
                var item = entry.Item;
                bool isSelected = selectedEquippedItem == null && entry.InventoryIndex == selected.InventoryIndex;
                bool blocked = ItemRendererHelper.IsEquipBlockedForCharacter(item, character);
                bool beingDragged = InventoryDragState.IsActive && InventoryDragState.SourceInventoryIndex == entry.InventoryIndex;
                bool synergy = !beingDragged && (hoveredSetMaterial != null
                    ? MaterialSetController.JoinsSet(character, item, hoveredSetMaterial)
                    : InventoryAffixSynergy.SharesAffix(item, hoveredItem, hoveredAffixes, includeMaterial: true));
                Color rarityColor = ItemThemeProvider.GetRarityColor(item.Rarity?.Trim() ?? "Common");
                Color nameColor = beingDragged ? AsciiArtAssets.Colors.DarkGray : blocked ? AsciiArtAssets.Colors.Red : rarityColor;

                if (synergy || isSelected)
                {
                    canvas.AddBox(listX, ry, listWidth, rowH, synergy ? SynergyFrameColor : AsciiArtAssets.Colors.Gold,
                        synergy ? SynergyGlowColor : default, borderThicknessPixels: 1);
                }

                if (!beingDragged)
                {
                    if (haveArt && ItemArtAtlas.TryGetIcon(item, out var bitmap, out var sourceRect))
                        canvas.AddImage(listX + 1, ry, iconCols, rowH, bitmap, sourceRect, paddingPixels: 1, followsAsciiStyle: true);
                    else
                        canvas.AddText(listX + 1, ry, TruncateTo(GetSlotName(item), iconCols), rarityColor);
                }

                // Icon + name only (details live in the pane on the right); long names wrap onto the row's second line.
                int scaledNameWidth = Math.Max(4, (int)Math.Floor(textWidth / ListNameFontScale));
                int maxNameLines = Math.Max(1, rowH / ListNameLineStride);
                var nameLines = WrapName(item.Name, scaledNameWidth, maxNameLines);
                // One line sits mid-row; two fill it.
                int nameTop = ry + (nameLines.Count == 1 ? (rowH - ListNameLineStride) / 2 : 0);
                // Normal rows color each word (material, quality, affix, base type); dragged / blocked rows stay one color.
                bool wordColors = !beingDragged && !blocked;
                var nameWords = wordColors ? NameWordColors(item) : null;
                int wordCursor = 0;
                for (int li = 0; li < nameLines.Count; li++)
                {
                    int lineY = nameTop + li * ListNameLineStride;
                    if (nameWords == null)
                        canvas.AddScaledText(textX, lineY, nameLines[li], nameColor, ListNameFontScale);
                    else
                        canvas.AddScaledText(textX, lineY, nameLines[li], LineCharColors(nameLines[li], nameWords, ref wordCursor, nameColor), ListNameFontScale);
                }

                if (!blockRowClicks)
                {
                    clickableElements.Add(InventoryButtonFactory.CreateButton(
                        listX, ry, listWidth, rowH,
                        InventoryDetailViewState.SelectInputPrefix + entry.InventoryIndex,
                        $"[{entry.DisplayNumber}] {item.Name}",
                        Prefix + "inv:" + entry.InventoryIndex));
                }
            }
            currentLineCount += visibleRows * rowH;
            LastBagGridFreeTopY = topY + Math.Max(0, lastExclusive - firstIndex) * rowH;

            bool scrolls = displayEntries.Count > visibleRows;
            string status = scrolls
                ? $"{firstIndex + 1}-{lastExclusive} of {displayEntries.Count} items"
                : $"{displayEntries.Count} items";
            Color statusColor = scrolls ? AsciiArtAssets.Colors.Gray : AsciiArtAssets.Colors.DarkGray;
            if (InventoryDragState.IsActive && InventoryDragState.FromSlot)
            {
                status = "Drop in the bag to unequip";
                statusColor = AsciiArtAssets.Colors.Green;
            }
            else if (InventoryDragState.IsActive && InventoryDragState.FromBag)
            {
                status = "Drop on the left panel to equip";
                statusColor = AsciiArtAssets.Colors.Green;
            }
            canvas.AddText(listX, bottomY - 1, TruncateTo(status, listWidth), statusColor);
            if (scrolls)
                MenuMouseScrollHint.DrawRightAligned(canvas, listX - 2, listWidth + 4, bottomY - 1);
            currentLineCount++;

            int detailBottomY = ResolveDetailBottomY(x, separatorX, bottomY, detailExtendedBottomY);
            for (int sepY = topY; sepY < detailBottomY; sepY++)
                canvas.AddText(separatorX, sepY, "│", AsciiArtAssets.Colors.DarkGray);
            LastDetailPaneBounds = (separatorX + 1, topY, x + width - 1 - separatorX, detailBottomY - topY);

            int tileRows = GridTileRows;
            int tileCols = GridTileColumns(canvas.GetCharWidth(), canvas.GetCharHeight(), tileRows);
            var paneItem = selectedEquippedItem ?? selected.Item;
            if (paneItem != null)
            {
                int detailY = topY;
                int paneRows = Math.Max(0, detailBottomY - topY);
                // +1 is the blank row between the icon and the description. Measure the real text so the
                // comparison table is not clipped under a square icon that only reserved 12 rows.
                int textRows = EstimateDetailTextRows(paneItem, character, detailWidth) + 1;
                var hero = DetailHeroIconSize(canvas.GetCharWidth(), canvas.GetCharHeight(), detailWidth, paneRows, textRows);
                if (haveArt && hero.Rows > 0 && ItemArtAtlas.TryGetHeroIcon(paneItem, out var bigBitmap, out var bigRect))
                {
                    int iconX = DetailHeroIconX(detailX, detailWidth, hero.Columns);
                    canvas.AddImage(iconX, detailY, hero.Columns, hero.Rows, bigBitmap, bigRect, paddingPixels: 0, fillFrame: true, followsAsciiStyle: true);
                    detailY += hero.Rows + 1;
                }
                LastDetailTextTopY = detailY;
                RenderDetailPane(detailX, detailY, detailWidth, detailBottomY, paneItem, character, ref currentLineCount);
            }
            RenderDragGhost(x, width, topY, bottomY, tileCols, tileRows, haveArt);
        }

        /// <summary>The item name's words in order, each with the color the full-name formatter gives it.</summary>
        private static List<(string Word, Color Color)> NameWordColors(Item item)
        {
            var words = new List<(string, Color)>();
            foreach (var seg in ItemNameFormatter.FormatFullItemName(item))
            {
                foreach (var w in (seg.Text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    words.Add((w, seg.Color));
            }
            return words;
        }

        /// <summary>
        /// Per-character colors for one wrapped name line: each word takes the next matching formatter word's color
        /// (<paramref name="fallback"/> when the formatter spelled it differently, and for "...").
        /// </summary>
        private static List<Color> LineCharColors(string line, List<(string Word, Color Color)> words, ref int cursor, Color fallback)
        {
            var colors = new List<Color>(line.Length);
            int i = 0;
            while (i < line.Length)
            {
                if (line[i] == ' ')
                {
                    colors.Add(fallback);
                    i++;
                    continue;
                }
                int end = line.IndexOf(' ', i);
                if (end < 0) end = line.Length;
                string word = line.Substring(i, end - i);
                string bare = word.EndsWith("...") ? word.Substring(0, word.Length - 3) : word;
                Color wordColor = fallback;
                if (cursor < words.Count)
                {
                    var next = words[cursor];
                    if (string.Equals(next.Word, bare, StringComparison.OrdinalIgnoreCase)
                        || (bare.Length > 0 && bare.Length < word.Length && next.Word.StartsWith(bare, StringComparison.OrdinalIgnoreCase)))
                    {
                        wordColor = next.Color;
                        cursor++;
                    }
                }
                for (int c = 0; c < word.Length; c++)
                    colors.Add(c < bare.Length ? wordColor : fallback);
                i = end;
            }
            return colors;
        }

        /// <summary>Word-wraps an item name to <paramref name="width"/> columns over at most <paramref name="maxLines"/> lines ("..." when cut).</summary>
        private static List<string> WrapName(string? name, int width, int maxLines)
        {
            var lines = new List<string>();
            string rest = (name ?? "").Trim();
            width = Math.Max(4, width);
            while (rest.Length > 0 && lines.Count < maxLines)
            {
                if (rest.Length <= width)
                {
                    lines.Add(rest);
                    rest = "";
                    break;
                }
                if (lines.Count == maxLines - 1)
                {
                    lines.Add(rest.Substring(0, width - 3) + "...");
                    rest = "";
                    break;
                }
                int cut = rest.LastIndexOf(' ', width);
                if (cut <= 0)
                    cut = width;
                lines.Add(rest.Substring(0, cut).TrimEnd());
                rest = rest.Substring(cut).TrimStart();
            }
            return lines;
        }

        /// <summary>Frame of a tile sharing an affix with the hovered item.</summary>
        private static Color SynergyFrameColor => AsciiArtAssets.Colors.Cyan;

        /// <summary>Faint fill behind a synergy tile's icon so the frame reads as a glow.</summary>
        private static Color SynergyGlowColor
        {
            get
            {
                var c = AsciiArtAssets.Colors.Cyan;
                return Color.FromArgb(56, c.R, c.G, c.B);
            }
        }

        /// <summary>Last frame's gear figure (left panel) and bag list areas (grid cells) for drop hit-testing; empty when not drawn.</summary>
        public static (int X, int Y, int Width, int Height) LastPaperDollBounds { get; internal set; }
        public static (int X, int Y, int Width, int Height) LastBagGridBounds { get; private set; }

        /// <summary>Last frame's first grid row below the drawn bag tiles (their number labels included); 0 when not drawn.</summary>
        public static int LastBagGridFreeTopY { get; private set; }

        /// <summary>Last frame's description pane right of the bag grid; item hover tooltips dock here so they never cover tiles.</summary>
        public static (int X, int Y, int Width, int Height) LastDetailPaneBounds { get; private set; }

        /// <summary>First row of the detail pane's text, below the hero item image (0 when nothing drawn). Hover tips dock here so they never cover the image.</summary>
        public static int LastDetailTextTopY { get; private set; }

        public static bool BoundsContain((int X, int Y, int Width, int Height) bounds, int gridX, int gridY) =>
            bounds.Width > 0 && gridX >= bounds.X && gridX < bounds.X + bounds.Width && gridY >= bounds.Y && gridY < bounds.Y + bounds.Height;

        /// <summary>Slot tile height that fits a name row plus four stacked slots in <paramref name="availableRows"/>; 0 when none fits.</summary>
        internal static int PaperDollTileRows(int availableRows)
        {
            for (int rows = GridTileRows; rows >= 3; rows--)
            {
                if (1 + 4 * rows + 3 <= availableRows)
                    return rows;
            }
            return 0;
        }

        /// <summary>
        /// The dragged item's icon centered on the pointer. It may leave the center panel to the left so a bag item can be
        /// carried onto the hero panel (the left panel is drawn before the center, so the ghost paints over it); it stops at
        /// the center panel's right edge because the right panel is drawn afterwards and would cover it.
        /// </summary>
        private void RenderDragGhost(int x, int width, int topY, int bottomY, int tileCols, int tileRows, bool haveArt)
        {
            var item = InventoryDragState.Item;
            if (!InventoryDragState.IsActive || item == null)
                return;

            var (minX, maxX, minY, maxY) = DragGhostBounds(x, width, topY, bottomY, tileCols, tileRows);
            int gx = Math.Clamp(InventoryDragState.PointerX - tileCols / 2, minX, maxX);
            int gy = Math.Clamp(InventoryDragState.PointerY - tileRows / 2, minY, maxY);
            // Overlay pass: body text (the bag's item names) draws after normal boxes and images, so the ghost must not.
            canvas.AddOverlayBox(gx, gy, tileCols, tileRows, AsciiArtAssets.Colors.Gold, AsciiArtAssets.Colors.Black, borderThicknessPixels: 2);
            if (haveArt && ItemArtAtlas.TryGetIcon(item, out var bitmap, out var sourceRect))
                canvas.AddImage(gx, gy, tileCols, tileRows, bitmap, sourceRect, paddingPixels: 3, followsAsciiStyle: true, isOverlay: true);
            else
                canvas.AddOverlayText(gx + 1, gy + tileRows / 2, TruncateTo(item.Name, tileCols - 2), AsciiArtAssets.Colors.Gold);
        }

        /// <summary>
        /// Top-left clamp range for the drag ghost: from the left panel's inner edge to the center panel's right edge,
        /// and over the full height of both panels.
        /// </summary>
        internal static (int MinX, int MaxX, int MinY, int MaxY) DragGhostBounds(int centerX, int centerWidth, int topY, int bottomY, int tileCols, int tileRows)
        {
            int minX = Math.Min(centerX + 1, LayoutConstants.LEFT_PANEL_X + 1);
            int maxX = Math.Max(minX, centerX + centerWidth - 1 - tileCols);
            int minY = Math.Min(topY, LayoutConstants.LEFT_PANEL_Y);
            int panelBottom = Math.Max(bottomY, LayoutConstants.LEFT_PANEL_Y + LayoutConstants.SCREEN_HEIGHT);
            int maxY = Math.Max(minY, panelBottom - tileRows);
            return (minX, maxX, minY, maxY);
        }
    }
}
