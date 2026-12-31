[Codex](../README.md) › [Items](README.md) › Base modifiers and lines

# Base modifiers and lines

What an item says. Every piece has one **base modifier**, fixed by its base and written as a rule on the piece's
material event, plus rolled **lines** drawn from mod families: stat prefixes and suffixes, rule lines, affix templates
and extra cards. Items are an owner in the rule language: a worn piece's modifier and rule lines join the hero's rule
book in slot order.

**Zoom out:** [Items](README.md) · **Related:** [item-generation.md](item-generation.md), [materials-and-sets.md](materials-and-sets.md),
[../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md),
[../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [affix-keywords.md](affix-keywords.md)

## Design intent

- **The base says what, the material says when** (2026-11-30): every base modifier is an `ONMATERIAL` trigger.
- A base modifier changes or enhances another system (a status, a resource, a condition, a skill node, the set count,
  a rule) and never grants a % stat bonus (2026-11-17). No base modifier uses DAMAGE, SPEED, AMP, CRIT, HIT, COMBO,
  MULTIHIT, attribute, NEXT, BUFF, HEAL or REFLECT verbs.
- Every item carries its modifier, Commons and starters included. A Common is a material, its modifier and at most one
  stat line (half of Commons have none, 2026-11-30): no cards (starters keep theirs) and no mechanic prefixes.
- `baseModifiers` false (user 2026-12-30, `Arik-balance-test-2-draft`): bases have no built-in effect. The material still sets
  the trigger, but only rolled material lines answer it. Loaded items drop their modifier and regain it if it is switched on.
- `materialStats` false (user 2026-12-30, same patch): the material gives no flat attribute either; loaded items follow the setting.
- `baseAttributes` false (user 2026-12-30, same patch): base armor's catalog STR / AGI / TEC / INT neither count nor show, on new and loaded items. Base armor's attribute requirements
  are 60% of the shared catalog's there (new drops; items keep the requirement they dropped with).
- Base modifiers grow in complexity with tier, not in size.
- One line per body stat per item; a suffix never repeats a prefix's stat.
- New content uses existing verbs and events first.

## How it works

### Base modifiers

Each Weapons / Armor row has a `modifier` template. Each `{lo-hi}` rolls a whole number, uniform from lo to hi with
both ends included (one integer draw, 2026-12-08); the text is fixed. All 409
catalog rows are `ONMATERIAL` lines; values do not scale with item level.

| Tier | Shape | Example (Mace bases) |
|---|---|---|
| 1 | one status or resource, every 2–3 events | Bludgeon `ONMATERIAL EVERY 2 -> APPLY stagger 1`; Clonker `ONMATERIAL EVERY 2 -> ADD harden 1` |
| 2 | a condition (`IF TARGET x`, `IF store>=n`, `IF STEP>=2`, `APPLY THEN ADD`) | Basher `ONMATERIAL IF TARGET bleed -> APPLY stagger 1`; Breaker `ONMATERIAL IF harden>=2 -> APPLY brittle 1` |
| 3 | skill tree / set / store (`ONCE -> RANK node 1`, `ONCE -> AMPLIFY SETS 25%`, SPEND THEN APPLY) | Battle Flail `ONMATERIAL ONCE -> RANK b-bruiser 1`; Doomhammer `ONMATERIAL ONCE -> AMPLIFY SETS 25%` |
| 4 | bends a rule (RETRIGGER, NEXTROLL, a status that grows) | Annihilator `ONMATERIAL EVERY 4 -> RETRIGGER next`; Desolator `ONMATERIAL EVERY 5 -> NEXTROLL 18` |
| 5 | two lines, the first feeding the second | Epoch `ONMATERIAL -> ADD haste 1; ONMATERIAL IF haste>=2 -> APPLY expose 2`; Godfall `ONMATERIAL EVERY 2 -> APPLY stagger 1; ONMATERIAL IF TARGET stagger>=3 -> RETRIGGER next` |

Behaviour today:

- The 39 `RANK node n` modifiers name ground-up skill nodes. With the ground-up trees active they raise a learned
  node's effective rank; with the default trees, 37 of them name no node and do nothing.
- The 21 `AMPLIFY SETS n%` modifiers (12 weapons, 9 armor) scale material-set rules; material sets own no rules since
  material currencies were removed, so these modifiers do nothing.
- Starter armor is Leather, which has no material event, so its `ONMATERIAL` modifiers fire on every connect.
- On item text (detail pane, item card, tooltips, loot reveal) an `ONMATERIAL` line leads with the piece's material,
  drawn in that material's color: "Obsidian (every 2): 1 brittle on the target". A piece with no material shows its
  fallback event ("on connect").

Modifier verbs beyond the core set: `TAGAS tag` (the swing also counts as that tag), `RANK node n` (effective rank on a
learned node), `SETCOUNT n` (the piece counts n more toward its set). Keyword tables:
[../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md).

### Rolled lines

```mermaid
flowchart TD
    N["line count from rarity<br/>(bare Common: 0)"] --> A["cards reserved<br/>(1, Common 0)"]
    N --> SUF["suffixes by kind<br/>common · uncommon · rare"]
    N --> W["weighted lines"]
    W --> P{"pool<br/>stat 50 · material 25 · action 15"}
    P -->|stat| ST["stat prefix"]
    P -->|material| MA["rule prefix"]
    P -->|action| AC["one more card"]
    SUF -->|"rare kind"| ME["mechanic family"]
```

**ItemMods: 94 families.** Every tier keyword of every family: [affix-keywords.md](affix-keywords.md).

| Pool, affix, kind | Count | Families |
|---|---|---|
| stat, suffix, descriptor (`common`) | 8 | Might, Grace, Finesse, Wit, Vigor, Warding, Mending, Fortune (Might's ladder: of Brawn, of Might, of Strength, of Power, of Force, of Titans, of Colossi, each with an Uncanny twin) |
| stat, suffix, animal (`uncommon`) | 8 + 6 | Strength (Bear), Agility (Fox), Technique (Spider), Intelligence (Owl), Life (Ox), Defense (Tortoise), Regeneration (Salamander), Magic Find (Magpie); tier words Young, —, Great, Dire, Elder, Ancient, Primal. Hybrid creatures Griffin, Minotaur, Sphinx, Basilisk, Phoenix, Kraken |
| stat, prefix | 8 + 4 | Brutality (damage), Aim (hit), Menace (crit), Poise (combo), Swiftness (speed), Flurry (multi-hit), Amplify (AMP), Quality; hybrids Savage, Flowing, Precise, Echoing |
| material, prefix | 27 | Listening, Attuned, Charged-Up, Doubled, Spiteful, Resonant, Measured, Syncopated, Headhunter's, Frayed, Smouldering, Gritted, Grim, Weighted, Exultant, Restless, Scrying, Rhythmic, Prismatic, Cryptic, Peculiar, Ominous, Follow-Through, Third-Strike, Late-Blooming, Sighting, Steadied |
| mechanic, suffix, poetic (`rare`) | 33 | Burning, Venom, Bleeding, Opening, Closing, Bloodbound, Vampiric, Thorned, Butcher's, Leaden, Bloodied, Towering, Ponderous, Headsman's, Berserker's, Concussive, Prying, Sapping, Envenomed, Jester's, Silvered, Giantslaying, Hourglass, Ember-Woven, Ledgered, Mismatched, Linked, Winged, Feasting, Hunter's, Trophy-Strung, Bountied, Extra Action Slot |

The mechanic pool's weight is 0, so mechanic families arrive only as the rare suffix (Rare items and up). A
descriptor's values are 0.8× the animal's at the same tier. Tier weights rise with tier (100, 140, 180, ...); tiers
with `maxRarity: Common` are the higher "Uncanny" values only a Common drop can roll.

**Suffix kinds** (at most one each, inside the line count): Common gets a descriptor; Uncommon an animal; Rare and Epic
a poetic phrase; Legendary an animal and a phrase; Mythic all three.

**Hybrid lines** roll each part at the same tier at 60% of its range (`hybridPartShare`), shown under one keyword; a
hybrid and its own single stat never share an item.

**Line values** are uniform between the tier's min and max, both included: a whole number for an integer family, else
a value on the hundredths grid. A value scaled for the wearer (suffix stat lines, implicit values) is rounded down.

**Suffix stat lines** are a percent of a reference total for the wearer (e.g. +24% STR), not flat points.

**Line templates**

| Data set | Rows |
|---|---|
| Modifications | 79 prefix templates: 49 `RULE` (rule text in `crossWire`, `{n}` = the rolled value), stat effects (DAMAGE, HIT, COMBO, CRIT, SPEED, AMP, ARMOR, MULTI-HIT, MAGIC FIND, HEALTH BONUS), DoTs (BURN, POISON, BLEED) and 7 affix templates |
| PrefixMaterialQuality | 18 MATERIAL rows ([materials-and-sets.md](materials-and-sets.md)); 11 QUALITY rows scaling the base's stats: Broken 0.75, Battle Scarred 0.9, Worn 0.95, Second Hand 0.97, Preowned 1.0, Like New 1.06, New 1.1, Perfect 1.18, Masterwork 1.28, Heirloom 1.35, Cosmic 2.5 |
| StatBonuses | suffix templates |

**Affix templates** become item rules, each worked on the piece's material trigger:

| Effect | Rule |
|---|---|
| LISTEN | `<rolled event> -> COUNTAS <the piece's material event>`; the event is rolled from the slot's family (weapon hit, head dice, body defense, legs combo, feet time) |
| TUNE | `WHILE -> AMPLIFY <the piece's slot> (n × 10)%` |
| STORECOND | `WHILE IF COUNT:<material event> >= 5 -> DAMAGE n%` |
| COUNTSDOUBLE | `WHILE -> SETCOUNT n` |
| OPENER | `WHILE IF SLOT=1 -> DAMAGE n%` |
| FINISHER | `WHILE IF SLOTSLEFT=0 -> DAMAGE n%` |
| BLOODPRICE | `WHILE -> DAMAGE n%`, and each of the hero's actions costs 2% max HP (raises `ONSELFCOST`) |

Their text says what they do: Listening "&lt;event&gt; also counts as &lt;material&gt;'s trigger"; TUNE "this piece's
lines are (n × 10)% stronger"; STORECOND "+n% damage once &lt;material&gt;'s trigger has fired 5+ times this fight".

**Animal packs**: 2 worn pieces carrying the same animal family → that family's lines on those pieces × 2. A hybrid
creature is its own animal (two Griffins pack; a Griffin and a Bear do not).

**Animals as boosts** (`animalAffixes` true, user 2026-12-30, `Arik-balance-test-2-draft`) replace animal suffixes and
packs. After an item's lines roll, it has `animalChance` to gain one animal among those whose stats it carries. The animal
strengthens those lines on its own item, by how many worn pieces carry the same animal:

| Animal | Stat lines | One piece | Each other piece |
|---|---|---|---|
| Bear, Fox, Spider, Owl, Ox, Tortoise, Salamander, Magpie | STR, AGI, TEC, INT, health, armor, regen, magic find | +20% | +10% |
| Griffin, Minotaur, Sphinx, Basilisk, Phoenix, Kraken (needs both) | STR + AGI, STR + health, INT + TEC, TEC + armor, regen + INT, health + armor | +40% to both | +20% |

A Griffin does not count as a Bear. Gear saved with an old animal suffix counts as that animal.

**Commons** (`commonsArePlain` true): after the roll and on every load, a Common loses its gear card and rolled cards
(unless starter gear) and every mechanic prefix (material- or mechanic-pool line, RULE, LISTEN, affix template; lost
strip slots and the line's name word go with it). It keeps stats, material, Quality and the base modifier. A weapon
still grants its type's basic card.

## System flow

```mermaid
flowchart LR
    BASE[("Weapons / Armor modifier")] --> MOD["base modifier"]
    FAM[("ItemMods, Modifications,<br/>StatBonuses, PrefixMaterialQuality")] --> LINES["rolled lines"]
    MOD --> ITEM["item"]
    LINES --> ITEM
    ITEM -->|"worn"| RB["rule book (item owner)"]
    MAT["material event"] -->|"binds ONMATERIAL"| RB
    ITEM -->|"stat lines × packs"| STATS["effective stats"]
    ITEM -->|"RANK, TAGAS, SETCOUNT"| OTHER["skill ranks, tags, set counts"]
```

- **Owns**: on each item, the rolled modifier text and each line's family, tier, keyword and value (saved).
- **Reads**: the piece's material event and slot; the hero's learned nodes for `RANK`.
- **Writes**: item-owned rules (modifier first, then lines, slot order Weapon → Feet), stat contributions, card
  grants, tag aliases, extra set counts, extra strip slots.
- **Events**: lines hear whatever events they name; BLOODPRICE raises `ONSELFCOST` on each action.

## Data and knobs

| Knob | Value |
|---|---|
| `lootSystem.itemGeneration.poolWeights` | stat 50, material 25, action 15, mechanic 0 |
| `lootSystem.itemGeneration.suffixKinds`, `poeticSuffixChance` | see [item-generation.md](item-generation.md#data-and-knobs); 0 |
| `lootSystem.itemGeneration.tierRollUp` | 0.08 · 0.5 · 2 |
| `lootSystem.itemGeneration.hybridPartShare` | 0.6 |
| `lootSystem.itemGeneration.animalPackPieces` / `animalPackMultiplier` | 2 / 2.0 |
| `lootSystem.itemGeneration.affixSlots` | empty (set in `Arik-balance-test-2-draft`; see [item-generation.md](item-generation.md)) |
| `lootSystem.itemGeneration.animalAffixes`, `animalChance` | false, 0.25 (true in `Arik-balance-test-2-draft`) |
| `lootSystem.itemGeneration.animalSinglePercent` / `animalSinglePerExtraPercent` / `animalDoublePercent` / `animalDoublePerExtraPercent` | 20 / 10 / 40 / 20 |
| `lootSystem.itemGeneration.commonsArePlain` | true |
| `lootSystem.itemGeneration.baseModifiers` | true (false in `Arik-balance-test-2-draft`) |
| `lootSystem.itemGeneration.materialStats` | true (false in `Arik-balance-test-2-draft`) |
| `combat.affixConditionStoreThreshold` | 5 |
| `combat.affixBloodPriceHpPercent` | 2 |

ItemMods family and tier fields are listed in [item-generation.md](item-generation.md#data-and-knobs). BaseModifiers
holds class tag lists and fallback pools: a loaded item whose base left the catalog gets an `ONCONNECT` or `WHILE`
status / potency rule from its class pool.

## Connections

- Reads: [materials-and-sets.md](materials-and-sets.md), [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md).
- Read by: [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md),
  [../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).
