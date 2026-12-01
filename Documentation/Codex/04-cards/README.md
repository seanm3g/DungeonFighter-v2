[Codex](../README.md) › Cards

# Cards

A card is what the hero swings: one slot on the combo strip. A card is a **body** (damage, hits, speed, block, tags,
tier, rarity, description) plus **rules** written in the game's one rule language. The body says how hard and how fast it
hits; the rules say what else it does on its own swing. Cards come from one catalog (the Actions data, or a card set's),
reach the hero through the starting weapon, rolled gear, class points, skill nodes and material sets, and are shown
through tooltip text built from the card's own data and rules.

## Map

```mermaid
flowchart LR
    SET["Card set choice"] -->|"which catalog"| CAT["Card catalog<br/>Actions + aliases"]
    CAT -->|"rollable cards, weights"| GEAR["Gear action pool"]
    GEAR -->|"cards on items"| HERO["Hero pool and strip"]
    CAT -->|"starters, unlocks, converts"| HERO
    HERO -->|"card swung"| RULES["Card rules"]
    RULES -->|"CASH, DETONATE, RELEASE"| STORES["Stores"]
    RULES -->|"GRANT"| CAD["Cadence grants"]
    CAD -->|"bonuses per roll"| SWING["Swing"]
    CAT -->|"text, rules"| TIP["Tooltips"]
```

## Pages

| Page | Covers |
|---|---|
| [card-data-model.md](card-data-model.md) | The card record, tags and their bonuses, how cards reach the hero, the gear action pool and its weights, renamed cards |
| [card-sets.md](card-sets.md) | Card sets as a content overlay: what a set may carry and how each file merges, the shipped sets, the ground-up template |
| [verbs-and-cadence.md](verbs-and-cadence.md) | CASH / DETONATE / RELEASE / APPLY, payouts and rates, card cost, GRANT spans and stats, cadence timing words and slot rules |
| [card-text-and-tooltips.md](card-text-and-tooltips.md) | The card text style, the value check, how tooltip sections and rule text are built |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-11-12 | Every rollable card is tagged to one class, one hybrid or neither |
| 2026-11-14 | Only weapons lean in-class when rolling a card: 70% own class (`weaponActionClassShare`) |
| 2026-11-15 | Strip-slot grants spread over the next N slots; slot, delay, shape and every timing |
| 2026-11-15 | Card descriptions state mechanics only |
| 2026-11-19 | Verbs trimmed to CASH IN and DETONATE (plus store-named cashes, RELEASE, APPLY); nine retired verb cards load as their nearest card |
| 2026-11-24 | A card is a body plus rules; GRANT is the one timed-bonus verb |
| 2026-11-27 | Card sets overlay the catalog |
| 2026-11-29 | Ground-up content: 12 archetypes, each class's cards built on its three material branches |
| 2026-11-30 | One card text grammar; every rule value appears on the card |

## Data sets owned

| Data set | Holds |
|---|---|
| Actions | the base catalog (221 cards): body, tags, tier, rarity, `rules`, `description`, `cost`, routing flags |
| Card sets (`redesign-2026-11-27`, `groundup-2026-11-29`) | a replacement catalog with ActionAliases, and optional SkillTrees, Modifications, ItemMods, EnemyPrefixes, RoomAffixes, EnemyAffixes, rules-bot |
| ClassActions | class-point card unlocks (`tier`, `classKey`, `actionName`, `minClassPoints`) |

Cards are written in the rule language of [../03-rules/README.md](../03-rules/README.md); enemy kits that swing cards are
on [../07-world/enemies.md](../07-world/enemies.md).
