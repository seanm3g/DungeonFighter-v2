[Codex](../README.md) › Cards

# Cards

A card (an `Action` in code) is what the hero swings: one slot on the combo strip. Since 2026-11-24 a card is a **body**
(damage, hits, speed, block, tags, tier, rarity, description) plus **rules** written in the game's one rule language. The
body says how hard and how fast it hits; the rules say what else it does on its own swing. Cards come from one catalog
(`GameData/Actions.json`, or a card set's copy), reach the hero through starting gear, rolled gear and skill nodes, and
are shown to the player through generated tooltips that follow one text style.

## Map

```mermaid
flowchart LR
    JSON["Actions.json<br/>or CardSets/id/Actions.json"] --> LOAD["ActionLoader<br/>spreadsheet rows"]
    ALIAS["ActionAliases.json<br/>+ built-in aliases"] --> LOAD
    LOAD --> DATA["ActionData"]
    DATA --> ACT["Action<br/>body + rules"]
    DATA --> POOL["GearActionPools<br/>who can roll it"]
    POOL --> GEAR["Items grant cards"]
    ACT --> STRIP["Combo strip"]
    ACT --> RULES["ActionRules<br/>card rules"]
    RULES --> VERBS["Verbs<br/>CASH, DETONATE, RELEASE, APPLY"]
    RULES --> GRANT["GRANT and cadence timing"]
    ACT --> TIP["Tooltips<br/>Does, Stats, Triggers"]
```

## Pages

| Page | Covers |
|---|---|
| [card-data-model.md](card-data-model.md) | Body fields, `ActionType`, tags and tag processors, the load path, rarity and tier, how cards reach the hero (gear pools, class tags, starters, skill nodes) |
| [card-sets.md](card-sets.md) | Card sets: what a set folder replaces or adds, aliases, the two sets in the repo, the build scripts |
| [verbs-and-cadence.md](verbs-and-cadence.md) | CASH / DETONATE / RELEASE / APPLY, CASH payouts, retired verbs, card cost, GRANT and the cadence timing engine |
| [card-text-and-tooltips.md](card-text-and-tooltips.md) | The card text style, how tooltips are built, rule describe text, the checks that keep text and rules in step |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-11-12 | Every rollable card is tagged to one class, one hybrid or neither (20 neutral) ([ACTION_CLASS_SORT_2026-11-12.md](../../ACTION_CLASS_SORT_2026-11-12.md)) |
| 2026-11-14 | Only weapons lean in-class when rolling a card: 70% own class (`lootSystem.itemGeneration.weaponActionClassShare`) |
| 2026-11-15 | Cadence timing: ACTION ×N spreads over the next N strip slots; slot / delay / shape / every options ([CADENCE_TIMING_2026-11-15.md](../../CADENCE_TIMING_2026-11-15.md)) |
| 2026-11-15 | Card descriptions state mechanics only: no starter / basic labels, no flavor |
| 2026-11-19 | Verbs trimmed to CASH IN and DETONATE (plus store-named cashes, RELEASE, APPLY); nine retired verbs load as their nearest card |
| 2026-11-24 | A card is a body plus rules; GRANT is the one timed-bonus verb ([CARD_RULES_PLAN_2026-11-23.md](../../CARD_RULES_PLAN_2026-11-23.md)) |
| 2026-11-27 | Card sets swap the catalog behind `DF_CARD_SET` ([CARD_REDESIGN_2026-11-27.md](../../CARD_REDESIGN_2026-11-27.md)) |
| 2026-11-29 | Ground-up content: 12 archetypes, each class's cards built on its three material branches ([GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md)) |
| 2026-11-30 | One card text grammar; every rule value appears on the card ([CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md)) |

## Code roots

| Path | Holds |
|---|---|
| `Code/Actions/Action.cs` | `Action`, `ActionType`, `TargetType`; property groups in `Code/Actions/Properties/` |
| `Code/Actions/Conditional/` | `ActionTriggerGate`, `RetriggerScheduler`, `StripMutationApplier`, `ActionTriggerOwnership` |
| `Code/Data/ActionLoader.cs`, `ActionData.cs`, `SpreadsheetToActionDataConverter.cs`, `ActionDataToActionMapper.cs` | the load path |
| `Code/Data/GearActionPools.cs`, `CardSet.cs`, `CadenceTiming.cs`, `GameDataTagHelper.cs` | pools, sets, timing, tags |
| `Code/Combat/Rules/ActionRules.cs` | card rules: parse, convert, dispatch |
| `Code/Combat/Verbs/` | `VerbPresets`, `CashPayout`, `FullestStore`, `ActionCost` |
| `Code/Combat/ActionMechanicTagProcessor.cs`, `ActionRollTagProcessor.cs` | tag-driven bonuses |
| `Code/UI/CombatActionStripBuilder.Tooltips.cs`, `Code/UI/HoverEffectCopy.cs` | card tooltips |

## Data roots

| File | Holds |
|---|---|
| `GameData/Actions.json` | the base catalog (221 rows) |
| `GameData/CardSets/<id>/` | card sets: `Actions.json`, `ActionAliases.json`, and optional trees, gear lines, enemy / room / dungeon rows, `rules-bot.json` |
| `GameData/ClassActions.json` | class-point unlocks of class cards (`ClassActionsUnlockConfig`) |
| `GameData/EnemyActions.json` | enemy mechanic kits that use cards ([../07-world/enemies.md](../07-world/enemies.md)) |
| `Documentation/groundup/*.json` | ground-up content drafts, built into a set by `Scripts/build-groundup-set.py` |

## Deep docs (L3)

- [CARD_RULES_PLAN_2026-11-23.md](../../CARD_RULES_PLAN_2026-11-23.md): moving every card effect into `rules`, and the measured semantics.
- [CARD_REDESIGN_2026-11-27.md](../../CARD_REDESIGN_2026-11-27.md): the 37-card redesign and why setups lose (§7c).
- [GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md): the archetype content.
- [CADENCE_TIMING_2026-11-15.md](../../CADENCE_TIMING_2026-11-15.md), [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md),
  [TAG_REGISTRY.md](../../TAG_REGISTRY.md), [ACTION_CLASS_SORT_2026-11-12.md](../../ACTION_CLASS_SORT_2026-11-12.md).
- [RULE_WIRING.md](../../RULE_WIRING.md) for the rule language cards are written in ([../03-rules/README.md](../03-rules/README.md)).
