[Codex](../README.md) › [Combat](README.md) › Combat log and narrative

# Combat log and narrative

Every swing produces three records: a log beat (who swung, the roll, what it became, Defense, effects, damage), a
mechanical log block that stays in the scrollback, and a battle event for the fight's narrative and statistics. The
same swing also goes out on an event feed that drives sound, the simulation fight recorder and the headless (MCP) log.
This page says what each record carries and in what order; how the board draws it is on
[combat-display.md](../08-ui/combat-display.md).

**Zoom out:** [Combat](README.md) · **Related:** [turn-and-swing.md](turn-and-swing.md), [damage-and-defense.md](damage-and-defense.md), [combat-display.md](../08-ui/combat-display.md), [color-and-text.md](../08-ui/color-and-text.md), [mcp-server.md](../10-tools/mcp-server.md)

## Design intent

- The default log is mechanical: action blocks, no flavor prose. Prose is a mode the player turns on (F7).
- Every number shown (roll, thresholds, damage factors, Defense) comes from the same swing result as the HP change.
- A swing reads in a fixed order, so a player learns where to look: who, the die, what it became, the card, the
  defense, the effects, the damage.
- Simulations and muted fights build no text at all.

## How it works

**The log beat** (one per swing, in this order):

| # | Beat | Carries |
|---|---|---|
| 1 | Attacker | the acting side's name |
| 2 | Roll | the die and how it was built: natural face, the second die and which was kept (advantage / disadvantage), room shift, roll bonus, attack total; the ladder it was read against (crit miss, hit, combo, crit thresholds) |
| 3 | Outcome | the band: crit miss, miss, chain ends, hit, combo, crit; on a combo, the strip slot flashes |
| 4 | Action | the card's name for a strip card; blank for a plain hit; "miss" for a missed plain swing |
| 5 | Defense | on a landed attack against an actor: the defender's damage reduction % (or "pierce") |
| 6 | Damage (or Heal) | the damage formula's pieces in order (base → × card → × AMP → × attributes → × roll band → − Defense → final) and the HP bar moving |

Between Defense and Damage, each status line of the swing adds a **target + effect** pair ("Goblin / weakened").
Effects land before the damage number. A room's quiet roll is a short beat: hazard, "quiet", roll, outcome.

**The mechanical block** (kept in the scrollback): an action line ("X hits Y with CARD for N"), a roll line (the
numbers from beat 2 and the reduction %), the room-shift line, the swing's status lines (only when it hit), queued
grant lines (speed, damage, extra hits, AMP for the next swing), any replay's own block below "prepares a replay", and
pack "body fell" lines. DoT ticks, stun skips, room actions, gear regen and "free combo action" notices are their own
short system blocks. A "whose turn" callout plays whenever the turn passes to the other side, and a pause follows
each action (delays from TextDelayConfig).

**Narrative mode (F7)**: the log beats play as short prose lines instead of timed columns; each beat's column on the
board reveals when its line plays, with extra prose beats for crit, crit miss, stance and tempo. The prose is built
for every swing whether or not the mode is on, so a block can be swapped between prose and mechanics afterwards. F7
is a session toggle, not saved. A zero-delay toggle (F10, developer build only) and an instant-log setting skip the
timed beats.

**The fight narrative**: each swing and room action adds a battle event (actor, target, card, damage, heal, roll,
natural roll, combo step, AMP, crit, HP before and after). Each event is analysed once for narrative moments (first
blood, close calls, taunts, big hits), drawing lines from FlavorText (`CombatNarratives`); the analysis happens every
swing, and the overview log does not print those lines. At fight end, with narrative events enabled (default on), a
summary block shows each side's total damage. The narrative stays readable after the fight for metrics, the fun-moment
tracker, the scene feed (combat-scene records written per fight) and the victory verse prepared when the final room's
enemy falls.

**The event feed** carries, per swing: action executed (card, total, natural roll, combo, crit), hit or miss (crit
miss, chain break), enemy died, health milestone crossed, combo ended (step reached), low health (an actor crossing
20% HP), status applied. Its listeners are sound cues, the simulation fight recorder and the headless log. The rule
engine does not listen to the feed: the swing calls it directly
([events-and-resolution.md](../03-rules/events-and-resolution.md)).

**Headless log (MCP)**: folds each swing into one line: actor, card, roll, combo / crit, outcome, both HP bars after
it; plus status, kill and room-clear lines. It is returned with each input as new events
([mcp-server.md](../10-tools/mcp-server.md)).

## System flow

| Owns | Lifetime |
|---|---|
| The swing's log beat and mechanical block | per swing |
| The fight narrative (battle events, narrative lines, damage totals, fun moments) | per fight; kept until the next fight starts |
| Narrative mode, zero delay, instant log | per session |

- **Reads**: the swing result ([turn-and-swing.md](turn-and-swing.md)): card, three roll numbers, resolved thresholds,
  flags, damage trace ([damage-and-defense.md](damage-and-defense.md)), status lines, replays; HP of both sides.
- **Produces**: log text, beats for the board, prose, battle events, the end-of-fight summary, feed events.
- **Order per swing**: the swing resolves fully → block and beats are built → beats play (or prose plays) → the block
  is written → the action delay → the next turn.

```mermaid
flowchart LR
    SR["Swing result"] --> BEAT["Log beat<br/>(6 beats + effects)"]
    SR --> BLK["Mechanical block"]
    SR --> PROSE["Prose (narrative mode)"]
    SR --> BE["Battle event"]
    SR --> FEED["Event feed"]
    BEAT --> BOARD["Board"]
    PROSE --> BOARD
    BLK --> BOARD
    BE --> NAR["Fight narrative"]
    NAR --> SUM["End-of-fight summary"]
    FEED --> SND["Sound"]
    FEED --> REC["Sim recorder"]
    FEED --> MCP["Headless log"]
```

## Data and knobs

| Data / setting | Effect |
|---|---|
| FlavorText (`CombatNarratives`) | narrative lines by moment |
| TextDelayConfig | action, message and beat delays |
| Narrative events setting (default on) | end-of-fight damage summary |
| F7 / F10 / instant log | prose mode, no delays, no timed beats |

## Connections

- Reads: [turn-and-swing.md](turn-and-swing.md), [damage-and-defense.md](damage-and-defense.md),
  [dice-and-rolls.md](dice-and-rolls.md), [statuses-and-stores.md](statuses-and-stores.md).
- Read by: [combat-display.md](../08-ui/combat-display.md), [color-and-text.md](../08-ui/color-and-text.md),
  [mcp-server.md](../10-tools/mcp-server.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md).
