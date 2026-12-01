[Codex](../README.md) › [Tools](README.md) › Labs

# Labs

In-game sandboxes for designers: the Action Lab (step a fight swing by swing with forced cards and dice), the Item
Generation lab (roll batches through the real item roller), the loot statistics mode, the quick weapon × enemy sims, the
Testing panel, and the runtime developer keys. They answer "what does this card / item / knob do right now" without a
sim run, and none of them touches the saved hero.

**Zoom out:** [Tools](README.md) · **Zoom in:** [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md) (the roller the item lab drives) · **Related:** [testing.md](testing.md), [turn-and-swing.md](../02-combat/turn-and-swing.md), [item-generation.md](../06-items/item-generation.md), [screens-and-input.md](../08-ui/screens-and-input.md)

## Design intent

- Labs exist only in a dev build. `DevBuild.IsEnabled` is true for Debug builds and false for Release;
  `DF_DEV_BUILD=1|0` overrides either way, so a Debug build can be checked as a player sees it. The 11 dev-only states
  (Testing, DeveloperMenu, BattleStatistics, VariableEditor, TuningParameters, the five action-editor states,
  ActionInteractionLab) and the Developer, Balance and Testing settings groups disappear in a player build.
- A lab works on a copy: the Action Lab clones the hero in memory, lab gear is built from catalog rows, and an item
  batch never enters the bag.
- Labs are for inspection and quick checks. Balance is decided by real-dungeon sims
  ([balance-pipeline.md](balance-pipeline.md)), not by lab fights.

## How it works

```mermaid
flowchart LR
    MENU["Main menu F8<br/>or Settings → Testing"] --> LAB["Action Lab<br/>ActionInteractionLabSession"]
    LAB -->|"Step: d20 + forced card"| SWING["one swing / one piece"]
    SWING --> HIST["LabStep history<br/>undo, replay"]
    LAB -->|"Sim 1000"| ENC["ActionLabEncounterSimulator"]
    LAB -->|"Gen"| DUN["ActionLabDungeonSimulator"]
    LAB -->|"Balance"| BAL["LabBalanceStatsService"]
    SET["Settings → Item Generation"] --> IGL["ItemGenerationLabService<br/>LootGenerator.Roll"]
```

