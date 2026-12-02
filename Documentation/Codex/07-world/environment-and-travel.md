[Codex](../README.md) › [World](README.md) › Environment and travel

# Environment and travel

Everything the world does to the hero that is not an enemy: the room as a third side in the fight (hazards that put
statuses on whoever is in the room), the exploration roll before a fight and the search after it, and travel between
regions on the world map with its road events. Hazards make the room matter in a fight; exploration and travel give the
space between fights texture without asking for input.

**Zoom out:** [World](README.md) · **Related:** [dungeons-regions-rooms.md](dungeons-regions-rooms.md),
[enemies.md](enemies.md), [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md),
[../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **The room is a third side.** A room has its own action pool (hazards) and takes turns in the fight. Its hazards
  hit the hero and the current enemy alike unless a room affix aims them (Sheltered, Treacherous).
- **Hazards are themed and few.** Each regional room authors two hazards from its dungeon's set (Den: Bone-Strewn
  Floor, Musk Haze), and a room acts at most 1-3 times per fight by its activity tag.
- **Hazards are status sources.** A hazard puts one status on each target for 0-2 stacks; it does not deal damage.
- **Rolls everywhere, choices nowhere.** Exploration, search, road events and the walk to a dungeon all roll and
  resolve on their own. The hero's only world choice is where to travel.
- **The walk to a dungeon is cosmetic**: dice for hours on the road and an animation, no events, damage or loot.

## How it works

**Hazards in a fight**

```mermaid
flowchart LR
    TURN["room's turn"] --> TH{"d20 >= 21 - faces?"}
    TH -->|yes| ACT["hazard by weight<br/>on its targets"]
    TH -->|no| WIDEN["faces +1"]
    ACT --> CAP{"acts = limit?"}
    CAP -->|yes| QUIET["quiet for the fight"]
    SWING["a swing lands on the<br/>room's trigger face"] --> BONUS["bonus hazard<br/>(no turn, no limit)"]
```

1. **Turn roll.** Strike faces = `floor((1 + quiet turns) × activity multiplier)`, clamped 1..10; the room acts when a
   d20 (not affected by forced rolls) is at least `21 − faces`. An act resets the quiet count. The room's turn still
   advances in the speed system when it stays quiet.

   | Activity tag | Multiplier | Acts per fight |
   |---|---|---|
   | `dormant` | ×0.25 | 1 |
   | `cycling` or none | ×1 | 2 |
   | `active` | ×2 | 3 |

   Restless adds acts; Volatile / Smothered move the tag one step along dormant → cycling → active. A room that is not
   hostile, or has used its acts, never acts.
2. **Trigger face.** A room with hazards picks a face 1-20 when built. When any fighter's swing lands its d20 on that
   face, the room takes one bonus hazard right after the swing, outside its turn, its act limit and its speed timing.
3. **Targets.** The hero and the current enemy, or only one side per the room's `hazardTargets`. Dead targets are
   skipped.
4. **Effect.** For each target, duration = 2d2 − 2 (0, 1 or 2). At 0 the hazard does nothing to that target. Otherwise
   it applies the first status flag it carries, in this order, with the duration as stacks or turns:

   | Order | Flag | Applies |
   |---|---|---|
   | 1 | `causesBleed` | bleed: queues 2 × duration in total (duration at least 1) |
   | 2 | `causesWeaken` | weaken |
   | 3 | `causesSlow` | slow 50% (hero or enemy) |
   | 4 | `causesPoison` | poison: + duration percentage points of max HP per tick (at least 1%) |
   | 5 | `causesStun` | stun for that many turns |
   | 6 | `causesBurn` | burn: queues 3 × duration in total (duration at least 1) |

   A hazard carrying only `causesAcid` (Corroding Brine) has no effect. Terrain tags and Infused add flags to every
   hazard; a flag lower in the order than one the hazard already has never applies. `damageMultiplier` and the
   Volatile / Smothered damage scale do not change the result.
