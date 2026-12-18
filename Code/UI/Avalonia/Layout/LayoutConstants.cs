using System;

namespace RPGGame.UI.Avalonia.Layout
{
    /// <summary>
    /// Layout constants for persistent panels.
    /// Left / right / action-info chrome stay at design character sizes (window-fit 100%).
    /// Ctrl+/- zooms center-column glyphs only via <see cref="CenterColumnTextZoom"/>.
    /// <see cref="UpdateGridDimensions"/> / <see cref="UpdateEffectiveVisibleWidth"/> track window size
    /// so columns resize correctly.
    /// </summary>
    public static class LayoutConstants
    {
        // Base dimensions used for proportional calculations (original design size)
        private const int BASE_SCREEN_WIDTH = 210;
        private const int BASE_SCREEN_HEIGHT = 52;
        
        // Base panel dimensions (from original design at 100% UI zoom)
        private const int BASE_LEFT_PANEL_WIDTH = 40; // Widened from 32 for item images / gear figure room
        private const int BASE_CENTER_PANEL_X = 31;
        private const int BASE_CENTER_PANEL_WIDTH = 136;
        private const int BASE_RIGHT_PANEL_X = 168;
        private const int BASE_RIGHT_PANEL_WIDTH = 30;
        private const int BASE_PANEL_Y = 0; // Panels start at the top of the frame (row 0)
        private const int BASE_PANEL_HEIGHT = 52; // Full grid height (rows 0-51)
        private const int BASE_TITLE_Y = 0;
        private const int BASE_ACTION_INFO_STRIP_HEIGHT = 14; // room for the card's header, art, title, text and stat boxes

        /// <summary>Floor for left chrome columns when zoomed in hard.</summary>
        public const int MinLeftPanelWidth = 16;

        /// <summary>Floor for right chrome columns when zoomed in hard.</summary>
        public const int MinRightPanelWidth = 14;

        /// <summary>Floor for the top action-info strip rows when zoomed in hard.</summary>
        public const int MinActionInfoStripHeight = 5;
        
        // Current grid dimensions (defaults to base, can be updated)
        private static int _gridWidth = BASE_SCREEN_WIDTH;
        private static int _gridHeight = BASE_SCREEN_HEIGHT;
        
        // Effective visible width - calculated dynamically from actual canvas bounds
        // This accounts for the difference between grid width and actual visible area
        private static int _effectiveVisibleWidth = BASE_SCREEN_WIDTH;

        private static int _leftPanelWidth = BASE_LEFT_PANEL_WIDTH;
        private static int _rightPanelWidth = BASE_RIGHT_PANEL_WIDTH;
        private static int _actionInfoStripHeight = BASE_ACTION_INFO_STRIP_HEIGHT;
        
        /// <summary>
        /// Updates the grid dimensions for dynamic scaling
        /// Call this when the canvas size changes
        /// </summary>
        public static void UpdateGridDimensions(int gridWidth, int gridHeight)
        {
            _gridWidth = gridWidth;
            _gridHeight = gridHeight;
            RecalculateChrome();
        }

        /// <summary>
        /// Retained for call-site compatibility. UI zoom no longer changes chrome column counts;
        /// center-column glyph zoom is handled by <see cref="CenterColumnTextZoom"/>.
        /// </summary>
        public static void UpdateUiZoom(double uiZoom)
        {
            _ = uiZoom;
            RecalculateChrome();
        }
        
        /// <summary>
        /// Updates the effective visible width based on actual canvas pixel width and character width
        /// Call this when the canvas bounds change to calculate how many characters actually fit
        /// </summary>
        /// <param name="canvasPixelWidth">The actual pixel width of the canvas</param>
        /// <param name="charWidth">The pixel width of a single character</param>
        public static void UpdateEffectiveVisibleWidth(double canvasPixelWidth, double charWidth)
        {
            if (charWidth > 0)
            {
                // Floor with epsilon so float noise just under gridWidth*charWidth does not drop a column.
                int calculatedVisibleWidth = (int)System.Math.Floor(canvasPixelWidth / charWidth + 1e-6);
                // Leave OuterPaddingRight columns outside the right panel border.
                int maxLayoutWidth = CanvasGridSizer.LayoutColumnCount(_gridWidth);
                _effectiveVisibleWidth = System.Math.Clamp(calculatedVisibleWidth, 1, maxLayoutWidth);
                RecalculateChrome();
            }
        }

