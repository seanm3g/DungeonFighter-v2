[Codex](../README.md) › [Combat](README.md) › Turn and swing

# Turn and swing

A fight is a loop over a shared clock: the actor whose next action time comes first takes a turn, and a turn is one
swing plus any free combo swings it earns. A swing is the unit everything else hangs on: it picks a card, rolls, lands
or misses, deals damage, applies statuses, raises events for the rule engine and writes one log block. Heroes and
enemies run the same pipeline (`Enemy : Character`); a hostile room acts on its own slow clock.

**Zoom out:** [Combat](README.md) · **Zoom in:** [CORE_DESIGN_PASS_2026-11-17.md](../../CORE_DESIGN_PASS_2026-11-17.md) (D2.8–D2.12) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [combo-strip.md](combo-strip.md), [events-and-resolution.md](../03-rules/events-and-resolution.md), [enemies.md](../07-world/enemies.md), [dungeon-run.md](../01-game-flow/dungeon-run.md)

## Design intent

- Speed is tempo, not extra actions per round: a faster actor's clock comes round sooner (AGI's job, D2.4).
- The turn is the chain (D2.8): a combo roll fires a strip card and earns a free roll at the next slot, before anyone
  else acts. The chain stops on a failed roll, at the end of the strip (no loop by default, D2.11) or on a stun.
- A chain costs less time than its swings added up: avg swing × (1 + 0.25 × (n − 1)) (D2.12, `comboChainGrowth`).
- A crit miss costs a turn's worth of recovery: the swing's time doubles (D2.5).
- Nothing in a fight asks the player for input; the strip is locked while an encounter runs.

## How it works

**The clock.** `ActionSpeedSystem` keeps a `NextActionTime` per entity on the `GameTicker` combat clock. Each loop step
picks the live entity with the lowest `NextActionTime` at or before now (ties by name); if none is ready, the clock
advances to the next ready time. All entities start ready at 0; a surprise or a first strike from exploration puts
one side at 0.0 and the other at 1.0. The hero and enemy join with their swing time; a hostile room joins with a
fixed 15 s base. One call of `AdvanceSingleTurnAsync` gives up after 1000 loop steps (or 100 empty picks) without a
turn, as a guard against a stuck clock.

**Swing time** (`SpeedCalculator.GetBreakdown`, seconds):

| Actor | Formula | bal-v91 values |
|---|---|---|
| Hero | max(floor, base × AGI factor × weapon factor × slow ÷ (1 + set speed %) ÷ (1 + rule SPEED %)) | base 8 (`combat.baseAttackTime`), floor 2 (`minimumAttackTime`); AGI factor 1.0 at AGI 10 to 0.3 at AGI 300, curve exponent 0.8 (`agilityMin/Max`, `agility*SpeedMultiplier`, `agilitySpeedCurveExponent`); hero AGI above 130 counts at 10% (`heroAgilitySpeedSoftCap`, set AGI exempt); weapon `attackSpeed` spread 0.7, clamp 0.5–1.5, ÷ (1 + 10% × weapon speed points) |
| Enemy | base × AGI factor (identity reference AGI) × weapon × archetype / identity attack time × region speed affix × slow × enemy tempo ÷ (1 + rule SPEED %) | enemy tempo 2.5 (`combat.enemyAttackTimeMultiplier`): enemies swing 2.5× slower and hit harder through the damage curve |

A hero whose raw swing is below the floor turns the excess into damage: × (1 + 0.75 × (floor ÷ raw − 1))
(`speedOverflowDamageEfficiency`). Per swing, `ActionSpeedSystem.ComputeDuration` multiplies the swing time by the
card's `length` (×2 on a crit miss), divides by (1 + this swing's SPEED_MOD % + `CrossWires.ActionSpeedPercent`), then
applies Stagger (+15% per stack, spent) and Haste (÷ 1.10 per stack, one stack falls). The unnamed normal attack has
length 1.0.

**A turn** (`CombatTurnHandlerSimplified`):

