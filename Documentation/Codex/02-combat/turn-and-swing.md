[Codex](../README.md) › [Combat](README.md) › Turn and swing

# Turn and swing

A fight is a loop over a shared clock: the actor whose next action time comes first takes a turn, and a turn is one
swing plus any free combo swings it earns. The swing is the unit everything else hangs on: it picks a card, rolls,
lands or misses, deals damage, applies statuses, raises events for the rule engine and produces one log beat. Heroes
and enemies use the same swing; a hostile room acts on its own slow clock.

**Zoom out:** [Combat](README.md) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [combo-strip.md](combo-strip.md), [events-and-resolution.md](../03-rules/events-and-resolution.md), [enemies.md](../07-world/enemies.md), [dungeon-run.md](../01-game-flow/dungeon-run.md)

## Design intent

- Speed is tempo: a faster actor's turn comes round sooner (AGI's job, D2.4).
- The turn is the chain (D2.8): a combo roll fires a strip card and earns a free roll at the next slot before anyone
  else acts. The chain stops on a failed roll, at the end of the strip (no loop unless a card loops it, D2.11) or on a
  stun.
- A chain costs less time than its swings added up: avg swing × (1 + 0.25 × (n − 1)) (D2.12).
- A crit miss costs recovery: that swing's time doubles (D2.5).
- Nothing in a fight asks the player for input; the strip cannot be reordered while an encounter runs.

## How it works

**The clock.** Each actor has a next-action time on the fight's combat clock (seconds). Each step picks the living
actor with the lowest next-action time at or before now (ties go to the alphabetically first name); if none is ready,
the clock jumps to the next ready time. Everyone starts ready at 0; a surprise or first strike from exploration puts
the opener at 0 and the other side at 1. The room joins only when hostile, with a fixed 15 s base time. A turn search
gives up after 1000 steps (or 100 empty picks), which ends the fight as a guard against a stuck clock.

**Swing time** (seconds):

| Actor | Formula | bal-v91 |
|---|---|---|
| Hero | max(floor, base × AGI factor × weapon factor × slow factor ÷ (1 + set speed %) ÷ (1 + rule SPEED %)) | base 8 (`combat.baseAttackTime`), floor 2 (`combat.minimumAttackTime`) |
| Enemy | base × AGI factor (its identity's reference AGI) × weapon factor × archetype attack time × region speed affix × slow factor × enemy tempo ÷ (1 + rule SPEED %) | enemy tempo 2.5 (`combat.enemyAttackTimeMultiplier`) |
| Room | 15 × action length | fixed |

- AGI factor: AGI clamped to [10, 300] (`combat.agilityMin` / `agilityMax`), progress p = (AGI − 10) / 290, factor =
  1.0 − 0.7 × p^0.8 (`agilityMinSpeedMultiplier` 1.0, `agilityMaxSpeedMultiplier` 0.3, `agilitySpeedCurveExponent`
  0.8). Hero AGI above 130 counts at 10% (`heroAgilitySpeedSoftCap`, `heroAgilitySpeedOverCapEfficiency` 0.1); AGI from
  material sets is exempt (`heroAgilitySoftCapExemptsSets` true). Each hero AGI above 300 makes the swing 1% faster
  (`agilityOverflowSpeedPerPoint` 0.01).
- Weapon factor: the weapon's `attackSpeed` pulled toward 1 by `weaponSpeedSpread` (0.7), clamped to [0.5, 1.5], ÷ (1 +
  10% × weapon speed points) (`weaponSpeedPercentPerPoint`). Unarmed = 1.0.
- Slow factor: 1 ÷ 0.8 while slowed. Rule SPEED is floored at −50%.
- A hero whose raw swing is below the floor turns the excess into damage: × (1 + 0.75 × (floor ÷ raw − 1))
  (`speedOverflowDamageEfficiency`).

