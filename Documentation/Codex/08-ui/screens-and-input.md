[Codex](../README.md) › [UI](README.md) › Screens and input

# Screens and input

Each `GameState` has one screen and one input handler. A screen is drawn by a render method on `CanvasUICoordinator`;
input arrives as a short string token from a key or a click, and `GameInputRouter` hands it to the handler for the
current state. The Settings window, music, and the global hotkeys sit beside that loop.

**Zoom out:** [UI](README.md) · **Zoom in:** [SETTINGS_SYSTEM_ARCHITECTURE.md](../../SETTINGS_SYSTEM_ARCHITECTURE.md), [SETTINGS_UI_GUIDE.md](../../SETTINGS_UI_GUIDE.md) · **Related:** [state-machine.md](../01-game-flow/state-machine.md), [dungeon-run.md](../01-game-flow/dungeon-run.md), [rendering-and-layout.md](rendering-and-layout.md), [labs.md](../10-tools/labs.md)

## Design intent

- Keyboard and mouse are equal. Every clickable element carries the same token its key would send
  (`ClickableElement.Value`), so a click and a key run one code path.
- The player decides between fights, not during them: after dungeon select nothing changes in a fight, and the only
  in-run choice is to leave at the halfway prompt (2026-11-29; see [dungeon-run.md](../01-game-flow/dungeon-run.md)).
  In combat the keys only scroll the log, change speed and switch views.
- A transition is one protocol. Menu screens change through the same steps in the same order
  (`ScreenTransitionProtocol`), so no screen inherits the previous screen's clickables, enemy context or log.
- Developer screens exist only in a dev build (`DevBuild`, D1.5): Testing, DeveloperMenu, BattleStatistics,
  VariableEditor, TuningParameters, the five action editor states and the Action Lab.
- Help is always one key away: H toggles the hotkey overlay (`HotkeyHelpCatalog`), and screens draw a "Press H for Help" footer
  hint (`HelpFooterHintRenderer`).

## How it works

**States.** `GameState` (`Code/Game/GameState.cs`) has 30 values: MainMenu, WeaponSelection, TrainingGroundOffer,
PreWeaponPathIntro, CharacterCreation, GameLoop, RegionTravel, Inventory, SkillTree, CharacterInfo, Settings, Testing,
DeveloperMenu, BattleStatistics, VariableEditor, TuningParameters, ActionEditor, CreateAction, EditAction, ViewAction,
DeleteActionConfirmation, DungeonSelection, CharacterSelection, LoadCharacterSelection, Stable, Dungeon, Combat,
ActionInteractionLab, DungeonCompletion, Death. The flow between them is [state-machine.md](../01-game-flow/state-machine.md).

**Showing a screen.** `GameScreenCoordinator.ShowX` (ShowInventory, ShowSkillTree, ShowDungeonSelection,
ShowDeathScreen, ...) calls `ScreenTransitionProtocol.TransitionToMenuScreen`, which:

1. transitions the state first (so reactive systems see the new state),
2. damps mouse-wind distortion for about 1.5 s,
3. suppresses the display-buffer render and clears the buffer unless the context keeps it,
4. clears clickable elements and loading status,
5. clears enemy / dungeon / room context when asked,
6. sets the character,
7. clears the canvas, then calls the render callback (`ui.RenderInventory(...)`) with `clearCanvas: false`,
8. forces a refresh.

`CanvasUICoordinator.ScreenRendering.cs` exposes one `RenderX` per screen; `CanvasRenderer` dispatches to the screen
renderer (`Renderers/Menu/*`, `InventoryRenderer`, `Inventory/*`, `DungeonRenderer.*`, `SkillTreeRenderer`,
`RegionTravelRenderer`, `DeathScreenRenderer`, `DungeonCompletionRenderer`, ...).

**Keyboard.** `MainWindow.OnKeyDown` checks, in order:

```mermaid
flowchart TD
    K["Key down"] --> T{"Tutorial coach<br/>popup up?"}
    T -->|"yes"| TC["Next / skip"]
    T -->|"no"| G{"Global hotkey?<br/>H, PgUp/PgDn, F10, F7, F9,<br/>F5, F6, F3, F8, Ctrl zoom"}
    G -->|"yes"| GH["DeveloperModeState / layout toggle"]
    G -->|"no"| TI{"Title screen?"}
    TI -->|"yes"| TE["Enter / Space only"]
    TI -->|"no"| ESC{"Esc?"}
    ESC -->|"yes"| EK["EscapeKeyHandler<br/>(back one screen, or the run's Esc menu)"]
    ESC -->|"no"| CONV["KeyInputConverter<br/>key → token"]
    CONV --> HI["GameCoordinator.HandleInput"]
    HI --> EM{"Esc menu open?"}
    EM -->|"yes"| EMH["CombatEscapeMenu takes it"]
    EM -->|"no"| R["GameInputRouter<br/>switch on GameState"]
    R --> H["handler.HandleMenuInput(token)"]
```

