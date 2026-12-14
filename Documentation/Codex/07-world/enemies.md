[Codex](../README.md) › [World](README.md) › Enemies

# Enemies

An enemy is a fighter with a flavor name, an archetype, a tempo, two flavor actions that each run one of 15 mechanic
templates, and a stack of affixes. Enemies give each dungeon a recognisable threat (bleeding pack predators in the Den,
armored guards in the Water Temple) while every enemy at a level costs the hero about the same HP: identity mode moves
threat between speed, hit size and HP instead of adding it.

**Zoom out:** [World](README.md) · **Related:** [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md),
[dungeons-regions-rooms.md](dungeons-regions-rooms.md), [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
[../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **Kits change how a fight is lost, not how often.** Every flavor action ("Toxic Dart") runs one of 15 templates, and
  each template has a player answer (Crush: armor, **Guard**, Fortify). After kit changes the per-enemy calibration is
  re-solved so per-level HP cost stays flat (2026-10-12).
- **One home, one identity.** A regional enemy belongs to one region and one dungeon theme; its two action slots run
  two of its dungeon's three signature templates, chosen by archetype, and its weapon is made of the dungeon's
  material (cosmetic: enemies drop no material).
- **Shape, not strength.** Identity mode starts every enemy from the same reference HP and damage. Tempo and archetype
  stretch or shrink swing time while hit damage scales the other way (hit damage = attack time ÷ HP shape), so damage
  per second stays put: a `heavy` enemy swings about 3 times in a typical fight for big hits, a `swarm` enemy about 20
  times for small ones.
- **Archetype picks the slot templates.** Brute, Knight and Warlord take the heavy or defensive template (CRUSH, SHELL,
  SUNDER); Assassin, Acrobat and Berserker the fast one (REND, FRENZY, PIERCE, VENOM); Sage, Trickster and Duelist the
  control one (HEX, DISRUPT, ENSNARE, CURSE, MEND, DRAIN).
- **The boss is the dungeon's culmination.** The final room merges into one boss that runs every room enemy's actions
  and becomes the dungeon's Demon ([enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md#how-it-works)).
- Decisions: 2026-11-12 signature kits per dungeon and the Demon; 2026-11-12 poison pass (Venom 0.5% → 0.25% of max HP
  per tick; Tomb Creeper and Living Wall Crawler moved off Venom; Tomb Creeper tempo fast → normal); 2026-11-30 softer
  final boss (`bossDamageMultiplier` 0.8, `bossHealthMultiplier` 0.75).

## How it works

```mermaid
flowchart LR
    ROW["Enemies row<br/>+ level"] --> STATS["HP, attributes,<br/>identity shape"]
    STATS --> TAGS["tags, pack bodies,<br/>rarity reward"]
    TAGS --> WPN["common weapon"]
    WPN --> ACT["action slots:<br/>kit template / card / alias / plain attack"]
    ACT --> HOME["home affixes"]
    HOME --> PFX["prefix roll"]
    PFX -->|"final room"| BOSS["merge into boss,<br/>Demonic, Demon build"]
```

**Level.** Room level ± `enemySystem.levelVariance` (1), clamped to the dungeon's level range. A dungeon has one rolled
level, so every enemy in it is at the dungeon level.

**HP** (identity mode on, `enemySystem.identity.enabled` true):

```
base   = baselineStats.health (125)
growth = 125 × referenceHealthGrowthPercent (4.29%) per level, through progressionScales
         (healthGrowthScale 2.8, attributeGrowthScale 1.25, progressionShape 0.5, pivot level 10)
HP     = levelScaled × identity HP shape × enemyHealthMultiplier (GeneralSettings, 1)
         × healthCurve(level)   (L1 floored at levelOneHealthMultiplierFloor 0.2)
then at spawn: × (1 + affix HP) × dungeonScale[home dungeon].health
```

Every multiplier step is integer (2026-12-08): the health curve is a per-level table in basis points, and each
multiplier (identity HP shape, the settings multiplier, affix HP, the dungeon scale, the boss share) is its own
multiply rounded down, at least 1. A rescale that keeps current HP in proportion uses floor(current × new max ÷ old max).

**Attributes.** Row `baseAttributes` plus `growthPerLevel`, with growth normalised so STR + AGI + TEC + INT growth sums
to `attributeGrowthBudgetPerLevel` (6) per level (missing columns share the remainder), × `attributeGrowthScale`
(1.25). STR, TEC and INT are then × `attributeScale` (0.8). The highest becomes the primary attribute. In identity mode
attribute damage is replaced by a reference enemy's: `floor(2 × refAttr × combat.attributeDamageScale)`, where
`refAttr = referenceBaseAttribute (3) + (level − 1) × 6 / 4 × 1.25`.

**Identity shape** (per enemy and level):

| Part | Formula |
|---|---|
| Intensity | `intensityAtLevel1` (0.5) at L1 rising linearly to 1 at `fullIntensityLevel` (50) |
| Attack time | `clamp((AGI growth + 0.5) / (STR growth + 0.5) / 2.15, 0.25, 4) ^ (−0.3 × intensity)` × archetype attack time ^ intensity × tempo |
| Tempo (full strength from L1) | `swarm` 0.55, `fast` 0.75, `normal` 1, `slow` 1.6, `heavy` 3.5 |
| HP shape | `(archetype HP × healthPercent/100 × healthGrowthPercent / 4.29) ^ intensity`, at least 0.1 before the power |
| Hit damage | attack time ÷ HP shape |
| Calibration | retired 2026-12-14: `identity.calibration` still loads but combat no longer reads it |

**Damage per swing** (2026-12-14, Documentation/ENEMY_DAMAGE_REWORK_2026-12-14.md). Base =
`enemySystem.baseDamageCurve(level)` × hit damage, in basis points (default anchors L1 3.1, L5 7.3, L10 12.6, L20 23.6,
L30 41.2, L40 77.2, L50 141.2, L100 1487, log-interpolated). Then the same buckets as a hero: the action's damage %,
STR (every enemy's primary is STR: 1 + 2 × STR × `combat.strengthDamagePerPoint`), Increased (adds damage affixes
and the encounter multiplier, e.g. the boss's 0.8), crit, and last `dungeonScale[home].damage` as its own Dungeon
bucket. The old `damageCurve` bands are no longer read. Hero mitigation is
[../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).

**Action slots**, in order per slot: the slot's signature template under the flavor name (when `enemySystem.actionKits`
is on and the row has a `kit` entry for that slot); else a real card from the Actions data set; else the flavor name's
alias template in EnemyActions; else a plain single-target attack named after the flavor. Environment-tagged cards are
skipped.

**Templates** (EnemyActions `templates`, 15 rows in the Actions row format, enemy-only, never hero loot):

| Template | Damage | Length | Effect | Player answer |
|---|---|---|---|---|
| VENOM | 85% | 1.0 | on connect: poison 0.25% of max HP per tick | kill fast or out-heal |
| SCORCH | 85% | 1.0 | on connect: burn | kill fast; **Guard** / Fortify |
| REND | 85% | 1.0 | on connect: bleed (ticks when you act) | fewer, bigger actions |
| CRUSH | 170% | 1.6 | none | armor, **Guard**, Fortify |
| SUNDER | 90% | 1.0 | expose 1 | Fortify, kill before it stacks |
| HEX | 80% | 1.0 | weaken 1 | cheap openers, multi-slot strips |
| ENSNARE | 85% | 1.0 | slow 1 | speed, AGI |
| DISRUPT | 90% | 1.0 | combo resets to 1 | short strips |
| SHELL | 70% | 1.0 | harden 1 on itself | pierce, expose |
| DRAIN | 90% | 1.0 | lifesteal 50% | burst, weaken |
| FRENZY | 40% | 1.0 | 3 hits per swing | armor (applies per hit) |
| MEND | 60% | 1.0 | lifesteal 100% | steady pressure |
| CURSE | 80% | 1.0 | expose 1 | kill it first; Fortify |
| CONCUSS | 105% | 1.0 | on crit: stun | crit-threshold debuffs |
| PIERCE | 95% | 1.0 | pierce (ignores your armor) | HP, healing, Fortify |

`aliases` (232) map flavor names to templates; a name with no alias match becomes a plain attack (every enemy action name resolves today).

**Packs.** Rats (7), Giant Ants (5) and Bats (3) are packs. Bodies = `floor(authored × packSizeCurve(level))`, at least
2, at most authored (`packSizeCurve` 0.2 at L1, 0.27 L2, 0.36 L3, 0.48 L4, 0.65 L5, rising to 1 from L11). A pack swings
once per living body; damage goes to the front body.

**Statuses.** Enemy tags, plus prefix tags, set status affinities from StatusAffinities (tag × status → multiplier):
0 = immune (never applied), below 1 = resists DoT ticks, above 1 = weak. Examples: `undead` immune to poison and bleed,
burn ×1.5; `elemental` immune to poison and bleed; `plant` burn ×2, poison and bleed ×0.5; `fire` immune to burn;
`water` burn ×0.5. Every enemy gets `living` or `undead` from its `isLiving` field.

**Rewards.** Gold `progression.enemyGoldBase + level × enemyGoldPerLevel`; XP by level; both × the rarity's
`enemySystem.rarityRewardMultipliers` entry (empty: ×1), rounded down (XP at least 1).

**The final room's boss** (`dungeonScaling.bossMergesRoom` true, more than one room): the highest-level enemy absorbs
the others. Their actions join its sequence in room order (names it already has are skipped), HP = room sum ×
`bossHealthMultiplier` (0.75), gold and XP are summed, its swings × `bossDamageMultiplier` (0.8), it becomes one body.
It is moved to the end of the room, takes the `Demonic` prefix and the Demon build.

**Roster** (Enemies, 128 rows): 108 regional (27 per element, 9 per dungeon theme: 6 `uncommon` and 3 `Rare`) and 20
General wanderers (`region` "n/a", `common`). Archetypes: Assassin 26, Trickster 24, Sage 19, Brute 16, Acrobat 15,
Knight 13, Berserker 10, Duelist 3, Warlord 2. Tempo: fast 44, normal 42, heavy 26, slow 12, swarm 4.

## System flow

**Owns.** The enemy's stats, identity profile, action pool and sequence, tags and prefix tags, affix list, pack bodies,
boss flag, Demon phase state and encounter damage multiplier. Lifetime: one room; enemies are generated with the
dungeon and discarded when it ends. Nothing is saved.

**Reads.** Its Enemies row; `enemySystem` and `dungeonScaling` from the active balance patch; the GeneralSettings
`enemyHealthMultiplier`; EnemyActions and the Actions data set; StatusAffinities; the weapon catalog (one common
weapon); home affixes and prefix from the affix system; the room and dungeon level from the dungeon generator.

**Produces.** A fighter for the turn system (swing time from identity and tempo), damage scale for the damage system,
status affinities for the status system, gold and XP for rewards, and an enemy rule book (affix and prefix lines) for
the rule engine.

**Events.** Raises the combat events of its own swings (ONATTACK, ONCONNECT, ONCRITICAL, ONMISS, ...), ONTAKEHIT and
ONEACHHITTAKEN when hit, ONTURN on its turn, ONENEMYACT to the hero's book when it is about to act, ONFIGHTSTART and
ONDEATH. Hears the same set through its own rule book ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)).

