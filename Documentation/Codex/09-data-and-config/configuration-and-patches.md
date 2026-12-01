[Codex](../README.md) › [Data and config](README.md) › Configuration and patches

# Configuration and patches

Every tunable number in the game lives in one object, `GameConfiguration.Instance`, loaded from the active **balance
patch**: a JSON file under `GameData/Patches/Balance/`. Patches can be overlays of other patches, so a balance pass is a
small file that names its base and holds only what it changes. Player preferences live apart, in the gitignored
`GameData/GeneralSettings.json`, and which patch is active is a local choice in the gitignored `PatchProfile.json`.

**Zoom out:** [Data and config](README.md) · **Zoom in:** [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md), [BALANCE_KNOBS.md](../../BALANCE_KNOBS.md) (stale, see Loose ends) · **Related:** [balance-pipeline.md](../10-tools/balance-pipeline.md), [gamedata-catalog.md](gamedata-catalog.md), [screens-and-input.md](../08-ui/screens-and-input.md), [testing.md](../10-tools/testing.md)

## Design intent

- One source of truth for tuning: code reads `GameConfiguration.Instance.<Section>.<Knob>`, never its own copy.
  Defaults in the config classes are what a missing key means.
- Balance work produces patches, not edits. A solve writes a new overlay patch; the active patch is switched, compared
  and committed as a file (`/patch`, `Scripts/balancepatch.py`), so every measured result names the patch it ran on
  (`RunProvenance`).
- A tool must not measure the wrong config. A tool run whose patch (or any base of it) fails to load stops with exit
  code 3 instead of producing numbers from code defaults (`GameConfiguration.LoadError`).
- Automated writers must not overwrite a solved patch: the MCP `save_variable_changes` tool goes through
  `LegacyTuningWriteGuard` (2026-11-04).
- Player settings are not balance. Difficulty sliders, speed, fonts, audio volumes, the card set and the OpenAI key are
  per player in `GeneralSettings.json`; sims inherit its difficulty sliders.

## How it works

```mermaid
flowchart TD
    A["GameConfiguration.Instance<br/>(first access)"] --> O{"--patch override?<br/>UseBalancePatchFile"}
    O -->|"yes"| P["that file"]
    O -->|"no"| PP["PatchProfile.json<br/>activeBalancePatch"]
    PP -->|"missing / first run"| SD["ShippedPatchDefaults.json<br/>defaultBalancePatch"]
    PP --> F["Patches/Balance/&lt;name&gt;.json"]
    SD --> F
    P --> R["BalancePatchOverlay.ResolveJson<br/>merge base chain"]
    F --> R
    R -->|"ok"| D["Deserialize, copy sections"]
    R -->|"base missing / bad JSON"| E["LoadError set<br/>code defaults"]
    D --> N["NormalizeAfterLoad<br/>Ensure* sanitizers,<br/>reload ClassActions + SkillTrees"]
    E --> N
    E -.->|"tool run"| X["exit 3<br/>(unless DF_ALLOW_DEFAULT_CONFIG=1)"]
```

**Sections.** A full patch has 32 top-level sections, mirrored by properties on `GameConfiguration`:

| Area | Sections (JSON keys) |
|---|---|
| Hero | `character`, `attributes`, `progression`, `xpRewards`, `experienceSystem`, `classBalance`, `classPresentation`, `earlyGame` |
| Combat | `combat`, `combatBalance`, `rollSystem`, `comboSystem`, `poison`, `statusEffects` |
| Enemies | `enemySystem` |
| Items | `itemScaling`, `weaponScaling`, `rarityScaling`, `equipmentScaling`, `lootSystem` (incl. `lootSystem.itemGeneration`), `itemAffixByRarity`, `startingGear`, `modificationRarity` |
| Dungeons | `dungeonScaling`, `dungeonGeneration` |
| System | `gameSpeed`, `gameData`, `debug`, `balanceAnalysis`, `balanceTuningGoals`, `difficultySettings`, `uiCustomization` |

