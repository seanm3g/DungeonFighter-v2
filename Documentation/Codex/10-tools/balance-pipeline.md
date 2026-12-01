[Codex](../README.md) › [Tools](README.md) › Balance pipeline

# Balance pipeline

The scripts that measure and tune difficulty: real dungeons simulated by bots, compared with designer targets, solved
one knob band at a time and kept only when a paired fresh-seed check beats noise. The output is a new balance patch;
nothing here edits the active patch in place.

**Zoom out:** [Tools](README.md) · **Zoom in:** [BALANCE_PROCESS.md](../../BALANCE_PROCESS.md), [FUN_METRICS.md](../../FUN_METRICS.md) · **Related:** [simulation-and-bots.md](simulation-and-bots.md), [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md), [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)

## Design intent

- Balance is judged on **real dungeon clear rate** (`realClearAnchors`) and **fight length** in hero actions
  (`heroTurnsAnchors`), measured by DUNGEONSIM: HP carried between fights, no post-fight heal, the bot retreats below
  50% HP. Single-fight win rate is never a target; the win-rate tuning stack was removed 2026-11-04.
- Two enemy knobs per 5-level region band: **health bands set fight length**, **damage bands set clear rate**. Regions
  cycle every 5 levels and differ a lot, so a band is measured at its midpoint (3, 8, 13, ...).
- Scope (designer, 2026-11-29): balance only to L20, bands 3 / 8 / 13 / 18, until further notice. Later class curves
  are stale.
- Class parity comes from visible content (cards, gear, skill trees). The class damage / HP multipliers were retired
  2026-11-30; there is no per-class knob.
- Every comparison is paired (base and candidate on the same seeds) and every decision is confirmed on seeds the
  choice never saw. 2026-11-05 overnight: a 4.0 → 2.85 gain on the confirm seeds read 3.14 → 2.96 held out.
- Balance is only half the picture: build diversity, material / affix parity and fight shape are judged by the fun
  metrics ([FUN_METRICS.md](../../FUN_METRICS.md)), not by clear rate.

## How it works

The loop is **scan → focus → paired fresh-seed confirm → gate**, driven by the `/balance` command
(`.claude/commands/balance.md`) or by hand.

```mermaid
flowchart LR
    SCAN["scan<br/>balance-scan.py<br/>or loop measure"] --> FOCUS["focus<br/>balance-loop solve<br/>(bo-solve per cell)"]
    FOCUS --> CONF["paired confirm<br/>other fresh seeds"]
    CONF -->|"beats noise"| OVL["overlay patch<br/>base: previous"]
    CONF -->|"no gain"| DROP["cell dropped"]
    OVL --> HOLD["held-out measure"]
    HOLD --> GATE["gate<br/>balance-check.ps1"]
    GATE --> ASK["ask, then activate<br/>PatchProfile.json"]
```

1. **Measure / scan.** `balance-loop.py measure --patch <p> --ref <old>` runs `dungeon-sim.py` at every level on 4
   seeds (default 7101–7104, 16 shards × 2 heroes per class per seed) and prints, per band: clear vs target, hero
   actions vs target, per-class clear, class spread, and per-dungeon clear. `balance-scan.py` is the wider quick look:
   the median catalog build grid (BUILDLAB) at every matrix level plus 2 heroes × 4 dungeons per class at L8/18/33/48,
   ranked findings with a focus command each (per enemy, pacing, action variety, identity, strips). Its sample is
   heroes, not dungeons, so it only catches gross misses.
2. **Solve.** `balance-loop.py solve --knob damage|health --next <p2>` diagnoses on 4 seeds (8101–8104), picks every
   band whose gap exceeds max(floor, 2 SE) (floors: 3 clear points, 0.8 hero actions), runs `bo-solve.py` on each, and
   writes a candidate.
3. **Paired confirm.** Base and candidate run on 4 other seeds (8201–8204). A cell is kept when its gap to target
   shrinks by more than max(1 point, 2 SE) (`simstats.beats_noise`; 0.3 for health). Bands no solve touched must read
   identically on both (determinism check). Kept cells become an overlay patch (`"base": "<p>"`).
4. **Held-out check.** `measure` the result against the start patch on new seeds; `botcheck` compares the bot's hero
   actions with the median build's turns (flag outside 1/1.33–1.33×).
5. **Gate.** `balance-check.ps1 -Patch <candidate>` once, before proposing it. Ask before activating; commit the patch
   with `git add -f` (the folder is gitignored).

