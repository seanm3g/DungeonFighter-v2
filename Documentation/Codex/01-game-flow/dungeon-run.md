[Codex](../README.md) › [Game flow](README.md) › Dungeon run

# Dungeon run

The core loop: pick a dungeon at the hub, walk its rooms one by one, fight what is in them, and either clear it (XP,
one rolled item, full heal) or leave early (full heal, nothing else). HP carries from room to room, so a run is a
resource race decided by the build the hero walked in with. This page follows a run from the new-game screen to the
completion or death screen; what a dungeon is made of (regions, rooms, enemies) is the world section's.

**Zoom out:** [Game flow](README.md) · **Zoom in:** [RULE_WIRING.md](../../RULE_WIRING.md) (run events, `DungeonContext`),
[CORE_DESIGN_PASS_2026-11-17.md](../../CORE_DESIGN_PASS_2026-11-17.md) (first 60 seconds, dungeon complete) ·
**Related:** [state-machine.md](state-machine.md), [progression-and-saves.md](progression-and-saves.md),
[../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md),
[../07-world/environment-and-travel.md](../07-world/environment-and-travel.md),
[../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../06-items/item-generation.md](../06-items/item-generation.md)

## Design intent

- **The build is the game.** After dungeon select nothing the player does changes a fight (2026-11-29): no targeting,
  no strip reorder (the strip is locked in `Combat`), no stances. Fights play out from cards, items and skills.
- **One decision inside: continue or leave.** Between rooms the hero sees a scouting report and picks CONTINUE or LEAVE.
  Leaving is safe (full heal) but forfeits the clear's rewards.
- **No post-fight heal** (2026-10-12). HP is spent across the whole dungeon; full heal only on a level-up, a clear or
  leaving (`dungeonScaling.postFightHealPercent` 0).
- **Rewards come at the end.** A clear pays completion XP and one rolled item, revealed in steps (D4.5). Kills and
  room entries pay XP as they happen, so a hero can level up (and heal) mid-run.
- **First fight within a minute** (Rebuild 1.8, D1.1). A new hero goes from the weapon pick straight into the first
  room of the lowest-level dungeon on offer; the Training Ground tutorial is an opt-in before the weapon pick.
- **Death ends the hero.** The save becomes a tombstone the moment the fight is lost.

## How it works

```mermaid
flowchart TD
    NG["New game"] --> TG{"Training Ground offer"}
    TG -->|"1 enter"| TGR["Training Ground run<br/>(no exploration, no rewards)"]
    TG -->|"2 skip"| WP["WeaponSelection"]
    TGR --> WP
    WP -->|"StartFirstDungeonAsync"| GEN
    HUB["GameLoop hub"] --> DS["DungeonSelection<br/>3 dungeons in region band"]
    DS -->|"walk to site"| GEN["Dungeon.Generate"]
    GEN --> BEGIN["DungeonContext.Begin<br/>ONDUNGEONSTART"]
    BEGIN --> ROOM["next room"]
    ROOM --> ENTER["room-entry XP, clear encounter effects<br/>reset combo, ONROOMENTER"]
    ENTER --> EXP["exploration d20"]
    EXP --> FIGHT["fight each living enemy<br/>CombatManager.RunCombat"]
    FIGHT -->|"lost"| DEATH["Death: tombstone save"]
    FIGHT -->|"won: kill XP"| SEARCH["search d20 (not last room)"]
    SEARCH --> MORE{"more rooms?"}
    MORE -->|"yes"| PROMPT["scouting report<br/>CONTINUE / LEAVE"]
    PROMPT -->|"continue"| ROOM
    PROMPT -->|"leave"| LEAVE["full heal, no rewards"] --> HUB
    MORE -->|"no"| CLEAR["ONDUNGEONCLEAR<br/>completion XP, item, full heal"]
    CLEAR --> DC["DungeonCompletion<br/>loot reveal"] --> HUB
```

