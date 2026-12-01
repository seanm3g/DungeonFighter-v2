[Codex](../README.md) › [Tools](README.md) › Simulation and bots

# Simulation and bots

`DF.exe` doubles as a headless tool: a first argument such as `DUNGEONSIM` runs a mode instead of the window. The
modes that matter play the real game loop with a bot making the player's choices, so a number measured here is what a
player would meet. The balance scripts shard these modes across cores and the Spark.

**Zoom out:** [Tools](README.md) · **Zoom in:** [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md) (Tools table, rules bot notes) · **Related:** [balance-pipeline.md](balance-pipeline.md), [rule-tooling.md](../03-rules/rule-tooling.md), [dungeon-run.md](../01-game-flow/dungeon-run.md), [item-generation.md](../06-items/item-generation.md)

## Design intent

- Measure through the real game, not a model of it: DUNGEONSIM drives `GamePlaySession` (the same path as MCP play)
  through rooms, room search, the exit prompt and rewards.
- One level at a time: the hero is raised to the level with a bag of the drops a player would have collected, then
  plays a fixed number of dungeons with XP held, so a result belongs to one level.
- Seeded and replayable: the same seed, code, data and patch give the same numbers on any machine; every tool run
  prints a `Provenance:` line so two results can be checked for comparability.
- The calibration bot is fast and rule-based (synergy bot, since fastbot-syn47, 2026-11-08). The simulating smart bot
  (~40× slower) is for finding the optimum and mining the rules bot, not for routine measurement.

## How it works

```mermaid
flowchart TD
    CLI["DUNGEONSIM --level L"] --> BATCH["ClassPlaythroughBatchRunner<br/>runs × classes, seeded scope per run"]
    BATCH --> RUN["ClassPlaythroughRunner<br/>GamePlaySession"]
    RUN --> RAISE["raise hero to L<br/>bag: 8 levels of drops"]
    RAISE --> HUB["hub: bot picks skills,<br/>gear, strip"]
    HUB --> DUN["dungeon (slot rotates 1-3)<br/>HP carried, XP held"]
    DUN -->|"HP < 50% at exit prompt"| LEAVE["retreat: full heal,<br/>no clear"]
    DUN --> HUB
    DUN --> REC["PlaythroughFightRecorder<br/>fight rows"]
    REC --> OUT["report + --json"]
```

**DUNGEONSIM** (`DungeonSimRunner`). Defaults: `--runs 6` heroes per class, `--dungeons 8` per hero, `--retreat-below
50`, `--bot synergy`. Each run raises a fresh hero to `--level` with normal level-up rules and a bag of
`max(4, level / 2)` drops per level for the 8 levels below (`StartLootPerLevel`; calibrated to L10 and L15 only), holds
XP so the hero stays at the level, and offers dungeons at exactly that level. The bot leaves at the dungeon's exit
prompt when HP is under the retreat percentage (leaving heals fully and counts as not cleared). The dungeon menu slot
rotates 1–3 per entry by seed (`--dungeon-slot N` pins one, before 2026-11-12 always slot 2); `--region-mix` /
`--region-theme` move runs across region themes. Tool overrides: `--material X` and `--affix stat:X|mod:Y` force every
loot roll, `--features-off region,dungeon,prefix,room,terrain,wander,demon,kits` switches enemy and room affix features
off. Output: clear / retreat / death per dungeon with 95% Wilson intervals, HP lost and hero actions per fight, killers;
`--json` adds per-dungeon outcomes and every fight row (strip, action uses, damage by source, slot swings, statuses,
gear, sets, skills, enemy affixes, room affix, rule fires and stopped chains), smart-bot decisions, skill and gear
decisions, milestones and gear-pass adoption.

**Seeds.** `--seed N` folds any 64-bit value into int range (`TuningCliArgs.GetSeedFlag`; before 2026-11-05 values above
int range were silently dropped). Each run gets `seed × 1,000,003 + menuSlot × 10,007 + runIndex` inside a seeded random
scope and an isolated game clock, so a run replays exactly whatever else is in the batch. DUNGEONSIM itself is unseeded
without `--seed`; `dungeon-sim.py` always passes one (default base 1).

**Headless modes** (`Code/Game/Program.cs`). Every mode below enables fast pacing, accepts `--patch <name|path>` for
that run, prints `Provenance:` first and stops with exit code 3 when the patch or a base of it failed to load
(`DF_ALLOW_DEFAULT_CONFIG=1` overrides), unless noted.

