# Demon Fighter Codex

The game's systems and the information that flows between them, from one page down to every rule. It is the
reference for the rewrite: engine- and language-agnostic, and it describes the game as it behaves today. Designers read
it for what each system is for, its rules and its levers in data; engineers read it for what each system owns, reads,
produces and when.

Demon Fighter is the player-facing name (the code and repository keep DungeonFighter). The codex describes the current build as of 2026-11-30 and is refreshed nightly.

**How to read it:** this page (L0) → a section (L1) → a subsystem page (L2). Every subsystem page has the same parts:
design intent, how it works, system flow, data and knobs, connections. Layout and writing rules:
[CONVENTIONS.md](CONVENTIONS.md). Terms: [GLOSSARY.md](GLOSSARY.md).

## What the game is

An autobattler dungeon crawler. The player builds a hero (gear, cards on the strip, skill nodes), picks a dungeon, and
watches the build play out. Inside a dungeon a fight takes no input; between rooms the hero may continue or leave. The
build is the game.

A fight is a series of swings. Each swing rolls a d20: a miss ends the streak, a hit lands the current card, a combo
roll advances down the strip to the next card, a crit hits harder. Long streaks down a long strip are the fantasy.
Everything else (items, skills, materials, statuses, enemy affixes, rooms) feeds or fights that streak through one
shared rule language.

### The four pillars

Every mechanic, screen and line of text is tested against them.

| # | Pillar | Test |
|---|---|---|
| P1 | The streak is the fantasy | Does it make a streak longer, shorter or more dramatic, or help you see one? |
| P2 | Decisions live in gear, actions and dungeon choice; builds and enemies mirror each other | Can the player see it before committing? Does the enemy side use the same word? |
| P3 | Expressive combat | When it happens, can the game say who caused it and why in one line? |
| P4 | Funny or interesting things happen | Can it produce a moment worth retelling? |

Standing design rules that cut across sections:

- **One rule language.** Cards, items, skill nodes, materials, enemies, rooms and dungeons all write effects as rule
  lines (`EVENT [gates] [IF ...] -> VERB ...`) that run in one engine. New content uses existing verbs and stores before
  any new system is added. See [03-rules](03-rules/README.md).
- **Archetype-first content.** 12 archetypes, three per class, each a class material branch (Wrath / Bone, Cadence /
  Bronze, Precision / Glass, Weave / Willow, ...). Trees scale an archetype; general cards and gear accent it.
  See [05-heroes](05-heroes/README.md).
- **Materials are triggers.** A piece's material decides *when* its lines fire (`ONMATERIAL`); its base modifier
  decides *what* happens. Material currencies were removed (2026-12-03). See [materials and sets](06-items/materials-and-sets.md).
- **No hidden class scalers.** Class parity comes from visible content, not multipliers.
- **Balance on real dungeons.** Judged by dungeon clear rate and fight length in headless sims, never single-fight win
  rate; current scope L1-20. See [balance pipeline](10-tools/balance-pipeline.md).

## The loop

```mermaid
flowchart LR
    MM["Main menu"] --> CC["Create hero<br/>pick weapon"]
    CC --> DS["Dungeon select"]
    DS --> RM["Room"]
    RM --> FT["Fight<br/>(no input)"]
    FT -->|won| RW["Room cleared"]
    RW -->|"continue"| RM
    RW -->|"leave"| AD
    RW -->|"last room"| CL["Clear: loot, XP,<br/>full heal"]
    FT -->|died| DE["Death record"]
    CL --> AD["Adjust build<br/>gear · strip · skills"]
    AD --> DS
```

Owned by [01-game-flow](01-game-flow/README.md).

## Systems map

```mermaid
flowchart TB
    subgraph BUILD["The build (decided before the dungeon)"]
        HERO["05 Heroes<br/>attributes · classes · skill trees"]
        ITEMS["06 Items<br/>generation · modifiers · materials · sets"]
        CARDS["04 Cards<br/>actions · card sets · verbs · cadence"]
    end
    subgraph RUN["The run"]
        FLOW["01 Game flow<br/>states · dungeon run · saves"]
        WORLD["07 World<br/>enemies · affixes · dungeons · rooms"]
        COMBAT["02 Combat<br/>swing · dice · strip · damage · statuses"]
    end
    RULES["03 Rules<br/>one language · rule book · events · engine"]
    UI["08 UI<br/>screens · color and text · combat display"]
    DATA["09 Data and config<br/>data sets · patches · content pipeline"]
    TOOLS["10 Tools<br/>balance · headless sims and bots · MCP"]

    HERO -->|"rule lines, attributes"| RULES
    ITEMS -->|"rule lines, stats"| RULES
    CARDS -->|"card rules, bodies"| RULES
    WORLD -->|"enemy and room lines"| RULES
    RULES <-->|"events · effects"| COMBAT
    FLOW -->|"room, enemies"| WORLD
    FLOW -->|"start fight"| COMBAT
    COMBAT -->|"swing results, log beats"| UI
    FLOW -->|"screen state"| UI
    DATA --> HERO
    DATA --> ITEMS
    DATA --> CARDS
    DATA --> WORLD
    TOOLS -->|"drive headless"| FLOW
    TOOLS -->|"patch overlays"| DATA
    ITEMS -.->|"loot after a clear"| FLOW
```

