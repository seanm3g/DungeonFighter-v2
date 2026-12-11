[Codex](README.md) › Glossary

# Glossary

The game's own words, one line each, with the page that owns the idea. Rule ids are lower-case as written in data
(`harden`); card text uses the card name (**Guard**), see [card text and tooltips](04-cards/card-text-and-tooltips.md).

## Run and progression

| Term | Meaning | Owner |
|---|---|---|
| Hero | The player's combatant: stats, gear, strip, skill ranks, HP and level. | [character model](05-heroes/character-model.md) |
| Dungeon | A run of rooms at a level, with a theme and an identity; cleared to earn loot, XP and a full heal. | [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) |
| Dungeon select | The one pre-run decision: the matchup between the build and what the dungeon tests. | [dungeon run](01-game-flow/dungeon-run.md) |
| Halfway choice | The only in-dungeon decision: stay or leave at the midpoint. | [dungeon run](01-game-flow/dungeon-run.md) |
| Region | A level band; regions cycle every 5 levels, each with an enemy affix family. | [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) |
| Band | A 5-level slice of the curve, measured at its midpoint (L3, L8, L13, L18). | [balance pipeline](10-tools/balance-pipeline.md) |
| Room | One fight (or event) in a dungeon; may carry a room affix and terrain tags. | [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) |
| Clear rate | Share of heroes that clear a real dungeon; the main balance measure. | [balance pipeline](10-tools/balance-pipeline.md) |

## Combat

| Term | Meaning | Owner |
|---|---|---|
| Swing | One action resolving: select, roll, land or miss, damage, effects, events. | [turn and swing](02-combat/turn-and-swing.md) |
| Action length / speed | How long a swing takes on the timeline; faster actors act more often. | [turn and swing](02-combat/turn-and-swing.md) |
| d20 / natural roll | The die every attack rolls; `ROLL` is the face, `TOTAL` the face plus bonuses. | [dice and rolls](02-combat/dice-and-rolls.md) |
| Hit / combo / crit band | Roll thresholds: land the card, advance the strip, hit harder. | [dice and rolls](02-combat/dice-and-rolls.md) |
| Margin | This roll's total minus the combo roll needed. | [dice and rolls](02-combat/dice-and-rolls.md) |
| Streak | Connects in a row (`HITSTREAK`); the fantasy (pillar P1). | [combo strip](02-combat/combo-strip.md) |
| Strip | The hero's ordered cards (combo sequence); a combo roll moves to the next slot. | [combo strip](02-combat/combo-strip.md) |
| Slot | A position on the strip (1-based `SLOT`); `SLOTS` = strip length. | [combo strip](02-combat/combo-strip.md) |
| Slot rise | The combo threshold climbs per strip slot. | [combo strip](02-combat/combo-strip.md) |
| AMP | Multiplicative damage amplification, scaled by combo step and INT. | [damage and defense](02-combat/damage-and-defense.md) |
| Defense / DR | Armor turned into damage reduction, `effective / (effective + K)`. | [damage and defense](02-combat/damage-and-defense.md) |
| Status | Something put on the target (Bleed, Expose, Rattle, ...). | [statuses and stores](02-combat/statuses-and-stores.md) |
| Resource | Something put on yourself (`harden` / **Guard**, focus, haste, temp HP, ward, resist). | [statuses and stores](02-combat/statuses-and-stores.md) |
| Store | Any status, resource or counter, read, added and spent the same way by rules. | [statuses and stores](02-combat/statuses-and-stores.md) |
| DoT | Damage over time: poison, burn, bleed, acid ticks. | [statuses and stores](02-combat/statuses-and-stores.md) |
| Tempo status | Brittle, Stagger, Haste, Rattle: statuses that bend timing or the next roll. | [statuses and stores](02-combat/statuses-and-stores.md) |
| Sequence HUD | The framed panel that plays one swing's columns (attacker, roll, outcome, action, defense, damage, effects). | [combat display](08-ui/combat-display.md) |

## Rules

| Term | Meaning | Owner |
|---|---|---|
| Rule / line | One `EVENT [gates] [IF ...] -> VERB ...` or `WHILE -> PASSIVE ...` string. | [rule anatomy](03-rules/rule-anatomy.md) |
| Owner | What carries a rule: card, item, base modifier, skill node, material set, enemy, room, dungeon. | [owners and rule book](03-rules/owners-and-rule-book.md) |
| Rule book | A hero's (or enemy's) ordered list of rules from every owner. | [owners and rule book](03-rules/owners-and-rule-book.md) |
| Event | A WHEN token: combat (ONCONNECT, ONCRITICAL...), hub (ONSTATUSAPPLY, ONGAIN...), state, per-hit, flow. | [events and resolution](03-rules/events-and-resolution.md) |
| Gate | EVERY, ONCE [PER], COOLDOWN, LIMIT, AFTER, CHANCE. | [rule vocabulary](03-rules/rule-vocabulary.md) |
| PER | A scale: multiplies the amount by a key, status or tag count. | [rule anatomy](03-rules/rule-anatomy.md) |
| Verb | What a rule does: ADD, APPLY, GRANT, CASH, PLAY, RETRIGGER, ... | [rule vocabulary](03-rules/rule-vocabulary.md) |
| Passive | A `WHILE` rule: a standing bonus while its conditions hold. | [rule anatomy](03-rules/rule-anatomy.md) |
| Chain | One rule's effect raising an event that fires another; stops when a rule would fire twice. | [events and resolution](03-rules/events-and-resolution.md) |
| RULELINT | Headless mode that checks every rule in the data parses and suits its owner. | [rule vocabulary](03-rules/rule-vocabulary.md) |

