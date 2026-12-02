[Codex](../README.md) › [Data and config](README.md) › Content pipeline

# Content pipeline

How content gets into the data sets: authored by hand or in a Settings editor, synced both ways with the shared
spreadsheet, or rebuilt by content generators from design tables and drafts. Card sets carry experimental content
beside the base. Before content ships, validation rules check that every rule line parses, is legal for its owner, and
that card text states what the card does.

**Zoom out:** [Data and config](README.md) · **Related:** [gamedata-catalog.md](gamedata-catalog.md), [card-sets.md](../04-cards/card-sets.md), [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [rule-anatomy.md](../03-rules/rule-anatomy.md), [configuration-and-patches.md](configuration-and-patches.md)

## Design intent

- The repository's data sets are the truth the game runs on; the spreadsheet is an authoring and review surface. A pull
  overwrites local sets from the sheet; a push writes local sets to the sheet.
- A generated set is owned by its generator: edits go into the generator's tables or its input drafts, then it is
  rebuilt.
- Experiments live in card sets, not in the base content (2026-11-27): a set replaces or adds to base sets and is
  switched on per machine.
- New content uses existing rules, verbs and stores first; a new mechanic is the last resort (2026-11-11).
- Nothing ships with a rule line that fails to parse or that its owner may not use, and card text states every rule
  value ("Close: Bleed 3 instead.").

## How it works

### Spreadsheet sync

One spreadsheet, one tab per data set. The sheet links hold one CSV or edit URL per tab (other tabs can be derived from
the ACTIONS URL plus each tab's id). A pull downloads each linked tab as CSV and converts it to the set's fields; a push
writes local sets to their tabs through an authorized account, creating missing tabs first. One set of per-tab flags
selects tabs for both directions.

| Tab | Pull writes | Push reads |
|---|---|---|
| ACTIONS (two-row header) | Actions: the **active card set's** Actions when a set is on, otherwise the base Actions | Actions |
| WEAPONS, ARMOR | Weapons, Armor (the whole set, generated columns included) | same |
| PREFIX | Modifications and PrefixMaterialQuality (one tab, split on pull) | same |
| SUFFIXES | StatBonuses | same |
| ENEMIES, ENVIRONMENTS, DUNGEONS | Enemies, Rooms, Dungeons | same |
| CONSUMABLES, MATERIAL BUILDS, CHARMS | Consumables, MaterialBuilds, Charms | same |
| CLASS ACTIONS | ClassActions (kept unchanged if the tab yields no rules) | same |
| Class Upgrades | SkillTrees | same |
| CLASSES | `classPresentation` merged into the **active balance patch** | the patch's `classPresentation` |
| VARIABLES | every scalar leaf merged into the **active balance patch** | every scalar leaf of the patch except `classPresentation` |
| flavor | — (never pulled) | FlavorText as a long table (section, bank, key, text) |
| card model | — | each card's body and rules on its own tab |

Regions, ItemMods and RarityTable tabs can sync but have no link configured, so a pull skips them. After a pull every
cached set is dropped and reread. Pulls and pushes run from the command line (PULL_SHEETS, PUSH_SHEETS, PUSH_ACTIONS,
PUSH_ACTION_MODEL, UPDATE_ACTIONS, PARSE) and from Settings → Spreadsheet Import (developer build, with a tab picker).

```mermaid
flowchart LR
    SHEET[("Spreadsheet")] -->|"pull: CSV per tab"| CONV["Convert to set fields"]
    CONV --> SETS[("Content sets")]
    CONV -->|"CLASSES, VARIABLES"| PATCH[("Active balance patch")]
    CONV -->|"ACTIONS, set active"| CS[("Active card set")]
    SETS -->|"push"| SHEET
    PATCH -->|"push VARIABLES, CLASSES"| SHEET
    FT[("FlavorText")] -->|"push only"| SHEET
```

### Content generators

| Generator (by function) | Rebuilds | From |
|---|---|---|
| Item data builder | ItemMods (families and tier ladders); Weapons and Armor columns `class`, damage / defense range, `modifier`; RarityTable `MinLevel`, `MinLines`, `MaxLines`, `Explode` | its ladder tables + StatBonuses, Modifications, PrefixMaterialQuality, Actions, BaseModifiers. A base-modifiers-only mode rewrites only the Weapons / Armor modifiers and keeps a hand-edited ItemMods |
| Redesign card set builder | card set `redesign-2026-11-27` (cards + aliases for every retired name) | the 2026-11-27 redesign card tables |
| Ground-up draft generators | per-class, hybrid and general draft lists (cards, nodes, gear lines, enemy counters) and the ground-up design document | archetype tables |
| Ground-up card set builder | card set `groundup-2026-11-29`: cards, aliases, four class trees (33 nodes each) and six hybrid trees (9 nodes each), gear line templates and families (material lines carry a `materials` filter) | the ground-up drafts |
| Currency-to-trigger migration | rule lines across content | rewrites lines that read or pay a material currency onto that currency's trigger event (2026-11-29, currencies off) |
| Card rules converter | Actions `rules` | moves legacy effect columns (verb, scale, bundles) into rule lines |
| Tag appliers | `tags` on Actions, Enemies, Rooms, Weapons / Armor, Modifications / PrefixMaterialQuality | the shared tag vocabulary |
| Mod-trade card generator | mod-trade rows in Actions | its catalog |
| Combo jingle generator | combo finisher sounds 1–7 | the combo step sample pitched up a major scale |
| Bot list miner | the rules bot's skill order and card lists (base or per card set) | smart-bot DUNGEONSIM runs |

### Card sets

A card set is a folder of data sets named by id. When active (`DF_CARD_SET` or the `cardSet` setting), its Actions and
SkillTrees replace the base, its ActionAliases map every retired card name to a set card (saves, starter tables, enemy
kits and skill nodes keep resolving), and its Modifications, ItemMods, EnemyPrefixes, RoomAffixes and EnemyAffixes add
to the base (a same-named row replaces or extends). Details: [card-sets.md](../04-cards/card-sets.md).

### In-game editors

Settings panels (developer build) edit content directly: Actions, Items, Item Affixes, Enemies, Material Builds, Flavor
Text, Appearance (colors), Text & Animation (delays, presets). Game Variables, Status Effects, Combat Tuning, Classes
and Item Generation write the active balance patch.

### Validation rules

| Rule | When | Checks |
|---|---|---|
| Rule lint (RULELINT) | on demand; fails on any error | every card, item line, base modifier, skill node, enemy, room and dungeon rule parses and is legal for its owner |
| Rule check (RULECHECK) | on draft lists | the same for drafts before they become content |
| Rule reference (RULEREF) | regenerated | the rule keyword reference, the owner × capability grid and the effect corpus; a stale copy fails the wiring checks |
| Card text | test run | each card's description states every value its rule lines use |
| Card behaviour | test run | each card swung through the real swing with a fixed die, condition on vs off |
| Card snapshot (CARDSNAP) | before / after an edit | which cards' behaviour or tooltip changed |
| Data validation | test run | actions, weapons, armor, enemies, rooms, dungeons, and references between sets |
| Sheet action rows | on PARSE | mechanics columns of spreadsheet actions |
| Actions load | every load | empty names and duplicates (warnings) |

## System flow

| Owns | Lifetime |
|---|---|
| sheet links, per-tab flags | shared links; local push settings and credentials |
| generator tables and drafts | design-time, versioned |

Reads: the spreadsheet, generator inputs, the active card set and balance patch (pull targets). Writes: content sets,
card sets, the active balance patch (CLASSES, VARIABLES pulls), the spreadsheet (push). Order for a content change:
author or generate → lint and check → snapshot compare → measure balance if numbers moved
([balance-pipeline.md](../10-tools/balance-pipeline.md)).

```mermaid
flowchart LR
    DESIGN["Design tables,<br/>drafts"] --> GEN["Generators"]
    GEN --> CONTENT[("Content sets")]
    GEN --> SETS[("Card sets")]
    SHEET[("Spreadsheet")] <--> CONTENT
    EDIT["Settings editors"] --> CONTENT
    CONTENT --> VAL["Validation rules"]
    SETS --> VAL
    VAL --> SHIP["Ships"]
```

## Data and knobs

| Data | Fields |
|---|---|
| Sheet links | `spreadsheetEditUrl`, `<tab>SheetUrl` for actions, weapons, modifications, armor, classPresentation, classActions, skillTrees, enemies, environments, dungeons, statBonuses, consumables, materialBuilds, charms, variables, flavor |
| Sheet push settings | `spreadsheetId`, `<tab>SheetTabName`, `push<Tab>Tab` flags (default on), `pushVariablesTab`, `pushFlavorTab`, `previewRowCount`, OAuth client and token locations |
| Switches | `DF_CARD_SET`, `cardSet`, `DF_GAMEDATA_DIR` (run checks against scratch data) |

## Connections

- What each set holds: [gamedata-catalog.md](gamedata-catalog.md).
- The rule language every rule field uses: [rule-anatomy.md](../03-rules/rule-anatomy.md),
  [rule-vocabulary.md](../03-rules/rule-vocabulary.md), [owners-and-rule-book.md](../03-rules/owners-and-rule-book.md).
- Card text style: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md); card sets: [card-sets.md](../04-cards/card-sets.md).
- Item data the builder writes: [item-generation.md](../06-items/item-generation.md),
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Balance values are patches, not content: [configuration-and-patches.md](configuration-and-patches.md).