`balance-chain.py --start <p> --first <N> --steps health,damage` runs solves back to back (each on the last step's
patch, fresh seeds `--seed-base 8000 + 200 × step`), then a held-out measure on 9901–9904 and a botcheck. It refuses
held-out seeds that a step also used. The 2026-11-30 lunch chain ran `--levels 3,8,13,18` with patch prefix `bal-v`.

**bo-solve.** One band of one curve: clear rate is modelled as `logit p(s) = logit(target) + slope × (ln s − ln s*)`
with an exact grid posterior over (s*, slope). Each round runs one fresh-seed `dungeon-sim.py` batch at the scale that
shrinks the uncertainty on s* most, and stops when the 90% interval is within `--tolerance` (0.10) or after
`--max-rounds` (12). Health uses a log-log fit to hero actions. Checked 2026-11-04 at L10: five solves within 5.5% of
a 2,879-dungeon reference at 530–780 dungeons; the old bisection (`dungeon-sim.py --solve`) was up to 27% off.

**Statistics** (`simstats.py`, shared by every script): a shard's dungeons share heroes, so rate intervals are t
intervals over cluster (shard or hero) rates, never narrower than the Wilson interval on the pooled count; patch
comparisons are paired per-seed differences. A 16-hero-per-class read still moves ±10 points between seeds.

**Surrogate.** `surrogate-data.py` runs DUNGEONSIM shards on patch copies whose knobs (`KNOBS`) are scaled at random
(each moves with probability 0.5, log-uniform) and appends to `GameData/TuningRuns/surrogate/dataset.jsonl`;
`surrogate.py train|predict|sweep|solve|check` fits LightGBM per base patch (`model-<patch>.pkl`). Screening only:
gaps under ~6 points are noise, and any code, item, bot or patch change makes it stale. The loop does not use it, and
`bo-solve --prior surrogate` is unvalidated.

**Fun metrics.** `diversity-report.py report|grid` reads raw shards (`dungeon-sim.py --keep DIR`) for build diversity,
material and affix balance, choice quality and fight dynamics. Forced grids price one material (`--material X`) or
affix (`--affix stat:X` / `mod:Y`) per run; `feature-test.py` prices enemy / room affix features with paired
`--features-off` runs.

**Compute.** Every script takes `--spark` (default `auto`): 18 slots on the DGX Spark when `ssh spark` answers, else 0
(`DF_SPARK=0` forces local, `DF_SPARK=N` forces N). `simpool.py` gives each shard the first free slot, republishes the
linux-arm64 build to `~/df/app` when `Code/` changed, and uploads the session's scratch GameData; with
`DF_GAMEDATA_DIR` set, seeded shards are bit-identical on both machines (checked 2026-11-04, 80 shards).

## Architecture

| File | Role |
|---|---|
| `Scripts/balance-loop.py` | `measure`, `solve`, `botcheck`, `export`; writes `GameData/TuningRuns/balance-loop/<run>/` (log, per-seed sim JSON, `simcache.json` reusing identical seeded sims by patch content) |
| `Scripts/balance-chain.py` | sequence of `solve` steps + held-out `measure` + `botcheck` |
| `Scripts/bo-solve.py` | Bayesian band solve, one `dungeon-sim.py` pool per solve |
| `Scripts/dungeon-sim.py` | shards DUNGEONSIM on a scratch GameData copy; `--anchor`, `--material`, `--affix`, `--features-off`, `--keep`, `--overlay` |
| `Scripts/balance-scan.py` | quick wide look; builds into `Code/bin/ScanTools`; `--compare`, `--from` re-analysis |
| `Scripts/balance-check.ps1` | gate: median build check, PLAYTODEATHBATCH survival to L10, dungeon clear rows, ITEMSTATS rarity; PASS / UNSURE / FAIL |
| `Scripts/median-curve-solve.py` | median catalog build (BUILDLAB) turns per level; `--check` for the gate and botcheck |
| `Scripts/simstats.py` | `wilson`, `cluster_interval`, `mean_se`, `paired_gap_change`, `beats_noise` |
| `Scripts/simpool.py` | local + Spark shard pool, `SIM_SKIP` folders, stale-DLL warning |
| `Scripts/balancepatch.py` | patch read / write / overlay resolve / band edit for every script |
| `Scripts/surrogate-data.py`, `surrogate.py` | surrogate data and model |
| `Scripts/diversity-report.py`, `feature-test.py`, `material-solve.py`, `affix-solve.py`, `dungeon-calibrate.py`, `enemy-env-report.py` | fun metrics and layer solves |
| `Scripts/balance-dashboard.py` | local page on 127.0.0.1:8765 (launch config `balance-dashboard`) |
| `Code/MCP/Tools/BalanceSimTools.cs` | the same scripts as MCP background jobs ([mcp-server.md](mcp-server.md)) |

