[Codex](../README.md) › UI

# UI

Everything the player sees and touches: one Avalonia window that paints a character grid, the screens drawn on it, the
keys and clicks that drive the game, the color and text pipeline behind every line, and the combat display (action
strip, combat board, sequence HUD, combat log). The UI reads game state and writes input tokens; it owns no rules. A
headless run swaps the canvas for a capture or the console through one interface (`IUIManager`), so sims, MCP and the
Stable play the same game without a window.

## Map

```mermaid
flowchart LR
    KEYS["Keys / mouse"] --> INPUT["Input<br/>MainWindow, MouseInteractionHandler"]
    INPUT -->|"input token"| GAME["GameCoordinator.HandleInput<br/>GameInputRouter"]
    GAME --> SCREENS["Screens<br/>GameScreenCoordinator"]
    SCREENS --> CANVAS["CanvasUICoordinator<br/>(IUIManager)"]
    COMBAT["Combat engine"] -->|"UIManager.WriteLine<br/>BlockDisplayManager"| CANVAS
    COMBAT -->|"sequence steps"| HUD["Sequence HUD"]
    CANVAS --> BUF["Display buffer<br/>+ renderers"]
    HUD --> GRID["GameCanvasControl<br/>character grid"]
    BUF --> GRID
    COLOR["Color + text<br/>ColoredText, templates"] --> BUF
    CANVAS -.->|"headless"| CAP["OutputCapture / console"]
```

## Pages

| Page | Covers |
|---|---|
| [rendering-and-layout.md](rendering-and-layout.md) | App shell, the character grid, panel layout, the display buffer and render timing, fonts and zoom, visual effects, `IUIManager` and headless mode |
| [screens-and-input.md](screens-and-input.md) | Game states and their screens, screen transitions, keyboard and mouse routing, hotkeys, the menu framework, the Settings window, music by state |
| [color-and-text.md](color-and-text.md) | `ColoredText`, markup, color codes / palette / templates / keyword groups, segment rendering, wrapping, spacing, delays and text reveal |
| [combat-display.md](combat-display.md) | Action strip and its tooltips, combat board and timeline, sequence HUD, mechanical and narrative combat log, health bars, status HUD, hover details |

## Key design decisions

- **One character grid.** Every screen is text and boxes on a grid sized for a 210 × 52 design (`LayoutConstants`);
  the grid fills the window, and Ctrl+/- zooms only the center column's glyphs (`CenterColumnTextZoom`).
- **Persistent chrome.** The hero panel (left), the center column and the right panel stay on screen; only the center
  content changes between screens (`PersistentLayoutManager`).
- **Input is a string.** A key press and a click on a button both become the same token (`"1"`, `"enter"`,
  `"hub:skilltree"`) and go through `GameCoordinator.HandleInput`; the router picks the handler by `GameState`.
- **Combat board is the default combat view** (F9 toggles it; F7 cycles board → combat log → narrative log). The
  narrative log is off by default and not persisted (`DeveloperModeState`).
- **Swing order on screen:** log setup line → sequence HUD playback → log punchline; HP bars hold the pre-swing value
  until the DAMAGE / HEAL beat (`HealthBarDisplayHold`).
- **Rule text goes through one pipeline** (`RuleText`, Rebuild 0.4 / D6.5), so template tokens never reach a card or
  tooltip. The card text style is owned by [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- **Dev build gate** (core design pass D1.5): developer screens, the action editor states, the Action Lab and the
  Developer / Balance / Testing settings panels exist only in a dev build (`DevBuild`, Debug builds; `DF_DEV_BUILD`
  overrides).

## Code roots

| Path | Holds |
|---|---|
| `Code/UI/Avalonia/` | App, `MainWindow`, `GameCanvasControl`, `CanvasUICoordinator` (partial classes), layout, renderers, display buffer, effects, feedback, settings panels |
| `Code/UI/ColorSystem/` | `ColoredText`, `ColoredTextBuilder`, parser, palette, templates, keyword coloring, renderers |
| `Code/UI/` (root) | `IUIManager`, static `UIManager`, strip / tooltip builders, hover state, `BlockDisplayManager`, spacing and delay managers |
| `Code/UI/BlockDisplay/`, `Code/UI/Spacing/`, `Code/UI/Chunking/`, `Code/UI/TextAnimation/`, `Code/UI/TitleScreen/` | combat-log blocks, spacing rules, chunked reveal, text animation presets, title animation |
| `Code/Combat/Sequence/` | the sequence HUD (builder, presenter, renderer, narrative flavor) |
| `Code/Game/Input/`, `Code/Game/Menu/`, `Code/Game/GameScreenCoordinator.cs` | input routing, the menu framework, screen transitions |
| `Code/Audio/` | SoundFlow engine, cue dispatcher, music by state |

About 516 C# files live under `Code/UI/`. Several folders there are empty shells (`Avalonia/GameFlow`, `Avalonia/Input`,
`Avalonia/Screens`, `Avalonia/Rendering`, `Core`, `Layout`, `Menus`, `Text`, `Integration`, `ColorSystem/Legacy`, ...).

## Data roots

| File | Holds |
|---|---|
| `GameData/ColorConfiguration.json` | unified color data (codes, palette, templates, keyword groups, dungeon themes, patterns); read first |
| `GameData/ColorCodes.json`, `ColorTemplates.json`, `KeywordColorGroups.json`, `ColorPalette.json` | per-part color files (fallback, and what Settings → Appearance writes) |
| `GameData/UIConfiguration.json` | display toggles, blank-line rules, side padding, brightness mask, narrative video, room backdrop, text animation presets |
| `GameData/TextDelayConfig.json` | message-type delays, combat delays, chunked reveal, narrative reveal rhythm |
| `GameData/TitleAnimationConfig.json` | title animation frames and palette timing |
| `GameData/GeneralSettings.json` | player prefs: font preset and per-font zoom, combat speed, audio volumes (gitignored) |
| `GameData/StatusArt/`, `RoomArt/`, `ItemArt/`, `Video/`, `Audio/` | icons, room backdrops, item atlas, narrative video and explosion GIF, music and SFX |

## Deep docs (L3)

- [FORMATTING_SYSTEM_GUIDE.md](../../FORMATTING_SYSTEM_GUIDE.md): where each kind of combat text is formatted.
- [COMBAT_LOG_SPACING_STANDARD.md](../../COMBAT_LOG_SPACING_STANDARD.md): horizontal and vertical spacing rules.
- [SETTINGS_SYSTEM_ARCHITECTURE.md](../../SETTINGS_SYSTEM_ARCHITECTURE.md), [SETTINGS_UI_GUIDE.md](../../SETTINGS_UI_GUIDE.md): the Settings window.
- [ARCHITECTURE.md](../../ARCHITECTURE.md): dense file-by-file notes, including the sequence HUD and F7 narrative log.
