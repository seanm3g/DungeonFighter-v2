[Codex](../README.md) › Items

# Items

Items are the hero's second axis of growth after levels. Every piece is rolled by one sequence from an item level. It
carries a material (which decides **when** its lines fire), a base modifier (which decides **what** happens), and rolled
lines whose count comes from rarity. Worn pieces join the hero's rule book, count toward material sets, add stats and
cards, and change what the next drops look like.

```mermaid
flowchart LR
    ASK["who asks:<br/>dungeon reward · trade-up ·<br/>new-game bonus · tools"] --> ROLL["item roll<br/>12 steps"]
    ROLL --> ITEM["item<br/>base · material · modifier · lines · cards"]
    ITEM --> REVEAL["loot reveal<br/>Equip / Keep"]
    REVEAL --> BAG["bag"]
    BAG --> EQ["equipped<br/>5 slots"]
    EQ --> RB[("rule book")]
    EQ --> SET["material sets"]
    EQ --> STAT["stats, strip cards"]
    EQ -.->|"DROP / LOOTLEVEL / FIND"| ROLL
    SAVE[("hero save")] -->|"brought up to current rules"| BAG
```

## Pages

| Page | Covers |
|---|---|
| [item-generation.md](item-generation.md) | the full 12-step roll: inputs, decisions, data, knobs, streams, roll-ups, influence, callers, worked example, after the drop |
| [base-modifiers-and-lines.md](base-modifiers-and-lines.md) | base modifiers (tiers 1–5), mod families and pools, suffix kinds, line templates, affix templates, animal packs, Commons |
| [affix-keywords.md](affix-keywords.md) | every tier keyword of every mod family (base data and card sets), Uncanny twins, how keywords make the item name |
| [materials-and-sets.md](materials-and-sets.md) | the 12 set materials and the class-less ones, material events, set counts, set bonuses, Leather, retired store names |
| [equipment-and-inventory.md](equipment-and-inventory.md) | the item record, slots, equipping, requirements, bag, trade-up, starter kit, loading old items, loot reveal, consumables |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-11-14 | Item level drives everything; rarity decides how many lines, not which; mods are families with tier ladders; material first; one roll sequence. |
| 2026-11-15 | Base modifiers are fixed per base, only values roll; three suffix kinds (descriptor, animal, poetic phrase); animal packs. |
| 2026-11-17 | A base modifier changes another system and never grants a % stat bonus. |
| 2026-11-18 | Items carry no trigger bundles; all item effects are rule lines. |
| 2026-11-29 | Materials are triggers: `ONMATERIAL` lines fire on the piece's material event; material currencies are off. |
| 2026-11-30 | Every item, Commons and starters included, carries its base modifier, and every modifier is an `ONMATERIAL` trigger. |
| 2026-12-02 | An item modifier's trigger reads as the piece's material ("Obsidian (every 2): 1 brittle on the target"). |
| 2026-12-03 | Material currencies removed; affix templates work on the material trigger only. |
| 2026-12-30 | Draft patch: no built-in base effects (`baseModifiers` false); a material trigger needs a material line to do anything. |
| 2026-12-30 | Draft patch: materials give no flat attribute (`materialStats` false) and matching sets give no speed, damage reduction or attribute (`materialSet*PerPiece` empty) or card (`materialSetCards` false); Doubled no longer rolls. |
| 2026-12-30 | New one-entry affix format `AffixMods.json`; first four: Bone armor per Bone piece (draft patch). |
| 2026-12-30 | Base stat affixes (draft patch): a neutral percent prefix (10-20% to 100-150%) and flat suffix (1-3 to 100-150 damage) replace Quality. |
| 2026-12-30 | Max life prefix (draft patch): neutral, armor pieces only, +5-10 at loot level 1 to +450-600 at 90. |
| 2026-12-30 | Max life percent suffix (draft patch): neutral, armor pieces only, +10-20% to +100-150%; replaces Vigor. |
| 2026-12-30 | Flat attribute suffixes (draft patch): neutral, all slots, ten rungs, STR / AGI / INT +1-3 to +42-55, TEC +1-2 to +20-25; replace the percent Might, Grace, Finesse, Wit. |
| 2026-12-30 | Draft patch: base armor gives no attributes (`baseAttributes` false); they come only from affixes. |
| 2026-12-30 | Draft patch: base armor attribute requirements cut to 60% (its own `Armor.json`); weapons unchanged. |
| 2026-12-30 | Bone block affix (draft patch): 2+ Bone worn, a hit that hurts gives 1d(1-4 x Bone worn) block, taken before armor, for one turn; several pieces roll together and only the highest stays. |
| 2026-12-30 | Actions unlocked by a skill tree no longer roll on items (`skillTreeActionsOnItems`, draft patch). |
| 2026-12-30 | Actions split by weapon type (`actionsByWeaponType`, draft patch): weapons roll own class, hybrid or neutral; armor neutral only. |
| 2026-12-30 | Draft patch: Leather triggers on a failed roll; its affix Luck n re-rolls n failed rolls a fight; all starting gear is Leather Luck 1. |
| 2026-12-30 | Draft patch: animals are boosts that roll after an item's lines: single +20% to its stat (+10% per other piece), double +40% to both (+20%). |
| 2026-12-30 | Draft patch: fixed affix slots per rarity (action, material, prefix, suffix, mechanic) from `AffixGroups.json`; Commons carry an action and a material affix. |

## Data sets owned

| Data set | Holds |
|---|---|
| Weapons (200 rows), Armor (209 rows) | bases: class, tier, ranges, slots, tags, requirements, `modifier` |
| ItemMods | 94 mod families with tier ladders |
| Modifications | 79 prefix line templates (rules, stat effects, DoTs, affix templates) |
| PrefixMaterialQuality | 18 material rows and 11 Quality rows |
| StatBonuses | suffix line templates |
| MaterialBuilds | 18 materials: class, trigger event, convert card |
| RarityTable, TierDistribution | rarity weights and line counts; tier odds per level |
| BaseModifiers | fallback modifier pools for a saved item whose base is gone; class tag lists |
| StartingGear, Consumables, Charms | starter fallback (empty), room-search consumables, charms (switched off) |
| Card set ItemMods / Modifications | a card set's extra families and templates (ground-up: 92) |
