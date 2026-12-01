[Codex](../README.md) › Tools

# Tools

Everything that runs the game without a player or around one: the headless modes in `DF.exe` and the bots that play
them, the Python balance pipeline that turns sim results into balance patches, the MCP server that lets an agent play
and run jobs, the test assembly, and the in-game labs. These tools change no game rule; they measure the game and write
data (balance patches, bot priorities, generated references) that other sections own.

```mermaid
flowchart LR
    subgraph DF["DF.exe"]
        MODES["headless modes<br/>DUNGEONSIM, BUILDLAB, ..."]
        BOTS["bots<br/>synergy / rules / smart"]
        MCPS["MCP server"]
        TA["TestAssembly"]
        LABS["labs<br/>dev build"]
    end
    PY["Scripts/*.py<br/>balance pipeline"] -->|"shards"| MODES
    PY -->|"Spark slots"| SPARK["DGX Spark"]
    MODES --> BOTS
    BOTS --> SESSION["GamePlaySession<br/>real game loop"]
    MCPS --> SESSION
    MCPS -->|"jobs"| PY
    MCPS --> TA
    TA --> DLL["DF.Tests.dll"]
    PY --> PATCH["balance patch<br/>overlay"]
    PY --> RUNS["GameData/TuningRuns"]
    DASH["balance dashboard<br/>:8765"] --> PY
```

| Page | Covers |
|---|---|
| [balance-pipeline.md](balance-pipeline.md) | balance philosophy and scope, scan → focus → paired confirm → gate, `balance-loop.py`, `balance-chain.py`, `bo-solve.py`, `balance-scan.py`, `balance-check.ps1`, `simstats.py`, the surrogate, fun metrics, the dashboard, the Spark pool |
| [simulation-and-bots.md](simulation-and-bots.md) | every `DF.exe` mode, DUNGEONSIM in detail, the four bots and `ItemValueModel`, seeds and `Provenance:`, tool builds, `TuningProfiles` / `TuningRuns` |
| [mcp-server.md](mcp-server.md) | launcher and build folders, the 38 tools, the agent play loop, balance jobs, test tools |
| [testing.md](testing.md) | `DF.Tests.dll`, `TestAssembly`, command-line flags, runners and key suites, the patch snapshot guard |
| [labs.md](labs.md) | Action Lab, Item Generation lab, ITEMSTATS, quick sims, the Testing panel, developer keys, the dev build flag |

## Key design decisions

- 2026-11-04: balance is judged on real dungeon clear rate and hero actions per fight from DUNGEONSIM, never on a
  single-fight win rate; the win-rate tuning stack and its modes were removed (they now exit with code 2).
- 2026-11-05: every decision is a paired comparison on fresh seeds, kept only when it beats noise
  (`simstats.beats_noise`), and the chain is judged on held-out seeds.
- 2026-11-08: the synergy bot (rules bot plus set / skill synergy) is the calibration bot in every sim and script.
- Tool runs are reproducible: seeded runs are bit-identical locally and on the Spark, every run prints
  `Provenance: build= git= data= patch=`, and a run whose patch chain fails to load stops with exit code 3.
- Tools never overwrite the active patch: solves write a new overlay patch, `LegacyTuningWriteGuard` blocks automated
  config writes, and test runs restore any patch file they touched.
- 2026-11-29: balance scope is L1–20 (bands 3 / 8 / 13 / 18) until further notice.
- Test code ships in its own assembly, loaded at runtime by name, so game builds carry none of it.

## Code roots

| Path | Holds |
|---|---|
| `Code/Game/Program.cs` | mode dispatch |
| `Code/Game/Tuning/` | DUNGEONSIM, playthrough runners, bots, provenance, write guard, Lab balance |
| `Code/Game/Tuning/Profiles/` | BUILDLAB, CARDSNAP, FUNDMATRIX / FIGHTLOG, SEQLAB / ACTIONVALUE, SKILLVALUE, STATVALUE, ITEMSTATS, `ItemValueModel`, CLI args |
| `Code/MCP/` | MCP server, tools, screen describer, combat log |
| `Code/Game/GamePlaySession.cs` | headless session shared by bots and in-process players |
| `Code/Tests/`, `Code/Utils/Testing/TestAssembly.cs` | test assembly and its loader |
| `Code/Game/ActionInteractionLab/`, `Code/UI/Avalonia/ActionInteractionLab/` | Action Lab |
| `Scripts/` | balance pipeline (`balance-*.py`, `bo-solve.py`, `dungeon-sim.py`, `simpool.py`, `simstats.py`, `surrogate*.py`, ...), `mcp-server.ps1`, `run-tests.ps1` |

## Data roots

| Path | Holds |
|---|---|
| `GameData/TuningProfiles/` | `balance-targets.json`, `rules-bot.json`, `synergy-bot.json`, `build-ladders.json`, `hybrid-ladders.json`, `skill-tree-templates.json` |
| `GameData/TuningRuns/` | every tool's results and logs (gitignored) |
| `GameData/Patches/Balance/` | balance patches the pipeline writes ([configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)) |
| `GameData/LabSnapshots/` | Action Lab hero snapshots |
| `.mcp.json`, `.claude/launch.json`, `.claude/commands/balance.md` | MCP server entry, dashboard launch config, `/balance` loop |

## Deep docs

- [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md): the full balance process, scan rows, tools table, knob history and
  measurement notes.
- [FUN_METRICS.md](../../FUN_METRICS.md): build diversity, material / affix balance, choice quality and fight dynamics.
- [EXPERIENCE_HARNESS_DESIGN.md](../../EXPERIENCE_HARNESS_DESIGN.md): the player-experience targets the scan reads.
- [RULE_WIRING.md](../../RULE_WIRING.md): what the rule tools and `RuleWiringTests` check
  ([rule-tooling.md](../03-rules/rule-tooling.md)).
- [TESTING_STRATEGY.md](../../TESTING_STRATEGY.md): older test plan, out of date (see [testing.md](testing.md#loose-ends)).
