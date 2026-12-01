[Codex](../README.md) › [Tools](README.md) › MCP server

# MCP server

`DF.exe MCP` runs the game headless as a Model Context Protocol server over stdio, so an AI agent can play it, read
its state, run the test suites and start balance jobs. The same headless session class drives the sim bots, so an agent
and DUNGEONSIM play through one code path.

**Zoom out:** [Tools](README.md) · **Zoom in:** `.cursor/skills/mcp-gameplay/SKILL.md` (agent play guide) · **Related:** [balance-pipeline.md](balance-pipeline.md), [testing.md](testing.md), [screens-and-input.md](../08-ui/screens-and-input.md), [state-machine.md](../01-game-flow/state-machine.md)

## Design intent

- An agent plays what a player plays: inputs are the game's own menu inputs, and the screen comes back as text with
  labeled choices, because the canvas draws menus itself and headless play would otherwise have none.
- A dungeon is atomic: picking one runs every room in one `handle_input` call, and the swing-by-swing log comes back
  as `NewEvents`. Combat takes no input (matches the game rule that nothing changes inside a dungeon).
- stdout belongs to the protocol. All game console text and logging go to stderr.
- Balance work over MCP runs the same scripts as the command line, as background jobs, against the server's own build,
  so a sim measures the code the server runs. Automated writes to the active patch are blocked.

## How it works

```mermaid
flowchart LR
    CLIENT["MCP client"] -->|stdio| PS["mcp-server.ps1"]
    PS -->|"rebuild if Code/ newer"| BUILD["Code/bin/_mcp/timestamp/<br/>DF.exe MCP"]
    BUILD --> HOST["DungeonFighterMCPServer<br/>WithToolsFromAssembly"]
    HOST --> TOOLS["McpTools (partial)"]
    TOOLS --> WRAP["GameWrapper<br/>GameCoordinator + OutputCapture"]
    WRAP --> SCREEN["AgentContextBuilder<br/>ScreenDescriber"]
    WRAP --> LOG["McpCombatLog<br/>CombatEventBus"]
    TOOLS --> JOBS["BalanceSimTools<br/>python Scripts/*.py"]
    TOOLS --> TESTS["TestRunner<br/>DF.Tests.dll"]
```

**Launch.** `.mcp.json` runs `powershell -File Scripts/mcp-server.ps1`. The script compares the newest `.cs`,
`.csproj`, `.axaml` or `.json` under `Code/` (skipping `bin`, `obj`, `Tests`, `.vs`) with the creation time of the
newest `Code/bin/_mcp/<timestamp>/`. When the source is newer it builds `Code/Tests/Tests.csproj` (game plus
`DF.Tests.dll`, which the test tools need) into a new timestamp folder, so a server still running from an old folder
never blocks the build; a failed build falls back to the previous folder. Old folders are deleted when nothing holds
them open. It then starts `DF.exe MCP` with `Start-Process -NoNewWindow` so the stdio handles pass through untouched.
`-Rebuild -BuildOnly` forces a build without serving.

**Start-up.** `Program.Main` sees `MCP`, sends `Console.Out` to stderr and calls `MCPServerProgram.RunMCPServer`, which
builds a generic host with `AddMcpServer().WithStdioServerTransport().WithToolsFromAssembly()` and logging to stderr.
The server's `GameWrapper` is handed to `McpToolState`, the static store every tool reads.

**Play loop.**

1. `get_agent_context`: `Screen` (title, sub-screen such as `EquipPicker` / `Compare` / `ActionSequence`, body lines),
   labeled `Choices` (input, label, `Recommended`), hints, player brief, dungeon list, `PendingInputMode`,
   `UserDirective`, `LastRunSummary`.
2. `handle_input` with a choice's `Input` exactly (`1`, `l`, `hub:tab:actions`, `cpi:replace:1:0`, ...). It returns
   the next screen plus `NewEvents`: the lines this input produced (combat log, loot, messages), the last 150
   (`GameWrapper.MaxNewEventsPerInput`) with `NewEventsOmitted` counting the rest.
3. `get_item_details` / `get_action_details` for full tooltips; `set_agent_directive` stores a strategy echoed every
   turn; `reset_game` / `start_new_game` start over. Quit is disabled (it would stop the server).

`ScreenDescriber` describes weapon selection, the hub, inventory, skill tree, region travel, dungeon completion and
death from the same state the renderers read; other screens fall back to `AgentChoiceBuilder`. `McpCombatLog`
subscribes to `CombatEventBus` and writes one line per swing (actor, action, roll, outcome, both health bars) plus
statuses, kills and room clears into `OutputCapture`.

**Registered tools** (38, all on the `[McpServerToolType]` partial class `McpTools`):

