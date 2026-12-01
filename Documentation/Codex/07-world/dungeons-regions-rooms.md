[Codex](../README.md) › [World](README.md) › Dungeons, regions and rooms

# Dungeons, regions and rooms

The world's shape as data: 20 regions that cycle four elements every 5 levels, three dungeon themes per element, three
authored rooms per theme, and the room affixes and terrain tags that vary them. This page covers what a dungeon is
built from and how it is generated; the run through it (rooms, fights, rewards, leaving at halfway) is
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md).

**Zoom out:** [World](README.md) · **Zoom in:**
[ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md),
[GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md) (rooms and dungeons lines),
[RULE_WIRING.md](../../RULE_WIRING.md) (room and dungeon keys) · **Related:** [enemies.md](enemies.md),
[enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md), [environment-and-travel.md](environment-and-travel.md),
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **Regions are level bands.** Each region covers 5 levels; the element order Forest → Water → Fire → Air repeats five
  times to L100. The element is the region's enemy family; the cycle number is that family's rank.
- **A region offers its three dungeons.** Dungeon select shows one dungeon per linked theme, each at a random level in
  the band; the offer is kept until a run starts or the hero travels.
- **Every dungeon has a home identity.** 12 themes (Den, Labyrinth, Dense Brush, Mirror Pond, Spring, Water Temple,
  Ashen Land, Fire Temple, Lava Cave, Desert, Pyramids, Mountains), each with 3 authored rooms, 9 home enemies, a
  signature kit, a material and an affix.
