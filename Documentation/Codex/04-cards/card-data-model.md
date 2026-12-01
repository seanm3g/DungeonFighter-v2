[Codex](../README.md) › [Cards](README.md) › Card data model

# Card data model

A card is one row of the action catalog. Its body (damage, hits, speed, block) decides the raw swing; its tags route it
to pools, give small built-in bonuses and feed rule conditions; its rules carry every other effect. This page is the row,
the object it loads into, and the ways a card reaches the hero's strip.

**Zoom out:** [Cards](README.md) · **Zoom in:** [CARD_RULES_PLAN_2026-11-23.md](../../CARD_RULES_PLAN_2026-11-23.md), [ACTION_CLASS_SORT_2026-11-12.md](../../ACTION_CLASS_SORT_2026-11-12.md), [TAG_REGISTRY.md](../../TAG_REGISTRY.md) · **Related:** [card-sets.md](card-sets.md), [verbs-and-cadence.md](verbs-and-cadence.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md), [../06-items/item-generation.md](../06-items/item-generation.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **A card is a body plus rules** (2026-11-24). Every effect beyond the swing itself is a rule line on the card, in the
  same grammar items and skills use. The old effect columns (verb, trigger bundles, attack-bonus JSON, stat columns, status
  flags, scale columns) were converted to rules by `Scripts/convert-card-rules.py`.
- **Card rules fire only on the card's own swing**, plus its ONMISS / ONCRITICALMISS lines when you miss while it is up
  ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- **Every rollable card belongs to one class, one hybrid or neither** (2026-11-12), by tags. A hero's in-class pool is
  its class, the three hybrids that include it, and the neutral cards.
- **Rarer cards drop less**: each rarity step halves the gear-roll weight.
- **Descriptions state mechanics only** (2026-11-15): no "starter" / "basic" labels, no flavor; every rule value appears
  ([card-text-and-tooltips.md](card-text-and-tooltips.md)).
- **Enemies swing the same cards** (the mirror, 2026-11-27): enemy kits name cards; `enemy`-tagged rows are enemy-only.

## How it works

### The row (`Actions.json`, spreadsheet format)

| Field | Meaning | Example |
|---|---|---|
| `action` | name, the card's id (case-insensitive) | `CRUSH` |
| `damage` | damage multiplier of the swing | `100%` |
| `numberOfHits` | hits per swing (1 when blank) | `1` |
| `speed` | action length; higher = slower (1.0 when blank) | `1.00` |
| `block` | standing Defense stance after the swing, percent points: 0 aggressive, 100 neutral, 180 defensive (`StandingBlock`) | `100` |
| `dps` | display only (damage / speed) | `100%` |
| `tags` | comma list: pool gates, class / hybrid, roles, mechanic and roll tags | `class, barbarian, mace, payoff` |
| `tier` | 1–3; with `GameSettings.ActionsActiveSetMaxTier` set, cards above it are hidden (`ActionSetVisibility`) | `1` |
| `rarity` | COMMON / UNCOMMON / RARE / EPIC / LEGENDARY; sets gear-roll weight | `COMMON` |
| `rules` | `;`-separated rule lines; a line with no event is ONCONNECT | `-> APPLY stagger 1; IF SLOTSLEFT=0 -> APPLY stagger 2` |
| `description` | player text | `Stagger 1. Close: Stagger 3 instead.` |
| `cost` | `HP n`: pay n% max HP on resolve | `HP 5` |
| `opener`, `finisher`, `target` | body flags: strip routing, self-target | `true`, `self` |
| `cadenceBundlesJson` | legacy timing bundles; 3 base cards left (LUCK, UNLUCK, EXPLODING DICE) | |

The base catalog has 221 rows: 171 carry `rules`; 101 class cards, 61 hybrid, 25 neutral rollable, 18 material converts,
13 starter / unique, 3 enemy-only.

### Type and target

`ActionType` (Attack, Heal, Buff, Debuff, Interact, Move, UseItem, Spell) is not written in the row: the converter infers
Heal / Buff / Debuff / Attack from the row's heal and status fields and its damage (`DetermineActionType`); nearly every
card is Attack. `TargetType` is SingleTarget unless `target` says otherwise.

### Tags

| Layer | Tags | Effect |
|---|---|---|
| Pool gates | `class`, `action`, `item`, `weapon`, `unique`, `starter`, `enemy`, `environment`, `reserve_pool` | `enemy` / `environment` never go on hero gear (`GameDataTagHelper.IsGrantableOnHeroGear`); `reserve_pool` stays out of weighted picks |
| Class and hybrid | `barbarian`, `warrior`, `rogue`, `wizard`, weapon tags `mace`, `sword`, `dagger`, `wand`; hybrids `hybrid, <name>, <classA>, <classB>` | gear pools, `CLASS` conditions, `PER TAGS <class>` |
| Starters | `startingweapon`, `weapon_basic`, `required` | starting weapon's cards; never rolled on gear |
| Roles | `setup`, `payoff`, `engine`, `core`, archetype names (`wrath`, `weave`, ...), `opener`, `finisher` | rule conditions (`TAG`, `PREV`, `NEXT`, `IFTAG`, `PERTAG`) |
| Mechanic tags | `swift` (+10% speed), `bludgeon` (+15% damage), `focus` (+10% AMP), `insight` (+2 accuracy) | queued on the next roll after a hit, unless the card GRANTs that stat itself (`ActionMechanicTagProcessor`) |
| Roll tags | `confidence` (crit-miss −2), `footwork` (hit −2), `target` (combo −2), `aim` (crit −2) | threshold shifts on this roll (`ActionRollTagProcessor`) |

### How a card reaches the hero

```mermaid
flowchart TD
    CAT["Catalog<br/>ActionLoader"] --> START["Starting weapon<br/>startingweapon tag"]
    CAT --> GEAR["Rolled gear<br/>ItemRoller.RollAction"]
    CAT --> NODE["Skill node<br/>unlockActionName"]
    CAT --> CLS["Class unlocks<br/>ClassActions.json"]
    CAT --> SET["Material set convert<br/>MaterialBuilds convertAction"]
    START --> STRIP["Action pool and strip"]
    GEAR --> STRIP
    NODE --> STRIP
    CLS --> STRIP
    SET --> STRIP
```

**Gear rolls** (`ItemRoller.RollAction`): candidates are the active set's cards that are grantable on hero gear and pass
`GearActionPools.CanRollOnGear` (no starters, `unique` rows or set converts). A weapon draws from its own class's cards
70% of the time (`weaponActionClassShare` 0.7), else from the rest; other slots draw from the whole pool. Each pick is
weighted by rarity (unmarked / Common 32, Uncommon 16, Rare 8, Epic 4, Legendary 2, else 1; `LootDataCache.RarityToWeight`)
times the item's influence tilt. Details: [../06-items/item-generation.md](../06-items/item-generation.md).

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/ActionLoader.cs` | loads the active catalog (`CardSet.ActionsPath()` or `GameData/Actions.json`), detects spreadsheet format, keeps the last row on duplicate names, registers name aliases, `GetAction`, `GetActionData`, `GetActiveSetActionData` |
| `Code/Data/SpreadsheetActionJson*.cs`, `SpreadsheetToActionDataConverter.cs` | the row DTO and its conversion to `ActionData` (body, tags, type, cadence blocks, mechanics) |
| `Code/Data/ActionData.cs` | loader-side record (body, `Rules`, `Cost`, `Verb`, legacy columns) read by bots and pricing |
| `Code/Data/ActionDataToActionMapper.cs` | `ActionData` → runtime `Action` |
| `Code/Actions/Action.cs` | runtime card: body, `Rules`, `Cost`, `Tags`, `RollMods`, `Triggers`, `ComboRouting`, `Advanced` |
| `Code/Data/GearActionPools.cs` | class / hybrid / neutral / basic classification, `CanRollOnGear`, `IsClassAction`, `IsInClassPool` |
| `Code/Data/GameDataTagHelper.cs`, `Code/World/Tags/TagDefinitions.cs` | tag normalising, pool gates, the tag registry |
| `Code/Combat/ActionMechanicTagProcessor.cs`, `ActionRollTagProcessor.cs` | tag bonuses |
| `Code/Config/ClassActionsUnlockConfig.cs`, `Code/Entity/Managers/ClassActionManager.cs` | class-point and skill-node card unlocks |
| `Code/Data/LootActionSelector.cs` | starting weapon cards (`GetStartingWeaponActions`) |
| `Code/Combat/Rules/ActionRules.cs` | a card's rules: written lines, legacy bundle conversion (`Convert`), the APPLY verb column (`FromVerb`) |

**Extension point: a new card.** Add a row (base catalog or a set's), tag it to one class / hybrid or leave it neutral,
write its rules and a description in the card text style, then run `DF.exe RULELINT` and `DF.exe CARDSNAP --card NAME`.

## Data and knobs

| Knob | Default | Effect |
|---|---|---|
| `lootSystem.itemGeneration.weaponActionClassShare` | 0.7 | weapon card from own class |
| `combatBalance.actionMechanics.swiftSpeedPercent` | 10 | `swift` tag bonus |
| `combatBalance.actionMechanics.bludgeonDamagePercent` | 15 | `bludgeon` tag bonus |
| `GameSettings.ActionsActiveSetMaxTier` | null (all) | hide cards above a tier |

Files: `GameData/Actions.json`, `GameData/ClassActions.json` (tier, `classKey`, `actionName`, `minClassPoints`),
`GameData/MaterialBuilds.json` (`convertAction`), `GameData/SkillTrees.json` (`unlockActionName`).

## Connections

- Where a card swings and how its slot is chosen: [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
  [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).
- Its rules: [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md); its verbs and grants: [verbs-and-cadence.md](verbs-and-cadence.md).
- Gear that grants cards: [../06-items/item-generation.md](../06-items/item-generation.md),
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md); skill nodes that add cards:
  [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md).
- The sheet round-trip (RULES column): [../09-data-and-config/content-pipeline.md](../09-data-and-config/content-pipeline.md).

## Loose ends

- CLAUDE.md says actions load from `GameData/ActionTables.json`. They load from `GameData/Actions.json`;
  `ActionTables.json` is read only by `LootActionSelector.SelectWeaponAction` / `SelectRandomActionFromAnyTable`, which
  nothing in the game calls. The file looks dead.
- `Code/Data/ActionModel/` (`ActionModel`, `ActionModelConverter`) is a draft schema "not wired into runtime".
- `GearActionPools.IsInClassPool` still says "the hero's 95% pool" (the 2026-11-12 proposal); since 2026-11-14 only
  weapons lean in-class, at 70%. The bot's `ItemValueModel` still uses it for scoring.
- `ActionData` / `Action` still carry the full legacy column set (status flags, stat mods, scale columns, `Verb`); the
  base data no longer fills most of them. Deleting them is phase 5 of the card rules plan, not done.
- `ClassActions.json` and the built-in defaults name different cards (EXTRA EFFORT vs FOLLOW THROUGH); the file wins when present.
