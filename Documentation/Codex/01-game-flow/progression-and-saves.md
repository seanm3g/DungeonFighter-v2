[Codex](../README.md) › [Game flow](README.md) › Progression and saves

# Progression and saves

What a hero keeps between runs and how it is stored. XP comes from rooms, kills, finds and clears. Each level adds
attributes, HP (with a full heal) and one class point on the equipped weapon's path; that point is a skill point (strip
slots come from the weapon's tier, not from levels). Each hero is one save record; a death turns it into a tombstone that can never
be loaded again.

**Zoom out:** [Game flow](README.md) · **Related:** [dungeon-run.md](dungeon-run.md), [state-machine.md](state-machine.md),
[../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
[../05-heroes/skill-trees.md](../05-heroes/skill-trees.md),
[../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md),
[../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)

## Design intent

- **A level every one to three dungeons.** The XP bar is built from what an at-level run pays: one run per level at L1,
  rising to two at L5, then one more run per 15 levels (3 at L20).
- **The first clear always levels.** A level-1 hero's first cleared dungeon pays at least the L1→2 bar.
- **Levels heal.** A level-up fills HP to the effective max, mid-run included; it is one of the three full heals
  (with clearing and leaving).
- **The weapon picks the growth.** The weapon worn at a level-up decides which attribute gets the large gain and which
  class earns the point. A class is where the points went, not a choice made once.
- **Every class grows HP the same way** (2026-11-30: class HP multipliers retired).
- **Systems arrive on their first event** (2026-11-18). Items, combos, statuses, the skill tree and the rest unlock per
  hero when they first happen; screens show nothing before its rung.
- **Death is permanent; history is kept.** A lost fight tombstones the save at once, so quitting on the death screen
  cannot bring the hero back, and the fighter joins the History log.

## How it works

**XP sources.** Base XP of a content level L is `enemyXPBase + L × enemyXPPerLevel` = 25 + 5L (at least 1).

| Source | When | XP |
|---|---|---|
| Room entry | each room entered | 0.5 × base(dungeon level), rounded down |
| Kill | each enemy beaten | the enemy's XP reward: base(enemy level) × its rarity reward multiplier |
| Search find | food or a potion found after a fight | 0.3 × base(item level), rounded down |
| Clear | dungeon completed | 10 × base(dungeon level); a level-1 hero's first clear: at least the L1→2 bar + 5 |

**XP bar** (XP needed to go from level L to L+1):

```
run XP(L)  = rooms(L) × ⌊0.5·base⌋ + hostileRooms(L) × enemiesPerRoom(L) × base + 10·base + ⌊0.3·base⌋
runs(L)    = 1 + (L−1)/4        for L ≤ 5
           = 2 + (L−5)/15       above
bar(L)     = floor(run XP(L) × runs(L) × anchor × scale),  at least 1
```

- `rooms(L)`: the average of the room-count roll ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)).
- `hostileRooms(n)` = p·n + (1−p)^n with p = `dungeonGeneration.hostileRoomChance` (0.8): at least one room is hostile.
- `enemiesPerRoom(L)` = min(max(1, ⌈L/2⌉), `dungeonScaling.enemyCountPerRoom`).
- `anchor` = `progression.baseXPToLevel2` / bar(1) when that knob is above 0, else 1.
- `scale` = `progression.xpScalingFactor` when above 0, else 1.

With bal-v99b:

| Level | base XP | one run | runs | bar |
|---|---|---|---|---|
| 1 | 30 | 388 | 1.0 | 388 |
| 5 | 50 | 780 | 2.0 | 1559 |
| 10 | 75 | 1400 | 2.33 | 3267 |
| 15 | 100 | 1870 | 2.67 | 4987 |
| 20 | 125 | 2335 | 3.0 | 7006 |

The bar and the HP step are curve values published per level as integer tables and rounded down (2026-12-08; before,
they rounded to nearest). Gaining XP: add it, then while XP ≥ bar(level), subtract the bar and gain a level. Each level gained runs one level-up
step, in order.

**Level-up step:**

```mermaid
flowchart LR
    XP["XP gained"] --> LVL["level +1<br/>(per bar crossed)"]
    LVL --> ST["attributes"]
    ST --> HP["max HP += curve step<br/>heal to full"]
    HP --> CP["class point<br/>(weapon's class)"]
    CP --> ACT["class cards re-added<br/>damage recomputed"]
    ACT --> UNL["unlock ladder refresh"]
    UNL --> EV["ONLEVELUP<br/>(amount = new level)"]
```

