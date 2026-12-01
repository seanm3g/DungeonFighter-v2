[Codex](../README.md) › [UI](README.md) › Rendering and layout

# Rendering and layout

The game draws on one Avalonia control, `GameCanvasControl`, as a grid of character cells: text, boxes, bars and images
placed at grid coordinates and painted each frame. Screens never build Avalonia controls of their own (the Settings
window and the Action Lab side windows are the exceptions); they fill the grid through `CanvasUICoordinator`, which is
also the game's `IUIManager`. Without a window, the same calls go to a capture or the console.

**Zoom out:** [UI](README.md) · **Zoom in:** [ARCHITECTURE.md](../../ARCHITECTURE.md) (GameCanvasControl, effects) · **Related:** [screens-and-input.md](screens-and-input.md), [combat-display.md](combat-display.md), [state-machine.md](../01-game-flow/state-machine.md), [mcp-server.md](../10-tools/mcp-server.md)

## Design intent

- The look is a terminal: monospaced glyphs on a fixed cell grid, colored per character. Layout math is in cells, never
  pixels, so a renderer cannot drift off the grid.
- The window resizes the grid, not the design. The design grid is 210 × 52 cells (`CanvasGridSizer.DesignGridWidth` /
  `DesignGridHeight`); the font scale fills the window height and the column count follows the width (minimum 75).
- The side panels keep their design widths when zoomed. Ctrl+/- scales only the center column's glyphs
  (`CenterColumnTextZoom`), per font preset, saved in `GeneralSettings.json` → `uiFontPreferences`.
- The hero is always visible. The left panel (hero), center column and right panel are persistent chrome; a screen
  change repaints the center (`PersistentLayoutManager`).
- Output is an interface. Game code writes through the static `UIManager`; whichever `IUIManager` is installed (canvas,
  MCP capture, Stable fighter capture, or none = console) receives it.

## How it works

**Startup.** `Program.Main` (`Code/Game/Program.cs`) handles every headless mode first (MCP, DUNGEONSIM, RULELINT,
PULL_SHEETS, ...). With no mode argument it takes a single-instance mutex and starts Avalonia: `App` preloads the title
screen, builds `MainWindow`, starts the localhost combat-scene feed (port 7877), and wires window close to a full
process exit (`ApplicationShutdownHelper`, so SoundFlow threads cannot keep `DF.exe` locked). `MainWindow` runs
`GameInitializationHandler`, which builds the `GameCoordinator`, the `CanvasUICoordinator` and the input handlers, then
plays the title animation (`TitleScreenController`, `TitleAnimationConfig.json`).

```mermaid
flowchart LR
    W["UIManager.WriteLine<br/>(any game code)"] --> UI{"IUIManager<br/>installed?"}
    UI -->|"canvas"| MWC["MessageWritingCoordinator"]
    UI -->|"MCP / Stable"| CAP["OutputCapture<br/>(scoped)"]
    UI -->|"none"| CON["Console<br/>(ColoredConsoleWriter)"]
    MWC --> CPD["CenterPanelDisplayManager<br/>DisplayBuffer"]
    CPD --> RC["RenderCoordinator<br/>debounce by DisplayMode"]
    RC --> DR["DisplayRenderer<br/>wrap, align, color"]
    SCR["Screen render<br/>(menus, inventory, board)"] --> EM
    DR --> EM["CanvasElementManager<br/>text, boxes, bars, images"]
    EM --> PAINT["GameCanvasControl.Render"]
```

**The grid.** `CanvasElementManager` holds retained lists of `CanvasText`, `CanvasBox`, `CanvasProgressBar`,
`CanvasSegmentedBar`, `CanvasImage` and lines (`Canvas/CanvasElements.cs`). Renderers add and clear elements by area;
`GameCanvasControl.Render` paints them at the grid's content origin. Hit-testing converts pointer pixels back to cells
(`ScreenToGrid`).

**Panels** (`Layout/LayoutConstants.cs`, at the design size):

| Region | Cells | Notes |
|---|---|---|
| Left panel (hero) | x 1, width 40 (floor 16) | `CharacterPanelRenderer`; scrolls with the wheel when it overflows |
| Center column | from x 42, width = visible width − left − right − 3 | menus, combat log, board |
| Action-info strip | top 11 rows of the center (floor 5), 5 fixed slots | moves to the bottom while the combat board owns the center |
| Sequence HUD band | 2 rows + 1 gap row under the strip | reserved only in a dungeon run and the Action Lab (`CombatSequenceHudState.IsBandReserved`) |
| Right panel | width 30 (floor 14), at the right edge | `RightPanelRenderer`: location / enemy, or inventory actions |

