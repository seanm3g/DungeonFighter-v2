[Codex](../README.md) › [Tools](README.md) › Balance pipeline

# Balance pipeline

How difficulty is measured and tuned: bots play real dungeons headless, the results are compared with designer
targets, and enemy curves are solved one band and one knob at a time. A change is kept only when a paired check on
seeds it never saw shows that it beats noise. The output is a new balance patch layered over the old one. The active
patch is never edited in place.

**Zoom out:** [Tools](README.md) · **Related:** [simulation-and-bots.md](simulation-and-bots.md), [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md), [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md), [enemies.md](../07-world/enemies.md)

## Design intent

- Balance is judged on what a player meets: **real dungeon clear rate** and **fight length** in hero actions per fight.
  Both come from full dungeon runs in which HP carries between fights, nothing heals after a fight, and the hero
  retreats below 50% HP.
- Single-fight win rate is not a target (retired 2026-11-04). A fight starts at full HP only in the first room, so a
  per-fight win rate hides attrition across a dungeon. For example, a 95% fight win rate over about 8 fights clears
  only about 66% of dungeons. It also made both an easy-to-play bot and a strong bot look "balanced" at the same time.
- Each 5-level region band has two enemy knobs: **health sets fight length**, **damage sets clear rate**. Region themes
  cycle every 5 levels and differ a lot: at equal damage, Air clears about 35 points under Fire and Forest. A band is
  therefore measured at its midpoint level (3, 8, 13, 18, ...), never at a band edge.
- Class parity comes from visible content: cards, gear and skill trees. Hidden per-class damage and HP multipliers were
  retired on 2026-11-30. Class spread is measured and reported, but no knob solves it.
- Scope (designer, 2026-11-29): balance only L1–20, which is the band midpoints 3 / 8 / 13 / 18, until further notice.
  Later bands are left as they are.
- Every decision is paired: the base and the candidate run on the same seeds. Every decision is also confirmed on seeds
  the choice never saw. In the 2026-11-05 overnight run, a gain of 4.0 → 2.85 on the seeds used to pick a change read
  only 3.14 → 2.96 on held-out seeds.
- Difficulty is half the picture. Build variety, material and affix parity, and fight shape are judged separately by
  the experience metrics below.

## How it works

**What is measured.** These numbers come from a level band, with every class and several heroes per class:

| Measure | Definition | Target |
|---|---|---|
| Clear rate | dungeons cleared / dungeons entered (a retreat or a death counts as not cleared) | `realClearAnchors`, linear between anchors |
| Fight length | mean hero actions per fight in real dungeons | `heroTurnsAnchors`, then `heroTurnsTarget` |
| Class spread | best minus worst class clear rate in the band | ≤ `classParityMaxSpread` (10 points) |
| Dungeon spread | best minus worst of the band's three dungeon themes | reported |
| Bot vs median build | the bot's hero actions per fight compared with the median catalog build's turns at that level | within 1/1.33 – 1.33× |

Current anchors: clear 92% at L1, 85% at L10, 65% at L15, 70% at L20 (then 70 / 65 / 30 / 0 at L35 / 50 / 75 / 100).
Hero actions per fight: 3 at L1 rising to 10 at L10, and 10 after that.

**The loop.** The loop has four stages: wide scan → focus → solve on fresh seeds → paired confirm → gate.

```mermaid
flowchart LR
    SCAN["Scan<br/>every band, all classes"] --> PICK["Focus<br/>bands off target<br/>by > max(floor, 2 SE)"]
    PICK --> SOLVE["Solve one band, one knob<br/>fresh seeds every round"]
    SOLVE --> CAND["Candidate overlay"]
    CAND --> CONF["Paired confirm<br/>base vs candidate<br/>on other seeds"]
    CONF -->|"gap shrinks beyond noise"| KEEP["Keep cell"]
    CONF -->|"otherwise"| DROP["Drop cell"]
    KEEP --> HOLD["Held-out measure"]
    HOLD --> GATE["Gate"]
    GATE --> ACT["Designer activates"]
```

1. **Scan.** The patch is measured on 4 seeds at every in-scope midpoint, with 32 heroes per class per seed. A wider
   quick scan can be added. It covers the median catalog build at the matrix levels, a few heroes per class in real
   dungeons, and findings for single enemies, pacing, action variety, class identity and strip use. Its sample is
   heroes, not dungeons, so it catches only gross misses.
