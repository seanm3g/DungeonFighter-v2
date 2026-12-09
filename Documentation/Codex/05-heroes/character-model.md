[Codex](../README.md) › [Heroes](README.md) › Character model

# Character model

A hero is a state record: attributes, class points, skill ranks, equipment, a bag, a combo strip, HP, level and XP,
plus the statuses and resources a fight puts on it. Heroes and enemies share one combatant model, so a status, a rule
or a damage formula written for one side works on the other. This page lists what a hero holds, how long each piece
lives, and how levelling changes it.

**Zoom out:** [Heroes](README.md) · **Related:** [attributes-and-classes.md](attributes-and-classes.md),
[skill-trees.md](skill-trees.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md),
[../07-world/enemies.md](../07-world/enemies.md), [../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md)

## Design intent

- One combatant model for hero and enemy. An enemy is a combatant with a kit of cards and affixes; it has no gear
  choice, no class points and no skill tree.
- The hero grows in three ways only: levels (attributes, HP, a class point), gear, and skill nodes bought with class
  points. Classes add no hidden multipliers (2026-11-30).
- Level-up heals to full. There is no heal after a fight: HP carries from fight to fight inside a dungeon, and a full
  heal comes only on a level-up, a dungeon clear or leaving a dungeon.
- Gear is locked inside a dungeon: the only choice after picking a dungeon is to leave at the halfway point.

## How it works

### What a hero holds

| Field | Contents | Lifetime |
|---|---|---|
| Identity | name, current region, optional dungeon difficulty anchor level | saved |
| Level, XP | level 1–100, XP toward the next level | saved |
| Base attributes | STR, AGI, TEC, INT before gear and buffs | saved (grow on level-up) |
| Class points | lifetime points on each path: Barbarian, Warrior, Rogue, Wizard | saved; never spent down |
| Skill ranks | learned rank per skill node id | saved |
| Equipment | weapon, head, body, legs, feet (a charm slot exists and is switched off) | saved; locked during a dungeon |
| Bag | unequipped items | saved |
| Combo strip | the ordered cards the hero plays, and the pool of cards it can choose from | order saved; pool rebuilt from weapon, gear, class and tree on load |
| Max HP / current HP | max from level and the health curve, plus gear; current HP | saved; current HP carries between fights |
| Session statistics | kills, damage dealt and taken, items equipped, levels gained this play session | per session |
| Room-search potion buffs, dungeon grants | attribute and threshold buffs, `GRANT ... FOR dungeon`, `ONCE PER DUNGEON` gates | per dungeon |
| Statuses | poison, burn, acid, bleed, stun, weaken, rattle, expose, mark, stagger, brittle, ... | per fight |
| Resources | harden (**Guard**), fortify, focus, haste, temp HP, ward, resist, charges | per fight (a Persistence node may carry some into the next fight) |
| Fight counters | `EVERY n` counts, tallies (HITS, CRITS, KILLS ...), Lucky rolls used, hybrid accumulation, fight cadence grants | per fight |
| Swing state | combo step, the current strip slot, pending next-action and `FOR swing` grants, temporary stat bonuses with a turn count | per swing / per few turns |

Statuses and resources are described in [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md);
grants and their spans in [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md).

### Effective attributes

