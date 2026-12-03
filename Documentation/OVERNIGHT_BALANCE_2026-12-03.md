# Overnight balance pass, 2026-12-03

Branch `balance/overnight-2026-12-03` (worktree `../df-night-1203`), cut from main `a1cc279d`. Scope L1-20
(bands 3/8/13/18), groundup card set, synergy bot. Nothing is activated or merged.

## Where main stood (bal-v93)

The level curve was on target. Class parity was not: L13 spread 15-17 pts, L18 spread 18-20 pts. Rogue sat
around 80% while Barbarian and Wizard were near 59-66%.

## Causes

- **Rogue combo edge.** Rogue landed a combo on 77% of hits; every other class sat near 50%. Combos give a free
  action, so Rogue took the fewest enemy swings per fight (2.4-2.7 vs 3.1-3.7). The source is the TEC milestone
  ladder (combo steps at TEC 55/60 only Rogue reaches) plus FEINT JAB at speed 0.5 (the other core cards are 0.6).
- **Barbarian and Wizard had no working defense node.** Thick Skull was `WHILE IF HP<50 -> TAKEN -5%`. The
  retreat rule pulls heroes out at 50% HP, so it almost never fired. Warding gave Resist 1 at fight start.
  Warrior's mirror node, Plate Drill, is always-on armor.
- **Their core cards were the weakest.** SHOVE (Rattle 1) and SPARK (Focus 1) last one swing. GUARD UP's
  Fortify and FEINT JAB's Expose last longer.
- **Guarded Strikes checked the wrong status.** It read Harden 2+, but Warrior's main card makes Fortify.
- **Damage nodes barely move clear rates; defense and tempo do.** STR and INT only buy damage, while AGI and TEC
  buy tempo. That still shapes parity and is a design question (below).

## Changes

| Change | Where |
|---|---|
| No combo steps above TEC 45 (55/60 rows emptied) | bal-v94 |
| Thick Skull: `WHILE -> TAKEN -4%` (always on), tier 6 -> 4 | SkillTrees |
| Warding: `WHILE -> TAKEN -4%` (was Resist 1 at fight start), tier 6 -> 4 | SkillTrees |
| Bruiser and Searing (conditional +5% damage) tier 4 -> 6, so defense comes first | SkillTrees |
| Guarded Strikes: `IF fortify>=1` (was `harden>=2`) | SkillTrees |
| SHOVE Rattle 2, SPARK Focus 2, FEINT JAB speed 0.6 | Actions |
| Dungeon damage: Ashen Land 0.718 -> 0.56, Desert 1.592 -> 1.40, Water Temple 1.120 -> 1.25 | bal-v95 |
| Enemy damage L11-15 x1.072, L16-20 x1.05 (bo-solve scales) | bal-v96 |

The CardSet JSON, the `Documentation/groundup/*.json` drafts and `groundup-gen-classes.py` are edited together.
Note: the generators no longer reproduce the shipped CardSet (it has been hand-edited since), so don't
regenerate it blindly.

## Results: held-out, 10 seeds nothing was tuned on (8201-8210), 32 heroes per class per seed

| | main L8 | branch L8 | main L13 | branch L13 | main L18 | branch L18 |
|---|---|---|---|---|---|---|
| Clear (target 86.6 / 73 / 68) | 86.3 | 85.5 | 69.6 | 71.4 | 67.6 | 71.5 |
| Barbarian | 85.8 | 85.8 | 64.2 | 71.0 | 58.9 | 72.9 |
| Warrior | 85.9 | 84.4 | 69.6 | 72.5 | 68.9 | 72.9 |
| Rogue | 89.9 | 87.2 | 80.4 | 72.0 | 78.6 | 67.8 |
| Wizard | 83.4 | 84.7 | 63.8 | 69.9 | 63.9 | 72.2 |
| Class spread | 6.5 | **2.8** | 16.6 | **2.6** | 19.6 | **5.1** |
| Dungeon spread | 6.4 | 2.1 | 10.5 | 2.6 | 7.7 | 2.3 |

L3 is unchanged (95.3). Fresh-start survival to L10 (PLAYTODEATHBATCH, 192 heroes per class): **92.2%** on the
branch vs 87.4% on main. Deaths per class on the branch are 9 / 7 / 7 / 8% (main 16 / 8 / 10 / 16%).
The `balance-check.ps1` gate on bal-v96 shows no regressions in scope: L10 clear 100%. Its failing rows are
L35+, which is out of scope, plus the per-enemy fight-length flags (Cursed Bear, Tribute Beast at L1-6) that
fail on main too.

Full test suite: 15,749 / 15,749 pass. RULELINT on the groundup set: 0 errors, 0 warnings.

## Probes that did not make it

- INT AMP cap 2.5 -> 3.5: Wizard +0.6. Strips are about 2.8 slots, so later-slot AMP rarely fires.
- Stagger +30% per stack: Barbarian +2.
- Warding as `ONFIGHTSTART -> ADD ward 1`: Wizard L18 94% (3 blocked hits at rank 3, far too strong).
- Momentum as `ONKILL -> HEAL 3` or `HEAL 5`: Barbarian L18 90-95%.
- Bruiser condition loosened to any Stagger: no effect. Damage nodes don't move clears.
- Plate Drill to tier 4: Warrior +1.1.
- TAKEN -3% instead of -4%: L18 parity got worse (spread 0.5 -> 3.1).

## Open questions for you

1. **Merge?** Activating means pointing PatchProfile (and `ShippedPatchDefaults.json`, if it should ship) at
   bal-v96 and merging the branch, since the card and tree edits ship with it.
2. **Barbarian and Wizard now share a node shape** (`WHILE -> TAKEN -4%`). Fine as numbers, but you may want
   distinct flavor, e.g. Barbarian's tied to Stagger or HP, Wizard's to Focus.
3. **The STR/INT vs AGI/TEC asymmetry.** AGI and TEC buy tempo (fewer enemy swings); STR and INT buy damage,
   which hardly moves clears. Tonight's fixes compensate with defense nodes; the root cause is untouched.
4. **Nodes keyed on statuses their class rarely makes:** b-bruiser (Stagger 3+), b-lock (every 3rd Stagger),
   w-sentinel (Harden gains, which only come from STRIKE as a closer), z-heat and z-cinder (Burn). They're nearly
   dead weight in the core tree.
5. Hero actions per fight in balance-loop read 11.1-11.3 at L13/L18 vs anchors 10.2/10.4, the same as on main.
   balance-loop's acts mixes enemy levels, so this needs the per-enemy-level check before acting on it.
6. **Den fight length (optional).** Cursed Bear, Tribute Beast and Mound Warden run about 1.5x the median hero
   actions per fight at each enemy level from L2 to L5 (L3: 7.0 vs a 4.4 median). Their damage calibration is
   already low (Cursed Bear L5 x0.34); the length comes from Brute health. Probe: Den `dungeonScale.health`
   1.0 -> 0.75 moves Den's L3 clear 93.3 -> 95.6 and L3 fight length 4.40 -> 4.04 actions (target 4.2). Not
   applied, since L1-10 fight lengths were set deliberately in bal-v93.
