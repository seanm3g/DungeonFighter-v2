[Codex](../README.md) › [World](README.md) › Environment and travel

# Environment and travel

Everything the world does to the hero that is not an enemy: the room as a combatant (hazards that strike everyone on a
d20), the exploration roll before a fight and the search after it, and travel between regions on the world map with
its d20 road events. Hazards make rooms matter in a fight; exploration and travel give the space between fights a
little texture without asking for input.

**Zoom out:** [World](README.md) · **Zoom in:**
[ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md) (hazard levers, hazard poison)
· **Related:** [dungeons-regions-rooms.md](dungeons-regions-rooms.md), [enemies.md](enemies.md),
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md), [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md),
[../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **The room is a third side.** A room is an `Actor` with its own action pool (hazards); it takes turns in the fight
  and hits the hero and the current enemy alike unless a room affix aims it (Sheltered, Treacherous).
- **Hazards are themed and few.** Each regional room authors two hazards from its dungeon's set (Den: Bone-Strewn
  Floor, Musk Haze); a room acts at most 1-3 times per fight depending on its activity tag.
- **Hazard poison should match enemy poison.** The data sets hazard and terrain poison to 0.25% of max HP per tick
  (`poisonPercent`), not the generic 1% (2026-11-12, Pyramids); see Loose ends for what the executor does today.
- **Rolls everywhere, choices nowhere.** Exploration, search, travel events and the dungeon-site walk all roll dice
  and resolve on their own; the hero's only world choice is where to travel.
- **The walk to a dungeon is cosmetic.** `DungeonSiteJourney` rolls d6s for hours on the road and animates the walk;
  no events, damage or loot.

## How it works

**Hazards in a fight**

```mermaid
flowchart LR
    TURN["room's turn"] --> TH{"d20 >= strike<br/>threshold?"}
    TH -->|yes| ACT["pick hazard by weight<br/>hit targets"]
    TH -->|no| WIDEN["+1 strike face<br/>next time"]
    ACT --> CAP{"acts used<br/>= limit?"}
    CAP -->|yes| QUIET["room quiet<br/>rest of fight"]
    SWING["any swing rolls the<br/>room's TriggerRoll face"] --> BONUS["bonus hazard now<br/>(no turn, no limit)"]
```

1. **Turn roll** (`EnvironmentCombatStateManager`). The room's strike faces start at 1 and grow by 1 per quiet turn,
   times the activity multiplier, clamped 1..10; it acts on a d20 at or above `21 − faces`. Activity tags:
   `dormant` ×0.25 and 1 act per fight, `cycling` (or none) ×1 and 2 acts, `active` ×2 and 3 acts. A successful act
   resets the faces. Restless adds acts; Volatile / Smothered step the activity tag up or down.
2. **Trigger face.** Each room with hazards rolls a `TriggerRoll` (1-20) when built. When any fighter's swing lands on
   that d20 face, the room takes a bonus hazard right after the swing, outside its turn and its act limit.
