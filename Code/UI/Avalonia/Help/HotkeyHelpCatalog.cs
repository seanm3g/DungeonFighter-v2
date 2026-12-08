using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Help
{
    /// <summary>
    /// Single source of truth for play-time hotkeys shown in the H help overlay
    /// and related tests. Keeps footer hint copy and the overlay list in sync.
    /// </summary>
    public static class HotkeyHelpCatalog
    {
        public const string FooterHint = "Press H for Help";

        /// <summary>
        /// Character row of the outer bottom pad (one row below painted panel borders).
        /// </summary>
        public static int FooterHintRow => LayoutConstants.LEFT_PANEL_HEIGHT;

        /// <summary>
        /// Start column for the footer hint, right-aligned to the layout content edge
        /// (flush with the right panel; leaves the outer right pad empty).
        /// </summary>
        public static int ResolveFooterHintStartColumn() =>
            ResolveFooterHintStartColumn(
                LayoutConstants.RIGHT_PANEL_X + LayoutConstants.RIGHT_PANEL_WIDTH,
                FooterHint.Length);

        /// <summary>
        /// Pure layout helper for tests: right-align <paramref name="hintLength"/> chars
        /// so the last character sits just before <paramref name="layoutRightEdge"/>.
        /// </summary>
        public static int ResolveFooterHintStartColumn(int layoutRightEdge, int hintLength) =>
            Math.Max(0, layoutRightEdge - Math.Max(0, hintLength));

        public readonly record struct HotkeyEntry(string Keys, string Description, string Section, bool DevOnly = false, bool PlayerOnly = false);

        /// <summary>The hotkeys this build offers: dev-only entries (Action Lab, zero-delay mode, scene export) show only
        /// in a dev build (<see cref="DevBuild"/>).</summary>
        public static IReadOnlyList<HotkeyEntry> Entries =>
            AllEntries.Where(e => DevBuild.IsEnabled ? !e.PlayerOnly : !e.DevOnly).ToArray();

        private static readonly HotkeyEntry[] AllEntries =
        {
            new("H", "Toggle this help overlay", "General"),
            new("Esc", "Back / cancel / close menus", "General"),
            new("1-9 / 0", "Choose numbered menu options", "General"),
            new("Enter / Space", "Confirm selection", "General"),
            new("Arrow keys", "Navigate menus and scroll lists", "General"),
            new("Shift/Ctrl + Up/Down", "Page-scroll lists and the combat log", "General"),
            new("C", "Main menu / game menu: switch characters", "General"),
            new("Hold Alt", "Expand item and action hover tooltips with full detail", "General"),
            new("Mouse wheel (over left panel)", "Scroll the hero panel when it overflows", "General"),
            new("F3", "Cycle game font: VT323 → Noplato Mono → Pixelzone → Bytesized → Courier New", "General"),
            new("Ctrl+/- / Cmd+/-", "Size the UI up/down (scales content; saved per font)", "General"),
            new("Ctrl+0 / Cmd+0", "Reset UI size to this font's default", "General"),
            new("Ctrl+Shift+0 / Cmd+Shift+0", "Save current UI size as this font's default", "General"),
            new("F6", "Toggle glyph distortion: mouse wind + click burst (default on)", "General"),
            new("F4", "Toggle card art on action cards (saved; also Settings → Gameplay)", "General"),
            new("F8", "Toggle ASCII style for room backdrops and item art (outside main menu)", "General"),

            new("Page Up / Page Down", "Combat speed ladder (pause → 0.25x → 0.5x → 1x → 2x → 3x → 4x → 5x → 10x → 20x → no delay)", "Combat"),
            new("F7", "Cycle combat mode: board (default) → combat log → narrative log", "Combat"),
            new("F9", "Toggle combat board: enemy strip top, combo flow center, your strip bottom (default on)", "Combat"),
            new("F5", "Toggle narrative video feed overlay (default off); on title/main menu replays the intro", "Combat"),
            new("F10", "Toggle dev mode: skip combat, room, and travel delays (default off)", "Combat", DevOnly: true),
            new("Ctrl+C / Cmd+C", "Copy the full combat/dungeon text log as plain text", "Combat"),
            new("Right-click combat log", "Save combat scene JSON (GameData/CombatLogs) and copy it; live feed at http://127.0.0.1:7877/", "Combat", DevOnly: true),
            new("Right-click combat log", "Copy the combat log as plain text", "Combat", PlayerOnly: true),
            new("Mouse wheel (over combat log)", "Scroll the combat log", "Combat"),

            new("F1", "Inventory: toggle detail view (list left, description right)", "Inventory"),
            new("Numpad +", "Inventory: cycle bag sort (order / rarity / slot)", "Inventory"),
            new("Numpad -", "Inventory: toggle hide unmet requirements", "Inventory"),
            new("Numpad *", "Inventory: auto-equip empty gear slots from bag", "Inventory"),
            new("Numpad /", "Inventory: cycle equipment slot filter", "Inventory"),
            new("M", "Inventory: cycle material filter", "Inventory"),

            new("Arrow keys / click", "Skill Tree: select a node", "Skill Tree"),
            new("L / Enter", "Skill Tree: learn the selected node", "Skill Tree"),
            new("T / Tab", "Skill Tree: switch to another weapon path's tree", "Skill Tree"),
            new("Page Up / Page Down", "Skill Tree: scroll the tree", "Skill Tree"),

            new("Tab", "Stable: jump to the next fighter waiting on you", "Stable"),

            new("F8", "Main menu: open Action Lab (+ Settings layout)", "Tools", DevOnly: true),
        };

        /// <summary>Plain multiline help body for the overlay (and canvas fallback).</summary>
        public static string FormatHelpBody()
        {
            var sb = new StringBuilder();
            string? lastSection = null;
            foreach (var entry in Entries)
            {
                if (!string.Equals(lastSection, entry.Section, StringComparison.Ordinal))
                {
                    if (lastSection != null)
                        sb.AppendLine();
                    sb.AppendLine(entry.Section.ToUpperInvariant());
                    lastSection = entry.Section;
                }

                sb.AppendLine($"  {entry.Keys,-28} {entry.Description}");
            }

            return sb.ToString().TrimEnd();
        }

        public static bool MentionsKey(string keyFragment) =>
            Entries.Any(e => e.Keys.Contains(keyFragment, StringComparison.OrdinalIgnoreCase));
    }
}