        /// <summary>
        /// Keeps left/right/top chrome at design character sizes, clamping only when the window
        /// is too narrow/short. Ctrl+/- does not change these footprints.
        /// </summary>
        private static void RecalculateChrome()
        {
            int left = BASE_LEFT_PANEL_WIDTH;
            int right = BASE_RIGHT_PANEL_WIDTH;
            int strip = BASE_ACTION_INFO_STRIP_HEIGHT;

            // Gaps: left inset/gap/gap between columns accounted for by CENTER_PANEL_WIDTH's -3.
            // Always leave at least one center column.
            int maxSideChrome = Math.Max(2, _effectiveVisibleWidth - 3 - 1);
            if (left + right > maxSideChrome)
            {
                double share = (double)maxSideChrome / (left + right);
                left = Math.Max(1, (int)Math.Floor(left * share));
                right = Math.Max(1, maxSideChrome - left);
            }

            // Leave room for combat sequence band + at least one center log row.
            int maxStrip = Math.Max(
                MinActionInfoStripHeight,
                _gridHeight + 1 - (COMBAT_SEQUENCE_HUD_HEIGHT + COMBAT_SEQUENCE_LOG_GAP) - 1);
            strip = Math.Min(strip, maxStrip);

            _leftPanelWidth = left;
            _rightPanelWidth = right;
            _actionInfoStripHeight = strip;
        }
        
        /// <summary>
        /// Calculates a proportional value based on base dimension
        /// </summary>
        private static int ScaleWidth(int baseValue) => (int)((double)baseValue / BASE_SCREEN_WIDTH * _gridWidth);
        private static int ScaleHeight(int baseValue) => (int)((double)baseValue / BASE_SCREEN_HEIGHT * _gridHeight);
        
        // Screen dimensions (now dynamic)
        public static int SCREEN_WIDTH => _gridWidth;
        public static int SCREEN_HEIGHT => _gridHeight;
        public static int SCREEN_CENTER => _gridWidth / 2;
        
        // Left panel (Character Info) - design pixel width preserved across UI zoom
        public static int LEFT_PANEL_X => 1;
        public static int LEFT_PANEL_Y => 0; // Always start at row 0 (top of grid)
        public static int LEFT_PANEL_WIDTH => _leftPanelWidth;
        public static int LEFT_PANEL_HEIGHT => _gridHeight + 1; // One character taller (rows 0 to _gridHeight)
        
        // Effective visible width - dynamically calculated from actual canvas bounds
        // This ensures panels fit within the actual visible area, not just the grid width
        private static int EffectiveVisibleWidth => _effectiveVisibleWidth;
        
        // Center column: action-info strip at top, combat log (framed center panel) below. Positioned right after left panel with 1 char gap.
        public static int CENTER_PANEL_X => LEFT_PANEL_X + LEFT_PANEL_WIDTH + 1; // +1 to match original gap
        // Calculate width using effective visible width to ensure right panel stays within visible area
        // Total effective width = LEFT_PANEL_WIDTH + gap(1) + CENTER_PANEL_WIDTH + gap(1) + RIGHT_PANEL_WIDTH
        // Clamp: before first Arrange or very narrow windows, raw width can go negative and breaks strip hit-tests / clears.
        public static int CENTER_PANEL_WIDTH => Math.Max(1, EffectiveVisibleWidth - LEFT_PANEL_WIDTH - RIGHT_PANEL_WIDTH - 3); // Accounts for gaps between panels
        public static int ACTION_INFO_STRIP_HEIGHT => _actionInfoStripHeight;
        /// <summary>First row of the action-info strip (top of center column, aligned with side panels).</summary>
        /// <remarks>Board combat (<see cref="CombatBoardLayout"/>) moves the hero strip to the bottom of the column.</remarks>
        public static int ACTION_INFO_Y => CombatBoardLayout.OwnsCenterColumn || ActionStripAtBottom ? Math.Max(0, _gridHeight + 1 - ACTION_INFO_STRIP_HEIGHT) : 0;

