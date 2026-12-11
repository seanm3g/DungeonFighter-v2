[Codex](../README.md) › [Data and config](README.md) › GameData catalog

# GameData catalog

Every data set the game reads or writes: what it holds (its fields), which codex page owns its meaning, and how it is
produced: authored by hand (or in Settings), synced with the shared spreadsheet, generated from design tables, local to
one machine, or runtime output. Content moves to the rewrite as these data sets; their fields are the contract.

**Zoom out:** [Data and config](README.md) · **Related:** [content-pipeline.md](content-pipeline.md), [configuration-and-patches.md](configuration-and-patches.md), [card-data-model.md](../04-cards/card-data-model.md), [item-generation.md](../06-items/item-generation.md), [rule-anatomy.md](../03-rules/rule-anatomy.md)

## Design intent

- Content is data. Cards, items, mods, enemies, rooms, dungeons, skill trees and flavor text are data sets; the game
  holds only the rules that read them.
- One data set, one meaning: each set's fields are explained on one owner page.
- Shared content is versioned; personal and run data is local. Saves, logs, tool runs, the active-patch choice, player
  settings and credentials never leave the machine.
- A generated set is rebuilt from its sources, not hand-patched.
- Every `rules`, `crossWire` and `modifier` field is written in the one rule language
  ([rule-anatomy.md](../03-rules/rule-anatomy.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md)).

## How it works

