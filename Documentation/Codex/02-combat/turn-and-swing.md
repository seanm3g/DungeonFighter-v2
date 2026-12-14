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
  else acts. The chain stops on a failed roll, at the end of the strip or on a stun (D2.11). A card that loops the
  strip back to slot 1 also ends the turn's free swings, but the step keeps counting into the next lap instead of resetting to 0.
- A chain costs less time than its swings added up: avg swing × (1 + 0.25 × (n − 1)) (D2.12).
- A crit miss costs recovery: that swing's time doubles (D2.5).
- Nothing in a fight asks the player for input; the strip cannot be reordered while an encounter runs.

## How it works

**The clock.** Each actor has a next-action time on the fight's combat clock, a whole number of ticks (100 ticks = 1
s; 2026-12-08). The clock moves only when combat moves it (swing durations and the jumps below), never with real
time, so a fight plays the same on screen and in a headless sim. Each step picks the living actor with the lowest
next-action tick at or before now; a tie goes to the actor added to the fight first: hero, then enemy, then the room
(names never matter; the turn-order preview uses the same rule). If none is ready, the clock jumps to the next ready
tick. Everyone starts ready at 0; a surprise or first strike from exploration puts the opener at 0 and the other side
at tick 100. The room joins only when hostile, with a fixed 15 s (1,500 tick) base time. A turn search gives up after
1000 steps (or 100 empty picks), which ends the fight as a guard against a stuck clock.

**Swing time** (ticks; each factor is basis points, 10,000 = ×1, and the product floors once at the end):

| Actor | Formula | bal-v99b |
|---|---|---|
| Hero | max(floor, base × AGI factor × weapon factor × slow factor ÷ (1 + set speed % + rule SPEED %)) | base 8 s = 800 ticks (`combat.baseAttackTime`), floor 2 s = 200 ticks (`combat.minimumAttackTime`) |
| Enemy | max(floor, base × AGI factor (the hero's starting AGI, so an L1 hero's base speed, flat with level) × (weapon factor × identity / archetype attack time × region speed affix) × slow factor ÷ (1 + rule SPEED %)) | `combat.enemyAttackTimeMultiplier` retired 2026-12-14 (no longer read) |
| Room | 1,500 ticks × action length | fixed |

- AGI factor: AGI clamped to [10, 300] (`combat.agilityMin` / `agilityMax`), progress p = (AGI − 10) / 290, factor =
  1.0 − 0.7 × p^0.8 (`agilityMinSpeedMultiplier` 1.0, `agilityMaxSpeedMultiplier` 0.3, `agilitySpeedCurveExponent`
  0.8). Hero AGI above 130 counts at 10% (`heroAgilitySpeedSoftCap`, `heroAgilitySpeedOverCapEfficiency` 0.1); AGI from
  material sets is exempt (`heroAgilitySoftCapExemptsSets` true). Each hero AGI above 300 makes the swing 1% faster
  (`agilityOverflowSpeedPerPoint` 0.01).
- Weapon factor: the weapon's `attackSpeed` pulled toward 1 by `weaponSpeedSpread` (0.7), clamped to [0.5, 1.5], ÷ (1 +
  10% × weapon speed points) (`weaponSpeedPercentPerPoint`). Unarmed = 1.0.
- Slow factor: 1 ÷ 0.8 while slowed. Set speed % and rule SPEED % add into one speed bonus (2026-12-08; before, they
  divided separately), floored at −50%. The AGI factor is a per-AGI table in basis points.
- A hero whose raw swing is below the floor turns the excess into damage: × (1 + 0.75 × (floor ÷ raw − 1))
  (`speedOverflowDamageEfficiency`).

**One swing's duration** (ticks) = floor(swing time × the card's length (the unnamed normal attack is 1.0) × 2 on a
crit miss ÷ (1 + this swing's speed bonus %, at least 0.1)), then × (1 + 0.15 × Stagger stacks), floored (Stagger
spent), and ÷ (1 + 0.10 × Haste stacks), floored (one Haste stack falls). The actor's next-action tick moves forward by
that much and the clock advances with it.

### Order of operations

