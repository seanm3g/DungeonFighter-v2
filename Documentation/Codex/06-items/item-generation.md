[Codex](../README.md) › [Items](README.md) › Item generation

# Item generation

Every rolled item comes out of one twelve-step sequence, from an item level to a named piece in the bag. Whoever asks
for an item (a dungeon reward, a trade-up, the new-game bonus, a tool) only passes constraints; there is no other way
to make a random item. This page is the full reference: each step's inputs, decision, data, knobs and random stream.

**Zoom out:** [Items](README.md) · **Related:** [base-modifiers-and-lines.md](base-modifiers-and-lines.md),
[materials-and-sets.md](materials-and-sets.md), [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md),
[../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md)

## Design intent

- **Item level drives everything**: tier odds, armor scaling, which mod tiers can roll. An over-levelled hero gets
  lower loot, an under-levelled one higher.
- **Rarity decides how many lines, not which**: a minimum count, an exploding chance per extra line, a maximum.
- **Mods are families with tier ladders**: each tier has its own keyword, value range, item level and rarity cap.
- **Material first**: the material is set before any line, because it decides when the piece's lines fire and which
  material-locked families can roll.
- **Affinity, not class**: a mod family's weight leans toward the piece's material, slot, the dungeon's identity and
  what the piece already rolled (2026-11-30). Class never weights a mod line directly; class comes through the
  material and the item.
- **Class lean, not class lock**: 40% of drops come from the hero's classes; a weapon is its family's material 90% of
  the time; any class wears anything.
- **Reproducible**: one item seed, one random stream per stage. Adding a roll to one stage never shifts another
  stage's results, so seeded runs stay comparable.

## How it works

### The sequence

```mermaid
flowchart LR
    REQ["request<br/>hero, levels, pins"] --> IL["1 item level"]
    IL --> TIER["4 tier"]
    REQ --> SLOT["2 slot"]
    REQ --> CLS["3 class"]
    SLOT --> BASE["5 base"]
    CLS --> BASE
    TIER --> BASE
    IL --> BASE
    IL --> RAR["6 rarity"]
    BASE --> MAT["7 material"]
    RAR --> MAT
    BASE --> MOD["8 base modifier"]
    MOD --> INF[("affinity sets:<br/>material, slot, dungeon, coherence")]
    MAT --> INF
    BASE --> INF
    REQ -->|"dungeon identity"| INF
    RAR -->|"item rarity: line count, kinds"| SUF["9 suffixes"]
    RAR -->|"drop rarity: tier gates"| LINES["10 weighted lines"]
    IL -->|"tier level gates"| LINES
    MAT -->|"material-locked families"| LINES
    INF -->|"weight ×"| SUF
    INF -->|"weight ×"| LINES
    INF -->|"weight ×"| ACT["11 cards"]
    SUF --> LINES --> ACT --> FIN["12 finish + name"]
    LINES -.->|"each line adds tags"| INF
    ACT -.->|"card tags"| INF
```

| # | Step | Decides | Data | Knobs (`lootSystem.itemGeneration`) | Stream |
|---|---|---|---|---|---|
| 1 | Item level | loot level, then a roll-up | — | `itemLevelRollUp` | `ilvl` |
| 2 | Slot | weapon / head / chest / legs / feet | — | `slotWeights` | `base` |
| 3 | Class | which class's bases | hero class paths | `heroClassShare` | `base` |
| 4 | Tier | 1–5 | TierDistribution | — | `tier` |
| 5 | Base | the catalog row; damage / defense / slots | Weapons, Armor | `weaponSpeedPerTier`, `attributePerItemLevel` | `base` |
| 6 | Rarity | drop rarity, then a roll-up | RarityTable | `rarityByDungeonLevel`, `rarityRollUp`, `itemAffixByRarity.rarityWeights` | `rarity`, `rarity-up` |
| 7 | Material | the piece's material and so its `ONMATERIAL` event | PrefixMaterialQuality material rows, MaterialBuilds | `weaponClassMaterialShare`, `armorClassMaterialShare` | `material` |
| 8 | Base modifier | the built-in rule, values rolled | the base's `modifier` | — | `implicit` |
| 9 | Line count + suffixes | how many lines (bare Commons 0); descriptor / animal / poetic suffix | RarityTable, ItemMods | `bareCommonChance`, `suffixKinds`, `poeticSuffixChance` | `bare`, `explode`, `suffixes`, `lines` |
| 10 | Weighted lines | each remaining line's pool, family, tier, value | ItemMods, Modifications, StatBonuses | `poolWeights`, `affinity.*`, `tierRollUp`, `hybridPartShare` | `pools`, `lines` |
| 11 | Cards | the cards the piece grants | Actions (gear-rollable cards) | `guaranteedActionLines`, `weaponActionClassShare` | `lines` |
| 12 | Finish | tags, requirements, Common strip, name | — | `commonsArePlain` | — |

