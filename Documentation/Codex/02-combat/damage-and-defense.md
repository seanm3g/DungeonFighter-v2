[Codex](../README.md) › [Combat](README.md) › Damage and defense

# Damage and defense

Every hit, hero or enemy, single or multi-hit, goes through one formula: raw damage from the attacker (base × card ×
AMP × attributes × roll band), then the swing's status, tag and rule factors, then the defender's Defense curve. Heals
mirror it: flat or percent amounts capped at max HP. One formula means the log, the board's math, tooltips and
simulations all show the same number.

**Zoom out:** [Combat](README.md) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [statuses-and-stores.md](statuses-and-stores.md), [character-model.md](../05-heroes/character-model.md), [enemies.md](../07-world/enemies.md), [balance-pipeline.md](../10-tools/balance-pipeline.md)

## Design intent

- STR is damage per success (D2.4): a percent on every hit, no stat cap (2026-11-18).
- INT is growth through AMP on later strip slots (D2.3, [combo-strip.md](combo-strip.md)).
- Defense has diminishing returns that hold at every level: DR = D ÷ (D + K), so each point is worth 1/K of effective
  HP. Statuses move Defense in units of K so they matter at every level.
- Stance is a card property: a named hit leaves its stance up until the next incoming hit.
- Enemy damage is tuned by level bands, not by class scalers (hidden class multipliers retired 2026-11-30).
- A crit pays its damage bonus once; effects read off a crit's damage (lifesteal, `HEAL n%`, `REFLECT`) are not
  amplified again.

## How it works

**The damage formula.** For one hit, in this order (round only where stated):

1. **Base.** Hero: weapon damage + (WEAPON_DAMAGE grant × weapon tier, tier 1 when unarmed) + gear flat damage +
   modification flat damage. Enemy: its identity's reference damage (else floor((STR + primary) × 0.1),
   `combat.attributeDamageScale`) + weapon damage + WEAPON_DAMAGE grant. At least 1.
