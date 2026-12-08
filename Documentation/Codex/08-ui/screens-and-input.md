[Codex](../README.md) › [UI](README.md) › Screens and input

# Screens and input

The game shows one screen per game state on a grid of character cells, with the hero always visible in a left panel.
Input arrives as short tokens from keys or clicks and goes to the handler for the current state. This page specifies
the grid and its regions, every screen and what it shows, how input is routed, the hotkeys and developer toggles, the
Settings window, music, and what happens without a window.

**Zoom out:** [UI](README.md) · **Related:** [state-machine.md](../01-game-flow/state-machine.md), [dungeon-run.md](../01-game-flow/dungeon-run.md), [combat-display.md](combat-display.md), [equipment-and-inventory.md](../06-items/equipment-and-inventory.md), [mcp-server.md](../10-tools/mcp-server.md)

## Design intent

- The look is a terminal: monospaced glyphs on fixed cells, colored per character. All layout is in cells.
- The hero is always on screen. Side panels are persistent; screens change the center column.
- Keyboard and mouse are equal: every clickable carries the token its key would send, so both run one path.
- After dungeon select nothing changes inside a fight; the only in-run choice is leave or continue at the halfway prompt
  (2026-11-29). In combat the keys scroll the log, change speed and switch views.
- Every screen change follows the same steps, so no screen inherits the last screen's clickables, enemy, room or log.
- Help is one key away: H toggles a hotkey overlay; screens show a "Press H for Help" footer hint.
- Developer screens exist only in a developer build (D1.5): Testing, Developer menu, Battle statistics, Variable editor,
  Tuning parameters, the five action-editor states, the Action Lab.

## How it works

### The grid

The design grid is **210 × 52 cells** (53 layout rows: rows 0–52), plus one pad column on the right and one pad row at
the bottom. The font scale fills the window height; the column count follows the width (minimum 75 columns). Zoom
(Ctrl+/-) scales only the center column's glyphs, per font, and is saved per font in player settings; the side panels
and the action strip keep their cell sizes. When the window is too narrow the side panels shrink in proportion and
always leave at least one center column.

| Region | Cells (design size) | Shows |
|---|---|---|
| Left panel | x 1, width 40 (floor 16), full height | hero name, level, HP, attributes, defense, d20 threshold bars, statuses, gear, sets and class tags; scrolls with the wheel when it overflows |
| Center column | from x 42, width = visible width − 40 − 30 − 3 | the current screen: menus, inventory, the combat log or the combat board |
| Action strip | top 11 rows of the center (floor 5), at least 5 card slots, more when the strip is longer | the hero's combo cards; moves to the bottom of the center while the combat board owns the center |
| Sequence HUD band | 2 rows + 1 gap row under the strip | the swing math (8 columns); reserved only during a dungeon run and in the Action Lab |
| Combat log | the rest of the center, framed; text column = center width − 4 | the scrolling log |
| Right panel | width 30 (floor 14), at the right edge, full height | location and enemy (name, HP, statuses, thresholds), or inventory actions on the hub |

### Screens

There are 30 game states; each has one screen ([state-machine.md](../01-game-flow/state-machine.md) owns the flow).

| State | Center shows | Input |
|---|---|---|
| MainMenu | title scene, fighter roster cards (hover shows detail), Stable-mode toggle, History / Settings / Quit; History (fallen fighters, newest first, all-time bests on top) replaces the roster in place | 1–9 load roster cards, N new, A all saved fighters, F Stable mode, R history, S settings, Q or 0 quit |
| WeaponSelection | weapon cards, one per class starter | number / click; a pick opens the Inventory |
| TrainingGroundOffer | offer to play the tutorial fight | buttons |
| PreWeaponPathIntro | path intro text | any key or click advances |
| CharacterCreation | the new hero | confirm |
| GameLoop (hub) | hub tabs: inventory, skill tree, dungeon, action sequence, trade-up, settings, main menu, quit | tab tokens `hub:*`, numbers |
| CharacterInfo | the hero's detailed character sheet in the center of the persistent layout | Escape returns to the main menu |
| Inventory | item grid or list, item description, equipment, combo strip editing; F1 detail view | numbers, numpad filters, M material filter, drag on the strip (only outside a dungeon) |
| SkillTree | the class tree, selected node, status line | arrows / click select, L or Enter learn, T or Tab switch path tree, Page Up / Down scroll |
| RegionTravel | travel map, route, travel events | destination choice |
| DungeonSelection | dungeons with level, matchup and theme; custom difficulty, reset level | number, typed level |
| Dungeon / Combat | room header, the run's log or the combat board; halfway leave / continue prompt | scroll, speed, view toggles; the prompt's choices |
| DungeonCompletion | XP, level-ups, loot, items found, optional victory verse; the timed loot popup over it | any key or click hurries the popup; once every item has played, its CONTINUE button (click, 1 or Enter) goes to the hub; scroll |
| Death | death summary | 0 or Enter leaves a tombstone and returns to the main menu (other keys do nothing); scroll |
| CharacterSelection / LoadCharacterSelection | saved heroes | number |
| Stable | several heroes running dungeons in the background, each waiting on a call | Tab = next fighter waiting |
| Settings | opens the Settings window (below) | — |
| Developer states, ActionInteractionLab | tools (developer build only) | — |

