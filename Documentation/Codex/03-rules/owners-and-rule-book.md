[Codex](../README.md) › [Rules](README.md) › Owners and the rule book

# Owners and the rule book

Every rule belongs to an owner: a card, a worn item, a skill node, an enemy, a room or a dungeon. The
owner decides where the line is written, what it can hear and do, when it is active, and where it sits in resolution
order. A hero's active rules are gathered into one ordered list, the rule book; everything that reads rules (triggered
events, passive stats, event aliases, exemptions, tag aliases) reads that one list, so "what does this hero have" has one
answer.

**Zoom out:** [Rules](README.md) · **Related:** [rule-vocabulary.md](rule-vocabulary.md), [events-and-resolution.md](events-and-resolution.md), [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md), [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md), [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md), [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md), [../04-cards/card-sets.md](../04-cards/card-sets.md)

## Design intent

- **Each owner has a job.** Cards are the moment-to-moment verbs (they fire on their own swing). Items and base
  modifiers are the loot chase that changes how a build plays. Skill nodes scale an archetype. A piece's material gives it
  its heartbeat event. Enemies and rooms are the counters. Dungeons set a theme for a whole run.
- **Order is fixed, never learn order** (2026-11-18). Gains first, then owner order, then written order. Two heroes with
  the same gear and nodes resolve the same way however and whenever they got them.
- **The swing's own item comes first.** The worn piece that granted the card being swung resolves before other items.
- **Materials are triggers** (2026-11-29). A line written `ONMATERIAL -> ...` fires on the piece's material event (Bone:
  you take a hit; Glass: you crit; Willow: you combo). A skill node's ONMATERIAL is its branch's material. No material
  reads as ONCONNECT. Material currencies (RAGE, GRAZE, ...) were switched off 2026-11-29 and removed 2026-12-03, so
  material sets add no rules of their own.
- **Owners can silence and rewrite each other** (2026-11-28 / 11-29): MUTE drops another owner's lines; REWRITE /
  SHUFFLE change parts of its lines for the fight or dungeon.

## How it works

### Owner kinds

| Owner | Written in | Active when | Hears |
|---|---|---|---|
| Card | `rules` on the Actions row | during its own swing; its ONMISS / ONCRITICALMISS lines when you miss while it is up; its ONCOMBOEND lines when a chain it was played in ends | its swing's events, ONEACHHIT, hub events raised during its swing |
| Item | item lines (`crossWire` via ItemMods families), the base modifier (`modifier`), affix templates (TUNE, STORECOND, COUNTSDOUBLE, OPENER, FINISHER, BLOODPRICE, LISTEN, generated as item lines) | while worn | every event |
| Skill node | `crossWire` on a learned node; coded effects (conversion rows, hybrid accumulation and unique actions, per-rank pack mods) as lines after the node's written ones | while learned (rank > 0; temporary ranks count) | every event |
| Enemy | `rules` on its affixes and region family (EnemyAffixes) and on its spawn prefix (EnemyPrefixes); fixed affix shapes `ONCONNECT [CHANCE c%] -> APPLY status n` (on-hit) and `ONFIGHTSTART -> ADD status n` (start) | its fight | its own swing, being hit, hub and state events, its own ONTURN, the hero acting, ONFIGHTSTART, ONDEATH |
| Room | `enemyRules` on a room affix (every enemy in the room carries them) and `heroRules` (the hero carries them) | while in that room | as an enemy / as the hero |
| Dungeon | `heroRules` on a dungeon identity (EnemyAffixes `dungeons`), which the hero carries; `enemyRules` on the same identity, which every enemy in that dungeon carries (2026-12-07) | while in that dungeon | hero events / as an enemy |

