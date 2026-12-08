[Codex](../README.md) › [On-chain](README.md) › Integer math

# Integer math

How the engine computes damage, defense, swing time and turn order with integers only. Since 2026-12-08 (branch
`v51-equation-cleanup`) the C# engine itself follows this model, so it is the reference an on-chain port matches. It
replaces the float chain and the four rounding rules described in [numbers-and-rounding.md](numbers-and-rounding.md)
for these paths. The code lives in `Code/Combat/FixedMath.cs`.

**Zoom out:** [On-chain](README.md) · **Related:** [numbers-and-rounding.md](numbers-and-rounding.md), [determinism-contract.md](determinism-contract.md), [damage-and-defense.md](../02-combat/damage-and-defense.md), [turn-and-swing.md](../02-combat/turn-and-swing.md)

## Design intent

- **Integers only.** Every value a swing reads or writes is an integer: HP, damage, ticks, stacks, and multipliers
  in basis points. No floats, so every machine and every validator gets the same answer.
- **One rounding rule: floor.** Every conversion to a whole number rounds down. There is no half-even, half-up or
  truncation-versus-floor distinction left to match.
- **Bonuses add, buckets multiply.** "+X% damage" bonuses of the same kind add up inside one bucket. The few
  buckets multiply together. Stacking ten small bonuses can't compound into a huge number, and a player can add up
  the card text. Attribute scaling (STR, INT) has its own buckets, so a card's "+30%" is still +30% on a strong hero.
- **Every reduction is its own step.** Each "−X%" (Weaken, TAKEN, Defense, set reductions) multiplies the whole
  number and floors it before the next one. Reductions never sum with each other, so stacking them can't reach 100%.
- **Extra resolution, then truncate.** A chain of multipliers runs at 1/10,000 of a point and floors only at the end.
  The same idea sets the time unit: 1 second = 100 ticks.
- **u64 is enough.** Every intermediate fits a 64-bit integer at the game's ranges, so the port needs no u128.

## How it works

### Units

| Quantity | Unit | Example |
|---|---|---|
| Multiplier or percent | basis points (bp): 10,000 = 1.0, 100 = 1% | ×1.5 = 15,000; +12% = 1,200 |
| Time | ticks: 100 per second | 1.50 s = 150 ticks |
| HP, damage, Defense rating, stacks, attributes | whole numbers | |
| A multiplier chain in progress | the accumulator: value × 10,000 | 93.7125 damage = 937,125 |

### Three primitives

Every formula below is built from these three operations. A port implements exactly these.

```
floor_div(a, b)  = a ÷ b rounded toward −∞ (Rust: a.div_euclid(b) for b > 0)
apply_bp(v, bp)  = floor_div(v × bp, 10_000)                 // one standalone % step
acc              = value × 10_000                             // start a chain
acc.mul(bp)      = acc = floor_div(acc × bp, 10_000)          // each multiplier in a chain
acc.div(bp)      = acc = floor_div(acc × 10_000, bp)          // a "+X% faster" divisor
acc.whole        = floor_div(acc, 10_000)                     // the one floor at the end
acc.fraction     = acc − acc.whole × 10_000                   // carried by multi-hit ticks
```

### Damage of one hit

**Step 1, base damage** (whole number, at least 1):
- hero: attribute damage + weapon damage + scaled weapon flat + equipment flat + modification flat;
- enemy: reference attribute damage + weapon damage.

**Step 2, the bucket product.** Start the accumulator at the base and multiply these buckets in this order:

