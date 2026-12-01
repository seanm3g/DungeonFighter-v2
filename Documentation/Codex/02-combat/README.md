[Codex](../README.md) › Combat

# Combat

Combat is one fight between the hero and one enemy (plus a hostile room, when the room has hazards), resolved on a
shared clock. Whoever is ready first swings. A swing rolls a d20 against a ladder of bands (crit miss, miss, hit,
combo, crit); a combo roll fires the next card on the actor's strip and earns a free roll for the slot after it, so a
turn is a chain of rolls that runs until one fails. Damage runs through one calculator and one Defense curve, statuses
and resources live in one store registry, and every event a swing raises is handed to the rule engine
([03-rules](../03-rules/README.md)). This section covers the mechanics a swing is made of; the rule language, the
cards and the gear that feed it have their own sections.

```mermaid
flowchart LR
    CLK["Clock<br/>ActionSpeedSystem"] --> TURN["Turn<br/>CombatTurnHandlerSimplified"]
    TURN --> SEL["Pick card<br/>ActionSelector"]
    SEL --> DICE["Dice and bands<br/>ThresholdManager"]
    DICE -->|"combo"| STRIP["Strip advance<br/>ComboStep, ComboRouter"]
    DICE -->|"hit"| DMG["Damage and Defense<br/>DamageCalculator"]
    DMG --> FX["Statuses and stores<br/>CombatEffectsSimplified, Stores"]
    FX --> RULES["Rule dispatch<br/>ActionRules, RuleEngine"]
    STRIP -->|"free roll"| SEL
    RULES --> LOG["Log and narrative<br/>ActionExecutor, BattleNarrative"]
    LOG --> CLK
```

| Page | Covers |
|---|---|
| [turn-and-swing.md](turn-and-swing.md) | The fight loop, the speed clock, hero / enemy / room turns, stun skips, free combo actions, and one swing end to end |
| [dice-and-rolls.md](dice-and-rolls.md) | The d20 ladder, how thresholds are assembled each swing, TEC milestones, roll modification, advantage, crit and crit miss, roll events |
| [combo-strip.md](combo-strip.md) | The strip and `ComboStep`, slot count, per-slot threshold rise, AMP per slot, routing, strip ops, retriggers, the encounter lock |
| [damage-and-defense.md](damage-and-defense.md) | Raw damage layers, roll bands, AMP, status and tag multipliers, Defense DR and stance, the enemy damage curve, lifesteal and healing |
| [statuses-and-stores.md](statuses-and-stores.md) | Every combat status, DoT ticks, tempo statuses, Expose, the store registry, caps, effect handlers |
| [combat-log-and-narrative.md](combat-log-and-narrative.md) | The per-swing log block, the sequence HUD, F7 narrative mode, BattleNarrative, CombatEventBus, McpCombatLog |

## Key design decisions

- 2026-11-17 (D2.8, CORE_DESIGN_PASS): the combo happens inside one turn. A combo roll fires the strip card and earns a
  free roll at the next slot; mid-chain the plain-hit band is gone, so a link either fires or misses.
- 2026-11-15: each strip slot past the first needs one more on the die (combo slot rise), capped at 20.
- 2026-11-17 (D2.1): a plain HIT resets the chain. Enforced in code (`ComboSystemConfig.PlainHitAlwaysResetsChain`),
  whatever a patch sets.
- 2026-11-17 (D2.3): one AMP formula: INT curve × gear AMP, strip slot k deals AMP^(k−1).
- 2026-11-17 (D2.5): a crit amplifies the swing's effects too (statuses land twice); a crit miss is a miss with 2×
  recovery.
- 2026-11-17 (D2.12): a chain of n swings costs avg swing × (1 + 0.25 × (n − 1)).
- 2026-11-11: Expose absorbed Vulnerability and Armor Break; 2026-11-16: tempo statuses (Brittle, Stagger, Haste,
  Rattle) and an enforced Mark.
- 2026-11-30: no class damage or HP scalers; class parity comes from visible content.
- bal-v91 (2026-11-30): TEC stops lowering the combo threshold after TEC 60.

## Code roots

| Path | Holds |
|---|---|
| `Code/Combat/` | `CombatManager`, `CombatStateManager`, `TurnManager`, `CombatTurnHandlerSimplified`, `ThresholdManager`, `Stores`, `TempoStatuses`, `ExposeStatus`, `CombatEffectsSimplified`, `EffectHandlerRegistry`, narrative classes |
| `Code/Combat/Calculators/` | `DamageCalculator`, `HitCalculator`, `SpeedCalculator`, `ClassDefenseCalculator`, `StandingBlock`, `StatusCombatModifiers` |
| `Code/Combat/Turn/` | `StatusEffectProcessor` (DoT ticks), `HealthMilestoneTracker` |
| `Code/Combat/Events/` | `CombatEventBus`, `CombatEventTypes`, plus the rule-side hubs (owned by 03-rules) |
| `Code/Combat/Sequence/` | the per-swing sequence HUD and F7 flavor prose |
| `Code/Actions/` | `ActionExecutor`, `ActionSelector`, `ActionSpeedSystem`, `Execution/ActionExecutionFlow*`, `RollModification/`, `Conditional/` (strip ops, retriggers) |
| `Code/Entity/Actions/ComboRouting/` | `ComboRouter` |

## Data roots

| Data | Holds |
|---|---|
| Balance patch `combat` | speed, Defense K, status knobs, damage caps, TEC milestones (`GameData/Patches/Balance/<active>.json`) |
| Balance patch `combatBalance` | roll-band and crit damage multipliers |
| Balance patch `rollSystem` | the d20 ladder |
| Balance patch `comboSystem` | chain rules, slot rise, AMP curve |
| Balance patch `poison`, `statusEffects` | DoT tick interval, stun / slow values |
| Balance patch `enemySystem.damageCurve` | enemy damage by level band |
| `GameData/StatusAffinities.json` | status immunities |

The active patch is named in `GameData/PatchProfile.json` (`bal-v91` on 2026-11-30); see
[configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).

## Deep docs (L3)

- [COMBO_SLOT_RISE_2026-11-15.md](../../COMBO_SLOT_RISE_2026-11-15.md): the per-slot rise and why.
- [CORE_DESIGN_PASS_2026-11-17.md](../../CORE_DESIGN_PASS_2026-11-17.md): decisions D2.1 to D2.12 (dice and chain).
- [SYSTEM_STRUCTURE_REVIEW.md](../../SYSTEM_STRUCTURE_REVIEW.md): the damage layers and Defense math (2026-10-12, partly stale).
- [BALANCE_KNOBS.md](../../BALANCE_KNOBS.md): every patch knob (generated for fastbot-v18, stale values).
- [COMBAT_LOG_SPACING_STANDARD.md](../../COMBAT_LOG_SPACING_STANDARD.md): log spacing rules.
- [RULE_WIRING.md](../../RULE_WIRING.md): the events a swing raises and what rules do with them.