2. **Focus.** A band is solved when its gap to target is larger than max(floor, 2 standard errors). The floors are
   3 clear points for damage and 0.8 hero actions for health. Health goes first, because fight length changes clear
   rate. Damage goes second.
3. **Solve.** One knob of one band is solved at a time. For damage, the clear rate `p` as a function of the band's
   scale `s` is modelled as `logit p(s) = logit(target) + slope × (ln s − ln s*)`, with an exact posterior over
   (`s*`, `slope`) on a grid.
   - Each round runs one batch of fresh-seed dungeons at the scale that shrinks the uncertainty on `s*` the most.
   - The solve stops when the 90% interval on `s*` is within ±7%, or after 16 rounds (the loop's settings; bo-solve run
     on its own defaults to ±10% and 12 rounds).
   - Scales are limited to 0.25–4×. A solve that hits the limit applies the limit value and is reported, so a later
     pass can go further.
   - Health is solved the same way, with a log-log fit of hero actions against scale.
   - On 2026-11-04 at L10, five solves landed within 5.5% of a 2,879-dungeon reference while using 530–780 dungeons.
     Bisection on one fixed seed set had been up to 27% off.
4. **Paired confirm.** The base and the candidate are measured on 4 seeds that neither the scan nor the solve used.
   - A solved cell is kept when its per-seed gap to target shrinks by more than max(1 point, 2 SE). For health the
     minimum is 0.3 actions.
   - Bands that no solve touched must read exactly the same on both runs, because seeded runs are deterministic.
   - The kept cells are written as an overlay patch on top of the base patch.
5. **Chain and hold out.** Steps can run back to back, for example health then damage. Each step runs on the previous
   step's patch with its own fresh seeds. The final patch is measured against the start patch on held-out seeds that no
   step used, and the bot-vs-median check is repeated.
6. **Gate.** One full check runs before the patch is proposed. It covers:
   - median-build fight length per level and per enemy,
   - survival from L1 to L10 across many playthroughs per class (target 97%),
   - real clear at each band midpoint above L10,
   - the Rare share of drops (1.5–3.5%).

   A row whose value misses the target but whose 95% interval still reaches it reads UNSURE, not FAIL. Activating the
   patch is the designer's decision.

**Noise and sample size.**
- A hero's dungeons share its gear, skills and seed, so dungeons are not independent samples.
- Rate intervals are t intervals over per-shard or per-hero rates. They are never narrower than the Wilson interval on
  the pooled dungeon count.
- Comparisons between patches use per-seed paired differences.
- Practical sizes:
  - Class gaps need at least 16 heroes per class. With 8 heroes per class a read moves about ±10 points between seeds,
    and 12-hero samples swung ±20 points.
  - Use about 32 heroes per class per seed for measurement.
  - Start with a ~20-second single-level probe before spending a full run.
- Before any measurement, check the player difficulty sliders. `enemyHealthMultiplier` other than 1 scales every
  simulated result.

**Statistical stand-in.** A learned model of the dungeon sim can screen what-ifs in milliseconds. It is gradient-boosted
trees trained on thousands of single-hero runs under randomly scaled knobs, cross-validated by run, and it predicts
clear rate, deaths and fight shape. Its limits:
- It is for screening only. Gaps under about 6 points are noise, and the model reads about +2 points optimistic.
- Any change to rules, items, bots or the base patch makes it stale.
- The loop does not use it, and nothing enters a patch on its word.

**What a solve changes.** Enemy curves are step bands of `{from, to, multiplier}`, one per 5-level region band:
`enemySystem.damageCurve` and `enemySystem.healthCurve`. A solve rewrites one band's multiplier in an overlay patch
whose `base` names the previous patch. Overlays chain, and the active patch is the one named in the patch profile.

**Experience metrics.** These are computed from the fight rows of the same runs. "eff" is the inverse Simpson effective
count: 1 means one option is used everywhere; N means N options are used evenly.

