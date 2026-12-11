[Codex](../README.md) › Combat

# Combat

Combat is one fight between the hero and one enemy (plus the room, when the room is hostile), resolved on a shared
clock. Whoever is ready first takes a turn. A turn starts with a swing: a d20 read against a ladder of bands (crit
miss, miss, hit, combo, crit). A combo roll fires the next card on the actor's strip and earns a free roll for the slot
after it, so a turn is a chain of rolls that runs until one fails. Damage runs through one formula and one Defense
curve, statuses and resources live in one set of named stores, and every event a swing raises is handed to the rule
engine ([03-rules](../03-rules/README.md)). This section covers what a swing is made of; the rule language, cards and
gear that feed it have their own sections.

```mermaid
flowchart LR
    CLK["Turn clock"] -->|"who acts"| SW["Swing resolver"]
    STRIP["Combo strip"] -->|"card in slot"| SW
    SW -->|"thresholds, d20"| DICE["Dice"]
    DICE -->|"band, flags"| SW
    SW -->|"hit"| DMG["Damage"]
    DMG -->|"HP change"| SW
    SW -->|"statuses"| ST["Status stores"]
    ST -->|"Defense, speed, roll mods"| DMG
    ST --> CLK
    SW -->|"events"| RULES["Rule engine"]
    RULES -->|"grants, statuses"| ST
    SW -->|"combo: advance"| STRIP
    SW -->|"swing result"| LOG["Combat log"]
    SW -->|"swing time"| CLK
```

| Page | Covers |
|---|---|
| [turn-and-swing.md](turn-and-swing.md) | The fight loop, the speed clock, hero / enemy / room turns, stun skips, free combo swings, one swing end to end |
| [dice-and-rolls.md](dice-and-rolls.md) | The d20 ladder, how thresholds are built each swing, TEC milestones, roll modifiers, advantage, crit and crit miss, roll events |
| [combo-strip.md](combo-strip.md) | The strip and the combo step, slot count, per-slot threshold rise, AMP per slot, routing, strip ops, replays |
| [damage-and-defense.md](damage-and-defense.md) | The full damage formula, Defense and stance, the enemy damage curve, lifesteal and healing |
| [statuses-and-stores.md](statuses-and-stores.md) | Every combat status, DoT ticks, tempo statuses, Expose, the named stores and their caps |
| [combat-log-and-narrative.md](combat-log-and-narrative.md) | What each log beat carries and in what order, narrative mode, the fight narrative, the event feed |

## Key design decisions

- 2026-11-17 (D2.8): the combo happens inside one turn. A combo roll fires the strip card and earns a free roll at the
  next slot; mid-chain the plain-hit band is gone, so a link either fires or misses.
- 2026-11-15: each strip slot past the first needs one more on the die, capped at 20.
- 2026-11-17 (D2.1): a plain HIT resets the chain.
- 2026-11-17 (D2.3): one AMP formula: INT curve × gear AMP; strip slot k deals AMP^(k−1).
- 2026-12-11: AMP is linear on combo actions completed: 1 + n × (AMP − 1). Only crit scales damage by roll (×2.0). STATDMG boost.
- 2026-11-17 (D2.5): a crit amplifies the swing's effects as well as its damage (statuses land twice); a crit miss is a
  miss with 2× recovery time.
- 2026-11-17 (D2.12): a chain of n swings costs avg swing × (1 + 0.25 × (n − 1)).
- 2026-11-11: Expose absorbs Vulnerability and Armor Break. 2026-11-16: tempo statuses (Brittle, Stagger, Haste,
  Rattle) and an enforced Mark.
- 2026-11-30: no hidden class damage or HP multipliers; class parity comes from visible content.
- bal-v93 (2026-11-30): TEC stops lowering the combo threshold after TEC 60; bal-v94 (2026-12-03): after TEC 45.
- 2026-12-06: Temporary HP soaks incoming damage before HP (it was granted but never spent by damage before).
- 2026-12-08: integer combat math. Multipliers are basis points, time is ticks (1 s = 100), every rounding is floor;
  damage is a product of buckets in which "+X% damage" bonuses (Focus and passive `DAMAGE` included) add, and each
  reduction is its own step. The clock never reads real time; turn ties go to the actor added first (hero, enemy,
  room). See [integer math](../11-onchain/integer-math.md).

## Data the section owns

| Data | Holds |
|---|---|
| Balance patch `combat` | speed, Defense constant, status values, damage floors and caps, TEC milestones, enemy tempo |
| Balance patch `combatBalance` | roll-band and crit damage multipliers |
| Balance patch `rollSystem` | the d20 ladder |
| Balance patch `comboSystem` | chain rules, per-slot rise, AMP curve |
| Balance patch `poison`, `statusEffects` | DoT tick interval, stun and slow values |
| Balance patch `enemySystem.damageCurve` | enemy damage by level band |
| StatusAffinities | enemy tag × status → immune / resist / weak |
| FlavorText (`CombatNarratives`) | narrative lines |

The active balance patch on 2026-12-07 is `bal-v99b`; every value on these pages is that patch's. See
[configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
