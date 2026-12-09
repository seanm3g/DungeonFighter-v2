[Codex](../README.md) › [On-chain](README.md) › State and accounts

# State and accounts

What the game remembers, how long each piece lives, and what the player can change. Those three facts decide the
on-chain account layout. Heroes and items are long-lived records. A run and its fights are short-lived state that
belongs on an Ephemeral Rollup. Game data is a read-only configuration that every outcome depends on.

**Zoom out:** [On-chain](README.md) · **Related:** [determinism-contract.md](determinism-contract.md), [randomness.md](randomness.md), [progression-and-saves.md](../01-game-flow/progression-and-saves.md), [equipment-and-inventory.md](../06-items/equipment-and-inventory.md), [dungeon-run.md](../01-game-flow/dungeon-run.md)

## Design intent

- **Store identity, derive the rest.** Today a save holds whole item objects (a save can run from a few KB to
  hundreds of KB) and copies catalog values into each item. On chain an item stores only what was rolled; everything
  else comes from the catalog at the pinned data hash.
- **Inputs only between fights.** Every player instruction happens at the hub or at the continue / leave prompt.
  Fights take none.
- **The build is locked during a run.** Gear, strip and skills cannot change from the dungeon choice until the run
  ends, so the run seed cannot be gamed ([randomness](randomness.md#design-intent)).
- **Death is permanent.** A lost fight writes the tombstone at once, as today
  ([progression and saves](../01-game-flow/progression-and-saves.md)).

## How it works

### Hero record

| Stored | Derived on load (never stored on chain) |
|---|---|
| name, level, XP, current HP, base max HP | effective max HP |
| STR, AGI, TEC, INT; class points (Barbarian, Warrior, Rogue, Wizard) | the action pool: rebuilt from gear, class points and weapon type, with set actions synced |
| learned skill ranks {node: rank} | skill tree roots (granted automatically) |
| strip: ordered card names | combo step (always 0 at load) |
| equipped items: head, body, legs, feet, weapon, charm; bag items | unlocks, when not stored |
| dead flag (tombstone), current region, dungeon difficulty anchor, unlocks | |
| session statistics (about 40 counters) | history only, never a gameplay input; optional on chain |

Today a few combat leftovers are also saved (combo bonus, temporary combo bonus and turns, damage reduction). The
on-chain record drops them: none survives a run end.

Today, loading a save repairs it against the current catalog:
- old items are migrated, and Commons are made plain;
- skill nodes that no longer exist are dropped, and ranks are clamped to max rank;
- an off-slot charm moves to the bag;
- unlocks are inferred.

On chain this becomes an explicit **migration instruction** run when the data hash changes. It is not a side effect
of loading.

### Item record

| Identity (stored) | From the catalog (derived) |
|---|---|
| base name, slot / type, weapon type, tier, item level, rarity, drop rarity, material | base attributes, base hit / combo / crit, extra action slots, attack speed, base damage, tags, attribute requirements |
| item seed ([randomness](randomness.md#how-it-works)) | the base modifier rule (fixed per base; only its values roll) |
| each mod line: family, tier, affix, rolled-up flag, rolled value | line text, min / max, keyword (from ItemMods) |
| rolled defense or damage, rolled weapon damage bonus | the composed item name |
| the gear action, action bonus names, roll-ups | |
| the player's "exclude from trade-up" flag | |

Because each item stores its seed, anyone can re-roll it and check it against the stored lines.

### Run state (one dungeon)

| State | Reset |
|---|---|
| dungeon, rooms, room index, total rooms, cleared count, pending skips | at run start |
| hero HP | carries room to room; full heal on clear, on leave and on a level-up |
| dungeon-scope rule state: once-per-dungeon, ranks, AMP, charges, tallies, mutes, rewrites, max-HP bonus | at run start |
| dungeon search buffs, material keyword banks | at run start |
| run seed (fixed when the dungeon is chosen; today held with the dungeon, not saved), scope counters | per run |

### Fight state (one fight)

| State | Reset |
|---|---|
| clock, each actor's next-action time, turn counter | fight start |
| combo step, standing block (stance), thresholds | fight start and end |
| statuses and stores on both actors | fight start; the hero's are wiped at fight end |
| fight-scope rule state: gates, ranks, AMP, charges, last roll; fight counters, each keyed by rule identity (owner slot + line index, [events and resolution](../03-rules/events-and-resolution.md#rule-identity)) | fight start |
| DoT tick stamps (ticks) | fight start |
| carried stores: capstone skill nodes snapshot some hero stores (harden, fortify, focus, Temp HP, streak) and target stores (expose, mark, poison, bleed, burn) at fight end and restore them at the next fight's start | per run |

Every value in the fight state is an integer (2026-12-08): the clock, next-action times and DoT stamps are ticks
(100 per second); stacks, intensities, HP and store amounts are whole numbers; fractional values (the Weaken
multiplier, poison % of max HP, the damage-reduction store, Expose's armor strip, confusion chance, standing block,
the slow multiplier, the gear multi-hit meter, the combo amplifier, the consumed per-swing DAMAGE / SPEED / AMP /
MULTIHIT mods and weapon damage and speed points, an enemy's affix HP and encounter damage multipliers) are basis
points (10,000 = 1.0). An account layout can store them as fixed-width integers as they are
([integer-math.md](integer-math.md#how-it-works)).

None of the fight state is saved today. On chain it lives only on the rollup.

### Player inputs

Each input below is one instruction. None can be sent while a run is open, except continue / leave.

| Input | Where |
|---|---|
| create hero, pick starting weapon (and the Training Ground path) | [state machine](../01-game-flow/state-machine.md) |
| equip, unequip, discard, auto-equip empty slots, trade-up (pick a rarity, confirm), exclude-from-trade-up toggle | [equipment and inventory](../06-items/equipment-and-inventory.md) |
| strip: add, remove, reorder | [combo strip](../02-combat/combo-strip.md) |
| learn a skill node | [skill trees](../05-heroes/skill-trees.md) |
| travel to a region, choose a dungeon (and difficulty anchor) | [dungeon run](../01-game-flow/dungeon-run.md) |
| continue or leave after a room | [dungeon run](../01-game-flow/dungeon-run.md) |

There is no selling. Room-search consumables apply automatically and are not a choice.

### Account layout

```mermaid
flowchart TB
    subgraph BASE["Solana base layer"]
        CFG[("Game config<br/>data hash · patch · curve tables")]
        HERO[("Hero account")]
        ITEM[("Item accounts / tokens")]
    end
    subgraph ER["Ephemeral Rollup"]
        RUN[("Run account<br/>seed · rooms · HP · dungeon state")]
        FIGHT[("Fight state<br/>clock · statuses · stores")]
    end
    HERO -->|"delegate at dungeon choice"| RUN
    CFG -.->|"read"| RUN
    ITEM -.->|"read (locked)"| RUN
    RUN --> FIGHT
    FIGHT -->|"swing by swing"| FIGHT
    RUN -->|"commit at clear / leave / death"| HERO
    RUN -->|"mint loot"| ITEM
```

| Account | Holds | Written by |
|---|---|---|
| Game config | the data sets in force, the balance patch, precomputed curve tables, data hash | an admin instruction (a balance patch is a config change) |
| Hero | the hero record above | hub instructions; the run's commit |
| Item | the item record above | the run's loot mint; trade-up; discard |
| Run | run state + run seed | the rollup while the run is open |

- **Run flow**:
  1. Choose a dungeon. This locks the build and requests the VRF seed.
  2. Delegate the hero and run accounts to the rollup.
  3. Fights run on the rollup.
  4. At clear, leave or death, the run commits and undelegates. XP, HP, loot and the tombstone are written back.
- **Swing granularity**: one swing (with its free combo swings) per rollup transaction fits a per-transaction compute
  budget better than a whole fight does. Because fights take no input, the alternative also works: run the fight in one
  pass off chain and post only the result plus the seed, so anyone can replay and dispute it. The determinism contract
  is the same for both.
- **Static data size**: the data sets that combat and loot read come to about 1.1 MB. On top of that sit the active
  balance patch (bal-v99b, about 134 KB) and the shipped card set (groundup-2026-11-29, about 281 KB, which overrides
  the base files of the same name). Text-only sets (flavor text, travel events) can stay off chain.

## System flow

| Owns | Lifetime |
|---|---|
| Hero and item records | until death (hero) or discard / trade-up (item) |
| Run and fight state | per run, on the rollup |
| Config | per data release |

- **Reads**: [progression and saves](../01-game-flow/progression-and-saves.md),
  [equipment and inventory](../06-items/equipment-and-inventory.md), [dungeon run](../01-game-flow/dungeon-run.md),
  [statuses and stores](../02-combat/statuses-and-stores.md), [owners and rule book](../03-rules/owners-and-rule-book.md).
- **Produces**: the account layout and instruction list the on-chain program implements.
- **Order**: hub inputs → dungeon choice (lock + seed) → delegate → rooms and fights → commit and undelegate → hub.

## Data and knobs

| Data set | On chain as |
|---|---|
| Actions (and the card set's Actions) | config |
| Weapons, Armor, ItemMods, Modifications, BaseModifiers, StatBonuses, RarityTable, TierDistribution, MaterialBuilds, Charms, Consumables, Conversions | config |
| Enemies, EnemyActions, EnemyPrefixes, EnemyAffixes, Regions, Dungeons, Rooms, RoomAffixes, EnvironmentalActions | config |
| SkillTrees, StatusAffinities | config |
| the active balance patch | config (folded with its bases into one resolved table) |
| FlavorText, TravelEvents text, color and UI sets | off chain (client only) |

## Connections

- Reads: [progression-and-saves.md](../01-game-flow/progression-and-saves.md), [dungeon-run.md](../01-game-flow/dungeon-run.md),
  [equipment-and-inventory.md](../06-items/equipment-and-inventory.md), [item-generation.md](../06-items/item-generation.md),
  [statuses-and-stores.md](../02-combat/statuses-and-stores.md), [gamedata-catalog.md](../09-data-and-config/gamedata-catalog.md).
- Read by: [determinism-contract.md](determinism-contract.md), [randomness.md](randomness.md).
