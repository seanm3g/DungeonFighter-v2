[Codex](../README.md) › [Items](README.md) › Materials and sets

# Materials and sets

Every piece of gear has a material. The material is the piece's **trigger**: an `ONMATERIAL` line on a Bone piece
fires when you take a hit, on Glass when you crit, on Willow when you combo. Materials also pay a small flat attribute,
group into sets of 2+ worn pieces, and name the branches of the class skill trees, so one material is one archetype's
heartbeat across gear and skills.

**Zoom out:** [Items](README.md) · **Related:** [base-modifiers-and-lines.md](base-modifiers-and-lines.md),
[../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md),
[../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)

## Design intent

- **Materials are triggers** (2026-11-29). The base modifier says what happens; the material says when. A Bone mace and
  a Glass mace of the same base do the same thing, on a hit taken or on a crit.
- **Any class wears any material** (2026-11-07). A class owns three materials only in that its tree branches and its
  weapon family use them; a material pays its own attribute whoever wears it.
- **One material, one archetype**: the twelve set materials are the twelve archetypes' heartbeats.
- **No material currencies.** They were switched off 2026-11-29 and removed 2026-12-03: there are no RAGE /
  GRAZE-style stores to earn, no set earn rules and no minting. The old store names still parse in rule text and read 0.

## How it works

### The materials

| Material | Family / class | Rank | Flat attribute | Equip requirement | `ONMATERIAL` = | Convert card (2 pieces) |
|---|---|---|---|---|---|---|
| Bone | Mace / Barbarian | Common | STR +2 | STR 10 | ONTAKEHIT (you take a hit) | BONE WRATH |
| Steel | Mace / Barbarian | Common | STR +3 | STR 10 | ONCOMBOEND (your chain ends) | STEEL CREST |
| Iron | Mace / Barbarian | Common | STR +4 | STR 10 | ONHEALTHTHRESHOLD (your hit pushes the foe past a health milestone) | IRON CULL |
| Bronze | Sword / Warrior | Common | AGI +2 | AGI 10 | ONTURN | DRUM CUT |
| Gold | Sword / Warrior | Common | AGI +3 | AGI 10 | ONSLOW (you slow the foe) | GOLD ANCHOR |
| Mithril | Sword / Warrior | Common | AGI +4 | AGI 10 | ONCONSECUTIVEATTACK | MITHRIL FLOW |
| Glass | Dagger / Rogue | Common | TEC +2 | TEC 10 | ONCRITICAL | GLASS NICK |
| Obsidian | Dagger / Rogue | Common | TEC +3 | TEC 10 | ONKILL | HEADHUNT |
| Shadow | Dagger / Rogue | Common | TEC +4 | TEC 10 | ONATTACK | UMBRA |
| Willow | Wand / Wizard | Common | INT +2 | INT 10 | ONCOMBO | WILLOW LASH |
| Silver | Wand / Wizard | Common | INT +3 | INT 10 | ONFOCUS (you gain Focus) | REFRACT |
| Crystal | Wand / Wizard | Common | INT +4 | INT 10 | ONCONNECT | RESONATE |
| Stone | class-less | Common | primary +2 | — | ONCONNECT | LANDSLIDE |
| Wood | class-less | Common | primary +2 | — | ONODD | KINDLE |
| Cloth | class-less | Common | primary +2 | — | ONTAKEHIT | UNRAVEL |
| Unknown | class-less, wildcard | Uncommon | primary +3 | — | ONTURN | REVEAL |
| Strange | class-less | Rare | primary +3 | — | ONFIRSTHIT | QUIRK |
| Celestial | class-less | Epic | primary +4 | — | ONAFTERMISS | STARFALL |
| Leather | starter armor only | — | — | — | none: lines fire on every connect | — (3+ pieces: Lucky) |

The flat attribute is off in `Arik-balance-test-2-draft` (`lootSystem.itemGeneration.materialStats` false, user
2026-12-30), and so are the set passives below. "Primary +n" goes to the wearer's highest **base** attribute (ties STR > AGI > TEC > INT). Rank decides which
materials an armor piece can draw at its rarity. In the weapon families the three materials are ordered Common /
Uncommon / Rare (Bone, Steel, Iron; Bronze, Gold, Mithril; Glass, Obsidian, Shadow; Willow, Silver, Crystal); that
order is a label, all twelve rows are Common rank.

### How a piece gets its material