| Group | File | Tools |
|---|---|---|
| Agent play | `McpTools.AgentGameplay.cs` | `get_agent_context`, `set_agent_directive`, `get_item_details`, `get_action_details` |
| Game control | `McpTools.GameControl.cs` | `start_new_game`, `reset_game`, `save_game`, `handle_input`, `get_available_actions`, `get_game_state`, `get_player_stats`, `get_current_dungeon`, `get_inventory`, `get_combat_state`, `get_recent_output`, `get_available_dungeons` |
| Balance jobs | `McpTools.BalanceSims.cs` | `get_balance_context`, `start_dungeon_sim`, `start_balance_loop`, `start_bo_solve`, `start_balance_scan`, `start_median_check`, `get_balance_job`, `list_balance_jobs`, `cancel_balance_job` |
| Tests | `McpTools.Agents.cs` | `run_combo_dice_roll_tests`, `run_action_sequence_tests`, `run_combat_system_tests`, `run_all_unit_tests`, `run_all_settings_tests`, `run_specific_test`, `run_system_tests` |
| Variables | `McpTools.Variables.cs` | `list_variable_categories`, `list_variables`, `get_variable`, `set_variable`, `save_variable_changes`, `get_variables_by_category` |

**Balance jobs** (`BalanceSimTools`). `get_balance_context` reports the active patch, the targets file and warnings
(`enemyHealthMultiplier` ≠ 1, `DF_GAMEDATA_DIR` set). Each `start_*` runs `python Scripts/<script>.py` from the repo
root with `--tools` = the server's own build folder and `--json GameData/TuningRuns/mcp-<id>-<time>.json`, stdin
redirected so a child never reads the protocol channel. One job at a time (each fills every core); `get_balance_job`
returns the output tail and the parsed JSON when done. `DF_PYTHON` picks the interpreter.

**Variables.** `set_variable` edits the live config; `save_variable_changes` would write the active patch and is
blocked by `LegacyTuningWriteGuard` unless `DF_ALLOW_LEGACY_TUNING_WRITES=1`.

## Architecture

| File / class | Role |
|---|---|
| `Scripts/mcp-server.ps1`, `.mcp.json` | build-if-stale launcher |
| `Code/MCP/MCPServerProgram.cs`, `DungeonFighterMCPServer.cs` | host, stdio transport, stderr logging |
| `Code/MCP/McpTools*.cs` | tool surface (attributes, descriptions), delegates to `Code/MCP/Tools/*` |
| `Code/MCP/Tools/McpToolState.cs` | shared `GameWrapper`, agent directive, last run summary, variable editor |
| `Code/MCP/GameWrapper.cs` | headless `GameCoordinator`, `HandleInputForAgent`, dungeon-run summary |
| `Code/MCP/OutputCapture.cs`, `McpCombatLog.cs` | captured lines, per-swing log |
| `Code/MCP/AgentContextBuilder.cs`, `AgentChoiceBuilder.cs`, `Screens/ScreenDescriber.cs` | agent view of the screen |
| `Code/MCP/Tools/BalanceSimTools.cs` | balance job runner |
| `Code/MCP/Tools/TestTools.cs`, `Tools/Utilities/TestRunner.cs` | test suites via `TestAssembly`, console captured |
| `Code/Game/GamePlaySession.cs` | session over `GameWrapper` for in-process players: sim bots (`ClassPlaythroughRunner`), `PLAY`, `CLAUDE`, `PLAYTODEATH`, `MCPSMOKE` |

**Extension points.** A new tool: a static method with `[McpServerTool(Name = ...)]` and `[Description]` on a
`McpTools` partial (the only class marked `[McpServerToolType]`), delegating to a class in `Code/MCP/Tools/` through
`McpToolExecutor.ExecuteAsync`. A new screen for agents: a case in `ScreenDescriber.Describe`.

## Data and knobs

| Setting | Meaning |
|---|---|
| `.mcp.json` `dungeonfighter` | server entry for Claude Code |
| `Code/bin/_mcp/<timestamp>/` | one build per source change |
| `DF_PYTHON` | python for balance jobs (default `python`) |
| `DF_GAMEDATA_DIR` | GameData override (reported by `get_balance_context`) |
| `DF_ALLOW_LEGACY_TUNING_WRITES` | `1` lets `save_variable_changes` write the active patch |

## Connections

- Screens and inputs it drives: [screens-and-input.md](../08-ui/screens-and-input.md), [state-machine.md](../01-game-flow/state-machine.md).
- Dungeon runs it reports: [dungeon-run.md](../01-game-flow/dungeon-run.md).
- Combat events it logs: [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Balance scripts it starts: [balance-pipeline.md](balance-pipeline.md). Test suites it runs: [testing.md](testing.md).

## Loose ends

- The loot tools in `Code/MCP/Tools/LootTuningTools.cs` and `Tools/LootTuning/*` (`get_rarity_distribution`,
  `generate_item_batch`, `generate_single_item`, `reload_loot_data`, `analyze_*`, `validate_loot_tables`,
  `test_edge_cases`) carry `[McpServerTool]` but sit on classes without `[McpServerToolType]`, so the server does not
  expose them. The same holds for the attributes on the other `Tools/*` classes (harmless: `McpTools` wraps them).
- `.cursor/skills/mcp-gameplay/SKILL.md` lists `run_class_playthrough_batch` and `get_class_playthrough_report`; no
  such tools exist.
- CLAUDE.md names the tool groups `GameControlTools`, `NavigationTools`, `InformationTools`; the exposed surface is the
  `McpTools` partials above, and those classes are internal helpers.
