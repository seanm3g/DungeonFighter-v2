[Codex](../README.md) › Heroes

# Heroes

The hero is the one thing the player keeps from dungeon to dungeon. A hero is a `Character`: four attributes, four
class-point paths fed by the weapon it levels with, a skill tree per path, five equipment slots and a combo strip. The
same class is the base of every enemy (`Enemy : Character`), so combat code reads one model for both sides. This section
covers the model, what the attributes and classes do, and the skill trees.

```mermaid
flowchart LR
    LVL["Level up<br/>(XP)"] --> STATS["Attributes<br/>STR AGI TEC INT"]
    LVL --> CP["Class point<br/>on the weapon's path"]
    LVL --> HP["Max HP<br/>(health curve)"]
    CP --> TIER["Class tier<br/>title + strip slot"]
    CP --> SP["Skill points"]
    SP --> TREE["Skill tree<br/>rule nodes, cards"]
    TREE --> RB[("Rule book")]
    GEAR["Equipment<br/>(06-items)"] --> STATS
    GEAR --> RB
    STATS --> COMBAT["Combat<br/>damage, speed, rolls, AMP"]
    RB --> COMBAT
```

## Pages

| Page | Covers |
|---|---|
| [character-model.md](character-model.md) | `Actor` → `Character` → `Enemy`, the component classes, the facade, level-up, HP, saves |
| [attributes-and-classes.md](attributes-and-classes.md) | STR / AGI / TEC / INT and their formulas, class points and tiers, class tags, the 12 archetypes, hybrids, no class scalers |
| [skill-trees.md](skill-trees.md) | SkillTrees.json, tier bands and gates, either-or picks, rank × power, rule vs coded nodes, hybrids, Persistence, conversions |

## Key design decisions

| Date | Decision |
|---|---|
| 2026-10-25 | Class trees open with a Core trunk; branches gate on class points earned in that class (`SkillTreesConfig.TierPointGates`). |
| 2026-11-07 | Any class wears any material; a class tree counts only its own three materials. |
| 2026-11-16 | Branches are tier bands; `excludes` makes either-or picks; a three-way Rite pick per class. |
| 2026-11-18 | Skill nodes change systems instead of adding stat trickles; most nodes are rule lines (SKILL_NODE_REDESIGN). |
| 2026-11-20 | Skill code runs as coded rules in the rule book (`SkillRules`); nothing subscribes to the combat bus on its own. |
| 2026-11-29 | Content is built from 12 archetypes, three per class, one per class material (GROUND_UP_CONTENT). |
| 2026-11-30 | Class damage / HP multipliers retired: a class scales nothing hidden; parity comes from visible content. |

## Code roots

| Path | Holds |
|---|---|
| `Code/Entity/` | `Actor`, `Character`, `Enemy`, the component classes, `LevelUpManager`, `EquipmentManager` |
| `Code/Entity/Services/`, `Code/Entity/Save/` | save / load (`CharacterSaveService`, `CharacterSerializer`) |
| `Code/Game/SkillTree/` | `SkillTreeService`, `SkillTreePrerequisites`, `HybridTrees`, `ClassTags` (+ `SkillRanks`, `ClassCadence`) |
| `Code/Combat/Rules/SkillRules.cs`, `Code/Combat/ConversionTable.cs`, `Code/Combat/Persistence.cs` | coded skill rules |
| `Code/Config/SkillTreesConfig.cs`, `Code/Config/ClassPresentationConfig.cs`, `Code/Config/CharacterConfig.cs` | tree schema, class names / tiers, HP and attribute config |

## Data roots

| File | Holds |
|---|---|
| `GameData/SkillTrees.json` | default trees: 4 class trees (39–42 nodes) + 6 hybrid trees (7 nodes), 204 nodes |
| `GameData/CardSets/groundup-2026-11-29/SkillTrees.json` | ground-up trees: 4 × 33 + 6 × 9 = 186 nodes, used when that card set is active |
| `GameData/Conversions.json` | the conversion table (5 rows) |
| balance patch `character`, `attributes`, `classPresentation`, `combat` | HP curve, attribute growth, tier thresholds, attribute formulas |

## Deep docs (L3)

- [SKILL_TREE_DESIGN.md](../../SKILL_TREE_DESIGN.md): trunk, depth gates, hybrid tree board (2026-10).
- [SKILL_NODE_REDESIGN_2026-11-18.md](../../SKILL_NODE_REDESIGN_2026-11-18.md): stat-trickle nodes to rule nodes.
- [GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md): the 12 archetypes, starting kits, the 29-node tree template.
- [RULE_WIRING.md](../../RULE_WIRING.md): the rule language skill nodes are written in.
