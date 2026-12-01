[Codex](../README.md) › [Items](README.md) › Base modifiers and lines

# Base modifiers and lines

What an item says. Every piece has one **base modifier**, fixed by its base and written as a rule on the piece's
material trigger, plus a number of **rolled lines** drawn from mod families in ItemMods.json: stat prefixes and
suffixes, rule lines, affix templates and extra cards. Lines are the rule language's item owner: a worn piece's
modifier and rule lines join the hero's rule book in slot order.

**Zoom out:** [Items](README.md) · **Zoom in:** [BASE_MODIFIERS_2026-11-17.md](../../BASE_MODIFIERS_2026-11-17.md),
[AFFIX_PASS_2026-11-15.md](../../AFFIX_PASS_2026-11-15.md), [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md)
(steps 8–12) · **Related:** [item-generation.md](item-generation.md), [materials-and-sets.md](materials-and-sets.md),
[../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md)

## Design intent

- **The base says what, the material says when** (2026-11-30): every base modifier is an `ONMATERIAL` trigger, and the
  piece's material decides the event ([materials-and-sets.md](materials-and-sets.md)).
- A base modifier changes or enhances another system (a status, a resource, a condition, a skill node, the set count,
  a rule) and never grants a % stat bonus (2026-11-17; `SynergyPassTests` fails a catalog modifier that does).
- Every item carries its modifier, Commons and starters included (2026-11-30). A Common is stats, a material and its
  modifier: no cards (starters keep theirs) and no mechanic prefixes.
- Base modifiers grow in complexity with tier, not in size.
- Stat lines are one per body stat per item; a suffix never repeats a prefix's stat.
- Express new content with existing verbs and events first (minimize new mechanics).

## How it works

### Base modifiers

Each catalog row has a `modifier` (Weapons.json / Armor.json, written by `Scripts/build-item-mods.py --modifiers-only`).
`BaseModifierRoller.FromCatalog` turns each `{lo-hi}` into a whole number; the text never changes. The result is
`Item.ImplicitRule`, the piece's first rule. All 409 catalog rows are `ONMATERIAL` lines.

| Tier | Shape | Example (Mace bases) |
|---|---|---|
| 1 | one status or resource, every 2–3 | Bludgeon `ONMATERIAL EVERY 2 -> APPLY stagger 1` |
| 2 | a condition | Breaker `ONMATERIAL IF harden>=2 -> APPLY brittle 1` |
| 3 | skill tree / set / store | Battle Flail `ONMATERIAL ONCE -> RANK b-bruiser 1`; Doomhammer `ONMATERIAL ONCE -> AMPLIFY SETS 25%` |
| 4 | bends a rule | Annihilator `ONMATERIAL EVERY 4 -> RETRIGGER next`; Desolator `ONMATERIAL EVERY 5 -> NEXTROLL 18` |
| 5 | two lines, the first feeding the second | Epoch `ONMATERIAL -> ADD haste 1; ONMATERIAL IF haste>=2 -> APPLY expose 2` |

Modifier-only verbs (passive, `CrossWires`): `TAGAS tag` (the swing counts as that tag), `RANK node n` (effective rank
on a learned node), `SETCOUNT n` (the piece counts n more toward its set). `RANK` lines name nodes of the active card
set's trees ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)).

### Rolled lines

```mermaid
flowchart TD
    N["line count from rarity"] --> A["cards reserved<br/>(1, Common 0)"]
    N --> SUF["suffixes by kind<br/>common · uncommon · rare"]
    N --> W["weighted lines"]
    W --> P{"pool<br/>stat 50 · material 25 · action 15"}
    P -->|stat| ST["stat prefix<br/>Brutality, Aim, ..., Quality, hybrids"]
    P -->|material| MA["rule prefix<br/>Listening, Attuned, Resonant, ..."]
    P -->|action| AC["one more card"]
    SUF -->|rare kind| ME["mechanic family<br/>Vampiric, Thorned, Extra Action Slot, ..."]
```

