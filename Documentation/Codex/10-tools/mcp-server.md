[Codex](../README.md) › [Tools](README.md) › MCP server

# MCP server

The game runs headless as a Model Context Protocol server over stdio. In that mode an AI agent can play it, read its
state, tune live config and start balance jobs. The server uses the same game session as the sim bots, so an agent and
DUNGEONSIM play through one path.

**Zoom out:** [Tools](README.md) · **Related:** [simulation-and-bots.md](simulation-and-bots.md), [balance-pipeline.md](balance-pipeline.md), [screens-and-input.md](../08-ui/screens-and-input.md), [state-machine.md](../01-game-flow/state-machine.md)

## Design intent

- **The agent plays what a player plays.** Inputs are the game's own menu inputs. Each screen comes back as text with
  labeled choices, because the visual screens are drawn graphically and carry no menu text a program could read.
- **A dungeon is atomic.** Picking a dungeon runs every room in one input, and the swing-by-swing log comes back with
  the result. Combat takes no input, which matches the rule that nothing changes inside a dungeon.
- **stdout belongs to the protocol.** All game text and logging go to stderr, so nothing the game prints can corrupt
  the protocol stream. Child processes started by the server never inherit its stdin.
- **Balance jobs measure the server's own build.** They run the same measurements as the balance pipeline, in the
  background, so the numbers come from exactly the rules the server runs.
- **Automated writes to the active balance patch are blocked.** Live config edits stay in memory unless an explicit
  override allows a save.

## How it works

**Session lifecycle.**
1. The server starts with no game.
2. `start_new_game` creates a headless game and disposes any running one. `reset_game` starts a fresh run after a death
   or a broken state.
3. The session holds the game, a capture of every output line, a per-swing combat log, the agent's directive and the
   last dungeon run summary.
4. `save_game` saves the hero. Quit is disabled, because quitting would stop the server.
5. On shutdown the game is disposed.

**Play loop.**

```mermaid
sequenceDiagram
    participant A as Agent
    participant S as Server
    participant G as Game session
    A->>S: get_agent_context
    S->>G: read state
    S-->>A: screen, body, labeled choices, hints, player brief
    A->>S: handle_input(choice input)
    S->>G: send input (a dungeon pick runs every room)
    G-->>S: output lines, combat events
    S-->>A: next screen + NewEvents (swing log, loot, messages)
```

1. `get_agent_context` returns:
   - the screen: its state, its title, any open sub-screen (equip picker, compare, action sequence), and body lines.
     The body is what the screen shows as text: bag, side-by-side item comparison, strip and card pool, skill nodes,
     regions, completion and death summaries.
   - labeled choices, each with an input, a label and a recommended flag,
   - hints, a player brief (level, HP, XP, attributes) and the dungeon list,
   - the pending input mode (for example digit entry for a custom level),
   - the user's directive and the last run summary.
2. `handle_input` takes one choice's input exactly as given (`1`, `l`, `hub:tab:actions`, `cpi:replace:1:0`, ...).
   It returns the next screen plus `NewEvents`, the lines this input produced. Only the last 150 lines are returned, and
   a count of the omitted ones is included.
3. The swing log writes one line per swing: actor, card, roll, outcome, and both health bars after the swing. Statuses,
   kills and room clears get lines too. A dungeon run ends with a summary: levels, HP, XP and items gained.

Screens with a text description are weapon selection, the game hub, inventory, the skill tree, region travel, dungeon
completion and death. Other screens fall back to a generic choice list.

**Tools**