Tokens from `KeyInputConverter`: digits `"0"`–`"9"`, `"enter"`, `"space"`, `"up"` / `"down"` (Shift or Ctrl makes them
`"pageup"` / `"pagedown"`), `"left"` / `"right"`, `"backspace"`, `"delete"`, numpad `"+" "-" "*" "/"`, and lowercase
letters for screens that use them (Skill Tree L / T, WASD). Ctrl / Cmd chords are kept for zoom and copy.

`GameInputRouter` (`Code/Game/Input/GameInputRouter.cs`) sends the token to one of 23 handlers
(`GameInputHandlers`). In Dungeon and Combat it only scrolls the log, unless `DungeonExitChoiceHandler` is waiting for
the leave / continue choice. The hub's Esc menu takes every input on the Skill Tree and Dungeon Selection screens too.

**Mouse.** `MouseInteractionHandler` converts the pointer to grid cells, then: the run's Esc menu, the tutorial coach,
the combat board's middle (swaps combo cards and log), the narrative prose tip, then the `ClickableElement` under the
pointer. Its `Value` goes to `HandleInput`, except prefixed values handled in place (`lab_` controls, left-panel
`thresh:` / `gear:` / `set:` / `classtag:` expanders). Hover updates tooltip state (strip panel, left panel, roster
cards, combat-log prose); Alt held expands item and action tooltips. The wheel scrolls the hero panel or the combat log.

**Hotkeys** (`Help/HotkeyHelpCatalog.cs`, shown with H):

| Key | Does |
|---|---|
| Esc | back / cancel; in a run, opens the Esc menu (Resume, Settings, Main Menu, Quit) |
| Page Up / Page Down | combat speed ladder 0 (pause), 0.25, 0.5, **1**, 2, 3, 4, 5, 10, 20, no delay (Skill Tree and Lab use them to scroll) |
| F7 | cycle combat view: board → combat log → narrative log |
| F9 | combat board on / off (default on) |
| F10 | dev mode: skip combat, room and travel delays |
| F5 | narrative video overlay; on the title / main menu, replay the intro |
| F6 | glyph distortion (mouse wind, click burst) |
| F3, Ctrl+/-, Ctrl+0, Ctrl+Shift+0 | font preset, center zoom, reset zoom, save zoom as default |
| F8 | ASCII art style; on the main menu, open the Action Lab |
| F1, numpad + - * /, M | inventory: detail view, sort, hide unmet, auto-equip, slot filter, material filter |
| Ctrl+C, right-click log | copy the log as text; save a combat scene JSON to `GameData/CombatLogs/` |
| Tab | Stable: next fighter waiting on you |

**Settings.** `SettingsMenuHandler` opens `SettingsWindow` (an Avalonia window; `MainWindow` can also show the same
`SettingsPanel` as an overlay). `SettingsPanelCatalog.AllPanels` lists 20 panels in groups: Player (Gameplay, Travel,
Audio, Text & Animation, Appearance, OpenAI), Developer (Cheats, Game Variables, Actions, Status Effects, Enemies, Items,
Item Affixes, Material Builds, Patches, Flavor Text, Spreadsheet Import), Balance (Combat Tuning, Classes, Item
Generation), Testing, About. Developer, Balance and Testing show only in a dev build. Each panel has an
`ISettingsPanelHandler` (`WireUp`, `LoadSettings`, `SaveSettings`) or a tab manager; `SettingsSaveOrchestrator` saves in
a fixed order and `SettingsApplyService` applies the result to the running game.

