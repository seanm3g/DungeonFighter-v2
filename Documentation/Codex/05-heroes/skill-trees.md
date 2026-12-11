[Codex](../README.md) › [Heroes](README.md) › Skill trees

# Skill trees

Each class path has a skill tree bought with that path's class points, and each pair of classes has a small hybrid
tree. Almost every node is a rule line in the shared rule language, so a learned node joins the hero's rule book next
to gear; some nodes add a card, and a few run fixed effects (conversions, hybrid bonuses, persistence). Trees are where
a hero picks an archetype and commits to it.

**Zoom out:** [Heroes](README.md) · **Related:** [attributes-and-classes.md](attributes-and-classes.md),
[../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md),
[../04-cards/card-sets.md](../04-cards/card-sets.md), [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md)

## Design intent

- A node changes a system (tags, statuses, stores, the strip, a rule's event) instead of adding a stat trickle
  (2026-11-18). A rank-1 node at power 1 does exactly what its text says.
- Branches are named by class material: `ONMATERIAL` on a branch node fires on that material's event, so a branch is
  one archetype's heartbeat (2026-11-29).
- Depth costs commitment: a tier opens only after enough class points **earned** on that path.
- Real choices: nodes on the same tier of a branch are parallel options; `excludes` makes either-or pairs; each class
  has a three-way Rite pick, one door per other class.

## How it works

### Two tree sets

The active card set may bring its own trees; otherwise the default trees load ([../04-cards/card-sets.md](../04-cards/card-sets.md)).

| Set | Class trees | Hybrid trees |
|---|---|---|
| Default | 39–42 nodes: Core trunk t0–t10 (forks at t4 and t8), Rite and three material branches t12–t18, three sink nodes at t18; 132 of the 204 nodes are rule nodes | 7 nodes each, fixed effects |
| Ground-up (`groundup-2026-11-29`) | 33 nodes: Core t0–t10 (7 rule nodes + 4 card unlocks at t1 / t3 / t5 / t7), three material branches of 6, Rite of 4; rule lines only | 9 nodes each: attribute node + 7 rule nodes with explicit `requires` |
| TEST_Barbarian_v1 (`test-barbarian-v1`, 2026-12-11) | The ground-up set with the Barbarian tree swapped for a 10-node test tree: Core t0 / t1 / t2 rows (each row opened by any node on the row below), 4 card unlocks (WAR CRY, REAP, CULL, FRENZY; their "next 2 actions" charges are `ArmedSwings`), passives Thick Blood / Brute Force / Scarred Hide, conditions Pain Fuels Rage / Last Stand. Built by `Scripts/build-test-barbarian-v1.py`; tests `TestBarbarianV1Tests` | as ground-up |

**Ground-up branch template** (per archetype):

| Part | Tier (points needed) | Nodes | Cost | Ranks |
|---|---|---|---|---|
| Core | t0–t10 (0) | Might (rank 5, `WHILE -> STR 2`), weapon tag, signature-status payoff, a defence, a kill reward, *Unrelenting* (`WHILE -> COMBO 1 PER STEP 2`), a status chain; 4 card unlocks | 1 | 1 (Might 5, some 3) |
| Band 1 | t11 (10) | 2 parallel: the heartbeat's first payoff and its defence | 2 | 3 |
| Band 2 | t15 (18) | an either-or pair: the heartbeat into two different second hooks | 3 | 1 |
| Band 3 | t17 (40) | 1 amplifier on the archetype's lines | 3 | 3 |
| Capstone | t19 (70) | 1 rewrite or rule bend | 5 | 1 |
| Rite | t13 (10) / t18 (55) | three either-or doors (one per other class) / one Kinship node | 2 / 5 | 1 |

Example, Barbarian Wrath (Bone, heartbeat "you take a hit"): Hurt Back `ONMATERIAL -> GRANT DAMAGE 5% FOR rolls 1`,
Thick Hide `ONMATERIAL EVERY 2 -> ADD temphp 3`, Spite `ONMATERIAL -> APPLY stagger 1` or Bloodthirst
`ONCONNECT IF HP<50 -> HEAL 5%`, Wrath Unbound `WHILE IF HP<50 -> AMPLIFY SKILLS 10%`, Undying Rage
`ONLETHAL ONCE -> HEAL 20 THEN REWRITE SKILLS GATE INTO NONE`.

Core defence first (class-parity pass, 2026-12-03): Barbarian Thick Skull and Wizard Warding sit at t4 and read
`WHILE -> TAKEN -4%` (4% less damage taken per rank, 3 ranks); the damage nodes they swapped with, Bruiser and Searing,
moved to t6. Warrior Guarded Strikes reads `WHILE IF fortify>=1 -> DAMAGE 5%` (damage while Fortified).

### Learning a rank

```mermaid
flowchart TD
    A["learn node"] --> B{"rank < max rank?"}
    B -->|no| X1["refused: max rank"]
    B -->|yes| C{"hybrid tree?"}
    C -->|yes| H["both parents ≥ 10 points,<br/>tier gate on the lower parent,<br/>half the cost from each parent"]
    C -->|no| D{"tier open?<br/>class points earned ≥ gate"}
    D -->|no| X2["refused: prerequisites"]
    D -->|yes| E{"shut out by a learned node<br/>(either side's excludes)?"}
    E -->|yes| X2
    E -->|no| F{"predecessor learned?"}
    F -->|no| X2
    F -->|yes| G{"cost ≤ available points<br/>on this path?"}
    G -->|no| X3["refused: points"]
    G -->|yes| OK["rank + 1"]
```

- **Tier gates** (class points earned on the path): t0–t10 0; t11–t14 10; t15 18; t16 28; t17 40; t18 55; t19 70. A
  tree file may set its own gates with a top-level `tierPointGates` list (index = tier; tiers past its end use the last
  entry; 2026-12-07). The minimal card set uses `[0, 1, 4, 9]`.
- **Predecessor**: a node that lists `requires` needs all of them. Otherwise a Core node needs any node on the nearest
  lower Core tier (two nodes on one tier are a fork that merges again); a branch node needs any node on the nearest
  lower tier of its branch; a branch's first band needs the top Core node. Hybrid nodes without `requires` unlock in
  order.
- **Points**: available = class points − Σ (cost × rank) on that tree. Each rank costs `cost` again. A tier-0 root with
  cost 0 is granted once the path has a point.
- **Hybrids**: open at 10 points in each parent; tier gates on the lower parent's points 10 / 10 / 15 / 20 / 30 (t0–t4);
  each rank takes half its cost from each parent (the first parent rounds up).
- **Reveal**: a low-level hero sees learned and learnable nodes plus the next tier up; deeper tiers show as a count.

### Rank × power

A rule node's amounts scale by `max(1, rank) × power` when the rule book is built. `NEXTROLL` and `SPEND` keep their
written number. A worn `RANK node n` line (a base modifier) adds n effective ranks to a node the hero has learned; it
never teaches a node and does not count for prerequisites.

### Node kinds

| Kind | Data field | Effect |
|---|---|---|
| Rule node | `crossWire` (`;`-separated lines) | skill-owned rules in the rule book, in tree order |
| Card node | `unlockActionName` | adds the card to the hero's pool |
| Attribute passive | rule `WHILE -> STR n` etc. | folded into the effective attribute |
| Conversion node | `customEffectId` owning a Conversions row | on each connect, consumes target statuses and produces others |
| Hybrid nodes | `customEffectId` (attribute, material, actions, accumulation) | secondary attribute as primary; merged tags; hybrid cards; +1 attribute or tag per connect this fight × power |
| Persistence node | `persist` | stores carried into the next fight |
| Sink node | `damageModPerRank`, `healOnHitPerRank` | flat damage or heal per hit per rank, with that class's weapon in hand, primary tree only |

**Fixed effects** resolve as skill-owned `ONCONNECT` rules, after the node's written rules and in tree order:

- **Conversions** (Conversions data set, 5 rows): `venom_mace`, `envenomed_edge`, `hemorrhage` (early phase, with the
  gains); `kindle`, `thermal_shock` (late phase). Each row: `requires` (target statuses), `chance`, `consume` and
  `produce` amounts (`4`, `all`, `half:bleed`), `produceOnCrit`, `repeatOnCrit`. Poison units are 0.25% max HP.
- **Hybrid cards**: 12 (two per hybrid: BODY BLOW, WARBRUTE SMASH, PROWESS RUSH, RAVAGER FLURRY, WILLFIRE, RAGECALLER
  HOWL, FINESSE THRUST, DUELIST FEINT, WITS ARC, SPELLBLADE WEAVE, MIND HEX, HEXBLADE CURSE). Each gets +25% of its
  hybrid's bonus (damage, speed, AMP, accuracy, combo, status) per 10 of the secondary attribute or of hybrid tags.
- **Persistence** (default trees, all at t17): Barbarian `hero:harden,fortify`, Warrior `hero:streak,focus`, Rogue
  `target:expose,mark,poison,bleed,burn` (the dead foe's statuses jump to the next foe), Wizard `hero:focus,temphp`.
  The ground-up trees have none.

## System flow

```mermaid
flowchart LR
    CP["class points"] --> LEARN["learn rank"]
    TREES[("SkillTrees")] --> LEARN
    LEARN --> RANKS[("learned ranks (saved)")]
    RANKS --> RB["rule book: skill owners,<br/>scaled rank × power"]
    GEARRANK["worn RANK lines"] --> RB
    RANKS --> POOL["card pool"]
    RANKS --> ATTR["effective attributes"]
    RANKS --> FIX["conversions, hybrid bonuses"]
    FIX --> RB
    RANKS --> PERS["persistence snapshot"]
    MAT["branch material"] -->|"ONMATERIAL event"| RB
```

- **Owns**: learned ranks (saved); hybrid accumulation and banked combo steps (per fight); persistence snapshots
  (fight end → next fight start).
- **Reads**: class points, the active tree set, the material event table, worn `RANK` lines.
- **Writes**: skill-owned rules into the rule book (rebuilt when ranks or trees change), cards into the pool, attribute
  passives, and the primary-attribute override for hybrids.
- **Events heard**: every event its rule lines name; conversions and hybrid accumulation hear `ONCONNECT`.
- **Order in the rule book**: worn items (Weapon → Feet), then skill nodes in tree order (never learn
  order); a node's written lines, then its fixed effect.

## Data and knobs

SkillTrees node fields:

| Field | Meaning |
|---|---|
| `id`, `name`, `branch`, `tier` | identity and position (`Core`, `Rite`, a material name, or a hybrid lane) |
| `type` | Action, Passive, Mastery, Rule (display) |
| `cost`, `maxRank`, `power`, `free` | price per rank, ranks, rule scale, no-cost flag |
| `scaleByRank`, `rankValues` | `false` = rule amounts stay as written at every rank (the node gates one line per rank with `IF RANK:id`); a coded effect's amount per rank (`SkillRanks.RankValue`, e.g. Brute Force `str_damage_pct`, which adds to the stat damage boost with `STATDMG` lines) |
| `requires`, `excludes` | explicit prerequisites (all); either-or partners (checked both ways) |
| `crossWire`, `unlockActionName`, `customEffectId`, `persist`, `damageModPerRank`, `healOnHitPerRank` | what the node does |
| `effect`, `payoff` | card text; `{n}` shows as n × power |

Tree fields: `classKey`, `title`, `weapon`, `stat`, `identity`, `parents` (hybrids), `nodes`. File field:
`tierPointGates` (optional, replaces the fixed tier gates above). Tier gates and hybrid gates are not patch knobs.

## Connections

- Reads: [attributes-and-classes.md](attributes-and-classes.md), [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md),
  [../04-cards/card-sets.md](../04-cards/card-sets.md).
- Read by: [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md),
  [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md),
  [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).