**Streams.** One item seed (from the request, else the loot random source) feeds a separate random stream per stage:
the stage's stream = hash(seed, stage name); the bare-Common roll has its own `bare` stream. Steps 2, 3 and 5 share `base`; step 9's suffix lines, 10 and 11 share
`lines`.

**Draws** (2026-12-08). Every stage stream is the game's own counter-based generator, so a seed replays the same item
on any machine. Each draw is an integer: a chance (`Explode`, `bareCommonChance`, a share, a roll-up) is one draw in
[0, 10,000) below the chance in basis points; a weighted pick turns each weight (× affinity) into basis points, draws
once in [0, total) and walks the options in list order; a value is a uniform integer between min and max, both
included, or a uniform value on the hundredths grid for two-decimal values. Item seeds from before 2026-12-08 roll
different items ([randomness](../11-onchain/randomness.md)).

**Roll-ups.** After a ranked roll: a `chance` to step up one rank; each success rolls again at `chance × decay`, at
most `max` steps. Every chance is × (1 + magic find / 100 × `magicFindRollUpScale`),
except the rarity roll-up while `rarityByDungeonLevel` is set: that stays at its plain chance.

```mermaid
flowchart LR
    S["steps = 0<br/>p = chance × magic-find scale"] --> Q{"steps < max<br/>and a chance draw (bp) < p?"}
    Q -->|yes| U["steps + 1<br/>p = p × decay"] --> Q
    Q -->|no| R["return steps"]
```

| Roll-up | Chance | Decay | Max | Step |
|---|---|---|---|---|
| `itemLevelRollUp` | 10% | 0.5 | 5 | 1 |
| `rarityRollUp` | 2% | 1.0 | 5 | 6 |
| `tierRollUp` | 8% | 0.5 | 2 | each prefix / suffix line, 9–10 |

### Who asks for an item

| Asker | Constraints passed |
|---|---|
| Dungeon reward | hero, hero level, dungeon level; everything else rolls |
| New-game bonus armor (only while random starting armor is switched on; it is off) | dungeon level 1, armor only, no starter bases |
| Trade-up | fixed item level, tier, rarity, weapon or armor; no roll-ups |
| Tools (sims, balance runs, the MCP loot tools) | anything; a forced material or forced line |

Not rolled: starter gear is built straight from its catalog row and only gets its base modifier and material
([equipment-and-inventory.md](equipment-and-inventory.md)).

**Request constraints**

| Constraint | Effect |
|---|---|
| hero level, dungeon level | the loot-level formula (step 1) |
| dungeon theme | the dungeon identity's material, statuses and region lever join the affinity (step 8) |
| item level | overrides the formula; also turns off the item-level roll-up and LOOTLEVEL rules |
| hero | class paths (step 3), DROP rules (step 7), LOOTLEVEL rules (step 1), magic find (roll-ups, rarity weights) |
| slot / weapon or not / weapon type | pin the slot; a weapon type also pins the class and the base's type |
| class, tier, rarity | pin that step (a pinned rarity has no roll-up) |
| allow roll-ups | false turns off all three roll-ups |
| exclude starters | skip `starter`-tagged bases when anything else fits |
| magic find | 0–100, overrides the hero's |
| forced material, forced line | tool overrides (step 7, after step 11) |
| seed | the item seed |

### Step 1: item level

```
loot level = clamp(1, 100,  dungeon level + LOOTLEVEL rules)
item level = loot level + item-level roll-up            (capped at 100)
```

The hero's level plays no part (since 2026-12-30). A worn `WHILE -> LOOTLEVEL n` adds levels. A pinned item level is used as is.

### Step 2: slot

Weights: weapon 4, head / chest / legs / feet 1 each, so half of all drops are weapons. A pinned slot wins; a pinned
weapon type or "weapon" forces weapon; "not weapon" drops weapon from the weights.

### Step 3: class

1. A pinned weapon type → its class (Mace barbarian, Sword warrior, Dagger rogue, Wand wizard).
2. A pinned class → that class.
3. The hero's class paths (the top path, plus the second when it has points; with no points, the equipped weapon's
   class). With 40% (`heroClassShare`) an even pick among them, else an even pick among the other classes. No hero,
   or a hero on all four paths → an even pick of the four.

### Step 4: tier

The TierDistribution row for the item level gives Tier1..Tier5 percents. L1 is 93.1% tier 1 / 6.9% tier 2; they are
even at L12 and tier 2 leads from L13.