### Showing a screen

```mermaid
flowchart LR
    A["Change state first"] --> B["Damp mouse distortion<br/>~1.5 s"]
    B --> C["Stop log rendering;<br/>clear log unless kept"]
    C --> D["Clear clickables,<br/>loading status"]
    D --> E["Clear enemy / dungeon /<br/>room context if asked"]
    E --> F["Set hero"]
    F --> G["Clear grid, draw screen"]
    G --> H["Refresh"]
```

### Input

Keys become tokens: digits `"0"`–`"9"`, `"enter"`, `"space"`, `"up"` / `"down"` (with Shift or Ctrl: `"pageup"` /
`"pagedown"`), `"left"` / `"right"`, `"backspace"`, `"delete"`, numpad `"+" "-" "*" "/"`, and lowercase letters on
screens that use them. Ctrl / Cmd chords are kept for zoom and copy.

```mermaid
flowchart TD
    K["Key"] --> T{"Tutorial coach up?"}
    T -->|"yes"| TC["Enter / Space / Right / N = next;<br/>Esc = skip tutorial"]
    T -->|"no"| G{"Global hotkey?"}
    G -->|"yes"| GH["Toggle / speed / zoom / help"]
    G -->|"no"| TI{"Title screen?"}
    TI -->|"yes"| TE["Enter / Space only"]
    TI -->|"no"| ESC{"Esc?"}
    ESC -->|"yes"| EK["Back one screen;<br/>in a run: Esc menu"]
    ESC -->|"no"| TOK["Token"]
    TOK --> EM{"Esc menu open?"}
    EM -->|"yes"| EMH["Esc menu takes it"]
    EM -->|"no"| R["Handler for the current state"]
```

In Dungeon and Combat, tokens only scroll the log, unless the halfway leave / continue prompt is waiting. On the hub's
skill tree and dungeon selection tabs, the hub's Esc menu takes every token while open. The hub's Esc menu offers
Resume, Settings, Save & Main Menu, Quit Game (a developer build adds an Action Lab snapshot row; the inventory's
snapshot option, key 5, is likewise developer-only, so a player build's inventory keys are 1–4). The run's Esc menu
offers Resume, Settings, Main Menu, Quit; combat keeps running under it.

**Mouse.** A click is converted to a cell, then checked in order: the run's Esc menu, a timed popup (loot reveal,
then damage breakdown; a click only ends its current step, except that a loot reveal that has finished takes only a
click on its CONTINUE button), the tutorial coach box, the combat board's middle (swaps combo cards and log), a narrative prose tip (dismisses it), then the clickable under the
pointer, whose token is sent as input. Left-panel expanders (thresholds, gear, sets, class tags) open in place. Hover
drives tooltips; holding Alt shows the long form. The wheel scrolls the hero panel or the combat log. Right-click on
the log copies it as plain text (a developer build saves a combat scene record instead); Ctrl+C copies the log as plain
text.

### Hotkeys and toggles

| Key | Behaviour | Default |
|---|---|---|
| H | hotkey help overlay | — |
| Esc | back / cancel; in a run, the Esc menu | — |
| Page Up / Page Down | combat speed ladder: 0 (pause), 0.25, 0.5, **1**, 2, 3, 4, 5, 10, 20, no delay; the skill tree and the lab use them to scroll | 1× |
| F7 | cycle combat view: board → mechanical log → narrative log | board |
| F9 | combat board on / off | on |
| F10 | skip combat, room and travel delays (developer build only) | off |
| F5 | narrative video under the log; on the title / main menu, replay the intro | off |
| F6 | glyph distortion (mouse wind, click burst, word pulse) | on |
| F4 | card art on action cards (same as Settings → Gameplay "Show card art"; saved) | on |
| F3 | cycle font: VT323, Noplato Mono, Pixelzone, Bytesized, Courier New | VT323 |
| Ctrl+/-, Ctrl+0, Ctrl+Shift+0 | center zoom; reset to the font's default; save as default | per font |
| F8 | ASCII style for room backdrops and item art; on the main menu of a developer build, open the Action Lab | off |
| F1, numpad + - * /, M | inventory: detail view, sort, hide unmet requirements, auto-equip, slot filter, material filter | — |
| Tab | Stable: next fighter waiting | — |