Every reader of an attribute uses the **effective** value: base + gear lines and material flat stats + room-search
potions + fight and dungeon grants + standing skill rules (`WHILE -> STR n`) + material set per-piece attributes.
Formulas are in [attributes-and-classes.md](attributes-and-classes.md#how-it-works).

### Level-up

```mermaid
flowchart TD
    A["XP crosses the bar"] --> B["level + 1"]
    B --> C["attributes: +3 primary of the weapon,<br/>+1 to the other three (no weapon: +2 each)"]
    C --> D["max HP + one health-curve step"]
    D --> E["current HP = max (full heal)"]
    E --> F["+1 class point on the weapon's path"]
    F --> G{"new class tier?"}
    G -->|yes| H["title word"]
    G -->|no| I
    H --> I["class cards refresh"]
    I --> J["ONLEVELUP rules fire<br/>(amount = new level)"]
```

The XP bar is paced in dungeon runs: about 1 at-level run at L1, 2 at L5, then one more run every 15 levels (3 at L20,
4 at L35). `progression.baseXPToLevel2` rescales the whole curve; `progression.xpScalingFactor` multiplies it.

### Hero HP

```
T(L)          = (playerBaseHealth + healthPerLevel × (L − 1)) × healthCurve(L)
HP gained at L = max(1, floor(T(L)) − floor(T(L − 1)))
```

With base 100, +42 per level and the active curve (per-level bands to L10, then 5-level bands: L11–15 ×1.85, L16–20
×1.79, L21–25 ×3.60, L26–30 ×3.56, L31–35 ×4.26, ...), a hero has about:

| Level | 1 | 2 | 5 | 8 | 10 | 11 | 15 | 20 |
|---|---|---|---|---|---|---|---|---|
| Max HP (no gear) | 100 | 142 | 268 | 453 | 464 | 963 | 1275 | 1611 |

The curve keeps hero HP on the same growth as enemy HP. Gear that raises max HP adds the gained amount to current HP;
gear that lowers it keeps the same share: floor(current × new max ÷ old max).

### What an enemy shares and adds

| Shared with the hero | Enemy only |
|---|---|
| attributes, HP, armor as flat damage reduction | rarity, gold and XP rewards |
| the full status and resource set, statuses decaying per action length | a kit of cards instead of a chosen strip |
| an action pool with weights | an archetype attack profile (speed and damage shape) |
| its own rule book (affix, prefix and room lines) | a spawn prefix (Giant, Undead, ...) with tags, region and dungeon affixes |
| | packs: several enemies sharing one HP pool |

Enemy details: [../07-world/enemies.md](../07-world/enemies.md).

## System flow

```mermaid
flowchart LR
    SAVE[("Hero save")] --> HERO["Hero state"]
    DUN["Dungeon run"] -->|"XP, loot, full heal on clear"| HERO
    HERO -->|"effective attributes, HP"| FIGHT["Combat"]
    FIGHT -->|"damage, statuses, resources, tallies"| HERO
    GEAR["Equipment"] -->|"stats, cards, rules"| HERO
    TREE["Skill trees"] -->|"ranks → rules, cards"| HERO
    HERO -->|"rule owners"| RB["Rule book"]
    HERO --> SAVE
```

- **Owns**: everything in the table above, with those lifetimes.
- **Reads**: worn items (stats, cards, rules), learned ranks (rules, cards, attribute passives), the balance patch
  (HP curve, growth).
- **Writes**: effective attributes, max HP and strip length for combat; rule owners (items, sets, skills) for the
  rule book.
- **Events raised**: `ONLEVELUP` after a level is gained (after the dungeon's rewards); the combat events and hub events
  of every fight ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- **Order at fight start**: fight counters, resources and statuses reset; Persistence carries restore; Lucky rolls
  refill; `ONFIGHTSTART` fires. **At fight end**: `ONFIGHTEND`, Persistence snapshot, fight state cleared.
- **On load**: a learned node no longer in the trees is dropped (its points come back), ranks above a node's max rank
  are clamped, free roots are re-granted, and every item is brought up to the current item rules
  ([../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)).

## Data and knobs

| Knob | Value | Effect |
|---|---|---|
| `character.playerBaseHealth` | 100 | L1 max HP |
| `character.healthPerLevel` | 42 | linear HP per level before the curve |
| `character.healthCurve` | bands to L100 (above) | HP multiplier per level |
| `attributes.playerBaseAttributes` | 10 / 10 / 10 / 10 | starting STR / AGI / TEC / INT |
| `attributes.playerPrimaryStatPerLevel` / `playerSecondaryStatPerLevel` | 3 / 1 | growth on level-up |
| `progression.baseXPToLevel2`, `progression.xpScalingFactor` | patch | XP bar scale |

Each hero has its own save, keyed by name, level and a short hash; a dead hero's record is kept separately.

## Connections

- Reads: [../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md),
  [skill-trees.md](skill-trees.md), [../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Read by: [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md),
  [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md),
  [../08-ui/combat-display.md](../08-ui/combat-display.md).
