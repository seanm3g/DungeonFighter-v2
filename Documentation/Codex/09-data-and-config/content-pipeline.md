[Codex](../README.md) › [Data and config](README.md) › Content pipeline

# Content pipeline

How content gets into `GameData/`: by hand or in a Settings editor, from the Google Sheet (pull, and push back), or from
a generator script that builds files from design tables and drafts. After any change, the linters and tests check that
every rule line parses and every card does what its text says.

**Zoom out:** [Data and config](README.md) · **Zoom in:** [GOOGLE_SHEETS_INTEGRATION.md](../../GOOGLE_SHEETS_INTEGRATION.md), [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md), [BASE_MODIFIERS_2026-11-17.md](../../BASE_MODIFIERS_2026-11-17.md) · **Related:** [gamedata-catalog.md](gamedata-catalog.md), [card-sets.md](../04-cards/card-sets.md), [rule-tooling.md](../03-rules/rule-tooling.md), [testing.md](../10-tools/testing.md)

## Design intent

- The repo's JSON is the source of truth for the game; the Sheet is an authoring and review surface. A pull rewrites
  local files from the Sheet; a push writes local files to the Sheet.
- Generated content is rebuilt, not patched: a script owns its output file (or columns), and edits go into the script's
  tables or its input drafts (`Documentation/groundup/*.json`, design docs).
- Content experiments live in card sets, not in the base files: a set folder under `GameData/CardSets/` replaces or adds
  to the base content and is switched on with `DF_CARD_SET` (2026-11-27).
- Every rule line in the data must parse and be legal for its owner before it ships (`RULELINT`, `RuleWiringTests`), and
  card text must state every rule value (`CARD_TEXT_STYLE.md`, `GroundUpCardTests`).
- Express new content with existing rules and verbs first; new mechanics are the last resort (2026-11-11).

## How it works

```mermaid
flowchart LR
    SHEET[("Google Sheet<br/>ACTIONS, WEAPONS, PREFIX,<br/>ARMOR, ENEMIES, ...")] -->|"PULL_SHEETS<br/>CSV export"| GD[("GameData/*.json")]
    GD -->|"PUSH_SHEETS / PUSH_ACTIONS<br/>OAuth"| SHEET
    TABLES["Script tables<br/>+ source JSON"] -->|"build-item-mods.py"| GD
    DRAFTS["Documentation/groundup/*.json"] -->|"build-groundup-set.py"| SET[("CardSets/&lt;id&gt;/")]
    SETTINGS["Settings editors"] --> GD
    GD --> CHECK["RULELINT, RULECHECK,<br/>tests, CARDSNAP"]
    SET --> CHECK
```

**Google Sheet.** One spreadsheet, one tab per file. `GameData/SheetsConfig.json` holds the CSV or edit URL per tab
(`actionsSheetUrl`, `weaponsSheetUrl`, ...; the Spreadsheet Import panel can derive them from the Actions URL plus tab
gids). Pull downloads each tab as CSV (`GoogleSheetsUrlHelper` turns `edit?gid=` into `export?format=csv`) and converts
it (`JsonArraySheetConverter`, `SpreadsheetActionJsonGenerator` for ACTIONS):

| Tab | Pull writes |
|---|---|
| ACTIONS | `Actions.json` (the path `ActionLoader.ResolveActionsFilePath` returns) |
| WEAPONS, ARMOR | `Weapons.json`, `Armor.json` |
| PREFIX (modifications) | `Modifications.json` and `PrefixMaterialQuality.json` (split) |
| SUFFIXES | `StatBonuses.json` |
| ENEMIES, ENVIRONMENTS, DUNGEONS | `Enemies.json`, `Rooms.json`, `Dungeons.json` |
| CONSUMABLES, MATERIAL BUILDS, CHARMS | `Consumables.json`, `MaterialBuilds.json`, `Charms.json` |
| CLASS ACTIONS, Class Upgrades | `ClassActions.json`, `SkillTrees.json` |
| CLASSES, VARIABLES | merged into the active balance patch (`classPresentation`; scalar leaves) |
| flavor | push only; pull never rewrites `FlavorText.json` |

Regions, ItemMods and Rarity tabs are supported by the code but have no URL in `SheetsConfig.json`, so they are skipped.
The push / pull tab flags in `SheetsPushConfig.json` (`pushActionsTab`, `pushWeaponsTab`, ...) select tabs for both
directions. Push uses the Sheets API with an OAuth desktop client (`GoogleSheetsOAuthCredentialProvider`; client
secrets and the token store are gitignored), checks tabs first (`SheetsPushPreflight`), and creates missing tabs.