**One swing's duration** = swing time × the card's length (the unnamed normal attack is 1.0) × 2 on a crit miss ÷
(1 + this swing's speed bonus %), then × (1 + 0.15 × Stagger stacks) (Stagger spent) and ÷ (1 + 0.10 × Haste stacks)
(one Haste stack falls). The actor's next-action time moves forward by that much and the clock advances with it.

**A turn**:

```mermaid
flowchart TD
    R{"ready actor"} -->|hero or enemy| S{"stunned?"}
    S -->|yes| SK["log the skip, tick timers,<br/>next turn after one swing time"]
    S -->|no| SW["swing"]
    SW --> T["charge the swing's duration<br/>(opens a chain)"]
    T --> F{"combo roll advanced the strip<br/>without wrapping?"}
    F -->|yes| FS["free swing at the next slot;<br/>charge only the chain's extra cost"] --> F
    F -->|no| END["after the turn"]
    SK --> END
    END --> B["the actor's Bleed ticks"]
    B --> H{"hero?"}
    H -->|yes| HR["state events; gear HP regen"]
    H -->|no| DT["state events; poison, burn, acid tick<br/>on both sides if 5 s passed"]
    END --> RT{"die showed the room's<br/>trigger face?"}
    RT -->|yes| RB["room takes a bonus action"]
    R -->|hostile room| ENV["room acts if it chooses to,<br/>else waits 1 s"]
```

- Chain cost: after n swings the actor has paid avg(swing durations) × (1 + 0.25 × (n − 1)) (`comboChainGrowth`);
  each free swing charges only the increase.
- Free swings stop at strip length − 1 or 20, on a failed roll, on a wrap back to slot 1, on a stun, or when either
  side falls.
- Poison, burn and acid tick only in the after-turn step of an enemy turn, and only if 5 s of combat clock passed
  since that type last ticked; a long hero chain delays them to the enemy's next turn.
- Every hero swing (free swings included) counts as one turn for the turn counter rules read as `TURN`.

**Fight start**, in order: reset the clock and both actors' combo step; start the fight narrative; reset standing
stance, carried-over stores and the hero's per-fight rule state; add the actors to the clock (with first-strike
offsets); make each side the other's target; the enemy's and room's `ONFIGHTSTART` lines run; the hero's
`ONFIGHTSTART` is raised.

**Fight end**: `ONFIGHTEND` is raised if the hero won; the kill gets its moment on the board; the fight narrative
closes (carry-over stores saved, end summary shown); both actors' thresholds and the hero's combo reset; the hero's
encounter statuses are wiped. HP is not restored ([dungeon-run.md](../01-game-flow/dungeon-run.md)).

**One swing**:

```mermaid
sequenceDiagram
    participant TC as Turn clock
    participant SR as Swing resolver
    participant DI as Dice
    participant DM as Damage
    participant ST as Status
    participant RE as Rule engine
    participant CL as Combat log
    TC->>SR: actor and target
    SR->>RE: enemy turn hooks (ONTURN, ONENEMYACT)
    SR->>ST: tick the actor's timers
    SR->>DI: build thresholds, roll d20, pick card
    DI-->>SR: band, hit / combo / crit / crit miss
    SR->>RE: open the card's swing scope
    alt hit
        SR->>RE: SWING rules (before damage)
        SR->>DM: damage per hit
        DM-->>SR: HP lost, ward, lifesteal
        SR->>RE: ONEACHHIT per hit
        SR->>ST: statuses (×2 on crit)
        SR->>RE: card rules, enemy rules, material triggers
        SR->>RE: kill, health milestone, ONSTATUSAPPLY
        SR->>SR: advance combo step
    else miss
        SR->>ST: miss-time effects
        SR->>RE: up-next card's ONMISS, chain ended
    end
    SR->>SR: replay queued strip card (one level)
    SR->>ST: spend Rattle, Weaken, Focus; state events
    SR->>CL: swing result
    SR->>TC: duration (or chain extra)
```

**Enemy turns** run the same swing. The enemy picks its strip card or a non-combo action from its kit
([enemies.md](../07-world/enemies.md)); before the roll its own lines hear `ONTURN`, its next-swing grants apply and
the hero's lines hear `ONENEMYACT`. Enemies earn free combo swings too.

