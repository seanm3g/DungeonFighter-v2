[Codex](../README.md) › [World](README.md) › Dungeons, regions and rooms

# Dungeons, regions and rooms

The world's shape as data: 20 regions that cycle four elements every 5 levels, three dungeon themes per element, three
authored rooms per theme, and the terrain tags and rolled room affixes that vary them. This page covers what a dungeon
is built from and how it is generated; the run through it (rooms in order, fights, rewards, leaving at halfway) is
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md).

**Zoom out:** [World](README.md) · **Related:** [enemies.md](enemies.md),
[enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md), [environment-and-travel.md](environment-and-travel.md),
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **Regions are level bands.** Each region covers 5 levels; Forest → Water → Fire → Air repeats five times to L100. The
  element sets the enemies' region family; the pass number is that family's rank. Balance work covers L1-20 (the first
  pass, band midpoints L3, L8, L13, L18).
- **A region offers five areas, one per level.** Dungeon select shows one area per level of the band (5 for a 5-level
  region), drawn from the region's three themes: each theme once, two repeated. Which area gets which level is shuffled
  on every visit; the offer holds until a run starts or the hero travels (2026-11-30). Headless sims keep the old
  one-per-theme offer at hero-relative or fixed levels.
- **Every dungeon has a home identity.** 12 themes, each with 3 rooms, 9 home enemies, a signature kit, a material and
  an affix ([enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md#how-it-works)).
- **Most rolls stay home (90 / 10).** A room is from another theme 10% of the time, an enemy from anywhere 10% of the
  time. Expected wanderers per 4-room dungeon at L7+: about 0.4 rooms and 0.8 enemies.
- **The last room holds the Demon.** It is always hostile, and its enemies merge into one boss.
- **Rooms vary by data.** Authored terrain tags always apply; one rolled room affix at 40% changes the hazards or the
  enemies. Rooms and dungeons can carry rule lines for the hero (`heroRules`) or the room's enemies (`enemyRules`)
  (2026-11-29).
- **No input inside a dungeon.** After dungeon select the run plays itself; the only choice is leaving at halfway.

## How it works

```mermaid
flowchart TD
    REG["current region"] --> OFFER["5 areas from the 3 themes<br/>levels shuffled, one each"]
    OFFER --> GEN["generate dungeon"]
    GEN --> COUNT["room count<br/>0.5 × level, 2..4"]
    COUNT --> ROOM["each room: hostile 80%<br/>(last always)"]
    ROOM --> PICK["10% other theme's room<br/>else this theme's"]
    PICK --> LOAD["hazards, tags,<br/>terrain, 40% affix"]
    LOAD --> ENEM["enemies spawn"]
    ENEM --> BOSS["last room: merge boss,<br/>Demonic, Demon"]
    BOSS --> MAP["map grid + path"]
```

**Regions** (Regions, 20 rows): `id`, `displayName`, `theme` (element), `description`, `minLevel` / `maxLevel`, `mapX` /
`mapY`, `linkedDungeonThemes` (3).

| Pass | Forest | Water | Fire | Air |
|---|---|---|---|---|
| 1 | `forest` L1-5 Whisperledger Wilds | `water` L6-10 | `lava` L11-15 | `air` L16-20 |
| 2 | `forest-2` L21-25 | `water-2` L26-30 | `fire-2` L31-35 | `air-2` L36-40 |
| 3-5 | `forest-3` L41-45 ... `forest-5` L81-85 | ... | ... | `air-5` L96-100 |

Linked themes: Forest → Den, Labyrinth, Dense Brush; Water → Mirror Pond, Spring, Water Temple; Fire → Ashen Land,
Fire Temple, Lava Cave; Air → Desert, Pyramids, Mountains.

**Dungeon offer.** For the current region: one area per level of the band (`maxLevel − minLevel + 1`, so 5). The
themes are the region's linked themes in a shuffled order, repeated in fresh shuffles until there is one per area (each
theme appears once before any repeats); each area takes a random Dungeons row of its theme. The band's levels are
shuffled and dealt one per area, and the list is shown sorted by level. A dungeon's level range is that single level.
The offer is kept per hero and region until a run starts or the hero travels. Headless sims keep the older offer, one
row per linked theme, at a pinned fixed level or at hero level ±1 clamped to the band. A region without a level range
offers three dungeons at the difficulty anchor −1, 0 and +1, plus Custom difficulty and Reset rows.

**Generation** (2026-12-08: from the run seed's `dungeon` stream, fixed when the dungeon is picked
([dungeon run](../01-game-flow/dungeon-run.md)); a dungeon built outside a run uses a sub-stream of the current random
stream, or its own fixed seed when one is given). Chances are integer draws in basis points, weighted picks walk the
list in data order, and shuffles are Fisher-Yates ([randomness](../11-onchain/randomness.md)). Generated room names
and descriptions use the cosmetic stream, so they never move a gameplay draw.

1. **Room count**: `exact = level × dungeonScaling.roomCountPerLevel (0.5)`; low = floor, the fraction is the chance of
   one more room; clamped to at least `roomCountBase` (2) and at most `maxRoomCount` (4). L1-4: 2 rooms; L5: 2 or 3;
   L6: 3; L7: 3 or 4; L8+: 4.
2. **Hostility**: each room is hostile with `dungeonGeneration.hostileRoomChance` (0.8); the last room is always
   hostile. Room level = the dungeon level.
3. **Room pick**: with `wander.roomChance` (0.1) a random room of any other dungeon theme (marked wandering, with its
   own hazards, tags and enemy list); else a random room of this theme matching the hostility (uniform, with
   replacement). Themes without catalog rooms get a generated room (theme adjective + one of 20 room types).
4. **Room build**: the room's authored hazards replace the theme defaults; its tags are set (or the theme's fallback
   tags); its `unstableThresholdMod` is set; terrain tags apply; one room affix rolls; the room picks a trigger face
   1-20 ([environment-and-travel.md](environment-and-travel.md#how-it-works)).
5. **Enemies**: count `ceil(roomLevel / 2)` capped at `dungeonScaling.enemyCountPerRoom` (2): 1 at L1-2, 2 from L3.
   Crowded adds 1, capped at `maxEnemies` (3). Per enemy: 90% the room's `enemies` list by `weight`, 10% any enemy with
   actions not on that list, of any element ([enemies.md](enemies.md#how-it-works)).
6. **Boss**: the last room merges into one boss, moved last, `Demonic`, Demon build.
7. **Map**: rooms are laid on a square grid of side `clamp(2 × rooms + 1, 5, 11)`, odd (5 for 2 rooms, 7 for 3, 9 for
   4), along a serpentine path (rows alternate direction). The path's first cell is the start, its last the exit; rooms
   are spaced evenly between, and up to `min(3, rooms)` dead-end spurs are added. A single room sits mid-path on a 5×5
   grid; the Training Ground is a 3×3 plus with one dummy.

**Rooms** (Rooms, 116 rows): `region`, `biome` (the dungeon theme), `location` (room name), `description`, `actions`
(hazard name + weight), `enemies` (enemy name + spawn weight), `tags`, optional `unstableThresholdMod`. 36 rows are the
12 themes × 3; 80 rows have `region` "Legacy" and are not offered by any region.

**Room tags**

| Kind | Tags (rooms carrying them) | Effect |
|---|---|---|
| Activity | `dormant` (16), `cycling` (71), `active` (15) | hazard frequency and acts per fight |
| Structure | `elegant` (44), `dilapidated` (13) | hero d20 + / − hero level, capped at `combat.roomStructureRollShiftCap` (2); both cancel |
| Terrain | `scorched` (13), `flooded` (11), `overgrown` (17) | every hazard also gets burn / slow / poison (the hazard's poison is the 1–2% of max HP from [environment-and-travel.md](environment-and-travel.md); the terrain's 0.25% setting is not read) |
| Terrain | `exposed` (70) | everyone in the room crits one face lower (19-20) |
| Element | `earth`, `fire`, `water`, `air` | flavor |
| Unstable | `unstableThresholdMod` n | hit, combo, crit and crit-miss thresholds shift by n for every fighter |

**Rolled room affixes** (RoomAffixes `affixes`; one per room with `rollChance` 0.4; weight 1 each):

| Affix | Fields | Effect |
|---|---|---|
| Volatile | `hazardDamage` 1.5, `activityStep` +1 | hazard damage multiplier ×1.5, activity one step up |
| Smothered | `hazardDamage` 0.5, `activityStep` −1 | ×0.5, one step down |
| Infused | `hazardStatus` element | hazards gain the region's element status (`elementStatus`: Forest poison, Water slow, Fire burn, Air weaken) |
| Restless | `extraHazardActs` 1 | +1 hazard act per fight |
| Sheltered | `hazardTargets` enemies | hazards strike only enemies |
| Treacherous | `hazardTargets` hero | hazards strike only the hero |
| Crowded | `extraEnemies` 1 | +1 enemy (cap 3) |
| Lair | `forceDungeonAffix` | every enemy carries its home dungeon affix |
| Haunted | `prefixChanceMultiplier` 2 | prefix chance ×2 |
| Garrisoned | `enemyStartStatus` fortify, `enemyStartStacks` 1 | enemies start with 1 fortify |

Status gains and damage multipliers on hazards take effect as the hazard system applies them
([environment-and-travel.md](environment-and-travel.md#how-it-works)).

**Rooms and dungeons in the rule language** (per hero, while in a dungeon; outside, every key reads 0):

| Kind | Words |
|---|---|
| Keys | `DEPTH` (room number), `ROOMS`, `ROOMSLEFT`, `CLEARED` (rooms cleared), `DLEVEL` (dungeon level) |
| Conditions | `ROOM x` (room affix, theme, room type or tag), `DUNGEON x` (theme or name), `REGION x` |
| Events | ONDUNGEONSTART, ONROOMENTER, ONROOMSCLEARED, ONDUNGEONCLEAR |
| Verbs | `NEXTROOM AFFIX name` (next room takes that affix; its enemies are already rolled), `NEXTROOM ENEMIES -n` (next room loses up to n, at least 1 stays), `SKIPROOM n` (next n rooms passed: no fight, no loot) |
| Owners | room affix `heroRules` (hero, owner Room), dungeon identity `heroRules` (hero, owner Dungeon), room affix `enemyRules` (every enemy in the room), dungeon identity `enemyRules` (every enemy in the dungeon, after the room's lines; 2026-12-07) |

The base data carries no room or dungeon lines. The groundup-2026-11-29 card set adds:

| Where | Line | Does |
|---|---|---|
| Hallowed (room, hero) | `ONFIGHTSTART -> ADD ward 1` | each fight here starts warded |
| Bloodsoaked (room, hero) | `ONKILL -> HEAL 5` | kills here heal |
| Haunted (room, its enemies) | `ONTURN EVERY 3 -> APPLY rattle 1` | every third turn the enemies rattle you |
| Labyrinth, Pyramids, Water Temple, Fire Temple | `WHILE -> STRIPSLOT 1` | one more strip slot in this dungeon |
| Den, Lava Cave, Mountains, Mirror Pond | `WHILE -> DAMAGE 3% PER CLEARED` | damage per room cleared |
| Desert, Spring, Dense Brush, Ashen Land | `WHILE -> FIND 10` | magic find |

## System flow

**Owns.** The region catalog and the current dungeon offer (per hero and region, until a run starts or travel); the
generated dungeon: its level, theme, rooms, map grid, path and traversal position (one run); each room's tags, hazards,
rolled affix, hazard targets, extra acts, crit shift, trigger face and enemies (one run); the dungeon rule context:
room number, total rooms, rooms cleared, pending skips (one run, per hero). Nothing here is saved; the hero's current
region id is saved with the hero.

**Reads.** The hero's level and current region; Regions, Dungeons, Rooms, RoomAffixes and EnemyAffixes data;
`dungeonScaling`, `dungeonGeneration` and `combat.roomStructureRollShiftCap`; enemies from the enemy system; an active
card set's room and dungeon lines.

**Produces.** The dungeon offer for dungeon select; a dungeon (rooms, enemies, map) for the run; room state for the
hazard and roll systems; keys, conditions and owners for the rule engine; the dungeon level for loot.

**Events.** Raises ONDUNGEONSTART when the run begins (before the first room), ONROOMENTER per room, ONROOMSCLEARED,
and ONDUNGEONCLEAR on a clear (before rewards). Hears NEXTROOM and SKIPROOM from rules.

**Order.** Offer → pick → generate (count → per room: hostility, pick, build, terrain, affix, enemies → boss → map) →
run begins (context set, ONDUNGEONSTART) → per room: enter, fight, cleared, pending skips taken → clear
(ONDUNGEONCLEAR) or leave → context ends.

```mermaid
flowchart LR
    DATA[("Regions, Dungeons, Rooms,<br/>RoomAffixes, EnemyAffixes")] --> WORLD["Dungeon generator"]
    HERO["Hero: level, region"] --> WORLD
    PATCH[("dungeonScaling,<br/>dungeonGeneration")] --> WORLD
    WORLD -->|"room, theme, level"| ENEMY["Enemy system"]
    ENEMY -->|"enemies"| WORLD
    WORLD -->|"offer"| SELECT["Dungeon select"]
    WORLD -->|"rooms, map"| RUN["Dungeon run"]
    RUN -->|"room entered, cleared"| CTX["Dungeon rule context"]
    CTX -->|"keys, owners, events"| RULES["Rule engine"]
    RULES -->|"NEXTROOM, SKIPROOM"| CTX
    WORLD -->|"tags, affix, hazards"| ENV["Hazards and rolls"]
```

## Data and knobs

| Data / knob | Value (bal-v99b) | Effect |
|---|---|---|
| Regions | 20 rows | bands, element, linked themes, map position |
| Dungeons | 15 rows: 12 regional (`name`, `theme`, `region`, `minLevel` 1, `maxLevel` 100, `possibleEnemies`), 3 Legacy | dungeon rows |
| Rooms | 116 rows (36 regional) | hazards, enemies, tags |
| RoomAffixes | `rollChance` 0.4, `maxEnemies` 3, `elementStatus`, `terrain` (`tag`, `hazardStatus`, `critShift`), `affixes` (`name`, `weight`, `hazardDamage`, `activityStep`, `hazardStatus`, `hazardTargets`, `extraHazardActs`, `extraEnemies`, `forceDungeonAffix`, `prefixChanceMultiplier`, `enemyStartStatus`, `enemyStartStacks`, `heroRules`, `enemyRules`) | terrain and room affixes |
| EnemyAffixes `wander.roomChance` | 0.1 | wandering rooms |
| `dungeonScaling.roomCountBase` / `roomCountPerLevel` / `maxRoomCount` | 2 / 0.5 / 4 | rooms per dungeon |
| `dungeonScaling.enemyCountPerRoom` | 2 | enemies per room |
| `dungeonScaling.bossMergesRoom` | true | final-room boss |
| `dungeonScaling.postFightHealPercent` | 0 | no heal between fights |
| `dungeonGeneration.hostileRoomChance` | 0.8 | hostile rooms |
| `combat.roomStructureRollShiftCap` | 2 | elegant / dilapidated cap |

## Connections

- Reads: [enemies.md](enemies.md), [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md),
  [environment-and-travel.md](environment-and-travel.md), [../04-cards/card-sets.md](../04-cards/card-sets.md).
- Read by: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md),
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md) (crit shift, structure shift, unstable mod),
  [../06-items/item-generation.md](../06-items/item-generation.md) (dungeon level → loot level),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md) (pinned dungeon levels).
