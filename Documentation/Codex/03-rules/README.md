[Codex](../README.md) › Rules

# Rules

One rule language carries every synergy in the game. Cards, worn items, base modifiers, skill nodes, material sets,
enemies, rooms and dungeons all write effects as rule lines (`ONCRITICAL -> APPLY bleed 2`), and one engine reads, orders
and resolves them. A new interaction is new data in that language: a card that reads a skill rank, an enemy that mutes
the hero's helmet and a dungeon that hands out wards all go through the same parse, the same rule book and the same chain
rules.

## Map

```mermaid
flowchart LR
    DATA["Rule lines in data<br/>cards, items, nodes,<br/>enemies, rooms, dungeons"] -->|"text"| PARSE["Parse"]
    PARSE -->|"parsed lines"| BOOK["Rule books<br/>owner order"]
    EVT["Events<br/>combat, hub, state,<br/>hit, tick, flow"] -->|"event + amount"| ENGINE["Rule engine<br/>order, chains"]
    BOOK -->|"matching lines"| ENGINE
    ENGINE -->|"conditions, gates,<br/>PER, verb"| FX["Stores, HP, damage,<br/>strip, other rules, rooms"]
    FX -->|"raised events"| EVT
    PARSE -->|"validation"| CHECK["RULELINT, RULECHECK"]
```

## Pages

| Page | Covers |
|---|---|
| [rule-anatomy.md](rule-anatomy.md) | The shape of a line: event, gates, conditions, verb, PER, targets, spans, THEN; check order; how amounts are computed |
| [rule-vocabulary.md](rule-vocabulary.md) | Every keyword: events and who hears them, gates, conditions, self keys, stack and prevention stores, PER, triggered and passive verbs, owner permissions, recipes, content validation |
| [owners-and-rule-book.md](owners-and-rule-book.md) | Every owner kind, where it writes lines, the rule book and its order, ONMATERIAL binding, mutes, rewrites, card set overrides |
| [events-and-resolution.md](events-and-resolution.md) | The engine: event sources, one swing in order, ordering, chains, per-hit, replays, crits, AFTER, rewrites |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-11-11 | Events → stores → verbs is the build spine; one event vocabulary for every system |
| 2026-11-18 | One rule engine: every reader goes through the hero's rule book; gains resolve first, then owner order |
| 2026-11-20 | Enemies, rooms and coded skill effects are rule owners on the same engine |
| 2026-11-24 | A card is a body plus rules; card effects live in its `rules` field |
| 2026-11-27 | Every owner can use the card verbs; one permission table drives validation and the reference |
| 2026-11-28 | A chain runs until a line would fire a second time in it (user call); 32 generations is only a backstop |
| 2026-11-29 | Materials are triggers: ONMATERIAL binds to the piece's material event; material currencies are off |
| 2026-11-29 | Rooms and dungeons own hero lines; rules can rewrite other rules (REWRITE / SHUFFLE) |
| 2026-11-29 | Every event × owner and verb × owner pairing is allowed or carries a recorded reason |
| 2026-12-03 | Material currencies removed: set earn lines and mints are gone; the old store names read 0 |

## Data sets owned

| Data set | Rule field |
|---|---|
| Actions (and a card set's Actions) | `rules` |
| Modifications | `crossWire` (`{n}` = rolled value) |
| Weapons, Armor | `modifier` (`{lo-hi}`) |
| SkillTrees | node `crossWire` |
| EnemyAffixes, EnemyPrefixes | `rules`; EnemyAffixes `dungeons[].heroRules` |
| RoomAffixes | `enemyRules`, `heroRules` |
| MaterialBuilds | `synthesis` (each material's event) |
| rule corpus | genre effects with their line and verdict (ok / approx / gap) |

The rule language is shared with [../04-cards/README.md](../04-cards/README.md) (card rules and verbs),
[../06-items/README.md](../06-items/README.md) (item lines), [../05-heroes/README.md](../05-heroes/README.md) (skill nodes)
and [../07-world/README.md](../07-world/README.md) (enemy, room and dungeon lines).