Weapons: 90% one of the weapon family's three (`weaponClassMaterialShare`), else any of the twelve. Armor: 50% one of
its class's three (`armorClassMaterialShare`), else an even pick of materials at or below the item's rarity rank, then
worn `WHILE -> DROP <class> n%` rules may swap in that class's family. Starter weapons take their family's first
material (Mace Bone, Sword Bronze, Dagger Glass, Wand Willow); starter armor is Leather. Full roll:
[item-generation.md](item-generation.md#how-it-works).

### Binding the trigger

```mermaid
flowchart LR
    L["line: ONMATERIAL EVERY 2 -> APPLY stagger 1"] --> B{"owner"}
    B -->|"worn piece"| P["piece's material"]
    B -->|"skill node"| N["node's branch material"]
    P --> E["material's event<br/>(MaterialBuilds)"]
    N --> E
    E -->|"Bone"| T["ONTAKEHIT EVERY 2 -> APPLY stagger 1"]
    E -->|"no material event"| F["ONCONNECT"]
```

Only triggered lines bind; standing `WHILE` lines do not. A line with gates (`EVERY`, `ONCE`, `CHANCE`) keeps them and
counts the material's event.

### Set counts

A material's set count over the five worn slots:

1. Pieces of that material.
2. If at least one real piece is worn: + every Unknown piece (the wildcard joins every set), + pieces of a learned
   hybrid partner's materials (hybrid material node), + `SETCOUNT n` from worn lines (COUNTSDOUBLE).

| Count | Effect |
|---|---|
| 2+ | the material's convert card joins the hero's card pool (it has no material store to spend; under the ground-up card set the convert names map to set cards, e.g. IRON CULL → HEAVY BLOW; `test-barbarian-v1` has its own BONE WRATH: 110% + 1% per 1% HP missing, −10 speed, 80% armor) |
| 2+ | per-piece set passives: swing speed +% per piece, damage taken −% per piece, class attribute per piece (table below) |
| 3+ Leather | **Lucky**: attack-roll advantage (2d20 keep highest) on one roll per Leather piece worn, per fight |

A new hero wears 4 Leather pieces (head, chest, legs, feet), so it starts with 4 Lucky rolls per fight.

**Luck affix** (`leatherLuckAffix` true, user 2026-12-30, `Arik-balance-test-2-draft`) replaces the Lucky set. Leather's
trigger is a failed roll (`ONMISS`). `Luck n` on a worn piece gives n re-rolls a fight: a failed attack roll re-rolls the
die once and keeps the better face; worn Luck adds up. All 5 starting pieces, the weapon included, are Leather with
Luck 1. Saved starter Leather gains Luck 1 on load.

| Set passive (per worn piece, set formed) | Values |
|---|---|
| Swing speed % (`combat.materialSetSpeedPercentPerPiece`) | Willow 10.83, Iron 7.46, Celestial 5.75, Glass 5.47, Silver 4.48, Stone 4.45, Mithril 3.83, Strange 1.77, Unknown 1.55, Bone 1.11, Gold 0.6, Crystal 0.54 |
| Damage taken −% (`combat.materialSetDamageReductionPercentPerPiece`) | Obsidian 4.36, Bronze 4.0 |
| Class attribute (`combat.materialSetAttributePerPiece`) | Silver 5.04 INT, Glass 2.43 TEC, Gold 1.4 AGI |

Swing speed: swing time ÷ (1 + total % / 100).

All three are empty in `Arik-balance-test-2-draft` (user 2026-12-30), and `combat.materialSetCards`
is false there, so a matching set gives nothing: no convert card, no set display (`MaterialSetController.SetsEnabled`).
Material triggers are unchanged. BONE WRATH and HEADHUNT have no other source; KINDLE is also a skill card.

### Retired store names

Each material's MaterialBuilds `synthesis` still names a store after its event (Bone RAGE, Iron CRISIS, Steel TRIUMPH,
Bronze BEAT, Gold DRAG, Mithril STREAK, Glass GRAZE, Shadow SWING, Obsidian TROPHY, Willow CHAIN, Silver LENS, Crystal
CONTACT, Stone GRIT, Unknown ENIGMA, Strange ODDITY, Celestial OMEN, Wood KINDLING, Cloth FRAY). Since 2026-12-03 these
names only parse: they read 0, nothing adds to them, and content validation warns on any line that uses one (the base
card catalog still names some). A set owns no rules, so `AMPLIFY SETS` does nothing. Hovering a set shows its trigger
event instead of mint amounts.

## System flow

```mermaid
flowchart LR
    ITEM["worn pieces"] -->|"material"| COUNT["set counts"]
    HYB["hybrid material nodes"] --> COUNT
    SC["SETCOUNT lines"] --> COUNT
    COUNT -->|"2+"| CONV["convert card → pool"]
    COUNT -->|"2+"| PASS["speed, damage taken, attribute"]
    COUNT -->|"3+ Leather"| LUCK["Lucky rolls"]
    MB[("MaterialBuilds")] -->|"event"| BIND["ONMATERIAL binding"]
    ITEM --> BIND
    BRANCH["skill branch"] --> BIND
    BIND --> RB["rule book"]
    PMQ[("PrefixMaterialQuality")] -->|"flat attribute"| ATTR["effective attributes"]
```

- **Owns**: set counts (recomputed on every gear change), Lucky rolls used (per fight).
- **Reads**: worn items' materials, learned hybrid material nodes, `SETCOUNT` lines, MaterialBuilds, PrefixMaterialQuality.
- **Writes**: the event each `ONMATERIAL` line hears; convert cards in the pool; speed, damage-taken and attribute
  bonuses; the material's flat attribute.
- **Events**: none of its own; it decides which existing combat event a line hears.
- **Order**: on equip or unequip: counts recompute, convert cards sync, then the rule book rebuilds on its next read.
  At fight start Lucky rolls refill.

## Data and knobs

| Data set | Fields |
|---|---|
| PrefixMaterialQuality (MATERIAL rows) | `Name`, `ItemRank`, `Effect` (STRENGTH / AGILITY / TECHNIQUE / INTELLIGENCE / PRIMARY), `MinValue` = `MaxValue` (the flat value), `attributeRequirements` |
| MaterialBuilds | `material`, `class`, `synthesis` (`ON_TAKE_HIT = RAGE`: the trigger event and the retired store name), `convertAction`, `feed`, `stack2` / `stack3` / `stack5` |

| Knob | Value |
|---|---|
| `lootSystem.itemGeneration.weaponClassMaterialShare` / `armorClassMaterialShare` | 0.9 / 0.5 |
| `combat.materialSetSpeedPercentPerPiece`, `materialSetDamageReductionPercentPerPiece`, `materialSetAttributePerPiece` | above |
| `lootSystem.itemGeneration.leatherLuckAffix` | false (true in `Arik-balance-test-2-draft`) |
| Set threshold / Leather threshold | 2 pieces / 3 pieces (fixed) |

## Connections

- Reads: [equipment-and-inventory.md](equipment-and-inventory.md), [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md).
- Read by: [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md),
  [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md), [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md),
  [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md), [item-generation.md](item-generation.md).