A fight nests three loops: the **fight** runs **turns** until one side falls, and a turn runs one or more **swings**.
Each list below runs in exactly this order; a step that names a lower loop runs that whole loop before the next step.

#### 1. Fight start

1. Reset the clock and both actors' combo step.
2. Start the fight narrative.
3. Reset standing stance, carried-over stores and the hero's per-fight rule state.
4. Put the actors on the clock (with first-strike offsets) and make each side the other's target.
5. The enemy's and the room's `ONFIGHTSTART` lines run.
6. The hero's `ONFIGHTSTART` is raised.

#### 2. The fight loop

Repeat while both the hero and the enemy live:

1. **Pick who acts**: the living actor with the lowest next-action tick at or before now (ties: the actor added first,
   hero → enemy → room). If nobody is ready, jump the clock to the next ready tick and pick again.
2. **Announce** the actor's turn.
3. **Run that actor's turn** (§3 for a hero or enemy, §4 for a hostile room).
4. **Pause** for display pacing (skipped in sims).
5. **Room bonus action**: if a swing in that turn rolled the room's trigger face, the room acts now, on top of its own
   turns (hero and enemy turns only).
6. **Check for an end**: hero dead → loss; enemy dead → win; otherwise loop.

Guards: a single pick that takes more than 1000 passes, or 100 picks in a row with nobody ready, ends the fight.

#### 3. A hero or enemy turn

1. **Stunned?** Log the skip, tick the actor's timers, and push its next turn back by one swing time. Go to step 4.
2. **First swing** (§5) at the current strip slot.
3. **Free combo swings**: while the last swing's combo roll moved the strip forward without wrapping to slot 1, swing
   again at the next slot (§5). Stop on a failed roll, a wrap, a stun, either side falling, or after strip length − 1
   (at most 20) free swings. Each free swing charges only what it adds to the chain's cost:
   floor(sum of swing ticks × (1 + 0.25 × (n − 1)) ÷ n) after n swings (`comboChainGrowth`).
4. **The actor's Bleed ticks.**
5. **After-turn upkeep**, which differs by side:

   | Hero turn | Enemy turn |
   |---|---|
   | a. State events for both sides (`ONHPBELOW`, `ONWEAROFF`, …) | a. If the hero is dead, stop here |
   | b. Gear HP regen | b. Poison, burn and acid tick on **both** sides, each type only if 500 ticks (5 s) of clock passed since it last ticked |
   | | c. State events for both sides |

   So DoTs other than Bleed only tick after an enemy turn: a long hero chain delays them to the enemy's next turn.

Every hero swing (free swings included) counts as one turn for rules that read `TURN`.

#### 4. A hostile room's turn

The room has its own clock entry (1,500 ticks base). On its turn it acts if it chooses to (a hazard action on its
targets); otherwise it shows a quiet beat and waits 100 ticks (plus 1 tick, so equal speeds never share a tick).

#### 5. One swing

1. **Pre-roll hooks**, which differ by side:
   - Hero swing: the hero's turn start (counts `TURN`), then the enemy's lines hear `ONENEMYACT`.
   - Enemy swing: the hero's lines hear `ONENEMYACT`, then the enemy's own lines hear `ONTURN`, then its next-swing
     grants apply.
2. **Tick the actor's timers.**
3. **Roll**: build thresholds, roll the d20, pick the card (the strip card, or for an enemy a non-combo action from its
   kit, [enemies.md](../07-world/enemies.md)), and set the flags: hit, combo, crit, crit miss
   ([dice-and-rolls.md](dice-and-rolls.md)).
4. **Open the card's swing scope**: from here events also reach the swung card's own rules.
5. **Outcome**, hit or miss:
   - **Hit**: a. `SWING` rules before damage (hero swings only) → b. damage for each hit, then `ONEACHHIT` for that
     hit → c. the status pass: the card's statuses (×2 on a crit), then enemy written lines and on-hit affixes, then
     the card's rules, then material triggers → d. `ONSTATUSAPPLY` for statuses gained → e. a kill or a health
     milestone crossed raises its event, and each re-runs the status pass (c) for it → f. advance the combo step.
   - **Miss**: a. miss-time effects → b. the up-next strip card's `ONMISS` (`ONCRITICALMISS` on a crit miss) and the
     chain ends.
