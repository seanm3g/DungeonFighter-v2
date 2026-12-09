[Codex](../README.md) › [Rules](README.md) › Rule anatomy

# Rule anatomy

A rule is one line of text: when something happens (or while something holds), check some conditions and gates, then do
one thing, optionally scaled, aimed and followed by a second thing. Every owner in the game writes in this one grammar, so
a designer learns it once and the engine reads it one way. This page is the shape of a line and what a parsed line
carries; every keyword is on [rule-vocabulary.md](rule-vocabulary.md).

**Zoom out:** [Rules](README.md) · **Related:** [rule-vocabulary.md](rule-vocabulary.md), [owners-and-rule-book.md](owners-and-rule-book.md), [events-and-resolution.md](events-and-resolution.md), [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **One language for every owner.** Cards, items, base modifiers, skill nodes, enemies, rooms and dungeons all write the
  same lines; what differs per owner is what it can hear and do.
- **Express new content with existing parts first.** A new effect is a new line; a new verb, key or event is a last
  resort and must then be decided for every owner (allowed, or a recorded reason why not).
- **One spelling per idea.** GRANT is the one timed-bonus verb (2026-11-28); NEXT and BUFF read as GRANT spans.
- **Every number is on the card.** Rule amounts are the values players read
  ([../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)).
- **Rules write store ids, cards write names.** `harden` in a rule is **Guard** on a card.

## How it works

### The two shapes

```
EVENT[:arg] [gates] [IF conditions] -> VERB what amount [extras] [PER source [div]] [ALL|RANDOM|LOWEST] [FOR span] [THEN VERB ...]
WHILE [IF conditions] -> PASSIVE stat amount [PER source]
```

Lines are separated by `;`.

| Part | What it is | Examples |
|---|---|---|
| Event | what makes a triggered line fire; `:arg` narrows it | `ONCONNECT`, `ONSTATUSAPPLY:bleed`, `ONHPBELOW:30`, `ONMATERIAL` |
| Gates | rate and chance limits, triggered lines only | `EVERY 2`, `ONCE`, `ONCE PER TURN`, `COOLDOWN 2`, `LIMIT 3`, `AFTER 1`, `CHANCE 50%` |
| Conditions | state checks joined by AND; NOT negates one; OR binds tighter than AND | `IF HP<50`, `IF TARGET bleed>=3`, `IF TAG setup AND NEXT payoff`, `IF STR>AGI` |
| Verb | the one effect | `ADD harden 1`, `APPLY burn 2`, `GRANT DAMAGE 30% FOR rolls 1`, `CASH FULLEST 100` |
| PER | multiplies the amount by a count (÷ div, whole steps) | `PER TARGET bleed`, `PER MISSINGHP 10`, `PER WORN bone` |
| Target word | who an APPLY / DAMAGE / PURGE / STEAL / PASS reaches | `ALL`, `RANDOM`, `LOWEST` |
| Span | how long a grant, mute or immunity lasts | `FOR fight`, `FOR dungeon`, `FOR turns 2`, `FOR slots 3` |
| THEN | a second effect that lands only if the first took effect | `-> PAY 5 THEN APPLY bleed 2` |

A passive (`WHILE`) line has no event and no gates: it holds while its conditions hold and is read where the stat is
computed (damage, armor, speed, roll bands, attributes, max HP, loot, strip length).

### Reading a line

```
ONSTATUSAPPLY:bleed EVERY 2 CHANCE 50% IF TARGET bleed>=3 AND PREV setup -> APPLY burn 1 PER RANK:z-kindle
```

When you apply Bleed: if the target has 3+ Bleed and the previous swing was a setup card, count the match; every second
counted match, roll 50%; then apply 1 Burn per rank in the Kindle node. A PER of 0 skips the line.

Check order for every triggered line: owner not muted → event matches → conditions → gates (EVERY counts, ONCE / COOLDOWN
/ LIMIT checked, CHANCE rolled) → AFTER (delay the rest) → PER → verb. Because conditions come first, EVERY counts only
matches whose conditions held, and CHANCE is not rolled when a condition fails.

### Card shorthand

A card line that starts with `->`, `IF`, `ONCE`, `CHANCE` or `EVERY` has no event written and reads as `ONCONNECT`
("when this card lands"). Items and skills always name their event.

### Value placeholders

| Placeholder | Owner | Filled with |
|---|---|---|
| `{n}` | item line (`crossWire` on a Modifications row) | the line's rolled value |
| `{lo-hi}` | base modifier (`modifier` on a Weapons / Armor row) | a value rolled in that range when the item drops |
| `{rank}` | enemy region family / affix | the family's rank (the region cycle) |

### Amounts

| Step | Rule |
|---|---|
| Written amount | the number on the line; `%` marks a percent (of max HP, of the hit, of the event amount, by verb) |
| Skill scaling | a skill node's amounts × rank × node power (temporary and worn ranks count); NEXTROLL, SPEND, RANK, AMPLIFY and CHARGE read the written number |
| PER | × the PER count (÷ div, floored); 0 skips the line |
| Crit | inside a crit, × the crit amplifier, except HEAL n% and REFLECT / DAMAGE n% that read off the hit |
| AMPLIFY | × (1 + the sum of AMPLIFY percents on the line's owner) |
| Whole units | stacks and HP round down; the fraction is a chance for one more (0.5 = half the time). A `%` amount of the event amount is floor(event amount × n%) |

The amount is held in basis points (10,000 = 1) from the written number to the verb: PER, the crit amplifier and
AMPLIFY are each a multiply rounded down to the basis point, and the fraction left at the end is rolled as a chance in
basis points (2026-12-08; [integer math](../11-onchain/integer-math.md)).

CASH, DETONATE and RELEASE lines take one store word and one number (plus `INTO payout`) and no PER; a line with more
words does not parse.

### What a parsed line carries

| Field | Holds |
|---|---|
| Event, arg | canonical event token (all spellings fold to one) and its narrowing argument |
| Gates | every n, once (and its span), cooldown, limit, after, chance |
| Conditions | a list of clauses: subject (self, target, foe, prefix, action, tag, class, weapon, prev, next, room, dungeon, region), key, op, value or a second value, NOT flag, OR alternatives |
| Verb, store, amount | the effect, what it acts on, how much; percent / flat flags |
| PER | kind (self, target, foe, worn, tags, quality), argument, divisor |
| Target word, span, count | ALL / RANDOM / LOWEST; fight, dungeon, turns, rolls, slots, swing; k |
| Timing | grant timing options (shape, slot, delay, every, per-slot, slot-if, until-miss, if-tag, per-tag) |
| THEN | the follow-up line |
| Scale, source, text | skill scaling factor, owner name, the original text (display and trace only; per-rule state keys on rule identity, see [events and resolution](events-and-resolution.md#rule-identity)) |
| Passive flag | WHILE lines |

## System flow

Parsing is pure: text in, parsed line out. Item and card lines are parsed once per distinct text and cached for the run;
a hero's parsed lines are gathered into the rule book ([owners-and-rule-book.md](owners-and-rule-book.md)). A line that
does not parse is left out of play; content validation reports it.

```mermaid
flowchart LR
    TXT["Line text<br/>from data"] --> SPLIT["Split on ;"]
    SPLIT --> DEF["Card shorthand<br/>bare line = ONCONNECT"]
    DEF --> P["Parse: THEN, gates,<br/>target word, event,<br/>conditions, verb, PER, span"]
    P -->|"ok"| LINE["Parsed line<br/>cached"]
    P -->|"fails"| SKIP["Left out of play"]
    LINE --> BOOK["Owner's rule book"]
    LINE --> TIP["Describe text<br/>tooltips, item cards"]
```

GRANT is stored by span onto the engine that serves it: `FOR swing` as a this-swing bonus, `FOR rolls k` (default) as a
next-rolls grant, `FOR slots k` as a strip-slot grant, `FOR fight | dungeon | turns k` as a standing bonus (turns: taken
back after k of the holder's turns). See [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).

## Data and knobs

| Where lines are written | Field |
|---|---|
| Cards | `rules` on Actions rows (and a card set's Actions) |
| Item lines | `crossWire` on Modifications rows, rolled through ItemMods families |
| Base modifiers | `modifier` on Weapons / Armor rows |
| Skill nodes | `crossWire` on SkillTrees nodes |
| Enemies, rooms, dungeons | `rules` (EnemyAffixes, EnemyPrefixes), `enemyRules` / `heroRules` (RoomAffixes), `heroRules` (EnemyAffixes dungeons) |

Knobs read by verbs: `combat.statusMaxStacks` 3, `combat.statusExtraMaxStacks` 5, `combat.statusHardenDefensePerStack`
0.15, `combat.cashIntoPerUnit`, `combat.verbStatusCashPercentPerUnit` 8.

## Connections

- Every keyword: [rule-vocabulary.md](rule-vocabulary.md).
- Stores and statuses the lines read and write: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md);
  rolls: [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md); the strip: [../02-combat/combo-strip.md](../02-combat/combo-strip.md).
- Skill ranks: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md); item lines and base modifiers:
  [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Describe text on cards: [../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