**ItemMods.json** (94 families). A family has `pool`, `affix` (prefix / suffix), `kind`, `suffixKind`, a template
(`template`, `statType` or `parts`), `weight`, `tags`, optional `slots` and `materials`, `integer`, and a `tiers`
ladder (`keyword`, `min`, `max`, `level`, `slotLevel`, `weight`, `maxRarity`). Tier weights rise with tier (100 / 140
/ 180 ...); `maxRarity: Common` tiers are the common-only "Uncanny" highs.

| Pool | Families | What rolls there |
|---|---|---|
| stat, suffix, `common` | 8 | descriptor families Might, Grace, Finesse, Wit, Vigor, Warding, Mending, Fortune (Might: of Brawn, of Might, of Strength, ... of Colossi) |
| stat, suffix, `uncommon` | 8 + 6 | animal families Strength (Bear), Agility (Fox), Technique (Spider), Intelligence (Owl), Life (Ox), Defense (Tortoise), Regeneration (Salamander), Magic Find (Magpie), tier words Young → Primal; hybrid creatures Griffin, Minotaur, Sphinx, Basilisk, Phoenix, Kraken |
| stat, prefix | 8 + 4 | Brutality (damage), Aim, Menace (crit), Poise, Swiftness, Flurry, Amplify, Quality; hybrids Savage, Flowing, Precise, Echoing |
| material, prefix | 27 | rule and affix-template lines: Listening, Attuned, Charged-Up, Doubled, Spiteful, Resonant, ..., Steadied |
| mechanic, suffix `rare` | 33 | poetic-phrase rule lines (Burning, Venom, Bleeding, Opening, Closing, Vampiric, Thorned, ...) and Extra Action Slot |

The mechanic pool weight is 0, so mechanic lines arrive only as the rare (poetic) suffix: Rare items and up.

**Suffix kinds** (`suffixKinds`; at most one of each, out of the line count): Common gets a descriptor; Uncommon an
animal; Rare / Epic a poetic phrase; Legendary animal + phrase; Mythic all three.

**Hybrid lines** roll each part at the same tier at `hybridPartShare` (60%) of its range; a hybrid and its own single
stat never share an item.

**Line templates** live in three files:

| File | Rows |
|---|---|
| `Modifications.json` | 79 prefix templates: 49 `RULE` (`crossWire` text, `{n}` = rolled value), stat effects (DAMAGE, HIT, COMBO, CRIT, SPEED, AMP, ARMOR, MULTI-HIT, MAGIC FIND, HEALTH BONUS), DoTs (BURN, POISON, BLEED) and the 7 affix templates |
| `PrefixMaterialQuality.json` | 18 MATERIAL rows; 11 QUALITY rows (`gearPrimaryStatMultiplier` Broken 0.75 ... Heirloom 1.35, Cosmic 2.5) |
| `StatBonuses.json` | suffix templates (and the retired animal-proc rows kept for old saves) |

**Affix templates** (`AffixTemplates.Rules`, item rules). With material currencies off (the default) three of them
switch to trigger forms:

| Effect | Rule (currencies off) | Rule (currencies on) |
|---|---|---|
| LISTEN | `<rolled event> -> COUNTAS <material event>` (event from the slot's family) | `<event> -> ADD <material store>` at `combat.listenerMintShare` |
| TUNE | `WHILE -> AMPLIFY <slot> (n × 10)%` | `WHILE -> MINTBONUS <material> n` |
| STORECOND | `WHILE IF COUNT:<material event> >= 5 -> DAMAGE n%` | `WHILE IF <store> >= 5 -> DAMAGE n%` |
| COUNTSDOUBLE | `WHILE -> SETCOUNT n` | same |
| OPENER / FINISHER | `WHILE IF SLOT=1` / `IF SLOTSLEFT=0 -> DAMAGE n%` | same |
| BLOODPRICE | `WHILE -> DAMAGE n%` + each action costs 2% max HP (`combat.affixBloodPriceHpPercent`) | same |

**Animal packs** (`AnimalPacks`): `animalPackPieces` (2) worn pieces with the same animal family → that family's lines ×
`animalPackMultiplier` (2) in the suffix sums. A hybrid creature is its own animal.

**Commons** (`CommonItemRules.MakePlain`, `commonsArePlain`): strips the gear card and rolled cards (not on starters)
and every mechanic prefix (material- or mechanic-pool line, RULE / LISTEN / affix template); keeps stats, material,
Quality and the base modifier. Runs after the roll and on every load. A weapon still grants its type's basic card
(`GearActionNames`).

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/ItemGeneration/BaseModifierRoller.cs` | catalog modifier values; `BaseModifiers.json` fallback |
| `Code/Data/ItemGeneration/ItemModTable.cs` | family / tier tables, pools, suffix kinds |
| `Code/Data/ItemGeneration/ItemRoller.cs` | `RollSuffixes`, `RollModLine`, `FamilyAllowed`, `EligibleTiers` |
| `Code/Items/Item.cs` (`Modification`, `StatBonus`, `ItemModLineInfo`) | line objects and their saved family / tier identity |
| `Code/Items/AffixTemplates.cs`, `Code/Items/ListenerAffix.cs` | affix templates as rules; listener event families |
| `Code/Data/ItemGeneration/AnimalPacks.cs`, `Code/Entity/EquipmentBonusCalculator.cs` | pack multiplier, stat line sums |
| `Code/Items/CommonItemRules.cs` | Common strip |
| `Code/Combat/CrossWires.cs` | parses modifier and RULE lines; `TAGAS`, `RANK`, `SETCOUNT`, `HasTag`, `SkillRankBonuses` |

**Extension points.**
- New base modifier shape: edit `MODIFIER_SHAPES` in `Scripts/build-item-mods.py` and regenerate with
  `--modifiers-only`; run `DF.exe RULELINT`.
- New rule line: a `RULE` row in Modifications.json (`crossWire`) plus an ItemMods.json family whose `template` names
  it; add `materials` to lock it to a material. A card set adds families in `CardSets/<id>/ItemMods.json` (a taken
  family name is skipped).

## Data and knobs

`lootSystem.itemGeneration`: `poolWeights`, `suffixKinds`, `poeticSuffixChance` (0), `tierRollUp`, `hybridPartShare`
(0.6), `animalPackPieces` (2), `animalPackMultiplier` (2.0), `commonsArePlain` (true), `influenceAffinity` / `influenceCap`.
`combat`: `listenerMintShare` (0.5), `affixConditionStoreThreshold` (5), `affixBloodPriceHpPercent` (2).

## Connections

- Reads: the piece's material event ([materials-and-sets.md](materials-and-sets.md)), skill node ids for `RANK`
  ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)).
- Read by: the rule book and engine ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)), tooltips
  ([../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)), the sim bot's gear score
  ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Loose ends

- `CommonItemRules`' class comment still says a loaded Common "loses its modifier"; the code keeps it (2026-11-30).
- `BaseModifierRoller.Roll` (the BaseModifiers.json fallback for a save whose base left the catalog) writes
  `ONCONNECT` / `WHILE` lines, not `ONMATERIAL` ones, and its `classes` pools still list `DAMAGE` / `SPEED` kinds.
- The 13 ground-up mechanic **prefix** families never roll (mechanic pool weight 0, only suffixes reach it); see
  [item-generation.md](item-generation.md#loose-ends).
- `AnimalSetController` (taxon ladder: Beast, Bird, Shell, ...) still runs beside `AnimalPacks`; per AFFIX_PASS §7 it
  only sees the retired animal-proc rows, which no longer roll.