6. **Replay**: a queued strip-card replay runs now (one level deep).
7. **Spend own-action statuses**: Rattle, Weaken and Focus; then state events.
8. **Log beat**: the swing result goes to the combat log.
9. **Charge time**: the swing's duration (above), or for a free swing only the chain's extra cost.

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
    SR->>RE: 1. pre-roll hooks (TURN start or ONENEMYACT, ONTURN)
    SR->>ST: 2. tick the actor's timers
    SR->>DI: 3. thresholds, d20, card
    DI-->>SR: hit / combo / crit / crit miss
    SR->>RE: 4. open the card's swing scope
    alt 5. hit
        SR->>RE: SWING rules (before damage)
        SR->>DM: damage per hit
        DM-->>SR: HP lost, ward, lifesteal
        SR->>RE: ONEACHHIT per hit
        SR->>ST: statuses (×2 on crit)
        SR->>RE: enemy lines, card rules, material triggers
        SR->>RE: ONSTATUSAPPLY
        SR->>RE: kill or milestone (re-runs the status pass)
        SR->>SR: advance combo step
    else 5. miss
        SR->>ST: miss-time effects
        SR->>RE: up-next card's ONMISS, chain ended
    end
    SR->>SR: 6. replay queued strip card (one level)
    SR->>ST: 7. spend Rattle, Weaken, Focus, then state events
    SR->>CL: 8. swing result
    SR->>TC: 9. duration (or chain extra)
```

#### 6. Fight end

1. `ONFIGHTEND` is raised if the hero won.
2. The kill gets its moment on the board.
3. The fight narrative closes (carry-over stores saved, end summary shown).
4. Both actors' thresholds and the hero's combo reset.
5. The hero's encounter statuses are wiped. HP is not restored ([dungeon-run.md](../01-game-flow/dungeon-run.md)).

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
- **Order**: fight start → fight loop → turn → swing → fight end, step by step in
  Order of operations under [How it works](#how-it-works).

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

| Knob | bal-v99b |
|---|---|
| `combat.baseAttackTime` / `minimumAttackTime` | 8 / 2 |
| `combat.enemyAttackTimeMultiplier` | 2.5 in bal-v99b; not read since 2026-12-14 |
| `combat.agilityMin` / `agilityMax` / `agilityMinSpeedMultiplier` / `agilityMaxSpeedMultiplier` / `agilitySpeedCurveExponent` | 10 / 300 / 1.0 / 0.3 / 0.8 |
| `combat.heroAgilitySpeedSoftCap` / `heroAgilitySpeedOverCapEfficiency` / `heroAgilitySoftCapExemptsSets` | 130 / 0.1 / true |
| `combat.agilityOverflowSpeedPerPoint` | 0.01 |
| `combat.weaponSpeedSpread` / `weaponAttackTimeClampMin` / `Max` / `weaponSpeedPercentPerPoint` | 0.7 / 0.5 / 1.5 / 10 |
| `combat.speedOverflowDamageEfficiency` | 0.75 |
| `comboSystem.freeActionOnComboHit` / `comboChainGrowth` | true / 0.25 |
| `poison.tickInterval` | 5 s = 500 ticks (0 in the patch means 5) |
| `statusEffects.effects.Stun.skipTurns` | 1 (0 in the patch means 1) |

## Connections

- Reads: [combo-strip.md](combo-strip.md), [dice-and-rolls.md](dice-and-rolls.md),
  [card-data-model.md](../04-cards/card-data-model.md), [enemies.md](../07-world/enemies.md),
  [environment-and-travel.md](../07-world/environment-and-travel.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md).
- Calls into: [events-and-resolution.md](../03-rules/events-and-resolution.md), [damage-and-defense.md](damage-and-defense.md),
  [statuses-and-stores.md](statuses-and-stores.md), [combat-log-and-narrative.md](combat-log-and-narrative.md).
- Number model (ticks, floor, tie-break): [integer-math.md](../11-onchain/integer-math.md).
- Read by: [dungeon-run.md](../01-game-flow/dungeon-run.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md),
  [combat-display.md](../08-ui/combat-display.md).