| # | Bucket | Value in bp | What adds inside it |
|---|---|---|---|
| 1 | CARD | the card's damage % (170% = 17,000) | nothing; one card |
| 2 | CALLER | the swing's own multiplier (multi-hit share, a verb rescaling the hit); usually 10,000 | nothing |
| 3 | STAT | 10,000 + STR × per-point bp (heroes) | nothing; one attribute |
| 4 | INCREASED | 10,000 + Σ bonuses, floored at 0 | card-text bonuses and passive `WHILE -> DAMAGE n%` lines (cards, items, skills, enemy and dungeon lines; they may read the target); consumed DMGMOD; next-attack multiplier; early-game starter ramp; speed overflow; animal set outgoing; Mark of Class charm; **Focus** (active stacks × per-stack bp) |
| 5 | SLOT AMP | the combo slot's multiplier | nothing; one slot |
| 6 | AMP MODS | 10,000 + Σ bonuses, floored at 0 | consumed AMP_MOD; skill AMP |
| 7 | INT | 10,000 + INT × per-point bp (heroes) | nothing; one attribute |
| 8 | ROLL | crit, combo band or normal band | nothing; one band |
| 9 | SIDE | enemy damage scaling (curve × identity × encounter × affix, one number per enemy), or the hero's retrigger trim; otherwise 10,000 | nothing |

```
acc = base × 10_000
for bucket in [CARD, CALLER, STAT, INCREASED, SLOT_AMP, AMP_MODS, INT, ROLL, SIDE]:
    acc.mul(bucket)
if multi-hit swing: acc += carry; carry = acc.fraction
raw = acc.whole
raw += convert bonus (whole number)
raw = min(raw, damage cap)
raw = max(raw, 1)          // single hits; multi-hit ticks may be 0 and the swing total is held to the minimum
```

**Step 3, reductions and adjustments.** Each step works on the whole number and floors before the next one, in this
order:

| # | Step | Formula |
|---|---|---|
| 1 | Weaken on the attacker | `d = apply_bp(d, weaken_bp)` (5,000 at bal-v99b) |
| 2 | Tag matchups (element / class / rarity tags vs the target) | `d = apply_bp(d, tag_bp)` |
| 3 | Verb presets (CASH IN, DETONATE, …) | `d += bonus` (whole number) |
| 4 | Enemy prefix damage taken | `d = apply_bp(d, taken_bp)` |
| 5 | Passive `TAKEN n%` lines on the defender | `d = apply_bp(d, max(0, 10_000 + n × 100))` |
| 6 | Defense | below |
| 7 | Animal set incoming reduction | `d = apply_bp(d, bp)` |
| 8 | Material set incoming reduction | `d = apply_bp(d, bp)` |
| 9 | Minimum damage | `d = max(d, minimum)` when d > 0 (heroes); at least 1 (single hits on enemies) |

### Defense

The diminishing-returns curve stays, in integers. K is the Defense constant (`combat.armorReductionFactor`, 275 at
bal-v99b).

```
status_points = apply_bp(K, Σ(Harden stacks × bp) + Σ(Fortify stacks × bp) − Σ(Expose stacks × bp))
effective     = apply_bp(rating, block_bp) + status_points       // pierce: min(0, status_points)
dr_bp         = 0 if effective == 0
                else max(−5_000, floor_div(effective × 10_000, |effective| + K))
d             = max(0, apply_bp(d, 10_000 − dr_bp))
```

A negative `effective` (Expose) gives a negative DR, which means extra damage, capped at +50%.

### Swing time

**Attack time** (a function of the build only):

```
speed_bp = max(−5_000, Σ "+X% speed" bonuses in bp)       // set bonuses and WHILE -> SPEED lines, one bucket
acc      = base_ticks × 10_000                              // 8 s = 800 ticks at bal-v99b
acc.mul(agi_bp)                                             // AGI curve, a table indexed by AGI (below)
acc.mul(weapon_bp)                                          // weapon speed, class speed, item speed, speed points; enemy archetype and tempo
acc.mul(slow_bp)                                            // Slow debuff, 10,000 when none
acc.div(10_000 + speed_bp)
attack_ticks = max(floor_ticks, acc.whole)                  // floor 2 s = 200 ticks
```

**One swing**:

