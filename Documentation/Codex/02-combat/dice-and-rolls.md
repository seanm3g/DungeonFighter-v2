[Codex](../README.md) › [Combat](README.md) › Dice and rolls

# Dice and rolls

Every swing is one d20 read against a ladder of bands: crit miss, miss, hit, combo, crit. The die decides both what
the swing is (the strip card on a combo roll, an unnamed normal attack below it) and how it lands. Gear, attributes,
cards, statuses and rooms never add a hidden bonus to damage through the die; they move the band edges, add a nudge
to the total, or roll extra dice. This page covers how the ladder is built for each swing and how the roll is read.

**Zoom out:** [Combat](README.md) · **Zoom in:** [COMBO_SLOT_RISE_2026-11-15.md](../../COMBO_SLOT_RISE_2026-11-15.md), [CORE_DESIGN_PASS_2026-11-17.md](../../CORE_DESIGN_PASS_2026-11-17.md) (D2.2, D2.5, D2.8) · **Related:** [turn-and-swing.md](turn-and-swing.md), [combo-strip.md](combo-strip.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)

## Design intent

- Three kinds of roll modifier (D2.2): **nudge** (± to the total), **bands** (move a threshold), **dice** (advantage,
  disadvantage, rerolls, exploding dice).
- TEC is reliability (D2.4): it lowers the HIT, COMBO and CRIT thresholds at milestones, it never adds to the roll.
  INT adds nothing to the roll (`GetIntelligenceRollBonus` returns 0).
- Each band keeps at least one face: a natural 1 always crit-misses, a plain miss face and a plain hit face always
  exist, so COMBO never drops below 4.
- Crit is read from the die, not the total: accuracy bonuses help land and combo, never crit.
- A crit amplifies the swing's effects; a crit miss is a miss with 2× recovery time (D2.5).
- bal-v91 (2026-11-30): TEC stops lowering the combo threshold after TEC 60 (fewer free chains at high TEC).

## How it works

**The ladder** (defaults: `rollSystem`, `combat.criticalHitThreshold`; `ThresholdManager` stores per-actor
overrides for one swing):

| Band | Faces (default) | Threshold stored | Result |
|---|---|---|---|
| Crit miss | 1 | crit miss ≤ 1 | miss, the swing's time ×2 |
| Miss | 2–5 | hit = 5 (`missThreshold.max`) | miss |
| Hit | 6–13 | — | unnamed normal attack lands; chain resets |
| Combo | 14–19 | combo = 14 (`comboThreshold.min`) | the strip card fires, `ComboStep` advances |
| Crit | 20 | crit = 20 (`criticalHitThreshold`) | crit damage and doubled effects |

Mid-chain (`ComboStep > 0`, `comboSystem.missBelowComboMidChain`) the hit band is removed: the effective hit threshold
becomes combo − 1, so a link either fires or misses ("chain ends"). The combo threshold for the slot about to roll
also rises by 1 per slot from slot 2 (`ThresholdManager.GetComboChainRise`, capped at 20; see
[combo-strip.md](combo-strip.md)).

**Three numbers per swing** (`ActionExecutionFlow.RefreshRollOutcomeFlags`):

| Number | Is | Read for |
|---|---|---|
| Natural face | the d20 `ActionSelector` rolled (or a `NEXTROLL` / replace face) | the strip-card pick; `ONNATURALROLL`, `ONEVEN` / `ONODD` |
| Modified face | after advantage / disadvantage, the card's roll mods and the room's structure shift (±, cap 2, `combat.roomStructureRollShiftCap`) | `NaturalRollValue` on events |
| Attack total | modified face + roll bonus | hit (total > hit threshold), combo (strip card and total ≥ combo threshold), `ONROLLVALUE`, damage roll band |

Crit uses the crit-eval roll, modified face − Rattle (`CombatCalculator.GetCritThresholdEvaluationRoll`): crit when
it reaches the crit threshold, or when the target is Marked (threshold 1 for this swing), or when a `CRITFACE n` rule
set a face floor. Crit miss: crit-eval ≤ crit-miss threshold and ≤ hit threshold.

