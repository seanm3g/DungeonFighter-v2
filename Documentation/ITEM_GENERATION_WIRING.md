# Item generation wiring

How one item is rolled: every step from "the dungeon is cleared" to a named item in the bag, which data file and knob
feeds each step, and what happens to the item after it drops. This is the guide; the design history is in
[ITEM_GENERATION_REDESIGN_2026-11-14.md](ITEM_GENERATION_REDESIGN_2026-11-14.md) and
[BASE_MODIFIERS_2026-11-17.md](BASE_MODIFIERS_2026-11-17.md). The rule language the lines are written in is
[RULE_WIRING.md](RULE_WIRING.md).

Code: `Code/Data/ItemGeneration/ItemRoller.cs` (the whole sequence), `ItemRollRequest.cs` (what to roll, and the
`ItemRollSpec` record of what was rolled), `BaseModifierRoller.cs` (the base's built-in rule), `ItemModTable.cs`
(ItemMods.json families, tiers, pools, suffix kinds, rarity order), `AnimalPacks.cs` (the pack rule at equip time);
`Code/Data/LootGenerator.cs` (entry points), `Code/Data/LootTierCalculator.cs` (tier roll), `Code/Data/LootContext.cs`
(hero class tags, DROP rules), `Code/Data/ItemMaterialRules.cs` (material families), `Code/Data/LootBonusApplier.cs`
(material prefix, tags), `Code/Items/CommonItemRules.cs` (what a Common may carry), `Code/Data/ItemGenerator.cs`
(`ComposeRolledItemName`), `Code/Data/ItemSaveMigration.cs` (load-time fixes), `Code/Config/Items/ItemGenerationConfig.cs`
(every knob, `lootSystem.itemGeneration` in a balance patch).

## 1. The sequence at a glance

```
ItemRollRequest ─► 1 item level ─► 2 slot ─► 3 class ─► 4 tier ─► 5 base ─► 6 rarity ─► 7 material
                                                                                            │
   name ◄─ 12 finish ◄─ 11 actions ◄─ 10 weighted lines ◄─ 9 suffixes ◄─ 8 base modifier + influence
```

What feeds what: a value decided early is read by several later steps.

```mermaid
flowchart LR
    REQ["ItemRollRequest<br/>hero, levels, pins"] --> IL["1 Item level"]
    IL --> TIER["4 Tier"]
    REQ --> SLOT["2 Slot"]
    REQ --> CLS["3 Class"]
    SLOT --> BASE["5 Base"]
    CLS --> BASE
    TIER --> BASE
    IL --> BASE
    IL --> RAR["6 Rarity"]
    BASE --> MAT["7 Material"]
    RAR --> MAT
    BASE --> MOD["8 Base modifier"]
    MOD --> INF[("influence tokens")]
    MAT --> INF
    BASE --> INF
    RAR -->|"item rarity: line count, kinds"| SUF["9 Suffixes"]
    RAR -->|"drop rarity: tier gates"| LINES["10 Weighted lines"]
    IL -->|"tier level gates"| LINES
    MAT -->|"material-locked families"| LINES
    INF -->|"tilt"| SUF
    INF -->|"tilt"| LINES
    INF -->|"tilt"| ACT["11 Actions"]
    SUF --> LINES --> ACT --> FIN["12 Finish + name"]
    LINES -.->|"each line adds tags"| INF
    ACT -.->|"card tags"| INF
```

| # | Step | Decides | Data | Knobs (`lootSystem.itemGeneration`) | Stream |
|---|---|---|---|---|---|
| 1 | Item level | loot level, then roll-up | — | `itemLevelRollUp` | `ilvl` |
| 2 | Slot | weapon / head / chest / legs / feet | — | `slotWeights` | `base` |
| 3 | Class | which class's bases | hero class paths | `heroClassShare` | `base` |
| 4 | Tier | 1–5 | TierDistribution.json | — | `tier` |
| 5 | Base | the catalog row; damage / defense / slots | Weapons.json, Armor.json | `weaponSpeedPerTier`, `attributePerItemLevel` | `base` |
| 6 | Rarity | drop rarity, then roll-up | RarityTable.json | `rarityRollUp`, `itemAffixByRarity.rarityWeights` | `rarity`, `rarity-up` |
| 7 | Material | the piece's material (and so its ONMATERIAL trigger) | Modifications.json material rows, MaterialBuilds.json | `weaponClassMaterialShare`, `armorClassMaterialShare` | `material` |
| 8 | Base modifier | the built-in rule, values rolled | `modifier` column of the base | — | `implicit` |
| 9 | Line count + suffixes | how many lines; descriptor / animal / poetic suffix | RarityTable.json, ItemMods.json | `suffixKinds`, `poeticSuffixChance` | `explode`, `suffixes`, `lines` |
| 10 | Weighted lines | each remaining line's pool, family, tier, value | ItemMods.json, Modifications.json | `poolWeights`, `influenceAffinity`, `influenceCap`, `tierRollUp`, `hybridPartShare` | `pools`, `lines` |
| 11 | Actions | the cards the piece grants | Actions.json (gear-rollable cards) | `guaranteedActionLines`, `weaponActionClassShare` | `lines` |
| 12 | Finish | tags, requirements, Common strip, name | — | `commonsArePlain` | — |

**Streams.** One item seed (from the request, else the loot RNG) feeds a separate `Random` per stage:
`ItemRoller.Stream(seed, stage)` hashes the seed with the stage name. Adding a roll to one stage never shifts another
stage's results, so a seeded tool run stays comparable after a change to, say, the suffix step. Note that 2, 3 and 5
share `base`, and 9's suffix lines, 10 and 11 share `lines`.

**Every decision is recorded.** `LootGenerator.Roll(request, out ItemRollSpec spec)` returns the spec: seed, loot
level, item level, slot, class, tier, base, rarity, drop rarity, material, base modifier and its first value, every
line (pool, family, tier, keyword, value, rolled up or not, re-routed from which pool), every roll-up, and any filter
the base pick had to loosen (`Relaxed`: class, tier). The Item Generation lab (`ItemGenerationLabService`) and
`LootStatsRunner` read it; `ItemRollerTests` checks it.

## 2. Who calls the roller

Every rolled item goes through `ItemRoller` via `LootGenerator`. The request (`ItemRollRequest`) is a set of
constraints, not a different pipeline: unset fields roll normally.

| Caller | Entry | Request |
|---|---|---|
| Dungeon reward (`RewardManager`) | `GenerateLoot(heroLevel, dungeonLevel, hero, theme)` | hero + levels; everything rolls |
| New-game bonus armor (`GameInitializer`) | `GenerateNewGameBonusLoot(hero)` | `DungeonLevel = 1`, `Weapon = false`, `ExcludeStarter = true` |
| Trade-up (`InventoryTradeUpHandler`, `InventoryOperations`) | `GenerateTradeUp(tier, ilvl, weapon, rarity, hero)` | fixed `ItemLevel`, `Tier`, `Rarity`, weapon or armor; no item-level or rarity roll-up |
| Item Generation lab, MCP loot tools, sims | `Roll(request)` / `GenerateLoot` | anything; `ForcedMaterial` / `ForcedAffix` for `DUNGEONSIM --material / --affix` |

Not rolled: **starter gear** (`StarterCatalogItems`, the starting weapon in `GameInitializer`) and **Action Lab**
pieces (`ActionLabWeaponFactory`, `ActionLabArmorFactory`) are built straight from their catalog row and call
`BaseModifierRoller.ApplyCatalogModifier` for the base's rule. They skip steps 1–4, 6, 9–11.

**Request fields**

| Field | Effect |
|---|---|
| `HeroLevel`, `DungeonLevel` | the loot-level formula (step 1) |
| `ItemLevel` | overrides the formula; also turns off the item-level roll-up and LOOTLEVEL rules |
| `Hero` | class tags (step 3), DROP rules (step 7), LOOTLEVEL rules (step 1), magic find (roll-ups) |
| `DungeonTheme` | carried on the `LootContext`; no step reads it today |
| `Slot` / `Weapon` / `WeaponType` | pin the slot; `WeaponType` also pins the class and the base's type |
| `Class`, `Tier`, `Rarity` | pin that step (a pinned rarity has no roll-up) |
| `AllowRollUps` | false turns off all three roll-ups |
| `ExcludeStarter` | skip `starter`-tagged bases when anything else fits |
| `MagicFind` | 0–100, overrides the hero's; scales every roll-up chance |
| `ForcedMaterial`, `ForcedAffix` | tool overrides (step 7, after step 11) |
| `Seed` | the item seed |

## 3. Step by step

### 1. Item level

```
loot level = clamp(1, 100,  dungeon level + LOOTLEVEL rules)
item level = loot level + item-level roll-up            (capped at 100)
```

```mermaid
flowchart TD
    A{"ItemLevel set<br/>on the request?"} -->|yes| B["item level = ItemLevel<br/>no roll-up, no LOOTLEVEL"]
    A -->|no| C["loot level = dungeon level<br/>+ LOOTLEVEL rules, clamp 1–100"]
    C --> D{"AllowRollUps?"}
    D -->|no| E["item level = loot level"]
    D -->|yes| F["item-level roll-up<br/>10%, decay 0.5, max 5"]
    F --> G["item level = loot level + steps<br/>cap 100"]
```

The hero's level plays no part (since 2026-12-30; before, over-levelled heroes got lower loot). A hero passive `WHILE -> LOOTLEVEL n`
(`CrossWires.Passive(hero, "LOOTLEVEL")`) adds levels. A request with `ItemLevel` set uses it as is.

**Roll-ups** (`RollUpRule`): after a ranked roll, a `chance` to step up one rank; each success rolls again at
`chance × decay`, at most `max` steps. Every chance is × (1 + magic find / 100 × `magicFindRollUpScale`).

```mermaid
flowchart LR
    S["steps = 0<br/>p = chance × magic find scale"] --> Q{"steps < max<br/>and d100 < p?"}
    Q -->|yes| U["steps + 1<br/>p = p × decay"] --> Q
    Q -->|no| R["return steps"]
```

| Roll-up | Chance | Decay | Max | Where |
|---|---|---|---|---|
| `itemLevelRollUp` | 10% | 0.5 | 5 | step 1 |
| `rarityRollUp` | 2% | 1.0 (none) | 5 | step 6 |
| `tierRollUp` | 8% | 0.5 | 2 | each prefix / suffix line, step 9–10 |

Item level is the one number the rest of the roll reads: tier table row, armor scaling, rarity unlocks, and which mod
tiers can roll.

### 2. Slot

`slotWeights` (weapon 4, head / chest / legs / feet 1 each, so half of all drops are weapons). `Slot` pins it;
`WeaponType` or `Weapon = true` forces weapon; `Weapon = false` drops weapon from the weights.

```mermaid
flowchart TD
    S1{"Slot pinned?"} -->|yes| S2["that slot"]
    S1 -->|no| S3{"WeaponType pinned<br/>or Weapon = true?"}
    S3 -->|yes| S4["weapon"]
    S3 -->|no| S5["weighted pick<br/>weapon 4 · head 1 · chest 1 · legs 1 · feet 1<br/>(Weapon = false drops weapon)"]
```

### 3. Class

The class decides which bases are in the pool (every base belongs to one class).

1. A pinned `WeaponType` → that weapon's class (Mace barbarian, Sword warrior, Dagger rogue, Wand wizard).
2. A pinned `Class` → that class.
3. The hero's class tags (`LootContext.ResolveHeroClassTags`: the top class-point path, plus the second when it has
   points; else the equipped weapon's class). With `heroClassShare` (40%) an even pick among them, else an even pick
   among the other classes. No hero, or a hero in all four → an even pick of the four.

```mermaid
flowchart TD
    C1{"WeaponType pinned?"} -->|yes| C2["that weapon's class"]
    C1 -->|no| C3{"Class pinned?"}
    C3 -->|yes| C4["that class"]
    C3 -->|no| C5{"hero has 1–3<br/>class tags?"}
    C5 -->|"no (no hero, or all 4)"| C6["even pick of the 4 classes"]
    C5 -->|yes| C7{"d100 < 40%<br/>heroClassShare?"}
    C7 -->|yes| C8["even pick among the hero's classes"]
    C7 -->|no| C9["even pick among the other classes"]
```

### 4. Tier

`LootTierCalculator.RollTier(item level)` reads the TierDistribution.json row for that level (Tier1..Tier5 percent).
L1 is 93% tier 1 / 7% tier 2; they are even at L12 and tier 2 leads from L13. `Tier` pins it.

### 5. Base

`PickBase` filters the catalog (Weapons.json for weapons, else Armor.json rows of that slot):

1. `WeaponType` pinned → that type's rows only. `ExcludeStarter` → drop `starter` rows if anything else remains.
2. Rows with **this tier and this class**.
3. None → **this tier, any class** (spec `Relaxed: class`).
4. None → **the nearest tier** (lower wins a tie), this class first, then any class (spec `Relaxed: tier`).
5. An even pick among what is left. The item's class becomes the row's class.

```mermaid
flowchart TD
    B0["catalog rows for the slot<br/>(only the pinned weapon type, if any)"] --> B1{"ExcludeStarter and<br/>non-starter rows exist?"}
    B1 -->|yes| B2["drop starter rows"] --> B3
    B1 -->|no| B3{"rows with this tier<br/>AND this class?"}
    B3 -->|yes| P["even pick"]
    B3 -->|no| B4{"rows with this tier,<br/>any class?"}
    B4 -->|"yes · Relaxed: class"| P
    B4 -->|no| B5["nearest tier (lower wins a tie)<br/>this class first, else any class<br/>Relaxed: tier"] --> P
    P --> W{"weapon?"}
    W -->|yes| BW["damage: whole number in damageMin..damageMax<br/>swing: attackSpeed × (1 − 4% × (tier − 1))<br/>extra slots roll"]
    W -->|no| BA["defense roll → ScalePieceArmor(ilvl, tier)<br/>attributes × (1 + 2% × (ilvl − 1))<br/>extra slots roll"]
```

**Weapon** (`BuildWeapon`): damage = a whole number in the row's `damageMin..damageMax` (the tier is already in the
range; item level does not scale it). Swing time = `attackSpeed × (1 − weaponSpeedPerTier × (tier − 1))` (4% faster
per tier). Extra strip slots roll in `extraActionSlotsMin..Max` (else the fixed `extraActionSlots`).