| Part | Rule | Knob |
|---|---|---|
| Attributes, weapon worn | the weapon type's attribute +3, the other three +1 (Mace STR, Sword AGI, Dagger TEC, Wand INT) | `attributes.playerPrimaryStatPerLevel` 3, `playerSecondaryStatPerLevel` 1 |
| Attributes, no weapon | the Mace gains, then +2 to all four; no class point | — |
| Max HP | step = floor(total(L)) − floor(total(L−1)), at least 1; total(L) = (base + perLevel × (L−1)) × curve multiplier at L | `character.playerBaseHealth` 100, `healthPerLevel` 42, `character.healthCurve` |
| Heal | current HP = effective max HP (gear included) | — |
| Class point | +1 to the weapon's class: Mace Barbarian, Sword Warrior, Dagger Rogue, Wand Wizard; the class's tree root is granted once it has points | — |
| Skill points | per class: its class points − points spent in its tree | [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md) |

The level-up screen shows the new level, attribute gains, class title, available skill points and class
point totals.

**Unlock ladder.** Each hero keeps the set of systems it has met, saved by name, plus free "seen" keys (such as
`status:bleed`) so a NEW card can mark a first appearance. Rungs: Board (open from the first fight), Items (first drop),
Combos (a second strip slot), Action interactions (first gear card next to the starter), Dungeon selection (more than
one dungeon on offer), Rooms (first room twist or non-hostile room), Bosses (first band boss), Regions (region travel),
Dice modifiers (first nudge or extra die), Statuses (first status in a fight), Synergies (first Uncommon), Loot depth
(first Rare), Material sets (two worn pieces of one material), Skill tree (first skill point), Stores (was the first
currency minted; with material currencies removed, nothing in play opens it). The ladder is refreshed on each level-up and on load.

**What a save holds** (one record per hero):

| Group | Fields |
|---|---|
| Identity | name, level, XP, `isDead` |
| Health | current HP, max HP |
| Attributes | strength, agility, technique, intelligence (base values) |
| Classes | barbarian / warrior / rogue / wizard points, skill ranks (node id → rank) |
| Combo | combo step, combo bonus, temporary combo bonus and its turns, damage reduction, strip card names in order |
| Gear | bag (items), head, body, legs, weapon, feet, charm |
| Place | current region id (default `forest`), dungeon difficulty anchor level |
| Records | session statistics, unlocked systems, pending Training Ground flag |

**When it is written.**

| Moment | Write |
|---|---|
| Save & return to main menu from the hub, Settings save | live save |
| Window closed or Exit Game, hero alive and not on the death screen | live save |
| Fight lost | tombstone (again from the death screen) |
| Stable hero steps | live save |

**Naming.** A hero's id is `{Name}_{Level}_{8 hex}`, made once when the hero first joins the roster: the name with
spaces and file-illegal characters replaced by `_`, the level at that moment (1 for a new hero, so it stays 1), and 8
random hex digits. The live save is `character_{id}_save`, the tombstone `character_{id}_dead`.

**Death.** The tombstone (the same record with `isDead` true) is written and the live save deleted. The fighter is
appended to the fighter history: name, level, killer, dungeon, room and the life's bests. On the death screen 0 or Enter
returns to the main menu (other keys do nothing, so a stray key cannot skip the summary) and the hero leaves the roster; a developer build also offers a clone (next generation name:
"Jr.", "III", "IV"...; full HP, session statistics reset, everything else kept; saved live again).

**Load.** Read the record (3 s timeout), refuse a tombstone, then rebuild the hero with these rules:

