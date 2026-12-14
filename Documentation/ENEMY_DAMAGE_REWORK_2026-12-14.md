# Enemy damage rework: remove SIDE (2026-12-14)

Status: **implemented 2026-12-14** (code + Codex). The balance scripts aren't updated yet: see "Not done yet" at the end.
Measured on `plan-v1` (base `bal-v99b`), card set `test-barbarian-v1`, all 128 enemies.

## What shipped (2026-12-14)

- `DamageCalculator.CalculateRawDamage`: SIDE is gone.
  - Heroes get **REPEAT** (retrigger ×0.5).
  - Enemies start from `GetEnemyBaseDamageBp` = `enemySystem.baseDamageCurve` × identity HitDamage, held in basis points.
  - Enemies use **STAT** (`GetStrengthDamageMultiplier` no longer returns 1 for enemies; their primary is STR).
  - Damage affixes and the encounter multiplier go into **INCREASED**.
  - **DUNGEON** (`dungeonScale[theme].damage`) is the last bucket.
- `EnemySystemConfig.BaseDamageCurve`, with code-default anchors. Its value at each level is the average enemy's base divided by the roster's average HitDamage (about 1.6), so the average enemy's hit size matches the plan:

  | L | 1 | 5 | 10 | 20 | 30 | 40 | 50 | 100 |
  |---|---|---|---|---|---|---|---|---|
  | anchor | 3.1 | 7.3 | 12.6 | 23.6 | 41.2 | 77.2 | 141.2 | 1487 |

  Patches can override it.
- **Retired, still loaded so old patches load but not read:** `enemySystem.damageCurve`, `identity.calibration`, `combat.enemyAttackTimeMultiplier`. Removed: `EnemyIdentityProfile.ReferenceAttributeDamage` / `ReferenceAgility`.
- **Speed:** enemy AGI factor = the hero's starting AGI (10, so ×1.0), flat with level. Identity, archetype and tempo shape and Windswept stay on top.
- **Also updated:**
  - Hero DoT scaling (`baseDamageCurve(L) ÷ baseDamageCurve(1)`)
  - `ONCHAINTABLES` (`enemyBaseDamageBp`)
  - Enemy card previews and tooltip
  - Codex: integer-math, damage-and-defense, enemies, turn-and-swing, statuses-and-stores

### Measured after (all 128 enemies, no dungeon scale, card 100%)

