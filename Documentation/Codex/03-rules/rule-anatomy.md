[Codex](../README.md) › [Rules](README.md) › Rule anatomy

# Rule anatomy

A rule is one line of text: when something happens (or while something holds), check some gates and conditions, then do
one thing, optionally scaled, aimed and followed by a second thing. Every owner in the game writes in this one grammar, so
a designer learns it once and the engine parses it once (`CrossWireRule.Parse`). This page is the shape of a line and the
object it parses into; the full keyword tables live in [RULE_WIRING.md](../../RULE_WIRING.md).

**Zoom out:** [Rules](README.md) · **Zoom in:** [RULE_WIRING.md §1–7](../../RULE_WIRING.md), [RULES_REFERENCE.md](../../RULES_REFERENCE.md) · **Related:** [owners-and-rule-book.md](owners-and-rule-book.md), [events-and-resolution.md](events-and-resolution.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md), [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)

## Design intent

- **One language for every owner.** Cards, items, base modifiers, skill nodes, enemies, rooms and dungeons all write the
  same lines. What differs per owner is what it can hear and do (`RuleCapabilities`), not the grammar.
- **Express new content with existing parts first.** A new effect is a new line; a new verb, key or event is a last
  resort and must then be decided for every owner in the rule grid ([rule-tooling.md](rule-tooling.md)).
- **One spelling per idea.** GRANT is the one timed-bonus verb (2026-11-28); NEXT and BUFF still parse but the linter
  flags them. MINT reads as ADD (retired 2026-11-23), ONBEAT[:n] as `ONTURN EVERY n`.
- **Every number is on the card.** Rule amounts are the values players read; card text follows
  [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md) ([../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)).
- **Rules write store ids, cards write names.** `harden` in a rule is **Guard** on a card.

## How it works

### The two shapes

```
EVENT[:arg] [gates] [IF conditions] -> VERB what amount [extras] [PER source [div]] [ALL|RANDOM|LOWEST] [FOR span] [THEN VERB ...]
WHILE [IF conditions] -> PASSIVE stat amount [PER source]
```

| Part | What it is | Examples |
|---|---|---|
| Event | what makes a triggered line fire; `:arg` narrows it | `ONCONNECT`, `ONSTATUSAPPLY:bleed`, `ONHPBELOW:30`, `ONMATERIAL` |
| Gates | rate and chance limits, triggered lines only | `EVERY 2`, `ONCE`, `ONCE PER TURN`, `COOLDOWN 2`, `LIMIT 3`, `AFTER 1`, `CHANCE 50%` |
| Conditions | state checks joined by AND; `NOT` negates one; OR binds tighter than AND | `IF HP<50`, `IF TARGET bleed>=3`, `IF TAG setup AND NEXT payoff`, `IF STR>AGI` |
| Verb | the one effect | `ADD harden 1`, `APPLY burn 2`, `GRANT DAMAGE 30% FOR rolls 1`, `CASH FULLEST 100` |
| PER | multiplies the amount by a count (divided by div, whole steps) | `PER TARGET bleed`, `PER MISSINGHP 10`, `PER WORN bone`, `PER TAGS wizard` |
| Target word | who an APPLY / DAMAGE / PURGE / STEAL / PASS reaches | `ALL`, `RANDOM`, `LOWEST` |
| Span | how long a grant, mute or immunity lasts | `FOR fight`, `FOR dungeon`, `FOR turns 2`, `FOR slots 3` |
| THEN | a second effect that lands only if the first took effect | `-> PAY 5 THEN APPLY bleed 2` |

A passive (`WHILE`) line has no event and no gates: it holds while its conditions hold and is read where the stat is
computed (damage, armor, speed, roll bands, attributes, max HP, loot).

### Card shorthand

A card line that starts with `->`, `IF`, `ONCE`, `CHANCE` or `EVERY` has no event written and reads as `ONCONNECT`
(`ActionRules.WithDefaultEvent`, marked `Bare`). Items and skills always name their event.

### Value placeholders

| Placeholder | Owner | Filled with |
|---|---|---|
| `{n}` | item RULE line (`crossWire` in Modifications.json) | the line's rolled value |
| `{lo-hi}` | base modifier (`modifier` in Weapons.json / Armor.json) | a value rolled in that range when the item drops |
| `{rank}` | enemy affix / region family | the family's rank (region cycle) |

Skill-node amounts are multiplied by rank × node power at book build (`CrossWireRule.Scale`); NEXTROLL and SPEND read
their written number.

### Verb families

The full verb list with owners is [RULE_WIRING.md §7](../../RULE_WIRING.md). Grouped by what they touch:

| Family | Verbs |
|---|---|
| Stores and statuses | ADD, APPLY, SPEND, CLEANSE, PURGE, STEAL, PASS, CASH, DETONATE |
| HP and damage | HEAL, REFLECT, DAMAGE, PAY |
| Timed bonuses | GRANT, SWING, RELEASE, NEXTROLL, CRITFACE |
| Strip | STRIP, RETRIGGER, PLAY |
| Other rules | RANK, AMPLIFY, CHARGE, MUTE, REWRITE, SHUFFLE, COUNTAS |
| World | NEXTROOM, SKIPROOM |
| Passive | DAMAGE, ARMOR, SPEED, HIT, COMBO, CRIT, AMP, MULTIHIT, STR..INT, TAKEN, MAXHP, IMMUNE, CONVERT, MUTE, TAGAS, RANK, SETCOUNT, EXEMPT, DROP, MINTBONUS, POTENCY, FIND, LOOTLEVEL, STRIPSLOT |