### Step 5: base

The catalog (Weapons for a weapon, else Armor rows of that slot) is filtered: a pinned weapon type keeps only that
type; "exclude starters" drops starter rows if others remain; then rows of **this tier and this class**; none → this
tier, any class (recorded as relaxed: class); none → the nearest tier (lower wins a tie), this class first, then any
(relaxed: tier). An even pick among the rest; the item's class becomes the row's class.

- **Weapon**: damage = a whole number in the row's `damageMin..damageMax` (the tier is in the range; item level does
  not scale it). Swing time = `attackSpeed × (1 − 0.04 × (tier − 1))` (`weaponSpeedPerTier`). Extra strip slots roll in
  `extraActionSlotsMin..Max` (else the fixed `extraActionSlots`).
- **Armor**: defense rolls in `defenseMin..defenseMax` (else the fixed `armor`), then scales by slot, item level and
  tier. In `Arik-balance-test-2-draft` (user 2026-12-30) nothing scales it: the set's own `Armor.json` lists the final
  base armor per piece (the old formula at a typical item level for the tier: 7 / 24 / 48 / 72 / 89) and
  `defenseMin` = `defenseMax` = `armor`, so every copy of a base has the same base armor. Catalog STR / AGI / TEC / INT × (1 + 0.02 × (item level − 1)) (`attributePerItemLevel`); off in the draft patch (`baseAttributes` false). Hit / combo / crit,
  catalog attack speed and `minActionBonuses` (heads: at least one card) are copied; extra slots roll as for weapons.

Both keep the row's `tags`, attribute requirements and `modifier` template.

### Step 6: rarity

**By dungeon level** (`rarityByDungeonLevel`; set in `Arik-balance-test-2-draft`, 2026-12-29). Each rarity's weight grows
with the dungeon level and magic find, in whole numbers with one division (`RarityLevelWeights`):

`weight = start + floor(dungeon level × scalerBp × (100 + magic find) / 10,000)`, locked (0) below 1

| Rarity | `start` | `scalerBp` (scaler) | Opens at, 0 magic find | Opens at, 100 magic find |
|---|---|---|---|---|
| Common | 900 | 10000 (1) | 1 | 1 |
| Uncommon | -100 | 5000 (0.5) | 3 | 2 |
| Rare | -100 | 1100 (0.11) | 10 | 5 |
| Epic | -100 | 340 (0.034) | 30 | 15 |
| Legendary | -100 | 205 (0.0205) | 50 | 25 |
| Mythic | -100 | 107 (0.0107) | 95 | 48 |

It uses the dungeon's own level, not the item level (a request with a fixed item level uses that). The roll-up can reach
locked rarities and magic find does not scale it. RarityTable still gives the line counts. MCP `get_rarity_distribution`
and Settings → Item Generation show the odds for a dungeon level and magic find.

**Fixed weights** (patches without that block). RarityTable rows unlocked at the item level (`MinLevel`; all are 1 today), picked by `Weight` (a patch's
`itemAffixByRarity.rarityWeights` replaces a row's weight):

| Rarity | Weight | Share | Lines (min–max) | Explode |
|---|---|---|---|---|
| Common | 90000 | 90% | 1–1 (half bare: 0) | 0 |
| Uncommon | 8500 | 8.5% | 2–4 | 0.3 |
| Rare | 1200 | 1.2% | 4–6 | 0.35 |
| Epic | 250 | 0.25% | 5–7 | 0.4 |
| Legendary | 45 | 0.05% | 6–8 | 0.45 |
| Mythic | 5 | 0.005% | 6–10 | 0.5 |

The first pick is the **drop rarity**; the roll-up (2% per step, no decay, up to 5, stopping at a rarity not yet
unlocked, fixed weights only) gives the **item rarity**. A pinned rarity is both, with no roll-up.

| Reads the item rarity | Reads the drop rarity |
|---|---|
| line count, suffix kinds, the name, the Common rules, the armor material pool | which mod tiers can roll (`maxRarity` gates) |

So a Common that rolls up to Uncommon gets Uncommon's line count but can still roll the common-only "Uncanny" tiers.

### Step 7: material

| Piece | Rule |
|---|---|
| Weapon | 90% (`weaponClassMaterialShare`): one of its weapon family's three materials, evenly; else any of the 12 set materials |
| Armor | 50% (`armorClassMaterialShare`): one of its class's three; else an even pick among the material rows (PrefixMaterialQuality, category MATERIAL) whose rank is at or below the item rarity. Common rank: the 12 set materials, Stone, Wood, Cloth (15); Uncommon adds Unknown, Rare Strange, Epic Celestial. Then each worn `WHILE -> DROP <class> n%` rolls its chance to swap in one of that class's three |
| Forced | a forced material overrides all of the above |

Families: Mace / barbarian Bone, Steel, Iron; Sword / warrior Bronze, Gold, Mithril; Dagger / rogue Glass, Obsidian,
Shadow; Wand / wizard Willow, Silver, Crystal. A DROP rule names a class; a material name in a DROP rule changes
nothing. The material replaces any material prefix on the piece; what it gives is its flat attribute, its set count
and **which event `ONMATERIAL` means** on the piece ([materials-and-sets.md](materials-and-sets.md)).

### Step 8: base modifier and affinity

The base's `modifier` template becomes the piece's built-in rule: each `{lo-hi}` becomes a whole number in range; the
text never changes. Every item gets it, Commons and starters included; every one is an `ONMATERIAL` trigger
(Bludgeon: `ONMATERIAL EVERY 2 -> APPLY stagger 1`). A template that does not parse gives no modifier. Catalog
modifiers do not scale with item level. Tiers 1–5 are in [base-modifiers-and-lines.md](base-modifiers-and-lines.md).

**Affinity.** Four token sets describe the piece, and a family's (or card's) weight is multiplied by each set its tags
touch (stream-free, `lootSystem.itemGeneration.affinity`):