| Mode | Runner | What it answers |
|---|---|---|
| `DUNGEONSIM` | `DungeonSimRunner` | real dungeon clear at one level (above) |
| `PLAYTODEATHBATCH N` | `PlayUntilDeathBatch` | N playthroughs per class from L1 (or `--start-level`); `--stop-at-level`, `--retreat-below`, `--bot` (default basic), `--fights-json` |
| `PLAYTODEATH` | `PlayUntilDeath` | one playthrough until death |
| `RUNLOG` | `ClassPlaythroughRunner` | one playthrough traced fight by fight; `--class`, `--verbose`, `--bot` |
| `BUILDLAB` | `BuildLadderRunner` | each step of a build ladder (`build-ladders.json`) priced in kill time and HP lost |
| `FUNDMATRIX` | `FundamentalsMatrixRunner` | every weapon × enemy at one level, seeded; diagnostics, not targets |
| `FIGHTLOG` | `FundamentalsMatrixRunner` | one seeded fight event by event; `--strip` |
| `SEQLAB` / `ACTIONVALUE` | `SequenceLabRunner` | compare strips / price every action next to the weapon basic |
| `SKILLVALUE` | `SkillValueRunner` | every skill node at rank 1 and max |
| `STATVALUE` | `StatValueRunner` | exchange rates of item stats; feeds `ItemValueModel.StatRates` |
| `ITEMSTATS` | `LootStatsRunner` | real loot drops per level ([labs.md](labs.md)) |
| `CARDSNAP` | `CardSnapshotRunner` | seeded per-card behaviour snapshot; `--compare`, `--fires`, `--tooltips` (no fast pacing, `--patch` or Provenance) |
| `RULELINT`, `RULEREF`, `RULEPARSE <file>`, `RULECHECK <json>` | `RuleLint`, `RuleReference`, `RuleCorpus` | rule tools: [rule-tooling.md](../03-rules/rule-tooling.md) |
| `MCP`, `MCPSMOKE`, `PLAY`, `CLAUDE` | MCP server and players | [mcp-server.md](mcp-server.md) |
| `--run-tests`, `--run-test-filter`, `--list-test-suites`, `TEST` | `TestAssembly` | [testing.md](testing.md) |
| `PARSE`, `UPDATE_ACTIONS`, `PUSH_ACTIONS`, `PUSH_ACTION_MODEL`, `PUSH_SHEETS`, `PULL_SHEETS`, `AUDIT_ACTIONS_HEADERS` | sheet services | [content-pipeline.md](../09-data-and-config/content-pipeline.md) (no fast pacing) |
| `METRICS` | `BuildExecutionMetrics` | build and launch time summary |

`TUNESIM`, `WRSOLVE`, `LEVEL*`, `TUNING`, `PLAYTHROUGHTUNING` and the other win-rate modes print a removal notice and
exit 2. The fundamentals sims also take `--set path=value` for one config leaf.

**Bots.**

| Bot | Flag | Picks |
|---|---|---|
| synergy (default) | `--bot synergy` | rules bot plus `RulesSynergy`: gear first, then skills and strip scored by how well they feed the worn sets' triggers and learned nodes, verbs gated on gear (`verbWeights`), affix templates (`affixWeights`), cross-wire and Persistence node bonuses |
| rules | `--bot rules` | `PlaythroughRulesPolicy`: skills in the mined order, the home class's best-covered material set, strip from mined per-level lists topped up to `stripLength` (default 2), weapon type never changes |
| smart | `--bot smart` | `PlaythroughSmartPolicy`: every skill, gear and strip candidate scored by short seeded fights vs Wolf and Goblin (6 fights each, 2 in the screen pass, top 3 kept), adopted above ×1.02 (×0.97 for class-set moves) |
| basic | `--bot basic` | heuristic menus (`ClassPlaythroughPolicy`) and `PlaythroughGearPolicy` bag upgrades only |

