[Codex](../README.md) › [Items](README.md) › Item generation

# Item generation

Every rolled item comes out of one pipeline, `ItemRoller`, in twelve steps from an item level to a named piece. Callers
(dungeon rewards, trade-up, the new-game bonus, tools) only pass constraints; nothing builds a random item another
way. This page is the summary; every step, request field and table is in
[ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md).

**Zoom out:** [Items](README.md) · **Zoom in:** [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md),
[ITEM_GENERATION_REDESIGN_2026-11-14.md](../../ITEM_GENERATION_REDESIGN_2026-11-14.md) · **Related:**
[base-modifiers-and-lines.md](base-modifiers-and-lines.md), [materials-and-sets.md](materials-and-sets.md),
[../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md), [../10-tools/labs.md](../10-tools/labs.md)

## Design intent

- **Item level drives everything**: tier odds, armor scaling, which mod tiers can roll. Over-levelled heroes get lower
  loot: loot level = dungeon level − (hero level − dungeon level).
- **Rarity decides how many lines, not which.** A line count from the rarity's min, plus an exploding chance per extra
  line, up to its max.
- **Mods are families with tiers** (Diablo 2 style): each tier has its own keyword, value range, item level and rarity cap.
- **Material first**: the material is picked before any line, because it decides when the piece's lines fire and which
  material-locked families can roll.
- **Everything rolled tilts what comes next** (influence), so a piece drifts toward a theme.
- **Class lean, not class lock**: 40% of drops come from the hero's classes; a weapon's material is its family's 90%
  of the time; any class wears anything.
- **Reproducible**: one item seed, one RNG stream per stage, so a change to one stage never shifts another's results.

## How it works

```mermaid
flowchart LR
    REQ["ItemRollRequest"] --> S1["1 item level<br/>+ roll-up"]
    S1 --> S2["2 slot<br/>weapon 4 : armor 1 each"]
    S2 --> S3["3 class<br/>40% hero's"]
    S3 --> S4["4 tier<br/>TierDistribution"]
    S4 --> S5["5 base<br/>catalog row"]
    S5 --> S6["6 rarity<br/>+ roll-up"]
    S6 --> S7["7 material"]
    S7 --> S8["8 base modifier<br/>+ influence"]
    S8 --> S9["9 line count<br/>+ suffixes"]
    S9 --> S10["10 weighted lines<br/>stat · material · action"]
    S10 --> S11["11 cards"]
    S11 --> S12["12 finish<br/>Common strip, name"]
```

| # | Step | Decides | Main default |
|---|---|---|---|
| 1 | Item level | loot level, then a roll-up | roll-up 10% per step, decay 0.5, max 5 |
| 2 | Slot | weapon or one armor slot | weapon 4, head / chest / legs / feet 1 (half of drops are weapons) |
| 3 | Class | which class's bases | 40% an even pick of the hero's class tags, else the other classes |
| 4 | Tier | 1–5 | L1 93% T1 / 7% T2; even at L12 |
| 5 | Base | catalog row (same tier and class, relaxed if none) | weapon damage in the row's range, 4% faster per tier; armor defense scaled by item level |
| 6 | Rarity | drop rarity, then a roll-up | Common 90%, Uncommon 8.5%, Rare 1.2%, Epic 0.25%, Legendary 0.05%, Mythic 0.005%; roll-up 2% per step |
| 7 | Material | the piece's material | weapon 90% its family; armor 50% its class's, else by rarity rank; DROP rules swap |
| 8 | Base modifier | the base's `ONMATERIAL` rule, values rolled | always present |
| 9 | Lines + suffixes | count; descriptor / animal / poetic suffix | Common 1–2, Uncommon 2–4, Rare 4–6, ..., Mythic 6–10 |
| 10 | Weighted lines | pool, family, tier, value per line | pools stat 50, material 25, action 15, mechanic 0 |
| 11 | Cards | the cards the piece grants | 1 guaranteed (0 on a Common); weapons 70% own-class cards |
| 12 | Finish | tags, requirements, Common rules, name | `[Uncanny] [prefix] [Material] Base [suffixes]` |

**Rarity has two readings.** The rolled-up rarity (`Item.Rarity`) sets line count, suffix kinds, name, Common rules and
the armor material pool; the drop rarity (`Item.DropRarity`) sets which mod tiers can roll (`maxRarity` gates).

**Influence.** Tokens from the base modifier, base, slot event family and material start a set; each line and card adds
its tags. A pick's weight × `min(influenceCap, 1 + influenceAffinity × matching tags)` (cap 3, affinity 0.5).

**Every decision is recorded** in an `ItemRollSpec` (`LootGenerator.Roll(request, out spec)`), read by the Item
Generation lab, `LootStatsRunner` and `ItemRollerTests`.

**Callers**