| Channel | Tokens | × when any tag matches |
|---|---|---|
| Material | the material, its MaterialBuilds keyword and event, `affinity.materialTags` for it (Steel: combo, damage) | 2.5 (`materialMatch`) |
| Slot | `affinity.slotTags` for the slot (weapon: damage, crit, bleed, ...; feet: speed, haste, ...), every listenable event of the slot's event family | 1.75 (`slotMatch`) |
| Dungeon | for a dungeon reward: the identity's material, its affix status, its region's status and lever | 1.5 (`dungeonMatch`) |
| Coherence | the base modifier (statuses / stores, tags, targets, weapons, named cards), the weapon type, each rolled line's family name and tags, each card's tags; class names never count | min(2, 1 + 0.25 × shared tags) (`coherencePerMatch`, `coherenceCap`) |

Tokens compare lower-case with spaces, `_` and `-` removed.

```
affinity(tags) = min(8, material × slot × dungeon × coherence)      (cap `affinity.cap` 8)
```

### Step 9: line count and suffixes

A Common is bare half the time (`bareCommonChance` 0.5, stream `bare`): 0 lines, only material and base modifier.
Otherwise line count = the rarity's `MinLines`, then, while below `MaxLines`, an `Explode` chance to add one more (stream
`explode`). Everything after fills it:

```
line count = cards (reserved)  +  suffixes  +  weighted lines
```

```mermaid
flowchart TD
    B0{"Common and bare roll<br/>under 0.5?"} -->|yes| B1["0 lines"]
    B0 -->|no| L0["line count = MinLines<br/>+1 per Explode hit, up to MaxLines"]
    L0 --> L1{"Common?"}
    L1 -->|yes| L2["cards = 0"]
    L1 -->|no| L3["cards = 1 (guaranteedActionLines)"]
    L2 --> L4["suffix kinds for the item rarity,<br/>trimmed to lines left, highest kind first"]
    L3 --> L4
    L4 --> L5["each kind: family by weight × affinity,<br/>up to 3 tries"]
    L5 --> L6["weighted = count − cards − suffixes"]
    L6 --> L7{"weighted lines left?"}
    L7 -->|yes| L8{"any open pool?"}
    L8 -->|"no: line lost"| L7
    L8 -->|yes| L9["pool by poolWeights × pool tilt"]
    L9 -->|action| L10["cards + 1"] --> L7
    L9 -->|"stat / material"| L11["roll a line"]
    L11 -->|rolled| L7
    L11 -->|failed| L12["pool fails + 1;<br/>3 fails close it"] --> L8
    L7 -->|no| L13["cards = max(cards, base minActionBonuses)<br/>(not on Commons)"]
```

| Suffix kind | What | Example | Pool | Rarities |
|---|---|---|---|---|
| common | descriptor | of Might | stat (single stat) | Common, Mythic |
| uncommon | animal (pack-able) | of the Bear | stat (single stat or hybrid creature) | Uncommon, Legendary, Mythic |
| rare | poetic phrase | Tasted of Blood | mechanic (rule lines, Extra Action Slot) | Rare, Epic, Legendary, Mythic |

One of each kind at most, out of the line count. `poeticSuffixChance` (0) gives other rarities a chance at a phrase;
a Common never gets one. The **mechanic pool is reached only through the poetic suffix** (its pool weight is 0), so
mechanic lines appear on Rare and up, and a mechanic-pool **prefix** family never rolls.

