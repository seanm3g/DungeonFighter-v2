using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using RPGGame.UI;
using RPGGame.UI.Avalonia.Help;
using RPGGame.UI.Avalonia.Managers;

namespace RPGGame.UI.Avalonia.Renderers
{
    /// <summary>
    /// Skill-tree screen as a tree of unlockable boxes grown bottom-up: the Core trunk rises from tier 0 at the bottom,
    /// forks into one column per branch, and the branch tips gather into the Confluence box at the top. Each tier is
    /// one band of rows, labeled down the left edge. A hybrid rail column sits on the right when the character has one.
    /// Each skill is a pixel box (name, then status and rank pips) colored by its state, and the connector out of a
    /// box lights up once that box is learned. Scrolls by row (wheel, drag, PgUp/PgDn) and opens at the roots.
    /// The details panel sits on the right when wide, below when narrow.
    /// </summary>
    public partial class SkillTreeRenderer
    {
        /// <summary>Text rows inside a skill box.</summary>
        public const int NodeHeight = 2;
        /// <summary>A box plus the connector row under it.</summary>
        public const int SlotStride = NodeHeight + 1;
        public const int ScrollStep = SlotStride;

        private const int HeaderRows = 3;          // title, depth/status line, blank
        private const int FooterRows = 3;          // legend, keys, back
        private const int BottomDetailRows = 9;    // details block when the panel can't sit on the right
        private const int PanelPad = 2;            // columns between the panel edge and the first box
        private const int TierGutter = 5;          // tier labels ("T12") left of the first column
        private const int LaneGap = 3;             // columns between branch columns (room for a connector)
        private const int RailGap = 5;             // columns before the rail column (divider runs down the middle)
        private const int MinBoxWidth = 14;
        private const int MaxBoxWidth = 24;
        private const int MinRightDetailWidth = 30;
        private const int MaxRightDetailWidth = 42;
        private const int MinTreeWidthForRightDetail = 64;
        private const int BigButtonHeight = 4;           // rows in the details panel's learn button
        private const int BigButtonMinPanelHeight = 16;  // shorter panels fall back to a one-row action line

        private const string LearnedGlyph = "◆";

        private static readonly Color Backdrop = Color.FromRgb(12, 12, 16);
        private static readonly Color PanelBorder = Color.FromRgb(58, 58, 68);
        private static readonly Color DetailFill = Color.FromRgb(14, 14, 19);
        private static readonly Color Dim = Color.FromRgb(78, 78, 88);
        private static readonly Color TitleColor = Color.FromRgb(170, 170, 182);
        private static readonly Color LitWire = Color.FromRgb(96, 176, 104);
        private static readonly Color DimWire = Color.FromRgb(62, 62, 74);
        private static readonly Color RailDivider = Color.FromRgb(84, 52, 92);
        private static readonly Color PipFull = Color.FromRgb(96, 196, 112);
        private static readonly Color PipEmpty = Color.FromRgb(46, 46, 56);
        private static readonly Color RowDivider = Color.FromRgb(150, 40, 40);

        /// <summary>Border, fill, name and status colors for one box state.</summary>
        private readonly record struct BoxLook(Color Border, Color Fill, Color Name, Color Status, int Thickness);

        private static readonly BoxLook LearnedLook = new(Color.FromRgb(70, 170, 95), Color.FromRgb(18, 38, 24), AsciiArtAssets.Colors.White, Color.FromRgb(110, 200, 120), 1);
        private static readonly BoxLook AvailableLook = new(Color.FromRgb(80, 190, 220), Color.FromRgb(16, 34, 42), AsciiArtAssets.Colors.White, AsciiArtAssets.Colors.Cyan, 2);
        private static readonly BoxLook NeedSpLook = new(Color.FromRgb(190, 160, 60), Color.FromRgb(36, 32, 16), Color.FromRgb(220, 220, 220), AsciiArtAssets.Colors.Yellow, 1);
        private static readonly BoxLook LockedLook = new(Color.FromRgb(84, 84, 98), Color.FromRgb(22, 22, 28), Color.FromRgb(150, 150, 160), Color.FromRgb(110, 110, 120), 1);
        private static readonly BoxLook ClosedLook = new(Color.FromRgb(50, 50, 60), Color.FromRgb(17, 17, 21), Color.FromRgb(92, 92, 102), Color.FromRgb(128, 112, 64), 1);
        private static readonly BoxLook LearnButtonLook = new(AsciiArtAssets.Colors.Gold, Color.FromRgb(58, 46, 12), AsciiArtAssets.Colors.Yellow, Color.FromRgb(220, 200, 140), 3);
        private static readonly BoxLook RailBaseLook = new(AsciiArtAssets.Colors.Magenta, Color.FromRgb(30, 18, 34), AsciiArtAssets.Colors.Magenta, Color.FromRgb(170, 130, 180), 1);

