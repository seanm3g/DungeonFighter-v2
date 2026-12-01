[Codex](../README.md) › Game flow

# Game flow

How a session moves from launch to a saved or dead hero: the game-state model every screen hangs off, the loop of
hub → dungeon → rooms → fights → rewards, and the progression and save layer that carries a hero between runs. The
player makes choices at the hub (gear, strip, skills, dungeon, region); inside a dungeon the run plays itself, and the
one decision is continue or leave between rooms. HP carries across the whole run: the hero full-heals only on a
level-up, a clear or leaving.

```mermaid
flowchart LR
    LAUNCH["launch"] -->|"window"| MENU["Main menu"]
    LAUNCH -->|"headless mode"| HL["agents, sims, tools<br/>(same game flow)"]
    MENU -->|"new"| NEW["Training Ground offer<br/>→ weapon pick"]
    MENU -->|"load save"| HUB["Hub"]
    NEW -->|"weapon picked"| INV["Inventory"]
    INV -->|"leave"| HUB
    HUB -->|"dungeon pick"| RUN["Dungeon run<br/>rooms + fights"]
    RUN -->|"XP per room / kill"| PROG["Progression<br/>level-up, full heal"]
    RUN -->|"clear: XP, item, heal"| DONE["Completion<br/>loot reveal"]
    RUN -->|"leave: heal, no rewards"| HUB
    RUN -->|"hero dies"| DEATH["Death<br/>save becomes a tombstone"]
    DONE --> HUB
    DEATH --> MENU
    PROG --> SAVE[("hero save")]
    HUB -->|"save & quit, close"| SAVE
```

| Page | What it covers |
|---|---|
| [state-machine.md](state-machine.md) | the game-state model: states, who owns input in each, transitions, developer-only states, several heroes at once, headless play |
| [dungeon-run.md](dungeon-run.md) | new game to first fight, the hub, dungeon pick, the room loop, exploration and search, fights, continue / leave and scouting, clear and rewards, death, healing rules |
| [progression-and-saves.md](progression-and-saves.md) | XP sources and the XP bar, level-up rewards, the system unlock ladder, what a save holds, when it is written and loaded, naming, tombstones, history, load-time migrations |

## Key design decisions

- **No input inside a fight** (2026-11-29). After the dungeon pick the fights play out from the build; the hero's only
  call is continue or leave, offered after every room except the last.
- **No post-fight heal** (2026-10-12). Full heal only on level-up, dungeon clear or leaving early
  (`dungeonScaling.postFightHealPercent` 0).
- **A new hero starts in the inventory** (2026-11-30). New game → Training Ground offer → weapon pick → the inventory,
  where the hero sees its starter kit and strip before anything else; leaving the inventory lands on the hub, where the
  player picks the first dungeon. (From 2026-11-18 to 2026-11-30 the weapon pick went straight into the first room.)
- **The inventory is the hub.** Between runs the windowed game shows the inventory screen, with buttons for dungeon
  pick, skill tree, region travel, trade-up and the main menu. Agents get a numbered menu with the same options.
- **Death is permanent.** A lost fight turns the save into a tombstone at once; it can never be loaded again.
- **Systems arrive on their first event** (2026-11-18), not at fixed levels: the unlock ladder is per hero and saved.

## Data sets owned

| Data | Holds |
|---|---|
| Hero saves (`character_{id}_save`) | one per living hero ([progression-and-saves.md](progression-and-saves.md#system-flow)) |
| Hero tombstones (`character_{id}_dead`) | the save of a dead hero, flagged dead |
| Fighter history (`fighter_history`) | one record per fallen fighter |
| Stable closed list (`stable_closed`) | heroes the player closed out of the Stable |
| GeneralSettings | `ShowTrainingGroundOffer`, `PlayerHealthMultiplier`, `cardSet` and other player settings |
| `progression.*`, `character.*`, `attributes.*`, `dungeonScaling.*` (balance patch) | XP, HP and attribute growth, room counts, post-fight heal |
