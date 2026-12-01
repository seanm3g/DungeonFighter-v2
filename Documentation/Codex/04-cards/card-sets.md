[Codex](../README.md) › [Cards](README.md) › Card sets

# Card sets

A card set is a folder of content that swaps the game's card catalog (and optionally its skill trees, gear lines and
enemy / room / dungeon lines) without touching the base files. It lets a redesign live beside the shipped content, be
played, linted and simulated, and be compared against the base with the same tools. Old card names keep resolving through
an alias table, so saves, starter tables, enemy kits, skill nodes and material converts still find a card.

**Zoom out:** [Cards](README.md) · **Zoom in:** [CARD_REDESIGN_2026-11-27.md](../../CARD_REDESIGN_2026-11-27.md), [GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md), [RULE_WIRING.md §1](../../RULE_WIRING.md) · **Related:** [card-data-model.md](card-data-model.md), [card-text-and-tooltips.md](card-text-and-tooltips.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../09-data-and-config/content-pipeline.md](../09-data-and-config/content-pipeline.md), [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **Content experiments without forks** (2026-11-27). A set is selected at runtime; the base catalog stays as it is, so
  sims can run both side by side.
- **Nothing breaks when a card is retired.** Every retired card name maps to the nearest card in the set
  (`ActionAliases.json`), so old saves and data that name cards load.
- **The catalog is replaced; the world is added to.** A set's Actions.json and SkillTrees.json replace the base ones; its
  gear lines, enemy prefixes, room affixes and dungeon lines are added to the base rows.
- **Archetypes first** (2026-11-29). The ground-up set is built from 12 archetypes, three per class, each a material branch
  with a heartbeat event; trees scale an archetype, general cards accent it
  ([RULE_TAXONOMY_2026-11-29.md](../../RULE_TAXONOMY_2026-11-29.md)).

## How it works

### Choosing a set

`CardSet.ActiveId` = env `DF_CARD_SET`, else `GameSettings.CardSet` (`cardSet` in GeneralSettings.json); empty or
`default` = no set. A named set whose folder is missing logs a warning and the base catalog loads.

```mermaid
flowchart LR
    ENV["DF_CARD_SET<br/>or cardSet setting"] --> ID["CardSet.ActiveId"]
    ID --> DIR["GameData/CardSets/id/"]
    DIR -->|"replaces"| A["Actions.json"]
    DIR -->|"replaces"| T["SkillTrees.json"]
    DIR -->|"aliases"| AL["ActionAliases.json"]
    DIR -->|"adds"| M["Modifications.json<br/>ItemMods.json"]
    DIR -->|"adds / merges"| W["EnemyPrefixes.json<br/>RoomAffixes.json<br/>EnemyAffixes.json"]
    DIR -->|"bot"| B["rules-bot.json"]
```

### What each file does

| File | Effect while the set is active | Read by |
|---|---|---|
| `Actions.json` | replaces the card catalog | `ActionLoader` (`CardSet.ActionsPath`) |
| `ActionAliases.json` | retired name → set card, on top of the built-in aliases | `ActionLoader.RegisterActionNameAliases` |
| `SkillTrees.json` | replaces the skill trees | `SkillTreesConfig.TryLoadFromGameDataFile` |
| `Modifications.json` | appends item line templates | `LootDataCache` |
| `ItemMods.json` | appends families whose name is free | `ItemModTable` |
| `EnemyPrefixes.json` | adds prefixes; a same-named row replaces the base one | `EnemyPrefixLoader` |
| `RoomAffixes.json` | adds room affixes; a same-named one appends its `enemyRules` / `heroRules` | `AffixDataLoader` |
| `EnemyAffixes.json` | each `dungeons` row appends its `heroRules` to the base theme (or adds the theme) | `AffixDataLoader` |
| `rules-bot.json` | the sim bot's card lists (and skill order, when given) | `PlaythroughRulesPolicy` |

Rules lines join with `CardSet.JoinRules` (`a; b`).

### Sets in the repo

| Set | Built by | Contents |
|---|---|---|
| `redesign-2026-11-27` | `Scripts/build-card-set.py` | 37 cards from CARD_REDESIGN_2026-11-27.md + 5 enemy-only cards (42 rows), 198 aliases, item reaction lines, bot lists |
| `groundup-2026-11-29` | `Scripts/build-groundup-set.py` from `Documentation/groundup/*.json` | 84 hero cards (12 per class, 12 hybrid, 24 general) + 5 enemy-only (89 rows), 198 aliases, 10 trees (4 class trees of 29 nodes, 6 hybrid trees), gear-line families with `materials` filters, enemy counters as prefixes, room lines, dungeon lines |

The ground-up set uses most of the rule language (ONMATERIAL, state events, tallies, FOE reads, MUTE, THEN, rooms and
dungeons) and is not balanced: RULE_WIRING records L13 clear 27–55% by class against about 50% on the base set. RULELINT
reports 0 errors and 0 warnings on it.

### Build scripts

| Script | Does |
|---|---|
| `Scripts/build-card-set.py` | writes the redesign set (cards as tuples: name, owner, role, tier, rules, body, description); role bodies: setup 70% / 0.70, sequence 60% / 0.70, payoff 130% / 1.40; also defines the enemy-only cards both sets keep |
| `Scripts/build-groundup-set.py` | writes the ground-up set: cards, aliases (each old name to its nearest new card), trees, gear lines, bot lists, enemy / room / dungeon rows; warns when a description lacks a value from its rules (`missing_numbers`) |
| `Scripts/groundup-gen-*.py` | generate the ground-up drafts and the design doc |
| `Scripts/convert-card-rules.py` | one-time move of card effect columns into `rules` (2026-11-24) |
| `Scripts/rules-bot-mine.py ... --actions-only --out GameData/CardSets/<id>/rules-bot.json` | mines a set's bot card lists from smart-bot shards |

Drafts are checked before a build with `DF.exe RULECHECK Documentation/groundup/<file>.json`
([../03-rules/rule-tooling.md](../03-rules/rule-tooling.md)).

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/CardSet.cs` | `ActiveId`, `ActionsPath`, `FilePath(name)`, `Overlay<T>(name)`, `Aliases`, `JoinRules` |
| `Code/Game/GameSettings.cs` | `CardSet` setting |
| `Code/Data/ActionLoader.cs` | loads the set's catalog, merges aliases, drops aliases whose both ends are missing |
| `Code/Config/SkillTreesConfig.cs`, `Code/Data/LootDataCache.cs`, `Code/Data/ItemGeneration/ItemModTable.cs`, `Code/Data/EnemyPrefixLoader.cs`, `Code/Data/AffixDataLoader.cs` | the overlay readers |
| `Code/Game/Tuning/PlaythroughRulesPolicy.cs` | the set's `rules-bot.json` |
| `Code/Combat/Rules/RuleLint.cs` | lints the set's copies too |

**Extension point: a new set.** Write a folder under `GameData/CardSets/<id>/` with at least `Actions.json` and
`ActionAliases.json` (every card name in the base catalog should map to a set card), add the optional files, then run
`DF_CARD_SET=<id> DF.exe RULELINT` and `DF.exe CARDSNAP`. A loader that should read the set needs a
`CardSet.FilePath` / `Overlay` call.

## Data and knobs

- `DF_CARD_SET` (env) / `cardSet` (GeneralSettings.json, gitignored, per machine).
- `GameData/CardSets/<id>/` as above. Base-content unit tests check base card and node names, so they do not apply to a
  set (RULE_WIRING §12).

## Connections

- The catalog it replaces: [card-data-model.md](card-data-model.md).
- Trees it can replace: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md); gear lines it adds:
  [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md); enemy / room / dungeon lines:
  [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Sims and bots on a set: [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).

## Loose ends

- The local `GameData/GeneralSettings.json` has `"cardSet": "groundup-2026-11-29"`, so the game on this machine runs the
  unbalanced ground-up set by default. The file is gitignored; other checkouts run the base catalog.
- `Scripts/build-groundup-set.py`'s docstring says enemy counters and room / dungeon lines "are not written here"; its
  `build_world` does write `EnemyPrefixes.json`, `RoomAffixes.json` and `EnemyAffixes.json`.
- `CardSet`'s class summary lists only Actions.json and ActionAliases.json; sets also carry trees, gear lines, world rows
  and bot lists.
- CLAUDE.md names only the redesign set as built; the ground-up set is the newer one.