2. **Card.** × the card's damage multiplier (unnamed normal attack 1.0) × (1 + this swing's DAMAGE grant %) (includes
   Brittle's bonus on a crit).
3. **AMP.** × slot multiplier AMP^(slot − 1) for a combo card (1.0 otherwise) × (1 + AMP grant %) × (1 + skill AMP % +
   passive `AMP` rules %).
4. **Next-attack multiplier.** × a one-shot multiplier some cards leave (FOLLOW THROUGH ×3), then spent.
5. **Attributes (hero).** × (1 + (STR + primary attribute) × 0.025) (`combat.strengthDamagePerPoint`).
6. **Speed overflow (hero).** × (1 + 0.75 × (floor ÷ raw swing − 1)) when the raw swing is under the 2 s floor.
7. **Replay (hero).** × 0.5 on a replayed swing (`combat.retriggerDamageMultiplier`).
8. **Enemy scaling (enemy).** × damage curve band for its level × identity hit damage × identity calibration (or
   archetype damage) × encounter multiplier (bosses 0.8, `dungeonScaling.bossDamageMultiplier`) × (1 + damage affixes,
   HP-gated ones only below their HP line, doubled by the Demon's phase).
9. **Roll band.** If crit-eval ≥ crit threshold, or the attack total ≥ 20: × 1.59 (`combatBalance.criticalHitDamageMultiplier`).
   Else if total ≥ 14: × 1.5 (`combatBalance.rollDamageMultipliers.comboRollDamageMultiplier`). Else if total ≥ 6:
   × 1.214 (`basicRollDamageMultiplier`). The 14 and 6 are the fixed ladder (`rollSystem`), not the actor's moved
   thresholds.
10. **Class tag charm (hero).** × the Mark of Class charm on cards carrying the hero's top class tag.
11. **Floor to a whole number.** A multi-hit carries each tick's fraction into the next tick.
12. **Cap** at `combat.maximumDamageCap` (hero) / `enemyMaximumDamageCap` (enemy), both 999999. Raw damage of 0 on a
    single hit becomes 1.
13. **Outgoing status.** × 0.5 if Weakened (`statusWeakenDamageMultiplier`) × (1 + 0.15 × Focus stacks, cap 3)
    × animal set outgoing; round.
14. **Tags.** × element (fire → earth → water → air → fire: × 1.5 against the weak element) × class (wizard beats
    warrior beats rogue beats wizard: × 1.2) × rarity (1 + 0.05 × (card rarity tier − target rarity tier)); truncate.
15. **Verb payout.** + the CASH / DETONATE payout read from its store before the store is spent.
16. **Passive DAMAGE rules.** + round(damage × passive `DAMAGE` %).
17. **Taken.** × enemy prefix damage-taken (by weapon type, Frozen) × (1 + the defender's passive `TAKEN` %); round.
18. **Defense.** remaining = round(damage × (1 − DR)), below.
19. **Incoming sets.** × animal and material set incoming multipliers; round.
20. **Minimum.** A hit that still deals something deals at least 2 (`combat.minimumDamage`). A multi-hit applies the
    minimum once to the whole swing instead.
21. **Ward.** A `ward` charge on the defender blocks the hit entirely and is spent.
22. **Shield.** An Arcane Shield on the defender halves the hit once.
23. **Lethal check.** A blow that would drop the defender to 0 runs its `ONLETHAL` lines first
    ([events-and-resolution.md](../03-rules/events-and-resolution.md)).

**Defense** (heroes and enemies alike):

```
effective = rating × stance + K × 0.15 × (Harden + Fortify − Expose)      each status capped at 3 stacks
DR        = effective ÷ (|effective| + K)        K = 275 (combat.armorReductionFactor), DR never below −50%
```

| Input | Value |
|---|---|
| Hero rating | gear armor + 6 (`combat.playerBaseArmor`) + hero level + Fortify flat armor + `ARMOR n` rules, × (1 + `ARMOR n%` rules), − Expose strip (10% per application past the cap, up to 30%), − acid shred |
| Enemy rating | the enemy's armor, with the same rule, Expose and acid changes |
| Stance | the actor's last resolved swing: a named card that hit sets its stance (aggressive × 0.5 `stanceAggressiveBlock`, defensive × 1.5 `stanceDefensiveBlock`, other authored values as written); a miss or unnamed attack sets × 1.0. A landed incoming hit resets it to × 1.0. Only the first tick of an incoming multi-hit uses stance |
| Pierce | a piercing card, or Pierce on the defender, ignores the rating; Expose's negative Defense still counts |

Example: rating 100, neutral stance: DR = 100 ÷ 375 = 26.7%. With 3 Expose: 100 − 124 = −24, DR = −8% (8% extra damage).

**Multi-hit.** Hit count = the card's hits + MULTIHIT grants + chain-position extra hits + gear and `MULTIHIT` rules.
Each tick runs the full formula (tick n uses the attack total minus Rattle × n for the roll band), lands separately,
can be warded and raises `ONEACHHIT` / `ONEACHHITTAKEN`. Pack enemies cap and spread the ticks across bodies.

**Self-targeting cards** deal the damage to the attacker, or to both sides for a self-and-target card.

**Healing.** A heal card heals its amount × 2 on a crit. Every heal is capped at effective max HP; the excess is
counted as overheal (`OVERHEAL`); `ONHEAL` is raised. **Lifesteal**: heal = max(1, round(damage dealt × (card
lifesteal + gear lifesteal))), as fractions (0.25 = 25%). The Leeching enemy affix gives every enemy card at least 25%
lifesteal. Gear HP regen heals the hero a flat amount after each of its turns. Rule heals (`HEAL n HP`, `HEAL n%`,
`CASH ... INTO HEAL`) are rule verbs ([rule-vocabulary.md](../03-rules/rule-vocabulary.md)). Nothing heals between
fights ([dungeon-run.md](../01-game-flow/dungeon-run.md)).

**Temporary HP** is gained by rules and soaks damage: when a hit's final amount comes off the defender (hero or
enemy), it is taken from the `temphp` store first and only the rest is lost from HP. Rules can also spend it.

## System flow

| Owns | Lifetime |
|---|---|
| Standing stance per actor | per fight (neutral at start) |
| The multi-hit fraction carry | per swing |
| The damage trace (every factor's value) | per swing, handed to the log |

- **Reads**: weapon, gear and attributes ([equipment-and-inventory.md](../06-items/equipment-and-inventory.md),
  [attributes-and-classes.md](../05-heroes/attributes-and-classes.md)); AMP and slot ([combo-strip.md](combo-strip.md));
  roll numbers ([dice-and-rolls.md](dice-and-rolls.md)); grants and passive rule amounts
  ([owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)); statuses ([statuses-and-stores.md](statuses-and-stores.md));
  enemy identity, archetype, affixes and level band ([enemies.md](../07-world/enemies.md),
  [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)).
- **Produces**: damage per hit, HP changes, heals, the damage trace.
- **Raises**: `ONEACHHIT`, `ONEACHHITTAKEN`, `ONHEAL`, `ONLETHAL`, `ONHPBELOW`, `ONDEATH`; tallies `OVERKILL`,
  `OVERHEAL`, `KILLS`.

```mermaid
flowchart LR
    ATK["Attacker: weapon, gear,<br/>STR + primary, level band"] --> RAW["Raw damage"]
    AMP["Strip slot AMP, grants"] --> RAW
    ROLL["Roll band, crit"] --> RAW
    RAW --> SWING["Swing factors"]
    STO["Weaken, Focus, tags,<br/>verb payouts, DAMAGE rules"] --> SWING
    SWING --> DEF["Defense DR"]
    DFD["Defender: rating, stance,<br/>Harden, Fortify, Expose, TAKEN"] --> DEF
    DEF --> HP["HP change"]
    HP -->|"per-hit events, lethal"| RE["Rule engine"]
    HP -->|"lifesteal"| HEAL["Attacker HP"]
    RAW -->|"trace"| LOG["Combat log"]
```

## Data and knobs

| Knob | bal-v99b |
|---|---|
| `combat.armorReductionFactor` (K) | 275 |
| `combat.playerBaseArmor` | 6 |
| `combat.minimumDamage` | 2 |
| `combat.strengthDamagePerPoint` | 0.025 |
| `combat.attributeDamageScale` (enemy flat damage) | 0.1 |
| `combat.maximumDamageCap` / `enemyMaximumDamageCap` | 999999 / 999999 |
| `combat.speedOverflowDamageEfficiency` | 0.75 |
| `combat.retriggerDamageMultiplier` | 0.5 |
| `combatBalance.criticalHitDamageMultiplier` | 1.59 |
| `combatBalance.rollDamageMultipliers.comboRollDamageMultiplier` / `basicRollDamageMultiplier` | 1.5 / 1.214 |
| `combat.stanceAggressiveBlock` / `stanceDefensiveBlock` | 0.5 / 1.5 |
| `combat.statusWeakenDamageMultiplier` / `statusFocusDamagePerStack` | 0.5 / 0.15 |
| `combat.statusHardenDefensePerStack` / `statusFortifyDefensePerStack` / `statusExposeDefensePerStack` / `statusMaxStacks` | 0.15 / 0.15 / 0.15 / 3 |
| `combat.statusExposeArmorStripPerStack` / `statusExposeArmorStripMax` | 0.10 / 0.30 |
| `enemySystem.damageCurve.bands` L1 / L2 / L3 / L4 / L5 / L6 / L7 / L8 / L9 / L10 / L11 / L12 / L13 / L14 / L15 / L16–17 / L18–20 | 0.938 / 1.329 / 1.987 / 1.854 / 1.444 / 1.683 / 1.697 / 1.870 / 1.765 / 1.870 / 3.130 / 3.575 / 3.802 / 4.428 / 4.982 / 6.261 / 6.572 |
| `dungeonScaling.bossDamageMultiplier` | 0.8 |

Card fields used (Actions data): damage multiplier, hit count, target (enemy, self, self and target), pierce, block
(stance: 0 aggressive, 180+ defensive), lifesteal, heal amount, tags (element, class, rarity).

## Connections

- Reads: [equipment-and-inventory.md](../06-items/equipment-and-inventory.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [enemies.md](../07-world/enemies.md), [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [statuses-and-stores.md](statuses-and-stores.md).
- Read by: [turn-and-swing.md](turn-and-swing.md), [combat-log-and-narrative.md](combat-log-and-narrative.md),
  [balance-pipeline.md](../10-tools/balance-pipeline.md), [character-model.md](../05-heroes/character-model.md).