## Cards

| Term | Meaning | Owner |
|---|---|---|
| Card / action | One Actions record: body (damage, length, hits) plus rule lines. | [card data model](04-cards/card-data-model.md) |
| Body | A card's plain stats, priced against its rule lines. | [card data model](04-cards/card-data-model.md) |
| Card set | An alternate card catalog (and trees, gear lines, enemy lines) loaded by `DF_CARD_SET`. | [card sets](04-cards/card-sets.md) |
| Minimal mode | The `minimal-2026-12-07` card set: 4 classes × 5 cards, 3 dungeons × 1 enemy, with world features, hazards, room search and gear cards switched off by its manifest. | [card sets](04-cards/card-sets.md) |
| Gear action pool | The cards that can roll on items, sorted by class / hybrid / neutral. | [card data model](04-cards/card-data-model.md) |
| CASH / DETONATE / RELEASE | Card verbs: spend your store, spend the target's largest status, pull queued bonuses onto this swing. | [verbs and cadence](04-cards/verbs-and-cadence.md) |
| GRANT | The one timed-bonus verb (`FOR swing / rolls k / slots k / turns k / fight / dungeon`). | [verbs and cadence](04-cards/verbs-and-cadence.md) |
| Cadence | TURN and ACTION timing of grants (ramp, decay, charge, slot, every...). | [verbs and cadence](04-cards/verbs-and-cadence.md) |
| Lead / Close | The first / last strip slot, as card text names them. | [card text and tooltips](04-cards/card-text-and-tooltips.md) |

## Heroes

| Term | Meaning | Owner |
|---|---|---|
| Attributes | STR, AGI, TEC, INT; `PRIMARY` = the highest. | [attributes and classes](05-heroes/attributes-and-classes.md) |
| Class | Barbarian, Warrior, Rogue, Wizard; set by where class points go. | [attributes and classes](05-heroes/attributes-and-classes.md) |
| Class points | Points spent in a class (`BARBARIAN` ... keys). | [attributes and classes](05-heroes/attributes-and-classes.md) |
| Archetype | One of 12 ways to play (3 per class), each a class material branch. | [attributes and classes](05-heroes/attributes-and-classes.md) |
| Skill node / rank / power | A tree node; its rule amounts scale by rank × power. | [skill trees](05-heroes/skill-trees.md) |
| Tier band | Same-tier nodes are parallel; each needs one node from the band below. | [skill trees](05-heroes/skill-trees.md) |
| Rite | Cross-class either-or capstone pick. | [skill trees](05-heroes/skill-trees.md) |
| Hybrid | Two-class content (cards, trees) joining a pair of classes. | [skill trees](05-heroes/skill-trees.md) |

## Items

| Term | Meaning | Owner |
|---|---|---|
| Item level (ilvl) | The one number an item roll reads: tier row, mod tier gates, armor scaling. | [item generation](06-items/item-generation.md) |
| Tier | Base tier 1-5 (which catalog rows); also each mod family's tier ladder. | [item generation](06-items/item-generation.md) |
| Rarity / drop rarity | The item's rarity after roll-up / the rarity it first rolled (gates mod tiers). | [item generation](06-items/item-generation.md) |
| Roll-up | A chance to step a ranked roll up one rank, repeatable with decay. | [item generation](06-items/item-generation.md) |
| Influence / tilt | Tokens describing the piece; later picks lean toward matching tags. | [item generation](06-items/item-generation.md) |
| Base | A catalog row (Weapons.json / Armor.json): class, tier, damage or defense, slots. | [item generation](06-items/item-generation.md) |
| Base modifier | The base's one fixed rule, values rolled; says *what* happens. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Line / family | A rolled mod on an item; a family is its ladder of tiers in ItemMods.json. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Keyword | A family tier's own name: the line's name on the tooltip and, for the best prefix / suffix, a word in the item name. | [affix keywords](06-items/affix-keywords.md) |
| Uncanny | Marks a Common-only high tier of a stat family; moves to the front of the item name. | [affix keywords](06-items/affix-keywords.md) |
| Pool | stat / material / action / mechanic: where a weighted line comes from. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Suffix kind | common descriptor, uncommon animal, rare poetic phrase. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Pack | 2 pieces with the same animal suffix double those lines. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Material | Bone, Glass, Willow, ...; decides *when* the piece's lines fire (`ONMATERIAL`) and counts toward its set. | [materials and sets](06-items/materials-and-sets.md) |
| Material set | Pieces of one material worn together (2-piece gates). | [materials and sets](06-items/materials-and-sets.md) |
| Material currency | RAGE, GRAZE, ...: stores materials used to mint; removed 2026-12-03 (the names still parse and read 0). | [materials and sets](06-items/materials-and-sets.md) |
| Plain Common | A Common keeps stats, material and base modifier, never actions or mechanic lines. | [base modifiers and lines](06-items/base-modifiers-and-lines.md) |
| Trade-up | Turning items in for one rolled at a fixed tier and level. | [equipment and inventory](06-items/equipment-and-inventory.md) |

