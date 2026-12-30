[Codex](../README.md) › [Combat](README.md) › Dice and rolls

# Dice and rolls

Every swing is one d20 read against a ladder of bands: crit miss, miss, hit, combo, crit. The die decides both what
the swing is (the strip card on a combo roll, an unnamed normal attack below it) and how it lands. Gear, attributes,
cards, statuses and rooms do not add hidden damage through the die; they move band edges, add a nudge to the total, or
roll extra dice.

**Zoom out:** [Combat](README.md) · **Related:** [turn-and-swing.md](turn-and-swing.md), [combo-strip.md](combo-strip.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md)

## Design intent

- Three kinds of roll modifier (D2.2): **nudge** (± to the total), **bands** (move a threshold), **dice** (advantage,
  disadvantage, rerolls, exploding dice).
- TEC is reliability (D2.4): it lowers the HIT, COMBO and CRIT thresholds at milestones and never adds to the roll. INT
  adds nothing to the roll.
- Every band keeps at least one face: a 1 always crit-misses, a plain miss face and a plain hit face always exist, so
  COMBO never drops below 4.
- Crit is read from the die, not the total: accuracy helps land and combo, never crit.
- A crit amplifies the swing's effects; a crit miss is a miss with 2× recovery time (D2.5).
- bal-v93 (2026-11-30): TEC stops lowering the combo threshold after TEC 60; bal-v94 (2026-12-03) moves that cap to
  TEC 45 (the TEC 55 and 60 combo rows are empty).

## How it works

**The ladder** (rebuilt from these defaults at the start of every swing):

| Band | Faces | Threshold | Result |
|---|---|---|---|
| Crit miss | 1 | crit miss ≤ 1 | miss; this swing's time ×2 |
| Miss | 2–5 | hit threshold 5 (`rollSystem.missThreshold.max`) | miss |
| Hit | 6–13 | — | unnamed normal attack lands; the chain resets |
| Combo | 14–19 | combo threshold 14 (`rollSystem.comboThreshold.min`) | the strip card fires; the combo step advances |
| Crit | 20 | crit threshold 20 (`combat.criticalHitThreshold`) | crit damage; effects land twice |

Mid-chain (combo step above 0, `comboSystem.missBelowComboMidChain` true) the hit band is removed: the hit threshold
becomes combo − 1, so a link either fires or misses ("chain ends"). The combo threshold for the slot about to roll
also rises by 1 per slot from slot 2, capped at 20 ([combo-strip.md](combo-strip.md)).

**Three numbers per swing**:

| Number | Is | Read for |
|---|---|---|
| Natural face | the d20 rolled (or a forced face from `NEXTROLL` / replace-roll) | the first strip-card pick |
| Modified face | the natural face after advantage / disadvantage, the card's dice modifiers and the room's structure shift (elegant +, dilapidated −, at most 2: `combat.roomStructureRollShiftCap`) | the face shown; crit; `ONNATURALROLL:n`, `ONEVEN` / `ONODD`; the room trigger face |
| Attack total | modified face + roll bonus | hit (total > hit threshold), combo (strip card and total ≥ combo threshold), crit damage, `ONROLLVALUE:n` |

- **Crit**: the crit-eval roll = modified face − Rattle. Crit when it reaches the crit threshold, when the target is
  Marked (crit threshold 1 for this swing), or when a `CRITFACE n` rule set a face floor the modified face meets.
- **Crit miss**: crit-eval ≤ crit-miss threshold and ≤ hit threshold.
- **Card pick**: the natural face (after the card's own dice modifiers) against the effective combo threshold, lowered
  by peeked ACCURACY and COMBO bonuses. At or above: the strip card in the current slot. Below: the unnamed normal
  attack (100% damage, length 1.0, no AMP). A natural 20 always picks the strip card. After advantage and room shift,
  the pick is redone for the resolved face, so the card and the face always agree.
- **Roll bonus**: the card's accuracy column (only when its cadence is ATTACK; otherwise it is queued for the next
  roll), `comboScaling` (+ strip length), `comboStepScaling` (+ slot number) and `comboAmplificationScaling`
  (+ 2 × AMP) tags, chain-position accuracy, gear and modification roll bonuses, a one-shot temporary roll bonus, minus
  Rattle.

**Building the thresholds for one swing**, in order (later steps see earlier ones):

```mermaid
flowchart TD
    A["reset both actors to the ladder"] --> B["TEC milestone steps + class cadence steps"]
    B --> C["gear COMBO, HIT, CRIT lines<br/>(HIT / COMBO points stuck on a floor spill to CRIT at half)"]
    C --> D["dungeon search buffs, fight / dungeon cadence"]
    D --> E["CRITFACE floor · Mark → crit 1"]
    E --> F["forced face · strip REPLACE · d20 picks card"]
    F --> G["ACTION slot and bank, TURN and RELEASE grants,<br/>passive WHILE HIT / COMBO / CRIT"]
    G --> H["advantage / disadvantage → modified face<br/>room structure shift"]
    H --> I["card threshold overrides · roll tags ·<br/>unstable room · exposed room (crit 1 lower)"]
    I --> J["Tiny prefix: hero needs more to hit"]
    J --> K["ACCURACY (hit and combo) · CRIT_MISS · CRIT ·<br/>COMBO · HIT deltas · combo bonus"]
    K --> L["re-pick card for the resolved face"]
    L --> M["flags: crit miss · combo · crit · hit"]
    M --> N["miss salvage · Mark / Brittle spent ·<br/>stance set · action-executed event"]
    N --> O["queue the card's own threshold<br/>adjustments for the next roll"]
```