**Roll bonus** (`CombatCalculator.CalculateRollBonus`): the card's accuracy column when its cadence is ATTACK (else it
is deferred to the next roll), `comboScaling` / `comboStepScaling` / `comboAmplificationScaling` tags, chain-position
accuracy, gear and modification roll bonuses, a one-shot temp roll bonus, minus the actor's roll penalty (Rattle).

**Building the thresholds for one swing** (`SelectActionAndResolveRoll`, in this order; later steps see earlier ones):

```mermaid
flowchart TD
    A["reset both actors to the ladder"] --> B["TEC milestones + class cadence steps"]
    B --> C["gear COMBO, HIT, CRIT lines<br/>(stuck HIT/COMBO points spill to CRIT at half)"]
    C --> D["dungeon search buffs, fight / dungeon cadence"]
    D --> E["CRITFACE floor · Mark (crit 1)"]
    E --> F["replace face · strip REPLACE · pick card by d20"]
    F --> G["ACTION slot / bank and TURN cadence bonuses,<br/>RELEASE, passive WHILE HIT / COMBO / CRIT"]
    G --> H["advantage / disadvantage → modified face<br/>room structure shift"]
    H --> I["card threshold overrides · roll tags ·<br/>unstable room · exposed room (crit −1)"]
    I --> J["Tiny prefix evasion (hit harder)"]
    J --> K["ACCURACY (hit and combo) · CRIT_MISS · CRIT ·<br/>COMBO · HIT deltas · ComboBonus"]
    K --> L["re-pick card for the resolved face"]
    L --> M["flags: crit miss · combo · crit · hit"]
    M --> N["miss salvage · Mark / Brittle spent ·<br/>stance · ActionExecuted event"]
    N --> O["queue the card's own threshold<br/>adjustments for the next roll"]
```

`ThresholdManager` keeps the ladder legal on every write: COMBO ≥ 4; HIT clamped to [2, COMBO − 2]; crit miss to
[1, HIT − 1]; lowering COMBO drags HIT down with it. CRIT is independent. Adjust calls take "easier" as positive
(`AdjustComboThreshold(+3)` = 11 instead of 14).

**TEC milestones** (`TechniqueMilestoneThresholdBonuses`): rows are cumulative; each reached row lowers its thresholds
by one. With rows in the patch (`combat.techniqueMilestones`) the built-in table is ignored.

| TEC | 10 | 15 | 20 | 25 | 30 | 35 | 40 | 45 | 50 | 55 | 60 | 65 | 70 | 75 | 80 | 85 | 90 | 95 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| bal-v91 | hit | hit | hit | hit | combo | hit | combo | combo | crit | combo | combo | — | — | crit | — | — | crit | crit | crit |
| built-in | hit | hit | hit | hit | combo | hit | combo | combo | crit | combo | combo | combo | combo | crit | combo | combo | crit | crit | crit |

So bal-v91 gives at most 5 HIT, 5 COMBO and 5 CRIT steps (combo 14 → 9 at TEC 60); the built-in table gives 9 COMBO
steps. The class cadence rule (`ClassCadence.ComboSteps`) adds its steps here too.

**Dice** (`RollModificationManager.ApplyMultiDiceRoll`): advantage rolls a second d20 (`Dice.RollLuckDie`) and keeps
the high, disadvantage the low; both at once cancel. Sources: `ADVANTAGE` / `DISADVANTAGE` cadence bonus items, the
Leather set, and the first roll of a fight after a surprise or scouting opener (`TryConsumeEncounterAdvantage`). A
card's `RollMods` add multiple-dice modes (sum, highest, lowest, average), exploding dice, reroll chance, a multiplier,
an additive and a clamp; they apply to the die in that order.

**Card threshold changes**: absolute overrides (`*ThresholdOverride`) apply this roll when the card's cadence is ATTACK,
otherwise next roll as `SET_*` items; adjustments (`*ThresholdAdjustment`, hero and enemy columns) always queue for
the next roll (ACTION bank, or TURN for TURN / Ability cadence), × the swing's hit count.

