[Codex](../README.md) › [Cards](README.md) › Card data model

# Card data model

A card is one record of the Actions data set. Its body (damage, hits, speed, block) decides the raw swing; its tags route
it to pools, give small built-in bonuses and feed rule conditions; its rules carry every other effect. This page is the
record and the ways a card reaches the hero's strip.

**Zoom out:** [Cards](README.md) · **Related:** [card-sets.md](card-sets.md), [verbs-and-cadence.md](verbs-and-cadence.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md), [../06-items/item-generation.md](../06-items/item-generation.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **A card is a body plus rules** (2026-11-24). Every effect beyond the swing itself is a rule line on the card, in the
  grammar items and skills use ([../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md)).
- **Card rules fire only on the card's own swing**, plus its ONMISS / ONCRITICALMISS lines when you miss while it is up
  ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- **Every rollable card belongs to one class, one hybrid or neither** (2026-11-12), by tags. A hero's in-class cards are
  its class, the three hybrids that include it, and the neutral cards.
- **Only weapons lean in-class** (2026-11-14): a weapon's card is from its own class 70% of the time; other slots draw
  from the whole pool.
- **Rarer cards drop less**: each rarity step halves the gear-roll weight.
- **Descriptions state mechanics only** (2026-11-15): no "starter" / "basic" labels, no flavor
  ([card-text-and-tooltips.md](card-text-and-tooltips.md)).
- **Enemies swing the same cards** (2026-11-27): enemy kits name cards; `enemy`-tagged cards are enemy-only.

## How it works

### The record

| Field | Meaning | Example |
|---|---|---|
| `action` | name and id (case-insensitive; the last row wins on a duplicate) | `CRUSH` |
| `damage` | damage multiplier of the swing (100% when blank) | `100%` |
| `numberOfHits` | hits per swing (1 when blank) | `1` |
| `speed` | action length; higher is slower (1.0 when blank) | `1.00` |
| `block` | Defense stance the swing leaves, in percent points: 0 aggressive, 100 neutral, 180 defensive (0–500, blank = 100) | `100` |
| `dps` | display only (damage ÷ speed) | `100%` |
| `tags` | comma list: pool gates, class / hybrid, roles, mechanic and roll tags | `class, barbarian, mace, payoff` |
| `tier` | 1–3; a local setting may hide cards above a tier | `1` |
| `rarity` | COMMON, UNCOMMON, RARE, EPIC, LEGENDARY; gear-roll weight | `COMMON` |
| `rules` | `;`-separated rule lines; a line with no event is ONCONNECT | `-> APPLY stagger 1; IF SLOTSLEFT=0 -> APPLY stagger 2` |
| `description` | player text in the card text style | `Stagger 1. Close: Stagger 3 instead.` |
| `cost` | `HP n`: pay n% max HP when the card resolves | `HP 5` |
| `opener`, `finisher` | strip routing flags | `true` |
| `target` | `self`, `enemy`, `environment` (single enemy when blank) | `self` |
| `cadenceBundlesJson` | older timing bundles, kept by three cards whose dice effects have no rule form (LUCK, UNLUCK, EXPLODING DICE) | |

A card's action type (attack, heal, buff, debuff) is not written: a card with damage is an attack; one with a heal and no
trigger-gated heal is a heal; a self-target card with only defensive statuses is a buff; a no-damage card with offensive
statuses is a debuff. Nearly every card is an attack.

The base Actions set has 221 cards: 171 carry `rules`; 101 class cards, 61 hybrid, 25 neutral rollable cards, 18 material
convert cards, 13 starter / unique cards, 3 enemy-only.

### Tags

| Layer | Tags | Effect |
|---|---|---|
| Pool gates | `class`, `action`, `item`, `weapon`, `unique`, `starter`, `enemy`, `environment`, `reserve_pool` | `enemy` / `environment` cards never go on hero gear; `reserve_pool` stays out of weighted random picks |
| Class and hybrid | `barbarian`, `warrior`, `rogue`, `wizard`; weapon tags `mace`, `sword`, `dagger`, `wand`; hybrids `hybrid, <name>, <classA>, <classB>` | gear pools, `CLASS` conditions, `PER TAGS <class>` |
| Starters | `startingweapon`, `weapon_basic`, `required` | the starting weapon's cards; never rolled on gear |
| First card | `firstcard` | the class starter (CRUSH, STRIKE, STAB, BOLT): the hero's first found item that carries a card is forced to carry its class's `firstcard` card |
| Roles | `setup`, `payoff`, `engine`, `core`, archetype names (`wrath`, `weave`, ...), `opener`, `finisher` | rule conditions (TAG, PREV, NEXT, IFTAG, PERTAG) |
| Mechanic tags | `swift` +10% speed, `bludgeon` +15% damage, `focus` +10% AMP, `insight` +2 accuracy | queued on the next roll after a hit, unless the card's own rules GRANT that stat |
| Roll tags | `confidence` crit-miss threshold −2, `footwork` hit −2, `target` combo −2, `aim` crit −2 | this roll only |

A worn TAGAS line makes a swing count as having a tag for conditions, PER TAGS and strip adjacency.

### How a card reaches the hero

```mermaid
flowchart TD
    CAT["Actions<br/>active set"] --> START["Starting weapon<br/>startingweapon tag"]
    CAT --> FIRST["First card-carrying drop<br/>firstcard tag"]
    CAT --> GEAR["Rolled gear<br/>gear action pool"]
    CAT --> NODE["Skill node<br/>unlockActionName"]
    CAT --> CLS["Class unlocks<br/>ClassActions"]
    CAT --> SET["Worn material set<br/>convertAction"]
    START --> POOL["Hero's action pool<br/>and combo strip"]
    FIRST --> POOL
    GEAR --> POOL
    NODE --> POOL
    CLS --> POOL
    SET --> POOL
```

**Gear action pool.** When an item rolls a card line, candidates are the active set's cards that may go on hero gear and
are not starters, `unique` rows or material set converts. A weapon draws from its own class's cards (class or weapon tag)
70% of the time (`weaponActionClassShare`), else from the rest; other slots draw from the whole pool. Each pick is
weighted by rarity × the item's influence tilt:

| Rarity | Weight |
|---|---|
| unmarked, Common | 32 |
| Uncommon | 16 |
| Rare | 8 |
| Epic | 4 |
| Legendary | 2 |
| Transcendent | 1 |
| unrecognized | 32 (as Common) |

The card's tags then feed the item's influence for later lines ([../06-items/item-generation.md](../06-items/item-generation.md)).

**Class unlocks.** ClassActions rows (`tier`, `classKey`, `actionName`, optional `minClassPoints`) add class cards as the
hero puts points into a class path.

**Material converts.** Each material's convert card (`convertAction` on MaterialBuilds) comes with the worn set, never
from loot.

**Names that moved.** Retired card names load as their replacement: MAGIC MISSLE → MAGIC MISSILE, ANGRY ENRAGE → ENRAGE,
BERZERKER → BERSERKER, TURN BONUS → STEADY HAND, DUNGEON BONUS → KEEN EYE, TWISTING STRIKE → HONE, WHIRLWIND → WHETSTONE,
VULNERABILITY → EXPOSE, the retired verb cards (LIQUIDATE, RECKONING, INDEX, MARK, TRANSMUTE, INVEST, PALM → CASH IN;
BARRIER → BULWARK; DISTILL → DETONATE), plus the active card set's alias table. Aliases follow chains (up to 8 hops)
to a loaded card: under the ground-up set BARRIER → BULWARK → CASH IN. An alias whose chain reaches no loaded card is
dropped.

## System flow

| State | Lifetime |
|---|---|
| The card catalog (active set, aliases) | loaded once per run; reloaded on a data pull |
| Cards on a hero (pool, strip) | saved with the hero (by name) |
| Cards granted by gear | live while the item is worn |

Reads: the Actions data of the active set, aliases, ClassActions, MaterialBuilds converts, skill nodes. Writes: the
catalog other systems look cards up in. Card rules are parsed when first read and cached per card.

```mermaid
flowchart LR
    ACT["Actions data<br/>active set"] --> CAT["Card catalog"]
    ALIAS["Alias tables"] --> CAT
    CAT -->|"rollable cards"| LOOT["Item generation"]
    CAT -->|"cards by name"| HERO["Hero pool and strip"]
    CAT -->|"card rules"| RULES["Rule engine"]
    CAT -->|"body, tags"| SWING["Swing pipeline"]
    CAT -->|"text, rules"| TIP["Tooltips"]
    CAT -->|"kit cards"| ENEMY["Enemy kits"]
```

## Data and knobs

| Knob | Value | Effect |
|---|---|---|
| `lootSystem.itemGeneration.weaponActionClassShare` | 0.7 | weapon card from own class |
| `combatBalance.actionMechanics.swiftSpeedPercent` | 10 | `swift` tag bonus |
| `combatBalance.actionMechanics.bludgeonDamagePercent` | 15 | `bludgeon` tag bonus |
| active tier limit (local setting) | none | hide cards above a tier |

Data sets: Actions (fields above), ClassActions, MaterialBuilds (`convertAction`), SkillTrees (`unlockActionName`),
EnemyActions (enemy kits).

## Connections

- Where a card swings: [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
  [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).
- Its rules: [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md); its verbs and grants: [verbs-and-cadence.md](verbs-and-cadence.md).
- Gear that grants cards: [../06-items/item-generation.md](../06-items/item-generation.md),
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md); skill nodes: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md);
  class points: [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md).
- Enemy kits: [../07-world/enemies.md](../07-world/enemies.md); the data pull: [../09-data-and-config/content-pipeline.md](../09-data-and-config/content-pipeline.md).
