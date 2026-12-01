# DungeonFighter Codex

The structure of the whole game, from one page down to every wire. Use it as the design guide (what each system is
for, its rules, the decisions behind it, the levers in data) and as the architecture reference (where it lives in code,
who owns what, how data flows, where to extend it).

Player-facing name: **Demon Fighter**. Code, assembly and repo: DungeonFighter (`DF.exe`, namespace `RPGGame`).
State of the codex: written 2026-11-30 against branch `v48-redesign-2`.

**How to read it:** this page (L0) → a section README (L1) → a subsystem page (L2) → the exhaustive wiring guides
(L3). Every page carries a design lens first and an architecture lens second. Layout and writing rules:
[CONVENTIONS.md](CONVENTIONS.md). Terms: [GLOSSARY.md](GLOSSARY.md).

## What the game is

An autobattler dungeon crawler. The player builds a hero (gear, cards on the strip, skill nodes), picks a dungeon, and
watches the build play out. After dungeon select nothing in a fight takes input; the only in-dungeon choice is whether
to leave at the halfway point. The build is the game.

A fight is a series of swings. Each swing rolls a d20: a miss ends the streak, a hit lands the current card, a combo
roll advances down the strip to the next card, a crit hits harder. Long streaks down a long strip are the fantasy.
Everything else (items, skills, materials, statuses, enemy affixes, rooms) feeds or fights that streak through one
shared rule language.

### The four pillars

From [CORE_DESIGN_PASS_2026-11-17.md](../CORE_DESIGN_PASS_2026-11-17.md); every mechanic, screen and line of text is
tested against them.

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
  decides *what* happens. Material currencies are switched off. See [06-items/materials-and-sets.md](06-items/materials-and-sets.md).
- **No hidden class scalers.** Class parity comes from visible content, not multipliers (2026-11-30).
- **Balance on real dungeons.** Judged by dungeon clear rate and fight length in headless sims, never single-fight win
  rate; current scope L1-20. See [10-tools/balance-pipeline.md](10-tools/balance-pipeline.md).

## The loop

```mermaid
flowchart LR
    MM["Main menu"] --> CC["Create hero<br/>pick weapon"]
    CC --> DS["Dungeon select<br/>(the matchup)"]
    DS --> RM["Room"]
    RM --> FT["Fight<br/>(no input)"]
    FT -->|won| RW["Room cleared"]
    RW -->|"halfway: stay or leave"| RM
    RW -->|"last room"| CL["Clear: loot, XP,<br/>level up, full heal"]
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
    UI["08 UI<br/>rendering · screens · color · combat display"]
    DATA["09 Data and config<br/>GameData · patches · content pipeline"]
    TOOLS["10 Tools<br/>balance · sims and bots · MCP · tests · labs"]

    HERO --> RULES
    ITEMS --> RULES
    CARDS --> RULES
    WORLD --> RULES
    RULES <--> COMBAT
    FLOW --> WORLD
    FLOW --> COMBAT
    COMBAT --> UI
    FLOW --> UI
    DATA --> HERO
    DATA --> ITEMS
    DATA --> CARDS
    DATA --> WORLD
    TOOLS --> FLOW
    TOOLS --> DATA
    ITEMS -.->|"loot after a clear"| FLOW
```

How to read it: content owners (heroes, items, cards, world) write rule lines; the rule engine runs them on combat
events; combat raises the events and resolves the swings; game flow strings fights into dungeons; the UI shows it;
data and patches feed every owner; tools run the same game headless to measure balance.

## Sections

| # | Section | Covers | Pages |
|---|---|---|---|
| 01 | [Game flow](01-game-flow/README.md) | entry point, state machine, the dungeon run, XP and levels, healing rules, death, saves | [state machine](01-game-flow/state-machine.md) · [dungeon run](01-game-flow/dungeon-run.md) · [progression and saves](01-game-flow/progression-and-saves.md) |
| 02 | [Combat](02-combat/README.md) | turn order and the swing pipeline, the d20 and its bands, the combo strip, damage and defense, statuses and stores, the combat log | [turn and swing](02-combat/turn-and-swing.md) · [dice and rolls](02-combat/dice-and-rolls.md) · [combo strip](02-combat/combo-strip.md) · [damage and defense](02-combat/damage-and-defense.md) · [statuses and stores](02-combat/statuses-and-stores.md) · [combat log and narrative](02-combat/combat-log-and-narrative.md) |
| 03 | [Rules](03-rules/README.md) | the rule language every owner writes in, the rule book, events, resolution order and chains, rule tooling | [rule anatomy](03-rules/rule-anatomy.md) · [owners and rule book](03-rules/owners-and-rule-book.md) · [events and resolution](03-rules/events-and-resolution.md) · [rule tooling](03-rules/rule-tooling.md) |
| 04 | [Cards](04-cards/README.md) | the action model, gear action pools, card sets, verbs and cadence timing, card text and tooltips | [card data model](04-cards/card-data-model.md) · [card sets](04-cards/card-sets.md) · [verbs and cadence](04-cards/verbs-and-cadence.md) · [card text and tooltips](04-cards/card-text-and-tooltips.md) |
| 05 | [Heroes](05-heroes/README.md) | the Actor / Character model, attributes and classes, archetypes, skill trees | [character model](05-heroes/character-model.md) · [attributes and classes](05-heroes/attributes-and-classes.md) · [skill trees](05-heroes/skill-trees.md) |
| 06 | [Items](06-items/README.md) | the 12-step item roll, base modifiers and mod lines, materials and sets, equipment and inventory | [item generation](06-items/item-generation.md) · [base modifiers and lines](06-items/base-modifiers-and-lines.md) · [materials and sets](06-items/materials-and-sets.md) · [equipment and inventory](06-items/equipment-and-inventory.md) |
| 07 | [World](07-world/README.md) | enemies and their kits, prefixes and affixes, the Demon, dungeons, regions and rooms, hazards and travel | [enemies](07-world/enemies.md) · [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) · [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) · [environment and travel](07-world/environment-and-travel.md) |
| 08 | [UI](08-ui/README.md) | Avalonia rendering and layout, screens and input, the color and text system, the combat display | [rendering and layout](08-ui/rendering-and-layout.md) · [screens and input](08-ui/screens-and-input.md) · [color and text](08-ui/color-and-text.md) · [combat display](08-ui/combat-display.md) |
| 09 | [Data and config](09-data-and-config/README.md) | every GameData file, configuration and balance patches, how content is generated and imported | [GameData catalog](09-data-and-config/gamedata-catalog.md) · [configuration and patches](09-data-and-config/configuration-and-patches.md) · [content pipeline](09-data-and-config/content-pipeline.md) |
| 10 | [Tools](10-tools/README.md) | the balance pipeline, headless sims and bots, the MCP server, tests, developer labs | [balance pipeline](10-tools/balance-pipeline.md) · [simulation and bots](10-tools/simulation-and-bots.md) · [MCP server](10-tools/mcp-server.md) · [testing](10-tools/testing.md) · [labs](10-tools/labs.md) |

