[Codex](../README.md) › [On-chain](README.md) › Randomness

# Randomness

Every chance in the game comes from one run seed per dungeon run, expanded into named streams, plus one split-off
stream per item roll stage. This page covers:
- where randomness comes from today,
- every gameplay draw and the order it happens in,
- which draws are cosmetic,
- how an on-chain build should seed the same streams from a verifiable random function (VRF).

**Zoom out:** [On-chain](README.md) · **Related:** [determinism-contract.md](determinism-contract.md), [dice-and-rolls.md](../02-combat/dice-and-rolls.md), [item-generation.md](../06-items/item-generation.md), [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **One seed per run, not one VRF call per die.** A run makes hundreds of draws. Asking a VRF for each one costs
  latency and fees and adds nothing: a single verifiable seed, expanded deterministically, is just as fair and anyone
  can replay it.
- **Stages are isolated.** A draw added to one system must not shift another system's results. Item rolls already
  work this way (one stream per roll stage). The port extends this to every scope.
- **Cosmetic text gets its own stream.** Changing a flavor line must never change a fight.
- **The seed is fixed before the player can react.** The seed for a run is requested when the dungeon is chosen and
  revealed only after the choice is final, so a player cannot reroll by abandoning.

## How it works

### Today

- **One generator, `DfRng`** (2026-12-08): counter-based SplitMix64. Draw n of a stream
  with seed s is `mix(s + n × 0x9E3779B97F4A7C15)`, wrapping u64; mix is the SplitMix64 finalizer
  (`z ^= z >> 30; z *= 0xBF58476D1CE4E5B9; z ^= z >> 27; z *= 0x94D049BB133111EB; z ^= z >> 31`). Every
  gameplay draw, seeded or not, uses it; interactive play seeds it from entropy.
- **Mappings** (`DfRng`, `RandomExtensions`):
  - integer in [0, n): rejection sampling, accept x ≤ u64::MAX − ((u64::MAX % n) + 1) % n, return x % n;
  - chance p: one integer in [0, 10,000) below p in bp;
  - percent roll: one integer in [0, 10,000), ÷ 100;
  - weighted pick: weights to bp, one integer in [0, total), walk the list in order;
  - value roll: a uniform integer between the bounds (inclusive), or between the bounds × 100 for two-decimal values;
  - shuffle: Fisher-Yates from the last index down, j = integer in [0, i + 1).
- **Run seed** (2026-12-08). Choosing a dungeon fixes its run seed, a u64, at the start of the run: on chain the
  seed is the VRF output passed in; in the game today it is one draw of the current stream (fresh entropy in play, the
  sim run's seeded scope in headless runs). The named stream `scope` of the run seed is seeded with
  `mix(runSeed XOR FNV-1a-64(scope))`:
  - `dungeon`: the dungeon build (rooms, room affixes, enemies, map);
  - `run`: everything from run start to run end, in order: rooms, exploration and scouting rolls, fights, loot.
  A dungeon built outside a run (no run seed yet) takes a `dungeon` sub-stream of the current stream instead; a dungeon
  with a fixed generation seed uses that seed.
- **Sub-streams.** Opening a scope takes one draw d from the current stream and seeds the scope with
  `mix(d XOR FNV-1a-64(scope))`. Every fight is a `fight` scope of the `run` stream, so however many draws a fight
  makes, the run stream moves by one.
- **Cosmetic stream.** Flavor text, names, exploration and surprise messages, discovery text, verse attribution and
  victory epithets draw from a separate entropy stream that never touches gameplay. The epithet hash is FNV-1a 64.
- Seeded headless runs install a seeded scope for the whole hero run; each dungeon's run seed is one draw from it.
- Batch seeds derive one seed per run: `seed × 1,000,003 + menuSlot × 10,007 + runIndex`
  ([simulation and bots](../10-tools/simulation-and-bots.md)).
- **Item roll seed.** Each item roll takes one 31-bit draw from the `run` stream as its item seed. Each roll stage then
  gets its own generator, seeded with:
  - FNV-1a 32-bit over the stage name, then XOR the item seed, then × 16777619,
  - then h XOR (h >> 15), masked to 31 bits.
- **Roll stages**: ilvl, base, tier, material, forced, rarity, rarity-up, implicit, bare, explode, lines, suffixes,
  pools.
- The stage generators are `DfRng` too (until 2026-12-08 they were the host runtime's subtractive generator).

### Gameplay draws, in order

**A hero swing** ([dice and rolls](../02-combat/dice-and-rolls.md)):

| # | Draw | Range |
|---|---|---|
| 1 | Selection d20 (skipped when a face is forced by `NEXTROLL` or replace-roll; a forced retrigger rolls fresh) | 1–20 |
| 2 | Random strip routing, when a card routes to a random enabled slot | 1–n |
| 3 | Unique-action chance, then which unique action | 1–100, 1–n |
| 4 | Second d20 for advantage or disadvantage (including the surprise opener) | 1–20 |
| 5 | A card's extra dice: N × d20 for multiple dice; up to 10 chained d20 for exploding dice; one chance draw then one d20 for a reroll | 1–20 |
| 6 | Confusion: re-pick the target | 1–n |
| 7 | On hit: freeze and stun chances from modifications, then one chance draw per enemy on-hit affix | 1–100, [0, 10,000) |
| 8 | Rule engine, in resolution order: `CHANCE` gates, fractional-amount rounding, `random` targets, `SHUFFLE`, conversion power chance, alias chance | [0, 10,000), 1–n |

Hit, combo, crit and crit miss come from comparing faces to thresholds. There is no separate crit draw.

**An enemy swing**: the selection d20, then a weighted pick over its action pool when no strip card applies. The pick
draws one value in [0, total weight) and walks the pool in list order. Steps 4–8 above follow as for a hero.

**A hostile room**:
- the room's trigger face, one d20 when the room is built;
- each room turn, one d20 against its act threshold;
- each hazard, a 2d2 − 2 duration per target.

**Between rooms**: the hidden scouting d20 before the continue / leave prompt, and the exploration d20s (explore,
surprise, hazard damage d5) ([dungeon run](../01-game-flow/dungeon-run.md)).

**Building a dungeon** ([dungeons, regions, rooms](../07-world/dungeons-regions-rooms.md)):
1. room count;
2. per room, in this order:
   - hostile chance,
   - room level,
   - wander check,
   - room pick,
   - room affix (one chance draw, then a weighted pick; the pick is drawn even when the feature is off, so the stream
     stays aligned);
3. map layout and path steps.

**Spawning an enemy** ([enemies](../07-world/enemies.md)), per enemy:
1. level variance,
2. wander chance,
3. template pick,
4. prefix chance and prefix pick,
5. enemy weapon.

**Loot** ([item generation](../06-items/item-generation.md)):
- the 5% charm drop is drawn on the `run` stream;
- every other step uses the item seed and its stage streams.

**Progression**: XP and level-ups draw nothing.

### Cosmetic draws

These are display only. Since 2026-12-08 every one of them draws from the cosmetic stream (`RandomUtility.Cosmetic`),
never the gameplay stream ([determinism contract](determinism-contract.md#how-it-works)).

| Draw | Stream |
|---|---|
| Exploration message picks | cosmetic (the exploration d20s stay on the gameplay stream) |
| Fallback room name and description | cosmetic (the fallback room type stays on the gameplay stream) |
| Environment discovery text, default names and other flavor text | cosmetic |
| Verse attribution, surprise messages | cosmetic |
| Victory epithet | cosmetic, offset by a stable FNV-1a 64 hash of the hero name |
| Narrative lines, health-tracker lines, room backdrop art, title screens | own unseeded generators (display only) |

### The on-chain seed plan

```mermaid
sequenceDiagram
    participant P as Player
    participant G as Game program
    participant V as VRF
    participant R as Rollup (fight)
    P->>G: choose dungeon (build locked)
    G->>V: request randomness
    V-->>G: run seed (verifiable)
    G->>R: delegate run account with run seed
    loop each swing
        R->>R: draw(run seed, scope, counter)
    end
    R-->>G: commit room / run result
```

- **Run seed**: one VRF output, requested when the dungeon is chosen. The hero's build is locked from that request
  until the run ends. The game already takes the run seed at that point (2026-12-08): passing the VRF output to the
  run start reproduces the run's `dungeon` and `run` streams exactly.
- **Draw function**: a counter-based hash, `draw(run seed, scope, index)`, where scope is a fixed label:
  `dungeon`, `room:n`, `spawn:n:k`, `fight:n:k`, `scout:n`, `loot`, `item:<stage>`, `cosmetic`. Each scope keeps its
  own counter. A counter-based hash needs no stored generator state. Today the game splits the run seed into
  `dungeon` and `run` streams, with one `fight` sub-stream per fight; the finer scopes above (per room, per spawn,
  per scout) are the remaining step, so a draw added to one scope cannot shift another.
- **Ranges**:
  - an integer in [1, n] comes from rejection sampling on the 64-bit output, never from a modulo bias or a float;
  - a chance check compares against a basis-point threshold (0–10,000);
  - a weighted pick draws in [0, total weight) over integer weights in list order.
- **Item rolls** keep their stage design: the item seed is one `loot` draw, and each stage is the scope
  `item:<stage>`.
- **Who can replay**: anyone with the run seed, the data hash and the hero and item records can recompute every draw.

## System flow

| Owns | Lifetime |
|---|---|
| Run seed | per dungeon run, fixed at the dungeon choice (on chain stored on the run record, kept for replay; not saved today) |
| Per-scope draw counters | per scope; the fight counters live with the fight |
| Item seed | per item roll (stored on the item) |

- **Reads**: the VRF result; scope labels from the systems that draw.
- **Produces**: every die face, chance result and weighted pick in the run.
- **Order**: VRF request → dungeon build → per room: spawn → fight → scout → loot at clear.

## Data and knobs

| Knob / field | Purpose |
|---|---|
| run seed | 32 bytes from the VRF, read by the game as a u64; the only source of gameplay randomness |
| item seed | stored on each item, so its roll can be re-checked |
| stage names | the fixed item stage list above; renaming a stage changes every roll |
| chance values in data | converted to basis points when data is published on chain |

## Connections

- Reads: [dice-and-rolls.md](../02-combat/dice-and-rolls.md), [item-generation.md](../06-items/item-generation.md),
  [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md), [enemies.md](../07-world/enemies.md),
  [rule-vocabulary.md](../03-rules/rule-vocabulary.md).
- Read by: [determinism-contract.md](determinism-contract.md), [state-and-accounts.md](state-and-accounts.md).