        /// <summary>
        /// Inventory hub: the hero's action strip sits along the bottom of the center column (item frame above it).
        /// Set on each layout pass from the game state (<see cref="RPGGame.UI.Avalonia.PersistentLayoutManager"/>).
        /// </summary>
        public static bool ActionStripAtBottom { get; set; }

        /// <summary>
        /// Combat log frame. In Combat this sits below the two-row sequence HUD panel and a one-row gap;
        /// otherwise it sits directly under the action-info strip.
        /// </summary>
        public static int CENTER_PANEL_Y => CombatBoardLayout.OwnsCenterColumn || ActionStripAtBottom ? 0 : ACTION_INFO_STRIP_HEIGHT + CombatSequenceBandHeight;
        /// <summary>Height of the framed combat-log panel; leaves room for the action-info strip (and sequence HUD in Combat).</summary>
        public static int CENTER_PANEL_HEIGHT => _gridHeight + 1 - ACTION_INFO_STRIP_HEIGHT - CombatSequenceBandHeight;

        /// <summary>Two content rows in the combat sequence HUD panel (titles over results).</summary>
        public const int COMBAT_SEQUENCE_HUD_HEIGHT = 2;
        /// <summary>Empty rows between the sequence HUD panel and the combat-log frame.</summary>
        public const int COMBAT_SEQUENCE_LOG_GAP = 1;

        /// <summary>Top row of the sequence HUD panel (flush under the action-info strip) when the combat band is reserved.</summary>
        public static int CombatSequencePanelY => ACTION_INFO_STRIP_HEIGHT;

        /// <summary>Framed sequence HUD height in Combat; zero outside Combat so the log uses the full center column.</summary>
        public static int CombatSequencePanelHeight =>
            RPGGame.Combat.Sequence.CombatSequenceHudState.IsBandReserved && !CombatBoardLayout.OwnsCenterColumn
                ? COMBAT_SEQUENCE_HUD_HEIGHT
                : 0;

        /// <summary>Sequence HUD panel plus the gap above the combat log (zero outside Combat).</summary>
        public static int CombatSequenceBandHeight =>
            RPGGame.Combat.Sequence.CombatSequenceHudState.IsBandReserved && !CombatBoardLayout.OwnsCenterColumn
                ? COMBAT_SEQUENCE_HUD_HEIGHT + COMBAT_SEQUENCE_LOG_GAP
                : 0;

        /// <summary>First content row of the sequence HUD (same as the panel top; the box is a pixel frame around these two lines).</summary>
        public static int CombatSequenceHudY => CombatSequencePanelY;

        /// <summary>First inner column of combat-log text (inside the log frame, or the board's interlude box).</summary>
        public static int CombatLogContentX => CombatBoardLayout.IsInterlude ? CombatBoardLayout.InterludeBoxRect().X + 1 : CENTER_PANEL_X + 1;

        /// <summary>Inner width of combat-log text (framed log panel, or the board's interlude box, minus its borders).</summary>
        public static int CombatLogContentWidth => CombatBoardLayout.IsInterlude ? Math.Max(1, CombatBoardLayout.InterludeBoxRect().W - 2) : CENTER_PANEL_WIDTH - 2;

        /// <summary>First inner row of combat-log text (inside the log frame, below the sequence HUD panel in combat).</summary>
        public static int CombatLogContentY => CombatBoardLayout.IsInterlude ? CombatBoardLayout.InterludeBoxRect().Y + 1 : CENTER_PANEL_Y + 1;

        /// <summary>Inner height of combat-log text (framed log panel minus its border rows).</summary>
        public static int CombatLogContentHeight => CombatBoardLayout.IsInterlude ? Math.Max(1, CombatBoardLayout.InterludeBoxRect().H - 2) : Math.Max(1, CENTER_PANEL_HEIGHT - 2);

        /// <summary>
        /// Monospace width used for wrapped / center-aligned combat log text inside the framed center panel.
        /// Matches <see cref="RPGGame.UI.Avalonia.Display.DisplayRenderer"/> (<c>innerRectWidth - 2</c> where inner width is <see cref="CENTER_PANEL_WIDTH"/> - 2).
        /// </summary>
        public static int CenterPanelTextColumnWidth => Math.Max(1, CENTER_PANEL_WIDTH - 4);

