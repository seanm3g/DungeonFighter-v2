[Codex](../README.md) › [On-chain](README.md) › Determinism contract

# Determinism contract

An on-chain fight has to come out the same for every validator, every client preview and every later replay. This page
sets the contract that makes that true:
- what a run is a function of,
- what must match bit for bit,
- where today's build is not yet deterministic,
- how a port proves it matches.

**Zoom out:** [On-chain](README.md) · **Related:** [randomness.md](randomness.md), [numbers-and-rounding.md](numbers-and-rounding.md), [state-and-accounts.md](state-and-accounts.md), [turn-and-swing.md](../02-combat/turn-and-swing.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **A fight is a pure function.** No input is taken inside a dungeon except the continue / leave choice between rooms
  ([dungeon run](../01-game-flow/dungeon-run.md)). So the outcome of a fight is fully set by:
  - the hero record,
  - the item records worn,
  - the enemy and the room,
  - the game data and balance patch in force,
  - the random seed.
- **One engine is the authority.** The on-chain engine decides outcomes. The game client draws them, and it may
  preview a fight by running the same contract locally, but a preview never decides anything.
- **Display never touches gameplay.** Log text, narrative, names, art and pacing must not draw from the gameplay
  random stream or read the clock that orders turns.
- **Match the contract, not the old internals.** A port does not have to copy the current build's internal random
  generator or its floating-point quirks. It must meet this contract and pass the conformance vectors
  ([below](#how-it-works)) produced from a reference that meets the same contract.

## How it works

### Inputs and outputs

| Scope | Inputs | Outputs |
|---|---|---|
| One swing | both actors' state, the swung card, the rule book, data, the next draws of the fight stream | HP, store and status changes, combo step, events fired, the actor's next action time, one log beat |
| One fight | hero, worn items, enemy, room, data, fight seed | win or loss, final HP, carried stores, swing list |
| One room | the above plus room generation draws | fight result, search finds, XP |
| One run | hero, items, dungeon choice, data, run seed, the continue / leave answer after each room | clear / leave / death, XP, loot item, HP |

All of a run's randomness comes from its seed through the streams in [randomness.md](randomness.md). Nothing else may
vary: not wall time, not process, not machine, not locale.

### What must match bit for bit

- Every random draw, in order, with its range and its mapping to a result (d20 face, weighted pick, chance check).
- Every integer conversion, with the rounding mode it uses today ([numbers-and-rounding.md](numbers-and-rounding.md)).
- The turn order: next-action times, and the tie-break when two are equal.
- The order of operations in a fight, turn and swing ([turn and swing](../02-combat/turn-and-swing.md#how-it-works)).
- The order of rule resolution: owner order, chains, and stop on a repeat fire
  ([events and resolution](../03-rules/events-and-resolution.md)).
- The iteration order of every weighted table. Data tables are ordered lists, and a weighted pick walks them in file
  order.

### Where today's build is not deterministic

These are observable behaviours of the current build. The reference build must fix them, or route around them,
before its output can serve as conformance vectors.

| Area | Today | Required |
|---|---|---|
| Turn clock | In interactive play the combat clock also advances with real elapsed time while the game ticker runs, which can change who acts next. Seeded headless runs use an isolated clock and are unaffected. | The clock advances only by swing durations and the documented jumps. |
| Tie-break | Equal next-action times go to the alphabetically first name. The live scheduler compares names in a locale-sensitive way, while the turn preview compares them by code point. | Compare names by code point, or better, by a fixed actor index (hero, enemy, room). |
| Cosmetic draws | Exploration messages, fallback room names and descriptions, default hero names, victory limericks and verse attribution draw from the same stream as gameplay. | All of these move to a separate cosmetic stream, or become seeded from the swing result. |
| Per-process hashes | One victory epithet seeds from a per-process string hash. It is cosmetic only, but it varies per run of the program. | A stable hash (for example FNV-1a, as item rolls already use). |
| Weighted maps | Item slot weights, pool weights and class-material chances are walked in map insertion order. This holds in practice but is not specified anywhere. | Ordered lists in data, walked in file order. |
| Test overrides | Developer roll overrides can force die faces. They are off in play. | No override path on chain. |
| Locale | Rule and modifier parsing ignores locale, but one spreadsheet import parses decimals with the machine's locale. | Data is parsed off chain into fixed-point values ([numbers-and-rounding.md](numbers-and-rounding.md)). |
| Number types | Combat math uses double-precision floats, with several rounding modes in a fixed order. | Fixed-point integers that reproduce each documented rounding point. |

### Conformance vectors

A port proves it matches by replaying recorded fights:

1. The reference build (today's game with the fixes above) runs seeded headless fights and dungeons
   ([simulation and bots](../10-tools/simulation-and-bots.md)). Seeded runs there already replay exactly across machines
   when they read the same data.
2. Each vector records:
   - the input set: hero, items, enemy, room, data hash, patch hash, seed,
   - the swing list: actor, card, d20 face, modified face, flags, damage, HP after, next action time,
   - the final state.
3. The port runs the same inputs and must produce the same swing list and final state, field by field.
4. Vectors cover the single-card fight snapshots used for card regression, every enemy kit, every room affix, each
   status, multi-hit, crit and crit miss, a wrap of the strip, a kill mid-chain, and full dungeons at the band
   midpoints (L3, L8, L13, L18).

```mermaid
flowchart LR
    IN[("Input set<br/>hero · items · enemy · room<br/>data hash · seed")] --> REF["Reference build"]
    IN --> PORT["On-chain engine"]
    REF --> V1[("Swing list + final state")]
    PORT --> V2[("Swing list + final state")]
    V1 --> CMP{"Field by field equal?"}
    V2 --> CMP
```

## System flow

| Owns | Lifetime |
|---|---|
| The contract: the input set, the ordered draw list, the rounding points | per release of game data |
| Conformance vectors | per data hash and patch hash; regenerated when either changes |

- **Reads**: every combat and loot rule from [Combat](../02-combat/README.md), [Rules](../03-rules/README.md) and
  [Items](../06-items/README.md).
- **Produces**: the pass / fail verdict for a port, and the data hash that a game account pins.
- **Order**: data release → reference vectors → port replays → only then may the data hash be accepted on chain.

## Data and knobs

| Field | Purpose |
|---|---|
| data hash | hash of the static data sets in force (the headless provenance line already prints one) |
| patch hash | hash of the balance patch chain |
| seed | the run seed ([randomness.md](randomness.md)) |

A balance patch changes outcomes, so it changes the data hash. A run is always replayed against the hash it started
with.

## Connections

- Reads: [turn-and-swing.md](../02-combat/turn-and-swing.md), [events-and-resolution.md](../03-rules/events-and-resolution.md),
  [item-generation.md](../06-items/item-generation.md), [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Read by: [randomness.md](randomness.md), [numbers-and-rounding.md](numbers-and-rounding.md),
  [state-and-accounts.md](state-and-accounts.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md).