When the window is too narrow, the side panels shrink in proportion and always leave one center column
(`LayoutConstants.RecalculateChrome`).

**Display buffer and timing.** Center text is a scrolling buffer of `ColoredText` lines (`Display/DisplayBuffer.cs`).
Each write schedules a render through `DisplayTiming`, debounced by the current `DisplayMode`:

| Mode | Debounce | Auto-scroll | Clears on state change |
|---|---|---|---|
| `StandardDisplayMode` (exploration) | 8 ms | yes | yes |
| `CombatDisplayMode` | 50 ms | yes | no |
| `MenuDisplayMode` | 0 ms | no | yes |

Menu screens suppress the buffer render while they draw (`ScreenTransitionProtocol`, see
[screens-and-input.md](screens-and-input.md#how-it-works)).

**Animation timers** on `GameCanvasControl`: damage-delta bars (16 ms), mouse-wind settle, menu scene backdrop, and the
per-frame painters (combo tension glow, turn banner, vignette). Effects in `Avalonia/Effects/`:

| Effect | Toggle | Config |
|---|---|---|
| Mouse wind + click burst glyph distortion (`WindSwayField`, `TextClickBurstField`) | F6 (default on) | `dungeonSelectionAnimation.windSway` |
| Narrative video under the log (`NarrativeVideoOverlayControl`) | F5 (default off) | `narrativeVideoOverlay`; `GameData/Video/videoplayback.mp4` |
| Word emphasis pulse + explosion GIF (`TextEmphasisPulseField`, `TextEmphasisExplosionPlayer`) | F6 | `dungeonSelectionAnimation.windSway.emphasisPulse`; `GameData/Video/explosion.gif` |
| Room backdrops, item art (`RoomBackdropArt`, `ItemArtAtlas`) | F8 = ASCII style (not on the main menu) | `roomBackdrop`; `GameData/RoomArt/`, `GameData/ItemArt/` |
| Crit-line undulation and brightness mask (`CritLineAnimationManager`) | — | `undulationTimerMs`, `brightnessMask` |

**Fonts.** `GameFonts` presets: VT323, Noplato Mono, Pixelzone, Bytesized, Courier New (F3 cycles). Ctrl+0 resets the
preset's zoom, Ctrl+Shift+0 saves the current zoom as its default.

**Headless.** `UIManager.SetCustomUIManager` installs the canvas. `UIManager.BeginScopedUIManager` installs a capture
for one async flow (MCP `OutputCapture`, each Stable fighter). With nothing installed, `UIOutputManager` writes to the
console (`ColoredConsoleWriter` renders markup as ANSI) and `BlockRendererFactory` picks `ConsoleRenderer`. Tool runs
call `SimulationPacing.EnableFastMode`, which zeroes delays and sets `CombatManager.DisableCombatUIOutput`;
`CombatUiMuteScope` mutes combat UI per async flow (lab encounters, the smart bot, BUILDLAB).

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/Program.cs` | entry point; headless modes; GUI mutex; `BuildAvaloniaApp` |
| `Code/UI/Avalonia/App.axaml.cs`, `MainWindow.axaml.cs` | app lifetime, window, key and pointer events, title buttons |
| `Code/UI/Avalonia/Handlers/GameInitializationHandler.cs` | builds game + UI, title flow, `TryReplayTitleScreen` |
| `Code/UI/Avalonia/GameCanvasControl.cs` | the grid control: element lists, paint, timers, hit-testing |
| `Code/UI/Avalonia/CanvasUICoordinator*.cs` | `IUIManager` implementation and facade over renderers, text, layout, animation, context (partials: `IUIManager`, `DisplayBuffer`, `ScreenRendering`, `Context`) |
| `Code/UI/Avalonia/Builders/CanvasUICoordinatorBuilder.cs` | wires the coordinator's managers |
| `Code/UI/Avalonia/Layout/LayoutConstants.cs`, `CanvasGridSizer.cs`, `CenterColumnTextZoom.cs` | panel geometry, grid size, center zoom |
| `Code/UI/Avalonia/PersistentLayoutManager.cs` | paints chrome + a center-content callback (`RenderLayout`) |
| `Code/UI/Avalonia/Layout/CharacterPanelRenderer.cs`, `RightPanelRenderer.cs` | left and right panels |
| `Code/UI/Avalonia/Display/` | `DisplayBuffer`, `CenterPanelDisplayManager`, `DisplayRenderer`, `DisplayMode`, `Mode/DisplayModeManager`, `Render/RenderCoordinator`, scroll |
| `Code/UI/Avalonia/Renderers/CanvasRenderer*.cs` | per-screen dispatch to `MenuRenderer`, `InventoryRenderer`, `DungeonRenderer`, ... |
| `Code/UI/IUIManager.cs`, `UIManager.cs`, `UIOutputManager.cs` | output interface, static facade, console fallback |
| `Code/MCP/OutputCapture.cs` | headless `IUIManager` for MCP and the Stable |
| `Code/Game/SimulationPacing.cs`, `Code/Combat/CombatUiMuteScope.cs` | delay skipping and combat-UI muting for tools |

**Extension points.**

- To add a panel region: add its geometry to `LayoutConstants` (and a `Contains...` hit test), then paint it from the
  screen's renderer inside `PersistentLayoutManager.RenderLayout`'s center callback.
- To add a visual effect: add a field under `Avalonia/Effects/`, a config block in `UIConfiguration.json`, and a
  `DeveloperModeState` toggle if it needs a hotkey.
- To add a headless output target: implement `IUIManager` and install it with `UIManager.BeginScopedUIManager`.

## Data and knobs

| Source | Key | Default / note |
|---|---|---|
| `GameData/UIConfiguration.json` | `combatLogSidePaddingPercent`, `undulationTimerMs`, `brightnessMask`, `narrativeVideoOverlay`, `roomBackdrop`, `textAnimationPresets`, `dungeonSelectionAnimation` | loaded by `UIConfiguration.LoadFromFile` |
| `GameData/GeneralSettings.json` | `uiFontPreferences.activePreset`, `zoomByPreset`, `defaultZoomByPreset` | per-player, gitignored |
| `GameData/TitleAnimationConfig.json` | `FramesPerSecond`, fade / pop / settle frames, palette shift timing | `TitleScreenController` |
| Environment | `DF_FRAME_TIMING=1` | logs frame timing (`FrameTimingLog`) |
| Environment | `DF_COMBAT_SCENE_FEED=0`, `DF_COMBAT_SCENE_FEED_PORT` | localhost scene feed, default port 7877 |

## Connections

- Reads game state from [state-machine.md](../01-game-flow/state-machine.md) (`GameStateManager.StateChanged` drives
  screen and HUD resets).
- Combat text arrives from the combat engine; its wording is [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md),
  its display is [combat-display.md](combat-display.md).
- Colors and wrapping: [color-and-text.md](color-and-text.md).
- Headless runs: [simulation-and-bots.md](../10-tools/simulation-and-bots.md) and [mcp-server.md](../10-tools/mcp-server.md);
  the Action Lab's windows: [labs.md](../10-tools/labs.md).

## Loose ends

- `CanvasLayoutManager` (`Managers/CanvasLayoutManager.cs`) still declares fixed `SCREEN_WIDTH = 210`,
  `SCREEN_HEIGHT = 52` and margin constants beside the dynamic `LayoutConstants`; it is a helper class of static
  position math, not the layout owner the CLAUDE.md summary suggests.
- `DisplayModeManager.SetMode` notes that timing must be recreated by the caller; only `CanvasRenderer.CombatAndDungeon`
  switches to `CombatDisplayMode`, and `MenuDisplayMode` is used only by a test.
- `LayoutConstants.UpdateUiZoom` ignores its argument (kept for call sites).
- Empty folders under `Code/UI/` (`Avalonia/GameFlow`, `Avalonia/Input`, `Avalonia/Screens`, `Avalonia/Rendering`,
  `Avalonia/Shared`, `Avalonia/Elements`, `Avalonia/GameState`, `Core`, `Integration`, `Layout`, `Menus`, `Text`,
  `ColorSystem/Legacy`, `Avalonia.Tests/Managers`) suggest moves that never landed.