### Steps 9 to 11 with affix slots (draft patch)

`lootSystem.itemGeneration.affixSlots` (user 2026-12-30, `Arik-balance-test-2-draft`) replaces the line count, bare and
plain Commons, suffix kinds and weighted lines. Each rarity rolls a fixed number from each group; a range is an even roll.

| Group | Common | Uncommon | Rare | Epic | Legendary | Mythic |
|---|---|---|---|---|---|---|
| action | 1 | 1 | 1 | 1-2 | 2 | 3 |
| material | 1 | 1 | 1 | 1-2 | 1-2 | 2 |
| prefix | 0 | 1 | 1-2 | 2 | 2-3 | 3 |
| suffix | 0 | 0-1 | 1-2 | 2 | 2-3 | 3 |
| mechanic | 0 | 0 | 0 | 0-1 | 1 | 1-2 |

`GameData/AffixGroups.json` says which group each family is in (`unused` never drops); a material's own lines (Etched
Bone, ...) are `material` by default. Inside a group the pick is `weight × affinity` among allowed families with an eligible
tier. A group with nothing left comes up short. Order: material, prefix, suffix, mechanic, action; then the animal check.

### AffixMods.json: one entry per affix

The user's format (2026-12-30). `GameData/AffixMods.json` and the active card set's own `AffixMods.json` hold a `mods` list;
each entry rolls with no other file touched (`AffixMods.cs`).

| Field | Meaning |
|---|---|
| `pool` | group: material, prefix, suffix, mechanic |
| `material` | only on this material (empty = any) |
| `slots` | only on these slots: weapon, head, chest, legs, feet (empty = any) |
| `minLootLevel` | hard minimum item level: no tier window, no tier roll-up |
| `minRarity` / `maxRarity` | item rarity gate (empty max = no limit) |
| `weight` | against the rest of the pool; 100 = a normal material affix (family weight 3), × affinity |
| `modifier` / `range` | rule text; `{n}` is rolled from `[min, max]` |
| `name` / `family` | item name word / versions of one affix: an item holds at most one per family |

Bone armor (`Arik-balance-test-2-draft`): when Bone triggers, +n armor per Bone piece worn, for the fight (store `guard`).
Knit 1 (level 1, weight 100), Ribbed 2 (25, 80), Plated 3 (50, 60), Ossified 4 (75, 40). The names are placeholders.

Bone block (same draft): `ONMATERIAL IF WORN bone>=2 -> BLOCK {n} PER WORN bone`. With 2 or more Bone pieces worn (weapon included),
each time Bone triggers (an enemy swing takes health; once per swing) it rolls 1d(n x Bone worn) and gives that much block, a store
(`BlockPool.cs`) that later damage comes off before armor. Block lasts one turn: the hero's next turn and at least one more enemy
action. A swing that block takes whole does not trigger Bone. Every piece with the affix rolls its own die at once and only the highest
roll stays, so more pieces raise the odds of a high roll, never the maximum. Buffered 1, Shielded 2, Bulwark 3,
Unbroken 4, with the same levels and weights as Bone armor. A separate family, so one item can hold a block and an armor rung.

Base stat affixes (same draft, `BaseStatAffix.cs`): `BASE +{n}%` (prefix) and `BASE +{n}` (suffix) raise the piece's own damage or
armor. Neutral: any material or class. Both work from the original base, so they add and never multiply each other; each
gives at least 1. They replace Quality, which is `unused` in `AffixGroups.json`; old items keep theirs. Names are placeholders.

| Loot level | Weight | Prefix, damage or armor | Suffix, damage | Suffix, armor |
|---|---|---|---|---|
| 1 | 100 | 10-20% | 1-3 | 1 |
| 10 | 90 | 15-25% | 2-4 | 1 |
| 20 | 80 | 20-30% | 4-6 | 1-2 |
| 30 | 70 | 30-40% | 7-10 | 2-3 |
| 40 | 60 | 40-50% | 11-16 | 4-6 |
| 50 | 50 | 50-60% | 17-24 | 6-8 |
| 60 | 40 | 60-70% | 25-35 | 8-11 |
| 70 | 30 | 70-85% | 40-55 | 12-17 |
| 80 | 20 | 85-100% | 60-85 | 18-25 |
| 90 | 10 | 100-150% | 100-150 | 28-40 |

Max life (same draft): a neutral prefix on armor pieces only, `WHILE -> MAXHP {n}`, same loot levels and weights. Ranges:
5-10, 20-35, 45-65, 75-105, 115-155, 165-215, 225-285, 295-365, 370-445, 450-600.

