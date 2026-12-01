[Codex](../README.md) › [Heroes](README.md) › Skill trees

# Skill trees

Each class path has a skill tree, bought with that path's class points, and each pair of classes has a small hybrid
tree. A node is almost always a rule line in the shared rule language, so a learned node joins the hero's rule book
next to gear; a few nodes add a card, and a handful run as coded rules. Trees are where a hero picks an archetype and
commits to it.

**Zoom out:** [Heroes](README.md) · **Zoom in:** [SKILL_TREE_DESIGN.md](../../SKILL_TREE_DESIGN.md),
[SKILL_NODE_REDESIGN_2026-11-18.md](../../SKILL_NODE_REDESIGN_2026-11-18.md),
[GROUND_UP_CONTENT_2026-11-29.md](../../GROUND_UP_CONTENT_2026-11-29.md) · **Related:**
[attributes-and-classes.md](attributes-and-classes.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
[../04-cards/card-sets.md](../04-cards/card-sets.md), [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)

## Design intent

- A node changes a system (tags, statuses, stores, the strip, a rule's event) instead of adding a stat trickle
  (2026-11-18). A rank-1 node at power 1 does exactly what its text says.
- Branches are named by class material: `ONMATERIAL` on a branch node fires on that material's event, so the branch is
  the archetype's heartbeat (2026-11-29).
- Depth costs commitment: a tier opens only after enough class points **earned** on that path.
- Real choices: nodes on the same tier of a branch are parallel options; `excludes` makes either-or pairs, and each
  class has a three-way Rite pick (a door to one of the other three classes).
- No class scales from code: skill effects are rules in the rule book, resolved in tree order and visible in the trace.

## How it works

**Which trees.** `SkillTreesConfig.TryLoadFromGameDataFile` loads the active card set's `SkillTrees.json` when it has
one, else `GameData/SkillTrees.json` ([../04-cards/card-sets.md](../04-cards/card-sets.md)).

| Trees | Class trees | Hybrid trees | Node kinds |
|---|---|---|---|
| Default `GameData/SkillTrees.json` | 39–42 nodes: Core trunk t0–t10, Rite + 3 material branches t12–t18, 3 sinks | 7 nodes, coded effects | 132 rule nodes (`customEffectId` `rule` / `crosswire`), Action, Passive, Mastery |
| Ground-up `CardSets/groundup-2026-11-29/SkillTrees.json` | 33 nodes: Core t0–t10 (7 rule + 4 card unlocks), 3 branches × 6 (t11 / t15 / t17 / t19), Rite 4 (t13, t18) | 9 nodes, rule lines with explicit `requires` | rule lines only (no coded class nodes) |

**Ground-up branch shape** (per archetype): band 1 at t11, 2 parallel nodes, rank 3, cost 2; band 2 at t15, an
either-or pair, cost 3; band 3 at t17, rank 3, cost 3 (an amplifier); capstone at t19, cost 5 (a rewrite or rule bend).
Rite: three either-or doors at t13 (cost 2) and a Kinship node at t18 (cost 5). Example, Barbarian Wrath (Bone):
Hurt Back `ONMATERIAL -> GRANT DAMAGE 5% FOR rolls 1`, ..., Undying Rage `ONLETHAL ONCE -> HEAL 20 THEN REWRITE SKILLS GATE INTO NONE`.

**Learning a rank** (`CharacterProgression.TryLearnSkillNode`):

```mermaid
flowchart TD
    A["learn node"] --> B{"rank < maxRank?"}
    B -->|no| X1["MaxRankReached"]
    B -->|yes| C{"hybrid tree?"}
    C -->|yes| H["both parents unlocked (10 + 10),<br/>tier gate on lower parent,<br/>half the cost from each parent"]
    C -->|no| D{"tier open?<br/>class points ≥ TierPointGates[tier]"}
    D -->|no| X2["PrerequisitesMissing"]
    D -->|yes| E{"excluded by a learned node<br/>(either side's excludes)?"}
    E -->|yes| X2
    E -->|no| F{"predecessor learned?"}
    F -->|no| X2
    F -->|yes| G{"cost ≤ available points<br/>on this path?"}
    G -->|no| X3["InsufficientPoints"]
    G -->|yes| OK["rank + 1"]
```

- **Tier gates** (`SkillTreesConfig.TierPointGates`, class points earned on the path): t0–t10 0; t11–t14 10; t15 18;
  t16 28; t17 40; t18 55; t19 70.
- **Predecessor** (`SkillTreePrerequisites.AreMet`): explicit `requires` when a node lists them (AND); else Core nodes
  need any node on the nearest lower Core tier (a tier with two nodes is a fork); other class-tree nodes need any node
  on the nearest lower tier of their branch (`GetBandPredecessorOptions`), and a branch's first band needs the trunk
  tip (top Core node). Hybrid trees without `requires` stay single-file.
- **Points**: available = class points − Σ(cost × rank) on that tree; each rank costs `cost` again. A tier-0 root with
  cost 0 is granted for free once the path has a point (`EnsureSkillTreeRootsGranted`).
- **Hybrids** (`HybridTrees`): open at 10 points in each parent (`UnlockPointsPerParent`); tier gates on the lower
  parent's points 10 / 10 / 15 / 20 / 30; each rank takes half its cost from each parent. The attribute node makes
  the secondary attribute (e.g. Body = STR + AGI) the hero's primary; the material node merges both parents' class tags.
- **Screen**: a low-level hero sees learned and learnable nodes plus the next tier up; deeper tiers show as a count
  (`SkillTreeService.RevealedMaxTier`).

**Rank × power.** A rule node's lines are scaled by `max(1, rank) × power` when the rule book is built
(`CrossWires.LearnedNodeRuleGroups`); `NEXTROLL` and `SPEND` keep their written number. Worn `RANK node n` lines (base
modifiers) add effective rank to a learned node without changing the learned rank (`SkillRanks`).

**Node kinds**

| Kind | Field | Runs as |
|---|---|---|
| Rule node | `crossWire` (`;`-separated lines) | skill-owned rules in the rule book, tree order ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)) |
| Card node | `unlockActionName` | adds the card to the pool (`SkillTreeService.ApplyLearnedSkillActions`) |
| Coded node | `customEffectId` matching a coded effect | `SkillRules`: a skill-owned `ONCONNECT` rule with verb `CODE`, after the node's written rules |
| Persistence node | `persist` | `Persistence` snapshots stores at fight end and restores them at the next fight's start |
| Sink node | `damageModPerRank` / `healOnHitPerRank` | `SkillRules` per-rank pack mod, primary class tree only, that class's weapon in hand |

