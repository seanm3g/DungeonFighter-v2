[Codex](../README.md) › World

# World

The world is everything the hero fights through: 20 regions that cycle Forest, Water, Fire and Air every 5 levels; 12
dungeon themes with three authored rooms each; 128 enemies whose actions run 15 mechanic templates; the affixes and
prefixes that give a region, a dungeon and its Demon their identity; rooms with hazards, terrain and a rolled affix; and
travel between regions. It is data-first: almost every lever is a field in a data set, and enemies, rooms and dungeons
can carry lines in the same rule language as cards and items.

```mermaid
flowchart LR
    REG["Regions<br/>(5-level bands)"] -->|"linked themes, band"| DUN["Dungeon generator"]
    DUN -->|"theme, level"| ROOM["Rooms"]
    ROOM -->|"tags, hazards, room affix"| ENV["Hazards and exploration"]
    ROOM -->|"enemy list, Lair / Haunted / Crowded"| EN["Enemies"]
    REG -->|"element family, rank"| AFX["Affixes and prefixes"]
    DUN -->|"signature kit, affix, material"| AFX
    AFX -->|"levers, rule lines"| EN
    EN -->|"last room"| DEMON["Boss / Demon"]
    REG --> TRAV["Region travel"]
    TRAV -->|"current region"| REG
    EN -->|"fighters, rule books"| COMBAT["Combat and rules"]
    ENV -->|"statuses, room turns"| COMBAT
```

| Page | Covers |
|---|---|
| [enemies.md](enemies.md) | The enemy fighter: Enemies data, identity mode (tempo, HP and damage curves, calibration), the 15 mechanic templates, packs, status affinities, rewards, boss merge |
| [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md) | Region families, dungeon identities, spawn prefixes, the Demon and its phase, enemy rule lines and the archetype counters |
| [dungeons-regions-rooms.md](dungeons-regions-rooms.md) | Regions, dungeon offer, dungeon generation, rooms and tags, rolled room affixes, room and dungeon rule words, the map |
| [environment-and-travel.md](environment-and-travel.md) | Hazards as a third side, exploration and search, region travel and road events, the walk to a dungeon |

## Key design decisions

- 2026-10-12: enemy flavor actions run 15 mechanic templates (`enemySystem.actionKits`); kits change how a fight is
  lost, not how often.
- Identity mode: every enemy starts from the same reference HP and damage; tempo and archetype trade speed against hit
  size, and a per-enemy calibration evens out the rest, so per-level threat stays flat.
- 2026-11-12: every enemy and room has a home identity; 90% of rolls stay home, 10% wander. Region families scale with
  the region pass, Rare enemies add the dungeon affix, and the final boss becomes the dungeon's Demon. No new combat
  mechanics: every affix is an existing lever.
- 2026-11-12: prefixes gain effects and tag affinities; one rolled room affix at 40%; terrain tags take effect.
- 2026-11-20: enemy trigger affixes and room start statuses run as rules on the one rule engine.
- 2026-11-28 / 11-29: enemies, rooms and dungeons take written rule lines; rules gain room and dungeon keys,
  conditions, events and verbs.
- 2026-11-30: softer final boss (`bossDamageMultiplier` 0.8, `bossHealthMultiplier` 0.75).
- Balance work covers L1-20 (the first pass of the four regions) until further notice.

## Data sets owned

| Data set | Holds |
|---|---|
| Enemies | 128 enemies (108 regional, 20 General) |
| EnemyActions | 15 mechanic templates, 232 flavor-name aliases |
| EnemyAffixes | wander chances, 4 region families, 12 dungeon identities, Demon settings |
| EnemyPrefixes | prefix roll chance, 14 rolled prefixes, the `Demonic` boss prefix |
| StatusAffinities | enemy tag × status immunities and multipliers |
| Regions | 20 regions: bands, element, linked themes, map positions |
| Dungeons | 12 regional dungeon rows (+3 Legacy) |
| Rooms | 116 rooms (36 regional): hazards, enemy lists, tags |
| RoomAffixes | terrain tags, 10 rolled room affixes, element statuses |
| EnvironmentalActions | 30 hazards |
| TravelEvents | 100 road events |
| Consumables | room-search finds |
| Balance patch `enemySystem`, `dungeonScaling`, `dungeonGeneration` | curves, identity calibration, dungeon scales, room and enemy counts, boss multipliers |
