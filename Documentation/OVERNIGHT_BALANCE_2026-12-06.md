# Overnight balance pass, 2026-12-06

Branch `balance/overnight-2026-12-06` (worktree `../df-night-1206`), cut from `v48-refactor` `84a699ad`. Scope
L1-20, groundup card set, synergy bot. Nothing is activated or merged. The candidate is **bal-v99** plus the code
and card changes on the branch.

## Where it started

bal-v96 survived the architecture-cleanup merge: on 6 fresh seeds every band was within 2.5 pts of its clear target
and class spread was 0.7-2.2 through L13. Three problems sat underneath.

1. **Fight length varied 2x between dungeons in the same band.** At L18 a Pyramids room fight took 6.3 hero actions,
   Desert 12.8 (target 10.4); at L3 Dense Brush took 2.6, Den 4.6 (target 4.2). Earlier passes had used
   `dungeonScale.health` as a clear-rate knob (Pyramids and Dense Brush 0.5, Desert 1.43, Mountains 1.36), which
   breaks "health sets fight length, damage sets clear rate".
2. **Barbarian fell 15-20 pts behind every other class at L9-12** (L10: 72 vs 88-92). The 12-03 pass measured
   only L8/L13/L18 and missed it. Cause: BLOOD OATH (tier 3, learned around L9) paid 5% max HP per play, the bot
   slots it in nearly every strip, and its "Temp HP 5" refund did nothing (next point).
3. **Temporary HP never soaked damage.** Cards (BLOOD OATH, SCAR TISSUE), skills (b-momentum, Ravager), CASH
   temphp payouts and gear all grant it, but no damage path spent it. A probe granting 50 Temp HP per Blood Oath
   read exactly the same as none.

Smaller: Rogue sat ~4 pts under the others at L18; it is the one class with no defense node.

## Changes

| Change | Where |
|---|---|
| Per-dungeon health set so room fights hit `heroTurnsAnchors` in every dungeon; per-dungeon damage re-solved to the band clear target (L3 kept at ~95 for fresh starts). L8 dungeons were already even and are untouched. | bal-v97 |
| Temporary HP soaks damage before real HP (`CharacterHealthManager.TakeDamageCore`, test added) | code |
| BLOOD OATH pays 1% max HP (was 5%) | Actions + SkillTrees text |
| Rogue Light Feet (tier 6): `ONDODGE -> ADD haste 1` -> `WHILE -> TAKEN -3%` | SkillTrees |
| Enemy damage cells: L9 1.844 -> 1.765, L11 3.31 -> 3.13, L12 3.31 -> 3.575 (L10 unchanged) | bal-v98 / bal-v99 |

bal-v97 dungeon scales (damage / health; bal-v96 in brackets):

| Dungeon | damage | health |
|---|---|---|
| Den | 0.779 (0.776) | 0.863 (1.0) |
| Dense Brush | 0.623 (0.795) | 0.962 (0.5) |
| Labyrinth | 1.558 (1.620) | 1.194 (1.071) |
| Ashen Land | 0.665 (0.56) | 0.85 (1.0) |
| Fire Temple | 1.411 (1.474) | 1.095 (1.0) |
| Lava Cave | 0.996 (0.945) | 0.95 (1.0) |
| Desert | 1.743 (1.40) | 1.035 (1.430) |
| Mountains | 1.61 (1.330) | 1.02 (1.356) |
| Pyramids | 0.302 (0.5) | 1.111 (0.5) |

Pyramids enemies hit ~1.5x harder per swing than Desert's, so evening out its fight length needed its damage
scale cut to 0.30.

## Results

Held-out, seeds 10001-10008 (nothing was tuned on them), 32 heroes per class per seed, same branch content for
both columns, so only the patch differs:

| | v96 | v99 | target |
|---|---|---|---|
| L3 clear | 95.7 | 94.0 | 90.4 (kept high for fresh starts) |
| L8 clear | 86.0 | 86.1 | 86.6 |
| L13 clear | 75.0 | 73.4 | 73.0 |
| L18 clear | 72.8 | 70.0 | 68.0 |
| Class spread L3 / L8 / L13 / L18 | 2.8 / 3.0 / 5.9 / 7.9 | 1.6 / 2.8 / 6.8 / 4.2 | |
| Dungeon spread L3 / L8 / L13 / L18 | 2.9 / 3.1 / 1.5 / 1.9 | 1.3 / 2.2 / 1.8 / 3.6 | |

Final check on **bal-v99b**, 16 fresh seeds (10301-10316), class clear ± s.e.:

| | Barbarian | Warrior | Rogue | Wizard | all | spread |
|---|---|---|---|---|---|---|
| L8 | 85.7 ± 0.6 | 87.0 ± 0.6 | 87.6 ± 0.9 | 83.1 ± 0.8 | 85.8 | 4.5 |
| L13 | 74.5 ± 1.2 | 70.1 ± 1.3 | 71.4 ± 1.1 | 72.9 ± 0.9 | 72.2 | 4.4 |
| L18 | 73.5 ± 0.9 | 69.8 ± 1.0 | 70.2 ± 1.1 | 67.4 ± 0.8 | 70.2 | 6.1 |

All inside `classParityMaxSpread` 10. Wizard is now the lowest class at L8 and L18, and Barbarian is slightly ahead at L18.
L1-20 sweep (10201-10205, branch content): mean distance from the clear target over L6-20 is 1.64 pts for bal-v99b
vs 2.62 for bal-v96.

