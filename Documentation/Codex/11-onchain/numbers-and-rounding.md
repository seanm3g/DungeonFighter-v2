[Codex](../README.md) › [On-chain](README.md) › Numbers and rounding

# Numbers and rounding

Combat math today runs in double-precision floats and turns into whole numbers at fixed points, using four different
rounding rules. An on-chain engine works in integers, so it must reproduce each rounding point with the same rule. This
page lists:
- the number types,
- every rounding point in the damage, healing, scaling and loot paths,
- the non-integer functions the formulas use,
- a fixed-point plan.

> **Superseded (2026-12-08).** The engine now follows [integer-math.md](integer-math.md) everywhere: basis points,
> ticks, floor only, additive buckets, exported curve tables, integer fight state. The values the port had to settle
> below are settled there (the damage-reduction store is one basis-point unit; the clock is ticks with a fixed
> tie-break). This page records the float model it replaced.

**Zoom out:** [On-chain](README.md) · **Related:** [determinism-contract.md](determinism-contract.md), [damage-and-defense.md](../02-combat/damage-and-defense.md), [turn-and-swing.md](../02-combat/turn-and-swing.md), [enemies.md](../07-world/enemies.md), [progression-and-saves.md](../01-game-flow/progression-and-saves.md)

## Design intent

- **Whole numbers where the player sees them.** HP, damage, armor, attributes, stacks, XP and levels are integers.
  Everything between them (multipliers, percents, time) is fractional today.
- **The rounding rule is part of the rule.** A port that rounds half up where the game rounds half to even drifts by
  one HP here and there. Over a dungeon that changes kills, and then everything after.
- **Fixed point on chain.** No floats in the on-chain engine. Fractions become scaled integers with a stated scale, and
  every rounding point names its mode.

## How it works

### Types today

| Integer | Fractional |
|---|---|
| HP and max HP, damage, armor, STR / AGI / TEC / INT, level, XP | the combat clock, next-action times, swing time, swing length, speed % |
| status stacks and intensities, Burn / Acid / Bleed amounts, acid armor shred | poison % of max HP, DoT potency, damage reduction, Expose strip |
| Temp HP, Absorb, ward and other store amounts | standing block (stance) multiplier, slow multiplier |
| | weapon attack speed, rolled modifier values |

### The four rounding rules

| Rule | Meaning | Used where |
|---|---|---|
| **Half to even** | 2.5 → 2, 3.5 → 4. This is the default rounding everywhere unless stated. | most "round" steps below |
| **Half away from zero** | 2.5 → 3 | defense (damage reduction), block, Expose strip, displayed defense |
| **Truncate** | toward zero | single-hit raw damage, tag damage modifier, shield halving, damage-reduction store, room and search XP, max-HP change keeping the HP percent, some modifier bonuses |
| **Floor** | toward −∞ | multi-hit ticks (with carry), poison ticks, attribute damage, enemy level HP and stats, final enemy HP |

### Rounding points, in order