Content owners (heroes, items, cards, world) write rule lines; the rule engine runs them on combat events; combat
raises the events and resolves the swings; game flow strings fights into dungeons; the UI shows it; data and patches
feed every owner; tools run the same game headless to measure balance.

## Sections

| # | Section | Covers | Pages |
|---|---|---|---|
| 01 | [Game flow](01-game-flow/README.md) | game states, the dungeon run, XP and levels, healing, death, saves | [state machine](01-game-flow/state-machine.md) · [dungeon run](01-game-flow/dungeon-run.md) · [progression and saves](01-game-flow/progression-and-saves.md) |
| 02 | [Combat](02-combat/README.md) | turn order and the swing, the d20 and its bands, the combo strip, damage and defense, statuses and stores, the combat log | [turn and swing](02-combat/turn-and-swing.md) · [dice and rolls](02-combat/dice-and-rolls.md) · [combo strip](02-combat/combo-strip.md) · [damage and defense](02-combat/damage-and-defense.md) · [statuses and stores](02-combat/statuses-and-stores.md) · [combat log and narrative](02-combat/combat-log-and-narrative.md) |
| 03 | [Rules](03-rules/README.md) | the rule language every owner writes in, its full vocabulary, the rule book, events, resolution and chains | [rule anatomy](03-rules/rule-anatomy.md) · [rule vocabulary](03-rules/rule-vocabulary.md) · [owners and rule book](03-rules/owners-and-rule-book.md) · [events and resolution](03-rules/events-and-resolution.md) |
| 04 | [Cards](04-cards/README.md) | the card record, gear action pools, card sets, verbs and cadence timing, card text and tooltips | [card data model](04-cards/card-data-model.md) · [card sets](04-cards/card-sets.md) · [verbs and cadence](04-cards/verbs-and-cadence.md) · [card text and tooltips](04-cards/card-text-and-tooltips.md) |
| 05 | [Heroes](05-heroes/README.md) | the combatant model, attributes and classes, archetypes, skill trees | [character model](05-heroes/character-model.md) · [attributes and classes](05-heroes/attributes-and-classes.md) · [skill trees](05-heroes/skill-trees.md) |
| 06 | [Items](06-items/README.md) | the 12-step item roll, base modifiers and mod lines, materials and sets, equipment and inventory | [item generation](06-items/item-generation.md) · [base modifiers and lines](06-items/base-modifiers-and-lines.md) · [affix keywords](06-items/affix-keywords.md) · [materials and sets](06-items/materials-and-sets.md) · [equipment and inventory](06-items/equipment-and-inventory.md) |
| 07 | [World](07-world/README.md) | enemies and their kits, prefixes and affixes, the Demon, dungeons, regions and rooms, hazards and travel | [enemies](07-world/enemies.md) · [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) · [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) · [environment and travel](07-world/environment-and-travel.md) |
| 08 | [UI](08-ui/README.md) | screens, layout and input, the color and text system, the combat display | [screens and input](08-ui/screens-and-input.md) · [color and text](08-ui/color-and-text.md) · [combat display](08-ui/combat-display.md) |
| 09 | [Data and config](09-data-and-config/README.md) | every data set, configuration and balance patches, how content gets into data | [data catalog](09-data-and-config/gamedata-catalog.md) · [configuration and patches](09-data-and-config/configuration-and-patches.md) · [content pipeline](09-data-and-config/content-pipeline.md) |
| 10 | [Tools](10-tools/README.md) | the balance method, headless modes and bots, the MCP server | [balance pipeline](10-tools/balance-pipeline.md) · [simulation and bots](10-tools/simulation-and-bots.md) · [MCP server](10-tools/mcp-server.md) |
| 11 | [On-chain](11-onchain/README.md) | the port contract for the Solana / MagicBlock build: determinism, randomness and VRF seeding, the engine's integer math, numbers and rounding, state and accounts | [determinism contract](11-onchain/determinism-contract.md) · [randomness](11-onchain/randomness.md) · [integer math](11-onchain/integer-math.md) · [numbers and rounding](11-onchain/numbers-and-rounding.md) · [state and accounts](11-onchain/state-and-accounts.md) |

## Data at a glance

| Area | Data sets |
|---|---|
| Game flow | hero saves, death records, Dungeons |
| Combat | text delay timing, `combat.*` knobs |
| Rules | `rules` / `crossWire` / `modifier` fields across every content data set |
| Cards | Actions, card sets |
| Heroes | SkillTrees, Conversions |
| Items | Weapons, Armor, ItemMods, Modifications, RarityTable, TierDistribution, MaterialBuilds, StartingGear |
| World | Enemies, EnemyActions, EnemyPrefixes, EnemyAffixes, Regions, Rooms, RoomAffixes, EnvironmentalActions, TravelEvents |
| UI | color codes, color templates, keyword color groups, UI configuration |
| Config | general settings, active patch profile, balance patches |
| Tools | tuning profiles (bot priorities, balance targets), tuning run outputs |
