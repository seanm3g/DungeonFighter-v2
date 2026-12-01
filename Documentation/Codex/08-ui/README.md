[Codex](../README.md) › UI

# UI

Everything the player sees and touches. The game draws as a terminal: monospaced glyphs on a fixed grid of character
cells, colored per character, with persistent side panels around a center column. Each game state has one screen and
one input handler; keys and clicks become the same short input tokens. Combat replays each resolved swing in beats
(log setup line, a math HUD, log punchline) so the player can follow it. The UI owns no game rules: it reads state and
sends input tokens. Without a window (sims, the MCP server, background Stable fighters) the same output goes to a text
capture and nothing waits on pacing.

## Map

```mermaid
flowchart LR
    KEYS["Keys / mouse"] -->|"input token"| ROUTE["Input routing<br/>by game state"]
    ROUTE --> STATE["Game state"]
    STATE -->|"state change"| SCREEN["Screen render"]
    COMBAT["Combat"] -->|"swing result, log lines"| DISPLAY["Combat display<br/>strip, HUD, log"]
    TEXT["Color + text rules"] --> SCREEN
    TEXT --> DISPLAY
    SCREEN --> GRID["Character grid<br/>left / center / right"]
    DISPLAY --> GRID
    SETTINGS["Player settings<br/>speed, fonts, toggles"] --> DISPLAY
```

## Pages

| Page | Covers |
|---|---|
| [screens-and-input.md](screens-and-input.md) | the grid and its regions, every screen and what it shows, input tokens and routing, keyboard and mouse, hotkeys and developer toggles, the Settings window, music by state, headless output |
| [color-and-text.md](color-and-text.md) | the color model (codes, palette, templates, keyword groups, rarity and status colors), markup, wrapping, spacing, message delays and text reveal |
| [combat-display.md](combat-display.md) | action strip and card tooltips, combat board and timeline, the 8-column sequence HUD, mechanical and narrative combat log, health bars, status lines, hover details, pacing values |

## Key design decisions

- **One character grid.** The design size is 210 × 52 cells; the window resizes the grid, not the design. Zoom scales
  only the center column's glyphs; side panels keep their cell widths.
- **Persistent chrome.** The hero panel (left), center column and right panel stay on screen; a screen change repaints
  the center.
- **Input is a token.** A key and a click on the same button send the same token (`"1"`, `"enter"`, `"hub:skilltree"`).
- **The player decides between fights.** After dungeon select nothing changes in a fight; the only in-run choice is
  leave or continue at the halfway prompt (2026-11-29). In combat the keys scroll, change speed and switch views.
- **The combat board is the default combat view;** F7 cycles board → combat log → narrative log; the narrative log is
  off by default and not saved.
- **One swing, three beats:** log setup → HUD playback → log punchline; HP bars hold until the DAMAGE / HEAL beat.
- **Rule text has one formatter,** so template tokens never reach a card ([card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)).
- **Dev build gate** (core design pass D1.5): developer screens and the Developer / Balance / Testing settings exist only
  in a developer build.

## Data sets owned

| Data set | Holds |
|---|---|
| ColorConfiguration (+ ColorCodes, ColorTemplates, KeywordColorGroups, ColorPalette) | codes, palette, templates, keyword groups, dungeon theme colors, named patterns |
| UIConfiguration | display toggles, blank-line rules, log side padding, brightness mask, narrative video, room backdrops, text animation presets, wind-sway effect |
| TextDelayConfig | message-type delays, combat delays, chunked reveal, narrative reveal rhythm |
| TitleAnimationConfig | title animation frames and palette timing |
| Art and audio | status icons, room backdrops, item art atlases, narrative video, music and SFX; audio cue maps in the audio patch |
