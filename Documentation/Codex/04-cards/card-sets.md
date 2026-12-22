[Codex](../README.md) › [Cards](README.md) › Card sets

# Card sets

A card set is a content overlay: a named bundle of data that swaps the card catalog (and optionally the skill trees) and
adds gear lines and enemy / room / dungeon lines on top of the base data. It lets a redesign live beside the shipped
content and be played, validated and simulated against it. Old card names keep resolving through an alias table, so
saves, starter tables, enemy kits, skill nodes and material converts still find a card.

**Zoom out:** [Cards](README.md) · **Related:** [card-data-model.md](card-data-model.md), [card-text-and-tooltips.md](card-text-and-tooltips.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../09-data-and-config/content-pipeline.md](../09-data-and-config/content-pipeline.md), [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **Content experiments without forks** (2026-11-27). A set is chosen at run start; the base data stays as it is, so sims
  can run both side by side.
- **Nothing breaks when a card is retired.** Every retired card name maps to the nearest card in the set.
- **The catalog is replaced; the world is added to.** A set's Actions and SkillTrees replace the base ones; its gear
  lines, enemy prefixes, room affixes and dungeon lines are added to the base rows.
- **Archetypes first** (2026-11-29). The ground-up set is built from 12 archetypes, three per class, each a material branch
  with a heartbeat event; class trees scale an archetype, general cards accent it.

## How it works

### Choosing a set

The run's set comes from the `DF_CARD_SET` environment value, else the active balance patch's
`cardSet` ([configuration and patches](../09-data-and-config/configuration-and-patches.md#patches-that-fix-the-card-set)),
else the local `cardSet` setting, else the shipped
default (`defaultCardSet` in the shipped defaults, `groundup-2026-11-29` since 2026-12-02). `default` means the base
data. A named set that does not exist falls back to the base data with a warning. A fresh install therefore plays the
ground-up set, the one the game is designed and balanced on.

### What a set may carry, and how each file merges

| Set file | Merge | Effect |
|---|---|---|
| Actions | replace | the whole card catalog |
| ActionAliases | add | retired name → set card, on top of the built-in renames |
| SkillTrees | replace | the skill trees and their node lines |
| Modifications | append | item-line templates |
| ItemMods | append if new | a family joins only if no base family has its name; families may carry a `materials` filter |
| EnemyPrefixes | add / replace by name | a same-named prefix replaces the base row |
| RoomAffixes | add / append by name | a same-named affix appends its `enemyRules` / `heroRules` (`a; b`) |
| EnemyAffixes (`dungeons`) | append by theme | each row appends its `heroRules` to the base dungeon theme, or adds the theme |
| rules-bot | replace | the sim bot's card lists (and skill order, when given) |
| any base data file named in the manifest's `replaces` | replace whole | every loader reads the set's copy in place of the base file; it is not added to as well |

### The set manifest

A set may carry a manifest (`set.json`, 2026-12-07) that strips the game down further:

| Field | Default | Effect |
|---|---|---|
| `replaces` | none | base data files the set swaps out whole (any data file except the local settings, the shipped defaults, the patch profile and the manifest itself) |
| `featuresOff` | none | enemy and room features switched off for the set, the same keys the sim tools switch off: `region`, `dungeon`, `prefix`, `room`, `terrain`, `wander`, `demon`, `kits`, or `all` |
| `hazards` | true | false: room environmental hazards never act |
| `roomSearch` | true | false: no post-fight room search, so no consumables |
| `gearActions` | true | false: gear never rolls cards; cards come only from the starting weapon and the skill trees |

```mermaid
flowchart LR
    SEL["Set id<br/>env or local setting"] --> SET["Set data"]
    BASE["Base data"] --> MERGE["Merge per file"]
    SET --> MERGE
    MERGE -->|"replaced"| CARDS["Card catalog,<br/>skill trees"]
    MERGE -->|"appended"| LINES["Item-line templates<br/>and families"]
    MERGE -->|"added / joined"| WORLD["Enemy prefixes,<br/>room affixes, dungeon lines"]
    MERGE -->|"aliases"| NAMES["Name lookup"]
```

### Shipped sets

| Set | Contents |
|---|---|
| (base) | 221 cards, the base skill trees, item lines and world data |
| `redesign-2026-11-27` | 37 redesigned cards + 5 enemy-only cards (42 rows), 198 aliases, item reaction lines, bot card lists |
| `groundup-2026-11-29` | 84 hero cards (12 per class, 12 hybrid, 24 general) + 5 enemy-only (89 rows), 198 aliases, 10 skill trees (4 class trees of 33 nodes, 6 hybrid trees of 9; 186 nodes), gear-line families with `materials` filters, 30 enemy counters as prefixes, 3 room lines, 3 dungeon lines on 12 themes, bot card lists |
| `minimal-2026-12-07` | minimal mode: 4 classes × 5 cards (a starter plus apply, scale, sequence and cash cards on one status each: Barbarian Rattle, Warrior Temp HP, Rogue Bleed, Wizard Focus) + 6 enemy-only cards; 4 class trees of 7 nodes (the four class cards and three attribute steps, tier gates 1 / 4 / 9 class points); 3 dungeons (Haunted Crypt, Fire Temple, The Den; L1–20) with one enemy each (Ghoul, Temple Knight, Cursed Bear); its manifest replaces Dungeons, Enemies, EnemyAffixes, EnemyPrefixes, RoomAffixes, Regions, Rooms, Weapons, Armor, Modifications, ItemMods and MaterialBuilds, switches every enemy and room feature off, and turns hazards, room search and gear cards off. Not balanced; not the shipped default |

The redesign set gives each role a body: setup 70% damage / 0.70 speed, sequence 60% / 0.70, payoff 130% / 1.40. Both
sets keep the same five enemy-only cards (swarm and jam cards).

The ground-up set uses most of the rule language (ONMATERIAL, state events, tallies, FOE reads, MUTE, THEN, rooms and
dungeons). It validates clean (0 errors, 0 warnings) and is the set the balance patches are measured on: with `bal-v96`
the L13 dungeon clear rate is about 72% and L18 about 70% (targets 73 / 68), and the class spread is about 3 points at
L13 and 5 at L18.

The 2026-12-03 class-parity pass changed set content: SHOVE applies Rattle 2 (was 1), SPARK adds Focus 2 (was 1), FEINT
JAB's speed is 0.6 (was 0.5; every core card is now 0.6), and the class trees moved defense earlier
([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)).

### The ground-up template

| Part | Per class |
|---|---|
| Starting kit | one plain hit only (BRUTE SWING 160% / 1.40, LONG CUT 150% / 1.30, GUT STAB 150% / 1.20, ARCANE BLAST 150% / 1.30) |
| First card found | the class's `firstcard` card (CRUSH, STRIKE, STAB, BOLT): the hero's first drop that carries an action carries it, later drops roll normally |
| Class cards | 12, spread over the three archetypes |
| Class tree | 33 nodes: Core, three material branches, Rite |
| Gear | 5 lines per material, firing on ONMATERIAL |
| Enemy counters | 2 per archetype |

The archetypes and their heartbeat events:

| Class | Archetypes (material: event) |
|---|---|
| Barbarian | Wrath (Bone: ONTAKEHIT), Executioner (Iron: ONHEALTHTHRESHOLD), Victor (Steel: ONCOMBOEND) |
| Warrior | Cadence (Bronze: ONTURN), Bulwark (Gold: ONSLOW), Flow (Mithril: ONCONSECUTIVEATTACK) |
| Rogue | Precision (Glass: ONCRITICAL), Shade (Shadow: ONATTACK), Bounty (Obsidian: ONKILL) |
| Wizard | Weave (Willow: ONCOMBO), Lens (Silver: ONFOCUS), Sigil (Crystal: ONCONNECT) |

Hybrids (Warbrute, Ravager, Ragecaller, Duelist, Spellblade, Hexblade) each join one archetype of each parent class.

### Authoring a set

The redesign set was generated from content tables. The ground-up set was first generated from content drafts (one entry
per card, node, gear line, counter, room or dungeon line); since 2026-12-03 its shipped data is the source of truth and
is edited by hand. A set is validated with RULELINT under that set
([../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md#design-intent)), and a card-text check flags any card
whose description lacks a value from its rules ([card-text-and-tooltips.md](card-text-and-tooltips.md)).

## System flow

| State | Lifetime |
|---|---|
| Active set id | per run (read at load) |
| Merged catalog, trees, item lines, world rows | per run; reloaded with the data |

Reads: the set id, the base data, the set's files. Writes: the merged data every content system loads. Raises no events.
Base-content checks that name base cards and nodes do not apply under a set.

```mermaid
flowchart LR
    ID["Set id"] --> LOAD["Content load"]
    LOAD --> CAT["Card catalog"]
    LOAD --> TREES["Skill trees"]
    LOAD --> ITEMS["Item lines"]
    LOAD --> WORLD["Enemies, rooms, dungeons"]
    LOAD --> BOT["Sim bot card lists"]
```

## Data and knobs

- `DF_CARD_SET` (environment), `cardSet` (local settings), `defaultCardSet` (shipped defaults: `groundup-2026-11-29`).
- Set files: Actions, ActionAliases, SkillTrees, Modifications, ItemMods, EnemyPrefixes, RoomAffixes, EnemyAffixes,
  rules-bot (all optional except Actions and ActionAliases), plus any base file the manifest replaces.
- Manifest `set.json`: `replaces`, `featuresOff`, `hazards`, `roomSearch`, `gearActions` (above).

## Connections

- The catalog a set replaces: [card-data-model.md](card-data-model.md).
- Trees: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md); gear lines:
  [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md); materials:
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md).
- Enemy, room and dungeon lines: [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Content data and settings: [../09-data-and-config/gamedata-catalog.md](../09-data-and-config/gamedata-catalog.md),
  [../09-data-and-config/content-pipeline.md](../09-data-and-config/content-pipeline.md); sims on a set:
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).