Max life percent (same draft): a neutral suffix on armor pieces only, `LIFE +{n}%`, with the percent prefix's ranges (10-20% to
100-150%), loot levels and weights. A `Health` stat line: a share of the hero's own max health, so it never multiplies the flat
prefix, and Ox, Minotaur and Kraken strengthen it. Replaces Vigor (`unused`; old items keep theirs).

Attributes (same draft): four neutral suffix families on weapons and armor, `STR +{n}`, `AGI +{n}`, `INT +{n}`, `TEC +{n}`. Flat
points (`StatBonus.Flat`): no percent line multiplies them, the attribute's animals strengthen them. Same loot levels, half the
weights (50 down to 5). STR / AGI / INT: 1-3, 3-5, 5-8, 8-12, 12-16, 16-21, 21-27, 27-34, 34-42, 42-55. TEC is smaller because its
milestones end at 100: 1-2, 2-3, 3-4, 4-6, 6-8, 8-10, 10-13, 13-16, 16-20, 20-25. They replace the percent suffixes Might, Grace,
Finesse and Wit (`unused`; old items keep theirs, as percents).

### Step 10: weighted lines

Each remaining line in turn (so each tilts the next):

| Pool | Weight | Holds |
|---|---|---|
| stat | 50 | prefixes Brutality (damage), Aim, Menace (crit), Poise, Swiftness, Flurry, Amplify, Quality; hybrids Savage, Flowing, Precise, Echoing |
| material | 25 | rule prefixes: Listening, Attuned, Charged-Up, Doubled, Grim, Resonant, ...; a card set adds material-locked ones |
| action | 15 | one more card (rolled in step 11) |
| mechanic | 0 | rare suffixes only |

Open pools: weight > 0, not closed, something eligible left (a Common: stat only). Pick by weight × pool tilt (the best
affinity among the pool's eligible families, capped at 3 by `affinity.poolTiltCap`; action's tilt is 1). Then a family
of that pool by `weight × affinity` (suffix families never roll here).

**Allowed family**: not already on the item; its `slots` allow the slot; its `materials` (if any) include the item's
material; and by kind:

| Kind | Extra rule |
|---|---|
| `stat` | one line per stat: a descriptor and an animal of the same stat never share an item |
| `mod` | its template exists; a listener needs the slot to have an event family; one Quality line per item |
| `suffix` | its StatBonuses template exists |
| `hybrid` | every part exists and is itself allowed (a hybrid and its own single stat never share an item) |
| `slots` | always |

**Eligible tier**: tier `level` (or `slotLevel[slot]`) ≤ item level, its `slots` allow the slot, and the drop rarity ≤
its `maxRarity`; of those, only the top 3 item-level steps the family allows can roll (`affinity.tierWindow`).

```mermaid
flowchart TD
    F0["eligible families"] --> F1["family by weight × affinity"]
    F1 --> F2["eligible tiers"]
    F2 --> F3["tier by tier weight"]
    F3 --> F4{"tier roll-up?<br/>8%, decay 0.5, max 2"}
    F4 -->|hit| F5["up the family's ladder,<br/>ignoring item level"] --> F6
    F4 -->|miss| F6["value uniform in min..max (inclusive)<br/>whole if integer, else 2 decimals"]
    F6 --> K{"kind"}
    K -->|stat| K1["stat line of statType"]
    K -->|suffix| K2["StatBonuses template copy"]
    K -->|mod| K3["Modifications template copy;<br/>a listener rolls its event"]
    K -->|slots| K4["+n strip slots"]
    K -->|hybrid| K5["each part, same tier, 60% of its range"]
```

Tier weights usually rise with tier (100 / 140 / 180). A `mod` line's rolled value is `{n}` in its rule text. Each
line records its pool, family, tier, prefix or suffix, keyword, rolled-up flag and suffix kind; combat, saves,
tooltips and the name read it.

### Step 11: cards

Cards = reserved + action-pool picks, raised to the base's `minActionBonuses` (not on a Common). Each: candidates are
gear-rollable cards (not starters, unique rows or set converts) not already on the piece. A weapon picks from its own
class's cards (class or hybrid tags) 70% of the time (`weaponActionClassShare`), else from the rest; other slots use
the whole pool. With `actionsByWeaponType` on, another class's cards are left out first, and armor keeps only neutral
ones. Pick by `max(1, weight) × affinity(card tags)`; the card's tags join the coherence set. The hero's first item that
carries a card is forced to carry its class's `firstcard` card (CRUSH, STRIKE, STAB, BOLT) instead. A weapon also always
grants its type's basic card, outside the line count, so a Common weapon never leaves the strip empty.

### Step 12: finish

