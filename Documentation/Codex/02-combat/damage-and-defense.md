[Codex](../README.md) › [Combat](README.md) › Damage and defense

# Damage and defense

Every hit, hero or enemy, single or multi-hit, goes through `DamageCalculator.CalculateDamage`: raw damage from the
attacker (base × card × AMP × attributes × roll band), then the swing's status, tag and rule multipliers, then the
defender's Defense curve. Heals are the mirror: flat or percent amounts capped at max HP. The point of one calculator
is that the combat log, the sequence HUD, tooltips and sims all show the same number.

**Zoom out:** [Combat](README.md) · **Zoom in:** [SYSTEM_STRUCTURE_REVIEW.md](../../SYSTEM_STRUCTURE_REVIEW.md) §3–4 (2026-10-12, partly stale) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [statuses-and-stores.md](statuses-and-stores.md), [character-model.md](../05-heroes/character-model.md), [enemies.md](../07-world/enemies.md), [balance-pipeline.md](../10-tools/balance-pipeline.md)

## Design intent

- STR is damage per success (D2.4): a percent on every hit, no stat cap (2026-11-18).
- INT is growth through AMP on later strip slots (D2.3); see [combo-strip.md](combo-strip.md).
- Defense has diminishing returns that hold at every level: DR = D / (D + K), so each point is worth 1/K of
  effective HP. Statuses move Defense in units of K so they matter at every level.
- Stance is a card property: a named hit leaves its stance up until the next incoming hit.
- Enemy damage is tuned by level bands (`enemySystem.damageCurve`), not by class scalers: hidden class damage and HP
  multipliers were retired 2026-11-30.
- A crit pays its damage bonus once; effects read off the crit's damage (lifesteal, `HEAL n%`, REFLECT) are not
  amplified again.

## How it works

```mermaid
flowchart TD
    B["base damage"] --> R["× card multiplier × DAMAGE_MOD"]
    R --> A["× AMP for the slot<br/>× AMP_MOD × skill AMP"]
    A --> S["hero: × STR × speed overflow × retrigger<br/>enemy: × damage curve × identity × encounter × affixes"]
    S --> RB["× roll band: crit / combo / normal"]
    RB --> CT["× class-tag charm · floor · + convert flat · cap"]
    CT --> O["× Weaken / Focus · × animal set"]
    O --> T["× tags (element, class, rarity)<br/>+ CASH / DETONATE · + passive DAMAGE %"]
    T --> TK["× enemy prefix taken · × defender TAKEN %"]
    TK --> D["Defense DR (rating × stance ± status Defense)"]
    D --> I["× incoming set multipliers · minimum damage"]
    I --> W["ward · shield · ONLETHAL · HP"]
```

**Base damage** (`CalculateRawDamage`): hero = weapon damage + WEAPON_DAMAGE flat × weapon tier + gear damage +
modification damage (attribute flat damage is 0 while `strengthDamagePerPoint` > 0). Enemy = identity reference
damage (or floor((STR + primary) × `attributeDamageScale` 0.1)) + weapon. At least 1.

**Multipliers in raw damage**, in order:

| Layer | Hero | Enemy |
|---|---|---|
| Card | `damageMultiplier` × (1 + consumed DAMAGE_MOD %) × early-game starter multiplier (all 1.0 in bal-v91) | same |
| AMP | slot multiplier AMP^k × (1 + AMP_MOD %) × (1 + skill AMP % + passive `AMP` rules) | slot multiplier |
| Next attack | `NextTurnDamageMultiplier` (FOLLOW THROUGH ×3), consumed | same |
| Attributes | × (1 + (STR + primary) × 0.025) (`strengthDamagePerPoint`) | — |
| Speed | × speed overflow (see [turn-and-swing.md](turn-and-swing.md)) | — |
| Replay | × 0.5 on a retrigger swing (`retriggerDamageMultiplier`) | — |
| Level | — | × `damageCurve` band × identity `HitDamage` × `Calibration` (or archetype damage) × `EncounterDamageMultiplier` × region / dungeon / prefix damage affixes |
| Roll band | crit-eval ≥ crit threshold or total ≥ 20: × 1.59 (`combatBalance.criticalHitDamageMultiplier`); else total ≥ 14: × 1.5 (`rollDamageMultipliers.comboRollDamageMultiplier`); else total ≥ 6: × 1.214 (`basicRollDamageMultiplier`) | same |
| Charm | × Mark of Class on cards with the hero's top class tag | — |