        // Action info strip - center column band for combo action cards and modifiers during combat (and related UI)
        public static int ACTION_INFO_X => CENTER_PANEL_X;
        public static int ACTION_INFO_WIDTH => CENTER_PANEL_WIDTH;
        public static int ACTION_INFO_HEIGHT => ACTION_INFO_STRIP_HEIGHT;
        /// <summary>Horizontal gap in character columns between per-action panels in the action-info strip.</summary>
        public const int ACTION_INFO_PANEL_GAP = 1;
        /// <summary>
        /// Inset from the strip’s left and right edges for card panels (character columns), and row count left empty below the cards before the center frame.
        /// Matches the horizontal padding implied by <see cref="ACTION_INFO_CONTENT_X"/> / <see cref="ACTION_INFO_CONTENT_WIDTH"/> (1 column each side when this is 1).
        /// </summary>
        public const int ACTION_INFO_PANEL_EDGE_MARGIN = 1;
        /// <summary>Extra rows between the action-info strip top and the per-action card borders. Use 0 to align card tops with <see cref="ACTION_INFO_Y"/> and the side panels.</summary>
        public const int ACTION_INFO_PANEL_TOP_GAP = 0;
        /// <summary>Minimum number of action strip panels shown when a character is present (empty slots render as placeholders).</summary>
        public const int ACTION_INFO_STRIP_FIXED_SLOT_COUNT = 5;
        /// <summary>Content area for action info (inside border).</summary>
        public static int ACTION_INFO_CONTENT_X => ACTION_INFO_X + 1;
        public static int ACTION_INFO_CONTENT_Y => ACTION_INFO_Y + 1;
        public static int ACTION_INFO_CONTENT_WIDTH => ACTION_INFO_WIDTH - 2;
        public static int ACTION_INFO_CONTENT_HEIGHT => ACTION_INFO_HEIGHT - 2;
        
        // Right panel (Dungeon/Enemy Info) - design pixel width preserved across UI zoom
        public static int RIGHT_PANEL_X => EffectiveVisibleWidth - RIGHT_PANEL_WIDTH; // Positioned at effective visible right edge
        public static int RIGHT_PANEL_Y => 0; // Always start at row 0 (top of grid)
        public static int RIGHT_PANEL_WIDTH => _rightPanelWidth;
        public static int RIGHT_PANEL_HEIGHT => _gridHeight + 1; // One character taller (rows 0 to _gridHeight)
        
        // Top bar for title
        public static int TITLE_Y => ScaleHeight(BASE_TITLE_Y);

        /// <summary>
        /// True when <paramref name="gridX"/>, <paramref name="gridY"/> lies inside the two-row combat sequence HUD
        /// panel (reserved during Combat). Wheel scrolling should ignore this band.
        /// </summary>
        public static bool ContainsCombatSequenceHud(int gridX, int gridY)
        {
            if (!RPGGame.Combat.Sequence.CombatSequenceHudState.IsBandReserved || CombatBoardLayout.OwnsCenterColumn)
                return false;
            int x = CENTER_PANEL_X;
            int y = CombatSequencePanelY;
            int w = CENTER_PANEL_WIDTH;
            int h = CombatSequencePanelHeight;
            return gridX >= x && gridX < x + w && gridY >= y && gridY < y + h;
        }

        /// <summary>
        /// Scrollable combat log: framed log panel (the sequence HUD is a sibling panel above it).
        /// </summary>
        public static bool ContainsCombatLogScrollRegion(int gridX, int gridY) =>
            ContainsCenterPanelContent(gridX, gridY) && !ContainsCombatSequenceHud(gridX, gridY);

        /// <summary>
        /// True when <paramref name="gridX"/>, <paramref name="gridY"/> lies inside the framed combat-log
        /// center panel (below the action-info strip and sequence HUD panel, cyan border). Used to drop peripheral hover chrome.
        /// </summary>
        public static bool ContainsCenterPanelContent(int gridX, int gridY)
        {
            int x = CENTER_PANEL_X;
            int y = CENTER_PANEL_Y;
            int w = CENTER_PANEL_WIDTH;
            int h = CENTER_PANEL_HEIGHT;
            return gridX >= x && gridX < x + w && gridY >= y && gridY < y + h;
        }