- **Most rolls stay home (90%).** 10% of rooms come from another theme, 10% of enemies from anywhere
  ([enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md#design-intent)).
- **The last room holds the Demon.** It is always hostile, its enemies merge into one boss.
- **Rooms vary by data, not code.** Authored terrain tags always apply; one rolled room affix at 40% changes the
  hazards or the enemies. Rooms and dungeons can also carry rule lines for the hero (`heroRules`) or its enemies
  (`enemyRules`) since 2026-11-29.
- No input inside a dungeon: after dungeon select the run plays itself; the only choice is leaving at halfway
  ([../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md)).

## How it works

```mermaid
flowchart TD
    REG["current region<br/>(Regions.json)"] --> OFFER["one dungeon per linked theme<br/>level in band"]
    OFFER --> GEN["Dungeon.Generate"]
    GEN --> COUNT["room count<br/>0.5 × level, 2..4"]
    COUNT --> ROOM["per room: hostile 80%<br/>(last always)"]
    ROOM --> PICK["RoomGenerator: 10% wander<br/>else theme room"]
    PICK --> LOAD["RoomLoader.CreateRoom<br/>hazards, tags"]
    LOAD --> AFX["RoomAffixRuntime<br/>terrain + 40% affix"]
    AFX --> ENEM["enemies spawn<br/>(Crowded / Lair / Haunted)"]
    ENEM --> BOSS["last room: merge boss<br/>Demonic, MakeDemon"]
    BOSS --> MAP["DungeonMapGenerator<br/>grid + path"]
```

**Regions** (Regions.json, 20 rows): `id`, `displayName`, `theme` (element), `minLevel` / `maxLevel`, map position, and
`linkedDungeonThemes` (3). Ids run `forest` (L1-5), `water` (6-10), `lava` (11-15, theme Fire), `air` (16-20), then
`forest-2` (21-25) ... `air-5` (96-100). Balance work is scoped to L1-20 (bands at L3, L8, L13, L18).

**Dungeon offer** (`DungeonManagerWithRegistry.RegenerateDungeons`): for a banded region, one Dungeons.json row per
linked theme, each at `random(minLevel, maxLevel)` of the band. A `Dungeon` is created with min level = max level =
that roll. Headless sims instead pin the level (`HeadlessFixedDungeonLevel`) or use hero level ±1 clamped to the band
(`BeginHeadlessHeroRelativeBandLevels`). A region without a level range falls back to three dungeons at anchor −1, 0, +1.

**Generation** (`Dungeon.Generate`):

1. Room count: `level × dungeonScaling.roomCountPerLevel` (0.5); the fraction is the chance of one more room; never
   below `roomCountBase` (2), never above `maxRoomCount` (4). L1-4 roll 2 rooms, L5 2 or 3, L6 3, L7 3 or 4, L8+ 4.
2. Each room is hostile with `dungeonGeneration.hostileRoomChance` (0.8); the last room is always hostile.
3. `RoomGenerator.GenerateRoom`: with `wander.roomChance` (0.1) a room from any other catalog theme (marked
   `IsWanderer`); else a random room of the theme (uniform, with replacement). Unknown themes fall back to a generated
   room name and type.
4. `RoomLoader.CreateRoom`: the authored hazards replace the theme defaults, the authored tags are set, then
   `RoomAffixRuntime.Apply` (terrain, then the rolled affix) runs before enemies spawn.
5. Enemies: `ceil(roomLevel / 2)` capped at `dungeonScaling.enemyCountPerRoom` (2), so 1 at L1-2 and 2 from L3;
   Crowded adds 1 up to `maxEnemies` (3). Home picks use the room's `enemies` weights.
6. Final room: merge into one boss (`bossMergesRoom`), move it last, give it `Demonic` and build the Demon.
7. Map: `DungeonMapGenerator.Generate` lays the rooms on a walkable grid (5×5 to 11×11, serpentine path, start and
   exit cells, optional dead-end spurs; a single room gets a small plus; the Training Ground is 3×3).

**Rooms** (Rooms.json, 116 rows; ENVIRONMENTS sheet): `region`, `biome` (= dungeon theme), `location` (the room
name), `description`, `actions` (hazards with weights), `enemies` (names with spawn weights), `tags`, optional
`unstableThresholdMod`. 36 rows are the 12 themes × 3; 80 rows are `Legacy` biomes (Crypt, Steampunk, Void, ...).

**Tags** on a room:

| Tag kind | Tags | Effect |
|---|---|---|
| Activity | `dormant` / `cycling` / `active` | hazard frequency and acts per fight ([environment-and-travel.md](environment-and-travel.md#how-it-works)) |
| Structure | `elegant` / `dilapidated` | hero d20 +/− hero level, capped at `combat.roomStructureRollShiftCap` (2) |
| Terrain | `scorched`, `flooded`, `overgrown` | every hazard also Burns / Slows / Poisons (poison 0.25% max HP per tick) |
| Terrain | `exposed` (70 rooms) | everyone in the room crits one face lower (`CritShift` 1: 19-20) |
| Element | `earth`, `fire`, `water`, `air` | flavor and fallback matching |

**Rolled room affixes** (RoomAffixes.json `affixes`, one per room at `rollChance` 0.4, weight 1 each):

| Affix | Effect |
|---|---|
| Volatile | hazards ×1.5 damage, one activity step up |
| Smothered | hazards ×0.5 damage, one activity step down |
| Infused | hazards add the region's element status (`elementStatus`: Forest poison, Water slow, Fire burn, Air weaken) |
| Restless | hazards act one extra time per fight |
| Sheltered | hazards strike only enemies |
| Treacherous | hazards strike only the hero |
| Crowded | +1 enemy (cap 3) |
| Lair | every enemy carries its dungeon affix |
| Haunted | prefix chance ×2 |
| Garrisoned | enemies start with 1 Fortify (a room-owned `ONFIGHTSTART -> ADD fortify 1`) |

The hazard levers (terrain statuses, Volatile, Smothered, Infused) set fields on the hazard actions; how much of that
reaches the fight depends on the hazard executor, which today ignores most of it
([environment-and-travel.md](environment-and-travel.md#loose-ends)).

**Rooms and dungeons in the rule language** (`DungeonContext`, per hero): keys `DEPTH` (room number), `ROOMS`,
`ROOMSLEFT`, `CLEARED`, `DLEVEL` (dungeon level); conditions `ROOM x` (affix, theme, room type or tag), `DUNGEON x`,
`REGION x`; events ONDUNGEONSTART, ONROOMENTER, ONROOMSCLEARED, ONDUNGEONCLEAR; verbs `NEXTROOM AFFIX name`,
`NEXTROOM ENEMIES -n`, `SKIPROOM n`. A room affix's `heroRules` and the dungeon identity's `heroRules` sit in the hero's
rule book while the hero is there (owner kinds Room and Dungeon, after skills); a room affix's `enemyRules` go into
every enemy in the room. Base data carries none; the ground-up card set adds Hallowed / Bloodsoaked / Haunted room
lines and per-dungeon lines (`WHILE -> STRIPSLOT 1`, `WHILE -> DAMAGE 3% PER CLEARED`, `WHILE -> FIND 10`).

## Architecture

| File / class | Role |
|---|---|
| `Code/World/Dungeon.cs` | `Dungeon`: name, level, theme, rooms; `Generate` (room count, hostility, boss merge, Demon, map) |
| `Code/World/DungeonData.cs` | Dungeons.json row |
| `Code/World/DungeonManagerWithRegistry.cs` | Loads Dungeons.json; builds the region's dungeon offer |
| `Code/World/Travel/TravelModels.cs` (`TravelRegion`, `TravelRegionCatalog`) | Regions.json rows and lookup |
| `Code/Data/RoomGenerator.cs` | Room pick per theme, room wander |
| `Code/Data/RoomLoader.cs` (`RoomData`, `RoomEnemyData`) | Rooms.json; `CreateRoom` (hazards, tags, unstable mod, room affix) |
| `Code/World/DungeonEnvironment.cs` (`Environment : Actor`) | A room: tags, hazards (`ActionPool`), enemies, `RoomAffix`, `HazardTargets`, `CritShift`, `TriggerRoll` |
| `Code/World/RoomAffixRuntime.cs` | Terrain tags, rolled affix, hazard targets, enemy count |
| `Code/Data/AffixDataLoader.cs` | RoomAffixes.json and EnemyAffixes.json, card-set joins |
| `Code/Combat/Rules/DungeonContext.cs` | Per-hero dungeon / room state for rule keys, conditions and room verbs |
| `Code/Combat/EnvironmentRollModifier.cs` | `elegant` / `dilapidated` shift, `unstableThresholdMod` |
| `Code/World/DungeonMap/*` | Grid, path, traversal state, Smart / Random strategy |
| `Code/Config/DungeonConfig.cs` | `DungeonScalingConfig`, `DungeonGenerationConfig` |

`DungeonOrchestrator` calls `DungeonContext.Begin`, `EnterRoom`, `RoomCleared`, `TakeSkips` and `Clear` / `End` as the
run proceeds ([../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md#architecture)).

**Extension points**

- New room: a Rooms.json row with `biome` = the theme, hazards that exist in EnvironmentalActions.json, `enemies` with
  weights, and tags (activity + structure + terrain).
- New dungeon theme: a Dungeons.json row with `region`, a dungeon identity in EnemyAffixes.json, 3 rooms, enemies with
  matching `region` / `biome`, and the theme in a region's `linkedDungeonThemes`.
- New room affix: a RoomAffixes.json row using the hazard / enemy fields, or `heroRules` / `enemyRules` lines.

## Data and knobs

| Data / key | Default (bal-v91) | Effect |
|---|---|---|
| Regions.json | 20 rows | bands, themes, linked dungeons, map positions |
| Dungeons.json | 15 rows (12 regional + 3 legacy) | name, theme, `region`, `possibleEnemies` |
| Rooms.json | 116 rows (36 regional) | hazards, enemies, tags |
| RoomAffixes.json `rollChance` / `maxEnemies` | 0.4 / 3 | room affix roll, Crowded cap |
| `dungeonScaling.roomCountBase` / `roomCountPerLevel` / `maxRoomCount` | 2 / 0.5 / 4 | rooms per dungeon |
| `dungeonScaling.enemyCountPerRoom` | 2 | enemies per room cap |
| `dungeonScaling.bossMergesRoom` | true | final-room boss merge |
| `dungeonGeneration.hostileRoomChance` | 0.8 | hostile rooms (last is always hostile) |
| `combat.roomStructureRollShiftCap` | 2 | elegant / dilapidated shift cap |
| `CardSets/groundup-2026-11-29/RoomAffixes.json`, `EnemyAffixes.json` | room and dungeon lines | rule lines joined onto base rows |

## Connections

- Reads: [enemies.md](enemies.md), [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md),
  [environment-and-travel.md](environment-and-travel.md) (hazards, region travel).
- Read by: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md) (the run),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md) (room / dungeon owners),
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md) (crit shift, structure shift),
  [../06-items/item-generation.md](../06-items/item-generation.md) (dungeon level → loot level),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md) (DUNGEONSIM pins dungeon levels).

## Loose ends

- `dungeonScaling.bossRoomChance`, `trapRoomChance` and `treasureRoomChance` are read only by the variable editor;
  no generation code uses them. `dungeonGeneration` fields other than `hostileRoomChance` look unused too.
- The three legacy Dungeons.json rows (Ancient Forest, Lava Caves, Haunted Crypt) and the 80 `Legacy` rooms are not
  reachable from a banded region; they remain for fallbacks and tools.
- `EnvironmentRollModifier.GetStructureShift` names its variable `dungeonLevel` but reads the hero's level.
- `DLEVEL` reads `Dungeon.MinLevel`; it equals the dungeon level only because dungeons are built with min = max.
- The design doc says the home room pick is "uniform, with replacement"; that is still true for rooms, while home
  enemies use the room's `weight` values.
