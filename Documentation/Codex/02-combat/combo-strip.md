[Codex](../README.md) › [Combat](README.md) › Combo strip

# Combo strip

The strip is the actor's ordered row of cards (enemies have one too, from their kit). For the hero it is the build the
player arranges before a fight; during the fight the dice decide how far along it each turn gets. A combo roll fires
the card in the current slot and moves on; each later slot needs a higher roll and pays more AMP, so a long strip is a
bet on long chains. Cards can bend the path (jump, skip, loop, replay), but nothing asks for input once the fight
starts.

**Zoom out:** [Combat](README.md) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [card-data-model.md](../04-cards/card-data-model.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [screens-and-input.md](../08-ui/screens-and-input.md)

## Design intent

- The chain is the show (D2.8): one turn walks the strip slot by slot until a roll fails.
- Later slots are harder (+1 per slot from slot 2, 2026-11-15) and stronger (linear AMP: 1 + actions completed in the chain × (AMP − 1), 2026-12-11).
- A plain HIT resets the chain (D2.1); a failed link resets it (D2.10); reaching the strip end ends the turn with the
  combo complete, and the chain does not loop unless a card loops it (D2.11).
- Routing cards always work, whatever the hero's INT (D2.6).
- INT is growth: it raises AMP. The weapon sets the strip's length (2026-11-30): a better weapon tier means a longer
  strip.
- The strip is frozen during an encounter.

## How it works

**State.** The combo step is a running counter; the current slot is step mod strip length (slot 1 = step 0). Step 0
means "not in a chain".

```mermaid
flowchart TD
    A["slot = step mod n"] --> B{"total ≥ combo threshold<br/>(base + rise for this slot)?"}
    B -->|"yes (natural 20 always picks the card)"| C["card in slot fires<br/>× (1 + actions completed × (AMP − 1))"]
    C --> D["route to the next slot"]
    D --> E{"wrapped to slot 1?"}
    E -->|no| F["free roll at the next slot"] --> B
    E -->|yes| G["chain complete: step 0, turn ends"]
    B -->|"no, at step 0"| H{"total > hit threshold?"}
    H -->|yes| I["unnamed normal attack"]
    H -->|no| J["miss"]
    B -->|"no, mid-chain"| K["chain ends: miss, step 0,<br/>ONCOMBOEND"]
```

- A plain hit at step 0 leaves the step at 0.
- A strip card that lands below the combo threshold (a forced or replaced swing) resets the step if a chain was on.
- A miss resets the step unless an Exemption rule holds (`WHILE -> EXEMPT COMBO`).
- Every reset from a step above 0 raises the combo-ended event; the cards' `ONCOMBOEND` lines run with `STEP` = the
  step reached.

**Per-slot rise.** The slot about to roll is step + 1. From slot `comboThresholdRiseStartSlot` (2) the combo threshold
rises by `comboThresholdRisePerSlot` (1) every `comboThresholdRiseEvery` (1) slots, capped at 20, so a natural 20 always
continues. Gear and card shifts move the base, not the risen value. Base 14: slot 1 needs 14, slot 2 15, slot 3 16.

**Slot count** (2026-11-30):

```
slots = comboSequenceBaseMax + comboSlotsPerWeaponTier × weapon tier (0 for a starter weapon or none)
        + gear extra-slot lines + passive STRIPSLOT rules                   no ceiling
```

| Part | bal-v99b |
|---|---|
| `lootSystem.comboSequenceBaseMax` | 1 |
| Weapon tier slots | `lootSystem.comboSlotsPerWeaponTier` 1 × the tier of a non-starter weapon: T1 = 2 slots … T5 = 6 |
| Gear and rule slots | extra-slot lines on worn gear, passive `STRIPSLOT n` rules |

Class tiers, the Wand bonus and the level cap (`comboSlotCapByLevel`) no longer add or cap hero slots. Enemies keep the
older count: base + one slot per class tier band reached (class points 1 / 20 / 60 / 120,
`classPresentation.tierThresholds`) + weapon-type slot (`wandEquippedComboSlotBonus` 0) + gear.

A strip longer than its slot count is trimmed from the end,
keeping cards the weapon requires.

**AMP.** Base AMP comes from effective INT on a curve: 1.0 at INT 0, rising as 1 + 1.48 × (INT ÷ 99)^1.1 to 2.48 at
INT 99, straight to 2.5 at INT 110 (`comboSystem.comboAmplifierMax` 2.5, `comboAmplifierMaxTech` 110,
`comboAmplifierCurveExponent` 1.1), then +0.004 per INT (`comboAmplifierOverflowPerPoint`). Examples: INT 10 ≈ 1.12,
INT 50 ≈ 1.70. Gear AMP lines multiply it: × (1 + gear AMP). AMP is linear (2026-12-11): a combo card deals 1 + n × (AMP − 1), where n is the
combo actions completed in the chain before it (INT sets the per-step gain AMP − 1). In a straight chain n = slot − 1
(slot 1 × 1, slot 2 × AMP, slot 3 × (2·AMP − 1)); jumps count actions, not slots, and a loop keeps counting into the next
lap. A miss, a non-combo roll or a plain wrap ends the chain (n = 0). In integers AMP is basis points: 10,000 +
(amp_bp − 10,000) × n (AMP 1.12 = 11,200 bp: n = 2 → 12,400 bp). Strip previews project n forward from the current
position. AMP grants and skill AMP add percents on top ([damage-and-defense.md](damage-and-defense.md)). The unnamed
normal attack gets no AMP. Enemies use the same curve on their INT.

**Routing** (after a card fires): a pending strip op wins; otherwise the card's routing field, first match: jump to
slot n, jump ahead n slots, skip next, repeat previous, loop to start, stop early (step 0), random slot, disable this
slot for the fight; otherwise the next slot. Disabled slots are skipped; a shuffle maps "next" through a per-fight
permutation. A loop to start keeps the step counting into the next lap (2026-11-29); a plain wrap resets it to 0.
Either way the turn's free swings stop at the lap boundary: the next turn starts at slot 1.

**Strip ops** (per fight): `strip_jump[:n]`, `strip_skip`, `strip_repeat`, `strip_loop`, `strip_stop`,
`strip_random`, `strip_disable`, `strip_shuffle`, `strip_replace_next:CARD` (card mechanics; rule verb
`STRIP op[:arg] [n]`). A replaced swing advances from the slot it replaced.

**Replays** (`RETRIGGER`, `PLAY`): a queued replay of a strip card resolves as an extra swing right after a landed hit,
with its own roll. Kinds: next slot, opener, finisher, slot n, first card with a tag, a named card. Up to 3 wait per
actor; a replay cannot queue another; a replay queued by the killing hit waits for the next enemy. Hero replays deal
× 0.5 (`combat.retriggerDamageMultiplier`). A "next" replay moves the strip past the replayed slot. Replays do not
move the step otherwise.

**Chain position**: a card marked to modify by chain position reads per-slot rows (damage, accuracy, extra hits).

**Encounter lock**: from the start of an enemy encounter to its end, strip reordering is refused.

## System flow

| Owns | Lifetime |
|---|---|
| The strip (ordered cards) | saved with the hero; edited out of combat |
| The combo step | per fight (reset at fight start and end) |
| Strip ops state (pending route, disabled slots, shuffle, replace-next, jumped-over slots) | per fight |
| Replay queue | per fight |

- **Reads**: the hero's cards and slot count inputs (weapon tier, gear lines, `STRIPSLOT` rules), effective INT
  and gear AMP, the flags of each swing ([dice-and-rolls.md](dice-and-rolls.md)), strip ops and replays from card and
  rule verbs ([rule-vocabulary.md](../03-rules/rule-vocabulary.md)).
- **Produces**: the card for each slot, the slot's AMP multiplier, the next slot, free-swing eligibility.
- **Raises**: combo-ended (`ONCOMBOEND`); feeds `ONCOMBO`, `ONCONSECUTIVEATTACK`; exposes keys `SLOT`, `SLOTS`, `STEP`
  and conditions `PREV` / `NEXT` to rules.
- **Order**: a combo hit resolves fully (damage, statuses, rules), then the step advances, then combo-ended triggers,
  then a queued replay, then the turn decides on a free swing.

```mermaid
flowchart LR
    BUILD["Hero build: cards, weapon tier,<br/>gear slots"] --> STRIP["Strip + slot count"]
    INT["INT, gear AMP"] --> AMP["AMP per slot"]
    STRIP -->|"card in slot"| SW["Swing resolver"]
    AMP --> SW
    SW -->|"flags"| STEP["Combo step"]
    RULES["Rule engine: STRIP, RETRIGGER"] --> OPS["Strip ops, replay queue"]
    OPS --> STEP
    STEP -->|"slot rise"| DICE["Dice"]
    STEP -->|"free swing?"| CLK["Turn clock"]
    STEP -->|"SLOT, STEP, ONCOMBOEND"| RULES
```

## Data and knobs

| Knob | bal-v99b |
|---|---|
| `comboSystem.comboThresholdRisePerSlot` / `comboThresholdRiseEvery` / `comboThresholdRiseStartSlot` | 1 / 1 / 2 |
| `comboSystem.comboAmplifierMax` / `comboAmplifierMaxTech` / `comboAmplifierCurveExponent` / `comboAmplifierOverflowPerPoint` | 2.5 / 110 / 1.1 / 0.004 |
| `combat.retriggerDamageMultiplier` | 0.5 |
| `lootSystem.comboSequenceBaseMax` / `comboSlotsPerWeaponTier` | 1 / 1 |
| `classPresentation.tierThresholds`, `wandEquippedComboSlotBonus` (enemy slots only) | [1, 20, 60, 120], 0 |

Card routing fields (Actions data): jump to slot, jump relative, skip next, repeat previous, loop to start, stop early,
disable slot, random, opener / finisher, chain-position rows. Cadence timing (ACTION ×N grants spread over slots, TURN
grants, RELEASE) is on [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).

## Connections

- Reads: [card-data-model.md](../04-cards/card-data-model.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md).
- Read by: [rule-anatomy.md](../03-rules/rule-anatomy.md), [combat-display.md](../08-ui/combat-display.md),
  [simulation-and-bots.md](../10-tools/simulation-and-bots.md), [enemies.md](../07-world/enemies.md).