5. **Rolls in the room.** `exposed` terrain moves everyone's crit face down by 1; `elegant` / `dilapidated` shift the
   hero's d20; `unstableThresholdMod` shifts hit, combo, crit and crit-miss thresholds
   ([../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md)).

**Hazard catalog** (EnvironmentalActions, 30 rows, all type `Debuff`):

| Theme | Hazards (status) |
|---|---|
| Den | Bone-Strewn Floor (bleed), Musk Haze (weaken) |
| Labyrinth | Mirror Glare (stun), Shifting Hedges (slow) |
| Dense Brush | Falling Branch (stun), Pollen Cloud (poison), Thorn Vines (bleed) |
| Mirror Pond | Fog Bank (weaken), Slick Mud (slow) |
| Spring | Cold Current (slow), Scalding Vent (burn) |
| Water Temple | Corroding Brine (acid), Tidal Surge (stun) |
| Ashen Land | Ash Cloud (weaken), Ember Rain (burn) |
| Fire Temple | Collapsing Pillar (stun), Sacred Flames (burn) |
| Lava Cave | Lava Splash (burn), Steam Burst (weaken) |
| Desert | Heat Wave (weaken), Sandstorm (slow) |
| Pyramids | Curse of the Tomb (poison), Dart Trap (bleed) |
| Mountains | Gale Force (slow), Rockfall (stun) |
| Other | Ancient Curse ×2 (weaken), Chamber Collapse (stun), Rising Dead (slow), Ice Shards (bleed) |

All 73 hazard names in the 36 regional rooms resolve to this catalog. A room with no authored hazards uses
Actions-data cards tagged `environment` plus its theme or `generic`.

**Exploration and search** (every room except in the Training Ground; search skipped in the last room)

| Step | Roll | Result |
|---|---|---|
| Path strategy (once per dungeon) | d20 + INT ≥ 15 | Smart, else Random |
| Before the fight, Smart | d20: 1-2 / 3-8 / 9-10 / 11-20 | nothing / discovery text / exploration hazard / spot the enemy (hero acts first) |
| Before the fight, Random | d20: 1-8 / 9-12 / 13-18 / 19-20 | nothing (surprised, enemy acts first, if enemies) / discovery / exploration hazard / spot the enemy |
| Exploration hazard | d20 > 10 / ≤ 10 | path sealed: the room's fight is skipped, go to search / take 1d5 damage, then fight |
| After the fight | d20 19-20 (10%) | one consumable from Consumables (stat potions +25%, `HIT` oil +2, `COMBO` serum +3, food) |

A sealed path skips the fight about 15% of the time on Random (6/20 × 1/2) and 5% on Smart.

**Region travel** (opened from dungeon select's world map; game state `RegionTravel`)

```mermaid
flowchart LR
    MAP["world map:<br/>pick region"] --> N["4d4 = events (4..16)"]
    N --> EV["each event: d20"]
    EV --> OUT["1 crit miss / 2-5 miss /<br/>6-13 hit / 14-19 combo / 20 crit"]
    OUT --> APPLY["damage (never below 1 HP),<br/>heal, XP, loot"]
    APPLY --> ARRIVE["current region = destination,<br/>back to dungeon select"]
```

Each event draws a random TravelEvents row of its outcome (100 rows, 20 per outcome; fields `id`, `outcome`, `title`,
`narrative`, `progressDelta`, `damage`, `heal`, `xp`, `grantsLoot`). Damage stops at 1 HP. Loot rolls at the hero's
level with one of three journey themes rolled (with replacement) from the destination's `linkedDungeonThemes`. Each
step's pause and in-world minutes grow with `20 − roll` (TextDelayConfig travel pacing: base plus extra per point
below 20), × the GeneralSettings `travelTimeMultiplier`. Arriving sets the hero's saved current region and drops the
old dungeon offer.

