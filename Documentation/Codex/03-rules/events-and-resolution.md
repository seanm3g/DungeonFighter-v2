[Codex](../README.md) › [Rules](README.md) › Events and resolution

# Events and resolution

Rules fire on events. The swing pipeline, stores, HP changes, hits, damage-over-time ticks and the dungeon loop all raise
events; the rule engine decides which lines hear each one, in what order, and how effects that raise further events chain.
This page is the engine as a spec: from a parsed line in a rule book to its effect and the events it sets off, and the
rules that keep chains finite and deterministic.

**Zoom out:** [Rules](README.md) · **Related:** [rule-vocabulary.md](rule-vocabulary.md), [owners-and-rule-book.md](owners-and-rule-book.md), [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md), [../02-combat/combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md)

## Design intent

- **One event vocabulary.** Every spelling resolves to one canonical event, so items, cards, sets and enemies agree on
  what an event is.
- **Gains first, then owner order, then written order** (2026-11-18). A line that adds Bleed resolves before a line that
  cashes Bleed on the same event.
- **Events raised while another resolves wait their turn.** They queue first-in, first-out behind the current event, in
  the same chain.
- **A chain stops when a line would fire a second time in it** (2026-11-28, user call). Long chains of different lines
  (kill → charge → amplify → status → card play) resolve fully; loops (bleed → burn → bleed) run each line once. The
  combat log shows "Chain stops: X already fired in this chain". 32 generations deep is a backstop.
- **Per swing by default, per hit on request.** Combat events fire once per swing; ONEACHHIT / ONEACHHITTAKEN fire per
  damaging hit, each hit its own chain.
- **Nothing is raised that nobody hears.** State, hit and tick events are raised only when some owner has a line on them,
  so fights without such lines run exactly as before.
- **Kept on purpose:** ONCRITICAL fires once per swing; replays queue at most 3 and a replay cannot queue another;
  COUNTAS is one hop over combat events.

## How it works

### The flow of one line

```mermaid
flowchart TD
    DATA["Rule text in data"] --> PARSE["Parse"]
    PARSE --> BOOK["Rule book<br/>owner order, ONMATERIAL bound,<br/>mutes and rewrites applied"]
    EV["Event raised<br/>combat, hub, state, hit, tick, flow"] --> RAISE{"Something<br/>resolving?"}
    RAISE -->|"no"| ROOT["Resolve now<br/>new chain, generation 0"]
    RAISE -->|"yes"| Q["Queue behind it<br/>generation + 1"]
    ROOT --> MATCH["Match lines on this event<br/>(+ COUNTAS aliases)"]
    BOOK --> MATCH
    MATCH --> ORD["Order: drop lines already fired<br/>in this chain; gains first;<br/>granting item; owner; written"]
    ORD --> COND{"Conditions hold?"}
    COND -->|"no"| SKIP["Skip"]
    COND -->|"yes"| GATE{"Gates pass?<br/>EVERY, ONCE, COOLDOWN,<br/>LIMIT, CHANCE"}
    GATE -->|"no"| SKIP
    GATE -->|"yes, AFTER n"| DELAY["Hold n turns,<br/>land as own chain"]
    GATE -->|"yes"| PER["Amount: PER, crit,<br/>AMPLIFY"]
    PER --> VERB["Verb takes effect"]
    VERB --> THEN["THEN follow-up<br/>if it took effect"]
    VERB --> REC["Record fire<br/>mark fired in chain"]
    VERB -->|"store, status, HP change"| EV
    Q --> DRAIN["Drain when the root<br/>event finishes"]
    DRAIN --> MATCH
```

### Event sources

| Family | Raised by | Events |
|---|---|---|
| Combat | the swing pipeline, once per swing; also turn start and room clear | ONCONNECT, ONATTACK, ONFIRSTHIT, ONKILL, ONHEALTHTHRESHOLD, ONCRITICAL, ONMISS, ONCRITICALMISS, ONAFTERMISS, ONEVEN, ONODD, ONNATURALROLL, ONROLLVALUE, ONFOCUS, ONTAKEHIT, ONCOMBO, ONCOMBOEND, ONCONSECUTIVEATTACK, ONTURN, ONSLOW, ONROOMSCLEARED |
| Hub | store changes, costs, fight start, the other side acting | ONSTATUSAPPLY, ONSUFFER, ONGAIN, ONCASH, ONSTOREFULL, ONSELFCOST, ONENEMYACT, ONFIGHTSTART |
| State | HP changes, misses, store checks after each action and tick | ONHPBELOW, ONHEAL, ONDODGE, ONLOSE, ONWEAROFF, ONLETHAL, ONDEATH |
| Per hit | each damaging hit | ONEACHHIT, ONEACHHITTAKEN |
| Tick | each damage-over-time tick | ONTICK, ONTICKTAKEN |
| Flow | the dungeon loop and level-ups | ONROOMENTER, ONFIGHTEND, ONDUNGEONSTART, ONDUNGEONCLEAR, ONLEVELUP |