Then the result is floored (a multi-hit carries the fraction to the next tick), the material convert flat is added,
and the total is capped at `maximumDamageCap` (hero) or `enemyMaximumDamageCap` (enemy), both 999999 in bal-v91 (code
default 999), so the cap is effectively off.

**Swing multipliers** (`CalculateDamage`): Weaken × 0.5 (`statusWeakenDamageMultiplier`), Focus + 15% per stack
(`statusFocusDamagePerStack`, up to `statusMaxStacks` 3), animal set outgoing; tags (`TagDamageCalculator`): element
cycle fire → earth → water → air → fire × 1.5, class tag wizard > warrior > rogue > wizard × 1.2, rarity tag ± 5% per
step; verb presets (CASH, DETONATE) add their payout from the store before it is spent; passive `DAMAGE` rules add a
percent (`AffixTemplates.OutgoingDamagePercent`). Then enemy prefixes that change damage taken (Skeleton / Ghost by
weapon type, Frozen) and the defender's passive `TAKEN n%`.

**Defense** (`ClassDefenseCalculator.ApplyIncoming`, heroes and enemies alike):

```
effective = rating × stance + K × (Harden × 0.15 + Fortify × 0.15 − Expose × 0.15)     (stacks capped at 3)
DR        = effective / (|effective| + K)          K = 275 (combat.armorReductionFactor), DR ≥ −50%
remaining = round(incoming × (1 − DR))
```