Class spread on 6-8 seeds is noisy (the same patch read 1.4 and 6.4 at L13 on two seed sets); the 12-seed bal-v97
sample read 2.8 / 3.0 / 4.7 at L8 / L13 / L18.

L6-13, fresh seeds 9801-9806 on bal-v99 (targets in brackets): L6 90.4 (88.1), L7 85.9 (87.3), L8 84.6 (86.6),
L9 86.6 (85.8), L10 86.0 (85.0), L11 81.6 (81.0), L12 78.5 (77.0), L13 72.3 (73.0). Before (bal-v96 / v97): L9 80.5,
L10 ~81-83, L11 ~74, with Barbarian 15-20 pts under the rest.

Fight length per dungeon, room fights, hero actions / target at the fight's enemy level: every dungeon at
0.98-1.01 after the solve (was 0.62 Pyramids to 1.26 Desert). By enemy level, L1 2.43 (target 2.5); L2-5 run 6-12%
long, inside the 1.5-action tolerance.

Probes behind the card and node picks (paired seeds, one class at a time):

| Probe | L9 | L10 | L11 | L13 | L18 |
|---|---|---|---|---|---|
| Barbarian, BLOOD OATH no HP cost | +15.5 | +13.9 | +13.8 | +2.0 | +4.0 |
| pay 2% | +11.3 | +8.7 | +9.1 | +1.0 | +1.6 |
| pay 5%, +80% damage | | +0.3 | -0.1 | 0 | 0 |
| **pay 1%, with the Temp HP fix** | +15.1 | +13.0 | +12.1 | +1.6 | +3.4 |
| Rogue, Light Feet TAKEN -4% at tier 4 | | | | +6.3 | +6.8 |
| TAKEN -5% only while Hasted | | | | -1.1 | +0.5 |
| **TAKEN -3% at tier 6** (held-out 9201-9212) | | | | 0.0 | +4.3 |

Damage again barely moves clears; HP cost and defense do.

Gate (`balance-check.ps1 -Patch bal-v99`): L10 clear 99.5%, L13 71.5%, L18 72.6%. Failing rows are L33+ (out of
scope, fail on main too). Survival to L10 (fresh heroes, PLAYTODEATHBATCH, unseeded):
bal-v97 91.1% (n=192) and 90.9% (n=384); bal-v99 86.5% (n=192) and 85.4% (n=384); bal-v96 read 92.2% on 12-03.
Every death in both v97/v99 runs happened at hero level 1-8, where the two patches are identical, so that gap is
runner noise: this runner's spread is wider than its printed intervals. A small real cost is plausible from the
L1-5 dungeon re-solve: the seeded L1-20 sweep (9301-9304) read L1 93.0 vs 94.9 and L5 95.0 vs 97.1 (v97 vs v96).
Seeded L1-5 check (10101-10108, clear / death % per dungeon):

| | L1 | L3 | L4 | L5 |
|---|---|---|---|---|
| bal-v96 | 94.1 / 0.88 | 95.9 / 0.28 | 96.9 / 0.25 | 95.7 / 0.21 |
| bal-v99 | 93.3 / 1.02 | 94.8 / 0.43 | 95.8 / 0.46 | 94.5 / 0.35 |
| bal-v99b | 93.7 / 0.91 | 95.1 / 0.31 | 96.3 / 0.36 | 95.0 / 0.28 |

**bal-v99b** (optional, on top of v99): Den / Dense Brush / Labyrinth damage x0.95. It gives back most of the early
death cost without touching fight length. Pick v99b if fresh-start safety comes first.

Tests: 17,354 / 17,354 pass (one test pinned BLOOD OATH at 5% and was updated). RULELINT on the groundup set:
0 errors, 0 warnings. `lint-card-text.py`: clean.

## Open questions for you

1. **Merge and activate?** Activating means pointing `PatchProfile.json` (and `ShippedPatchDefaults.json`, if it
   should ship) at bal-v99 or bal-v99b and merging the branch, since the card, node and Temp HP changes ship with it.
2. **Temp HP never expires within a fight.** `TemporaryHPTurns` is set but nothing ticks it, so Temp HP lasts until
   the end-of-fight clear. With the fix it now matters; decide whether it should decay.
3. **Light Feet is now the fourth `TAKEN -x%` node** (Thick Skull, Warding, Plate Drill's armor). Fine as numbers;
   you may want Rogue's to read as evasion rather than damage reduction.
4. **Boss fights run ~40% longer than room fights** (L13: 14.3 vs 10.2 hero actions; L18: 14.6 vs 10.4). Intended?
5. **Kill speed differs by class at equal clear rate**: at L13 Barbarian kills in 7.7 hero actions, Warrior in
   12.2. Defense and tempo, not damage, set clear rates, so this doesn't show up in the clear numbers.
6. **Fresh-start survival** reads 85-91% on the branch vs 92% on 12-03 (see Results); judge with a seeded
   runner before shipping if it matters.
7. **balance-check gate**: survival runs are unseeded (±5 pts run to run), and once its `Wait-Process` hit a
   reused PID (svchost) and aborted the gate.

## How it was run

Scratch scripts (session scratchpad): `dsolve.py` (per-dungeon health/damage solver; rounds of 4-6 fresh seeds,
health step `(acts/target)^(-1/0.65)`, damage step `exp(K * gap / 100)`; K=2.5 oscillated, K=1.1 converged in 3
rounds), `probe2.sh` (one-class `dungeon-sim --overlay` probes on paired seeds), `rsum.py` (paired deltas).
A new worktree needs `dotnet build Code/Code.csproj -c Release -o Code/bin/BalanceTools`, or every local shard drops.