What each owner may use is the owner table on [rule-vocabulary.md](rule-vocabulary.md#how-it-works).

### The hero's book, in order

```mermaid
flowchart TD
    W["Worn items<br/>Weapon, Head, Body, Legs, Feet"] --> K["Skill nodes in tree order<br/>Core, material branches, Rite;<br/>by tier, then position;<br/>coded lines after written"]
    K --> R["Room heroRules"]
    R --> D["Dungeon heroRules"]
```

| Owner | Order key |
|---|---|
| Card being swung | 0 (dispatched on its own, not in the book) |
| Items | 100 + slot (Weapon 0, Head 1, Body 2, Legs 3, Feet 4) |
| Skill nodes | 1000 + tree position |
| Enemy affixes / prefix | 100000 + affix order / 100050 |
| Room | 200000 |
| Dungeon | 300000 |

Within an owner, lines keep written order. An enemy's book is its affixes' lines in the order it got them, then its
prefix's lines, then the room's `enemyRules`, then the dungeon identity's `enemyRules` (order key 200001).

### ONMATERIAL binding

When the book is built, each item line written on ONMATERIAL is rebound to the piece's material event, and each skill
line to its branch's material event. A material's event is the event named in its MaterialBuilds `synthesis` entry
(`ON_TAKE_HIT = RAGE` → ONTAKEHIT); the part after `=` is the retired currency name.

| Material | Event | Material | Event |
|---|---|---|---|
| Iron | ONHEALTHTHRESHOLD | Glass | ONCRITICAL |
| Steel | ONCOMBOEND | Shadow | ONATTACK |
| Bone | ONTAKEHIT | Obsidian | ONKILL |
| Bronze | ONTURN | Willow | ONCOMBO |
| Gold | ONSLOW | Silver | ONFOCUS |
| Mithril | ONCONSECUTIVEATTACK | Crystal | ONCONNECT |
| Stone | ONCONNECT | Unknown | ONTURN |
| Strange | ONFIRSTHIT | Celestial | ONAFTERMISS |
| Wood | ONODD | Cloth | ONTAKEHIT |

### What changes the book

| Change | Effect |
|---|---|
| Equip or unequip, rank change, skill trees or set data reloaded, entering a room or dungeon | the book is rebuilt on its next read |
| RANK / AMPLIFY / CHARGE from events | held per hero for the fight (or dungeon); a rank change rebuilds the book |
| MUTE (passive while its conditions hold, or from an event) | the muted owners' lines are left out of the book that is read; muted cards skip their rules |
| REWRITE / SHUFFLE | the book is read with the rewritten copies; card rules too; coded lines are never rewritten; rewritten lines keep their rule identity, so gate counters carry |
| New fight / dungeon end | counters, charges, temporary ranks and amplifies, mutes, rewrites, delayed effects and tallies of that span are cleared |

### Card set overrides

A card set may replace or add owners' data while it is active ([../04-cards/card-sets.md](../04-cards/card-sets.md)):

| Set file | Effect on owners |
|---|---|
| Actions | replaces every card and its rules |
| SkillTrees | replaces the skill trees and their node lines |
| Modifications, ItemMods | add item-line templates and families (a family joins only if its name is free); families can carry a `materials` filter |
| EnemyPrefixes | add prefixes; a same-named prefix replaces the base row |
| RoomAffixes | add room affixes; a same-named one appends its `enemyRules` / `heroRules` |
| EnemyAffixes | each `dungeons` row appends its `heroRules` to the base dungeon theme (or adds the theme) |

A set can also replace a base data file whole through its manifest (the minimal set replaces EnemyAffixes,
EnemyPrefixes, RoomAffixes and the item files); a replaced file is read from the set and not added to.

In the shipped data only the `groundup-2026-11-29` set carries enemy, room and dungeon lines; the base EnemyAffixes,
EnemyPrefixes and RoomAffixes rows carry none.

## System flow

| State | Lifetime |
|---|---|
| A hero's rule book (ordered lines with owner, order, written index, phase) | cached; rebuilt when its inputs change |
| An enemy's book | built for its fight |
| Temporary ranks, amplifies, charges | per fight, or per dungeon with `FOR dungeon` |
| Mutes, rewrites | per fight, or per dungeon |

Reads: worn items and their rolled lines, materials, learned nodes and ranks, skill trees, MaterialBuilds, the current
room and dungeon. Writes: nothing outside itself; the engine reads it. Raises no events.

```mermaid
flowchart LR
    GEAR["Worn items<br/>lines, base modifier, material"] --> BUILD["Build book"]
    NODES["Learned nodes, ranks,<br/>skill trees"] --> BUILD
    SETS["MaterialBuilds<br/>synthesis events"] --> BIND
    ROOM["Current room and dungeon<br/>heroRules"] --> BUILD
    BUILD --> BIND["Bind ONMATERIAL"]
    BIND --> RAW["Raw book"]
    MUTE["Active mutes"] --> READ["Book as read"]
    REW["Active rewrites"] --> READ
    RAW --> READ
    READ --> ENGINE["Rule engine<br/>passives, triggers"]
```

## Data and knobs

| Data set | Field | Owner |
|---|---|---|
| Actions | `rules` | Card |
| Modifications | `crossWire` (49 rows in the base data); affix template `Effect` | Item |
| Weapons, Armor | `modifier` | Item (base modifier) |
| SkillTrees | node `crossWire` (132 rule nodes), `customEffectId` | Skill |
| Conversions | conversion rows owned by a node's `customEffectId` | Skill (coded) |
| MaterialBuilds | `material`, `synthesis` (the event before `=`); 18 materials | ONMATERIAL binding |
| EnemyAffixes | affix / family `rules`, `dungeons[].heroRules`, `dungeons[].enemyRules` | Enemy, Dungeon |
| EnemyPrefixes | `rules` | Enemy |
| RoomAffixes | `enemyRules`, `heroRules` | Room |

Knobs: none of its own; the book follows the data above.

## Connections

- Items and their lines: [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md),
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md), [../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md).
- Skill nodes: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md).
- Cards: [../04-cards/card-data-model.md](../04-cards/card-data-model.md), [../04-cards/card-sets.md](../04-cards/card-sets.md).
- Enemies, rooms, dungeons: [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- How the book resolves: [events-and-resolution.md](events-and-resolution.md).