| Command (`DF.exe` / `dotnet run --project Code --`) | Script | Does |
|---|---|---|
| `PULL_SHEETS` | `Scripts/pull-sheets.ps1` | pull every configured tab |
| `PUSH_SHEETS` | `Scripts/push-sheets.ps1` | push actions and the optional tabs |
| `PUSH_ACTIONS` | `Scripts/push-actions-to-sheets.ps1`, `push-actions.bat` | push `Actions.json` only |
| `PUSH_ACTION_MODEL [tab] [actionsJson] [pushConfig]` | — | push the card model (body + rules) to its own tab |
| `UPDATE_ACTIONS [url] [out]` | `Scripts/update-actions-from-sheets.ps1`, `update-actions.bat` | pull the ACTIONS tab only |
| `PARSE [csv or url] [out]`, `AUDIT_ACTIONS_HEADERS` | `Scripts/parse-from-google-sheets.ps1`, `run-parser.ps1` | parse an actions CSV; check its headers |

Settings → Spreadsheet Import (`BalanceTuningSettingsPanel`, dev build) runs the same pull and push with a tab picker.

**Generator scripts** (in `Scripts/`; run with `python -I`):

| Script | Writes | From |
|---|---|---|
| `build-item-mods.py [--modifiers-only]` | `ItemMods.json`; `Weapons.json` / `Armor.json` generated columns (`class`, damage / defense range, `modifier`); `RarityTable.json` columns | its ladders + `StatBonuses.json`, `Modifications.json`, `PrefixMaterialQuality.json`, `Actions.json`, `BaseModifiers.json`; `--modifiers-only` rewrites only the base modifiers and keeps a hand-edited `ItemMods.json` |
| `build-card-set.py` | `CardSets/redesign-2026-11-27/` (Actions, ActionAliases) | `CARD_REDESIGN_2026-11-27.md` tables |
| `groundup-gen-classes.py`, `groundup-gen-shared.py` | `Documentation/groundup/<class>.json`, `hybrids.json`, `general.json` (RULECHECK corpus format) | archetype tables in the scripts |
| `groundup-gen-doc.py` | `GROUND_UP_CONTENT_2026-11-29.md` | the same drafts |
| `build-groundup-set.py` | `CardSets/groundup-2026-11-29/` (Actions, ActionAliases, SkillTrees, Modifications, ItemMods) | `Documentation/groundup/*.json` |
| `migrate-currencies-to-triggers.py [--dry-run]` | rule lines in the data files | rewrites currency reads / spends onto the currency's trigger event (2026-11-29) |
| `convert-card-rules.py --families ...` | an `Actions.json` with effect columns moved into `rules` | the card-rules migration (CARD_RULES_PLAN_2026-11-23.md) |
| `apply-action-tags.py`, `apply-enemy-tags.py`, `apply-environment-tags.py`, `apply-gear-tags.py`, `apply-prefix-tags.py` | tags in Actions, Enemies, Rooms, Weapons / Armor, Modifications / PrefixMaterialQuality | the tag registry |
| `generate_mod_trade_actions.py` | mod-trade rows in `Actions.json` | its catalog |
| `gen-combo-jingles.py` | `Audio/SFX/combo_finish1..7.wav` | `combo_step1.wav` |
| `rules-bot-mine.py ... --out` | `TuningProfiles/rules-bot.json` or a set's `rules-bot.json` | smart-bot shard runs |

**In-game editors.** Settings panels (dev build) write data files directly: Actions, Items, Item Affixes (prefixes,
suffixes), Enemies, Material Builds, Flavor Text, Appearance (colors), Text & Animation (delays, presets). Game
Variables, Status Effects, Combat Tuning, Classes and Item Generation write the active balance patch instead
([configuration-and-patches.md](configuration-and-patches.md)). The `ActionEditor` / `CreateAction` / `EditAction` game states edit actions on the canvas.

**Checks.**

