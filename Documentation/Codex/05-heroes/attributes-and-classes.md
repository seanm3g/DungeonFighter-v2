[Codex](../README.md) › [Heroes](README.md) › Attributes and classes

# Attributes and classes

Four attributes set what a hero is good at; four class paths, one per weapon type, set who the hero is. A class is not
picked: it is the weapon the hero levels with. Each level puts one class point on the equipped weapon's path; points
buy that path's skill tree, open class tiers (a title word), and pull loot toward that class.

**Zoom out:** [Heroes](README.md) · **Related:** [character-model.md](character-model.md), [skill-trees.md](skill-trees.md),
[../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
[../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)

## Design intent

- Each attribute has one job the player can feel:

  | Attribute | Job | Class |
  |---|---|---|
  | STR | damage | Barbarian (Mace) |
  | AGI | swing speed | Warrior (Sword) |
  | TEC | reliability: easier hit, combo and crit thresholds, so sequences can be planned | Rogue (Dagger) |
  | INT | AMP: later strip slots hit harder | Wizard (Wand) |

- Every class's damage grows with its own points: damage reads STR **plus the primary attribute**.
- Classes scale nothing hidden (2026-11-30): there is no class damage, HP or speed multiplier. Class parity comes from
  cards, trees and materials the player can see.
- Content is built from **12 archetypes**, three per class, one per class material (2026-11-29). A material's event
  is the archetype's heartbeat: `ONMATERIAL` on gear and on that branch's skill nodes fires on it.
- The weapon sets the strip's length (2026-11-30): long strips come from a higher-tier weapon, gear slot lines and
  `STRIPSLOT` rules. Class tiers and level add no slots.

## How it works

### Attribute formulas (heroes)

| Attribute | Formula | Knobs |
|---|---|---|
| STR | hero damage × (1 + (STR + primary) × 0.025). A STR-primary hero counts STR twice. No flat attribute damage while the per-point knob is above 0 | `combat.strengthDamagePerPoint` 0.025 |
| AGI | swing time × agility factor. The factor runs from 1.0 at AGI 10 (and below) to 0.3 at AGI 300: `1.0 + (0.3 − 1.0) × ((AGI − 10) / 290)^0.8`. Hero AGI above 130 counts at 10%; AGI from class material sets and grants counts in full | `combat.agilityMin` 10, `agilityMax` 300, `agilityMinSpeedMultiplier` 1, `agilityMaxSpeedMultiplier` 0.3, `agilitySpeedCurveExponent` 0.8, `heroAgilitySpeedSoftCap` 130, `heroAgilitySpeedOverCapEfficiency` 0.1, `heroAgilitySoftCapExemptsSets` true |
| TEC | milestones, each lowering one threshold by 1 (cumulative): HIT at 10 / 15 / 20 / 25 / 35; COMBO at 30 / 40 / 45; CRIT at 50 / 75 / 90 / 95 / 100. Nothing above TEC 45 lowers the combo threshold | `combat.techniqueMilestones` |
| INT | base AMP = 1 + 1.48 × (INT / 99)^1.1 up to INT 99, then rising linearly to 2.5 at INT 110, then +0.004 per point. × gear AMP lines. Each combo action completed in the chain adds AMP − 1: 1 + n × (AMP − 1) | `comboSystem.comboAmplifierMax` 2.5, `comboAmplifierMaxTech` 110, `comboAmplifierCurveExponent` 1.1, `comboAmplifierOverflowPerPoint` 0.004, `singleAmpFormula` true |

Examples: INT 10 gives AMP about 1.12, INT 50 about 1.70, INT 110 gives 2.5. A hero with 40 STR and STR primary deals
×3.0 damage; with 40 STR and 60 TEC primary, ×3.5.

Each formula is turned into integers (2026-12-08): the STR multiplier is its own damage bucket in basis points (0.025
per point = 250 bp), so card and gear "+X% damage" bonuses add beside each other and are not diluted by STR; the AGI
factor and the INT curve are tables per attribute value in basis points, and every product rounds down
([damage and defense](../02-combat/damage-and-defense.md#how-it-works), [integer math](../11-onchain/integer-math.md)).

**Primary attribute** = the highest effective attribute (ties: STR > AGI > TEC > INT), or a hybrid's secondary
attribute once its attribute node is learned. Item requirements and rules can name `primary`, `secondary`,
`neglected` (third) and `weakness` (lowest), resolved per hero the same way.

### Class points, tiers and strip length

```mermaid
flowchart LR
    W["equipped weapon<br/>Mace · Sword · Dagger · Wand"] --> LV["level up"]
    LV --> CP["+1 class point<br/>on that path"]
    CP --> SP["skill points<br/>= points − spent"]
    CP --> T{"tier threshold?<br/>1 · 20 · 60 · 120"}
    T -->|yes| TS["title word"]
    WT["weapon tier<br/>(starter = 0)"] --> STRIP["strip length"]
    G["gear slot lines,<br/>STRIPSLOT rules"] --> STRIP
```

- One class point per level on the equipped weapon's path; none without a weapon. Points are lifetime: learning ranks
  spends from "available" (points − Σ cost × rank), never from the total. No class starts with bonus points
  (`earlyGame.startingClassPointsBonus` 0 for every class).
- Class tiers at 1 / 20 / 60 / 120 points (`classPresentation.tierThresholds`). A tier changes the title only; it adds no
  strip slot. The title reads "Fighter" with no points, then the tier words Adept, Expert, Master,
  Paragon; with two paths it shows the duo name (Warbrute, Ravager, ...).
- **Strip length** = 1 (`lootSystem.comboSequenceBaseMax`) + `lootSystem.comboSlotsPerWeaponTier` (1) × the tier of a
  non-starter weapon (T1 = 2 slots … T5 = 6; a starter weapon or none adds 0), then + gear slot lines and `STRIPSLOT n`
  rules. There is no level cap and no ceiling ([../02-combat/combo-strip.md](../02-combat/combo-strip.md)).

### The four classes and their archetypes

| Class | Weapon / stat | Signature status | Strip style | Archetype: material (heartbeat event) |
|---|---|---|---|---|
| Barbarian | Mace / STR | Stagger | short and heavy: big hits that build Stagger | Wrath: Bone (you take a hit) · Executioner: Iron (the foe crosses a health milestone) · Victor: Steel (your chain ends) |
| Warrior | Sword / AGI | **Guard** (`harden`) | steady: Guard setups that turn into tempo | Cadence: Bronze (your turn starts) · Bulwark: Gold (you slow the foe) · Flow: Mithril (consecutive hits) |
| Rogue | Dagger / TEC | Bleed | many quick hits that stack Bleed | Precision: Glass (you crit) · Shade: Shadow (you attack) · Bounty: Obsidian (you kill) |
| Wizard | Wand / INT | Burn | composition: cards that change the cards after them | Weave: Willow (each combo link) · Lens: Silver (you gain Focus) · Sigil: Crystal (you connect) |

Each archetype owns a tree branch, a heartbeat card, payoff and engine cards, five gear lines on its material, and two
enemy counters ([skill-trees.md](skill-trees.md), [../04-cards/card-sets.md](../04-cards/card-sets.md)).

Chain support is a lever content hands out: steady bonuses (`GRANT COMBO n`), depth (`COMBO 1 PER STEP d`, every
class's Core *Unrelenting* gives +1 per two links), saves (`EXEMPT COMBO`), length (`STRIPSLOT`) and replays
(`RETRIGGER`). Long chains belong to Flow, Weave (+ Lens) and Shade.

### Class tags

A hero's count of a class tag = class tags on worn gear + strip cards carrying the tag (a `TAGAS` rule counts) +
a learned hybrid partner's tags. Under the default trees, a worn piece of one of the class's three materials also
counts once the class's Core root node is learned; the ground-up trees have no such root, so materials never count as
class tags there. Rules read the count with `PER TAGS <class>` (Heavy Cadence: `WHILE -> COMBO 1 PER TAGS barbarian 2`).
Loot reads the hero's class paths: the highest path, plus the second when it has points.

### Hybrids

| Hybrid | Parents | Secondary attribute |
|---|---|---|
| Warbrute | Barbarian + Warrior | Body = STR + AGI |
| Ravager | Barbarian + Rogue | Prowess = STR + TEC |
| Ragecaller | Barbarian + Wizard | Will = STR + INT |
| Duelist | Warrior + Rogue | Finesse = AGI + TEC |
| Spellblade | Warrior + Wizard | Wits = AGI + INT |
| Hexblade | Rogue + Wizard | Mind = TEC + INT |

A hybrid tree opens at 10 points in each parent ([skill-trees.md](skill-trees.md#how-it-works)). Its attribute node
makes the secondary attribute the hero's primary; its material node makes both parents' tags count as one.

## System flow

```mermaid
flowchart LR
    BASE["base attributes"] --> EFF["effective attributes"]
    GEAR["gear lines, material stats"] --> EFF
    BUFF["potions, grants"] --> EFF
    SKILL["skill passives"] --> EFF
    SETS["set per-piece attributes"] --> EFF
    EFF --> DMG["damage multiplier"]
    EFF --> SPD["swing time"]
    EFF --> THR["hit / combo / crit thresholds"]
    EFF --> AMP["AMP per slot"]
    WPN["weapon tier"] --> LEN["strip length"]
    GEAR --> LEN
    CP --> LOOT["loot class lean"]
```

- **Owns**: base attributes and class points (saved).
- **Reads**: gear, buffs, skill passives and set bonuses for the effective values; the weapon's tier for strip length.
- **Writes**: the damage multiplier, swing time, threshold shifts and AMP that combat uses each swing; strip length;
  the hero's class paths for loot.
- **Order**: thresholds take the TEC shifts each attack after they reset; AMP is read per strip slot when it resolves;
  strip length is re-checked on every gear change, trimming removable cards from the end.

## Data and knobs

| Knob | Value |
|---|---|
| `combat.strengthDamagePerPoint` | 0.025 |
| `combat.agility*`, `heroAgility*` | above |
| `combat.techniqueMilestones` | 19 rows, above |
| `comboSystem.comboAmplifierMax` / `MaxTech` / `CurveExponent` / `OverflowPerPoint` | 2.5 / 110 / 1.1 / 0.004 |
| `classPresentation.tierThresholds` | 1, 20, 60, 120 |
| `classPresentation.wandEquippedComboSlotBonus` (enemy slots only) | 0 |
| `classPresentation` names, strip styles, signature statuses, duo names | above |
| `lootSystem.comboSequenceBaseMax` | 1 |
| `lootSystem.comboSlotsPerWeaponTier` | 1 |
| `earlyGame.startingClassPointsBonus` | 0 each |

## Connections

- Reads: [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md), [skill-trees.md](skill-trees.md),
  [character-model.md](character-model.md).
- Read by: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
  [../06-items/item-generation.md](../06-items/item-generation.md), [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md).
