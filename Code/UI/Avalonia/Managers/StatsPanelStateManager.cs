using System;
using System.Collections.Generic;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Managers
{
    /// <summary>
    /// THRESHOLDS section display mode on the left/right combat panels.
    /// The colored d20 bar lives under the health bar; this mode only controls ladder numbers vs CHANCES %.
    /// </summary>
    public enum ThresholdsHudMode
    {
        Ladder,
        Chances
    }

    /// <summary>
    /// Manages HUD section collapse state (left HERO/STATS/GEAR and right panel sections),
    /// left-panel vertical scroll when content exceeds the border, and stats area bounds for click/glow.
    /// </summary>
    public class StatsPanelStateManager
    {
        private bool heroCollapsed;
        private bool statsCollapsed;
        private bool gearCollapsed;
        private bool thresholdsCollapsed;
        private ThresholdsHudMode thresholdsHudMode = ThresholdsHudMode.Ladder;
        private DateTimeOffset? thresholdsChancesFlashUntilUtc;
        private int statsAreaX = -1;
        private int statsAreaY = -1;
        private int statsAreaWidth = -1;
        private int statsAreaHeight = -1;
        private int leftPanelScrollOffset;
        private int leftPanelContentHeight;
        
        /// <summary>HERO section body hidden when true.</summary>
        public bool HeroCollapsed
        {
            get => heroCollapsed;
            set => heroCollapsed = value;
        }

        /// <summary>STATS section body hidden when true.</summary>
        public bool StatsCollapsed
        {
            get => statsCollapsed;
            set => statsCollapsed = value;
        }

        /// <summary>GEAR section body hidden when true.</summary>
        public bool GearCollapsed
        {
            get => gearCollapsed;
            set => gearCollapsed = value;
        }

        /// <summary>THRESHOLDS section body (left character panel) hidden when true.</summary>
        public bool ThresholdsCollapsed
        {
            get => thresholdsCollapsed;
            set => thresholdsCollapsed = value;
        }

        /// <summary>Current thresholds section display mode (ladder numbers or CHANCES %).</summary>
        public ThresholdsHudMode ThresholdsHudMode
        {
            get => thresholdsHudMode;
            set
            {
                thresholdsHudMode = value;
                if (thresholdsHudMode != ThresholdsHudMode.Chances)
                    thresholdsChancesFlashUntilUtc = null;
            }
        }

        /// <summary>True when the section shows exclusive d20 outcome chances instead of ladder numbers.</summary>
        public bool ThresholdsShowChances => thresholdsHudMode == ThresholdsHudMode.Chances;

        /// <summary>Rows scrolled off the top of the left character panel body band.</summary>
        public int LeftPanelScrollOffset => leftPanelScrollOffset;

        /// <summary>Last measured left-panel body height in rows (used to clamp scroll).</summary>
        public int LeftPanelContentHeight => leftPanelContentHeight;

        /// <summary>When true, STR/AGI/TECH/INT rows render highest → lowest instead of the fixed default order.</summary>
        public bool SortAttributesByValue { get; private set; }

        public void ToggleAttributeSort() => SortAttributesByValue = !SortAttributesByValue;

        /// <summary>When true, GEAR lists item names instead of the icon figure (outside the inventory hub).</summary>
        public bool ShowGearNames { get; private set; }

        /// <summary>Clicking a GEAR icon or name row flips between the icon figure and the item-name list.</summary>
        public void ToggleGearNames() => ShowGearNames = !ShowGearNames;

        private readonly HashSet<string> expandedSets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Sets rows (material sets) whose details are shown inline under the row instead of in a hover tip.</summary>
        public bool IsSetExpanded(string material) => expandedSets.Contains(material ?? "");

        /// <summary>Clicking a Sets row opens or closes its details under it.</summary>
        public void ToggleSetExpanded(string material)
        {
            material ??= "";
            if (!expandedSets.Remove(material))
                expandedSets.Add(material);
        }

        public void ToggleHeroCollapsed() => heroCollapsed = !heroCollapsed;
        public void ToggleStatsCollapsed() => statsCollapsed = !statsCollapsed;
        public void ToggleGearCollapsed() => gearCollapsed = !gearCollapsed;
        public void ToggleThresholdsCollapsed() => thresholdsCollapsed = !thresholdsCollapsed;

        /// <summary>
        /// Records the full left-panel body height from the latest render and clamps scroll so content stays reachable.
        /// </summary>
        public void UpdateLeftPanelContentHeight(int totalContentHeight)
        {
            leftPanelContentHeight = Math.Max(0, totalContentHeight);
            leftPanelScrollOffset = LeftPanelViewport.ClampScrollOffset(
                leftPanelScrollOffset,
                leftPanelContentHeight,
                LeftPanelViewport.ContentHeight);
        }

        /// <summary>
        /// Scrolls the left panel body. Positive <paramref name="scrollUpLines"/> reveals earlier rows (wheel up).
        /// </summary>
        /// <returns>True when the offset changed.</returns>
        public bool TryScrollLeftPanel(int scrollUpLines)
        {
            if (scrollUpLines == 0)
                return false;
            int before = leftPanelScrollOffset;
            leftPanelScrollOffset = LeftPanelViewport.ClampScrollOffset(
                leftPanelScrollOffset - scrollUpLines,
                leftPanelContentHeight,
                LeftPanelViewport.ContentHeight);
            return leftPanelScrollOffset != before;
        }

        private int statusEffectsScrollOffset;
        private int statusEffectsCount;
        private int statusEffectsVisibleRows;
        private int statusListTopY = -1;
        private int statusListHeight;

        /// <summary>First hero STATUS EFFECTS row shown in the panel's fixed-height list.</summary>
        public int StatusEffectsScrollOffset => statusEffectsScrollOffset;

        /// <summary>
        /// Records the hero STATUS EFFECTS list from the latest render: effect count, rows it shows at once,
        /// and the screen rows (list + scroll hint) that take the mouse wheel. Clamps the list scroll.
        /// </summary>
        public void UpdateStatusEffectsList(int count, int visibleRows, int topY, int height)
        {
            statusEffectsCount = Math.Max(0, count);
            statusEffectsVisibleRows = Math.Max(1, visibleRows);
            statusListTopY = topY;
            statusListHeight = Math.Max(0, height);
            statusEffectsScrollOffset = Math.Clamp(statusEffectsScrollOffset, 0, Math.Max(0, statusEffectsCount - statusEffectsVisibleRows));
        }

        /// <summary>No hero STATUS EFFECTS list on screen: the wheel goes back to the whole panel.</summary>
        public void ClearStatusEffectsList()
        {
            statusListTopY = -1;
            statusListHeight = 0;
        }

        /// <summary>True when screen row <paramref name="y"/> is on a STATUS EFFECTS list that has more effects than it shows.</summary>
        public bool IsOverScrollableStatusEffects(int y) =>
            statusListTopY >= 0
            && statusEffectsCount > statusEffectsVisibleRows
            && y >= statusListTopY && y < statusListTopY + statusListHeight;

        /// <summary>Scrolls the STATUS EFFECTS list. Positive <paramref name="scrollUpLines"/> shows earlier effects (wheel up).</summary>
        /// <returns>True when the offset changed.</returns>
        public bool TryScrollStatusEffects(int scrollUpLines)
        {
            int before = statusEffectsScrollOffset;
            statusEffectsScrollOffset = Math.Clamp(
                statusEffectsScrollOffset - scrollUpLines,
                0,
                Math.Max(0, statusEffectsCount - statusEffectsVisibleRows));
            return statusEffectsScrollOffset != before;
        }

        private int enemyStatusScrollOffset;
        private int enemyStatusCount;
        private int enemyStatusVisibleRows;
        private int enemyStatusListTopY = -1;
        private int enemyStatusListHeight;
        private object? enemyStatusOwner;

        /// <summary>First enemy STATUS EFFECTS row shown in the right panel's list.</summary>
        public int EnemyStatusEffectsScrollOffset => enemyStatusScrollOffset;

        /// <summary>
        /// Records the enemy STATUS EFFECTS list (right panel) from the latest render: effect count, rows shown at once,
        /// and the screen rows (list + scroll hint) that take the mouse wheel. Clamps the list scroll.
        /// </summary>
        public void UpdateEnemyStatusEffectsList(object? enemy, int count, int visibleRows, int topY, int height)
        {
            // A new enemy starts its list at the top.
            if (!ReferenceEquals(enemy, enemyStatusOwner))
            {
                enemyStatusOwner = enemy;
                enemyStatusScrollOffset = 0;
            }
            enemyStatusCount = Math.Max(0, count);
            enemyStatusVisibleRows = Math.Max(1, visibleRows);
            enemyStatusListTopY = topY;
            enemyStatusListHeight = Math.Max(0, height);
            enemyStatusScrollOffset = Math.Clamp(enemyStatusScrollOffset, 0, Math.Max(0, enemyStatusCount - enemyStatusVisibleRows));
        }

        /// <summary>No enemy STATUS EFFECTS list on screen.</summary>
        public void ClearEnemyStatusEffectsList()
        {
            enemyStatusListTopY = -1;
            enemyStatusListHeight = 0;
        }

        /// <summary>True when screen row <paramref name="y"/> is on the enemy STATUS EFFECTS list and it has more effects than it shows.</summary>
        public bool IsOverScrollableEnemyStatusEffects(int y) =>
            enemyStatusListTopY >= 0
            && enemyStatusCount > enemyStatusVisibleRows
            && y >= enemyStatusListTopY && y < enemyStatusListTopY + enemyStatusListHeight;

        /// <summary>Scrolls the enemy STATUS EFFECTS list. Positive <paramref name="scrollUpLines"/> shows earlier effects (wheel up).</summary>
        /// <returns>True when the offset changed.</returns>
        public bool TryScrollEnemyStatusEffects(int scrollUpLines)
        {
            int before = enemyStatusScrollOffset;
            enemyStatusScrollOffset = Math.Clamp(
                enemyStatusScrollOffset - scrollUpLines,
                0,
                Math.Max(0, enemyStatusCount - enemyStatusVisibleRows));
            return enemyStatusScrollOffset != before;
        }

        public void ToggleThresholdsDisplayMode()
        {
            thresholdsHudMode = thresholdsHudMode == ThresholdsHudMode.Ladder
                ? ThresholdsHudMode.Chances
                : ThresholdsHudMode.Ladder;
            if (thresholdsHudMode != ThresholdsHudMode.Chances)
                thresholdsChancesFlashUntilUtc = null;
        }

        /// <summary>Brief highlight after switching the thresholds header into CHANCES (% view).</summary>
        public void BeginThresholdsChancesModeFlash(TimeSpan duration)
        {
            thresholdsChancesFlashUntilUtc = DateTimeOffset.UtcNow.Add(duration);
        }

        /// <summary>True while the post-toggle CHANCES flash should paint (gold tint on chance rows).</summary>
        public bool IsThresholdsChancesFlashActive() =>
            thresholdsChancesFlashUntilUtc.HasValue && DateTimeOffset.UtcNow < thresholdsChancesFlashUntilUtc.Value;

        /// <summary>
        /// Sets the stats area bounds for click detection
        /// </summary>
        public void SetStatsAreaBounds(int x, int y, int width, int height)
        {
            statsAreaX = x;
            statsAreaY = y;
            statsAreaWidth = width;
            statsAreaHeight = height;
        }
        
        /// <summary>
        /// Gets the stats area bounds
        /// </summary>
        public (int x, int y, int width, int height) GetStatsAreaBounds()
        {
            return (statsAreaX, statsAreaY, statsAreaWidth, statsAreaHeight);
        }

        /// <summary>
        /// Resets the stats area bounds (call when stats area is not visible)
        /// </summary>
        public void ResetStatsAreaBounds()
        {
            statsAreaX = -1;
            statsAreaY = -1;
            statsAreaWidth = -1;
            statsAreaHeight = -1;
        }
    }
}
