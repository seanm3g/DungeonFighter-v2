[Codex](../README.md) › On-chain

# On-chain

This section is the port contract for an on-chain build of the game on Solana with MagicBlock Ephemeral Rollups. In
that build items, heroes, randomness and combat are all on chain. The other sections say what the game does. This
section says what an on-chain engine must keep **exactly** so that a fight replays the same everywhere: who supplies
the randomness, how numbers are rounded, what state exists and how long it lives, and which player inputs exist. It
describes the game as it behaves on 2026-12-08, and it names the places where the current build is not yet
deterministic enough to be a reference.

The mechanics themselves stay in their own sections and are normative for the port:
- turn order and the swing: [turn and swing](../02-combat/turn-and-swing.md)
- the d20 ladder: [dice and rolls](../02-combat/dice-and-rolls.md)
- damage and defense: [damage and defense](../02-combat/damage-and-defense.md)
- statuses: [statuses and stores](../02-combat/statuses-and-stores.md)
- rule semantics: [events and resolution](../03-rules/events-and-resolution.md)
- item rolls: [item generation](../06-items/item-generation.md)

```mermaid
flowchart LR
    VRF["Randomness<br/>(VRF seed)"] --> RNG["Seeded streams"]
    CFG[("Game data and<br/>balance patch")] --> ENG["Combat and loot engine<br/>(deterministic)"]
    HERO[("Hero record")] --> ENG
    ITEMS[("Item records")] --> ENG
    RNG --> ENG
    IN["Player inputs<br/>(between fights only)"] --> HERO
    ENG -->|"swing results"| RUN[("Run state")]
    RUN -->|"commit at room / run end"| HERO
    ENG -->|"loot"| ITEMS
    ENG -->|"same seed, same data"| REF["Reference build<br/>(conformance vectors)"]
```

| Page | Covers |
|---|---|
| [determinism-contract.md](determinism-contract.md) | the run as a pure function, what must match bit for bit, where today's build breaks determinism, conformance vectors |
| [randomness.md](randomness.md) | where randomness comes from today, the run seed per dungeon and its streams, every gameplay draw and its order, item sub-streams, cosmetic draws, the VRF seed plan |
| [integer-math.md](integer-math.md) | **the engine's integer model since 2026-12-08**: basis points, ticks, the damage buckets, reductions, Defense, swing time, turn order, HP and amount shapes, integer fight state, exported tables, worked example |
| [numbers-and-rounding.md](numbers-and-rounding.md) | the float model the integer math replaced (2026-12-08): number types, the old rounding modes, non-integer math, the old clock |
| [rule-audit.md](rule-audit.md) | whether the rule system is contract-shaped: overlays, not mutation; bounded chains; small state; the rule-identity fix (the `RULEAUDIT` headless mode) |
| [state-and-accounts.md](state-and-accounts.md) | hero, item, run and fight state with lifetimes, the player's inputs, static data size, an account and transaction layout |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-12-07 | The on-chain build is developed by a collaborator outside this repository. This section is the hand-off spec. |
| 2026-12-07 | Target: Solana programs with accounts delegated to MagicBlock Ephemeral Rollups for fights; state commits back to Solana at room or run boundaries. |
| (standing) | Nothing inside a fight takes input ([dungeon run](../01-game-flow/dungeon-run.md)). Because of this, a fight is a pure function of build, enemy, room, data and seed. |
| 2026-12-08 | The engine itself moves to integer math ([integer-math.md](integer-math.md)): basis points, ticks (1 s = 100), floor everywhere, bonuses add inside buckets and buckets multiply, each reduction is its own floored step. Damage, Defense, swing time and the turn clock are converted; the rest is listed there. |
| 2026-12-08 | Second pass: every heal, DoT, rule amount, HP curve and item roll is integer; one portable generator (counter SplitMix64) with fight / dungeon sub-streams and a separate cosmetic stream; the `ONCHAINTABLES` headless mode exports the curve tables. |
| 2026-12-08 | Third pass: a run seed per dungeon run, fixed at the dungeon choice (the VRF output can be passed in), with `dungeon` and `run` streams; fight state stored as integers (basis points, ticks) ([state-and-accounts.md](state-and-accounts.md)). |
| (open) | Whether combat runs on chain swing by swing, or runs off chain and is replayed or verified on chain. The contract on these pages holds either way. |

## Data sets owned

None. The on-chain build stores the existing data sets as configuration accounts. See
[state-and-accounts.md](state-and-accounts.md#data-and-knobs).