All sets live under one data root (the project's data folder, or `DF_GAMEDATA_DIR`). Each set loads once on first use
and is cached; a sheet pull or a Settings save drops the cache so the next use rereads it. A card set
(`DF_CARD_SET` / `cardSet` / the shipped default `groundup-2026-11-29`) replaces Actions and SkillTrees and adds to Modifications, ItemMods, EnemyPrefixes,
RoomAffixes and EnemyAffixes; its manifest may also replace any other base set whole, and every loader then reads the
set's copy (the minimal set replaces the world, enemy and item sets; [card-sets.md](../04-cards/card-sets.md)).

Source key: **authored** = hand or Settings; **sheet** = also written by a spreadsheet pull; **generated** = rebuilt by
a content generator; **local** = per machine, not shared; **runtime** = written by the game or tools.

### Cards and actions

| Data set | Rows | Fields | Owner | Source |
|---|---|---|---|---|
| Actions | 221 | `action` (name), `damage`, `numberOfHits`, `speed`, `block`, `dps`, `tier`, `rarity`, `tags`, `target`, `opener`, `finisher`, `cost`, `rules`, `cadenceBundlesJson`, `description` | [card-data-model.md](../04-cards/card-data-model.md) | authored, sheet (ACTIONS) |
| ActionTables | 4 classes | per class: `weaponType`, `actions` [{name, weight}] (starter action tables) | [attributes-and-classes.md](../05-heroes/attributes-and-classes.md) | authored |
| ClassActions | 131 | `classKey`, `tier`, `actionName`, `minClassPoints` (class-path unlocks) | [attributes-and-classes.md](../05-heroes/attributes-and-classes.md) | sheet (CLASS ACTIONS) |
| EnemyActions | 15 templates, 232 aliases | template: `action`, `damage`, `numberOfHits`, `speed`, `block`, `tier`, `tags`, status levers (`expose`, `weaken`, `slow`, `harden`, `pierce`, `lifesteal`, ...); aliases: flavor name → template | [enemies.md](../07-world/enemies.md) | authored |
| EnvironmentalActions | 30 | `id`, `name`, `theme`, `roomType`, `type`, `damageMultiplier`, `length`, `causes*` (stun, bleed, weaken, slow, poison, burn, acid), `poisonPercent`, `description` | [environment-and-travel.md](../07-world/environment-and-travel.md) | authored |
| Card set `redesign-2026-11-27` | 42 cards | Actions, ActionAliases (retired name → set card), item lines, bot card lists | [card-sets.md](../04-cards/card-sets.md) | generated (from the redesign card tables) |
| Card set `groundup-2026-11-29` | 89 cards | Actions, ActionAliases, SkillTrees, Modifications, ItemMods, EnemyAffixes, EnemyPrefixes, RoomAffixes, bot lists | [card-sets.md](../04-cards/card-sets.md) | authored (first generated from the ground-up drafts; hand-edited since 2026-12-03); the shipped default set |

### Heroes and skills

| Data set | Rows | Fields | Owner | Source |
|---|---|---|---|---|
| SkillTrees | 10 trees | tree: `classKey`, `title`, `weapon`, `stat`, `identity`, `parents`, `nodes` (`id`, `name`, `branch`, `tier`, `type`, `cost`, `maxRank`, `requires`, `excludes`, `effect`, `payoff`, `customEffectId`, `crossWire` rule or `unlockActionName`, `power`, `sharedWith`, `persist`, `damageModPerRank`) | [skill-trees.md](../05-heroes/skill-trees.md) | authored, sheet (Class Upgrades) |
| Conversions | 5 | `id`, `owner` (skill effect), `phase`, `label`, `requires`, `produce`, `consume`, `chance`, `repeatOnCrit`, `produceOnCrit` | [skill-trees.md](../05-heroes/skill-trees.md) | authored |
| StatusAffinities | 21 | `tag`, `status`, `multiplier` (immunity 0, resistance, weakness), `note` | [statuses-and-stores.md](../02-combat/statuses-and-stores.md) | authored |

### Items and loot

| Data set | Rows | Fields | Owner | Source |
|---|---|---|---|---|
| Weapons | 200 | `name`, `type`, `class`, `tier`, `damageMin` / `damageMax`, `attackSpeed`, `attributeRequirements`, `tags`, `extraActionSlots(Min/Max)`, `modifier` | [item-generation.md](../06-items/item-generation.md) | authored + generated columns (`class`, damage range, `modifier`), sheet (WEAPONS) |
| Armor | 209 | `name`, `slot`, `class`, `tier`, `defenseMin` / `defenseMax`, attribute and roll bonuses, `attributeRequirements`, `tags`, `extraActionSlots(Min/Max)`, `modifier` | [item-generation.md](../06-items/item-generation.md) | authored + generated columns, sheet (ARMOR) |
| BaseModifiers | — | class tag lists, fallback modifier pools for old saves | [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md) | authored |
| ItemMods | 94 families | `family`, `pool`, `affix`, `kind`, `suffixKind`, `weight`, `tags`, `slots`, `materials` (optional), `integer`, `template`, `statType`, `parts`, `description`, `tiers` [`keyword`, `min`, `max`, `level`, `weight`, `maxRarity`] (884 tiers) | [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md) | generated, then hand-edited (base-modifier rebuilds keep it) |
| Modifications | 79 | `Name`, `ItemRank`, `prefixCategory`, `Effect` (incl. affix templates LISTEN, TUNE, STORECOND, COUNTSDOUBLE, OPENER, FINISHER, BLOODPRICE, RULE), `MinValue` / `MaxValue`, `Weight`, `crossWire`, `Pool`, `attributeRequirements`, `Description` | [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md) | authored, sheet (PREFIX) |
| PrefixMaterialQuality | 29 | quality and material prefixes: `Name`, `ItemRank`, `prefixCategory`, `Effect`, value range, `Description` | [materials-and-sets.md](../06-items/materials-and-sets.md) | sheet (PREFIX, split off) |
| StatBonuses | 164 | stat and animal suffixes: `Name`, `StatType`, `Value`, `Rarity`, `ItemRank`, `Mechanics`, `triggerName(s)`, `tags`, `Requirements`, `Weight` | [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md) | sheet (SUFFIXES); a source for generated ItemMods |
| RarityTable | 6 | `Name`, `Weight`, `MinLevel`, `MinLines`, `MaxLines`, `Explode` | [item-generation.md](../06-items/item-generation.md) | generated columns |
| TierDistribution | 100 | `Level`, `Tier1`…`Tier5` (tier odds by level) | [item-generation.md](../06-items/item-generation.md) | authored |
| MaterialBuilds | 18 | `material`, `class`, `synthesis`, `convertAction`, `feed`, `stack2` / `stack3` / `stack5` (set tiers) | [materials-and-sets.md](../06-items/materials-and-sets.md) | sheet (MATERIAL BUILDS), Settings |
| Charms | 3 | `name`, `layer`, `amplifyMint`, `amplifyConvert`, `amplifyClassDefense`, `amplifyClassTagDamage`, `amplifyAnimalLadder`, `unlockAnimalAction`, `rarity`, `tags` | [equipment-and-inventory.md](../06-items/equipment-and-inventory.md) | sheet (CHARMS) |
| StartingGear | — | fallback starter armor list (empty: starters come from catalog rows tagged `starter`) | [equipment-and-inventory.md](../06-items/equipment-and-inventory.md) | authored |

### World

| Data set | Rows | Fields | Owner | Source |
|---|---|---|---|---|
| Enemies | 128 | `name`, `region`, `biome`, `location`, `rarity`, `archetype`, `baseAttributes`, `growthPerLevel`, `healthPercent`, `healthGrowthPercent`, `tempo`, `kit`, `actions`, `packSize`, `isLiving`, `tags`, `description` | [enemies.md](../07-world/enemies.md) | sheet (ENEMIES) |
| EnemyPrefixes | 15 prefixes | `roomRoll`, `bossPrefix`; prefix: `name`, `weight`, `tags`, `effects`, `requiresTags`, `excludesTags`, `minLevel`, `bossOnly`, `rules`, `description` | [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md) | authored |
| EnemyAffixes | 4 families, 12 dungeons | `wander`; `regionFamilies` (theme, name, lever, status, `valuePerRank`, `chancePerRank`, rules); `dungeons` (theme, region, material, signature kit, affix, demon, `heroRules`); `demon` config | [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md) | authored |
| RoomAffixes | 10 affixes, 4 terrains | `rollChance`, `maxEnemies`, `elementStatus`, `terrain`; affix: `name`, `weight`, hazard damage / targets / status, `extraHazardActs`, `extraEnemies`, `enemyStartStatus` / `Stacks`, `prefixChanceMultiplier`, `forceDungeonAffix`, `enemyRules`, `heroRules` | [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md) | authored |
| Rooms | 116 | `region`, `biome`, `location`, `description`, `actions`, `enemies`, `tags`, `unstableThresholdMod` | [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md) | sheet (ENVIRONMENTS) |
| Dungeons | 15 | `name`, `theme`, `region`, `minLevel`, `maxLevel`, `possibleEnemies` | [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md) | sheet (DUNGEONS) |
| Regions | 20 | `id`, `displayName`, `theme`, `description`, `minLevel`, `maxLevel`, `mapX`, `mapY`, `linkedDungeonThemes` | [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md) | authored |
| TravelEvents | 100 | `id`, `outcome`, `title`, `narrative`, `progressDelta`, `damage`, `heal`, `xp`, `grantsLoot` | [environment-and-travel.md](../07-world/environment-and-travel.md) | authored |
| Consumables | 21 | `displayName`, `internalKind`, `effect`, `potency` (room-search finds) | [environment-and-travel.md](../07-world/environment-and-travel.md) | sheet (CONSUMABLES) |
| FlavorText | — | `names`, `items`, `environments`, `classQualifiers`, `combatNarratives` (43 banks incl. `sequence*`, `victoryLimerick`), `forms`, `categories` | [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md) | authored (Settings → Flavor Text); pushed to the sheet, never pulled |

### UI, art and audio

| Data set | Holds | Owner | Source |
|---|---|---|---|
| ColorConfiguration (+ ColorCodes, ColorTemplates, KeywordColorGroups, ColorPalette) | codes, palette, templates, keyword groups, dungeon theme colors, patterns | [color-and-text.md](../08-ui/color-and-text.md) | authored, Settings → Appearance |
| UIConfiguration | display toggles, blank-line rules, padding, brightness mask, effects, video overlay, backdrops, text animation presets | [color-and-text.md](../08-ui/color-and-text.md) | authored, Settings |
| TextDelayConfig | message-type delays, combat delays, chunked reveal, reveal rhythm, menu and travel pacing | [combat-display.md](../08-ui/combat-display.md) | authored, Settings → Text & Animation |
| TitleAnimationConfig | title animation frames and palette | [screens-and-input.md](../08-ui/screens-and-input.md) | authored |
| Status icons | 50 one-color icons, one per status | [combat-display.md](../08-ui/combat-display.md) | art |
| Room backdrops | 248 images, several per room location | [screens-and-input.md](../08-ui/screens-and-input.md) | art |
| Item art | per-material atlases + index, hero figure parts per material (18) | [screens-and-input.md](../08-ui/screens-and-input.md) | art |
| ActionArt | one painting per action (hero, enemy and hazard), named by the action name lowercased with spaces as underscores | [combat-display.md](../08-ui/combat-display.md#strip-and-cards) | art (packed from an external art set) |
| Video | narrative overlay video, emphasis explosion animation | [combat-display.md](../08-ui/combat-display.md) | art |
| Music and SFX | 8 music tracks, 33 SFX (combo step and finisher jingles rise a major scale) | [screens-and-input.md](../08-ui/screens-and-input.md) | authored; finisher jingles generated from the step sample |

### Configuration and tools

| Data set | Holds | Owner | Source |
|---|---|---|---|
| Balance patches | 32 config sections, optional `base` | [configuration-and-patches.md](configuration-and-patches.md) | runtime (balance tools), shared when committed |
| Audio patches | `cueMap`, `stateMusicMap` | [configuration-and-patches.md](configuration-and-patches.md) | `default` shared; others local |
| Patch profile | active balance and audio patch | [configuration-and-patches.md](configuration-and-patches.md) | local |
| Shipped defaults | first-run patch names, default card set | [configuration-and-patches.md](configuration-and-patches.md) | authored |
| Player settings | game, audio, font, OpenAI preferences (holds an API key) | [configuration-and-patches.md](configuration-and-patches.md) | local |
| Sheet links | per-tab spreadsheet URLs, edit URL | [content-pipeline.md](content-pipeline.md) | authored |
| Sheet push settings | spreadsheet id, tab names, per-tab push flags, OAuth paths | [content-pipeline.md](content-pipeline.md) | local (a template is shared) |
| OAuth token store, client secrets | spreadsheet credentials | [content-pipeline.md](content-pipeline.md) | local, secret |
| Tuning profiles | `balance-targets` (clear-rate and fight-length anchors), `build-ladders`, `hybrid-ladders`, `rules-bot`, `synergy-bot`, `skill-tree-templates` | [balance-pipeline.md](../10-tools/balance-pipeline.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md) | authored; `rules-bot` generated from smart-bot runs |
| Tuning runs | scan, solve and check results | [balance-pipeline.md](../10-tools/balance-pipeline.md) | runtime, local |
| Lab snapshots | saved lab heroes | [simulation-and-bots.md](../10-tools/simulation-and-bots.md) | runtime |

### Saves and run output

| Data set | Holds | Owner | Source |
|---|---|---|---|
| Hero saves | one record per hero, named by first name, last name, level and a short hash; a live and a dead variant, with a backup copy | [progression-and-saves.md](../01-game-flow/progression-and-saves.md) | runtime, local |
| Fighter history | fallen fighters and all-time bests | [progression-and-saves.md](../01-game-flow/progression-and-saves.md) | runtime, local |
| Combat scene records | one record per saved fight (right-click on the log, developer build), live feed mirror | [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md) | runtime, local |
| Launch metrics, startup timing, settings trace | timings and logs | — | runtime, local |

## System flow

| Owns | Lifetime |
|---|---|
| each loaded data set | cached for the process; dropped after a pull or a Settings save |
| card-set overlay | process; follows `DF_CARD_SET` / `cardSet` at load |

Reads: the data root, the active card set. Produces: content for every system. Writes (by other systems): saves,
history, combat records, tool runs, patches, Settings edits, sheet pulls, generators.

```mermaid
flowchart LR
    SHEET["Spreadsheet"] -->|"pull"| CONTENT[("Content sets")]
    GEN["Generators"] --> CONTENT
    GEN --> SETS[("Card sets")]
    EDIT["Settings editors"] --> CONTENT
    CONTENT --> GAME["Game systems"]
    SETS -->|"active set"| GAME
    PATCH[("Balance patch")] --> GAME
    GAME --> SAVES[("Saves, history,<br/>combat records")]
    TOOLS["Balance tools"] --> RUNS[("Tuning runs,<br/>patches")]
```

## Data and knobs

The tables above are the data. The knobs beside them (`lootSystem.itemGeneration.*`, curves, `combat.*`) are in the
balance patch: [configuration-and-patches.md](configuration-and-patches.md).

## Connections

- How sets are produced: [content-pipeline.md](content-pipeline.md).
- Field meanings: the owner pages above; the rule fields: [rule-anatomy.md](../03-rules/rule-anatomy.md),
  [owners-and-rule-book.md](../03-rules/owners-and-rule-book.md).