**Action Lab.** Opened with F8 on the main menu (Barbarian starter, Settings window alongside) or Settings → Testing →
"Open Action Lab", optionally from a saved snapshot (Inventory → Snapshot for Action Lab writes
`GameData/LabSnapshots/`, `CharacterLabSnapshotService`). The session runs a sandbox encounter on an in-memory clone of
the hero (`LabPlayer`) against a lab enemy. **Step** resolves the next swing with a chosen d20 (fixed, or random per
step with `UseRandomD20PerStep`) and the card picked in the catalog (`ActionLabCatalogSync` keeps the pick on the
strip's next slot); the step mode is a whole swing or one sequence-HUD formula piece (`LabSequenceStepMode`). Each step
is a `LabStep(d20, forcedActionName)`, so the history replays deterministically and undo replays all but the last.
**Reset** restarts the encounter, **Refresh data** reloads GameData. The left and right panels adjust hero stats, level
(`Character.ApplyActionLabLevelDelta`, no banners), armor (`Character.ActionLabArmorBonus`) and the enemy. Gear pickers
build weapons and armor from catalog rows (`ActionLabWeaponFactory`, `ActionLabArmorFactory`, with the base's modifier
via `BaseModifierRoller.ApplyCatalogModifier`) filtered by tier, rarity band and material.

Batch tools from the same screen: **Sim 1000** (`ActionLabEncounterSimulator.DefaultBatchEncounterCount`) runs full
encounters from a `LabCombatSnapshot` without touching the session, in parallel (`[ Par ]`) or one thread (`[ 1T ]`);
**Gen** runs seeded multi-room dungeons (`ActionLabDungeonSimulator`); **Balance** opens `ActionLabBalanceWindow`,
which batches lab encounters per layer and suggests or applies one knob (`LabBalanceStatsService`).
`ActionLabEncounterSimulator.EnemySetup` is also how `CARDSNAP` builds enemy kit fights
([simulation-and-bots.md](simulation-and-bots.md)).

**Item Generation lab.** Settings → Balance → Item Generation (`ItemGenerationSettingsPanel`). A spec (weapons /
armor / both, armor slot, weapon type, tier, rarity or fixed rarity chances, hero level, dungeon level, magic find,
seed 12345) becomes `ItemRollRequest` constraints, and `ItemGenerationLabService.GenerateBatch` rolls up to 1,000,000
items through `LootGenerator.Roll`, the same roller as dungeon loot; item seeds come from the spec seed, so a batch
repeats. Rows sort best to worst and `ItemGenerationBatchStatistics` summarises the batch.

**Loot statistics** (`DF.exe ITEMSTATS`, `LootStatsRunner`). `--levels 1,5,10,25,50,100 --count 2000` rolls guaranteed
drops per level and prints the rarity mix, average tier, suffix / prefix / action counts and an item value;
`--detail` adds gear actions by slot (class / neutral / other-class / basic). `--dump items.json --levels 1-100
--count 100 --seed 1` writes every roll decision (`ItemRollSpec` plus damage / defense) per item, and
`python -I Scripts/item-stats.py items.json out.json` turns that into distribution tables for the item roller
dashboard. `balance-check.ps1` uses ITEMSTATS for the Rare share gate (1.5–3.5%).

**Quick sims.** Settings → Balance → Combat Tuning runs `CombatTuningSimulatorService`: every weapon × enemy pairing
at a chosen hero and enemy level, 50 battles per pairing (`BattleStatisticsRunner.RunComprehensiveWeaponEnemyTests`),
reporting win rate, turns and spread. The dev-only Battle Statistics screen (`BattleStatisticsHandler`, reached from
the Developer menu) runs the same parallel battles (`BattleExecutor`, `BattleStatisticsCalculator`,
`WeaponTestRunner`). Single fights, full HP: diagnostics only.

**Testing panel.** Settings → Testing holds the Action Lab entry and snapshot list, buttons that run test categories
through `TestAssembly` (dice and rolls, combat, status effects, multi-hit, combo, action mechanics, progression,
dungeon and rewards, save / load, gameplay flow, all mechanics; [testing.md](testing.md)), and a Scripts section with
one button per file in `Scripts/`, described by `Scripts/ScriptDescriptions.json`.

**Developer keys** (main window, `DeveloperModeState` unless noted; runtime only, never saved to config):

| Key | Effect |
|---|---|
| Page Up / Page Down | combat speed ladder: pause, 0.25×, 0.5×, 1× (default), 2×, 3×, 4×, 5×, 10×, 20×, no delay |
| F10 | zero-delay dev mode: combat, room, travel and reward pauses skipped, sound effects muted |
| F7 | narrative combat log (prose beats) instead of the mechanical log |
| F5 | narrative video overlay (on the title screen, F5 replays the title instead) |
| F6 | mouse-wind glyph distortion |
| F8 | main menu: open the Action Lab; elsewhere: ASCII / image room art |
| F9 | combat board layout on / off (`CombatBoardLayout`) |
| F3 | cycle the game font |
| F1 | inventory detail view |

## Architecture

| File / class | Role |
|---|---|
| `Code/Config/DevBuild.cs` | dev build flag, dev-only states, `DF_DEV_BUILD` |
| `Code/Game/ActionInteractionLab/ActionInteractionLabSession*.cs` | lab session: setup, step, undo, replay, reset, UI state, dungeon scenario |
| `Code/Game/ActionInteractionLab/ActionLabEncounterSimulator.cs`, `ActionLabDungeonSimulator.cs` | batch encounters, seeded dungeons, reports |
| `Code/Game/ActionInteractionLab/ActionLabWeaponFactory.cs`, `ActionLabArmorFactory.cs`, `ActionLabGearCatalogFilter.cs`, `ActionLabGearMaterial.cs` | catalog gear for the lab |
| `Code/Game/ActionInteractionLab/CharacterLabSnapshotService.cs`, `LabStep.cs`, `LabCombatSnapshot.cs` | snapshots, replay steps, batch input |
| `Code/UI/Avalonia/ActionInteractionLab/` | controls and catalog renderers, input coordinator, balance window, report dialog |
| `Code/Game/Tuning/LabBalance/` | Balance window layers, targets, knob apply |
| `Code/Data/ItemGenerationLabService.cs`, `ItemGenerationBatchStatistics.cs` | item batch roller |
| `Code/Game/Tuning/Profiles/LootStatsRunner.cs`, `Scripts/item-stats.py` | ITEMSTATS and its dump tables |
| `Code/Game/Tuning/CombatTuningSimulatorService.cs`, `Code/Game/BattleStatistics/`, `Code/Game/BattleStatisticsRunner.cs`, `BattleStatisticsHandler.cs` | quick sims |
| `Code/UI/Avalonia/Managers/Settings/SettingsPanelCatalog.cs` | settings panels and their dev-only groups |
| `Code/UI/Avalonia/Managers/Settings/PanelHandlers/TestingPanelHandler.cs` | Testing panel buttons and the Scripts list |
| `Code/Game/DeveloperModeState.cs`, `Code/UI/Avalonia/MainWindow.axaml.cs` | runtime keys |

**Extension points.** A new lab button: `ActionLabControlsRenderer` draws it with an id, `ActionLabInputCoordinator`
routes the id to the session. A new Testing button: the panel's axaml plus a `TestAssembly.Run` call in
`TextBoxTestRunner` / `TestRunnerUI`. A new settings panel: a row in `SettingsPanelCatalog` with its sidebar group (a
Developer / Balance / Testing group hides it in player builds).

## Data and knobs

| Setting | Meaning |
|---|---|
| `DF_DEV_BUILD` | `1` / `0` forces a dev / player build |
| `GameData/LabSnapshots/` | Action Lab hero snapshots |
| `Scripts/ScriptDescriptions.json` | Testing panel script descriptions |
| `UseParallelEncounterSimulation` | Action Lab batch threading (default on) |

## Connections

- The swing the lab steps through: [turn-and-swing.md](../02-combat/turn-and-swing.md), [dice-and-rolls.md](../02-combat/dice-and-rolls.md), [combo-strip.md](../02-combat/combo-strip.md).
- Cards and their tooltips in the catalog: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- The roller behind the item lab and ITEMSTATS: [item-generation.md](../06-items/item-generation.md).
- Settings screens and key routing: [screens-and-input.md](../08-ui/screens-and-input.md).
- Suites behind the Testing buttons: [testing.md](testing.md).

## Loose ends

- The Action Lab Balance window and the Combat Tuning quick sims tune or report on single fights at full HP, the
  measure the balance process retired on 2026-11-04. `LegacyTuningWriteGuard` does not cover the lab's knob save.
- F5 and F8 each do two things depending on screen (title replay vs video overlay; Action Lab vs room art).
- CLAUDE.md files `BattleStatisticsCalculator` / `BattleExecutor` under Balance / Tuning Tools as "Settings quick
  sims"; the Settings panel goes through `CombatTuningSimulatorService`, and the Battle Statistics screen is a separate
  dev-only state.