        private readonly GameCanvasControl canvas;
        private readonly List<ClickableElement> clickableElements;
        private int cardBleed;
        private double padX, padY;

        public SkillTreeRenderer(GameCanvasControl canvas, List<ClickableElement> clickableElements)
        {
            this.canvas = canvas;
            this.clickableElements = clickableElements;
        }

        public static int LastViewportHeight { get; private set; } = 16;
        public static int LastContentHeight { get; private set; }
        public static int LastAppliedScrollOffset { get; private set; }

        /// <summary>Screen cells of the tree viewport from the last render, for wheel and drag hit-tests.</summary>
        public static (int X, int Y, int Width, int Height) LastTreeBounds { get; private set; }

        public static bool TreeBoundsContain(int gridX, int gridY)
        {
            var b = LastTreeBounds;
            return b.Width > 0 && gridX >= b.X && gridX < b.X + b.Width && gridY >= b.Y && gridY < b.Y + b.Height;
        }

        // ─────────────────────────────────────────────────────────────
        // Render
        // ─────────────────────────────────────────────────────────────

        public int RenderSkillTree(
            int x,
            int y,
            int width,
            int height,
            Character player,
            int selectedIndex,
            int scrollOffset,
            string? statusMessage)
        {
            // Wipe prior center content so scroll/selection redraws never stack text, boxes or wires. Only this area's
            // click targets go: the left (hero) panel registered its section toggles / hover rows before the tree drew.
            clickableElements.RemoveAll(e => e.X >= x && e.X < x + width && e.Y >= y && e.Y < y + height);
            canvas.ClearTextInArea(x, y, width, height);
            canvas.ClearBoxesInArea(x, y, width, height);
            canvas.ClearLinesInArea(x, y, width, height);

            int left = x + 1;
            int contentWidth = Math.Max(40, width - 2);
            int bottomLimit = y + height;

            var model = SkillTreeService.BuildDisplayModel(player.Progression);
            var tree = model.PrimaryTree;
            var primary = model.PrimaryPath;

            if (tree == null || primary == null || model.PrimaryNodes.Count == 0)
            {
                int ey = y + 1;
                canvas.AddText(left, ey, "SKILL TREE", AsciiArtAssets.Colors.Gold);
                ey += 2;
                foreach (var line in TextWrapper.WrapText(
                             "Equip a weapon and earn Skill Points to open your primary path tree.",
                             contentWidth))
                {
                    canvas.AddText(left, ey++, line, AsciiArtAssets.Colors.Gray);
                }
                ey++;
                AddBackOption(left, ey, contentWidth);
                LastViewportHeight = 0;
                LastContentHeight = 0;
                LastAppliedScrollOffset = 0;
                LastTreeBounds = default;
                return ey - y + 1;
            }

            var nodes = model.AllNodes;
            selectedIndex = Math.Clamp(selectedIndex, 0, nodes.Count - 1);
            revealedMaxTier = SkillTreeService.RevealedMaxTier(player.Progression, model.PrimaryNodes);
            var depth = DepthInfo.For(player.Progression, tree, primary.Value);
            var layout = GetLayout(model);

            // ── Header ───────────────────────────────────────────────
            int headerY = y + 1;
            DrawHeader(player, model, left, headerY, contentWidth, depth);

            // ── Geometry ─────────────────────────────────────────────
            int lanes = layout.LaneCount;
            bool showRail = layout.HasRail;
            int rightDetailWidth = Math.Clamp(contentWidth * 3 / 10, MinRightDetailWidth, MaxRightDetailWidth);
            bool detailOnRight = contentWidth - rightDetailWidth - 2 >= MinTreeWidthForRightDetail;
            int treeAreaWidth = detailOnRight ? contentWidth - rightDetailWidth - 2 : contentWidth;

            int fixedCols = 2 * PanelPad + TierGutter + (lanes - 1) * LaneGap + (showRail ? RailGap : 0);
            int boxW = Math.Clamp((treeAreaWidth - fixedCols) / (lanes + (showRail ? 1 : 0)), MinBoxWidth, MaxBoxWidth);
            int lanesWidth = lanes * boxW + (lanes - 1) * LaneGap;
            int panelWidth = 2 * PanelPad + TierGutter + lanesWidth + (showRail ? RailGap + boxW : 0);
            int panelLeft = left;
            int treeLeft = panelLeft + PanelPad + TierGutter;
            int railX = treeLeft + lanesWidth + RailGap;

            int panelTop = headerY + HeaderRows;
            int footerTop = bottomLimit - FooterRows;
            int belowPanelReserve = detailOnRight ? 0 : BottomDetailRows;
            int viewportHeight = Math.Max(NodeHeight, footerTop - belowPanelReserve - panelTop - 2);
            int contentHeight = layout.ContentHeight;
            viewportHeight = Math.Min(viewportHeight, Math.Max(NodeHeight, contentHeight + 1));
            scrollOffset = NormalizeScrollOffset(scrollOffset, contentHeight, viewportHeight);
            LastViewportHeight = viewportHeight;
            LastContentHeight = contentHeight;
            LastAppliedScrollOffset = scrollOffset;

            var view = new Viewport(panelTop + 1, panelTop + 1 + viewportHeight, scrollOffset);
            int panelHeight = viewportHeight + 2;
            canvas.AddBox(panelLeft, panelTop, panelWidth, panelHeight, PanelBorder, Backdrop);
            LastTreeBounds = (panelLeft, panelTop, panelWidth, panelHeight);

            // Cards draw their border a few pixels outside their two text rows; wires meet that border.
            double charW = canvas.GetCharWidth(), charH = canvas.GetCharHeight();
            cardBleed = charH > 0 ? Math.Max(2, (int)Math.Round(charH * 0.2)) : 0;
            var geo = new Geometry(layout, treeLeft, railX, boxW,
                charW > 0 ? cardBleed / charW : 0, charH > 0 ? cardBleed / charH : 0);
            padX = geo.PadX;
            padY = geo.PadY;

            // ── Titles, wires, boxes ─────────────────────────────────
            DrawTierGutter(layout, view, panelLeft + PanelPad, depth);
            DrawSectionTitles(model, layout, geo, view, showRail);
            if (showRail)
                Wire(view, false, RailDivider, 1.0, (railX - RailGap / 2.0, view.Scroll), (railX - RailGap / 2.0, view.Scroll + viewportHeight));
            if (layout.IsGrid)
                DrawRowDividers(layout, view, panelLeft + 1, treeLeft + lanesWidth + PanelPad - 1);
            else
                DrawWires(player, model, layout, geo, view);

            for (int i = 0; i < model.PrimaryCount; i++)
            {
                int sy = view.ToScreen(layout.Top[i]);
                if (sy < view.Top || sy + NodeHeight > view.Bottom)
                    continue; // no partial boxes while scrolling
                DrawNodeBox(player, nodes[i], i, geo.X(i), sy, boxW, i == selectedIndex, depth, isRail: false);
            }
            if (showRail)
                DrawRail(player, model, layout, view, railX, boxW, selectedIndex);

            bool moreAbove = scrollOffset > 0;
            bool moreBelow = scrollOffset + viewportHeight < contentHeight;
            if (moreAbove)
                DrawPanelTag(panelLeft + panelWidth - 10, panelTop, $"{AsciiArtAssets.UIElements.ArrowUp} more");
            if (moreBelow)
                DrawPanelTag(panelLeft + panelWidth - 10, panelTop + panelHeight - 1, $"{AsciiArtAssets.UIElements.ArrowDown} more");
            if (moreAbove || moreBelow)
                MenuMouseScrollHint.DrawRightAligned(canvas, left, contentWidth, footerTop + 2);

            // ── Details ──────────────────────────────────────────────
            if (detailOnRight)
            {
                int detailX = panelLeft + panelWidth + 2;
                int detailW = Math.Min(rightDetailWidth, left + contentWidth - detailX);
                DrawDetailPanel(player, model, depth, selectedIndex, detailX, panelTop, detailW, panelHeight, statusMessage);
            }
            else
            {
                DrawDetailPanel(player, model, depth, selectedIndex, left, panelTop + panelHeight, Math.Min(contentWidth, panelWidth), BottomDetailRows, statusMessage);
            }

            // ── Footer ───────────────────────────────────────────────
            DrawFooter(left, footerTop, contentWidth);
            return height;
        }

        private void AddBackOption(int x, int y, int width)
        {
            var back = new ClickableElement
            {
                X = x,
                Y = y,
                Width = Math.Min(22, width),
                Height = 1,
                Type = ElementType.MenuOption,
                Value = "0",
                DisplayText = MenuOptionFormatter.Format(0, "Back")
            };
            clickableElements.Add(back);
            canvas.AddMenuOption(x, y, 0, "Back", AsciiArtAssets.Colors.White, back.IsHovered);
        }

        private static string Truncate(string text, int max)
        {
            if (string.IsNullOrEmpty(text) || max <= 0) return "";
            return text.Length <= max ? text : text.Substring(0, Math.Max(1, max - 1)) + "…";
        }
    }
}
