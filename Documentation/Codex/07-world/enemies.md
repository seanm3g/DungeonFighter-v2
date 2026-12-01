[Codex](../README.md) › [World](README.md) › Enemies

# Enemies

An enemy is a `Character` with a flavor name, an archetype, a tempo, two flavor actions that run one of 15 mechanic
templates, and a stack of affixes. It exists to give each dungeon a recognisable threat (bleeding pack predators in the
Den, armored guards in the Water Temple) while every enemy at a level still costs the hero about the same HP: identity
mode redistributes threat between speed, hit size and HP instead of adding it.

**Zoom out:** [World](README.md) · **Zoom in:** [ENEMY_MECHANICS.md](../../ENEMY_MECHANICS.md),
[ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md) · **Related:**
[enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md), [dungeons-regions-rooms.md](dungeons-regions-rooms.md),
[../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
[../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)

## Design intent

- **Kits change how a fight is lost, not how often.** Every flavor action ("Toxic Dart") runs one of 15 templates
  (Venom, Scorch, Rend, Crush, ...), and each template names the hero's answer (Crush: armor, Harden, Fortify). The
  identity calibration is re-solved after kit changes so per-level HP cost stays flat (2026-10-12).
- **One home, one identity.** A regional enemy belongs to one region and one dungeon (`region`, `biome` in
  Enemies.json); its two actions come from its dungeon's three signature templates (`kit`), and its weapon is made of
  the dungeon's material (no loot effect).
- **Shape, not strength.** Identity mode starts every enemy from the same reference HP curve; tempo and archetype
  stretch swing time while hit damage scales the other way (`HitDamage = AttackTime ÷ Health`), so a `heavy` enemy
  swings ~3 times a fight for big hits and a `swarm` ~20 times for small ones.
- **The boss is the dungeon's culmination.** The final room merges into one boss that runs every room enemy's actions
  and becomes the dungeon's Demon ([enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md#how-it-works)).
- Decisions: 2026-11-12 signature kits per dungeon and the Demon; 2026-11-12 poison pass (Venom 0.5% → 0.25% max HP
  per tick); 2026-11-30 softer final boss (`bossDamageMultiplier` 0.8, `bossHealthMultiplier` 0.75).

## How it works

```mermaid
flowchart LR
    ROW["Enemies.json row"] --> STATS["EnemyStatCalculator<br/>HP, attributes, identity"]
    STATS --> NEW["new Enemy<br/>tags, pack bodies, rarity reward"]
    NEW --> WPN["common weapon"]
    WPN --> ACT["actions: kit template<br/>else Actions.json<br/>else alias template"]
    ACT --> HOME["home affixes<br/>(EnemyAffixRuntime)"]
    HOME --> PFX["prefix roll"]
    PFX --> ROOM["room's enemy list"]
    ROOM -->|"last room"| BOSS["merge into boss<br/>Demonic + Demon build"]
```

1. **Level.** `room level ± enemySystem.levelVariance` (1), clamped to the dungeon's min/max. Dungeons are created with
   min = max (one rolled level), so every enemy in a dungeon is at the dungeon level.
2. **HP.** Identity mode (`enemySystem.identity.enabled`, true): base `baselineStats.health` (125) grown by
   `identity.referenceHealthGrowthPercent` (4.29% of base per level) through `EnemyProgressionCurveEvaluator` with
   `progressionScales` (`healthGrowthScale` 2.8, pivot L10), times the identity health shape, times the
   GeneralSettings `enemyHealthMultiplier` slider, times `enemySystem.healthCurve` at the level (bands; L1 is floored at
   `levelOneHealthMultiplierFloor` 0.2). Affix HP and `enemySystem.dungeonScale[home].health` apply at spawn.
3. **Attributes.** `baseAttributes` + `growthPerLevel` normalised to `attributeGrowthBudgetPerLevel` (6 per level
   summed), × `progressionScales.attributeGrowthScale` (1.25); STR / TEC / INT × `attributeScale` (0.8). In identity mode
   attribute damage is replaced by a reference enemy's (`ReferenceAttributeDamage`).
4. **Identity shape** (`EnemyIdentity.Resolve`): swing time from the AGI:STR growth ratio (`speedExponent` 0.3),
   the archetype's attack time, and the tempo label at full strength from L1 (`swarm` 0.55, `fast` 0.75, `normal` 1,
   `slow` 1.6, `heavy` 3.5). Shape intensity ramps from `intensityAtLevel1` 0.5 to 1 at `fullIntensityLevel` 50.
   A per-enemy `identity.calibration` anchor list multiplies its damage by level.