3. **Targets.** Both the hero and the current enemy, unless the room affix sets `HazardTargets` to `hero` or `enemies`.
4. **Effect** (`EnvironmentalActionExecutor`). Each living target rolls a duration of 2d2 − 2 (0-2); at 0 the hazard
   misses that target. Otherwise the hazard applies its first `causes*` flag in the order bleed, weaken, slow, poison,
   stun, burn, with that duration as stacks: bleed and poison 2 per tick, burn 3, slow 50% (heroes only). Only
   `Attack`-type hazards deal damage (`CombatCalculator.CalculateDamage`, room as source, scaled by
   `damageMultiplier`). Terrain tags and Infused add `causes*` flags to every hazard
   ([dungeons-regions-rooms.md](dungeons-regions-rooms.md#how-it-works)); Volatile / Smothered scale `damageMultiplier`.
5. **Rolls.** `exposed` terrain moves everyone's crit face down by 1; `elegant` / `dilapidated` shift the hero's d20;
   `unstableThresholdMod` shifts hit, combo, crit and crit-miss thresholds ([../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md)).

**Hazard catalog** (EnvironmentalActions.json, 30 rows, all `Debuff`): 24 regional hazards, two per dungeon theme
(e.g. Pyramids: Curse of the Tomb, poison, `poisonPercent` 0.25; Dart Trap, bleed, `damageMultiplier` 0.5), plus 6 legacy ones (Ancient
Curse ×2, Chamber Collapse, Rising Dead, Ice Shards). All 73 hazard references in the 36 regional rooms resolve.
Rooms without authored hazards fall back to Actions.json cards tagged `environment` plus the theme or `generic`.

**Exploration and search** (`ExplorationManager`, called by `RoomProcessor`; skipped in the Training Ground)

| Step | Roll | Result |
|---|---|---|
| Path strategy (per dungeon) | d20 + INT ≥ 15 | Smart, else Random (`TraversalStrategyResolver`) |
| Before the fight, Smart | d20: 1-2 / 3-8 / 9-10 / 11-20 | nothing / discovery text / hazard / spot enemy (hero acts first) |
| Before the fight, Random | d20: 1-8 / 9-12 / 13-18 / 19-20 | nothing, surprised if enemies / discovery / hazard / spot enemy |
| Exploration hazard | d20 > 10 / ≤ 10 | path sealed: skip the fight, go to search / 1d5 damage, then fight |
| After the fight (not the last room) | d20 19-20 | a consumable from Consumables.json (stat potion, HIT / COMBO oils, food) |

**Region travel** (`RegionTravelHandler`, game state `RegionTravel`, opened from dungeon select's world map)

```mermaid
flowchart LR
    MAP["world map:<br/>pick region"] --> N["4d4 = event count<br/>(4..16)"]
    N --> EV["each event: d20"]
    EV --> OUT["1 crit miss / 2-5 miss /<br/>6-13 hit / 14-19 combo / 20 crit"]
    OUT --> APPLY["damage (never below 1 HP),<br/>heal, XP, loot"]
    APPLY --> ARRIVE["CurrentRegionId = destination<br/>back to dungeon select"]
```

Each outcome draws a random TravelEvents.json row of that outcome (100 rows, 20 per outcome) with `narrative`,
`progressDelta`, `damage`, `heal`, `xp`, `grantsLoot`. Loot rolls at the hero's level through `LootGenerator`
with one of three journey themes rolled from the destination's `linkedDungeonThemes`. Pacing per step scales with the
d20 (higher roll, shorter wait; `TextDelayConfig` travel pacing × GeneralSettings `travelTimeMultiplier`).

## Architecture

| File / class | Role |
|---|---|
| `Code/World/DungeonEnvironment.cs` (`Environment`) | The room actor: hazards, tags, `TriggerRoll`, `HazardTargets`, `ExtraHazardActs`, `CritShift` |
| `Code/World/EnvironmentCombatStateManager.cs` | Strike threshold, activity profile, acts per fight |
| `Code/World/EnvironmentalActionInitializer.cs` | Default hazard pool (Actions.json `environment` cards) |
| `Code/Data/EnvironmentalActionLoader.cs` | EnvironmentalActions.json; `TryCreateByName` for authored hazards |
| `Code/World/EnvironmentalActionHandler.cs`, `EnvironmentalActions/EnvironmentalActionExecutor.cs`, `AreaOfEffectExecutor.cs` | Run a hazard on its targets, build its combat-log block |
| `Code/World/EnvironmentalEffectRegistry.cs`, `EnvironmentEffectManager.cs` | Status handlers for hazards; passive / active room effects |
| `Code/Combat/CombatTurnHandlerSimplified.cs` | `ProcessEnvironmentTurnAsync`, `ProcessRoomRollTriggerAsync` |
| `Code/Combat/EnvironmentRollModifier.cs` | Structure shift and unstable threshold mod |
| `Code/World/ExplorationManager.cs`, `ExplorationTypes.cs`, `EnvironmentDiscoveryGenerator.cs` | Pre-fight exploration, hazards, discovery text, post-fight search |
| `Code/World/RoomSearchConsumableCatalog.cs`, `RoomSearchConsumableGenerator.cs` | Consumables.json search finds |
| `Code/World/DungeonMap/TraversalStrategyResolver.cs` | Smart / Random path strategy |
| `Code/World/Travel/TravelModels.cs` | `TravelRegion`, `TravelEvent`, `TravelRollResolver`, `TravelPacing`, `TravelRegionCatalog`, `TravelEventCatalog`, `TravelRouteGenerator` |
| `Code/World/Travel/DungeonSiteJourney.cs` | Cosmetic hub-to-dungeon walk (up to 3 d6, 500-1500 ms) |
| `Code/Game/RegionTravelHandler.cs` | World map screen, route playback, arrival |

**Extension points**

- New hazard: an EnvironmentalActions.json row (`theme`, `damageMultiplier`, `length`, `causes*`, `poisonPercent`),
  then name it in a Rooms.json room's `actions`.
- New road event: a TravelEvents.json row with an `outcome` band.
- Room behaviour that needs rules (heal on kill, ward at fight start): use a room affix's `heroRules` / `enemyRules`
  ([dungeons-regions-rooms.md](dungeons-regions-rooms.md#how-it-works)) rather than new hazard code.

## Data and knobs

| Data / key | Default | Effect |
|---|---|---|
| EnvironmentalActions.json | 30 hazards | damage multiplier, length, statuses, `poisonPercent` |
| Rooms.json `actions`, `tags`, `unstableThresholdMod` | per room | the room's hazards, activity, structure, terrain |
| RoomAffixes.json hazard fields | `hazardDamage`, `activityStep`, `hazardStatus`, `hazardTargets`, `extraHazardActs` | room affix levers |
| `combat.roomStructureRollShiftCap` | 2 | elegant / dilapidated cap |
| Consumables.json | potions, oils, food | search finds |
| TravelEvents.json | 100 events | road events by outcome |
| Regions.json `mapX` / `mapY`, `linkedDungeonThemes` | per region | world map and journey loot themes |
| GeneralSettings `travelTimeMultiplier` | user setting | travel pacing |
| `AffixFeatures` `terrain`, `room` | on | DUNGEONSIM switches for terrain and room affixes |

## Connections

- Reads: [dungeons-regions-rooms.md](dungeons-regions-rooms.md) (rooms, tags, room affixes),
  [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md) (hazard damage),
  [../06-items/item-generation.md](../06-items/item-generation.md) (travel loot),
  [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md) (INT for the path strategy).
- Read by: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md) (exploration, search, the walk),
  [../01-game-flow/state-machine.md](../01-game-flow/state-machine.md) (`RegionTravel`),
  [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md) (room turns in the speed system),
  [../08-ui/combat-display.md](../08-ui/combat-display.md) (room status rows, quiet-roll card).

## Loose ends

- An exploration hazard roll above 10 skips the room's fight entirely ("path sealed"); with Random strategy that is
  roughly 15% of rooms (d20 13-18, then > 10 on the hazard d20). Sims share the path, so it is priced in, but it is a
  hidden way to lose a fight's loot and XP.
- `EnvironmentalActionExecutor.ApplyEnvironmentalEffectSilent` is an if / else chain: a hazard applies only its first
  `causes*` flag, at fixed amounts (bleed / poison 2, burn 3), and a `Debuff` hazard deals no damage. So: all 30
  hazards are `Debuff`, and their `damageMultiplier` (0.3-1.3) has no effect; `poisonPercent` is loaded onto the action
  (`PoisonPercentToAdd`) but never read on this path; a terrain status added to a hazard that already causes something
  earlier in the chain (a `scorched` room's bleed hazard) never applies; acid is not in the chain, so Corroding Brine
  (Water Temple) does nothing; Volatile / Smothered change nothing. The
  2026-11-12 design doc's hazard fixes assume a different path. Worth checking before tuning rooms.
- `Code/World/Environment.cs` is an empty file; the `Environment` class lives in `DungeonEnvironment.cs`.
- EnvironmentalActions.json still holds two `Ancient Curse` rows (no theme and `Ruins`); `TryCreateByName` returns the
  first match.
- `TravelRegion` keeps a default settlement type (Rural / Town / City) for spawn tier weights that only the legacy
  spawn path reads.