| L | hit avg (min–max) | target hit (2× today's per second) | swing avg (min–max) |
|---|---|---|---|
| 1 | 5.1 (1.7–15) | 5.1 | 12.7s (3.8–42) |
| 10 | 30.7 (8.4–98) | 30.6 | 13.2s |
| 30 | 178.7 (37–671) | 178.8 | 13.5s |
| 50 | 910.5 (147–3584) | 910.8 | 14.3s |
| 60 | 1676 | 2862 | 14.4s (the old L56–60 band spike is smoothed out) |
| 75 | 4050 | 3779 | 14.5s |
| 100 | 16691 (2190–69602) | 16690 | 14.4s (3.7–51) |

The test suite has the same 6 failures before and after the change (heal, lifesteal, prelude AMP, cash payouts, dungeon pool), so none are new.

### Not done yet
- **Balance scripts:** `bo-solve.py` / `balance-loop.py --knob damage` still write `enemySystem.damageCurve.bands`, which combat no longer reads. They need pointing at `baseDamageCurve.anchors`.
- **Dungeon sim:** no clear-rate / fight-length run yet against plan-v1's targets.
- **The swarm / fast tempo enemies** now swing every ~3–4s at L1. That was ~10s before the ×2.5 multiplier came off.

## Goal

The SIDE bucket goes away. Enemy damage is built from three things you can read:

```
enemy raw = BASE(level) × CARD × STAT(STR) × INCREASED × ROLL × DUNGEON
hero  raw = base × CARD × STAT × INCREASED × SLOT AMP × AMP MODS × INT × ROLL × REPEAT
```

- **REPEAT** (hero only): the old SIDE retrigger trim, renamed. It's `combat.retriggerDamageMultiplier` (0.5) on a retrigger and 1.0 otherwise.
- **BASE(level)**: a new enemy base damage per level curve. It replaces the `floor(0.2 × refAttr)` reference damage, the enemy weapon flat and the `enemySystem.damageCurve` bands.
- **STAT**: enemies use the hero formula, `1 + (STR + primary) × strengthDamagePerPoint`. Every enemy's primary is STR, so this is `1 + 2·STR·k`.
- **DUNGEON**: `enemySystem.dungeonScale[theme].damage`, as its own bucket.

## What the numbers are today

`dmg` is the average per-hit raw damage across all 128 enemies, without dungeon scale: `base × damageCurve × identity (HitDamage × Calibration)`.

| L | damageCurve | base avg | identity avg | dmg avg (min–max) | STR avg (min–max) | enemy swing avg (min–max) |
|---|---|---|---|---|---|---|
| 1 | 1.00 | 4.3 | 1.48 | 6.2 (1–19) | 1.8 (0–5) | 32.4s (9.8–107) |
| 5 | 1.92 | 6.1 | 1.49 | 17 (5.5–41) | 6.9 (2–16) | 32.8s |
| 10 | 3.21 | 7.3 | 1.54 | 36 (7.6–128) | 13.6 (4–34) | 31.1s |
| 20 | 4.90 | 11.2 | 1.60 | 88 (17–302) | 26.9 (9–69) | 30.0s |
| 30 | 8.40 | 15.2 | 1.47 | 187 (44–520) | 40.1 (14–104) | 28.7s |
| 50 | 25.86 | 22.2 | 1.46 | 834 (245–2219) | 67.0 (24–174) | 26.7s |
| 75 | 57.54 | 32.3 | 1.60 | 2966 (379–9690) | 100.5 (36–261) | 22.4s |
| 100 | 166.67 | 41.3 | 1.60 | 10964 (1390–35083) | 133.7 (48–349) | 18.9s (4.5–68) |

Today, almost all of the level scaling comes from the damageCurve bands (×1 → ×167). Base grows only ~10× and STR does nothing.

### Do enemy stats scale with level? Yes.

[EnemyStatCalculator.cs](../Code/Config/Enemy/EnemyStatCalculator.cs) works the stats out like this:

1. Each stat is `base + (L−1) × growth × 1.25`, where an enemy's four growth values are normalized to sum to 6 per level.
2. STR, TEC and INT are then multiplied by `attributeScale` (0.8).
3. The primary stat is whichever is highest, so most enemies come out AGI or TEC primary.

What the stats currently do for enemies:
- **STR:** nothing for damage. Identity mode uses the reference damage, and `GetStrengthDamageMultiplier` returns 1.0 for any Enemy ([CharacterFacade.cs:197](../Code/Entity/CharacterFacade.cs:197)). Its only effects are the tooltip, display and rule conditions.
- **AGI:** nothing for speed. Identity mode uses `ReferenceAgility` (the same for every enemy at a level) ([SpeedCalculator.cs:309](../Code/Combat/Calculators/SpeedCalculator.cs:309)). An enemy's own AGI only shapes its speed through the AGI:STR ratio in `EnemyIdentity`.
- **TEC:** crit and combo thresholds (`TechniqueMilestoneThresholdBonuses`).
- **INT:** nothing (`GetIntelligenceAmpMultiplier` returns 1.0 for enemies).

### Speed today

- **Hero at L1, no gear:** Sword 9.0s, Dagger 6.9s, Wand 8.8s, Mace 10.0s.
- **Enemy:** `8s × AGI factor(ref AGI) × identity.AttackTime × affix × combat.enemyAttackTimeMultiplier (2.5)`. That averages 32s at L1 and speeds up to 19s by L100.

## Plan

### 1. Hero: SIDE → REPEAT
- In `DamageCalculator.CalculateRawDamage`, rename `sideBp` to `repeatBp`. It applies to heroes only; there's no change in behaviour.
- Update the trace, the damage-calc popup, and the Codex bucket table (`11-onchain/integer-math.md`, bucket 8).

### 2. Enemy BASE(level) curve
- Add a new config, `enemySystem.baseDamageCurve`. It uses the `EnemyDamageCurveConfig` anchor format (smooth, log-interpolated), not one band per level.
- **Fit it to keep damage per second the same as now (decided 2026-12-14):**
  1. For each enemy, the per-hit target is `today's hit ÷ today's swing × new swing`.
  2. The new swing is today's swing with the reference-AGI factor and the global ×2.5 removed (step 5).
  3. `BASE(L) = average target(L) ÷ average STAT(L)`.

  Measured on all 128 enemies:

  | L | 1 | 5 | 10 | 20 | 30 | 40 | 50 | 60 | 75 | 100 |
  |---|---|---|---|---|---|---|---|---|---|---|
  | swing now → new (avg) | 32.6 → 13.0s | 31.7 → 12.7s | 31.2 → 13.0s | 30.2 → 13.5s | 28.1 → 13.5s | 27.0 → 13.8s | 25.7 → 13.9s | 24.8 → 14.3s | 22.0 → 14.0s | 19.3 → 14.7s |
  | hit now → target (avg) | 6.6 → 2.6 | 18 → 7.3 | 35 → 15 | 88 → 39 | 188 → 90 | 407 → 207 | 837 → 452 | 2490 → 1435 | 2966 → 1885 | 10944 → 8318 |
  | STAT avg | 1.06 | 1.21 | 1.41 | 1.81 | 2.20 | 2.60 | 3.01 | 3.41 | 4.01 | 5.01 |
  | BASE measured | 2.49 | 6.06 | 10.5 | 21.7 | 40.8 | 79.5 | 150 | 420 | 470 | 1660 |
  | BASE fit (per second matches today) | 2.5 | 6 | 10.5 | 22 | 41 | 80 | 150 | (interp) | 500 | 1660 |
  | **BASE anchor (×2, decided 2026-12-14)** | **5** | **12** | **21** | **44** | **82** | **160** | **300** | (interp ~480) | **1000** | **3320** |

  - **Decided 2026-12-14:** L1 starts at 5, not 2.5, and the curve keeps the same growth shape. Every anchor is ×2, so enemy damage per second is about 2× today's at every level.

  - The new swing averages ~13s, not 8s, because the tempo, archetype and identity shape is kept on top of the 8s base.
  - The anchors drop the L60 spike. That spike is solver noise in the old bands: L56–60 is 64, L61–65 is 48, L66–70 is 186.
  - In the fit row, log interpolation between L50 and L100 gives ~240 at L60 and ~500 at L75. In the ×2 row that's ~480 and ~1000.
  - For comparison, keeping damage the same per hit would have needed 6 / 15 / 25 / 48 / 85 / 156 / 278 / 739 / 2184.
- **Store BASE in basis points, not as an int.** At L1 the value is a few points, and `int baseDamage` floors it hard. Today that floor makes L1 base 0 before the weapon flat is added.
- **Drop the enemy weapon flat** from enemy damage (or bake its average into the curve).
- **Delete** `GetEnemyBaseDamage`'s reference path, `EnemyIdentity.ReferenceAttributeDamage`, `enemySystem.damageCurve`, and `identity.calibration`.

### 3. Enemy STAT from STR
- Remove the `_character is Enemy` early-outs in `GetStrengthDamageMultiplier` and the `incHero is not Enemy` gate around STAT in `DamageCalculator`.
- Force `PrimaryAttribute = Strength` for every enemy, in `EnemyStatCalculator.DeterminePrimaryAttribute` and the ranked attribute resolver. That makes STAT = `1 + 2·STR·0.015`.
- **Expected spread:**
  - L1: ×1.05 average (×1.0 to ×1.15).
  - L100: ×5.0 average (×2.4 to ×11.5).
  - STR growth becomes each enemy's damage identity. A high-STR enemy hits about 2× an average one at the same level.
- **Note:** the growth budget stays normalized at 6 per level. An AGI-heavy enemy will have low STR and hit softly unless its growth sheet changes.

### 4. DUNGEON bucket
- Split `EnemyAffixRuntime.DamageMultiplier` into its two parts:
  - The dungeon scale becomes its own DUNGEON bucket.
  - The affix +X% (Zealot, Giant) moves to INCREASED, where every other "+X% damage" already lives.
- `EncounterDamageMultiplier` (merged packs) also moves to INCREASED, or stays as a pack-only multiplier.
- `identity.HitDamage` (the speed ↔ HP threat trade) depends on step 5.

### 5. Enemy base speed = hero L1
- Enemy base swing = `combat.baseAttackTime (8s) × AGI factor at hero L1 AGI`. That's an unarmed L1 hero, about 8s; armed L1 heroes run 6.9–10s.
- Set `combat.enemyAttackTimeMultiplier` 2.5 → 1.0, and stop the reference-AGI speed-up with level.
- Keep `tempo`, archetype and Windswept as multipliers on top, so slow and fast enemies still feel different. Retune them if the spread is too wide (today it's 9.8–107s at L1).

### 6. Things that read the old curve
- `StatusEffectProcessor` (`enemyDotFollowsDamageCurve`): point it at BASE(L) ÷ BASE(1).
- `OnChainTables` (`enemyDamageCurveBp`): export BASE instead.
- Enemy damage previews in `CombatActionStripBuilder` (lines 128 and 514): use the new formula.
- `PackCombat.BodiesAtLevel` takes a curve config; check which curve it's given.
- **Balance scripts:** `bo-solve.py` / `balance-loop.py --knob damage` write `enemySystem.damageCurve.bands`.
  - Point them at `baseDamageCurve.anchors`, solving a few anchors rather than 100 bands, so the curve stays smooth.
  - Retire ENEMYCAL (calibration).
- Tests: `EnemyIdentityTests` (calibration) and `BalancePatchOverlayTests`.

### 7. Rebalance and check
- Run the probe in step 2 to confirm the average per-hit damage matches today's at each anchor.
- Then run a dungeon-sim clear-rate and fight-length check against `plan-v1`'s targets.

## Open decisions

1. ~~Speed vs damage~~ **Decided: same per second.** Enemies swing about 2.5× as often as today (32s → 13s on average), Then the BASE curve is doubled (L1 starts at 5). So each L1 hit is about 80% of today's (about 5.3 vs 6.6), and damage per second is about 2× today's at every level. Step 2 still stores BASE in basis points so the low values keep their fractions.
2. **Enemy speed with level.** Should it stay flat once there's no reference-AGI speed-up, or follow the enemy's own AGI the way a hero's does?
3. **Tempo, archetype and identity speed shape.** Keep it (fast and slow enemies) or flatten it so all enemies share the hero L1 base?
4. **AGI- or TEC-heavy enemies** become soft hitters under STR-only damage. Is that OK, or should growth sheets be rebalanced toward STR?
