[Codex](../README.md) › Heroes

# Heroes

The hero is the one thing the player keeps from dungeon to dungeon. A hero is a combatant with four attributes, four
class-point paths fed by the weapon it levels with, a skill tree per path, five equipment slots and a combo strip.
Enemies are combatants of the same model without gear choice or skill trees, so every status, rule and damage formula
works on both sides. This section covers the hero's state, what the attributes and classes do, and the skill trees.

```mermaid
flowchart LR
    XP["XP from dungeons"] --> LVL["Level up"]
    LVL --> STATS["Attributes<br/>STR AGI TEC INT"]
    LVL --> CP["Class point<br/>on the weapon's path"]
    LVL --> HP["Max HP<br/>(health curve)"]
    CP --> TIER["Class tier<br/>title + strip slot"]
    CP --> SP["Skill points"]
    SP --> TREE["Skill trees<br/>rule nodes, cards"]
    TREE --> RB[("Rule book")]
    GEAR["Equipment"] --> STATS
    GEAR --> RB
    STATS --> COMBAT["Combat<br/>damage, speed, rolls, AMP"]
    RB --> COMBAT
```

## Pages

| Page | Covers |
|---|---|
| [character-model.md](character-model.md) | what a hero holds, each field's lifetime, level-up, hero HP, what enemies share |
| [attributes-and-classes.md](attributes-and-classes.md) | STR / AGI / TEC / INT formulas, class points and tiers, strip length, class tags, the 12 archetypes, hybrids |
| [skill-trees.md](skill-trees.md) | the two tree sets, tier gates and bands, either-or picks, rank × power, node kinds, hybrids, persistence, conversions |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-10-25 | Class trees open with a Core trunk; deeper tiers gate on class points earned in that class. |
| 2026-11-07 | Any class wears any material; a class tree counts only its own three materials. |
| 2026-11-16 | Branches are tier bands; `excludes` makes either-or picks; each class has a three-way Rite pick. |
| 2026-11-18 | Skill nodes change systems instead of adding stat trickles; most nodes are rule lines. |
| 2026-11-20 | Skill effects that need special handling resolve as skill-owned rules in the rule book, in tree order. |
| 2026-11-29 | Content is built from 12 archetypes, three per class, one per class material. |
| 2026-11-30 | Classes scale nothing hidden: no class damage or HP multiplier; class parity comes from visible content. |

## Data sets owned

| Data set | Holds |
|---|---|
| SkillTrees (default) | 4 class trees of 39–42 nodes + 6 hybrid trees of 7 nodes (204 nodes) |
| SkillTrees (ground-up card set) | 4 class trees of 33 nodes + 6 hybrid trees of 9 nodes (186 nodes); replaces the default while that set is active |
| Conversions | the conversion table (5 rows) |
| Hero save | level, XP, class points, learned ranks, equipment, bag, strip |
| Balance patch sections `character`, `attributes`, `classPresentation`, `combat`, `comboSystem`, `earlyGame` | HP curve, attribute growth, tier thresholds, attribute formulas |