**Dashboard.** Starts `dungeon-sim`, `bo-solve`, `balance-scan`, `fun-report`, `material-grid` and `affix-grid` jobs
(one sim job at a time), builds `Code/bin/BalanceTools`, lists every balance script running on the PC with an ETA,
shows the Spark's load, build freshness and vLLM container, and a "Balance layers" view (curve, class parity and
identity, materials, affixes, diversity, fight dynamics, per-enemy findings) read from the newest result file of each
kind. Logs and results go to `GameData/TuningRuns/dash-<id>.*`.

**Extension points.** A new knob family: a curve in `balancepatch.py` (`get_curve`, `set_band`), a target reader and a
cell rule in `cmd_solve`, a model in `bo-solve.py`. A new scan finding: a reader over DUNGEONSIM's `Fights` rows in
`balance-scan.py` (the runner writes the fields; [simulation-and-bots.md](simulation-and-bots.md)).

## Data and knobs

| File / key | Default | Meaning |
|---|---|---|
| `GameData/TuningProfiles/balance-targets.json` `realClearAnchors` | L1 92, L10 85, L15 65, L20 70, L35 70, L50 65, L75 30, L100 0 | dungeon clear % target, linear between levels |
| `heroTurnsAnchors` / `heroTurnsTarget` | L1 3 → L10 10; 10 after | hero actions per fight |
| `realClearTolerance` / `heroTurnsTolerance` | 4 / 1.5 | gate tolerance |
| `classParityMaxSpread` | 10 | best vs worst class clear points per band |
| `retreatBelowHpPercent` | 50 | bot leaves a dungeon below this % HP |
| `experience` | see file | scan bands: close calls 5–15%, one-shot ≤ 25%, miss streak ≤ 10%, length CV ≥ 0.25, class signatures |
| `winRateAnchors`, `fightsPerDungeon`, `realClearTarget`, `realClearCheckLevel` | — | legacy; only `realClearCheckLevel` (10) still sets balance-check's playthrough row |
| `GameData/GeneralSettings.json` `enemyHealthMultiplier` | 1 | every sim inherits it; anything else scales every result |
| `DF_SPARK`, `DF_SPARK_HOST`, `DF_SPARK_APP_PER_HASH` | auto, `spark`, off | Spark slots, host, per-source-hash app folder |

Patch files, overlays and `PatchProfile.json` are described in
[configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).

## Connections

- Runs DUNGEONSIM, BUILDLAB, PLAYTODEATHBATCH and ITEMSTATS: [simulation-and-bots.md](simulation-and-bots.md).
- Writes balance patches: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Region bands and dungeon themes it measures: [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Enemy curves it tunes: [enemies.md](../07-world/enemies.md).
- Agents run it over MCP: [mcp-server.md](mcp-server.md).

## Loose ends

- The dashboard's bo-solve job passes `--scope level|band`, which `bo-solve.py` does not define (argparse exits with an
  error). The flag is `--range lo-hi`.
- `balance-loop.py --knob class` was removed 2026-11-30, but its docstring and `bo-solve.py --knob class:<Class>` still
  offer it; `classBalance.<class>.damageCurve` is loaded and never applied (`ClassMultipliers.DamageCurve`), so a class
  solve moves nothing. `surrogate-data.py` still samples the dead `classHealth` / `classDamage` knobs.
- `balance-loop.py --levels` defaults to all 15 midpoints (3–73) and `balance-chain.py --prefix` to `fastbot-v`; the
  L20 scope and `bal-v` naming have to be passed by hand.
- BALANCE_PROCESS.md states clear 99% → 90% at L1–L10 and 3 → 11 hero actions; the targets file says 92 → 85 and 3 →
  10 (its `targetNotes` still says 99 → 90). `/balance` says "~11 hero actions from L11".
- `balance-scan.py`'s docstring says ~3 min; BALANCE_PROCESS.md and CLAUDE.md say ~8.
- `GameData/TuningProfiles/README.md` does not list `synergy-bot.json`.