| Input | Value |
|---|---|
| Hero rating | gear armor + `playerBaseArmor` 6 + hero level + Fortify flat armor + `ARMOR n` rules, × (1 + `ARMOR n%` rules), − Expose tier-2 strip, − acid shred |
| Enemy rating | `Enemy.Armor` (archetype armor scale), same rule / Expose / acid adjustments |
| Stance | the last named hit's card: aggressive (block 0) × 0.5 (`stanceAggressiveBlock`), defensive (block ≥ 180) × 1.5 (`stanceDefensiveBlock`), other authored values as written; unnamed swing or miss × 1.0. Only tick 0 of an incoming multi-hit uses stance; a landed incoming hit resets it to × 1.0 |
| Pierce | the card or a Pierce status on the target ignores the rating (Expose's negative Defense still counts) |

Example: rating 100, neutral stance, no statuses: DR = 100 / 375 = 26.7%. With 3 Expose: effective 100 − 124 = −24,
DR = −8% (the target takes 8% extra).

After DR: animal and material set incoming multipliers, then the minimum damage, 2 (`combat.minimumDamage`), for a hit
that still deals something. A multi-hit applies the minimum once to the whole swing. A ward charge on the target
blocks a hit entirely (`HitEvents.Ward`). `CharacterHealthManager.TakeDamage` halves the hit once if an Arcane Shield is
up, and a blow that would drop the actor to 0 runs `ONLETHAL` first ([events-and-resolution.md](../03-rules/events-and-resolution.md)).

**Multi-hit** (`MultiHitProcessor`): hit count = card `MultiHitCount` + consumed MULTIHIT_MOD + chain-position delta +
gear and rule `MULTIHIT`. Each tick is a full `CalculateDamage` (tick n uses the total minus Rattle × n), lands
separately, raises `ONEACHHIT` and can be warded; pack enemies cap and spread ticks (`PackCombat`).

**Healing**: heal cards heal `CalculateHealAmount` × the crit multiplier (`CritAmplifier`); `Character.Heal` caps at
effective max HP, records overheal (`OVERHEAL` tally) and raises `ONHEAL`. Lifesteal
(`ActionEffectTargetResolver.ApplyLifestealHealing`): heal = max(1, round(damage × (card `LifestealPercent` + gear
lifesteal))), a fraction (0.25 = 25%). Gear HP regen heals the hero after each of its turns. Rule heals (`HEAL n HP`,
`HEAL n%`) and CASH INTO HEAL are rule verbs ([rule-anatomy.md](../03-rules/rule-anatomy.md)). There is no heal
between fights ([dungeon-run.md](../01-game-flow/dungeon-run.md)).

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/Calculators/DamageCalculator.cs` | raw damage, swing multipliers, Defense hand-off, sequence trace for the HUD, enemy damage scaling |
| `Code/Combat/Calculators/ClassDefenseCalculator.cs` | DR formula, HUD / log DR lines |
| `Code/Combat/Calculators/StandingBlock.cs` | stance per actor: set by a resolved swing, reset by an incoming hit |
| `Code/Combat/Calculators/StatusCombatModifiers.cs` | Weaken / Focus outgoing, Harden / Fortify / Expose Defense |
| `Code/Combat/TagDamageCalculator.cs` | element, class and rarity tag multipliers |
| `Code/Actions/Execution/MultiHitProcessor.cs` | per-tick damage |
| `Code/Actions/Execution/ActionEffectTargetResolver.cs` | primary recipient, lifesteal |
| `Code/Entity/CharacterHealthManager.cs` | Defense rating, `TakeDamage`, `Heal` |
| `Code/World/EnemyAffixRuntime.cs` | enemy damage / taken / lifesteal levers |

**Extension points.** A new damage source belongs in a rule (`WHILE -> DAMAGE n%`, `SWING DAMAGE n%`, `TAKEN n%`)
before new code. A new multiplier in `CalculateRawDamage` must also go into `CombatSequenceDamageTrace` and
`CombatSwingMathExplainer`, or the HUD and log disagree with the HP bar.

## Data and knobs

| Knob | bal-v91 | Code default |
|---|---|---|
| `combat.armorReductionFactor` (K) | 275 | 100 |
| `combat.playerBaseArmor` | 6 | 0 |
| `combat.minimumDamage` | 2 | 1 |
| `combat.strengthDamagePerPoint` | 0.025 | 0 |
| `combat.maximumDamageCap` / `enemyMaximumDamageCap` | 999999 / 999999 | 999 / 0 |
| `combatBalance.criticalHitDamageMultiplier` | 1.59 | 2.0 |
| `combatBalance.rollDamageMultipliers` combo / basic | 1.5 / 1.214 | 1.0 / 1.0 |
| `combat.stanceAggressiveBlock` / `stanceDefensiveBlock` | 0.5 / 1.5 | 0.5 / 1.5 |
| `combat.statusWeakenDamageMultiplier`, `statusFocusDamagePerStack` | 0.5, 0.15 | 0.5, 0.20 |
| `combat.statusHardenDefensePerStack` / `Fortify` / `Expose` | 0.15 / 0.15 / 0.15 | 0.20 / 0 / 0.20 |
| `enemySystem.damageCurve.bands` (L1 / L2 / L3–5 / L6–10 / L11–15 / L16–20) | 0.94 / 1.33 / 2.65 / 2.13 / 3.55 / 6.99 | off |
| `dungeonScaling.bossDamageMultiplier` | 0.8 | — |

## Connections

- Reads: weapon and armor values ([equipment-and-inventory.md](../06-items/equipment-and-inventory.md)), attributes
  ([attributes-and-classes.md](../05-heroes/attributes-and-classes.md)), enemy identity, archetypes and affixes
  ([enemies.md](../07-world/enemies.md), [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)),
  passive rule amounts ([owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)).
- Read by: the swing ([turn-and-swing.md](turn-and-swing.md)), the HUD math ([combat-log-and-narrative.md](combat-log-and-narrative.md)),
  balance tools ([balance-pipeline.md](../10-tools/balance-pipeline.md)).

## Loose ends

- **Enemy lifesteal ×100.** `EnemyAffixRuntime.ApplyStaticLevers` sets `LifestealPercent = affix value × 100`
  (Leeching 0.25 → 25), while `ApplyLifestealHealing` reads it as a fraction, so a Leeching enemy heals 25× the damage
  it deals (capped at max HP). The 2026-11-23 fix noted in project memory is not on this branch (or any branch
  checked).
- **Temp HP absorbs nothing.** The `temphp` store (`Actor.TemporaryHP`, the Temporary HP status, `CASH INTO temphp`)
  is added, read and spent by rules, but `TakeDamage` never draws incoming damage from it.
- SYSTEM_STRUCTURE_REVIEW §3 lists a class weapon multiplier and a Rogue counter in raw damage; neither is in
  `CalculateRawDamage` now.
- The roll band reads the config ladder (14 / 6), not the actor's moved thresholds ([dice-and-rolls.md](dice-and-rolls.md#loose-ends)).
- `combat.criticalHitMultiplier` (2) only sets how many times a crit applies effects; crit damage is
  `combatBalance.criticalHitDamageMultiplier` (1.59). Two knobs named "crit multiplier".
- `DamageCalculator.ApplyDamageReduction` still applies `Actor.DamageReduction` and a different minimum; the live path
  (`CalculateDamage`) does not call it.
- `combat.globalHealEffectiveness` and `statusEffectBaseProcChance` are read by nothing.
