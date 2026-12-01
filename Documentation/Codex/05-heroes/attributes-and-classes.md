[Codex](../README.md) › [Heroes](README.md) › Attributes and classes

# Attributes and classes

Four attributes set what a hero is good at, and four class paths (one per weapon type) set who the hero is. A class is
not picked: it is the weapon the hero levels with. Each level puts one class point on the equipped weapon's path, the
points buy that path's skill tree, open class tiers (a title and a strip slot), and pull loot toward that class.

**Zoom out:** [Heroes](README.md) · **Zoom in:** [GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md) ·
**Related:** [character-model.md](character-model.md), [skill-trees.md](skill-trees.md),
[../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
[../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)

## Design intent

- Each attribute has one job a player can feel:

  | Attribute | Job | Class |
  |---|---|---|
  | STR | damage | Barbarian (Mace) |
  | AGI | swing speed | Warrior (Sword) |
  | TEC | reliability: easier hit, combo and crit thresholds, so sequences can be planned | Rogue (Dagger) |
  | INT | AMP: later strip slots hit harder; Wizard is meant to run the longest strips | Wizard (Wand) |

- Every class's damage still grows with its own points: damage reads STR **plus the primary attribute**.
- Classes scale nothing hidden (2026-11-30): the class HP and damage multipliers are retired; class parity comes from
  cards, trees and materials the player can see.
- Content is built from **12 archetypes**, three per class, one per class material (2026-11-29). A material's event
  is the archetype's heartbeat: `ONMATERIAL` on gear or on a branch node fires on it.
- Hybrids: two classes with enough points open a shared tree with a combined attribute (below; trees in
  [skill-trees.md](skill-trees.md)).

## How it works

### Attribute formulas (heroes)

| Attribute | Formula | Knobs (active patch) |
|---|---|---|
| STR | hero damage × (1 + (STR + primary) × `strengthDamagePerPoint`); a STR-primary hero counts STR twice. With the per-point knob > 0, no flat attribute damage | `combat.strengthDamagePerPoint` 0.025 |
| AGI | swing time × agility factor: 1.0 at AGI 1 down to 0.3 at AGI 300, curve exponent 0.8. Hero AGI over 130 counts at 10%; AGI from class sets and convert grants is exempt | `combat.agilityMin/Max` 1 / 300, `agilityMin/MaxSpeedMultiplier` 1 / 0.3, `agilitySpeedCurveExponent` 0.8, `heroAgilitySpeedSoftCap` 130, `heroAgilitySpeedOverCapEfficiency` 0.1, `heroAgilitySoftCapExemptsSets` true |
| TEC | cumulative milestones lower thresholds by 1 each: HIT at 10 / 15 / 20 / 25 / 35, COMBO at 30 / 40 / 45 / 55 / 60, CRIT at 50 / 75 / 90 / 95 / 100. Combo steps stop at TEC 60 (bal-v90-tec60) | `combat.techniqueMilestones` |
| INT | base AMP rises on a curve to 2.5 at INT 110 (exponent 1.1), then +0.004 per point; × gear AMP; strip slot k deals AMP^(k−1) | `comboSystem.comboAmplifierMax` 2.5, `comboAmplifierMaxTech` 110, `comboAmplifierCurveExponent` 1.1, `comboAmplifierOverflowPerPoint` 0.004, `singleAmpFormula` true |

**Primary attribute** = the highest effective attribute (ties: STR > AGI > TEC > INT;
`DynamicAttributeCategoryResolver`), or a hybrid's secondary attribute once its attribute node is learned. Item
requirements can name `primary` / `secondary` / `neglected` / `weakness`, resolved per hero the same way.

**Effective value** = base + gear + room-search potions + fight / dungeon cadence grants + skill passives
(`WHILE -> STR n`) + material set per-piece attributes ([character-model.md](character-model.md#architecture)).

### Class points, tiers and strip slots

```mermaid
flowchart LR
    W["Equipped weapon<br/>Mace · Sword · Dagger · Wand"] --> LV["Level up"]
    LV --> CP["+1 class point<br/>on that path"]
    CP --> SP["Skill points<br/>= points − spent"]
    CP --> T{"tier threshold?<br/>1 · 20 · 60 · 120"}
    T -->|yes| TS["title word + 1 strip slot<br/>(max 4 per path)"]
    TS --> CAP["level cap on earned slots<br/>L1 1 · L2 2 · L10 3 · L15 4 · L25 5"]
    G["gear slots, STRIPSLOT rules"] --> STRIP["strip length"]
    CAP --> STRIP
```

- One class point per level on the equipped weapon's path (`LevelUpManager`); `earlyGame.startingClassPointsBonus`
  adds some at creation (0 for every class in the active patch). Points are lifetime; spending ranks does not lower them.
- Class tiers (`classPresentation.tierThresholds` 1 / 20 / 60 / 120): each one reached on any path adds a strip slot
  (`CharacterProgression.GetClassUpgradeActionSlotBonus`) and a title word (Adept, Expert, Master, Paragon; "Novice"
  before the first; "Fighter" with no points).
- Strip length (`ComboSequenceMaxHelper.GetEffectiveMax`): `lootSystem.comboSequenceBaseMax` (1) + class tier slots +
  the Wand slot (`classPresentation.wandEquippedComboSlotBonus`, 0 in the active patch), capped by
  `lootSystem.comboSlotCapByLevel` (L1 1, L2 2, L10 3, L15 4, L25 5, L45 6, L70 7, L90 8); gear slot lines and
  `STRIPSLOT` rules add past the cap. No absolute ceiling since 2026-11-29.

### The four classes and their archetypes

| Class | Weapon / stat | Signature status | Strip style (`classPresentation`) | Archetype: material (heartbeat event) |
|---|---|---|---|---|
| Barbarian | Mace / STR | Stagger | short and heavy | Wrath: Bone (take a hit) · Executioner: Iron (foe crosses a health milestone) · Victor: Steel (chain ends) |
| Warrior | Sword / AGI | Guard (`harden`) | steady Guard setups into tempo | Cadence: Bronze (turn starts) · Bulwark: Gold (you slow the foe) · Flow: Mithril (consecutive hits) |
| Rogue | Dagger / TEC | Bleed | many quick hits | Precision: Glass (crit) · Shade: Shadow (attack) · Bounty: Obsidian (kill) |
| Wizard | Wand / INT | Burn | composition, the long strip | Weave: Willow (combo link) · Lens: Silver (gain Focus) · Sigil: Crystal (connect) |

The event per material is `MaterialBuilds.json` `synthesis` (`MaterialTrigger.EventOf`). Archetype content (cards,
tree branches, gear lines, enemy counters) is in GROUND_UP_CONTENT and the `groundup-2026-11-29` card set.

### Class tags

`ClassTags.Count(hero, class)` is how many class tags the hero has: class tags on worn gear, a worn piece of one of
the class's three materials once the class's Core root is learned (`tribe_metal`, `iron_lineage`, `glass_veil`,
`mage_circle`), strip cards with the tag (`CrossWires.HasTag`, so `TAGAS` counts), plus a learned hybrid partner's
tags. Rules read it through `PER TAGS <class>` (e.g. Heavy Cadence `WHILE -> COMBO 1 PER TAGS barbarian 2`).

### Hybrids

| Hybrid | Parents | Secondary attribute |
|---|---|---|
| Warbrute | Barbarian + Warrior | Body = STR + AGI |
| Ravager | Barbarian + Rogue | Prowess = STR + TEC |
| Ragecaller | Barbarian + Wizard | Will = STR + INT |
| Duelist | Warrior + Rogue | Finesse = AGI + TEC |
| Spellblade | Warrior + Wizard | Wits = AGI + INT |
| Hexblade | Rogue + Wizard | Mind = TEC + INT |

The title shows the duo name (`classPresentation.attributeDuo*`) once two paths have points.

## Architecture

| File / class | Role |
|---|---|
| `Code/Entity/CharacterStats.cs` | base attributes, growth by weapon type |
| `Code/Entity/CharacterFacade.cs` | effective attributes, `GetEffectivePrimaryAttributeValue`, `GetStrengthDamageMultiplier` |
| `Code/Entity/DynamicAttributeCategoryResolver.cs` | primary / secondary / neglected / weakness ranking |
| `Code/Combat/Calculators/SpeedCalculator.cs` | AGI curve, hero soft cap |
| `Code/Combat/TechniqueMilestoneThresholdBonuses.cs` | TEC rows → threshold steps (built-in table when the patch has none) |
| `Code/Config/CombatConfig.cs` (`ComboAmplifierCurve`) | INT → AMP |
| `Code/Entity/ComboSequenceMaxHelper.cs` | strip length |
| `Code/Entity/CharacterProgression.cs` | class points, tier slots, skill points |
| `Code/Config/ClassPresentationConfig.cs`, `Code/Entity/AttributeClassNameComposer.cs` | class names, tiers, titles, strip style, signature status |
| `Code/Game/SkillTree/ClassTags.cs` | class tag counts |
| `Code/Game/SkillTree/HybridTrees.cs` | hybrid pairs, secondary attributes, hybrid tags |

To add an attribute effect, add a knob in `CombatConfig` and read the effective value through the facade; the
formulas above are the only places attributes turn into combat numbers.

## Data and knobs

Balance patch sections `attributes`, `combat` (STR / AGI / TEC keys above), `comboSystem` (INT), `classPresentation`
(names, `tierThresholds`, `wandEquippedComboSlotBonus`), `lootSystem.comboSequenceBaseMax` / `comboSlotCapByLevel`,
`earlyGame.startingClassPointsBonus`. See [../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).

## Connections

- Reads: worn gear and sets ([../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)), skill passives ([skill-trees.md](skill-trees.md)).
- Read by: damage ([../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md)), dice thresholds
  ([../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md)), AMP and strip length
  ([../02-combat/combo-strip.md](../02-combat/combo-strip.md)), loot class lean ([../06-items/item-generation.md](../06-items/item-generation.md)).

## Loose ends

- Design intent says Wizard has the most strip slots, but `wandEquippedComboSlotBonus` is 0 in the active patch, so no
  class gets a slot from its weapon; INT only raises AMP. Wizard length now comes from content (Weave, Bent Bough).
- `classBalance` in the active patch (bal-v77, bal-v80) still carries health / damage multipliers (1.55–1.98 HP,
  1.0–1.55 damage) and damage curves; nothing reads them. `speedMultiplier` is still read (`SpeedCalculator` via
  `ClassBalanceHelper`) and is 1.0 for every class.
- `combat.intelligenceAmpPerPoint` (0.005) is ignored while `comboSystem.singleAmpFormula` is true.
- `ClassPresentationConfig.TierThresholds` defaults to 2 / 20 / 60 / 120 in code; the active patch uses 1 / 20 / 60 / 120.
- With the ground-up trees active, no class root carries the `tribe_metal`-style effect, so worn class materials never
  count as class tags (`ClassTags.MaterialsCountAsClass`).