**1. New game.** `MainMenuHandler.StartNewGame` resets state, creates `new Character(null, 1)` (random name), registers
it, applies `GameSettings.PlayerHealthMultiplier`, and opens the Training Ground offer (1 enter, 2 skip, 3 toggle
"don't show again", `GameSettings.ShowTrainingGroundOffer`). The path intro is skipped (`FirstSixtySeconds.ShowPathIntro`
false). The weapon pick shows one card per starter weapon (`Weapons.json` rows tagged `starter`, rerolled each new
game); `GameInitializationManager.InitializeNewCharacter` equips it, adds its starting cards, the starter armor
(`Armor.json` rows tagged `starter`, stamped Leather) and the default combo. With `FirstSixtySeconds.StraightIntoFirstDungeon`
(true) the handler then calls `DungeonSelectionHandler.StartFirstDungeonAsync`: the lowest-level dungeon on offer starts
at once. `RandomStartingArmor` (false) would add a rolled armor piece instead.

**2. Hub and dungeon select.** In the window the `GameLoop` state shows the inventory screen; its buttons open dungeon
select, skill tree, region travel, trade-up and the main menu. Dungeon select calls
`DungeonManagerWithRegistry.RegenerateDungeons`: one dungeon per theme linked to the hero's region, each at a random
level in the region's 5-level band, kept until a run starts or the hero travels
([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)). Two utility rows follow: **Custom
difficulty** (type a level 1–100; stored as `DungeonDifficultyAnchorLevel`) and **Reset to default level**. Picking a
dungeon plays a short walk on the region map (window only), invalidates the offer, calls `Dungeon.Generate` (rooms,
enemies, map) and starts the run.

**3. Run start** (`DungeonRunnerManager.RunDungeon` → `DungeonOrchestrator.RunDungeon`): store the dungeon on the hero's
`CharacterContext`, transition to `Dungeon`, clear run-scoped effects (`ClearDungeonRunTempEffects`: dungeon cadence
buffs, dungeon rule state, search buffs, material keyword bank), reload `Actions.json` and rebuild the hero's cards,
snapshot the bag, `SessionStats.BeginDungeonRun`, and `DungeonContext.Begin` (DEPTH / CLEARED keys, the dungeon's
`heroRules`, ONDUNGEONSTART).

**4. Each room** (`RoomProcessor.ProcessRoom`), walked in map order (`DungeonTraversalNavigator.WalkToNextContentAsync`):

| Step | What happens | Numbers |
|---|---|---|
| Approach | `TraversalStrategyResolver`: d20 + INT ≥ 15 → Smart, else Random | `SmartThreshold` 15 |
| Enter | `DungeonContext.EnterRoom`; room-entry XP; clear encounter effects; reset health thresholds, room armor, combo strip to the opener; ONROOMENTER | XP = 0.5 × base XP of the dungeon level |
| Explore | `ExplorationManager.ExploreRoom` d20 by strategy: nothing / discover / hazard / spot early | Smart 1-2 / 3-8 / 9-10 / 11-20; Random 1-8 / 9-12 / 13-18 / 19-20 |
| Hazard | second d20: ≤ 10 a trap deals 1-5 damage; > 10 seals the path and the room's fight is skipped | — |
| Initiative | spot early → hero first; Random + nothing found + enemies → ambush (enemy first); a scouting Critical / Critical miss overrides | — |
| Fight | each living enemy in turn: `EnemyEncounterHandler.ProcessEnemyEncounter` → `CombatManager.RunCombat` | — |
| Search | not on the last room: d20 ≥ 19 finds food or a potion (`RoomSearchConsumableGenerator`), used at once, plus item XP | 10% |
| Leave room | clear encounter effects, refresh room armor, ONROOMSCLEARED triggers; `DungeonContext.RoomCleared`; SKIPROOM n skips up to n rooms (never the last) | — |

**5. A fight** (`EnemyEncounterHandler`): state goes `Dungeon` → `Combat`; the fight runs on a worker thread
([../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md)). On a win: `RecordEnemyDefeat`, kill XP
(`Enemy.XPReward`), room-clear audio, "has been defeated!", remaining HP. If the hero killed the enemy in one blow the
dungeon's level goes up by 1 (`Dungeon.ScaleLevelUp`, cap 100). `postFightHealPercent` would heal here; it is 0.