```
acc = attack_ticks × 10_000
acc.mul(card_length_bp)                       // BRUTE SWING 1.50 = 15,000
if critical miss: acc.mul(20_000)
if SPEED_MOD:     acc.div(max(1_000, 10_000 + speed_mod_bp))
ticks = acc.whole
if Stagger: ticks = apply_bp(ticks, 10_000 + stacks × bp); Stagger is spent
if Haste:   ticks = floor_div(ticks × 10_000, 10_000 + stacks × bp); one stack is spent
```

**Combo chain** (free combo swings in the same turn): a chain of n swings costs the average swing × (1 + growth ×
(n − 1)), with growth `comboSystem.comboChainGrowth` (2,500 bp at bal-v99b):

```
chain_cost(sum, n) = floor_div(sum × (10_000 + growth_bp × (n − 1)), n × 10_000)
extra charged      = max(0, chain_cost(sum, n) − already charged)
```

### Turn order

- **The clock is a whole number of ticks.** It moves only when combat advances it: swing durations, the opening
  jumps, and the wait to the next ready actor. It never reads wall time. (Before 2026-12-08, interactive play also
  advanced the clock with real elapsed time. That is removed.)
- **The next actor** is the one with the lowest next-action tick that is at or before now.
- **Ties** go to the actor added to the fight first: hero, then enemy, then the room. Names never matter.
- **Opening:** first strike puts the opener at tick 0 and the other side at tick 100.
- **A fallback advance** (an actor with nothing to do) adds 1 tick, so equal speeds don't land on the same tick.

### Precomputed tables

A few inputs come from smooth curves (powers, logs). None of them depends on a swing: each is a function of an
attribute, a level or data. The engine converts each one to basis points once, rounding to the nearest bp. A port
stores the result as a table and never evaluates the curve. **`DF.exe ONCHAINTABLES [out.json]`** writes every
table and the integer knobs for the active data, patch and card set:

| Table (JSON key) | Index | Source |
|---|---|---|
| `agilitySpeedBp` | AGI 0–400 | `min + (max − min) × ((AGI − 10) / 290)^0.8` |
| `enemyDamageCurveBp` | enemy level 1–30 | the enemy damage curve (log-space interpolation between anchors) |
| `enemyHealthCurveBp` | enemy level 1–30 | the enemy health curve |
| `heroHealthCurveBp` | hero level 1–30 | the hero health curve |
| `xpToNextLevel` | hero level 1–30 | XP needed to advance from that level |
| `knobs` | | K, base / minimum attack ticks, crit and band bp, per-stack bp, chain growth, DoT interval ticks, damage cap |

Two curves need no table because they are integer loops:
- **Slot AMP:** AMP^slot is `slot` repeated `apply_bp(mult, amp_bp)` steps from 10,000 (linear mode:
  10,000 + (amp_bp − 10,000) × slot); the hero's per-slot % is one more `apply_bp`.
- **Enemy damage scaling:** curve × identity × encounter × affix, each an `apply_bp`.

Authored data (card damage %, card length, crit multiplier, per-stack values) is converted the same way when data is
published: nearest bp, once.

### HP, heals and amounts

Every other whole-number result uses one of these shapes, always with floor:

| Shape | Formula | Used by |
|---|---|---|
| n% of a value | `apply_bp(value, n × 100)` | HEAL n%, Temp HP from max HP, PAY n%, BLOOD PRICE, poison ticks, cash payouts, room search heals, the post-fight heal |
| × a multiplier | `apply_bp(value, mult_bp)` | enemy HP and reward multipliers, armor quality, StatusAffinity, DoT level scaling (10,000 + (level − 1) × per-level bp) |
| amount × count | `floor_div(amount_bp × count_bp, 10_000²)` | `ADD n PER …`, `DAMAGE n PER …`, chain-position bonuses |
| a rule amount | `floor_div(amount_bp, 10_000)` | ranks, charges, faces, passive HIT / COMBO / CRIT, rolled item values when read |
| keep a ratio | `floor_div(current × new_max, old_max)` | HP when max HP drops, multi-body enemies |
| a curve table | the table entry, floored | hero HP per level (difference of two entries), XP bar |