**Damage for one hit** ([damage and defense](../02-combat/damage-and-defense.md#how-it-works)):

1. Base damage, an integer: attribute damage (floor) + weapon damage (flat × tier, half-even) + equipment and
   modification flat. At least 1.
2. Multiplier chain, kept fractional with no rounding in between:
   - card damage % × early-game ramp × (1 + DMGMOD %)
   - × combo AMP: AMP base raised to the slot, × (1 + AMPMOD %) × (1 + skill AMP %) × INT multiplier
   - × damage multiplier × next-attack multiplier × STR multiplier × speed overflow × retrigger × enemy scaling
   - × crit, or the roll-band multiplier
   - × class tag
3. To an integer:
   - single hit: truncate;
   - multi-hit: floor each tick and carry the fraction into the next tick; the swing total is then held to its
     minimum.
4. Add the convert bonus, cap at the damage cap, and raise to at least 1.
5. Final steps, each one back to an integer before the next:

   | Step | Rule |
   |---|---|
   | outgoing status / set multiplier | half-even |
   | tag modifier | truncate |
   | verb bonus | integer add |
   | affix % | half-even |
   | enemy affix damage taken | half-even |
   | passive `TAKEN` % | half-even |
   | armor: whole percent from a table ([integer-math.md](integer-math.md)); remaining = damage × (100 − percent) ÷ 100 | down |
   | incoming set multiplier | half-even |
   | minimum damage | clamp |

**Other paths**:

| Path | Rule |
|---|---|
| Lifesteal: max(1, damage × %) | half-even |
| Poison tick: max HP × % ÷ 100 | floor |
| Burn / Bleed level scaling, hero DoT curve, foe potency, per-status share, DoT values from gear | half-even |
| Shield: damage × 0.5 | truncate |
| Rule heals | half-even, or floor with a 1e-9 nudge for fractional units |
| Max-HP bonus, payouts | half-even (payouts: some floor) |
| Enemy HP: level curve, then × runtime × tempo × health curve | floor, then floor |
| Enemy identity HP | half-even |
| Enemy stats and armor, identity reference attributes | floor |
| Dungeon scale on HP: a ratio rescale of current max | half-even (applied again on every rebuild) |
| Enemy damage curve × identity × encounter × affix × dungeon scale | stays fractional until the hit pipeline |
| Hero HP per level: round(total(L)) − round(total(L − 1)) | half-even |
| XP bar | half-even; room and search terms truncate |
| Gold and XP rewards | half-even |
| Item rolled values: min + u × (max − min), u a fraction in [0, 1) | kept fractional on the item; truncated or half-even where read, depending on the stat |
| Weapon damage: max(1, sum × quality); armor quality | half-even |

### Non-integer functions

| Function | Where |
|---|---|
| p^0.8 | AGI speed curve ([turn and swing](../02-combat/turn-and-swing.md#how-it-works)) |
| AMP base ^ slot, INT curve power | combo AMP ([combo strip](../02-combat/combo-strip.md)) |
| level ^ exponent, log-space interpolation between anchors (exp of a log) | enemy damage and health curves, identity calibration ([enemies](../07-world/enemies.md)) |
| t ^ exponent | enemy HP growth weight |
| (1 − p) ^ n | XP bar's hostile-room estimate |
| power on rarity weights | rarity chances ([item generation](../06-items/item-generation.md)) |
| power on region danger | region travel |

None of these depend on the swing. Each one is a function of level, attribute, slot or data. So the plan is to
**precompute them into tables when data is published**:
- enemy curves per level,
- the AGI factor per AGI value,
- AMP per slot,
- rarity weights per level.

The on-chain engine then only looks them up.

### The combat clock

- Time is fractional seconds.
- A swing's duration is swing time × length × modifiers.
- A free combo swing charges avg(durations) × (1 + 0.25 × (n − 1)) minus what was already charged.
- A fallback turn advance adds a 0.01 s buffer.
- First strike puts the opener at 0 and the other side at 1; the room starts at 15.
- DoTs tick when now − last tick ≥ 5 s.
- Turn order compares times for exact equality before the name tie-break.

On chain, the clock is an integer count of milliseconds. Every duration rounds once, half-even, at the point it is
added. With integers, ties are exact and need the fixed tie-break from the
[determinism contract](determinism-contract.md#how-it-works).

### Values the port must settle

| Value | Today | Port |
|---|---|---|
| Damage-reduction store | One step reads it as a percent (÷ 100), others read it as a fraction and decay it by 0.1 per turn. | One unit, basis points. |
| Dungeon scale on enemy HP | Applied as a ratio to the current max and rounded each time, so rebuilding an enemy more than once can drift its HP by a point. | Apply once, to the base HP. |
| Single-hit vs multi-hit conversion | Truncate vs floor-with-carry. They agree for positive damage. | Keep both. Damage is never negative at that point. |

## System flow

| Owns | Lifetime |
|---|---|
| The fixed-point scales and rounding modes | per data release |
| Precomputed curve tables | per data release, stored with the configuration |

- **Reads**: every formula in [Combat](../02-combat/README.md), [enemies](../07-world/enemies.md),
  [progression and saves](../01-game-flow/progression-and-saves.md) and [item generation](../06-items/item-generation.md).
- **Produces**: the integer values every swing writes.

## Data and knobs

Suggested scales for the on-chain engine:

| Quantity | Unit |
|---|---|
| percents, chances, damage reduction, multipliers | basis points (1.0 = 10,000); long chains in a 128-bit intermediate, rounded once at each listed point |
| time | milliseconds |
| rolled item values | integer at the stat's own scale (rolled once, stored) |
| curve tables | integers per level or attribute, precomputed |

Knobs that set the numbers above live in the balance patch: `combat.maximumDamageCap`,
`combat.criticalHitMultiplier`, `combat.agilitySpeedCurveExponent`, `comboSystem.comboChainGrowth`,
`poison.tickInterval` and the enemy curve anchors
([configuration and patches](../09-data-and-config/configuration-and-patches.md)).

## Connections

- Reads: [damage-and-defense.md](../02-combat/damage-and-defense.md), [turn-and-swing.md](../02-combat/turn-and-swing.md),
  [combo-strip.md](../02-combat/combo-strip.md), [statuses-and-stores.md](../02-combat/statuses-and-stores.md),
  [enemies.md](../07-world/enemies.md), [item-generation.md](../06-items/item-generation.md).
- Read by: [determinism-contract.md](determinism-contract.md), [state-and-accounts.md](state-and-accounts.md).