        /// <summary>True when the grid cell lies inside the right (enemy) panel, including border rows.</summary>
        public static bool ContainsRightPanel(int gridX, int gridY) =>
            gridX >= RIGHT_PANEL_X && gridX < RIGHT_PANEL_X + RIGHT_PANEL_WIDTH
            && gridY >= RIGHT_PANEL_Y && gridY < RIGHT_PANEL_Y + RIGHT_PANEL_HEIGHT;

        /// <summary>
        /// True when the grid cell lies inside the left character panel (blue border), including border rows.
        /// Mouse wheel over this region scrolls the left-panel body when content overflows.
        /// </summary>
        public static bool ContainsLeftPanel(int gridX, int gridY)
        {
            int x = LEFT_PANEL_X;
            int y = LEFT_PANEL_Y;
            int w = LEFT_PANEL_WIDTH;
            int h = LEFT_PANEL_HEIGHT;
            return gridX >= x && gridX < x + w && gridY >= y && gridY < y + h;
        }

        /// <summary>
        /// Full center column including the action-info strip band (e.g. Skill Tree chrome).
        /// </summary>
        public static bool ContainsCenterColumnFull(int gridX, int gridY)
        {
            int x = CENTER_PANEL_X;
            int y = CENTER_COLUMN_FULL_Y;
            int w = CENTER_PANEL_WIDTH;
            int h = CENTER_COLUMN_FULL_HEIGHT;
            return gridX >= x && gridX < x + w && gridY >= y && gridY < y + h;
        }

        /// <summary>
        /// Same region as <see cref="ContainsCenterPanelContent"/> using pointer coordinates in GameCanvas pixel space.
        /// Used when grid rounding misaligns with the logical layout (e.g. letterboxing / hit surface routing).
        /// </summary>
        public static bool ContainsCenterPanelPixelHit(double localX, double localY, double charWidth, double charHeight)
        {
            if (charWidth <= 0 || charHeight <= 0)
                return false;
            double left = CENTER_PANEL_X * charWidth;
            double top = CENTER_PANEL_Y * charHeight;
            double right = left + CENTER_PANEL_WIDTH * charWidth;
            double bottom = top + CENTER_PANEL_HEIGHT * charHeight;
            return localX >= left && localX < right && localY >= top && localY < bottom;
        }

        /// <summary>
        /// Full usable content area when the three-panel chrome (left / center frame / right) is hidden.
        /// Spans full grid height including the row band normally reserved for the action-info strip.
        /// </summary>
        public static (int x, int y, int width, int height) GetChromelessContentRect()
        {
            const int marginX = 1;
            int w = Math.Max(1, EffectiveVisibleWidth - marginX * 2);
            int h = _gridHeight + 1;
            return (marginX, 0, w, h);
        }

        /// <summary>
        /// Content area beside the left (hero) panel when the center frame and right panel are hidden
        /// (e.g. Dungeon Select's region map). Full grid height, out to the right edge.
        /// </summary>
        public static (int x, int y, int width, int height) GetLeftPanelOnlyContentRect()
        {
            int x = LEFT_PANEL_X + LEFT_PANEL_WIDTH + 1;
            int w = Math.Max(1, EffectiveVisibleWidth - x - 1);
            int h = _gridHeight + 1;
            return (x, 0, w, h);
        }

        /// <summary>
        /// Center column including the action-info strip band (for screens that hide the combo strip).
        /// </summary>
        public static int CENTER_COLUMN_FULL_Y => 0;
        public static int CENTER_COLUMN_FULL_HEIGHT => ACTION_INFO_STRIP_HEIGHT + CombatSequenceBandHeight + CENTER_PANEL_HEIGHT;

        /// <summary>
        /// Inset content rect for the full center column (strip + framed combat-log region).
        /// </summary>
        public static (int x, int y, int width, int height) GetCenterColumnFullContentRect()
        {
            int x = CENTER_PANEL_X + 1;
            int y = CENTER_COLUMN_FULL_Y + 1;
            int w = Math.Max(1, CENTER_PANEL_WIDTH - 2);
            int h = Math.Max(1, CENTER_COLUMN_FULL_HEIGHT - 2);
            return (x, y, w, h);
        }
    }
}