**6. Continue / leave.** After every room but the last, `RoomScouting.Roll` makes a hidden d20 on the next room
(TEC milestones widen the good bands) and `DungeonExitChoiceHandler.ShowExitChoiceMenu` shows the report and the two
buttons (keys 1 / 2):

| Scouting band (d20) | Report | Effect in that room |
|---|---|---|
| 1 critical miss | a false report | enemies strike first |
| 2-5 miss | nothing | — |
| 6-13 hit | enemy count | — |
| 14-19 combo | room, count, names, levels | — |
| 20 critical | full report | hero strikes first with advantage |

Leave: `DungeonRunRecovery.RestoreAfterLeavingDungeon` (clear temp effects, room armor, search buffs, heal to effective
max), "You leave the dungeon safely, but receive no rewards.", `DungeonContext.End`, back to `GameLoop` (or to the
Training Ground offer when leaving the tutorial). MCP agents answer through `HeadlessExitPolicy` (default: stay); Stable
fighters through a scoped decider.

**7. Clear.** `DungeonContext.Clear` (ONDUNGEONCLEAR), then `DungeonRewardManager.CompleteDungeon` →
`RewardManager.AwardLootAndXPWithReturnsAsync`: count the clear, completion XP (10 × base XP of the dungeon level; a
level-1 hero's first clear gets at least enough to reach level 2, +5), one item from `LootGenerator.GenerateLoot(hero
level, dungeon level, hero)` ([../06-items/item-generation.md](../06-items/item-generation.md)), a charm roll
(`TryRollCharmLoot`), then a full heal. The orchestrator heals once more after cleanup and moves to
`DungeonCompletion`. In the window the summary is followed by the staged loot reveal (`LootRevealSession`); Continue
opens the inventory hub. MCP keeps a numbered menu (dungeon select, inventory, skill tree, travel, save and exit).

**8. Death.** A lost fight records a `FighterHistory` entry, writes the save as a tombstone
(`SaveCharacterAsync(markDead: true)`), and moves to `Death`
([progression-and-saves.md](progression-and-saves.md#how-it-works)). The run returns false up the chain and
`DungeonContext.End` closes it.

**Healing rules, in one table.**

| When | Heal |
|---|---|
| After a fight | none (`postFightHealPercent` 0) |
| Level-up (any time, mid-run included) | to full effective max HP (`LevelUpManager`) |
| Dungeon clear | to full (`RewardManager.HealPlayer`, then `DungeonRunRecovery`) |
| Leave early | to full (`DungeonRunRecovery`) |
| Search find, rules (HEAL, lifesteal) | their amount |

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/MainMenuHandler.cs` | new game, load, fighter roster |
| `Code/Game/TrainingGroundOfferHandler.cs`, `PreWeaponPathIntroHandler.cs`, `PreWeaponTrainingFlow.cs` | the opt-in tutorial dungeon |
| `Code/Game/WeaponSelectionHandler.cs`, `GameInitializationManager.cs`, `GameInitializer.cs`, `Code/Config/FirstSixtySeconds.cs` | weapon pick, starter gear, straight-in switch |
| `Code/Game/DungeonSelectionHandler.cs` | dungeon offer, custom level, site walk, `StartFirstDungeonAsync` |
| `Code/Game/DungeonRunnerManager.cs` | facade: builds orchestrator, room processor, encounter handler, reward manager; raises completed / death / exited events |
| `Code/Game/Dungeon/DungeonOrchestrator.cs` | the room loop, exit prompt, clear |
| `Code/Game/Dungeon/RoomProcessor.cs` | one room: entry, exploration, fights, search |
| `Code/Game/Dungeon/EnemyEncounterHandler.cs` | one fight: Combat state, `RunCombat`, death, kill XP, one-shot scaling |
| `Code/Game/Dungeon/RoomScouting.cs` | hidden d20 scouting |
| `Code/Game/DungeonExitChoiceHandler.cs` | CONTINUE / LEAVE prompt; headless and scoped deciders |
| `Code/Game/Dungeon/DungeonRewardManager.cs`, `Code/World/RewardManager.cs` | completion XP, loot, heal |
| `Code/Game/Dungeon/DungeonRunRecovery.cs` | shared leave / clear cleanup and heal |
| `Code/Game/DungeonCompletionHandler.cs`, `Code/Game/LootReveal/` | completion screen and staged reveal |
| `Code/World/ExplorationManager.cs` | exploration and search rolls |
| `Code/Combat/Rules/DungeonContext.cs` | run and room state for rules |