**Music.** `MusicController` listens to `GameStateManager.StateChanged` and crossfades to the cue mapped for the new
state (`stateMusicMap` in the audio patch, `GameData/Patches/Audio/default.json`); `AudioCueDispatcher` plays SFX from
`CombatEventBus` events and action outcomes. Headless runs use `NullAudioEngine`. Volumes and crossfade live in
`GeneralSettings.json` → `audioPreferences`.

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/GameScreenCoordinator.cs` | one `ShowX` per screen; all transitions go through the protocol |
| `Code/UI/Avalonia/Transitions/ScreenTransitionProtocol.cs`, `ScreenTransitionContext.cs` | the transition steps |
| `Code/UI/Avalonia/CanvasUICoordinator.ScreenRendering.cs` | `RenderMainMenu`, `RenderInventory`, `RenderDungeonSelection`, ... |
| `Code/UI/Avalonia/MainWindow.axaml.cs` | key routing, global hotkeys, pointer events, settings overlay |
| `Code/UI/Avalonia/Utils/KeyInputConverter.cs`, `Handlers/MainWindowInputHandler.cs` | key → token; text entry for the action editor |
| `Code/UI/Avalonia/Handlers/MouseInteractionHandler.cs` | clicks, hover, wheel, strip drag-reorder |
| `Code/UI/CanvasUITypes.cs` (`ClickableElement`) | a clickable cell rect with its token, tooltip key and hover flag |
| `Code/Game/Game.cs` (`GameCoordinator.HandleInput`, `HandleEscapeKey`) | input entry point |
| `Code/Game/Input/GameInputRouter.cs`, `EscapeKeyHandler.cs` | per-state routing, Esc behaviour |
| `Code/Game/*Handler.cs`, `Code/Game/Handlers/`, `Code/Game/Stable/StableHandler.cs` | per-screen input handlers |
| `Code/UI/Avalonia/Feedback/CombatEscapeMenu.cs`, `TutorialCoachPopup.cs` | modal overlays painted last |
| `Code/UI/Avalonia/Managers/Settings/` | `SettingsPanelCatalog`, `PanelHandlerRegistry`, handlers, save / apply |
| `Code/Game/Menu/` | `MenuInputRouter`, `MenuInputValidator`, validation rules, `IMenuHandler` (see Loose ends) |
| `Code/Audio/` | `AudioBootstrap`, `MusicController`, `AudioCueDispatcher`, `SoundFlowAudioEngine`, `NullAudioEngine` |

**Extension points.**

- To add a screen: add a `GameState`, a handler with `HandleMenuInput(string)`, a case in `GameInputRouter.RouteInput`
  and a property in `GameInputHandlers`, a `RenderX` on `CanvasUICoordinator`, and a `ShowX` on
  `GameScreenCoordinator` that uses the protocol. Add its Esc behaviour to `EscapeKeyHandler`.
- To add a clickable: register a `ClickableElement` whose `Value` is the token the handler already accepts.
- To add a hotkey: handle it in `MainWindow.OnKeyDown` before the converter, and add a row to `HotkeyHelpCatalog`.
- To add a settings panel: one `SettingsPanelDescriptor` in `SettingsPanelCatalog.AllPanels` (see SETTINGS_UI_GUIDE.md).

## Data and knobs

| Source | Key | Default / note |
|---|---|---|
| `GameData/Patches/Audio/<patch>.json` | `cueMap`, `stateMusicMap` | active audio patch from `PatchProfile.json` |
| `GameData/GeneralSettings.json` | `gameSettings.combatSpeed`, `audioPreferences.*`, `uiFontPreferences.*` | player-local |
| `DeveloperModeState` | combat speed step | index 3 = 1×; not persisted |
| Environment | `DF_DEV_BUILD` = `1` / `0` | forces dev / player build |

## Connections

- State flow and handlers' game logic: [state-machine.md](../01-game-flow/state-machine.md),
  [dungeon-run.md](../01-game-flow/dungeon-run.md), [progression-and-saves.md](../01-game-flow/progression-and-saves.md).
- Inventory and the hub tabs: [equipment-and-inventory.md](../06-items/equipment-and-inventory.md); the Skill Tree
  screen: [skill-trees.md](../05-heroes/skill-trees.md).
- Settings panels write config and patches: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md);
  Spreadsheet Import is [content-pipeline.md](../09-data-and-config/content-pipeline.md).
- MCP drives the same `HandleInput` path: [mcp-server.md](../10-tools/mcp-server.md).

## Loose ends

- The menu framework in `Code/Game/Menu/` is built at startup (`MenuInputFrameworkInitializer`, called from
  `HandlerInitializationService`) and stored on `GameCoordinator`, but nothing routes through it: no class implements
  `IMenuHandler`, `MenuInputRouter.RegisterHandler` is never called, and the validator's rules
  (`WeaponSelectionValidationRules(4)`, `DungeonSelectionValidationRules(4)`, ...) never run. Live routing is the
  `switch` in `GameInputRouter`. CLAUDE.md describes the framework as the router.
- `StartNewGameCommand` is the only `IMenuCommand`; `MenuInputResult` is produced only by the unused router.
- SETTINGS_SYSTEM_ARCHITECTURE.md lists 18 sidebar entries and an Enemy Tuning panel; the catalog now has 20 (OpenAI,
  Cheats and Material Builds added; Enemy Tuning folded into Combat Tuning).
- The GameInputRouter comment "Debug: Log input and state" sits above a switch with several empty `else {}` branches.