| Rule | Effect |
|---|---|
| Skill ranks | read node ranks (older saves: a list of node ids, rank 1 each); drop nodes no longer in SkillTrees; cap ranks at the node's max rank; grant tree roots for classes with points |
| Material names | legacy names are renamed (Damascus → Iron, MITHIRL → Mithril, IRON → Iron) on the item and its material prefix; the name is recomposed |
| Legacy implicit | an item that still names an old implicit trigger takes its base's catalog modifier (values stable per item name and base); a base no longer in the catalog rolls one from BaseModifiers |
| Base modifier shape | an item whose base modifier no longer matches its base's catalog rule (compared with every number ignored) re-rolls it from the catalog; an item with no modifier gets its base's |
| Trigger bundles | old item trigger bundles and equip effects are ignored |
| Charm | with the charm slot off, a worn charm moves to the bag |
| Cards | the hero's cards are rebuilt from the current card data; strip names are looked up by name (retired names resolve through the card set's aliases); an empty strip falls back to the default combo |
| Unlocks | a save without an unlock record opens every rung its state shows |

The main menu lists live saves as fighter cards from a light read of each record (cached until it is written again).

## System flow

| Owns | Lifetime |
|---|---|
| Level, XP | saved |
| Attributes (base), class points, skill ranks | saved |
| Max HP | saved; grows per level |
| Unlock ladder and seen keys | saved |
| Session statistics (kills, damage, dungeons cleared, ...) | saved; reset on clone |
| Hero save / tombstone records | on disk |
| Fighter history | on disk |

- **Reads:** XP grants from the run ([dungeon-run.md](dungeon-run.md)); the equipped weapon type; the health curve and
  attribute knobs; SkillTrees (to validate ranks, count spent points); the card catalog and aliases (to rebuild the
  strip); the item catalog and BaseModifiers (migrations).
- **Produces:** level-up rewards (attributes, HP, heal, class point), the level-up summary, unlocks, save and
  tombstone records, history entries.
- **Raises:** ONLEVELUP (amount = new level) after each level's rewards, wherever the XP came from.
- **Order on XP:** add XP → loop levels → per level: attributes → HP step and heal → class point → cards and damage
  refresh → unlocks → ONLEVELUP.
- **Order on death:** history entry → tombstone write → live save deleted → Death state.

```mermaid
flowchart LR
    RUN["Dungeon run"] -->|"XP"| PROG["Progression"]
    WEAP["equipped weapon"] --> PROG
    KNOBS["HP curve,<br/>attribute knobs"] --> PROG
    PROG -->|"attributes, class points"| HERO["Hero"]
    PROG -->|"skill points"| TREE["Skill trees"]
    PROG -->|"ONLEVELUP"| RULES["Rules"]
    HERO -->|"save / close"| REC[("save record")]
    RUN -->|"death"| TOMB[("tombstone")] 
    RUN -->|"death"| HIST[("fighter history")]
    REC -->|"load + migrations"| HERO
    CAT["SkillTrees, cards,<br/>item catalog"] -->|"load rules"| HERO
```

## Data and knobs

| Knob | Value (bal-v99b) | Effect |
|---|---|---|
| `progression.enemyXPBase` / `enemyXPPerLevel` | 25 / 5 | base XP per content level |
| `progression.baseXPToLevel2` | 0 (off) | pins the L1→2 bar and scales the whole curve |
| `progression.xpScalingFactor` | 0 (= 1) | XP bar multiplier |
| `dungeonGeneration.hostileRoomChance` | 0.8 | in the XP bar's expected run |
| `dungeonScaling.enemyCountPerRoom` | 2 | in the XP bar's expected run |
| `attributes.playerPrimaryStatPerLevel` / `playerSecondaryStatPerLevel` | 3 / 1 | attribute gains per level |
| `character.playerBaseHealth` / `healthPerLevel` | 100 / 42 | linear HP before the curve |
| `character.healthCurve.bands` | L1-2 1.0, L3 0.9, L4 0.88, L5-6 1.0, L7 0.9, L8 1.15, L9 1.05, L10 0.97, L11-15 1.853, L16-20 1.795, L21-25 3.602, ... L96-100 | HP multiplier by level |
| GeneralSettings `PlayerHealthMultiplier` | player setting | scales a new hero's HP |

## Connections

- Fed by: the run ([dungeon-run.md](dungeon-run.md)), enemy XP rewards ([../07-world/enemies.md](../07-world/enemies.md)).
- Feeds: attributes and classes ([../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md)),
  skill points ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)), ONLEVELUP / ONDEATH rules
  ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- Saves: items ([../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)), base modifiers
  ([../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), the strip
  ([../04-cards/card-data-model.md](../04-cards/card-data-model.md)), card sets ([../04-cards/card-sets.md](../04-cards/card-sets.md)).