| Caller | Entry | Pins |
|---|---|---|
| Dungeon reward (`RewardManager`) | `LootGenerator.GenerateLoot(heroLevel, dungeonLevel, hero, theme)` | none |
| New-game bonus armor (`GameInitializer`, only with `FirstSixtySeconds.RandomStartingArmor`) | `GenerateNewGameBonusLoot(hero)` | dungeon level 1, armor, no starters |
| Trade-up | `GenerateTradeUp(tier, ilvl, weapon, rarity, hero)` | item level, tier, rarity, slot kind; no roll-ups |
| Labs, MCP, sims | `Roll(request)` | anything; `ForcedMaterial` / `ForcedAffix` |

Not rolled: starter gear and Action Lab pieces are built from their catalog row and only get the base modifier
([equipment-and-inventory.md](equipment-and-inventory.md)).

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/ItemGeneration/ItemRoller.cs` | the whole sequence; `Stream(seed, stage)` |
| `Code/Data/ItemGeneration/ItemRollRequest.cs` | request fields and the `ItemRollSpec` record |
| `Code/Data/LootGenerator.cs` | entry points |
| `Code/Data/LootTierCalculator.cs` | step 4 |
| `Code/Data/LootContext.cs` | hero class tags, DROP rules |
| `Code/Data/ItemMaterialRules.cs`, `Code/Data/LootBonusApplier.cs` | material families, applying the material prefix |
| `Code/Data/ItemGeneration/BaseModifierRoller.cs` | step 8 |
| `Code/Data/ItemGeneration/ItemModTable.cs` | ItemMods.json families, tiers, pools, suffix kinds |
| `Code/Items/CommonItemRules.cs` | step 12 Common strip (also on load) |
| `Code/Data/ItemGenerator.cs` (`ComposeRolledItemName`) | the name |
| `Code/Config/Items/ItemGenerationConfig.cs` | every knob |

**Extension points.** A new constraint is a new `ItemRollRequest` field read by one step, not a new pipeline. A new
roll gets its own stream name so seeded runs stay comparable. New families go in ItemMods.json via
`Scripts/build-item-mods.py` ([base-modifiers-and-lines.md](base-modifiers-and-lines.md)).

## Data and knobs

All under `lootSystem.itemGeneration` (defaults in `ItemGenerationConfig`; the active patch matches them):

| Knob | Default | Step |
|---|---|---|
| `slotWeights` | weapon 4, armor 1 each | 2 |
| `heroClassShare` | 0.40 | 3 |
| `weaponSpeedPerTier`, `attributePerItemLevel` | 0.04, 0.02 | 5 |
| `itemLevelRollUp` / `rarityRollUp` / `tierRollUp` | 10%·0.5·5 / 2%·1.0·5 / 8%·0.5·2 | 1 / 6 / 10 |
| `magicFindRollUpScale` | 1.0 | roll-ups |
| `weaponClassMaterialShare`, `armorClassMaterialShare` | 0.9, 0.5 | 7 |
| `guaranteedActionLines`, `weaponActionClassShare` | 1, 0.7 | 9, 11 |
| `suffixKinds`, `poeticSuffixChance` | Common common; Uncommon uncommon; Rare / Epic rare; Legendary uncommon + rare; Mythic all; 0 | 9 |
| `poolWeights` | stat 50, material 25, action 15, mechanic 0 | 10 |
| `influenceAffinity`, `influenceCap` | 0.5, 3.0 | 8–11 |
| `hybridPartShare` | 0.6 | 10 |
| `commonsArePlain` | true | 12, load |

Rarity weights: `itemAffixByRarity.rarityWeights` (else RarityTable.json `Weight`). Data files: Weapons.json,
Armor.json, TierDistribution.json, RarityTable.json, ItemMods.json, Modifications.json, PrefixMaterialQuality.json,
StatBonuses.json, MaterialBuilds.json, Actions.json.

## Connections

- Reads: the hero's class tags and worn DROP / LOOTLEVEL / FIND rules ([attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md)), gear-rollable cards ([../04-cards/card-data-model.md](../04-cards/card-data-model.md)).
- Read by: dungeon rewards ([../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md)), the loot reveal and bag
  ([equipment-and-inventory.md](equipment-and-inventory.md)), sims and the Item Generation lab
  ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md), [../10-tools/labs.md](../10-tools/labs.md)).

## Loose ends

ITEM_GENERATION_WIRING.md §8 lists the known ones (stale `CommonsArePlain` and `ArmorData.Modifier` comments, `DROP Bone`
doing nothing, unread `DungeonTheme`). Found while writing this page:

- The wiring doc says material rows are Modifications.json rows; they live in `PrefixMaterialQuality.json` (18
  MATERIAL rows), which the loot cache loads with Modifications.json. Wood and Cloth are Common rank too, so the
  Common armor pool holds 15 materials, not 12 + Stone.
- The wiring doc says the ground-up set adds "92 material-locked prefix families"; 78 are material-locked, 14 are
  mechanic-pool rule families. Of those, 13 are prefixes (Steady, Deep, Last Breath, Unwavering, Tactician's,
  Vampiric (ground-up), ...): the mechanic pool weight is 0 and only suffixes reach it, so they never roll.
- `ItemRarity` (the enum in `Item.cs`) stops at Legendary; items carry rarity as a string, so Mythic works, but code
  that parses into the enum cannot represent it.