Ladder rules on every change: COMBO ≥ 4; HIT within [2, COMBO − 2]; crit miss within [1, HIT − 1]; lowering COMBO
pulls HIT down with it. CRIT moves independently. A positive shift is "easier" (+3 COMBO = 11 instead of 14). The
per-slot rise is added on top of the moved base and never pushes past 20.

**TEC milestones** (`combat.techniqueMilestones`, cumulative: each reached row lowers its threshold by 1):

| TEC | 10 | 15 | 20 | 25 | 30 | 35 | 40 | 45 | 50 | 55 | 60 | 65 | 70 | 75 | 80 | 85 | 90 | 95 | 100 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Lowers | hit | hit | hit | hit | combo | hit | combo | combo | crit | — | — | — | — | crit | — | — | crit | crit | crit |

At most 5 HIT, 3 COMBO and 5 CRIT steps: from TEC 45 the combo threshold is 11, at TEC 100 the crit threshold is 15.
Effective TEC includes temporary and gear bonuses.

**Dice.** Advantage rolls a second d20 and keeps the higher, disadvantage the lower; both at once cancel. Sources:
`ADVANTAGE` / `DISADVANTAGE` grants, the Leather set (a re-roll of failed rolls instead under
`leatherLuckAffix`, see [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)), and the first roll of a fight after a surprise or scouting
opener. A card's dice fields then apply in order: multiple dice (sum, highest, lowest, average rounded down),
exploding dice at a face, a reroll chance, a multiplier (rounded down), an additive, a clamp.

Every die is one unbiased integer draw from the fight's random stream, and a chance (the reroll chance included) is
one draw in [0, 10,000) compared with the chance in basis points (2026-12-08). The fight stream is split off the run's
stream when the fight starts, so the draws of one fight never shift the next
([randomness](../11-onchain/randomness.md)).

**Card threshold changes.** A card's absolute threshold overrides apply on this roll when its cadence is ATTACK, else
on the next roll. Its threshold adjustments (hero and enemy columns) always apply to the next roll (the next-action
bank, or the TURN queue for TURN cadence), multiplied by the swing's hit count.

**Miss salvage**: a `salvage` charge turns a plain miss (not a crit miss) into a hit.

**Roll events**: `ONCRITICAL`, `ONMISS`, `ONCRITICALMISS`, `ONAFTERMISS`, `ONEVEN` / `ONODD` (on the modified face),
`ONNATURALROLL:n` (modified face), `ONROLLVALUE:n` (attack total). A die showing the room's trigger face gives the room
a bonus action after the turn.

## System flow

| Owns | Lifetime |
|---|---|
| Each actor's ladder (crit miss, hit, combo, crit thresholds) | one swing (reset before each roll, cleared at fight end) |
| The stored d20 face per actor | one swing |
| Queued threshold adjustments and overrides | until the roll that redeems them |

- **Reads**: effective TEC ([attributes-and-classes.md](../05-heroes/attributes-and-classes.md)), gear HIT / COMBO /
  CRIT lines ([base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), cadence grants
  ([verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)), passive rules
  ([owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)), the combo step, Mark, Rattle, Brittle, room
  structure and terrain ([dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)), enemy prefixes
  ([enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)).
- **Produces**: the card for the swing, the three numbers, the flags (hit, combo, crit, crit miss, chain break), the
  resolved thresholds (for the log and odds on the board).
- **Raises**: the roll events above, carried on the swing's events.

```mermaid
flowchart LR
    TEC["Hero TEC, gear lines"] --> TH["Ladder"]
    GR["Cadence grants, passive rules"] --> TH
    ST["Mark, Rattle, room terrain"] --> TH
    STRIP["Combo step"] -->|"slot rise"| TH
    D20["d20 + extra dice"] --> FACE["Modified face"]
    FACE --> FL["Flags"]
    TH --> FL
    FL -->|"card, band"| SW["Swing resolver"]
    FL -->|"roll events"| RE["Rule engine"]
    TH -->|"odds"| UI["Board"]
```

## Data and knobs

| Knob | bal-v99b |
|---|---|
| `rollSystem.missThreshold` / `basicAttackThreshold` / `comboThreshold` | 1–5 / 6–13 / 14–19 |
| `rollSystem.criticalThreshold`, `combat.criticalHitThreshold` | 20 |
| `combat.techniqueMilestones` | the table above |
| `comboSystem.missBelowComboMidChain` | true |
| `combat.roomStructureRollShiftCap` | 2 |
| `combat.critAmplifiesEffects`, `combat.criticalHitMultiplier` | true, 2 (a crit applies effects 2×) |

Card fields used here (Actions data): accuracy (hero / enemy), threshold overrides and adjustments (crit miss, crit,
combo, hit; hero / enemy), apply-to-both flag, dice fields (count, mode, exploding face, reroll chance, multiplier,
additive, min, max), cadence, tags.

## Connections

- Reads: [attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md),
  [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md), [statuses-and-stores.md](statuses-and-stores.md).
- Read by: [combo-strip.md](combo-strip.md), [damage-and-defense.md](damage-and-defense.md),
  [events-and-resolution.md](../03-rules/events-and-resolution.md), [combat-display.md](../08-ui/combat-display.md).