1. A forced line (tools): `mod:Name` replaces one line of that family's pool; `mod:-` strips stat prefixes;
   `stat:TYPE` adds that stat; `stat:-` strips stat suffixes; `stat:-TYPE` both.
2. Material prefix tags and animal tags join the item's tags.
3. Attribute requirements are recomputed from the base plus every line.
4. Roll-ups are recorded (`ilvl+n`, `rarity>X`, `tier:Family+n`).
5. **Common rules** (`commonsArePlain`): a Common keeps stats, material and base modifier and loses its cards
   (starters keep theirs) and any mechanic prefix.
6. **Name**: `[Uncanny] [best prefix keyword] [Material] Base [common suffix] [animal suffix] [poetic suffix]`. "Best"
   is the highest-tier prefix (first rolled wins ties). Any common-only line puts "Uncanny" in front, once. A hybrid's
   parts share one keyword.

### The roll record

Every roll yields a record: seed, loot level, item level, slot, class, tier, base, rarity, drop rarity, material, base
modifier and its first value, every line (pool, family, tier, keyword, value, rolled up, re-routed from which pool),
every roll-up, and any loosened base filter (relaxed: class, tier). Balance tools and loot statistics read it.

### Worked example

Illustrative (numbers from the real tables, not one seed). A level 8 Barbarian clears a level 8 dungeon:

| Step | Roll | Result |
|---|---|---|
| 1 | 8 − (8 − 8) = 8; item-level roll-up misses | item level 8 |
| 2 | weapon 4 / 8 | weapon |
| 3 | 40% own class hits | barbarian |
| 4 | L8 row: 78% / 22% | tier 1 |
| 5 | T1 barbarian weapons → Bludgeon (Mace, 7–11, 1.07 s) | damage 9, swing 1.07 s |
| 6 | Uncommon (8.5%); roll-up misses | Uncommon |
| 7 | 90% Mace family → Bone / Steel / Iron | Steel |
| 8 | `ONMATERIAL EVERY 2 -> APPLY stagger 1` | every 2nd Steel event (chain end) staggers the foe |
| | affinity sets | material: steel, Steel's keyword and event, combo, damage · slot: weapon tags, attack-family events · coherence: mace, stagger |
| 9 | Uncommon: 2 lines, explode 30% hits once, then misses | 3 lines = 1 card + 1 animal suffix + 1 weighted |
| | animal suffix: Strength (no material, slot or coherence match → affinity 1) | "of the Bear" (tier 3, L6), +24% STR |
| 10 | stat 50 × tilt vs material 25 × tilt vs action 15 | stat → Brutality (damage: Steel material × slot match), "Heavy" (L6) |
| 11 | weapon: 70% barbarian cards, by weight × affinity | one barbarian card |
| 12 | name | **Heavy Steel Bludgeon of the Bear** |

### After the drop

| When | What |
|---|---|
| Equipped | the base modifier and every rule line join the hero's rule book in slot order (Weapon → Feet) |
| Equipped | `ONMATERIAL` on the piece means its material's event |
| Equipped | material set counts (2-piece bonuses; `SETCOUNT n` lines count extra) |
| Equipped | animal packs: 2 worn pieces with the same animal family → those lines × 2 |
| Equipped | `WHILE -> DROP` / `LOOTLEVEL` / `FIND` lines change the next rolls (steps 1 and 7) |
| Loaded | material names normalized; a modifier whose rule shape (numbers ignored) differs from its base's current one re-rolls from the base, seeded by item name + base; a piece without one gets its base's |
| Loaded | a Common is made plain again |
| Loaded | a base no longer in the catalog rolls a fallback modifier from BaseModifiers |

## System flow

```mermaid
flowchart LR
    HERO["hero: level, class paths,<br/>DROP / LOOTLEVEL / magic find"] --> REQ["roll request"]
    DUN["dungeon: level"] --> REQ
    REQ --> ROLL["item roll"]
    CAT[("Weapons, Armor, TierDistribution,<br/>RarityTable, ItemMods, Modifications,<br/>PrefixMaterialQuality, StatBonuses,<br/>MaterialBuilds, Actions")] --> ROLL
    CFG[("lootSystem.itemGeneration")] --> ROLL
    ROLL --> ITEM["item"]
    ROLL --> SPEC["roll record"]
    ITEM --> BAG["loot reveal → bag"]
```

- **Owns**: nothing persistent; per roll, the affinity sets, open / closed pools and used families.
- **Reads**: the request, the hero (class paths, worn DROP / LOOTLEVEL rules, magic find), the catalogs and knobs.
- **Writes**: one item and its roll record.
- **Events**: none raised; rolls happen outside combat (dungeon end, trade-up, new game).
- **Order**: steps 1–12 as above; the material is fixed before any line; cards roll last but are counted in step 9.