| Tool | Does |
|---|---|
| `get_agent_context` | current screen, body, labeled choices, hints, player brief, directive, last run summary |
| `handle_input` | send one input; returns the next screen and `NewEvents` |
| `get_item_details` | full item tooltip by bag number or slot, with the item worn in that slot |
| `get_action_details` | full card text by name or strip slot |
| `set_agent_directive` | store the user's strategy for the session, echoed by `get_agent_context` |
| `start_new_game` | new headless game (disposes a running one) |
| `reset_game` | fresh run after death or a broken state |
| `save_game` | save the current hero |
| `get_available_actions` | inputs valid on the current screen |
| `get_game_state` | full state snapshot |
| `get_player_stats` | hero stats |
| `get_current_dungeon` | dungeon in progress |
| `get_inventory` | bag and worn gear |
| `get_combat_state` | current fight state |
| `get_recent_output` | older output lines |
| `get_available_dungeons` | dungeons on offer |
| `list_variable_categories` / `list_variables` / `get_variables_by_category` | browse live config knobs |
| `get_variable` / `set_variable` | read / change one knob in memory |
| `save_variable_changes` | write config to disk; blocked by default because it would overwrite the active patch |
| `get_balance_context` | active patch, targets, and warnings (difficulty slider not 1, data folder override) |
| `start_dungeon_sim` | background DUNGEONSIM job: levels, patch, shards, heroes, dungeons, seed, classes, bot, region mix / theme, damage anchor overrides (`L=multiplier,...`) |
| `start_balance_loop` | background measure / solve / bot check over band midpoints ([balance-pipeline.md](balance-pipeline.md)) |
| `start_bo_solve` | background band solve: level, target, patch, knob, seed, tolerance, max rounds, Spark slots, anchor overrides |
| `start_balance_scan` | background wide scan: patch, median levels, dungeon levels, heroes, compare-with |
| `start_median_check` | background median catalog build check per level |
| `get_balance_job` | progress tail and, when done, the parsed result |
| `list_balance_jobs` / `cancel_balance_job` | list jobs / stop one |
| `run_combo_dice_roll_tests`, `run_action_sequence_tests`, `run_combat_system_tests`, `run_all_unit_tests`, `run_all_settings_tests`, `run_specific_test`, `run_system_tests` | run the game's self-checks and return their report |

**Balance jobs.**
- Only one job runs at a time, because each job uses every core. Starting a second job returns the running job's id.
- Every job runs against the server's own build and writes its result document to the run results folder.
- `get_balance_job` polls a job's progress and returns the result once the job finishes.

## System flow

```mermaid
flowchart LR
    AGENT["Agent"] <-->|"stdio protocol"| SRV["MCP server"]
    SRV --> SES["Game session<br/>(headless)"]
    SES --> CAP[("Output capture")]
    BUS["Combat events"] --> LOG["Swing log"]
    LOG --> CAP
    SES --> VIEW["Screen describer<br/>+ choice builder"]
    VIEW --> SRV
    CAP -->|"NewEvents"| SRV
    SRV --> JOBS["Balance jobs"]
    PATCH[("Balance patch,<br/>targets")] --> JOBS
    JOBS --> RES[("Run results")]
    SRV --> CFG[("Live config")]
```

- **Owns:** the game session, output capture, agent directive, last run summary, job table, and the in-memory config
  edits. All of it lasts for the server's lifetime; only `save_game` persists anything.
- **Reads:** game state for screens, combat events for the swing log, the balance targets and active patch for balance
  context.
- **Produces:** screen views, event lines, job results, and saves.
- **Protocol rule:** stdout carries only protocol messages. Everything else, including build and game text, goes to
  stderr.

## Data and knobs

| Setting | Meaning |
|---|---|
| new-event cap per input | 150 lines (older ones counted, not sent) |
| balance jobs | one at a time |
| legacy write override | allows `save_variable_changes` to write the active patch (off) |
| data folder override | reported by `get_balance_context` when set |

## Connections

- Screens and inputs it drives: [screens-and-input.md](../08-ui/screens-and-input.md), [state-machine.md](../01-game-flow/state-machine.md).
- Dungeon runs it reports: [dungeon-run.md](../01-game-flow/dungeon-run.md).
- Combat events it logs: [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Card and item text it returns: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- Live config and patches: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Jobs it starts: [balance-pipeline.md](balance-pipeline.md), [simulation-and-bots.md](simulation-and-bots.md).