**Extension points.**

- A new run-level event for rules: raise it through `HeroEventHub.Raise` at the step above and register it in the
  trigger vocabulary ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- A new in-room step: add it to `RoomProcessor.ProcessRoom`; keep it free of player input (sims and MCP run the same path).
- A new end-of-run reward: `RewardManager.AwardLootAndXPWithReturnsAsync`, before the heal so new max HP is filled.

## Data and knobs

| Knob | Default (bal-v91) | Effect |
|---|---|---|
| `dungeonScaling.postFightHealPercent` | 0 | % of max HP healed after each won fight |
| `dungeonScaling.roomCountBase` / `roomCountPerLevel` / `maxRoomCount` | 2 / 0.5 / 4 | rooms per dungeon ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)) |
| `progression.enemyXPBase` / `enemyXPPerLevel` | 25 / 5 | base XP of a content level; room entry 0.5×, item 0.3×, clear 10× |
| `FirstSixtySeconds.StraightIntoFirstDungeon` / `ShowPathIntro` / `RandomStartingArmor` | true / false / false | code switches for the new-game flow |
| `GameSettings.ShowTrainingGroundOffer`, `PlayerHealthMultiplier` | GeneralSettings.json | tutorial offer, hero HP slider |
| `TraversalStrategyResolver.SmartThreshold` | 15 | Smart approach gate (code constant) |

## Connections

- Reads: the world's dungeons, rooms and enemies ([../07-world/README.md](../07-world/README.md)), the hero's build
  ([../05-heroes/character-model.md](../05-heroes/character-model.md)).
- Calls: combat ([../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md)), loot
  ([../06-items/item-generation.md](../06-items/item-generation.md)), XP and saves
  ([progression-and-saves.md](progression-and-saves.md)), rule events
  ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- Measured by: DUNGEONSIM real clear rate and fight length ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md),
  [../10-tools/balance-pipeline.md](../10-tools/balance-pipeline.md)).

## Loose ends

- **Halfway vs every room.** The design rule says the only in-dungeon choice is leaving at the halfway point; the code
  offers CONTINUE / LEAVE after every room except the last (`DungeonOrchestrator.RunDungeon`).
- **A sealed path skips the fight, boss room included.** Exploration runs on every room, the last one too; a hazard
  d20 > 10 sets `SkipToSearch`, so roughly 15% of rooms on the Random approach (6/20 × 1/2) and 5% on Smart skip their
  fight. The dungeon still counts as cleared.
- **One-shot scaling comes late.** `Dungeon.ScaleLevelUp` raises the level after enemies were spawned at generation, so
  it changes room-entry XP, completion XP, loot level and the search level, not the enemies, despite the "difficulty has
  increased" line.
- **Reward level.** `DungeonRewardManager` reads `CurrentDungeon.MaxLevel` into a variable it never uses;
  `DungeonManagerWithRegistry.GetCurrentDungeonLevel` takes `MinLevel` of the first generated dungeon in the list it is
  given. Equal today (min = max), and no theme is passed to `GenerateLoot` (no step reads it).
- **Dead reward path.** `RewardManager.AwardLootAndXPAsync` (prints to the log, also awards item XP for the reward) is
  reached only from `DungeonManagerWithRegistry.AwardLootAndXPAsync`, which nothing calls; the run uses
  `AwardLootAndXPWithReturnsAsync` (no item XP for the reward).
- `CORE_DESIGN_PASS_2026-11-17.md` plans Equip / Keep / Salvage after the loot reveal; the completion handler offers
  Continue only (the item stays in the bag).