Gear scoring is `ItemValueModel.Score(item, hero)`: power points (1 ≈ +1 weapon damage at 1.0× swing time), attribute
lines by the hero's attribute fit, tiered prefixes by rolled tier, base modifiers by strip coverage, extra slots and
in-class actions (2026-11-15 bot refresh). Unmined cards score `unminedBase` plus grant features; cadence-timed cards
are placed by `RulesSynergy.TimingPosition`.

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/Program.cs` | mode dispatch, `--patch`, Provenance, exit code 3, fast pacing (`ShouldEnableSimulationFastPacing`) |
| `Code/Game/Tuning/DungeonSimRunner.cs` | flags, report, JSON document, Wilson intervals |
| `Code/Game/Tuning/ClassPlaythroughBatchRunner.cs` | runs × classes, per-run seeded scope (`DeriveRunSeed`) |
| `Code/Game/Tuning/ClassPlaythroughRunner.cs` | one run: start level, bag, hold level, retreat policy (`DungeonExitChoiceHandler.HeadlessExitPolicy`), dungeon loop |
| `Code/Game/Tuning/ClassPlaythroughPolicy.cs` | menu inputs, dungeon slot rotation |
| `Code/Game/Tuning/PlaythroughRulesPolicy.cs` / `RulesSynergy.cs` / `PlaythroughSmartPolicy.cs` / `PlaythroughGearPolicy.cs` | the bots |
| `Code/Game/Tuning/Profiles/ItemValueModel.cs` | item scores for every bot |
| `Code/Game/Tuning/PlaythroughFightRecorder.cs` | fight rows (`PlaythroughFightRecord`) |
| `Code/Game/Tuning/RunProvenance.cs` | `build=<DF.dll hash> git=<commit>[+dirty] data=<GameData hash> patch=<name>@<hash>` |
| `Code/Game/Tuning/Profiles/TuningCliArgs.cs` | flag parsing, seed folding |
| `Code/Game/SimulationPacing.cs` | fast mode: pacing off, combat log instant |
| `Code/Game/Tuning/DeveloperSimMode.cs` | `ContinuePastZeroHp` scope for loss-severity sims |
| `Code/Game/Tuning/LegacyTuningWriteGuard.cs` | blocks automated writes to the active patch (`DF_ALLOW_LEGACY_TUNING_WRITES=1` overrides) |

**Builds.** Sim scripts run a built `DF.dll` from a tools folder: `Code/bin/BalanceTools` (default `--tools`) or
`Code/bin/ScanTools` (`balance-scan.py`). Only `balance-check.ps1`, `balance-scan.py` (without `--skip-build`) and the
dashboard's build button rebuild it; `dungeon-sim.py`, `bo-solve.py` and `balance-loop.py` do not, so local shards can
run stale code while Spark shards always run the current source. `simpool.py` warns when the local DLL is older than
`Code/` and Spark slots are in use. Scripts copy GameData to a scratch folder (minus `SIM_SKIP`: audio, art, logs,
`TuningRuns`) and point `DF_GAMEDATA_DIR` at it, since the death screen writes saves.

**Extension points.** A new fight metric: a field on `PlaythroughFightRecord`, filled by the recorder, then listed in
the `Fights` projection in `DungeonSimRunner`. A new bot rule: `PlaythroughRulesPolicy` (gear, strip) or a weight in
`synergy-bot.json` read by `RulesSynergy.SynergyData`. A new mode: a branch in `Program.Main` and its name in
`ShouldEnableSimulationFastPacing`.

## Data and knobs

| File | Read by | Holds |
|---|---|---|
| `GameData/TuningProfiles/rules-bot.json` | rules / synergy bot | `skillOrder`, `actionPriority`, `actionOrder`, optional `stripLength` per `Class@Level` (unset = 2); mined by `Scripts/rules-bot-mine.py`, climbed by `rules-bot-climb.py` |
| `GameData/CardSets/<id>/rules-bot.json` | same, with `DF_CARD_SET` | the set's card lists |
| `GameData/TuningProfiles/synergy-bot.json` | `RulesSynergy` | `minScore` 0.5, `setPieceGrowth` 0.25, `branchBonus` 1.0 (code default 0.35), `setNodeBonus` 0.25, `crossWireNodeBonus` 0.3, `persistNodeBonus` 0.2, `unminedBase` 0.35, `rules`, `verbWeights`, `affixWeights` |
| `GameData/TuningProfiles/build-ladders.json`, `hybrid-ladders.json` | BUILDLAB, `median-curve-solve.py` | the median catalog builds |
| `GameData/TuningProfiles/balance-targets.json` | scripts | targets ([balance-pipeline.md](balance-pipeline.md)) |
| `GameData/TuningProfiles/skill-tree-templates.json` | `skill-tree-tune.py` | node templates |
| `GameData/TuningRuns/` | everything | results, logs, `balance-loop/<run>/`, `surrogate/`, `cardsnap/`, `dash-*`, `mcp-*`; gitignored |

## Connections

- Plays the real loop: [dungeon-run.md](../01-game-flow/dungeon-run.md), [state-machine.md](../01-game-flow/state-machine.md).
- Loot it hands the bot: [item-generation.md](../06-items/item-generation.md).
- Rule fires it records: [events-and-resolution.md](../03-rules/events-and-resolution.md).
- Patches it loads: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Scripts that shard it: [balance-pipeline.md](balance-pipeline.md).

## Loose ends

- `CARDSNAP` is missing from `ShouldEnableSimulationFastPacing`: it gets no fast pacing, ignores `--patch`, prints no
  Provenance line and skips the missing-patch stop.
- `ItemValueModel`'s summary refers to an `ITEMVALUE` mode that does not exist.
- PLAYTODEATHBATCH defaults to the basic bot; BALANCE_PROCESS.md says playthrough survival in `balance-check.ps1`
  defaults to synergy, which is true only because the script passes `-Bot synergy`.
- `StartLootPerLevel` is calibrated to L10 / L15 only; DUNGEONSIM prints "bag calibrated to L10-L15 only" above L15.
- CLAUDE.md lists `BattleStatisticsCalculator` / `BattleExecutor` under balance tools; they serve the dev-only Battle
  Statistics screen and the Combat tuning panel, not the pipeline ([labs.md](labs.md)).
