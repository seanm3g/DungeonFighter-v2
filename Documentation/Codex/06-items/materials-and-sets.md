[Codex](../README.md) › [Items](README.md) › Materials and sets

# Materials and sets

Every piece of gear has a material. The material is the piece's **trigger**: an `ONMATERIAL` line on a Bone piece
fires when you take a hit, on Glass when you crit, on Willow when you combo. Materials also pay a small flat attribute,
group into sets (2+ worn pieces), and name the branches of the class skill trees, so one material is one archetype's
heartbeat across gear and skills.

**Zoom out:** [Items](README.md) · **Zoom in:** [RULE_WIRING.md](../../RULE_WIRING.md) (`ONMATERIAL`, owners),
[GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md) (per-material gear lines) · **Related:**
[base-modifiers-and-lines.md](base-modifiers-and-lines.md), [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
[../05-heroes/skill-trees.md](../05-heroes/skill-trees.md), [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)

## Design intent

- **Materials are triggers** (2026-11-29). The base modifier says what happens; the material says when. Swapping a
  Bone mace for a Glass one keeps the effect and moves it from "when hit" to "when you crit".
- **Any class wears any material** (2026-11-07). A class owns three materials only in the sense that its tree branches
  and its weapon's family use them; a material pays its own attribute whoever wears it.
- **One material, one archetype**: the twelve set materials are the twelve archetypes' heartbeats
  ([../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md#how-it-works)).
- **Material currencies are off** (`combat.materialCurrencies` false). RAGE, GRAZE and the other stores, set earn
  rules and converts stay in code behind the switch; their tests run with `MaterialTrigger.CurrenciesOverride = true`.

## How it works

### The materials

| Material | Family / class | Rank | Attribute (flat) | Trigger event (`ONMATERIAL` =) | Convert card (2 pieces) |
|---|---|---|---|---|---|
| Bone | Mace / Barbarian | Common | STR +2 | ONTAKEHIT (you take a hit) | BONE WRATH |
| Steel | Mace / Barbarian | Common | STR +3 | ONCOMBOEND (your chain ends) | STEEL CREST |
| Iron | Mace / Barbarian | Common | STR +4 | ONHEALTHTHRESHOLD (foe crosses a milestone) | IRON CULL |
| Bronze | Sword / Warrior | Common | AGI +2 | ONTURN | DRUM CUT |
| Gold | Sword / Warrior | Common | AGI +3 | ONSLOW (you slow the foe) | GOLD ANCHOR |
| Mithril | Sword / Warrior | Common | AGI +4 | ONCONSECUTIVEATTACK | MITHRIL FLOW |
| Glass | Dagger / Rogue | Common | TEC +2 | ONCRITICAL | GLASS NICK |
| Obsidian | Dagger / Rogue | Common | TEC +3 | ONKILL | HEADHUNT |
| Shadow | Dagger / Rogue | Common | TEC +4 | ONATTACK | UMBRA |
| Willow | Wand / Wizard | Common | INT +2 | ONCOMBO | WILLOW LASH |
| Silver | Wand / Wizard | Common | INT +3 | ONFOCUS (you gain Focus) | REFRACT |
| Crystal | Wand / Wizard | Common | INT +4 | ONCONNECT | RESONATE |
| Stone | class-less | Common | primary +2 | ONCONNECT | LANDSLIDE |
| Wood | class-less | Common | primary +2 | ONODD | KINDLE |
| Cloth | class-less | Common | primary +2 | ONTAKEHIT | UNRAVEL |
| Unknown | class-less, wildcard | Uncommon | primary +3 | ONTURN | REVEAL |
| Strange | class-less | Rare | primary +3 | ONFIRSTHIT | QUIRK |
| Celestial | class-less | Epic | primary +4 | ONAFTERMISS | STARFALL |
| Leather | starter armor only | — | — | none (lines read as ONCONNECT) | — (3+ pieces: Lucky) |

Attribute and requirement (10 in that attribute for the twelve) come from the material row in
`PrefixMaterialQuality.json`; event and convert card from `MaterialBuilds.json` (`synthesis` = `ON_TAKE_HIT = RAGE`,
`convertAction`). The rank decides which materials an armor piece can draw by rarity.

### Picking a piece's material (roll step 7)

Weapons: 90% one of the weapon type's three family materials (`weaponClassMaterialShare`), else any of the twelve.
Armor: 50% one of its class's three (`armorClassMaterialShare`), else an even pick of material rows whose rank is at
or below the item's rarity; then each worn `WHILE -> DROP <class> n%` rule may swap in that class's family. Details:
[item-generation.md](item-generation.md). Starter weapons take their family's Common material (Mace Bone, Sword
Bronze, Dagger Glass, Wand Willow); starter armor is stamped Leather.

### Binding the trigger

```mermaid
flowchart LR
    L["line: ONMATERIAL EVERY 2 -> APPLY stagger 1"] --> B{"owner"}
    B -->|"worn piece"| P["piece's material"]
    B -->|"skill node"| N["node's branch material"]
    P --> E["MaterialTrigger.EventOf<br/>MaterialBuilds.json"]
    N --> E
    E -->|"Bone"| T["ONTAKEHIT EVERY 2 -> APPLY stagger 1"]
    E -->|"no material / unknown"| F["ONCONNECT (fallback)"]
```

`MaterialTrigger.Bind` rewrites the rule's WHEN once per (rule, event) and caches it. Passive (`WHILE`) lines are not
bound.

### Set counts

`MaterialSetController.CountEquipped(hero, material)` over the five worn slots:

1. Pieces of that material (legacy names remapped: Damascus → Iron).
2. If at least one real piece is worn: + Unknown pieces (the wildcard joins every set), + pieces of a learned hybrid
   partner's materials (hybrid material node), + `SETCOUNT n` lines on worn pieces (COUNTSDOUBLE affix).

| Pieces | What happens (currencies off) |
|---|---|
| 2+ (`MaterialBuildData.StackUnlockCount`) | the material's convert card joins the pool (`SyncConvertActionsToPool`); per-piece set passives turn on: swing speed % per piece (`combat.materialSetSpeedPercentPerPiece`, e.g. Willow 10.8, Iron 7.5, Glass 5.5), damage taken −% per piece (`materialSetDamageReductionPercentPerPiece`: Bronze 4, Obsidian 4.4), class attribute per piece (`materialSetAttributePerPiece`: Gold 1.4, Glass 2.4, Silver 5.0) |
| 3+ Leather (`LeatherSetBonus`) | **Lucky**: attack-roll advantage (2d20 keep highest) on one roll per Leather piece worn, per fight |

With currencies on, a formed set also adds an earn rule `<event> -> ADD <keyword>` (owner kind Set, after items in
the rule book), mints go through `MaterialSetController.MintKeyword`, and the convert card spends the bank.

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/ItemMaterialRules.cs` | the twelve and the class-less list, weapon family ladders, armor pick, legacy remap |
| `Code/Data/MaterialBuildData.cs`, `MaterialBuildsLoader.cs` | MaterialBuilds.json rows: class, WHEN token, keyword, convert card |
| `Code/Combat/Rules/MaterialTrigger.cs` | `ONMATERIAL` → event; `CurrenciesOn` switch |
| `Code/Combat/MaterialSetController.cs` | set counts, convert grants, set passives, mint path (currencies on) |
| `Code/Combat/LeatherSetBonus.cs` | Leather Lucky rolls |
| `Code/Data/LootBonusApplier.cs` (`ApplySpecificMaterial`) | stamps the material prefix (row clone, or a bare row when none exists) |
| `Code/Entity/EquipmentBonusCalculator.cs` (`MaterialStatBonus`) | the material's flat attribute |
| `Code/Combat/Rules/RuleBook.cs` | set earn rules when currencies are on |

To add a material: a MATERIAL row in PrefixMaterialQuality.json (rank, attribute, value), a MaterialBuilds.json row
(class, `synthesis` event, convert card), and, for a class material, `ItemMaterialRules`' lists and ladder.

## Data and knobs

| Key | Default | Effect |
|---|---|---|
| `combat.materialCurrencies` | false | stores, earn rules, mints, converts |
| `lootSystem.itemGeneration.weaponClassMaterialShare` / `armorClassMaterialShare` | 0.9 / 0.5 | family share on drops |
| `combat.materialSetSpeedPercentPerPiece`, `materialSetDamageReductionPercentPerPiece`, `materialSetAttributePerPiece` | per material (above) | 2+ piece passives |
| `combat.materialFightMint*PerUnit`, `materialConvert*`, `listenerMintShare`, `mintStoreFullThreshold` | patch | currency mode only |

## Connections

- Reads: worn items ([equipment-and-inventory.md](equipment-and-inventory.md)), hybrid material nodes
  ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)).
- Read by: the rule engine's event binding ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)),
  speed and damage taken ([../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md)), class tags
  ([../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md)), loot (step 7).

## Loose ends

- Convert cards are still granted at 2 pieces while currencies are off (`GetGrantedConvertActionNames` ignores the
  switch), though there is no bank to spend. Under the ground-up card set the convert names alias to set cards
  (`BONE WRATH` → `HEAVY BLOW` in `ActionAliases.json`); whether a formed set then adds that card was not checked.
- 21 catalog base modifiers (12 weapons, 9 armor) use `AMPLIFY SETS n%`, which scales Set-owned rules; with currencies
  off the rule book has none, so these look inert.
- `materialFightMintSpeedPercentPerUnit` / `...DamageReductionPercentPerUnit` are set in the active patch but read
  this fight's mints, which never happen with currencies off.
- Leather has no MaterialBuilds.json or PrefixMaterialQuality.json row: starter armor's `ONMATERIAL` modifiers fire on
  every connect (the fallback), and `ApplySpecificMaterial` builds a bare Leather prefix.
- `StarterCatalogItems.LoadStarterArmorItems` says new heroes start with Helmet + Armor + Boots; four starter armor
  rows exist (Helmet, Armor, Pants, Boots), so a new hero wears 4 Leather pieces (Lucky on 4 rolls per fight).
