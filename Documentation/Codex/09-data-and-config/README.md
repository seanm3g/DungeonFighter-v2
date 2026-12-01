[Codex](../README.md) › Data and config

# Data and config

The game is data-driven: content (cards, items, mods, enemies, rooms, dungeons, skill trees, flavor text, colors) is JSON
in `GameData/`, and every tuning number is a key in the active balance patch, read through `GameConfiguration.Instance`.
This section maps every file in `GameData/` to its loader and owner, explains how the configuration and patch system
works (overlays, bands, the active-patch choice, player settings, environment variables), and shows how content gets
into the repo (the Google Sheet, generator scripts, card sets, linters and validators).

## Map

```mermaid
flowchart LR
    SHEET[("Google Sheet")] <-->|"PULL / PUSH_SHEETS"| CONTENT
    SCRIPTS["Generator scripts<br/>build-item-mods, build-*-set"] --> CONTENT
    SCRIPTS --> SETS[("CardSets/&lt;id&gt;/")]
    CONTENT[("GameData content JSON")] --> LOADERS["Loaders<br/>ActionLoader, LootDataCache, ..."]
    SETS -->|"DF_CARD_SET"| LOADERS
    PATCH[("Patches/Balance/&lt;active&gt;.json<br/>+ base chain")] --> CFG["GameConfiguration.Instance"]
    PROFILE[("PatchProfile.json")] --> CFG
    GS[("GeneralSettings.json")] --> SETTINGS["GameSettings<br/>(player prefs)"]
    LOADERS --> GAME["Game systems"]
    CFG --> GAME
    SETTINGS --> GAME
    TOOLS["Balance tools"] -->|"new overlay patch"| PATCH
```

## Pages

| Page | Covers |
|---|---|
| [gamedata-catalog.md](gamedata-catalog.md) | every file and folder in `GameData/`: contents, loader, owner page, and whether it is hand-edited, generated, sheet-backed, runtime or gitignored |
| [configuration-and-patches.md](configuration-and-patches.md) | `GameConfiguration` and its sections, balance patches (overlays, `base` chains, `bands`), `PatchProfile.json`, shipped defaults, `LoadError` / exit 3, `GeneralSettings.json`, `GameConstants`, `DF_*` variables, the write guard |
| [content-pipeline.md](content-pipeline.md) | Google Sheets pull / push, generator scripts, card sets, Settings editors, linters, validators |

## Key design decisions

- **Data, not code.** New content goes into JSON with existing rules and verbs first; new mechanics are the last resort
  (2026-11-11). Every `rules` / `crossWire` / `modifier` column is written in one rule language
  ([RULE_WIRING.md](../../RULE_WIRING.md)).
- **Balance lives in patches.** The active patch is a local choice (`PatchProfile.json`); balance work writes a new
  overlay patch (`"base": "<name>"` + changes) rather than editing the active one, and automated writers are blocked
  from overwriting it (`LegacyTuningWriteGuard`, 2026-11-04).
- **Overlays replace arrays.** Objects merge key by key; arrays and scalars replace, so a changed band list is written
  whole.
- **A tool never measures defaults by accident.** A tool run whose patch chain fails to load exits with code 3
  (`GameConfiguration.LoadError`; `DF_ALLOW_DEFAULT_CONFIG=1` overrides).
- **Card sets switch content.** `DF_CARD_SET=<id>` (or GeneralSettings `cardSet`) loads `GameData/CardSets/<id>/` over
  the base cards, trees and lines (2026-11-27).
- **Player settings are separate.** Difficulty sliders, speed, fonts, audio and the card set live in the gitignored
  `GeneralSettings.json`; sims inherit its difficulty sliders.
- **Generated files are rebuilt, not edited**; each generator's docstring names what it writes and from what.

## Code roots

| Path | Holds |
|---|---|
| `Code/Game/GameConfiguration.cs`, `Code/Game/GameConstants.cs`, `Code/Game/GameSettings.cs` | the config singleton, constants and data root, player settings |
| `Code/Config/` | section classes, `BalancePatchOverlay`, patch profile and library, `GeneralSettingsStore`, `DevBuild` |
| `Code/Data/` | loaders (`ActionLoader`, `LootDataCache`, `EnemyLoader`, `RoomLoader`, color loaders, ...), `CardSet`, Sheets pull / push, `Validation/` |
| `Code/Game/Tuning/LegacyTuningWriteGuard.cs`, `RunProvenance.cs` | write guard, provenance line |
| `Scripts/` | generators (`build-item-mods.py`, `build-card-set.py`, `build-groundup-set.py`, ...), `balancepatch.py`, `sync-worktree-gamedata.py`, sheet scripts |

## Data roots

| Path | Holds |
|---|---|
| `GameData/*.json` | content, color, UI and delay files (catalog: [gamedata-catalog.md](gamedata-catalog.md)) |
| `GameData/CardSets/` | `redesign-2026-11-27`, `groundup-2026-11-29` |
| `GameData/Patches/Balance/`, `Audio/`, `GameSettings/` | patch library |
| `GameData/PatchProfile.json`, `GeneralSettings.json`, `ShippedPatchDefaults.json` | active patch, player settings, first-run defaults |
| `GameData/TuningProfiles/`, `TuningRuns/` | balance tool inputs and run records ([balance-pipeline.md](../10-tools/balance-pipeline.md)) |

## Deep docs (L3)

- [GOOGLE_SHEETS_INTEGRATION.md](../../GOOGLE_SHEETS_INTEGRATION.md): tabs, gids, OAuth setup (partly stale, see
  [content-pipeline.md](content-pipeline.md#loose-ends)).
- [BALANCE_KNOBS.md](../../BALANCE_KNOBS.md): every knob in `fastbot-v18` (2026-11-05; stale values).
- [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md): how patches are measured and made.
- [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md), [RULE_WIRING.md](../../RULE_WIRING.md): the item data
  and rule columns the files carry.
- [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md): card description rules the content checks enforce.