**Walk to a dungeon.** Up to 3 d6 (more for farther sites) give the hours on the road; the walk animates for 500-1500
ms after a 400 ms hold. Only on screen; headless runs go straight in.

## System flow

**Owns.** Per room: strike faces, acts used, act limit, last roll, trigger face, pending trigger (one fight; reset at
each fight start, with Restless extra acts added back). Per run: the path strategy. Per travel: the route (event count,
dice, journey themes, steps). Saved: the hero's current region id.

**Reads.** Room tags, hazards, `hazardTargets`, `extraHazardActs` from the room; every swing's d20 face from the roll
system; the hero's INT and level; EnvironmentalActions, Consumables, TravelEvents, Regions; TextDelayConfig and
GeneralSettings for pacing.

**Produces.** Statuses on the hero and the enemy (status system); room turns for the speed system; combat-log blocks
and the board's quiet-roll card; first-strike or surprise flags and skipped fights for the dungeon run; consumables,
travel loot, travel damage, heals and XP for the hero.

**Events.** Hears each resolved swing's d20 (trigger face). Hazards apply their statuses directly, not through a rule
([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)). Travel XP goes through the normal XP
gain.

**Order in a fight turn.** Swing resolves → trigger face check → bonus hazard (if armed) → … → room's turn in speed
order → strike roll → hazard on targets (per target: duration roll, first flag).

```mermaid
flowchart LR
    ROOM[("Room: tags, hazards,<br/>targets, trigger face")] --> HAZ["Hazard system"]
    DICE["Roll system"] -->|"swing faces"| HAZ
    SPEED["Turn system"] -->|"room's turn"| HAZ
    HAZ -->|"statuses"| ST["Status system"]
    HAZ -->|"log, board"| UI["Combat display"]
    HERO["Hero: INT"] --> EXP["Exploration"]
    EXP -->|"first strike, surprise, skip"| RUN["Dungeon run"]
    EXP -->|"consumable"| BAG["Inventory"]
    TRAVEL["Region travel"] -->|"damage, heal, XP, loot, region"| HERO
    DATA[("EnvironmentalActions, Consumables,<br/>TravelEvents, Regions")] --> HAZ
    DATA --> EXP
    DATA --> TRAVEL
```

## Data and knobs

| Data / knob | Value | Effect |
|---|---|---|
| EnvironmentalActions | 30 rows: `id`, `name`, `theme`, `roomType`, `type`, `damageMultiplier`, `length`, `description`, `causesStun` / `Bleed` / `Weaken` / `Slow` / `Poison` / `Burn` / `Acid`, `poisonPercent` | hazards |
| Rooms `actions`, `tags`, `unstableThresholdMod` | per room | the room's hazards, activity, structure, terrain |
| RoomAffixes hazard fields | `hazardDamage`, `activityStep`, `hazardStatus`, `hazardTargets`, `extraHazardActs` | room affix levers |
| `combat.roomStructureRollShiftCap` | 2 | elegant / dilapidated cap |
| Consumables | `displayName`, `internalKind`, `effect`, `potency` | search finds |
| TravelEvents | 100 rows | road events |
| Regions `mapX`, `mapY`, `linkedDungeonThemes` | per region | world map, journey themes |
| GeneralSettings `travelTimeMultiplier` | player setting | travel pacing |

## Connections

- Reads: [dungeons-regions-rooms.md](dungeons-regions-rooms.md) (rooms, tags, room affixes),
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md) (swing faces),
  [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md) (INT),
  [../06-items/item-generation.md](../06-items/item-generation.md) (travel loot).
- Read by: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md) (exploration, search, the walk),
  [../01-game-flow/state-machine.md](../01-game-flow/state-machine.md) (`RegionTravel`),
  [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md) (room turns),
  [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md),
  [../08-ui/combat-display.md](../08-ui/combat-display.md) (room rows, quiet-roll card).