**Armor** (`BuildArmor`): defense rolls in `defenseMin..defenseMax` (else the fixed `armor`), then
`EquipmentScaling.ScalePieceArmor(rolled, slot, item level, tier)` (neutral in `Arik-balance-test-2-draft`: its own
`Armor.json` lists the final base armor). Catalog STR / AGI / TEC / INT ×
(1 + `attributePerItemLevel` × (item level − 1)), 2% per level. Hit / combo / crit, catalog attack speed and
`minActionBonuses` (heads: at least one action) are copied. Extra slots roll as for weapons.

Both keep the row's `tags`, attribute requirements, and its `modifier` template for step 8.

### 6. Rarity

`RarityTable.json` rows unlocked at this item level (`MinLevel`), picked by `Weight` (a patch's
`itemAffixByRarity.rarityWeights` replaces a row's weight). Today every row unlocks at L1:

| Rarity | Weight | ≈ share | Lines (min–max) | Explode |
|---|---|---|---|---|
| Common | 90000 | 90% | 1–2 | 0.5 |
| Uncommon | 8500 | 8.5% | 2–4 | 0.3 |
| Rare | 1200 | 1.2% | 4–6 | 0.35 |
| Epic | 250 | 0.25% | 5–7 | 0.4 |
| Legendary | 45 | 0.05% | 6–8 | 0.45 |
| Mythic | 5 | 0.005% | 6–10 | 0.5 |

**Rarity roll-up**: 2% per step, no decay, up to 5 steps, stopping at a rarity not yet unlocked. The roll-up and
the first roll are kept apart:

```mermaid
flowchart TD
    R0{"Rarity pinned?"} -->|yes| R1["drop rarity = item rarity = pinned<br/>no roll-up"]
    R0 -->|no| R2["weighted pick among rows<br/>with MinLevel ≤ item level"]
    R2 --> R3["drop rarity"]
    R3 --> R4{"roll-up step?<br/>2%, up to 5"}
    R4 -->|hit| R5{"next rarity<br/>unlocked?"}
    R5 -->|yes| R6["rarity + 1"] --> R4
    R5 -->|no| R7
    R4 -->|miss| R7["item rarity"]
    R7 --> U1["line count · suffix kinds · name<br/>Common rules · armor material pool"]
    R3 --> U2["mod tier gates (maxRarity)"]
    R1 --> U1
    R1 --> U2
```

| Uses the **rolled-up** rarity (`Item.Rarity`) | Uses the **drop** rarity (`Item.DropRarity`) |
|---|---|
| line count, suffix kinds, the name, the Common rules, the armor material pool (step 7) | which mod tiers can roll (`maxRarity` gates) |

So a Common that rolls up to Uncommon gets Uncommon's line count but can still roll the common-only "Uncanny" tiers.
`Rarity` pinned → no roll and no roll-up.

### 7. Material

The material is set before any line rolls, because lines (material-locked families) and the influence tilt read it.

| Piece | Rule |
|---|---|
| Weapon | `weaponClassMaterialShare` (90%): one of its class weapon's three family materials, evenly; else any of the 12 set materials |
| Armor | `armorClassMaterialShare` (50%): one of its class's three; else an even pick among material rows (Modifications.json, `prefixCategory` MATERIAL) whose `ItemRank` is at or below the item's rarity. The 12 set materials are Common rank (always in); class-less ones join with rarity (Stone at Common, Unknown Uncommon, Strange Rare, Celestial Epic). Then each `WHILE -> DROP <class> n%` rule on the hero rolls its chance to swap in one of that class's three |
| Forced | `ForcedMaterial` / `ItemRoller.ToolForcedMaterial` override all of the above |

```mermaid
flowchart TD
    M0{"weapon?"}
    M0 -->|yes| M1{"d100 < 90%?"}
    M1 -->|yes| M2["one of the class weapon's<br/>3 family materials"]
    M1 -->|no| M3["any of the 12 set materials"]
    M0 -->|no| M4{"d100 < 50%?"}
    M4 -->|yes| M2
    M4 -->|no| M5["even pick: material rows<br/>with ItemRank ≤ item rarity"]
    M5 --> M6["each WHILE → DROP class n% rule:<br/>on a hit, swap to that class's family"]
    M2 --> M7{"ForcedMaterial?"}
    M3 --> M7
    M6 --> M7
    M7 -->|yes| M8["forced material"] --> M9
    M7 -->|no| M9["ApplySpecificMaterial<br/>material prefix on the item"]
    M9 --> M10["ONMATERIAL on this piece =<br/>the material's event"]
```

Families (`ItemMaterialRules`): Mace / barbarian = Bone, Steel, Iron; Sword / warrior = Bronze, Gold, Mithril;
Dagger / rogue = Glass, Obsidian, Shadow; Wand / wizard = Willow, Silver, Crystal.

`LootBonusApplier.ApplySpecificMaterial` replaces any material prefix with the chosen one (the material row's clone).
The material adds no line and no rule of its own: what it gives the piece is **which event `ONMATERIAL` means** on it
(Bone: take a hit, Glass: crit, Willow: combo, ...; see `MaterialTrigger` and RULE_WIRING.md), and it counts toward
that material's set.

### 8. Base modifier and influence

**Base modifier** (`ApplyImplicit` → `BaseModifierRoller.FromCatalog`). Every base row carries one fixed rule in its
`modifier` column (written by `Scripts/build-item-mods.py`). Each `{lo-hi}` in it becomes a whole number in that range;
the rule text never changes. It is stored on `Item.ImplicitRule` and becomes the item's first rule in the hero's rule
book. Since 2026-11-30 every item carries it, Commons and starters included, and every one is an `ONMATERIAL` trigger,
so the base says *what* happens and the material says *when*:

```
Bludgeon (Mace, T1):   ONMATERIAL EVERY 2 -> APPLY stagger 1
Band (head, T1):       ONMATERIAL EVERY 2 -> APPLY burn 1
```

Tiers grow in complexity (1 a status or resource, 2 a condition, 3 a skill / set / store link, 4 bends a rule, 5 two
lines where the first feeds the second; BASE_MODIFIERS_2026-11-17.md). A template that fails to parse gives the piece
no modifier, silently; `DF.exe RULELINT` is where that shows up.

**Influence** (`BuildInfluence`). The roller keeps a set of tokens describing the piece, and later picks lean toward
families, pools and actions whose tags match it. It starts as:

| Source | Tokens |
|---|---|
| Base modifier | statuses / stores it APPLYs, ADDs or boosts; tags, classes, targets and weapons in its conditions; the tags of an action it names |
| Base | the class, the slot, the weapon type |
| Slot event family | every listenable event in the slot's family (`ListenerAffix.SlotFamily`) |
| Material | the material, and its MaterialBuilds.json keyword, WHEN token and class |

Each rolled line then adds its family name and tags; each action adds its card tags. So a piece drifts: the first
barbarian-tagged line makes the next barbarian-tagged line likelier.

```
tilt(tags) = min(influenceCap, 1 + influenceAffinity × matching tags)      (defaults: cap 3, affinity 0.5)
```

Tokens are compared lower-case with spaces, `_` and `-` removed.

```mermaid
flowchart TD
    I0["base row's modifier template"] --> I1["each {lo-hi} → whole number"]
    I1 --> I2{"every line parses?"}
    I2 -->|no| I3["no modifier (silent)"]
    I2 -->|yes| I4["Item.ImplicitRule"]
    I4 --> I5["statuses, stores, tags,<br/>classes, named cards"]
    I5 --> INF[("influence set")]
    I6["class · slot · weapon type"] --> INF
    I7["slot's listenable events"] --> INF
    I8["material + its keyword, WHEN, class"] --> INF
    INF --> T["tilt = min(3, 1 + 0.5 × matching tags)"]
    T --> P["pool, family, suffix and card picks"]
    P -->|"each rolled line adds<br/>its family + tags"| INF
```

### 9. Line count and suffixes

**Line count** (`PlanLineCount`): the rarity's `MinLines`, then while below `MaxLines`, an `Explode` chance to add one
more (stream `explode`). Everything after this fills that count:

```
line count = actions (guaranteed)  +  suffixes  +  weighted lines
```

Steps 9–11 together:

```mermaid
flowchart TD
    L0["line count = MinLines<br/>+1 per Explode hit, up to MaxLines"] --> L1{"Common?"}
    L1 -->|yes| L2["actions = 0"]
    L1 -->|no| L3["actions = guaranteedActionLines (1)"]
    L2 --> L4["suffix kinds for the item rarity<br/>trim to lines left, highest kind first"]
    L3 --> L4
    L4 --> L5["each kind: family by weight × tilt<br/>up to 3 tries → RollModLine"]
    L5 --> L6["weighted = count − actions − suffixes"]
    L6 --> L7{"weighted lines left?"}
    L7 -->|yes| L8{"any open pool?"}
    L8 -->|"no · line lost"| L7
    L8 -->|yes| L9["pick pool:<br/>poolWeights × pool tilt"]
    L9 -->|action| L10["actions + 1"] --> L7
    L9 -->|"stat / material"| L11["RollModLine"]
    L11 -->|rolled| L7
    L11 -->|failed| L12["pool fails + 1<br/>3 fails closes it"] --> L8
    L7 -->|no| L13["actions = max(actions, minActionBonuses)<br/>(not on Commons)"]
    L13 --> L14["RollAction × actions"]
```

**Guaranteed actions**: `guaranteedActionLines` (1) are reserved first, except on a Common (0). They roll last
(step 11) but are counted here.

**Suffixes** (`RollSuffixes`) come out of the count, never on top of it. One of each kind at most:

| Kind | What | Example | Pool | Rarities that get it |
|---|---|---|---|---|
| common | descriptor | of Might | stat (single stat) | Common, Mythic |
| uncommon | animal (pack-able, §5) | of the Bear | stat (single stat or hybrid creature) | Uncommon, Legendary, Mythic |
| rare | poetic phrase | Tasted of Blood | mechanic (rule lines, `Extra Action Slot`) | Rare, Epic, Legendary, Mythic |

`suffixKinds` maps rarity → kinds; `poeticSuffixChance` (0) gives other rarities a chance at a poetic phrase; a
Common never gets one. If the kinds outnumber the lines left after actions, the highest kinds are kept. Each kind
picks a family by `weight × tilt` among allowed families (§4) with an eligible tier, up to 3 tries. A suffix line then
rolls exactly like a weighted line (tier, roll-up, value), below.

The **mechanic pool is reached only through the poetic suffix**: its `poolWeights` entry is 0 and every mechanic
family is a rare suffix. So rule lines like Vampiric or Thorned appear on Rare and up.

### 10. Weighted lines

Each remaining line, one at a time (so each one tilts the next):

1. **Pool.** Open pools: weight > 0, not closed, something eligible left (a Common: stat only). Pick by
   `poolWeights[pool] × pool tilt` (the best tilt among the pool's eligible families; action's tilt is 1).

   | Pool | Default weight | Holds |
   |---|---|---|
   | stat | 50 | prefixes: Brutality (damage), Aim, Menace (crit), Poise, Swiftness, Flurry, Amplify, Quality; hybrid prefixes Savage, Flowing, Precise, Echoing |
   | material | 25 | prefix rule lines: Listening, Attuned, Charged-Up, Doubled, Grim, Resonant, ... (RULE / LISTEN / TUNE / COUNTSDOUBLE rows); a card set adds material-locked ones |
   | action | 15 | one more card on the piece (rolled in step 11) |
   | mechanic | 0 | (rare suffixes only, step 9) |

2. **Action** → count one more action for step 11; done.
3. **Family.** Eligible prefix families of that pool (suffix families never roll here), picked by `weight × tilt`.
4. A pool whose pick fails 3 times (e.g. a listener with no event for this slot) closes; if every pool is closed the
   line is lost.

**Allowed family** (`FamilyAllowed`): not already on the item; its `slots` allow the slot; its `materials` (if any)
include the item's material; and by kind:

| Kind | Extra rule |
|---|---|
| `stat` | one line per stat: "of Might" and "of the Bear" (both STR) never share an item |
| `mod` | its Modifications.json template exists; a listener needs the slot to have an event family; one Quality line per item |
| `suffix` | its StatBonuses template exists |
| `hybrid` | every part exists and is itself still allowed (a hybrid and its own single stat never share an item) |
| `slots` | always |

**Eligible tier** (`EligibleTiers`): the tier's `level` (or `slotLevel[slot]`) ≤ item level, its `slots` allow the
slot, and the **drop** rarity ≤ its `maxRarity` (the "Uncanny" tiers are `maxRarity: Common`).

**Rolling the line** (`RollModLine`):

```mermaid
flowchart TD
    F0["eligible families: unused · slot · material ·<br/>kind rule · has an eligible tier"] --> F1["family by weight × tilt<br/>(suffixes arrive with theirs chosen)"]
    F1 --> F2["eligible tiers: level ≤ ilvl · slot ·<br/>drop rarity ≤ maxRarity"]
    F2 --> F3["tier by tier weight"]
    F3 --> F4{"tier roll-up?<br/>8%, decay 0.5, max 2"}
    F4 -->|hit| F5["up the family's ladder<br/>ignores item level"] --> F6
    F4 -->|miss| F6["value: uniform in min..max<br/>integer or 2 decimals"]
    F6 --> K{"kind"}
    K -->|stat| K1["StatBonus of statType"]
    K -->|suffix| K2["StatBonuses template clone"]
    K -->|mod| K3["Modifications template clone<br/>listener rolls its event"]
    K -->|slots| K4["+n strip slots"]
    K -->|hybrid| K5["each part at the same tier,<br/>60% of its range"]
    K1 --> Z["family used · family + tags join influence"]
    K2 --> Z
    K3 --> Z
    K4 --> Z
    K5 --> Z
```

1. Tier: an eligible tier by tier `weight` (higher tiers usually weigh more: 100 / 140 / 180).
2. Tier roll-up (8%, decay 0.5, max 2): step up the family's ladder (tiers this slot and rarity allow, ordered by
   max value), **ignoring item level**.
3. Value: uniform in the tier's `min..max`; whole numbers if the family is `integer`, else 2 decimals.
4. Materialize:

   | Kind | Becomes |
   |---|---|
   | `stat` | a `StatBonus` of `statType`, named by the tier keyword |
   | `suffix` | a clone of the StatBonuses template, renamed |
   | `mod` | a clone of the Modifications.json template, named by the keyword, `RolledValue` = value (`{n}` in a rule). A listener rolls its event from the slot family (`ListenerAffix.RollEvent`); a RULE line's description becomes its rule text |
   | `slots` | +n combo strip slots and an EXTRASLOTS line |
   | `hybrid` | each part rolls at the same tier index at `hybridPartShare` (60%) of its range, as its own line under the hybrid's keyword; the parts count as used |

5. Each line keeps an `ItemModLineInfo` (pool, family, tier, prefix/suffix, keyword, rolled up, suffix kind): combat,
   saves, tooltips and the name read it.

### 11. Actions

`actions` = guaranteed + action-pool picks, raised to the base's `minActionBonuses` (not on a Common). Each
(`RollAction`):

1. Candidates: Actions.json cards that can roll on gear (`GearActionPools.CanRollOnGear`: not starters, `unique`
   rows or set converts) and not already on the piece.
2. A weapon: with `weaponActionClassShare` (70%) only its own class's cards (`class, <class>` tags; hybrids count),
   else the rest. Other slots: the whole pool.
3. Pick by `max(1, weight) × tilt(card tags)`; the card's tags join the influence.

```mermaid
flowchart TD
    A0["gear-rollable cards<br/>not already on the piece"] --> A1{"weapon?"}
    A1 -->|yes| A2{"class cards exist and<br/>(d100 < 70% or no others)?"}
    A2 -->|yes| A3["its class's cards"]
    A2 -->|no| A4["every other card"]
    A1 -->|no| A5["whole pool"]
    A3 --> A6["pick by max(1, weight) × tilt(card tags)"]
    A4 --> A6
    A5 --> A6
    A6 --> A7["card added · its tags join influence"]
```

A weapon also always grants its type's basic card (`GearActionNames`), outside the line count, so a Common weapon
never leaves the strip empty.

### 12. Finish

```mermaid
flowchart TD
    Z0{"ForcedAffix?"} -->|yes| Z1["replace / strip / add a line"] --> Z2
    Z0 -->|no| Z2["material + suffix tags join item tags"]
    Z2 --> Z3["attribute requirements recomputed"]
    Z3 --> Z4["roll-ups recorded"]
    Z4 --> Z5{"Common?"}
    Z5 -->|yes| Z6["strip actions (not starters)<br/>and mechanic prefixes<br/>keep stats, material, modifier"] --> Z7
    Z5 -->|no| Z7["name: [Uncanny] prefix Material Base suffixes"]
```

1. `ForcedAffix` (tools): `mod:Name` replaces one line of that family's pool with it; `mod:-` strips stat prefixes;
   `stat:TYPE` adds that stat; `stat:-` strips stat suffixes; `stat:-TYPE` both.
2. Tags: material prefix tags and suffix (animal) tags join the item's tags.
3. Attribute requirements recomputed from the base plus every line.
4. Roll-ups recorded on `Item.RollUps` (`ilvl+n`, `rarity>X`, `tier:Family+n`).
5. **Common rules** (`CommonItemRules.MakePlain`, `commonsArePlain`): a Common keeps its stats, material and base
   modifier and loses its actions (starters keep theirs) and any mechanic prefix (material- or mechanic-pool line,
   RULE / LISTEN / affix template). The roller already avoids these on a Common; this catches a forced affix.
6. **Name** (`ComposeRolledItemName`):

   ```
   [Uncanny] [best prefix keyword] [Material] Base [common suffix] [animal suffix] [poetic suffix]
   ```

   "Best" = the highest-tier line of that affix (first rolled wins ties); every line still shows on the tooltip. Any
   common-only ("Uncanny") line moves the word "Uncanny" to the front, once. A hybrid's parts share a keyword and
   print once.

## 4. Worked example

Illustrative (the numbers are picked from the real tables, not from one seed). A level 8 Barbarian clears a level 8
dungeon:

| Step | Roll | Result |
|---|---|---|
| 1 | 8 − (8 − 8) = 8; item-level roll-up misses (10%) | item level 8 |
| 2 | weapon 4 / 8 | weapon |
| 3 | 40% own class hits | barbarian |
| 4 | L8 row: 78% / 22% | tier 1 |
| 5 | T1 barbarian weapons → Bludgeon (Mace, 7–11, 1.07 s) | damage 9, swing 1.07 s |
| 6 | Uncommon (8.5%); rarity roll-up misses | Uncommon |
| 7 | 90% Mace family → Bone / Steel / Iron | Steel |
| 8 | `ONMATERIAL EVERY 2 -> APPLY stagger 1` | every 2nd Steel trigger staggers the foe |
|   | influence | barbarian, weapon, mace, attack-family events, steel, Steel's keyword / WHEN, stagger |
| 9 | Uncommon: 2 lines, explode 30% hits once, then misses | 3 lines = 1 action + 1 animal suffix + 1 weighted |
|   | animal suffix: Strength (tags str, strength, barbarian → tilt 1.5) | "of the Bear" (tier 3, L6), +24% STR |
| 10 | pool: stat 50 × tilt vs material 25 × tilt vs action 15 | stat → Brutality (barbarian tag), "Heavy" (L6) |
| 11 | weapon: 70% barbarian cards, by weight × tilt | one barbarian card |
| 12 | name | **Heavy Steel Bludgeon of the Bear** |

## 5. After the drop

```mermaid
flowchart LR
    IT["rolled item"] --> EQ{"equipped"}
    EQ --> RB["rule book: modifier, then lines<br/>slot order Weapon → Feet"]
    EQ --> OM["ONMATERIAL = material's event"]
    EQ --> ST["material set counts"]
    EQ --> PK["animal packs: 2 pieces → lines × 2"]
    EQ --> FB["DROP / LOOTLEVEL / FIND"]
    FB -.->|"next roll, steps 1 and 7"| NEXT["next item"]
    IT --> LD{"loaded"}
    LD --> MG["remap material · old implicit → modifier<br/>modifier shape changed → re-roll (seeded)"]
    LD --> CP["Common made plain again"]
    LD --> FBK["base gone → BaseModifiers.json fallback"]
```

| When | What | Code |
|---|---|---|
| Equipped | the base modifier and every RULE / LISTEN / affix-template line join the hero's rule book in slot order (Weapon → Feet) | `RuleBook.For` |
| Equipped | `ONMATERIAL` on each piece means its material's event | `MaterialTrigger` |
| Equipped | material set counts (2-piece gates; `SETCOUNT n` lines count extra) | `MaterialSetController` |
| Equipped | **pack rule**: `animalPackPieces` (2) pieces with the same animal suffix family → those lines × `animalPackMultiplier` (2). A hybrid creature (Griffin) is its own animal | `AnimalPacks` |
| Equipped | `WHILE -> DROP` / `LOOTLEVEL` / `FIND` lines on worn gear change the next rolls (steps 1 and 7) | `CrossWires.DropChances`, `CrossWires.Passive` |
| Loaded | legacy material names remapped; an old implicit trigger becomes its base's modifier; a modifier whose rule shape (numbers ignored) no longer matches its base's catalog rule re-rolls from the catalog, seeded by item name + base (so it is stable); a piece saved without one gets its base's | `ItemSaveMigration.Migrate` |
| Loaded | a Common is made plain again (actions, mechanic prefixes) | `CommonItemRules.MakePlain` |
| Loaded | a base no longer in the catalog rolls a fallback modifier from `GameData/BaseModifiers.json` | `BaseModifierRoller.Roll` |

## 6. Data files

| File | Feeds |
|---|---|
| Weapons.json / Armor.json | step 5 bases (class, tier, damage / defense range, attributes, slots, `minActionBonuses`, tags) and step 8 `modifier` |
| TierDistribution.json | step 4, one row per level |
| RarityTable.json | step 6 weights and unlocks; step 9 line counts |
| ItemMods.json | steps 9–10: families (`pool`, `affix`, `kind`, `suffixKind`, `template` / `statType` / `parts`, `weight`, `tags`, `slots`, `materials`, `integer`) and their tier ladders (`keyword`, `min`, `max`, `level`, `slotLevel`, `weight`, `maxRarity`, `slots`). Generated by `Scripts/build-item-mods.py` |
| Modifications.json | `mod` templates (prefix category, Effect, `crossWire` rule text) and the material rows (step 7) |
| StatBonuses (loot cache) | `suffix` templates |
| MaterialBuilds.json | material keyword / WHEN / class for influence |
| Actions.json | step 11 candidates (tags, weight) |
| BaseModifiers.json | fallback modifiers for saves whose base is gone; class tag lists |
| CardSets/&lt;id&gt;/ItemMods.json, Modifications.json | with a card set active, extra families join (a family name already taken is skipped). `groundup-2026-11-29` adds 92 material-locked prefix families (Etched Bone, Bound Iron, ...) |

## 7. Knobs

All under `lootSystem.itemGeneration` in a balance patch (defaults in `ItemGenerationConfig`):

| Knob | Default | Step |
|---|---|---|
| `slotWeights` | weapon 4, armor 1 each | 2 |
| `heroClassShare` | 0.40 | 3 |
| `weaponSpeedPerTier` | 0.04 | 5 |
| `attributePerItemLevel` | 0.02 | 5 |
| `itemLevelRollUp` / `rarityRollUp` / `tierRollUp` | 10%·0.5·5 / 2%·1.0·5 / 8%·0.5·2 | 1 / 6 / 10 |
| `magicFindRollUpScale` | 1.0 | roll-ups |
| `weaponClassMaterialShare` / `armorClassMaterialShare` | 0.9 / 0.5 | 7 |
| `guaranteedActionLines` | 1 | 9, 11 |
| `suffixKinds`, `poeticSuffixChance` | table in §3.9, 0 | 9 |
| `poolWeights` | stat 50, material 25, action 15, mechanic 0 | 10 |
| `influenceAffinity` / `influenceCap` | 0.5 / 3.0 | 8–11 |
| `hybridPartShare` | 0.6 | 10 |
| `weaponActionClassShare` | 0.7 | 11 |
| `commonsArePlain` | true | 9–12, load |
| `animalPackPieces` / `animalPackMultiplier` | 2 / 2.0 | equip |
| `implicitPercentPerItemLevel` / `implicitFlatPerItemLevel` | 0.01 / 0.02 | legacy trigger bundles and the fallback modifier only; catalog modifiers do not scale with item level |

Rarity weights: `itemAffixByRarity.rarityWeights`.

## 8. Loose ends found while writing this

Code and comments that disagree, or knobs that do less than they say. None changes a roll; listed so nobody trusts
the stale text.

- `ItemGenerationConfig.CommonsArePlain` says Commons get "no base modifier"; since 2026-11-30 they keep it
  (`CommonItemRules` is right).
- `ArmorData.Modifier` says "CrossWires WHILE rule(s)"; every modifier is an ONMATERIAL trigger now.
- `LootContext.ClassMaterialChance` says a DROP key can be a class tag **or a material name**; step 7 only acts on
  class tags (`ClassTags.WeaponOf`), so a `DROP Bone n%` rule does nothing to drops.
- `LootContext.DungeonTheme` / `EnemyArchetype` are carried but no step reads them.
- The armor material pool reads the rolled-up rarity, while lines read the drop rarity (by design for lines; not
  stated anywhere for materials).
- `ItemImplicitScaling` scales legacy trigger bundles; items carry none since 2026-11-18, so it only matters if they
  come back.