## System flow

| Owns | Lifetime |
|---|---|
| Each actor's next-action time, the combat clock | per fight |
| The open chain (swings, time charged) | per turn |
| Turn counter, last hero card | per fight |
| The swing result (card, rolls, flags, damage, status lines, replays) | per swing |

- **Reads**: swing time inputs from heroes, gear and enemies; the strip and step ([combo-strip.md](combo-strip.md));
  thresholds and flags ([dice-and-rolls.md](dice-and-rolls.md)); damage ([damage-and-defense.md](damage-and-defense.md));
  stun, Stagger, Haste ([statuses-and-stores.md](statuses-and-stores.md)).
- **Produces**: HP changes, statuses, combo step changes, the swing result for the log, the actor's next turn time.
- **Raises**: `ONFIGHTSTART`, `ONFIGHTEND`, `ONENEMYACT`, `ONTURN`, and every swing event (see
  [events-and-resolution.md](../03-rules/events-and-resolution.md)).
- **Order inside a swing**: pre-roll hooks → timers → thresholds → d20 and card → flags → card swing scope opens →
  hit or miss outcome → replay → spend own-action statuses → log beat → duration charged.

```mermaid
flowchart LR
    HERO["Hero / enemy stats, gear"] -->|"swing time"| CLK["Turn clock"]
    ST["Status stores"] -->|"stun, Stagger, Haste, slow"| CLK
    CLK -->|"actor"| SW["Swing resolver"]
    STRIP["Combo strip"] -->|"card"| SW
    SW --> DI["Dice"]
    SW --> DM["Damage"]
    SW --> ST
    SW -->|"events"| RE["Rule engine"]
    SW -->|"result"| LOG["Combat log"]
    SW -->|"duration"| CLK
    CLK -->|"after enemy turn"| DOT["DoT ticks"]
    DOT --> ST
```

## Data and knobs

| Knob | bal-v91 |
|---|---|
| `combat.baseAttackTime` / `minimumAttackTime` | 8 / 2 |
| `combat.enemyAttackTimeMultiplier` | 2.5 |
| `combat.agilityMin` / `agilityMax` / `agilityMinSpeedMultiplier` / `agilityMaxSpeedMultiplier` / `agilitySpeedCurveExponent` | 10 / 300 / 1.0 / 0.3 / 0.8 |
| `combat.heroAgilitySpeedSoftCap` / `heroAgilitySpeedOverCapEfficiency` / `heroAgilitySoftCapExemptsSets` | 130 / 0.1 / true |
| `combat.agilityOverflowSpeedPerPoint` | 0.01 |
| `combat.weaponSpeedSpread` / `weaponAttackTimeClampMin` / `Max` / `weaponSpeedPercentPerPoint` | 0.7 / 0.5 / 1.5 / 10 |
| `combat.speedOverflowDamageEfficiency` | 0.75 |
| `comboSystem.freeActionOnComboHit` / `comboChainGrowth` | true / 0.25 |
| `poison.tickInterval` | 5 s (0 in the patch means 5) |
| `statusEffects.effects.Stun.skipTurns` | 1 (0 in the patch means 1) |

## Connections

- Reads: [combo-strip.md](combo-strip.md), [dice-and-rolls.md](dice-and-rolls.md),
  [card-data-model.md](../04-cards/card-data-model.md), [enemies.md](../07-world/enemies.md),
  [environment-and-travel.md](../07-world/environment-and-travel.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md).
- Calls into: [events-and-resolution.md](../03-rules/events-and-resolution.md), [damage-and-defense.md](damage-and-defense.md),
  [statuses-and-stores.md](statuses-and-stores.md), [combat-log-and-narrative.md](combat-log-and-narrative.md).
- Read by: [dungeon-run.md](../01-game-flow/dungeon-run.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md),
  [combat-display.md](../08-ui/combat-display.md).