## Deep references (L3)

The exhaustive guides the L2 pages zoom into. They stay where they are in `Documentation/`.

| Doc | What | Zoomed into from |
|---|---|---|
| [RULE_WIRING.md](../RULE_WIRING.md) | every keyword of the rule language, owners, resolution, recipes | [03-rules](03-rules/README.md) |
| [RULES_REFERENCE.md](../RULES_REFERENCE.md) · [RULE_GRID.md](../RULE_GRID.md) · [RULE_CORPUS.md](../RULE_CORPUS.md) | generated from code by `DF.exe RULEREF` | [rule tooling](03-rules/rule-tooling.md) |
| [ITEM_GENERATION_WIRING.md](../ITEM_GENERATION_WIRING.md) | every step of an item roll, data and knobs | [item generation](06-items/item-generation.md) |
| [BASE_MODIFIERS_2026-11-17.md](../BASE_MODIFIERS_2026-11-17.md) | base modifier tiers | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| [CADENCE_TIMING_2026-11-15.md](../CADENCE_TIMING_2026-11-15.md) | TURN / ACTION grants and timing shapes | [verbs and cadence](04-cards/verbs-and-cadence.md) |
| [COMBO_SLOT_RISE_2026-11-15.md](../COMBO_SLOT_RISE_2026-11-15.md) | combo threshold rise per slot | [combo strip](02-combat/combo-strip.md) |
| [CARD_TEXT_STYLE.md](../CARD_TEXT_STYLE.md) | how card descriptions are written | [card text and tooltips](04-cards/card-text-and-tooltips.md) |
| [GROUND_UP_CONTENT_2026-11-29.md](../GROUND_UP_CONTENT_2026-11-29.md) | the archetype content set | [card sets](04-cards/card-sets.md), [attributes and classes](05-heroes/attributes-and-classes.md) |
| [ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md) | enemy and room affixes | [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) |
| [BALANCE_PROCESS.md](../BALANCE_PROCESS.md) | the balance loop | [balance pipeline](10-tools/balance-pipeline.md) |
| [CORE_DESIGN_PASS_2026-11-17.md](../CORE_DESIGN_PASS_2026-11-17.md) | the pillars and the phase-by-phase design decisions | this page |

Older overview docs ([ARCHITECTURE.md](../ARCHITECTURE.md), [QUICK_REFERENCE.md](../QUICK_REFERENCE.md)) predate the
codex and are partly stale; where they disagree with a codex page, the codex page was checked against the code.

## Code and data at a glance

| Area | Code | Data |
|---|---|---|
| Game flow | `Code/Game/` (Game, GameInitializer, GameStateManager, Dungeon, Handlers, Progression), `Code/Entity/Save/` | `character_*_save.json`, Dungeons.json |
| Combat | `Code/Combat/` (CombatManager, Calculators, Effects, Turn, Sequence), `Code/Actions/` | CombatDelayConfig.json, `combat.*` knobs |
| Rules | `Code/Combat/Rules/`, `Code/Combat/CrossWires.cs`, `Code/Combat/Events/` | `rules` / `crossWire` / `modifier` columns across GameData |
| Cards | `Code/Actions/`, `Code/Data/ActionModel/`, `Code/Combat/Verbs/`, `Code/Data/CardSet.cs` | Actions.json, CardSets/ |
| Heroes | `Code/Entity/` (Actor, Character, CharacterFacade, managers), `Code/Game/SkillTree/` | SkillTrees.json, Conversions.json |
| Items | `Code/Items/`, `Code/Data/ItemGeneration/`, `Code/Data/LootGenerator.cs` | Weapons.json, Armor.json, ItemMods.json, Modifications.json, RarityTable.json, MaterialBuilds.json |
| World | `Code/World/`, `Code/Data/Enemy/`, `Code/Config/Enemy/` | Enemies.json, EnemyActions.json, EnemyPrefixes.json, EnemyAffixes.json, Regions.json, Rooms.json, RoomAffixes.json |
| UI | `Code/UI/` (Avalonia, ColorSystem, BlockDisplay, Spacing) | ColorCodes.json, ColorTemplates.json, UIConfiguration.json |
| Config | `Code/Config/`, `GameConfiguration.Instance` | GeneralSettings.json, PatchProfile.json, Patches/ |
| Tools | `Code/Game/Tuning/`, `Code/MCP/`, `Code/Tests/`, `Scripts/` | TuningProfiles/, TuningRuns/ |