```mermaid
flowchart TD
    R{"ready actor"} -->|hero / enemy| S{"stunned?"}
    S -->|yes| SK["StunProcessor: log the skip,<br/>decay timers, clock + one swing time"]
    S -->|no| SW["swing (ExecuteAction)"]
    SW --> T["ActionSpeedSystem.ExecuteAction<br/>opens the chain"]
    T --> F{"combo advanced the strip<br/>and did not wrap?"}
    F -->|yes| FS["free swing at the next slot<br/>ExecuteChainedAction adds only the chain's extra cost"] --> F
    F -->|no| END["after the turn"]
    SK --> END
    END --> B["holder's Bleed ticks"]
    B --> H{"hero turn?"}
    H -->|yes| HR["state events, gear HP regen"]
    H -->|no| DT["state events, poison / burn / acid<br/>tick on both sides (5 s gate)"]
    R -->|hostile room| ENV["room acts if it wants to, else +1 s"]
```

Free swings stop at `strip length − 1` or 20 (`MaxFreeComboActionsPerTurn`), on a failed roll, on a wrap to slot 1,
on a stun, or when either side falls. After every hero or enemy turn the room takes a bonus action if that turn's die
showed the room's trigger face (`Environment.TriggerRoll`). `TurnManager.RecordAction` counts every hero swing as one
turn (free swings included); rules read it as `TURN`.

**Fight start** (`CombatManager.RunCombat`): reset the clock and both combos, create the `BattleNarrative` and a new
`ActionSpeedSystem` (`TurnManager.InitializeBattle`), reset standing stance, persistence carry-overs and fight
counters, add the entities, point both sides' hub targets at each other, apply the enemy's and room's `ONFIGHTSTART`
lines, then raise `ONFIGHTSTART` for the hero.

**Fight end**: raise `ONFIGHTEND` if the hero won, end the narrative (`Persistence.OnFightEnd`, summary), clear both
actors' thresholds, reset the combo and wipe the hero's encounter statuses (`ClearEncounterTempEffects`). No healing
happens here; see [dungeon-run.md](../01-game-flow/dungeon-run.md).

**One swing**:

```mermaid
sequenceDiagram
    participant TH as TurnHandler
    participant AX as ActionExecutor
    participant FL as ActionExecutionFlow
    participant SEL as ActionSelector
    participant TM as ThresholdManager
    participant DC as DamageCalculator
    participant FX as CombatEffectsSimplified
    participant RU as ActionRules / RuleEngine
    participant SP as ActionSpeedSystem
    TH->>AX: ExecuteActionWithStatusEffectsColored
    AX->>FL: Execute(source, target)
    FL->>FL: enemy hooks (ONENEMYACT, ONTURN), decay timers
    FL->>TM: reset, TEC milestones, gear HIT/COMBO/CRIT
    FL->>SEL: d20 picks strip card or normal attack
    FL->>TM: cadence, passive, room and action shifts
    FL->>FL: advantage, roll bonus, hit / combo / crit flags
    FL->>RU: BeginSwing (card hears hub events)
    alt hit
        FL->>RU: SWING rules (pre-damage)
        FL->>DC: CalculateDamage (each hit of a multi-hit)
        FL->>FL: ApplyDamage, ONEACHHIT, lifesteal
        FL->>FX: ApplyStatusEffects(hit event)
        FX->>RU: card rules, enemy rules, mints, rule chains
        FL->>FL: kill / milestone events, advance ComboStep
    else miss
        FL->>FX: ApplyStatusEffects(miss event)
        FL->>RU: up-next card's ONMISS, chain ended
    end
    FL->>FL: retrigger (depth 1), clear consumed mods
    FL->>FL: Rattle, Weaken / Focus tick, state events
    FL-->>AX: ActionExecutionResult
    AX->>AX: log block, sequence steps, stance reset on target
    AX-->>TH: text
    TH->>SP: ExecuteAction / ExecuteChainedAction (duration)
```

