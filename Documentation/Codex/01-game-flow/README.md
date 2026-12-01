[Codex](../README.md) › Game flow

# Game flow

How a session moves from launch to a dead or saved hero: the program entry and its headless modes, the state machine
every screen hangs off, the loop of hub → dungeon → rooms → fights → rewards, and the progression and save layer that
carries a hero between runs. The player makes choices at the hub (gear, strip, skills, dungeon, region); inside a
dungeon the run plays itself and the one decision is continue or leave between rooms. HP carries across the whole run:
the hero full-heals only on a level-up, a clear or leaving.

```mermaid
flowchart LR
    P["Program.Main"] -->|"GUI"| APP["Avalonia App<br/>GameCoordinator"]
    P -->|"MCP / DUNGEONSIM / ..."| HL["headless modes"]
    APP --> SM["GameStateManager<br/>GameState"]
    SM --> MM["MainMenu"]
    MM -->|"New"| NEW["Training Ground offer<br/>→ weapon pick"]
    MM -->|"Load"| HUB["GameLoop hub<br/>(inventory)"]
    NEW -->|"straight in"| RUN
    HUB -->|"dungeon select"| RUN["dungeon run<br/>rooms + fights"]
    RUN -->|"clear: XP, loot, heal"| DC["DungeonCompletion"]
    RUN -->|"leave: heal, no rewards"| HUB
    RUN -->|"hero dies"| DEATH["Death<br/>tombstone save"]
    DC --> HUB
    DEATH --> MM
    RUN -.->|"XP per room / kill"| LV["level-up<br/>full heal"]
```

| Page | What it covers |
|---|---|
| [state-machine.md](state-machine.md) | `Program` entry and headless modes, `GameCoordinator`, the `GameState` enum, `GameStateManager` / validator / dev-only states, the multi-character registry and `CharacterContext`, input routing per state |
| [dungeon-run.md](dungeon-run.md) | New game to first fight, the hub, dungeon select, `DungeonOrchestrator` room loop, exploration and search, encounters, the continue / leave prompt and scouting, completion and rewards, death, healing rules |
| [progression-and-saves.md](progression-and-saves.md) | XP sources and the XP curve, `LevelUpManager` (stats, HP, class point, ONLEVELUP), system unlocks, save / load (`CharacterSaveService`), file naming, dead records, fighter history, clones |

## Key design decisions

- **No input inside a dungeon** (2026-11-29). After dungeon select the fights play out from the build; the only call is
  continue or leave between rooms ([dungeon-run.md](dungeon-run.md#loose-ends) notes the code offers it after every room).
- **No post-fight heal** (2026-10-12). Full heal only on level-up, dungeon clear or leaving early;
  `dungeonScaling.postFightHealPercent` is 0.
- **Straight into the first fight** (Rebuild 1.8). New game → Training Ground offer → weapon pick → the first room of
  the lowest-level dungeon on offer; no menus first (`FirstSixtySeconds`).
- **The inventory is the hub.** The windowed game shows the inventory screen in `GameLoop`; the numbered game-loop menu
  is kept for MCP agents.
- **Death is permanent.** A loss writes the save as a `_dead.json` tombstone at once; only a dev build offers a clone.
- **Systems arrive on their first event** (Rebuild 0.3), not at fixed levels (`SystemUnlocks`).

## Code roots

| Path | Holds |
|---|---|
| `Code/Game/Program.cs` | entry point, headless mode dispatch |
| `Code/Game/Game.cs` | `GameCoordinator`: handler wiring, screen show methods |
| `Code/Game/GameStateManager.cs`, `GameState.cs`, `GameStateValidator.cs`, `CharacterStateManager.cs`, `CharacterRegistry.cs` | state machine and character registry |
| `Code/Game/Input/GameInputRouter.cs`, `Code/Game/Services/HandlerInitializationService.cs`, `Code/Game/Handlers/HandlerInitializer.cs` | input routing and handler graph |
| `Code/Game/Dungeon/` | `DungeonOrchestrator`, `RoomProcessor`, `EnemyEncounterHandler`, `DungeonRewardManager`, `RoomScouting`, `DungeonRunRecovery` |
| `Code/Game/*Handler.cs` | one handler per screen (main menu, weapon pick, dungeon select, exit choice, completion, death, region travel) |
| `Code/Game/Stable/` | the Stable: several heroes running dungeons side by side |
| `Code/Game/Progression/XPRewardSystem.cs`, `Code/Entity/CharacterProgression.cs`, `Code/Entity/LevelUpManager.cs` | XP and levels |
| `Code/Entity/Services/`, `Code/Entity/Save/`, `Code/Entity/CharacterSaveManager.cs` | save / load |

## Data roots

| File / key | Used for |
|---|---|
| `GameData/character_*_save.json`, `character_*_dead.json` | live saves and death tombstones |
| `GameData/fighter_history.json` | the History log of fallen fighters |
| `GameData/GeneralSettings.json` | `GameSettings` (Training Ground offer, health multiplier, card set) |
| `progression.*` (balance patch) | XP per content level (`enemyXPBase` 25, `enemyXPPerLevel` 5) |
| `dungeonScaling.*` (balance patch) | room count, `postFightHealPercent` 0 |
| `character.*`, `attributes.*` (balance patch) | HP per level and curve, stats per level |

## Deep docs (L3)

- [RULE_WIRING.md](../../RULE_WIRING.md): the run's rule events (ONDUNGEONSTART, ONROOMENTER, ONDUNGEONCLEAR, ONLEVELUP,
  ONDEATH) and `DungeonContext`.
- [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md): the dungeon reward roll and load-time item migration.
- [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md): how clear rate and fight length are measured on real runs.