`ClassActionsUnlock` (from `ClassActions.json`) and `SkillTrees` (from `SkillTrees.json`, or the active card set's) are
reloaded from their own files on every load and are never written into a patch.

**Overlays** (`Code/Config/BalancePatchOverlay.cs`). A patch may hold `"base": "<name>"` (a sibling `<name>.json`) plus
only what it changes. Resolving merges the chain: objects merge key by key (case-insensitive); **arrays and scalars
replace**, so an overlay that changes one band rewrites the whole `bands` array. Chains may be up to 16 deep
(`MaxDepth`). Saving an overlay (`SaveToFile` → `ToStoredJson`) writes only its differences from the resolved base, so
it stays an overlay. The active `bal-v91` resolves through 15 overlays (`bal-v90-tec60`, `bal-v90`, `bal-v89`, ...,
`bal-v78a`) down to the full patch `bal-v77`.

**Curves and bands.** Level curves use `EnemyDamageCurveConfig`: `enemySystem.damageCurve`, `enemySystem.healthCurve`,
`enemySystem.packSizeCurve`, and the hero's `character.healthCurve`. A curve's `bands` (`[{from, to, multiplier}]`, one
step per 5-level region band) replace its `anchors`, which replace the growth formula; a level outside every band takes
the nearest band; the result is × `baseMultiplier`, and with `enabled` false only `baseMultiplier` applies.
`classBalance.<class>.damageCurve` still loads but has been unread since class scalers were retired (2026-11-30).

**Patch library** (`PatchProfileService`). Categories and folders: Balance (`Patches/Balance/`), Audio
(`Patches/Audio/`), GameSettings (`Patches/GameSettings/`, legacy). Only Audio and Balance are player-selectable.
Names match `^[a-zA-Z0-9][a-zA-Z0-9_-]{0,63}$`; writes go through a `.tmp` file and `File.Replace` with a `.bak`.
Settings → Patches lists, switches, imports and exports patches; saving tuning from Settings asks Update vs Save As
(`PatchSaveCoordinator`).

**Data root.** `GameConstants.GetSettingsDirectory` picks `GameData/`: `DF_GAMEDATA_DIR` when set and present, else the
first ancestor of the exe (then of the working directory) that holds both `GameData/` and `Code/Code.csproj`, else four
levels up from the exe. Every loader and the patch library resolve files from there.

**Tool overrides.** Headless modes accept `--patch <name|path>` (`FundamentalsMatrixRunner.ApplyPatchFlag` →
`GameConfiguration.UseBalancePatchFile`), which loads that patch for the process without touching `PatchProfile.json`.
Every tool run prints `Provenance:` (code, data and patch) first.

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/GameConfiguration.cs` | the singleton; load, normalize, save, `LoadError`, `UseBalancePatchFile`, test hooks `UseCodeDefaultsForTests` |
| `Code/Config/*.cs`, `Code/Config/Items/*.cs`, `Code/Config/Enemy/*.cs` | section classes (`CharacterConfig`, `CombatConfig`, `EnemySystemConfig`, `LootSystemConfig`, `ItemGenerationConfig`, ...) with defaults and `Ensure*` sanitizers |
| `Code/Config/BalancePatchOverlay.cs` | base-chain resolve, merge, diff |
| `Code/Config/PatchProfile.cs`, `PatchProfileService.cs`, `ShippedPatchDefaults.cs`, `PatchCategory.cs` | active-patch selection, library paths, first-run defaults |
| `Code/Config/PatchSaveCoordinator.cs`, `PatchSaveChoice.cs` | Settings save dialogs |
| `Code/Config/GeneralSettingsStore.cs`, `Code/Game/GameSettings.cs` | `GeneralSettings.json` document; game, audio, font, OpenAI prefs |
| `Code/Game/GameConstants.cs` | fixed constants, file names, data-root resolution |
| `Code/Config/DevBuild.cs` | dev / player build flag |
| `Code/Game/Tuning/LegacyTuningWriteGuard.cs` | blocks automated patch writes |
| `Code/Game/Tuning/RunProvenance.cs` | the `Provenance:` line |
| `Scripts/balancepatch.py` | Python mirror of overlay and curve rules: `resolve`, `curve`, `migrate` |
| `Scripts/sync-worktree-gamedata.py` | copies `PatchProfile.json`, `GeneralSettings.json` and the active patch's base chain into a worktree |

**Extension points.**

- To add a knob: add a property with its default to the section class, read it through `GameConfiguration.Instance`,
  and clamp bad values in that section's `Ensure*` method. Add it to the Settings registry only if players or designers
  tune it by hand (`CombatTuningParameterRegistry`).
- To add a section: add the class, a property on `GameConfiguration`, its copy line in `LoadFromFile` and its `??= new()`
  line in `NormalizeAfterLoad`.
- To ship a new default patch for fresh installs: commit the patch (`git add -f`) and set `defaultBalancePatch` in
  `ShippedPatchDefaults.json`.

## Data and knobs

| File | Tracked | Holds |
|---|---|---|
| `GameData/Patches/Balance/*.json` | partly (force-added; see Loose ends) | balance patches; `local/` is for personal experiments |
| `GameData/PatchProfile.json` | no | `activeBalancePatch`, `activeAudioPatch` (`activeGameSettingsPatch` is ignored) |
| `GameData/ShippedPatchDefaults.json` | yes | `defaultBalancePatch` (`7-30-26`), `defaultAudioPatch` (`default`) |
| `GameData/GeneralSettings.json` | no | `gameSettings` (difficulty multipliers, combat speed, `cardSet`, UI colors, toggles), `audioPreferences`, `uiFontPreferences`, `openAiPreferences` (holds an API key: never commit or paste) |
| `GameData/Patches/GameSettings/default.template.json` | yes | first-run seed for `gameSettings` |
| `GameData/Patches/Audio/default.json` | yes | `cueMap`, `stateMusicMap` |

**Environment variables** (all read in `Code/`):

| Variable | Effect |
|---|---|
| `DF_GAMEDATA_DIR` | use this folder as `GameData/` (tools, Spark runs, scratch data) |
| `DF_CARD_SET` | load a card set from `GameData/CardSets/<id>/` (overrides GeneralSettings `cardSet`; `default` = none) |
| `DF_ALLOW_DEFAULT_CONFIG=1` | let a tool run continue when the patch failed to load |
| `DF_ALLOW_LEGACY_TUNING_WRITES=1` | let `LegacyTuningWriteGuard` writes through |
| `DF_DEV_BUILD` = `1` / `0` | force a dev or player build |
| `DF_SIM_ROOM` | pin the room used by test-character sims (`TestCharacterFactory`) |
| `DF_PYTHON` | Python executable for MCP balance jobs |
| `DF_PROFILE=1`, `DF_SMARTPROF=1`, `DF_MEMTRACE=1`, `DF_SKILLTRACE=1`, `DF_FRAME_TIMING=1` | profiling and trace output |
| `DF_DUMP_ACTION_MODELS=1`, `DF_DUMP_ACTION_CARDS=1` | test dumps |
| `DF_COMBAT_SCENE_FEED=0`, `DF_COMBAT_SCENE_FEED_PORT` | localhost combat-scene feed (default port 7877) |
| `OPENAI_API_KEY` | key for the optional victory limerick |

Scripts also read `DF_SPARK`, `DF_SPARK_HOST`, `DF_SPARK_APP_PER_HASH`, `DF_PUSHED` (see
[simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Connections

- Who reads which section: combat [turn-and-swing.md](../02-combat/turn-and-swing.md) and
  [damage-and-defense.md](../02-combat/damage-and-defense.md); enemies [enemies.md](../07-world/enemies.md); loot
  [item-generation.md](../06-items/item-generation.md); hero HP and attributes
  [attributes-and-classes.md](../05-heroes/attributes-and-classes.md).
- How patches are made and judged: [balance-pipeline.md](../10-tools/balance-pipeline.md); MCP balance jobs:
  [mcp-server.md](../10-tools/mcp-server.md).
- Tests restore patch files a test changed (`PatchFileSnapshot`): [testing.md](../10-tools/testing.md).
- Content files (not patches) and their loaders: [gamedata-catalog.md](gamedata-catalog.md).

## Loose ends

- **Stale shipped default.** `ShippedPatchDefaults.json` names `7-30-26` (a July patch); a fresh clone without
  `PatchProfile.json` runs on it, not on the current `bal-v91`.
- **Silent fallback.** When the active patch file itself is missing, `PatchProfileService.GetActivePatchFilePath`
  switches to the shipped default and rewrites `PatchProfile.json`; `LoadError` stays null, so tool runs do not stop
  with exit 3. Only a missing **base** (or bad JSON) sets `LoadError`.
- **Chain depth.** `bal-v91` is 15 overlays above `bal-v77`; `MaxDepth` is 16, so two more stacked overlays will fail to
  load. Flatten before then (as `bal-v77` was).
- **gitignore.** The `Patches/` rule meant for a repo-root folder also matches `GameData/Patches/`, so every new patch
  needs `git add -f` (133 of 226 balance patch files are tracked). The `GameData/Patches/Balance/local/**` rule is moot.
- **PULL_SHEETS writes the active patch.** The CLASSES and VARIABLES tabs merge into the active balance patch
  (`GameDataSheetsPullService`) without `LegacyTuningWriteGuard`; manual Settings saves are also unguarded by design.
- **Dead names.** `GameConstants.TuningConfigJson` (`TuningConfig.json`, the pre-patch-library file) is read only by
  `PatchProfileService.LegacyBalancePaths` (migration); `DungeonConfigJson`, `TriggersJson` and `SaveDirectory` are
  unused. Many comments (`GameConfiguration.SaveToFile`, `GameDataGenerator`) still say "TuningConfig".
- **Stray copies under `Code/`.** `Code/GeneralSettings.json`, `Code/GameData/GeneralSettings.json`, a dead-hero save in
  `Code/GameData/` and `Code/Patches/{Audio,Balance}/default.json` are tracked; `Code/PatchProfile.json` exists
  locally. The data-root resolver finds the repo `GameData/` first, so these are not read in normal runs.
- [BALANCE_KNOBS.md](../../BALANCE_KNOBS.md) was generated from `fastbot-v18` on 2026-11-05 (432 knobs, 28 unread); its
  values and section list (`enemyScaling`, `enemyBalance`, `enemyBaseline`, `enemyDPS`) no longer match current patches.