## Data and knobs

| Data set | Feeds |
|---|---|
| Weapons / Armor | step 5 bases (`class`, `tier`, `damageMin/Max`, `attackSpeed`, `defenseMin/Max`, attributes, `extraActionSlots*`, `minActionBonuses`, `tags`, `attributeRequirements`) and step 8 `modifier` |
| TierDistribution | step 4, one row per level (`Level`, `Tier1`..`Tier5`) |
| RarityTable | step 6 (`Name`, `Weight`, `MinLevel`), step 9 (`MinLines`, `MaxLines`, `Explode`) |
| ItemMods | steps 9–10: families (`family`, `pool`, `affix`, `kind`, `suffixKind`, `template` / `statType` / `parts`, `weight`, `tags`, `slots`, `materials`, `integer`) and tiers (`keyword`, `min`, `max`, `level`, `slotLevel`, `weight`, `maxRarity`, `slots`) |
| Modifications | `mod` templates (`Effect`, `crossWire` rule text) |
| PrefixMaterialQuality | step 7 material rows (`Name`, `ItemRank`, `Effect`, `MinValue`) and the Quality family's rows |
| StatBonuses | `suffix` templates |
| MaterialBuilds | material keyword and event for the material affinity set |
| Actions | step 11 candidates (tags, weight) |
| BaseModifiers | fallback modifiers for loaded items whose base is gone |
| Card set ItemMods / Modifications | extra families join when their name is free. The ground-up set adds 92: 78 material-locked material-pool prefixes (Etched Bone, Bound Iron, ...) and 14 mechanic-pool families (13 prefixes such as Steady, Deep, Warded, which never roll, and the rare suffix "of Long Reach") |

| Knob (`lootSystem.itemGeneration`) | Value | Step |
|---|---|---|
| `slotWeights` | weapon 4, head / chest / legs / feet 1 | 2 |
| `heroClassShare` | 0.40 | 3 |
| `weaponSpeedPerTier` | 0.04 | 5 |
| `attributePerItemLevel` | 0.02 | 5 |
| `itemLevelRollUp` | 0.10 · 0.5 · 5 | 1 |
| `rarityByDungeonLevel` | empty (fixed weights); the draft patch sets it, see step 6 | 6 |
| `rarityRollUp` | 0.02 · 1.0 · 5 | 6 |
| `tierRollUp` | 0.08 · 0.5 · 2 | 10 |
| `magicFindRollUpScale` | 1.0 | roll-ups |
| `weaponClassMaterialShare` / `armorClassMaterialShare` | 0.9 / 0.5 | 7 |
| `guaranteedActionLines` | 1 | 9, 11 |
| `suffixKinds` | Common [common]; Uncommon [uncommon]; Rare, Epic [rare]; Legendary [uncommon, rare]; Mythic [common, uncommon, rare] | 9 |
| `poeticSuffixChance` | 0 | 9 |
| `poolWeights` | stat 50, material 25, action 15, mechanic 0 | 10 |
| `affinity.materialMatch` / `slotMatch` / `dungeonMatch` | 2.5 / 1.75 / 1.5 | 8–11 |
| `affinity.coherencePerMatch` / `coherenceCap` / `cap` / `poolTiltCap` | 0.25 / 2 / 8 / 3 | 8–11 |
| `affinity.tierWindow` | 3 | 10 |
| `affinity.materialTags` / `slotTags` | per material / per slot token lists | 8 |
| `bareCommonChance` | 0.5 | 9 |
| `hybridPartShare` | 0.6 | 10 |
| `weaponActionClassShare` | 0.7 | 11 |
| `skillTreeActionsOnItems` | true (draft patch: false) | 11: whether actions a skill tree node unlocks can roll |
| `actionsByWeaponType` | false (draft patch: true) | 11: weapons roll own class (hybrids included) or neutral actions, armor neutral only; the first card is exempt |
| `commonsArePlain` | true | 12, load |
| `animalPackPieces` / `animalPackMultiplier` | 2 / 2.0 | equip |
| `implicitPercentPerItemLevel` | 0.01 | fallback modifier only |

Rarity weights: `rarityByDungeonLevel`, else `itemAffixByRarity.rarityWeights` (else RarityTable `Weight`).

## Connections

- Reads: [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md) (class paths),
  [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md) (DROP, LOOTLEVEL, FIND),
  [../04-cards/card-data-model.md](../04-cards/card-data-model.md) (gear-rollable cards).
- Read by: [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md), [equipment-and-inventory.md](equipment-and-inventory.md),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md), [../10-tools/mcp-server.md](../10-tools/mcp-server.md).