Rule amounts on the owned-rule pipeline are basis points the whole way: authored amount × PER, × the crit amplifier,
× AMPLIFY, each an `apply_bp`. A fractional amount becomes whole units plus a chance for one more: the fraction in bp
is a `chance_bp` draw.

**DoT timing:** a poison, burn or acid tick is due when (now ticks − last tick ticks) ≥ the interval in ticks (500).

## Worked example

Barbarian, BRUTE SWING (170%, length 1.50), base damage 20, STR 30, INT 10, slot 1, combo band roll. The target has
Defense 50. bal-v99b numbers.

| Step | Value |
|---|---|
| acc = 20 × 10,000 | 200,000 |
| × CARD 17,000 | 340,000 |
| × CALLER 10,000 | 340,000 |
| × STAT 17,500 (STR 30 × 250 bp = +7,500) | 595,000 |
| × INCREASED 10,000 (no bonuses) | 595,000 |
| × SLOT AMP 10,000 | 595,000 |
| × AMP MODS 10,000 | 595,000 |
| × INT 10,500 (INT 10 × 50 bp = +500) | 624,750 |
| × ROLL 15,000 (combo band ×1.5) | 937,125 |
| × SIDE 10,000 | 937,125 |
| raw = floor(937,125 ÷ 10,000) | **93** |
| DR bp = floor(50 × 10,000 ÷ (50 + 275)) | 1,538 |
| d = floor(93 × 8,462 ÷ 10,000) | **78** |

Swing time, same hero: AGI 30 gives an AGI factor of 9,175 bp. With a mace at 12,000 bp:
800 × 10,000 → × 9,175 → × 12,000 → 8,808,000, so the attack time is 880 ticks. BRUTE SWING: 880 × 1.50 = **1,320
ticks** (13.2 s).

## What is still float in the engine

Since 2026-12-08 every gameplay result is an integer computed by the rules on this page, and every draw comes from
the generator in [randomness.md](randomness.md). Doubles remain only where they don't decide an outcome, or where they
are data a port receives as a table:

| Remains | Why it is safe |
|---|---|
| Curve evaluation (powers, logs) | data only; exported by `ONCHAINTABLES` |
| Config and catalog values (1.5, 0.15) | converted to bp once, nearest; a port receives the bp |
| The damage-reduction store (`DamageReduction`, decays 0.1 per turn) | read as bp at the point of use; not used by the minimal set |
| Display, pacing, UI timing, travel animation | never feeds gameplay |
| Tools (sims, balance scripts) | outside the game |

## System flow

| Owns | Lifetime |
|---|---|
| Units, primitives, bucket order, reduction order | per release of the engine; a change here changes every outcome |

- **Reads**: the balance patch knobs listed below.
- **Produces**: every damage number, every swing time, the turn order.

## Data and knobs

| Knob | Read as |
|---|---|
| `combat.armorReductionFactor` | K, whole points (275) |
| `combat.baseAttackTime`, `combat.minimumAttackTime` | ticks (800, 200) |
| `combatBalance.criticalHitDamageMultiplier` | ROLL bp (15,900) |
| `combatBalance.rollDamageMultipliers.combo` / `.basic` | ROLL bp (15,000 / 12,143) |
| `combat.statusFocusDamagePerStack` | INCREASED bp per stack (1,500) |
| `combat.statusWeakenDamageMultiplier` | reduction bp (5,000) |
| `combat.strengthDamagePerPoint`, `combat.intelligenceAmpPerPoint` | bp per point (250, 50) |
| `combat.statusHardenDefensePerStack` | bp of K per stack (1,500) |
| `comboSystem.comboChainGrowth` | bp (2,500) |

## Connections

- Reads: [damage-and-defense.md](../02-combat/damage-and-defense.md), [turn-and-swing.md](../02-combat/turn-and-swing.md),
  [statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Read by: [numbers-and-rounding.md](numbers-and-rounding.md), [determinism-contract.md](determinism-contract.md).