| Check | Run | Catches |
|---|---|---|
| `DF.exe RULELINT` | exit 1 on errors | every card, item line, base modifier, skill node, enemy and room rule that fails to parse or is illegal for its owner |
| `DF.exe RULECHECK <corpus.json>` | drafts | the same, for draft files (`Documentation/groundup/*.json`) |
| `DF.exe RULEREF` | regenerates | `RULES_REFERENCE.md`, `RULE_GRID.md`, `rule-corpus.json` (stale copies fail `RuleWiringTests`) |
| `GroundUpCardTests`, `GroundUpCardLiveTests` | test suite | card text vs rule lines; each card's real swing, condition on / off |
| `DF.exe CARDSNAP --compare <summary>` | tool | which cards' behaviour changed after a data edit |
| `GameDataValidator` (`Code/Data/Validation/`) | test suite (`DataSystemTestRunner`) | actions, weapons, armor, enemies, rooms, dungeons, cross-file references |
| `ActionMechanicsSheetSync.ValidateAllAndWarn` | on PARSE | sheet action rows with bad mechanics columns |
| `ActionLoader.ValidateLoadedActions` | every load | empty names, duplicates (warnings) |

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/Program.cs` | the sheet commands and RULELINT / RULECHECK / RULEREF / CARDSNAP entry points |
| `Code/Data/GameDataSheetsPullService.cs` | pull every tab; reload caches after |
| `Code/Data/GameDataSheetsPushService.cs`, `ActionSheetsPushService.cs`, `ActionModelSheetPush.cs`, `ActionSheetsAnnotationPush.cs` | push |
| `Code/Data/SheetsConfig.cs`, `SheetsPushConfig.cs`, `SheetsCsvFetch.cs`, `GoogleSheetsUrlHelper.cs`, `GoogleSheetsOAuthCredentialProvider.cs`, `SheetsPushPreflight.cs` | URLs, tab flags, fetch, OAuth |
| `Code/Data/JsonArraySheetConverter/`, `JsonArraySheetSchemas.cs`, `GameDataTabularSheetKind.cs` | CSV ↔ JSON per tab kind |
| `Code/Data/Spreadsheet*.cs`, `ActionUpdateService.cs`, `SpreadsheetParserRunner.cs` | the ACTIONS tab (two-row header) |
| `Code/Data/Validation/` | `GameDataValidator` + per-file validators, `ReferenceValidator` |
| `Code/Combat/Rules/RuleLint.cs`, `RuleCorpus.cs`, `RuleReference.cs` | rule checks and generated references |
| `Code/Game/GameDataGenerator.cs`, `GameDataGenerationOrchestrator.cs`, `Code/Game/ItemGenerators/` | legacy Armor / Weapons generator from `itemScaling` (see Loose ends) |
| `Code/UI/Avalonia/Managers/Settings/PanelHandlers/BalanceTuningPanelHandler.cs` | Spreadsheet Import panel |

**Extension points.**

- To add a sheet-backed file: a `GameDataTabularSheetKind`, a schema in `JsonArraySheetSchemas`, a URL field in
  `SheetsConfig`, a tab name and flag in `SheetsPushConfig`, and pull / push blocks in the two services.
- To add a generator: a script in `Scripts/` with a module docstring naming what it writes and from what (the existing
  ones follow this), plus a row in [gamedata-catalog.md](gamedata-catalog.md).
- To add a card set: see [card-sets.md](../04-cards/card-sets.md).

## Data and knobs

| File | Keys |
|---|---|
| `GameData/SheetsConfig.json` | `spreadsheetEditUrl`, `<tab>SheetUrl` per tab |
| `GameData/SheetsPushConfig.json` (template tracked) | `spreadsheetId`, `<tab>SheetTabName`, `push<Tab>Tab` flags, `pushVariablesTab`, `pushFlavorTab`, `oauthClientSecretsPath`, `oauthTokenStorePath`, `previewRowCount` |
| Environment | `DF_CARD_SET`, `DF_GAMEDATA_DIR` (run checks against scratch data) |

## Connections

- What the files mean: [gamedata-catalog.md](gamedata-catalog.md) and its owner pages; the rule language every
  `rules` / `crossWire` / `modifier` column uses: [rule-anatomy.md](../03-rules/rule-anatomy.md).
- Item data the generator writes: [item-generation.md](../06-items/item-generation.md),
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Card text rules: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md); linters and references:
  [rule-tooling.md](../03-rules/rule-tooling.md); test runners: [testing.md](../10-tools/testing.md).
- Balance values are not content: [configuration-and-patches.md](configuration-and-patches.md).

## Loose ends

- **Pull follows the card set.** `ActionLoader.ResolveActionsFilePath` returns the active card set's `Actions.json`
  when a set is on, so pulling the ACTIONS tab with `cardSet` set (the local GeneralSettings currently names
  `groundup-2026-11-29`) overwrites the set's generated file instead of `GameData/Actions.json`.
- **Pull vs generator.** A pull rewrites `Weapons.json`, `Armor.json` and `Modifications.json`, whose generated columns
  come from `build-item-mods.py`; re-run the generator (`--modifiers-only` for the bases) after a pull.
- **Pull writes the active balance patch** (CLASSES, VARIABLES tabs) without `LegacyTuningWriteGuard`.
- **Legacy generator.** `GameDataGenerator` / `GameDataGenerationOrchestrator` regenerate `Armor.json` / `Weapons.json`
  from the old `itemScaling` config (enemies disabled), overwriting the generated columns; only
  `GameDataGeneratorTest` calls it, and no test runner invokes that test. `Scripts/generate-data.bat` runs `dotnet run --project Code generate-data`, a mode `Program` does not
  have (it falls through to the GUI).
- GOOGLE_SHEETS_INTEGRATION.md still maps the CLASSES tab to `TuningConfig.json` and lists a `triggers` tab →
  `Triggers.json`; the triggers file and the item-trigger path were deleted 2026-11-18, and CLASSES now merges into the
  active balance patch. `triggersSheetUrl` and `pushTriggersTab` remain in the config files.
- `GameDataValidator` runs only from the test runner; there is no `VALIDATE` command or load-time validation of whole
  files.
