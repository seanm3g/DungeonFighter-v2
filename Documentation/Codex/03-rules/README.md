[Codex](../README.md) › Rules

# Rules

One rule language carries every synergy in the game. Cards, worn items, base modifiers, skill nodes, material sets,
enemies, rooms and dungeons all write effects as rule lines (`ONCRITICAL -> APPLY bleed 2`), and one engine parses,
orders and resolves them. A new interaction is new data in that language, not new code: a card that reads a skill rank,
an enemy that mutes the hero's helmet and a dungeon that hands out wards all go through the same parser, the same rule
book and the same chain rules.

## Map

```mermaid
flowchart LR
    DATA["Data columns<br/>rules, crossWire, modifier,<br/>heroRules, enemyRules"] --> PARSE["Parse<br/>CrossWireRule"]
    PARSE --> BOOK["Rule book<br/>owner order"]
    PARSE --> CARD["Card rules<br/>ActionRules"]
    EVT["Events<br/>combat, hub, state, hit, tick"] --> ENGINE["RuleEngine<br/>order + chains"]
    BOOK --> ENGINE
    CARD --> ENGINE
    ENGINE --> FIRE["Gates, conditions,<br/>PER, verb"]
    FIRE -->|"raises"| EVT
    FIRE --> WORLD["Stores, damage, strip,<br/>other rules, rooms"]
    TOOLS["RULELINT, RULEREF,<br/>grid, corpus"] -.-> PARSE
```

## Pages

| Page | Covers |
|---|---|
| [rule-anatomy.md](rule-anatomy.md) | The shape of a line: event, gates, conditions, verb, PER, targets, spans, THEN; triggered vs passive; the parser and `CrossWireRule` |
| [owners-and-rule-book.md](owners-and-rule-book.md) | Who can own rules, where each writes them, the rule book and its owner order, ONMATERIAL binding, mutes and rewrites as book filters |
| [events-and-resolution.md](events-and-resolution.md) | Event families and who raises them, the parse → book → raise → gate → condition → PER → verb → chain flow in code, chain stops |
| [rule-tooling.md](rule-tooling.md) | RULELINT, RULECHECK, RULEREF, RULEPARSE, CARDSNAP, `RuleWiringTests`, the rule grid, the effect corpus, the taxonomy |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-11-11 | Events → stores → verbs is the build spine ([BUILD_SYSTEM_CONDENSED.md](../../BUILD_SYSTEM_CONDENSED.md)); one event vocabulary (`TriggerEvents`) |
| 2026-11-18 | One rule engine: every rule reader goes through `RuleBook.For(hero)`; gains resolve first, then owner order (design D6.11–D6.16) |
| 2026-11-20 | Enemies, rooms and coded skill effects become rule owners on the same engine (`EnemyRules`, `SkillRules`) |
| 2026-11-24 | A card is a body plus rules; card effects live in the `rules` column ([CARD_RULES_PLAN_2026-11-23.md](../../CARD_RULES_PLAN_2026-11-23.md)) |
| 2026-11-27 | Wiring audit: every owner can use the card verbs; a linter and a generated reference keep docs and engine in step |
| 2026-11-28 | A rule chain runs until a rule would fire a second time in it (user call); 32 links is only a backstop |
| 2026-11-29 | Materials are triggers: `ONMATERIAL` binds to the piece's material event; material currencies are switched off |
| 2026-11-29 | Rooms and dungeons own hero lines; rules can rewrite other rules (REWRITE / SHUFFLE) |

## Code roots

| Path | Holds |
|---|---|
| `Code/Combat/CrossWires.cs` | `CrossWireRule` and its parser, conditions, self keys, PER, item / skill firing, passives, describe text |
| `Code/Combat/Rules/` | `RuleEngine`, `RuleBook`, `ActionRules`, `EnemyRules`, `SkillRules`, the systems the verbs drive (`Mutes`, `Rewrites`, `DelayedRules`, `RuleTargets`, `Tallies`, `MaterialTrigger`, `DungeonContext`, `EnemyBonuses`, `MaxHpBonus`) and the tooling (`RuleCapabilities`, `RuleLint`, `RuleReference`, `RuleGrid`, `RuleCorpus`) |
| `Code/Combat/Events/` | `TriggerEvents` (the event vocabulary), `HeroEventHub`, `StateEvents`, `HitEvents`, `TickEvents`, `CombatEventBus` |
| `Code/Combat/StatusGuard.cs` | IMMUNE, resist and CONVERT checks on statuses landing |
| `Code/Combat/MaterialSetController.cs` | `TryMintFromEvent`: the entry from a combat event into the hero's rule book |

## Data roots

| File | Rule column |
|---|---|
| `GameData/Actions.json`, `GameData/CardSets/<id>/Actions.json` | `rules` (card lines) |
| `GameData/Modifications.json` | `crossWire` (item RULE lines, `{n}` = rolled value) |
| `GameData/Weapons.json`, `GameData/Armor.json` | `modifier` (base modifiers, `{lo-hi}`) |
| `GameData/SkillTrees.json` | `crossWire` on nodes |
| `GameData/EnemyAffixes.json`, `GameData/EnemyPrefixes.json` | `rules` (enemy lines); dungeon identities' `heroRules` |
| `GameData/RoomAffixes.json` | `enemyRules`, `heroRules` |
| `GameData/MaterialBuilds.json` | `synthesis` (each material's trigger event) |
| `Documentation/rule-corpus.json` | the effect corpus |

The base EnemyAffixes / EnemyPrefixes / RoomAffixes files carry no written lines today; the `groundup-2026-11-29` card
set adds them through its own copies (see [owners-and-rule-book.md](owners-and-rule-book.md#data-and-knobs)).

## Deep docs (L3)

- [RULE_WIRING.md](../../RULE_WIRING.md): the guide, every event, gate, condition, key, verb and recipe.
- [RULES_REFERENCE.md](../../RULES_REFERENCE.md): generated keyword tables (`DF.exe RULEREF`).
- [RULE_GRID.md](../../RULE_GRID.md), [RULE_CORPUS.md](../../RULE_CORPUS.md): generated coverage reports.
- [RULE_TAXONOMY_2026-11-29.md](../../RULE_TAXONOMY_2026-11-29.md): rule parts by archetype and by how common they should be.
- [RULE_GAP_REVIEW_2026-11-29.md](../../RULE_GAP_REVIEW_2026-11-29.md): the gap review and its decisions.
- [BUILD_SYSTEM_CONDENSED.md](../../BUILD_SYSTEM_CONDENSED.md): the 2026-11-11 events → stores → verbs design.