Hub events reach the hero's book and the card being swung when they were raised; an enemy's hub events reach its written
lines and the card it is swinging. The full event list is on [rule-vocabulary.md](rule-vocabulary.md#how-it-works).

### One swing, in order

| Step | What resolves |
|---|---|
| 1. Pre-damage | the card's SWING lines and any item / skill SWING lines on this hit's events change this swing's DAMAGE / SPEED / AMP |
| 2. Hits | each hit: a `ward` charge on the defender blocks it; a damaging hit raises ONEACHHIT / ONEACHHITTAKEN as an isolated chain; the attacker's and defender's hit tallies count |
| 3. Crit scope | from here, inside a crit, rule amounts are multiplied by the crit amplifier (heals and reflects that read off the hit excepted) |
| 4. Statuses landed | the statuses the hit landed (compared before and after) pass the defender's guards (CONVERT, IMMUNE, `resist`), then are published once as ONSTATUSAPPLY / ONSUFFER |
| 5. Enemy lines | the enemy's written lines hear its own swing or the hit it took, then an enemy's on-hit affix lines roll their chance |
| 6. Card rules | the card's own non-SWING lines for this event, as their own chain |
| 7. Hit streak | updates (a miss resets it unless EXEMPT STREAK holds) |
| 8. Verb cash and cost | a card CASH / DETONATE spends after a connecting hit; a card `cost` pays (hit or miss) |
| 9. Hero book | one chain per combat event: tallies counted, matching lines resolved in order |
| 10. Log | "Chain stops" lines for the event |

Enemies take steps 6 and 9 through their own book. After each action both sides are checked for stores that ran out
(ONLOSE, ONWEAROFF).

### Ordering within one event

| Key | Rule |
|---|---|
| Phase | gains (ADD, APPLY, and coded lines marked as gains) before everything else |
| Granting item | the worn piece whose card is being swung first (combat events) |
| Owner order | items, sets, skills, room, dungeon ([owners-and-rule-book.md](owners-and-rule-book.md)) |
| Written order | the line's position on its owner |

### Chains

- A **chain** is the root event plus every event raised while it resolves. Generation 0 is the root; each raised event is
  one deeper.
- Raised events queue first-in, first-out and resolve after every line on the current event; the queue drains before the
  swing moves on.
- A line (its rule identity, below) that already fired in the chain is skipped and reported. 32 generations is the
  backstop; events past it are dropped and reported.
- The card's own rules and the hero's book resolve as separate chains for the same combat event.
- Isolated events (each hit, each tick, ONLETHAL) resolve at once as their own chain, even inside another, and the outer
  chain resumes after.
- The last 64 fires are kept with owner, event and generation for the combat log and sims.

### Rule identity

Since 2026-12-08 a rule instance is its **owner key** plus its **line index** on that owner, and every per-rule record
keys on that pair: fire-once per chain, the gate counters (EVERY, ONCE, ONCE PER turn / swing / dungeon, COOLDOWN,
LIMIT), and the line a SHUFFLE deals to. A THEN line is its parent's identity plus `>then`. Owner names and line text
are never part of the key. The same line on two pieces, or twice on one, counts on its own; a rewritten line keeps its
identity.

| Owner | Owner key |
|---|---|
| Worn item | `ITEM:slot` (0 Weapon … 4 Feet) |
| Skill node | `NODE:id` |
| Card | `CARD:name`: a card is its definition, so two copies on the strip share state |
| Enemy affix / prefix, room, dungeon | kind and the owner's order on its holder (`Enemy:100000`, `Room:200000`, ...) |

Coded skill rules take line indexes 100, 101, ... after the node's written lines. CHARGE and AMPLIFY SELF key on the
owner key.

### Special cases

| Case | Behaviour |
|---|---|
| Miss | a miss resolves as the plain swing, never the strip card; the card that was up hears ONMISS / ONCRITICALMISS |
| Chain end | every strip card played in the chain hears ONCOMBOEND, not only the one that ended it |
| Card ONCOMBO | fires on its landed action roll only, once per swing |
| Card ONFOCUS / ONSLOW | also fire when the card's own lines gained Focus / slowed the foe on this hit |
| Rule-applied status | a line's own APPLY outside a hit raises ONSTATUSAPPLY itself (so status chains link); guards apply first |
| Replays | RETRIGGER and PLAY wait for your next hit and queue in order, at most 3; extras are dropped with a log line; a replayed swing cannot queue another |
| Crits | ONCRITICAL fires once per swing; rule amounts inside the crit are amplified |
| AFTER n | conditions and gates are read when the line fires; the effect lands at the start of the holder's nth turn later as its own chain; a THEN rides along; a new fight drops it |
| FOR turns n | GRANT, MUTE and IMMUNE from an event are taken back at the start of the holder's nth turn |
| Cheat death | ONLETHAL holds the actor at 1 HP while its lines resolve; if any fires the actor stays up (plus what was healed), else HP returns to 0; packs are left out; ONDEATH lines resolve after and never save |
| Rewrites | REWRITE / SHUFFLE change copies of the target owner's lines from the next read; gate counters carry because a rewritten line keeps its rule identity |
| Gate counters | per hero, keyed by rule identity (owner key + line index, below); reset each fight (ONCE PER DUNGEON per dungeon) |
| COUNTAS | an event also matches lines on its alias when the alias line's conditions hold; one hop |
| CASH timing | card: pays into this hit; item / skill: spends now, its damage lands on your next hit |

## System flow

| State | Lifetime |
|---|---|
| The chain being resolved: depth, generation, queue, lines fired | per root event |
| Fire trace (last 64) and chain-stop count | session |
| Gate counters (EVERY, ONCE, COOLDOWN, LIMIT) | per fight; ONCE PER DUNGEON per dungeon |
| Delayed effects, turn-span take-backs | per fight |
| Tallies (HITS, CRITS, MISSES, HITSTAKEN, DEALTSUM, TAKENSUM, COUNT:event) | per fight; KILLS per dungeon |
| Swing history (previous card, swing number) | per fight |
| Current target per hero | per fight |

Reads: rule books, stores, HP, rolls, the strip, room and dungeon context. Writes: stores and statuses, HP, damage, timed
grants, the strip and replay queue, temporary ranks / amplifies / charges, mutes, rewrites, the next room, the combat log.
Raises: every hub and state event its verbs cause.

```mermaid
flowchart LR
    SWING["Swing pipeline"] -->|"combat events"| ENG["Rule engine"]
    STORES["Stores and statuses"] -->|"hub events"| ENG
    HP["HP"] -->|"state events"| ENG
    TICKS["DoT ticks"] -->|"tick events"| ENG
    DUN["Dungeon loop"] -->|"flow events"| ENG
    BOOK["Rule books"] --> ENG
    ENG -->|"verbs"| STORES
    ENG -->|"heal, pay, damage"| HP
    ENG -->|"grants, replays, strip ops"| SWING
    ENG -->|"next room, skip"| DUN
    ENG -->|"mutes, rewrites, ranks"| BOOK
    ENG -->|"fires, chain stops"| LOG["Combat log"]
```

## Data and knobs

Events are part of the engine, not data. Fixed values: chain backstop 32 generations, trace 64 fires, replay queue 3,
default ONHPBELOW line 50%, default ONBEAT period 4. Material events come from MaterialBuilds `synthesis`. Crit
amplification of rule amounts follows the crit damage rules on [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).
Since 2026-12-08 every `CHANCE` gate and every fractional unit is one integer draw in basis points from the fight's
random stream, and amounts run in basis points through PER, crit and AMPLIFY ([rule-anatomy.md](rule-anatomy.md#how-it-works)).

## Connections

- The swing pipeline that raises combat events: [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md),
  [../02-combat/combo-strip.md](../02-combat/combo-strip.md), [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md).
- Stores whose changes raise hub events: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Combat log lines: [../02-combat/combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Flow events: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md),
  [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Card dispatch and verbs: [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).