5. **Damage per swing** (`DamageCalculator.GetEnemyDamageScaling`): `damageCurve` at the enemy level × identity hit
   damage × calibration × `EncounterDamageMultiplier` (boss) × affix damage × `dungeonScale[home].damage`. The base is
   reference attribute damage + the enemy's weapon. Mitigation is the hero's side
   ([../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md)).
6. **Actions** (`EnemyActionManager.AddActionsToEnemy`), per action slot: the slot's `kit` template under the flavor
   name (when `enemySystem.actionKits` is on and the `kits` feature is on); else a real Actions.json card; else the
   flavor name's alias in EnemyActions.json; else a plain attack. Environment-tagged actions are skipped.
7. **Packs.** Rats (7), Giant Ants (5) and Bats (3) are packs: `PackCombat.BodiesAtLevel` scales the authored size by
   `enemySystem.packSizeCurve` (0.2 at L1 to 1.0 from L11), never below 2; a pack swings once per living body.
8. **Rewards.** Gold `progression.enemyGoldBase + level × enemyGoldPerLevel`, XP by level, both × the rarity's
   `enemySystem.rarityRewardMultipliers` (empty in the active patch). A merged boss sums the room's gold and XP.
9. **Final room.** With `dungeonScaling.bossMergesRoom` (true) the highest-level enemy absorbs the others: their actions
   join its sequence, HP = room sum × `bossHealthMultiplier` (0.75), swings × `bossDamageMultiplier` (0.8). The boss is
   moved last, takes the boss prefix and is built into the Demon.

**Roster** (Enemies.json, 128 rows): 108 regional enemies, 27 per region (9 per dungeon: 6 `uncommon`, 3 `Rare`), plus
20 General wanderers (`region` "n/a", `common`). Archetypes: Assassin 26, Trickster 24, Sage 19, Brute 16, Acrobat 15,
Knight 13, Berserker 10, Duelist 3, Warlord 2. Tempo: fast 44, normal 42, heavy 26, slow 12, swarm 4.

**Templates** (EnemyActions.json `templates`, 15): VENOM, SCORCH, REND, CRUSH, SUNDER, HEX, ENSNARE, DISRUPT, SHELL,
DRAIN, FRENZY, MEND, CURSE, CONCUSS, PIERCE. Each is a row in the Actions.json format; DoTs and stuns are
`triggerBundlesJson` with `ONCONNECT`. 232 aliases map flavor names to templates. Per-template numbers are in
[ENEMY_MECHANICS.md](../../ENEMY_MECHANICS.md).

**Statuses.** Enemy tags (plus prefix tags) drive `StatusAffinity` (StatusAffinities.json): `undead` is immune to
poison and bleed and takes Burn ×1.5, `plant` takes Burn ×2, `fire` is immune to Burn, and so on. An immune status is
never applied.

## Architecture

| File / class | Role |
|---|---|
| `Code/Entity/Enemy.cs` | `Enemy : Character`: archetype, identity profile, rarity, tags / prefix tags, affixes, pack bodies, `AbsorbAsBoss`, `MarkAsFinalBoss`, Demon phase fields |
| `Code/Data/EnemyLoader.cs` | Loads Enemies.json; `CreateEnemy(name, level)` = factory + weapon + actions |
| `Code/Data/Enemy/EnemyFactory.cs` (`EnemyDataFactory`) | Stats → `Enemy`; runtime tags (`living` / `undead`), pack size, rarity reward |
| `Code/Config/Enemy/EnemyStatCalculator.cs` | HP, attributes, armor, primary attribute from the row and `enemySystem` |
| `Code/Config/Enemy/EnemyIdentity.cs`, `EnemyTempo.cs` | Identity profile (attack time, HP shape, hit damage, calibration); tempo multipliers |
| `Code/Game/Tuning/EnemyProgressionCurveEvaluator.cs` | Level-scaled HP and the final HP multipliers (slider, `healthCurve`) |
| `Code/Data/Enemy/EnemyActionManager.cs`, `EnemyActionCatalog.cs` | Action slots; template + alias catalog (EnemyActions.json) |
| `Code/Data/Enemy/EnemyWeaponGenerator.cs` | A common-tier weapon per enemy |
| `Code/Data/Enemy/EnemySpawnFilter.cs` | Placement filter and tier roll for rooms with no enemy list (legacy path) |
| `Code/Data/Enemy/EnemyRarityRewardHelper.cs` | Rarity reward and loot magic-find multipliers |
| `Code/World/EnemyGenerationManager.cs` | Per-room spawn: count, home vs wander pick, affixes, prefix |
| `Code/Entity/ArchetypeManager.cs` | Archetype profiles; `enemySystem.archetypeCombat` overrides |
| `Code/Combat/PackCombat.cs` | Pack bodies and hit counts |
| `Code/Combat/StatusAffinity.cs` | Tag × status immunities and DoT multipliers |
| `Code/Config/EnemyConfig.cs` | `EnemySystemConfig` (every `enemySystem` knob) |