| Group | Metrics (first-pass targets, 2026-11-08) |
|---|---|
| Build diversity | effective materials worn ≥ 4; off-class pieces 10–40%; class-less pieces 10–30%; fights with a 2+ piece set ≥ 70% from L18; effective sets, strips, skill sets ≥ 3; mean Jaccard distance between two heroes' builds ≥ 0.6 |
| Material / affix parity | every drop forced to one material: within-class spread ≤ 15 points, no material > 20 points under the class's best; every piece forced to carry one affix: each family's gain within 0.5–2× the median gain; worn share per material / affix not under 0.5× (dead) or over 2× (must-pick) of its family median |
| Choice quality | runner-up / best item value per slot 0.6–0.9; slots where the runner-up is within 10% of best 20–50%; gear swaps per hero > 0 in every band |
| Fight dynamics | close calls (survived dungeons where the hero fell under 25% HP) 5–15%; lead changes > 0.5 per fight; fight length CV ≥ 0.25 and p90/median ≤ 2.5; one-shot fights (≤ 2 hero actions) ≤ 25%; 4+ miss streaks ≤ 10%; effective actions per fight ≥ 2.5; no single damage source (combo / crit / convert) > 70% |
| Class identity | each class leads the roster on its primary attribute's read: Barbarian hit size, Warrior tempo (hero swings per enemy swing), Rogue crit share, Wizard combo lift; closest class pair kept apart |

Enemy and room affix features are priced the same way: paired runs with one feature switched off against an all-on run
on the same seeds.

## System flow

```mermaid
flowchart LR
    TGT[("Balance targets<br/>anchors, tolerances,<br/>experience bands")] --> CMP["Compare"]
    PATCH[("Balance patch<br/>+ overlays")] --> SIM["Dungeon sims<br/>(DUNGEONSIM, seeded)"]
    SIM --> ROWS[("Run results<br/>outcomes, fight rows")]
    ROWS --> CMP
    CMP --> SOLVER["Band solver"]
    SOLVER -->|"scale per round"| SIM
    SOLVER --> CANDP[("Candidate overlay")]
    CANDP --> SIM
    ROWS --> EXP["Experience metrics"]
    CMP --> REPORT["Report<br/>clear, actions, spread"]
    CANDP -->|"kept cells"| NEWP[("New overlay patch")]
```

- **Owns:** a run folder per pipeline run holding per-seed results, solves, confirms and a log. Seeded results are
  reused when the same resolved patch content, seed, levels and bot meet again.
- **Reads:** balance targets, balance patches and their base chain, the player difficulty settings, and DUNGEONSIM and
  BUILDLAB results.
- **Produces:** overlay patches, measure / solve / confirm reports, and experience reports. Every result carries the
  provenance of the runs it came from, and results are comparable only when build, data and patch match.
- **Order:** measure → pick cells → solve each cell → write candidate → confirm base and candidate on shared fresh seeds
  → keep cells that beat noise → write overlay → held-out measure → gate.

## Data and knobs

| Data / knob | Value | Meaning |
|---|---|---|
| `realClearAnchors` | L1 92, L10 85, L15 65, L20 70, L35 70, L50 65, L75 30, L100 0 | clear % target |
| `heroTurnsAnchors` / `heroTurnsTarget` | L1 2.5 → L10 10 → L20 10.5 / 10 | hero actions per fight |
| `realClearTolerance` / `heroTurnsTolerance` | 4 / 1.5 | gate tolerance |
| `perEnemyTurnsTolerance` | 4 | per-enemy fight length tolerance |
| `classParityMaxSpread` | 10 | class spread limit (points) |
| `retreatBelowHpPercent` | 50 | bot retreat threshold |
| `survivalToLevel` / `minSurvivalPercent` | 10 / 97 | fresh-hero survival gate |
| `rarePercentMin` / `rarePercentMax` | 1.5 / 3.5 | Rare share of drops |
| `experience` | close calls 5–15, one-shot ≤ 25, miss streak ≤ 10, length CV ≥ 0.25, p90 ≤ 2.5, class signatures | scan bands |
| `winRateAnchors`, `fightsPerDungeon`, `realClearTarget` | legacy | kept for reference; nothing tunes to them |
| `enemySystem.damageCurve` / `enemySystem.healthCurve` bands | per patch | the two solved knobs |
| `enemyHealthMultiplier` (player settings) | 1 | difficulty slider that every sim inherits |

## Connections

- Dungeon runs and bots it measures with: [simulation-and-bots.md](simulation-and-bots.md).
- Patches and overlays it writes: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Region bands and dungeon themes: [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Enemy health and damage curves: [enemies.md](../07-world/enemies.md).
- Agents start the same jobs: [mcp-server.md](mcp-server.md).