**Enemy turns** run the same code. The enemy picks its strip card or a non-combo action from its kit
([enemies.md](../07-world/enemies.md)); before the roll its written lines hear `ONTURN` and its next-swing grants
apply (`EnemyRules.OnTurnStart`, `EnemyBonuses.BeginSwing`), and the hero's rules hear `ONENEMYACT`. Enemies earn free
combo swings too.

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/CombatManager.cs` | `RunCombat` (fight start / end), `AdvanceSingleTurnAsync` (one actor turn; the Action Lab steps it) |
| `Code/Combat/CombatStateManager.cs` | per-fight state: narrative, `TurnManager`, `FunMomentTracker`, entity setup |
| `Code/Combat/TurnManager.cs` | owns the `ActionSpeedSystem`, hero turn counter, last hero action, DoT entry |
| `Code/Combat/CombatTurnHandlerSimplified.cs` | hero / enemy / room turns, free combo swings, after-turn ticks |
| `Code/Actions/ActionSpeedSystem.cs` | readiness times, swing duration, chain cost |
| `Code/Combat/Calculators/SpeedCalculator.cs` | swing time breakdown (combat, tooltips and item screens share it) |
| `Code/Combat/StunProcessor.cs` | stun skip: log, `UpdateTempEffects`, `AdvanceOwnTimeline` by one swing time |
| `Code/Actions/ActionExecutor.cs` | swing entry, formats the result, queues sequence steps |
| `Code/Actions/Execution/ActionExecutionFlow*.cs` | the swing: `Execute`, `SelectActionAndResolveRoll`, `ApplyHitOutcome`, `ApplyMissOutcome` |
| `Code/Actions/Execution/MultiHitProcessor.cs` | multi-hit damage ticks |
| `Code/Combat/CombatTurnQueue.cs` | the board's turn-order preview |

**Extension points.** A new per-swing hook goes in `ActionExecutionFlow.Execute` (pre-roll or post-outcome) or, for
effects, behind `CombatEffectsSimplified.ApplyStatusEffects`. Prefer a rule event over new code
([events-and-resolution.md](../03-rules/events-and-resolution.md)). Anything that changes time goes through
`ActionSpeedSystem.ComputeDuration` so the board preview and the clock agree.

## Data and knobs

| Knob | bal-v91 | Code default |
|---|---|---|
| `combat.baseAttackTime` / `minimumAttackTime` | 8 / 2 | 8 / 0.1 |
| `combat.enemyAttackTimeMultiplier` | 2.5 | 1.0 |
| `combat.speedOverflowDamageEfficiency` | 0.75 | 0 |
| `combat.heroAgilitySpeedSoftCap` / `heroAgilitySpeedOverCapEfficiency` | 130 / 0.1 | off |
| `combat.weaponSpeedSpread` / `weaponSpeedPercentPerPoint` | 0.7 / 10 | 1.0 / 10 |
| `comboSystem.freeActionOnComboHit` | true | true |
| `comboSystem.comboChainGrowth` | 0.25 | 0.25 |
| `statusEffects.effects.Stun.skipTurns` | 0 (falls back to 1) | — |

## Connections

- Reads: the strip ([combo-strip.md](combo-strip.md)), the ladder ([dice-and-rolls.md](dice-and-rolls.md)), cards
  ([card-data-model.md](../04-cards/card-data-model.md)), enemy kits and tempo ([enemies.md](../07-world/enemies.md)),
  rooms ([environment-and-travel.md](../07-world/environment-and-travel.md)).
- Calls into: the rule engine ([events-and-resolution.md](../03-rules/events-and-resolution.md)), damage
  ([damage-and-defense.md](damage-and-defense.md)), statuses ([statuses-and-stores.md](statuses-and-stores.md)).
- Read by: the dungeon loop ([dungeon-run.md](../01-game-flow/dungeon-run.md)), sims
  ([simulation-and-bots.md](../10-tools/simulation-and-bots.md)), the board ([combat-display.md](../08-ui/combat-display.md)).

## Loose ends

- `TurnManager.DetermineTurnOrder`, `ExecuteTurn` and `ProcessRegeneration` have no callers in the live loop
  (`CombatTurnHandlerSimplified` does the work).
- The room's 15 s base speed is hard-coded in `CombatStateManager.InitializeCombatEntities`, not a knob.
- DoTs only tick after an enemy turn (`ProcessEnemyTurnAsync`), gated by 5 s of clock per type; a long hero chain
  delays every poison / burn / acid tick until the enemy's next turn.
- `CombatConfig.EnemyEnrageThresholdPercent` / `EnemyEnrageDamageMult` are read by nothing.