Speed, F7, F10 and F5 are per session and not saved. A speed change tints the center panel. The help overlay lists
only the keys the build offers (developer-only entries hidden in a player build).

### Settings window

A separate window with a grouped sidebar of 22 panels. Player: Gameplay, Travel, Audio, Text & Animation, Appearance,
OpenAI. Developer (developer build): Cheats, Game Variables, Actions, Status Effects, Enemies, Items, Item Affixes,
Material Builds, Patches, Flavor Text, Spreadsheet Import. Balance (developer build): Combat Tuning, Classes, Item
Generation. Testing (developer build). About. Each panel loads its values when shown and saves in a fixed order on
Save; saved values apply to the running game. Player panels write player settings; developer panels write data sets
or the active balance patch ([configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)).
Gameplay includes "Show card art" (on by default), which turns the paintings on action cards on or off
([combat-display.md](combat-display.md#strip-and-cards)).

### Music and sound

Each game state maps to a music cue (`stateMusicMap` in the audio patch); a state change crossfades to it. Combat events
and action outcomes fire sound cues (`cueMap`). Volumes, mute and crossfade are player settings. Headless runs play
nothing.

### Without a window

Output goes to whatever output target the run installs: the window, a text capture (MCP, each Stable fighter), or the
console (markup rendered as terminal colors). Tool runs zero every delay and mute combat display.

## System flow

| Owns | Lifetime |
|---|---|
| grid size, font, zoom per font | window session; font and zoom saved in player settings |
| clickables and hover targets on screen | until the next screen change |
| last rendered screen, Esc menu, coach popup | session |
| combat speed step, view mode (board / log / narrative), F5 / F6 / F8 / F10 toggles | session, not saved |

Reads: current game state and its transitions, the active hero, inventory, dungeon and room context, player settings,
the audio patch. Writes: input tokens to the game state's handler; settings changes to player settings, data sets or
the balance patch. Hears: game state changes (screen, HUD band reservation, music), combat events (sound cues).

```mermaid
flowchart LR
    IN["Key / click"] --> TOK["Input token"]
    TOK --> H["State handler"]
    H --> GS["Game state"]
    GS -->|"state changed"| SCR["Screen"]
    GS -->|"state changed"| MUS["Music cue"]
    HERO["Hero"] --> LP["Left panel"]
    CTX["Dungeon / room / enemy"] --> RP["Right panel"]
    SCR --> GRID["Grid"]
    LP --> GRID
    RP --> GRID
    PS["Player settings"] --> GRID
```

## Data and knobs

| Source | Key | Value |
|---|---|---|
| Player settings | `uiFontPreferences.activePreset`, `zoomByPreset`, `defaultZoomByPreset` | per player |
| Player settings | `gameSettings.combatSpeed`, `audioPreferences.*` (master / music / SFX volume and enable, crossfade ms) | per player |
| Player settings | `gameSettings.showActionArt` | true (card art shown) |
| Audio patch | `cueMap` (cue → file, volume, rate limit), `stateMusicMap` (state → cue) | active audio patch |
| UIConfiguration | `dungeonSelectionAnimation.windSway` (+ `emphasisPulse`), `roomBackdrop`, `narrativeVideoOverlay` | effects |
| TitleAnimationConfig | `FramesPerSecond`, black / fade / pop / hold / settle / final frames, idle palette timing | title |

## Connections

- State flow and what each handler does: [state-machine.md](../01-game-flow/state-machine.md),
  [dungeon-run.md](../01-game-flow/dungeon-run.md), [progression-and-saves.md](../01-game-flow/progression-and-saves.md).
- Inventory and hub: [equipment-and-inventory.md](../06-items/equipment-and-inventory.md); skill tree:
  [skill-trees.md](../05-heroes/skill-trees.md); travel: [environment-and-travel.md](../07-world/environment-and-travel.md).
- Settings writes: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md),
  [content-pipeline.md](../09-data-and-config/content-pipeline.md).
- The MCP server drives the same input tokens: [mcp-server.md](../10-tools/mcp-server.md).