**Order.** Stats → tags, pack, rarity reward → weapon → action slots → home affixes (HP and lifesteal applied) → prefix
(effects applied) → room list → (final room) boss merge → boss prefix → Demon build.

**Draws.** Spawn draws (level variance, wander chance, template pick, prefix chance and pick, weapon) come from the
run's random stream ([randomness](../11-onchain/randomness.md)). A chance is one integer draw in basis points; a
weighted pick turns weights into basis points and walks the list in data order (2026-12-08).

```mermaid
flowchart LR
    DATA[("Enemies, EnemyActions,<br/>StatusAffinities")] --> EN["Enemy system"]
    PATCH[("enemySystem,<br/>dungeonScaling")] --> EN
    DGEN["Dungeon generator"] -->|"level, room list"| EN
    AFX["Affix system"] -->|"affixes, prefix, Demon"| EN
    EN -->|"swing time"| TURN["Turn system"]
    EN -->|"damage scale"| DMG["Damage system"]
    EN -->|"affinities"| ST["Status system"]
    EN -->|"rule lines"| RULES["Rule engine"]
    EN -->|"gold, XP"| REW["Rewards"]
```

## Data and knobs

| Data / knob | Value (bal-v99b) | Effect |
|---|---|---|
| Enemies | 128 rows | `name`, `region`, `biome`, `location`, `rarity`, `archetype`, `baseAttributes`, `growthPerLevel`, `healthPercent`, `healthGrowthPercent`, `tempo`, `actions`, `kit`, `isLiving`, `resolvedPackSize`, `tags`, `description` |
| EnemyActions | 15 `templates`, 232 `aliases` | enemy mechanics |
| StatusAffinities | `tag`, `status`, `multiplier` rows | immunities, DoT multipliers |
| `enemySystem.identity` | enabled; intensity 0.5 → 1 by L50; `speedExponent` 0.3; `referenceAgilityStrengthRatio` 2.15; `referenceHealthGrowthPercent` 4.29; `referenceBaseAttribute` 3 | identity mode and `calibration` anchors |
| `enemySystem.baselineStats` | health 125, attributes 5, armor 0, weaponDamage 2 | reference stats |
| `enemySystem.progressionScales` | baseHealthScale 1, healthGrowthScale 2.8, attributeGrowthScale 1.25, combatTempoScale 1, progressionShape 0.5, pivot 10 | level growth |
| `enemySystem.healthCurve` | per level to L20: L1 0.26, L2 0.45, L3 0.61, L4 0.95, L5 1.23, L6 1.64, L7 1.46, L8 1.59, L9 1.59, L10 1.68, L11 1.65, L12 1.87, L13 1.92, L14 1.94, L15 2.17, L16 2.18, L17 2.15, L18 2.25, L19 2.41, L20 2.56; then 5-level bands L21-25 15.3 ... L96-100 1388 | HP by band |
| `enemySystem.damageCurve` | L1 0.94, L2 1.33, L3 1.99, L4 1.85, L5 1.44, L6 1.68, L7 1.70, L8 1.87, L9 1.77, L10 1.87, L11 3.13, L12 3.58, L13 3.80, L14 4.43, L15 4.98, L16-17 6.26, L18-20 6.57; then 5-level bands L21-25 21.9 ... L96-100 2947 | damage by band |
| `enemySystem.levelOneHealthMultiplierFloor` | 0.2 | L1 HP floor |
| `enemySystem.attributeScale` / `armorScale` | 0.8 / 1 | final attribute and armor scale |
| `enemySystem.attributeGrowthBudgetPerLevel` | 6 | attribute growth per level |
| `enemySystem.archetypeCombat` | damage: Knight 1.16, Assassin 1.03, Berserker 0.72, Acrobat 0.73, Brute 1.13, Warlord 1.57, Sage 1.63, Duelist 0.89, Trickster 0.96 | per-archetype damage |
| `enemySystem.packSizeCurve` | 0.2 at L1 → 1 from L11 | pack bodies |
| `enemySystem.dungeonScale` (damage / health) | Den 0.74/0.86, Labyrinth 1.48/1.19, Dense Brush 0.59/0.96, Mirror Pond 0.94/1, Spring 0.95/1, Water Temple 1.25/1, Ashen Land 0.67/0.85, Fire Temple 1.41/1.10, Lava Cave 1.00/0.95, Desert 1.74/1.04, Pyramids 0.30/1.11, Mountains 1.61/1.02 | per home dungeon (health set so room fights reach the fight-length targets in every dungeon, damage so each meets its band's clear target) |
| `enemySystem.actionKits` | true | flavor names run templates |
| `enemySystem.levelVariance` | 1 | enemy level spread (clamped to the dungeon level) |
| `enemySystem.rarityRewardMultipliers` | empty | gold / XP by rarity |
| `dungeonScaling.bossMergesRoom` / `bossDamageMultiplier` / `bossHealthMultiplier` | true / 0.8 / 0.75 | final-room boss |
| GeneralSettings `enemyHealthMultiplier` | 1 | difficulty slider; sims inherit it |

## Connections

- Reads: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
  [../04-cards/card-data-model.md](../04-cards/card-data-model.md) (template rows),
  [../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md) (`enemySystem`),
  [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md), [dungeons-regions-rooms.md](dungeons-regions-rooms.md).
- Read by: [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md),
  [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md),
  [../10-tools/balance-pipeline.md](../10-tools/balance-pipeline.md).