**Extension points**

- New enemy: add an Enemies.json row (via the ENEMIES sheet) with `region` / `biome` matching a dungeon identity, a
  `kit` of that dungeon's signature templates, and list it in a Rooms.json room's `enemies` with a `weight`.
- New mechanic: add a template row to EnemyActions.json `templates` and point aliases or `kit` entries at it; then
  re-run `Scripts/enemy-calibrate.py`.
- Enemy rule lines (counters, passives) go on affixes or prefixes as `rules`, not on the enemy row
  ([enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md#architecture)).

## Data and knobs

| Data / key | Default (active patch bal-v91) | Effect |
|---|---|---|
| Enemies.json | 128 rows | name, archetype, tempo, attributes, growth, `healthPercent`, `actions`, `kit`, tags, `resolvedPackSize` |
| EnemyActions.json | 15 templates, 232 aliases | enemy-only mechanics |
| `enemySystem.identity.*` | enabled, 0.5 → 1 by L50 | identity mode and per-enemy calibration anchors |
| `enemySystem.baselineStats.health` | 125 | reference HP |
| `enemySystem.healthCurve` / `damageCurve` | per-band multipliers | the solved HP and damage curves (bands follow regions) |
| `enemySystem.progressionScales` | healthGrowthScale 2.8, attributeGrowthScale 1.25, pivot 10 | level growth |
| `enemySystem.attributeScale` / `armorScale` | 0.8 / 1 | final attribute and armor scale |
| `enemySystem.archetypeCombat` | e.g. Sage 1.63, Berserker 0.72 damage | per-archetype damage overrides |
| `enemySystem.packSizeCurve` | 0.2 at L1 → 1 at L11 | pack bodies by level |
| `enemySystem.dungeonScale` | e.g. Pyramids 0.5 / 0.5, Desert 1.59 / 1.43 | damage / HP by home dungeon (`Scripts/dungeon-calibrate.py`) |
| `enemySystem.actionKits` | true | flavor names run templates |
| `enemySystem.levelVariance` | 1 | enemy level spread (clamped away in banded dungeons) |
| `dungeonScaling.bossMergesRoom` / `bossDamageMultiplier` / `bossHealthMultiplier` | true / 0.8 / 0.75 | final-room boss |
| GeneralSettings `enemyHealthMultiplier` | 1 | difficulty slider; every sim inherits it |

## Connections

- Reads: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md) (enemy damage and hero mitigation),
  [../04-cards/card-data-model.md](../04-cards/card-data-model.md) (templates use the Actions.json row format),
  [../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md) (`enemySystem`).
- Spawned by: [dungeons-regions-rooms.md](dungeons-regions-rooms.md) (room enemy lists),
  [enemy-affixes-and-prefixes.md](enemy-affixes-and-prefixes.md) (home affixes, prefixes, Demon).
- Read by: [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md) (tempo, swing time),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md) (enemy rule books),
  [../10-tools/balance-pipeline.md](../10-tools/balance-pipeline.md) (curve and calibration solves),
  [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md) (fights and rewards).

## Loose ends

- `EnemyStatCalculator.CalculateStats` computes a `runtimeHealthMult` it never uses; the slider is applied inside
  `ApplyFinalHealthMultipliers`.
- `enemySystem.archetypes` (non-identity stat multipliers) lists Berserker, Guardian, Assassin, Brute, Mage, Acrobat;
  Knight, Sage, Trickster, Warlord and Duelist (60 rows) are missing and fall back to Berserker. With identity mode on
  only the attribute baselines read it.
- `enemySystem.levelVariance` has no effect in normal play: dungeons are built with min level = max level, so the
  clamp pins every enemy to the dungeon level.
- `enemySystem.spawnTierWeights` and the per-settlement tier weights only apply on the legacy path (a room without an
  `enemies` list); all 36 regional rooms have one.
- `EnemyGenerationManager.WandererFitsRegion` (element-tagged wanderers stay in their element's regions) is only
  called by a test; the 10% wander pick does not use it, so a Fire Elemental can wander into the Den.
- The legacy theme map in `EnemyGenerationManager.GetThemeAppropriateEnemies` (Crypt, Steampunk, Astral, ...) names
  enemies that are not in Enemies.json; it is a last fallback only.
- [ENEMY_MECHANICS.md](../../ENEMY_MECHANICS.md) still describes WRSOLVE (removed 2026-11-04) and `overnight-v2`.