**Roll events** (matched in `ActionTriggerGate`, rule side in [RULE_WIRING.md](../../RULE_WIRING.md) §2):
`ONCRITICAL`, `ONMISS`, `ONCRITICALMISS`, `ONAFTERMISS`, `ONEVEN` / `ONODD` (face), `ONNATURALROLL:n` (face),
`ONROLLVALUE:n` (total).

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/ThresholdManager.cs` | per-actor ladder, clamps, cascades, per-slot combo rise, mid-chain hit band |
| `Code/Combat/TechniqueMilestoneThresholdBonuses.cs` | TEC rows → threshold steps |
| `Code/Actions/ActionSelector.cs` | rolls the d20, picks strip card vs unnamed normal (natural 20 always the strip card), stores the face per actor |
| `Code/Actions/Execution/ActionExecutionFlow.Selection.cs` | assembles thresholds, rolls, reads the flags |
| `Code/Actions/RollModification/` | `RollModificationManager` (dice, overrides, deferred queues), `MultiDiceRoller`, `IRollModifier` / `RollModifiers` (exploding, reroll, multiply, add, clamp), `RollModifierRegistry` |
| `Code/Combat/Calculators/HitCalculator.cs` | hit = total > hit threshold |
| `Code/Combat/CombatCalculator.cs` | roll bonus, crit-eval roll |
| `Code/Combat/EnvironmentRollModifier.cs` | room structure shift, unstable threshold shift |
| `Code/Combat/TempoStatuses.cs` | Mark before the roll, Mark / Brittle after |

**Extension points.** A new band shift is an `ActionAttackBonusItem` type (`HIT`, `COMBO`, `CRIT`, `CRIT_MISS`,
`ACCURACY`) or a passive rule (`WHILE -> HIT|COMBO|CRIT n`), not new code. Anything that previews odds (strip card
"needs 16+", HUD) must call the same `ThresholdManager` getters and `ActionSelector.PeekPendingThresholdHudShifts`.

## Data and knobs

| Knob | bal-v91 | Code default |
|---|---|---|
| `rollSystem.missThreshold` / `basicAttackThreshold` / `comboThreshold` | 1–5 / 6–13 / 14–19 | same |
| `rollSystem.criticalThreshold`, `combat.criticalHitThreshold` | 20 | 20 |
| `combat.techniqueMilestones` | table above | built-in table |
| `comboSystem.missBelowComboMidChain` | true | true |
| `combat.roomStructureRollShiftCap` | 2 | 2 |
| `combat.critAmplifiesEffects`, `combat.criticalHitMultiplier` | true, 2 (statuses land 2×) | true, 2 |

## Connections

- Reads: attributes ([attributes-and-classes.md](../05-heroes/attributes-and-classes.md)), gear lines
  ([base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), cadence grants
  ([verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)), rooms
  ([dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)), enemy prefixes
  ([enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)).
- Read by: the strip ([combo-strip.md](combo-strip.md)), damage roll bands
  ([damage-and-defense.md](damage-and-defense.md)), roll events ([rule-anatomy.md](../03-rules/rule-anatomy.md)), the
  roll ruler on the board ([combat-display.md](../08-ui/combat-display.md)).

## Loose ends

- The damage roll band compares the total to the config ladder (`rollSystem.comboThreshold.min`), not the actor's
  moved thresholds; a hero whose combo threshold is 9 gets the "normal hit" band multiplier on a 12.
- `combatBalance.critMissComfortShift` and `rollFeelVarianceCompression` are only read by the Settings tuning
  registry; combat ignores them. `CombatCalculator.IsCriticalHit` (5% crit chance) has no callers.
- `CombatCalculator.CalculateHit`'s comment still describes the fixed ladder ("14-19: Combo, 20: Combo + Critical");
  crit (from the die) and combo (from the total) are read separately against moved thresholds.
- CLAUDE.md lists the status cap as 4 and Expose/Focus/Harden at 0.20 per stack (code defaults); bal-v91 sets 3 and 0.15.