**Coded rules** (`SkillRules.Coded`): the conversion table rows (`GameData/Conversions.json`: `venom_mace`,
`envenomed_edge`, `hemorrhage` early phase; `kindle`, `thermal_shock` late; each owned by the node whose
`customEffectId` matches), hybrid accumulation (+1 secondary attribute or hybrid tag per connect this fight × power),
the 12 hybrid cards (+25% of the hybrid's bonus per 10 of the attribute or hybrid tags, `HybridBonusPerTen`), and sink
mods. Persistence (default trees only): Barbarian `hero:harden,fortify`, Warrior `hero:streak,focus`, Rogue
`target:expose,mark,poison,bleed,burn`, Wizard `hero:focus,temphp`, all at t17.

## Architecture

| File / class | Role |
|---|---|
| `Code/Config/SkillTreesConfig.cs` | schema (`SkillTreeDefinition`, `SkillTreeNodeDefinition`), loading, `TierPointGates`, spent points |
| `Code/Entity/CharacterProgression.cs` | learned ranks, `TryLearnSkillNode`, hybrid learning, free roots |
| `Code/Game/SkillTree/SkillTreePrerequisites.cs` | tier gate, bands, Core forks, excludes, requirement text |
| `Code/Game/SkillTree/SkillTreeService.cs` | learn orchestration, card unlocks, viewable trees, reveal, display model |
| `Code/Game/SkillTree/HybridTrees.cs` | the six hybrids: unlock, gates, cost split, secondary attribute, tag merge |
| `Code/Game/SkillTree/ClassTags.cs` (`SkillRanks`, `ClassCadence`) | rank / power lookup by `customEffectId` (cached per hero), class tags |
| `Code/Combat/CrossWires.cs` (`LearnedNodeRuleGroups`) | rule nodes scaled by rank × power |
| `Code/Combat/Rules/SkillRules.cs` | coded skill rules |
| `Code/Combat/ConversionTable.cs`, `Code/Combat/Persistence.cs` | conversion rows, persisted stores |
| `Code/Game/SkillTree/SkillEffectRouter*.cs` | attribute bridge (`GetSkillAttributeBonus`), card previews; no bus subscriptions |

**Extension points.**
- New node: add it to the active `SkillTrees.json` with `crossWire` lines; run `DF.exe RULELINT`
  ([../03-rules/rule-tooling.md](../03-rules/rule-tooling.md)). Saves keep node ids; removed ids refund on load.
- New coded effect: add a row to `Conversions.json` owned by a `customEffectId`, or a case in `SkillRules.Coded`.
- The synergy bot prices nodes with `synergy-bot.json` weights ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Data and knobs

| Field | Meaning |
|---|---|
| `id`, `name`, `branch`, `tier` | identity and position (`Core`, `Rite`, a material, or a hybrid lane) |
| `type` | Action, Passive, Mastery, Rule (display; behaviour follows the fields below) |
| `cost`, `maxRank`, `power`, `free` | price per rank, ranks, rule scale, no-cost flag |
| `requires`, `excludes` | explicit AND prerequisites; either-or partners |
| `crossWire`, `unlockActionName`, `customEffectId`, `persist`, `damageModPerRank`, `healOnHitPerRank` | what the node does |
| `effect`, `payoff` | card text (`{n}` tokens scale with power) |

Tier gates and hybrid gates are code constants, not patch knobs.

## Connections

- Reads: class points ([attributes-and-classes.md](attributes-and-classes.md)), the material event table
  ([../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)).
- Read by: the rule book and engine ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)), base modifiers that `RANK` a node
  ([../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), the skills screen
  ([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)).

## Loose ends

- SKILL_TREE_DESIGN.md (2026-10) describes the old 10-tier depth gate `[0,0,2,5,10,18,28,40,55,70]` and a Confluence
  column; the code uses the 20-entry `TierPointGates` above and the Confluence branch is gone.
- GROUND_UP_CONTENT calls the class tree "29 nodes"; the data has 33 (29 rule nodes + 4 card unlocks on Core t1 / t3 /
  t5 / t7).
- The 39 `RANK node n` base modifiers in Weapons.json / Armor.json (tier 3, e.g. Battle Flail `RANK b-bruiser 1`) all
  name ground-up nodes; only 2 of those ids exist in the default trees, so with the default trees the rest do nothing.
- The default Warrior tree has two nodes named "Unbroken Stride" (a Core node and the Persistence node `w-persist`);
  anything that looks nodes up by name sees both.
- `SkillTreesConfig.TierCosts` and the `sharedWith` side rail survive in code; class trees no longer rely on either.