### Reading a line

```
ONSTATUSAPPLY:bleed EVERY 2 CHANCE 50% IF TARGET bleed>=3 AND PREV setup -> APPLY burn 1 PER RANK:z-kindle
```

Every second time you apply Bleed, on a 50% roll, if the target has 3+ Bleed and the previous swing was a setup card:
apply 1 Burn per rank in the Kindle node. A PER of 0 skips the rule entirely.

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/CrossWires.cs` · `CrossWireRule` | the parsed line: `When`, `Every`, `Once` / `OncePer`, `Cooldown`, `Limit`, `After`, `Chance`, `Conditions`, `Verb`, `Store`, `Amount`, `Percent`, `Per`, `TargetMode`, `Scope`, `Turns`, `Timing`, `Then`, `Scale`, `Source`, `Text`; flags `IsPassive`, `Bare`, `Flat`, `CardStatus`; `Coded` / `CodedPhase` for coded skill rules; `SetBuild` / `Listener` for set earn rules |
| `CrossWires.cs` · `CrossWireRule.Parse` | splits on `->`; peels THEN, ONCE PER / COOLDOWN / LIMIT / AFTER and the target word, then `ParseCore` (event, EVERY, ONCE, CHANCE, IF, verb); GRANT goes to `ParseGrant` |
| `CrossWires.cs` · `RuleCondition` | one IF clause: `Subject` (self, target, prefix, weapon, action, tag, class, prev, next, foe, room...), `Key`, `Op`, `Value`, `Not`, `Or`, `RefSubject` / `RefKey` (value-to-value) |
| `CrossWires.cs` · `RulePer` | `Kind` (self, target, worn, tags, quality, foe), `Arg`, `Div` |
| `CrossWires.cs` · `CrossWires.Describe` | player text for a line ("On crit: heal 10 HP"), used by tooltips and item cards |
| `Code/Combat/Rules/ActionRules.cs` · `WithDefaultEvent`, `ParseWritten` | the card shorthand and the per-card parse cache |
| `Code/Combat/Rules/RuleLint.cs` · `Dump` | every parsed field on one line (RULEPARSE) |
| `Code/Data/CadenceTiming.cs` | the GRANT timing options a `FOR rolls` / `FOR slots` grant carries |

**Parse caching.** Item lines parse once per text and source (`CrossWires.RuleFromText` / `Cached`), card lines once
per card text (`ActionRules.Written`), and the hero's whole book is cached until its gear, ranks or trees change
([owners-and-rule-book.md](owners-and-rule-book.md)). A line that does not parse is logged (`WriteCombatDebug`) and left
out; the linter is what surfaces it.

**GRANT lowers onto older engines.** `ParseGrant` keeps one verb in data but compiles to the engine each span needs:
`FOR swing` → SWING, `FOR rolls k` (the default) → NEXT (a TURN grant), `FOR slots k` → an ACTION grant deposited like a
card cadence bundle, `FOR fight | dungeon | turns k` → BUFF. See [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).

**Extension points.**
- New self key: add it to `CrossWireRule.SelfKeys`, read it in `CrossWires.SelfValue`, describe it in
  `RuleCapabilities.SelfKeys`, then run `DF.exe RULEREF`.
- New verb: add it to `TriggeredVerbs` or `PassiveStats`, handle it in `CrossWires.FireCore` (and `ActionRules` for card
  differences), add a row to `RuleCapabilities.Verbs` and a sample to `RuleGrid.Triggered` / `Passive`, then decide every
  "no" cell in `RuleGrid.Decisions`. `RuleWiringTests` fails until the grid is decided and the reference regenerated.

## Data and knobs

| Where lines are written | Column |
|---|---|
| Cards | `rules` in Actions.json (and a card set's Actions.json) |
| Item lines | `crossWire` in Modifications.json, rolled through an ItemMods.json family |
| Base modifiers | `modifier` in Weapons.json / Armor.json (written by `Scripts/build-item-mods.py`) |
| Skill nodes | `crossWire` in SkillTrees.json |
| Enemies, rooms, dungeons | `rules`, `enemyRules`, `heroRules` (see [owners-and-rule-book.md](owners-and-rule-book.md#data-and-knobs)) |

Knobs read by verbs: `combat.statusMaxStacks` (4), `combat.statusExtraMaxStacks` (5), `combat.statusHardenDefensePerStack`
(0.20), `combat.cashIntoPerUnit` (CASH payout rates), `combat.verbStatusCashPercentPerUnit` (8).

## Connections

- Reads: stores and statuses ([../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)), rolls
  ([../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md)), the strip ([../02-combat/combo-strip.md](../02-combat/combo-strip.md)),
  skill ranks ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)), rooms and dungeons
  ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)).
- Read by: the rule book and engine ([owners-and-rule-book.md](owners-and-rule-book.md),
  [events-and-resolution.md](events-and-resolution.md)), tooltips ([../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)),
  item hovers ([../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), the sim bots
  ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Loose ends

- The `CrossWireRule` class summary in `CrossWires.cs` still documents the 2026-11-16 grammar (MINT, BUFF, Effect
  CROSSWIRE); the field list and the parser are current.
- `RulePer`'s summary mentions `STAT STR`; `PER STAT INT` reads as `PER INT` since 2026-11-23.
- `STRIPSLOT n` (passive, items and skills: strip slots past the level cap) is in the parser, `RuleCapabilities` and the
  grid but is missing from RULE_WIRING.md §7.
- A CASH / DETONATE / RELEASE line takes no PER (RULE_WIRING §12); the parser rejects extra words rather than reading
  them as a scale.
