[Codex](../README.md) › World

# World

The world is everything the hero fights through: 20 regions that cycle Forest, Water, Fire and Air every 5 levels;
12 dungeon themes with three authored rooms each; 128 enemies built from 15 mechanic templates; the affixes and
prefixes that give a region, a dungeon and its Demon their identity; the rooms' hazards, terrain and rolled affixes;
and travel between regions. It is data-first: almost every lever is a row in `GameData/`, and since 2026-11-28 enemies,
rooms and dungeons can carry lines in the same rule language as cards and items.

```mermaid
flowchart LR
    REG["Regions<br/>(5-level bands)"] --> DUN["Dungeon themes<br/>(3 per region)"]
    DUN --> ROOM["Rooms<br/>(3 per theme)"]
    ROOM --> HAZ["Hazards, terrain,<br/>room affix"]
    ROOM --> EN["Enemies<br/>(room list, 10% wander)"]
    REG -->|"element family, rank"| AFX["Affixes, prefixes"]
    DUN -->|"signature kit, affix, material"| AFX
    AFX --> EN
    EN -->|"last room"| DEMON["Boss / Demon"]
    REG --> TRAV["Region travel<br/>(world map)"]
```

| Page | Covers |
|---|---|
| [enemies.md](enemies.md) | Enemy entity, Enemies.json, identity mode (tempo, HP / damage curves), mechanic templates (EnemyActions.json), packs, boss merge |
| [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md) | Region families, dungeon identities, spawn prefixes, the Demon and its phase, enemy rule lines |
| [dungeons-regions-rooms.md](dungeons-regions-rooms.md) | Regions.json, Dungeons.json, Rooms.json, dungeon generation, room tags and rolled affixes, `DungeonContext` rule keys, the map |
| [environment-and-travel.md](environment-and-travel.md) | Hazards as a combatant, exploration and search, region travel and road events |

## Key design decisions

- 2026-10-12: enemy flavor actions run 15 mechanic templates (`enemySystem.actionKits`); kits change how a fight is
  lost, not how often.
- Identity mode: every enemy starts from the same reference HP and damage; tempo and archetype trade speed against hit
  size, so per-level threat stays flat and a per-enemy calibration evens out the rest.
- 2026-11-12: every enemy and room has a home identity; 90% of rolls stay home, 10% wander. Region families scale with
  the region cycle, Rare enemies add the dungeon affix, the final boss becomes the dungeon's Demon. No new combat
  mechanics: every affix is an existing lever.
- 2026-11-12: prefixes gain effects and tag affinities; one rolled room affix at 40%; terrain tags given effects.
- 2026-11-20: enemy trigger affixes and room start statuses run as rules on the one rule engine (`EnemyRules`).
- 2026-11-28 / 11-29: enemies, rooms and dungeons take written rule lines (`rules`, `enemyRules`, `heroRules`);
  `DungeonContext` gives rules room and dungeon keys, conditions and verbs.
- 2026-11-30: softer final boss (`bossDamageMultiplier` 0.8, `bossHealthMultiplier` 0.75).
- Balance scope is L1-20 (the first cycle of four regions) until further notice.

## Code roots

| Path | Holds |
|---|---|
| `Code/World/` | `Dungeon`, `Environment` (`DungeonEnvironment.cs`), `EnemyGenerationManager`, `EnemyAffixRuntime`, `EnemyPrefixRoller`, `RoomAffixRuntime`, hazards, exploration, `DungeonMap/`, `Travel/` |
| `Code/Entity/Enemy*.cs` | `Enemy`, `EnemyBuilder`, `EnemyData`, `EnemyCombatManager` |
| `Code/Config/Enemy/`, `Code/Config/EnemyConfig.cs`, `Code/Config/DungeonConfig.cs` | Stat calculation, identity, tempo; `enemySystem`, `dungeonScaling`, `dungeonGeneration` |
| `Code/Data/Enemy/` | Factory, action catalog and manager, spawn filter, weapons, rarity rewards |
| `Code/Data/` | `EnemyLoader`, `EnemyPrefixLoader`, `AffixDataLoader`, `RoomLoader`, `RoomGenerator`, `EnvironmentalActionLoader` |
| `Code/Combat/Rules/EnemyRules.cs`, `DungeonContext.cs` | Enemy / room rules; dungeon and room state for rules |

## Data roots

| File | Holds |
|---|---|
| `GameData/Enemies.json` | 128 enemies (108 regional, 20 General) |
| `GameData/EnemyActions.json` | 15 templates, 232 flavor-name aliases |
| `GameData/EnemyAffixes.json` | wander chances, 4 region families, 12 dungeon identities, Demon config |
| `GameData/EnemyPrefixes.json` | prefix roll chance, 14 rolled prefixes, the `Demonic` boss prefix |
| `GameData/StatusAffinities.json` | enemy tag × status immunities and multipliers |
| `GameData/Regions.json`, `Dungeons.json`, `Rooms.json` | regions, dungeon rows, 116 rooms |
| `GameData/RoomAffixes.json` | terrain tags, 10 rolled room affixes, element statuses |
| `GameData/EnvironmentalActions.json` | 30 hazards |
| `GameData/TravelEvents.json`, `Consumables.json` | road events; search finds |
| `GameData/CardSets/groundup-2026-11-29/` | enemy counter prefixes, room and dungeon rule lines |
| Balance patch `enemySystem`, `dungeonScaling` | curves, identity calibration, dungeon scales, room counts, boss multipliers |

## Deep docs (L3)

- [ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md): affixes, room affixes, wander,
  signature kits, the Demon, prefixes, and the poison passes.
- [ENEMY_MECHANICS.md](../../ENEMY_MECHANICS.md): the 15 enemy mechanic templates and their player answers.
- [GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md): enemy counters per archetype, room and
  dungeon lines.
- [RULE_WIRING.md](../../RULE_WIRING.md): what enemy, room and dungeon rule lines can hear and do.
