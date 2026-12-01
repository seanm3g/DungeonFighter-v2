[Codex](../README.md) › [Combat](README.md) › Combo strip

# Combo strip

The strip is the hero's ordered row of cards (enemies have one too, from their kit). It is the build the player
arranges before a fight: during a fight the dice decide how far along it each turn gets. A combo roll fires the card
in the current slot and moves on; each further slot needs a higher roll and pays more AMP, so a long strip is a bet on
long chains. Cards can bend the path (jump, skip, loop, replay), but nothing asks for input once the fight starts.

**Zoom out:** [Combat](README.md) · **Zoom in:** [COMBO_SLOT_RISE_2026-11-15.md](../../COMBO_SLOT_RISE_2026-11-15.md), [CORE_DESIGN_PASS_2026-11-17.md](../../CORE_DESIGN_PASS_2026-11-17.md) (D2.3, D2.6, D2.8–D2.11) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [card-data-model.md](../04-cards/card-data-model.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [screens-and-input.md](../08-ui/screens-and-input.md)

## Design intent

- The chain is the show (D2.8): one turn walks the strip slot by slot until a roll fails.
- Later slots are harder (+1 per slot from slot 2, 2026-11-15) and stronger (AMP^(slot − 1), D2.3).
- A plain HIT resets the chain (D2.1); a failed link resets it (D2.10); the strip end ends the turn with the combo
  complete and the chain does not loop unless a card loops it (D2.11).
- Routing cards always work: the INT 10 gate on routing is off (D2.6, `comboSystem.intelligenceRoutingGate` false).
- INT is growth: it raises AMP and earns slots through class tiers; Wizard leans on long strips.
- The strip is frozen during an encounter (no reordering mid-fight).

## How it works

**State.** `Character.ComboStep` is an absolute counter; the current slot is `ComboStep % strip length`
(`ActionUtilities.ResolveComboStripIndex`). Slot 1 is index 0. `ComboStep` 0 means "not in a chain".

**A turn on the strip.**

```mermaid
flowchart TD
    A["slot = ComboStep % n"] --> B{"d20 total ≥ combo threshold<br/>(base + rise for this slot)?"}
    B -->|"yes (or natural 20)"| C["card in slot fires<br/>AMP^(slot index)"]
    C --> D["IncrementComboStep:<br/>ComboRouter picks next slot"]
    D --> E{"wrapped to slot 1?"}
    E -->|no| F["free roll at the next slot<br/>(threshold +1)"] --> B
    E -->|yes| G["chain complete, ComboStep 0<br/>turn ends"]
    B -->|"no, step 0"| H{"roll ≥ hit?"}
    H -->|yes| I["unnamed normal attack<br/>(×1.0, length 1.0)"]
    H -->|no| J["miss"]
    B -->|"no, mid-chain"| K["chain breaks: miss,<br/>ComboStep 0, ONCOMBOEND"]
```

A plain hit at step 0 leaves the step at 0. A strip card that lands below the combo threshold (forced or replaced
swings) resets the step if the chain had started. A miss resets it unless an Exemption rule applies
(`WHILE -> EXEMPT COMBO`). Every reset from a step above 0 publishes `ComboEnded` and dispatches the cards'
`ONCOMBOEND` rules (`ActionRules.DispatchChainEnded`).

**Per-slot rise** (`ThresholdManager.GetComboChainRise`): the slot about to roll is `ComboStep + 1`; from
`comboThresholdRiseStartSlot` (2) the threshold rises by `comboThresholdRisePerSlot` (1) every
`comboThresholdRiseEvery` (1) slots, capped at 20. Threshold changes from gear and cards move the stored base, never
the risen value. With base 14: slot 1 needs 14, slot 2 15, slot 3 16.

**Slot count** (`ComboSequenceMaxHelper.GetEffectiveMax`):

```
earned = comboSequenceBaseMax + class tier slots + weapon-type slot      (capped by comboSlotCapByLevel)
slots  = earned + gear ExtraActionSlots lines + passive STRIPSLOT rules + Action Lab slots   (no ceiling)
```

| Part | bal-v91 |
|---|---|
| `lootSystem.comboSequenceBaseMax` | 1 |
| Class tier slots | each class path adds one per tier band reached (class points 1 / 20 / 60 / 120, `classPresentation.tierThresholds`) |
| Weapon-type slot | `classPresentation.wandEquippedComboSlotBonus` 0 |
| `lootSystem.comboSlotCapByLevel` | L1 1 · L2 2 · L10 3 · L15 4 · L25 5 · L45 6 · L70 7 · L90 8 |

Gear and rule slots bypass the level cap (2026-11-29: no ceiling; `comboSequenceAbsoluteMax` is no longer read).

**AMP** (`CharacterCombatCalculator.GetComboAmplifier`, `ActionUtilities.SlotMultiplier`): base AMP comes from
effective INT on `ComboAmplifierCurve` (bal-v91: 1.0 at INT 0, a power ramp with exponent 1.1 to 2.48 at INT 99, 2.5 at
INT 110, then +0.004 per INT), × (1 + gear AMP mods). The card in slot index k deals AMP^k (slot 1 ×1, slot 2 ×AMP,
slot 3 ×AMP²). AMP_MOD and skill AMP rules then add plain percents on that slot's multiplier
([damage-and-defense.md](damage-and-defense.md)). With `singleAmpFormula` true, INT potency, the Mythic animal AMP
bonus, `comboSlotDamagePercentPerStep` and linear slots are off. The unnamed normal attack is not a combo action and
gets no AMP.

**Routing** (`ComboRouter.RouteCombo`, called from `Character.IncrementComboStep`): a pending strip mutation wins;
else the fired card's `ComboRouting` fields, first match: jump to slot, jump relative, skip next, repeat previous,
loop to start, stop early, random slot, disable this slot for the fight; else the next slot. Disabled slots are
skipped; a shuffle maps the next slot through a fight permutation. A loop to start keeps `ComboStep` growing, so the
chain stays alive into the next lap (2026-11-29); a plain wrap resets it to 0.

**Strip ops** (fight-scoped, `StripMutationState`): card and rule mechanics `strip_jump[:n]`, `strip_skip`,
`strip_repeat`, `strip_loop`, `strip_stop`, `strip_random`, `strip_disable`, `strip_shuffle`,
`strip_replace_next:CARD` (`StripMutationApplier`; rule verb `STRIP op[:arg] [n]`). A replaced swing advances the
strip from the slot it replaced (`Character.ReplacedStripSlot`).

**Retrigger** (`RetriggerScheduler`): a replay of a strip card resolved as a nested swing right after a landed hit.
Kinds: next slot, opener, finisher, slot n, first card with a tag, a named card (`PLAY`). Up to 3 wait per actor
(`MaxQueued`); a replay cannot schedule another (depth 1); a replay scheduled by the killing hit waits for the next
enemy. Hero replays deal × 0.5 (`combat.retriggerDamageMultiplier`); "next" replays move the strip past the replayed
slot.

**Chain position** (`ChainPositionBonusApplier`): a card with `ModifyBasedOnChainPosition` reads per-slot bonus rows
(damage, accuracy, multi-hit).

**Encounter lock**: `EnemyEncounterHandler` pushes `GameStateManager.PushComboStripEncounterLock()` for the encounter
and pops it after; `ActionStripReorderPolicy` and `MouseInteractionHandler` refuse strip reordering while it holds.

## Architecture

| File / class | Role |
|---|---|
| `Code/Entity/Character.cs` | `ComboStep`, `IncrementComboStep` (routing, loop, wrap), `GetComboActions` |
| `Code/Entity/CharacterEffectsState.cs` | `ResetCombo` (step 0, AMP 1) |
| `Code/Entity/ComboSequenceMaxHelper.cs` | slot count, trimming the strip to it |
| `Code/Entity/Actions/ComboRouting/ComboRouter.cs` | next-slot routing |
| `Code/Actions/Properties/ComboRoutingProperties.cs` | the card's routing fields, opener / finisher flags, chain-position rows |
| `Code/Actions/Conditional/StripMutationApplier.cs`, `StripMutationState.cs` | strip ops |
| `Code/Actions/Conditional/RetriggerScheduler.cs` | replay queue |
| `Code/Actions/ActionUtilities.cs` | slot index, AMP exponent, `SlotMultiplier`, `CalculateDamageMultiplier` |
| `Code/Actions/Execution/ActionExecutionFlow.Outcomes.cs` | step advance on hit, reset on miss, combo-ended dispatch |
| `Code/Combat/CombatTurnHandlerSimplified.cs` | free combo swings (`RunFreeComboActionsAsync`) |

**Extension points.** A new routing behaviour is a `ComboRouter.RoutingAction` plus a `strip_*` mechanic id; prefer a
`STRIP` rule line over a new card field. Anything that previews the strip (cards, odds, board) must read the same
`ThresholdManager.GetComboThreshold` and `ActionUtilities` helpers.

## Data and knobs

| Knob | bal-v91 | Code default |
|---|---|---|
| `comboSystem.comboThresholdRisePerSlot` / `RiseEvery` / `RiseStartSlot` | 1 / 1 / 2 | 1 / 1 / 2 |
| `comboSystem.resetChainOnNormalHit` | false (overridden: `PlainHitAlwaysResetsChain` is true) | true |
| `comboSystem.comboAmplifierMax` / `comboAmplifierMaxTech` / `comboAmplifierCurveExponent` / `comboAmplifierOverflowPerPoint` | 2.5 / 110 / 1.1 / 0.004 | 2.0 / 110 / 1.1 / 0 |
| `comboSystem.singleAmpFormula` | true | true |
| `comboSystem.intelligenceRoutingGate` | false | false |
| `combat.retriggerDamageMultiplier` | 0.5 | 1.0 |
| `lootSystem.comboSequenceBaseMax`, `comboSlotCapByLevel` | 1, table above | — |

Cadence timing (ACTION ×N grants spread over strip slots, TURN grants, RELEASE) is on
[verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).

## Connections

- Reads: cards and their routing fields ([card-data-model.md](../04-cards/card-data-model.md)), class points and INT
  ([attributes-and-classes.md](../05-heroes/attributes-and-classes.md)), gear slot lines
  ([base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), STRIP / RETRIGGER rule verbs
  ([rule-anatomy.md](../03-rules/rule-anatomy.md)).
- Read by: rule keys `SLOT`, `SLOTS`, `STEP` and conditions `PREV` / `NEXT`
  ([rule-anatomy.md](../03-rules/rule-anatomy.md)), the strip on the board
  ([combat-display.md](../08-ui/combat-display.md)), the sim bots' strip builders
  ([simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Loose ends

- `ComboAmplifierCurve.Compute(int technique, ...)` names its INT argument `technique` and its comments say TECH; AMP
  is driven by effective INT.
- The AMP exponent is the first strip slot holding the card (`TryGetComboActionSlotIndex`, by reference then by
  name), so a card placed twice may get the first copy's AMP.
- `ActionUtilities.CalculateDamageMultiplier` has an `else if (source is Enemy)` branch that never runs
  (`Enemy : Character` takes the first branch).
- `ComboSystemConfig.ResetChainOnNormalHit` is false in bal-v91 but has no effect while the static
  `PlainHitAlwaysResetsChain` is true.