## World

| Term | Meaning | Owner |
|---|---|---|
| Enemy kit | An enemy's mechanic actions (EnemyActions.json templates). | [enemies](07-world/enemies.md) |
| Prefix | A spawn tag (Undead, Giant, ...) on a room enemy. | [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) |
| Region family | Rooted / Undertow / Kindled / Windswept affix families; rank = region cycle. | [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) |
| Dungeon identity | One of 12: signature kit, material, Rare / Demon affix, Demon title. | [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) |
| Demon | The final boss, with its own prefix, affix and phases. | [enemy affixes and prefixes](07-world/enemy-affixes-and-prefixes.md) |
| Room affix / terrain | A rolled room rule / tags like scorched, flooded, overgrown. | [dungeons, regions, rooms](07-world/dungeons-regions-rooms.md) |
| Environmental action | A room hazard that acts in the fight. | [environment and travel](07-world/environment-and-travel.md) |

## Data, balance and tools

| Term | Meaning | Owner |
|---|---|---|
| Configuration | Every tuning value the game reads, loaded from settings and the active balance patch. | [configuration and patches](09-data-and-config/configuration-and-patches.md) |
| Balance patch | A versioned JSON of knob values (bal-v99b, ...), chained by `base` overlays. | [configuration and patches](09-data-and-config/configuration-and-patches.md) |
| Knob | One config value a patch can set (`lootSystem.itemGeneration.poolWeights`). | [configuration and patches](09-data-and-config/configuration-and-patches.md) |
| DUNGEONSIM | Headless mode: real dungeons at a fixed level, HP carried between fights. | [simulation and bots](10-tools/simulation-and-bots.md) |
| Rules bot / synergy bot / smart bot | The sim players: fast priority lists / plus set and skill synergy (default) / simulation picks. | [simulation and bots](10-tools/simulation-and-bots.md) |
| bo-solve | Bayesian band solve of a knob against targets. | [balance pipeline](10-tools/balance-pipeline.md) |
| MCP server | The game exposed as tools for an AI player and balance jobs. | [MCP server](10-tools/mcp-server.md) |

## On-chain

| Term | Meaning | Owner |
|---|---|---|
| Ephemeral Rollup | MagicBlock's fast, fee-free execution layer for Solana accounts; a run is delegated to it and commits back at the end. | [state and accounts](11-onchain/state-and-accounts.md) |
| Run seed | The one value a dungeon run's every draw is derived from: fixed when the dungeon is chosen (2026-12-08), on chain the VRF output. | [randomness](11-onchain/randomness.md) |
| Basis points (bp) | The engine's unit for multipliers and percents: 10,000 bp = ×1.0, 100 bp = 1%. | [integer math](11-onchain/integer-math.md) |
| Tick | The combat clock's unit: 100 ticks = 1 second; swing times and next-action times are whole ticks. | [integer math](11-onchain/integer-math.md) |
| Floor rounding | The one rounding rule of gameplay math: every conversion to a whole number rounds down. | [integer math](11-onchain/integer-math.md) |
| Gameplay generator | The game's one gameplay random generator: counter-based SplitMix64, split into named streams. | [randomness](11-onchain/randomness.md) |
| Cosmetic stream | A separate random stream for flavor text and names, so a text change never moves a gameplay draw. | [randomness](11-onchain/randomness.md) |
| Draw scope | A fixed label (`fight:n:k`, `item:<stage>`, `cosmetic`, ...) with its own counter, so draws in one system never shift another. | [randomness](11-onchain/randomness.md) |
| Conformance vector | A recorded seeded fight (inputs, swing list, final state) a port must reproduce field by field. | [determinism contract](11-onchain/determinism-contract.md) |
| Data hash | Hash of the game data and patch in force; a run replays against the hash it started with. | [determinism contract](11-onchain/determinism-contract.md) |
