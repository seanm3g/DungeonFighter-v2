[Codex](../README.md) › [Combat](README.md) › Damage and defense

# Damage and defense

Every hit, hero or enemy, single or multi-hit, goes through one formula: raw damage from the attacker (base × a fixed
list of multiplier buckets, floored once), then the swing's status, tag and rule reductions, each its own floored
step, then the defender's armor curve. Heals
mirror it: flat or percent amounts capped at max HP. One formula means the log, the board's math, tooltips and
simulations all show the same number.

**Zoom out:** [Combat](README.md) · **Related:** [dice-and-rolls.md](dice-and-rolls.md), [statuses-and-stores.md](statuses-and-stores.md), [character-model.md](../05-heroes/character-model.md), [enemies.md](../07-world/enemies.md), [balance-pipeline.md](../10-tools/balance-pipeline.md)

## Design intent

- STR is damage per success (D2.4): a percent on every hit, no stat cap (2026-11-18).
- INT is growth through AMP on later strip slots (D2.3, [combo-strip.md](combo-strip.md)).
- Armor is one signed number anyone can read (2026-12-16): 10 = 10% less damage, 100 = 50%, 1,000 = immune, and below
  zero the same amounts are added. Everyone starts at 0; armor comes only from sources such as gear. It wears down for
  the dungeon as it works, so it is a resource, not a permanent discount.
- Bonuses add, buckets multiply (2026-12-08). "+X% damage" bonuses of one kind add inside one bucket, so stacking
  many cannot compound and a player can add up the card text. STR and INT keep their own buckets, so a card's "+30%"
  is still +30% on a strong hero. Every reduction is its own step and never sums with another.
- Integer math, floor only (2026-12-08): the same hit gives the same number on every machine
  ([integer math](../11-onchain/integer-math.md)).
- Stance is a card property: a named hit leaves its stance up until the next incoming hit.
- Enemy damage is tuned by level bands, not by class scalers (hidden class multipliers retired 2026-11-30).
- A crit pays its damage bonus once; effects read off a crit's damage (lifesteal, `HEAL n%`, `REFLECT`) are not
  amplified again.

## How it works

**The damage formula.** All math is integer (2026-12-08): multipliers and percents are basis points (10,000 = ×1),
and every conversion to a whole number rounds down. For one hit, in this order:

1. **Base.** Hero: weapon damage + (WEAPON_DAMAGE grant × weapon tier, tier 1 when unarmed) + gear flat damage +
   modification flat damage. Enemy: its identity's reference damage (else floor((STR + primary) × 0.1),
   `combat.attributeDamageScale`) + weapon damage + WEAPON_DAMAGE grant. At least 1.
2. **The bucket product.** The base is held at 1/10,000 of a point and multiplied by nine buckets in this order.
   Bonuses inside a bucket add; the buckets multiply.

   | # | Bucket | Value |
   |---|---|---|
   | 1 | Card | the card's damage multiplier (unnamed normal attack 1.0) |
   | 2 | Caller | the swing's own share: a multi-hit tick's share or a verb that rescales the hit; usually 1.0 |
   | 3 | STR | heroes and enemies (enemies since 2026-12-14; every enemy's primary is STR, so 1 + 2 × STR × per-point): 1 + (STR + primary attribute) × 0.025 (`combat.strengthDamagePerPoint`) × (1 + stat damage boost %). The boost is Brute Force's rank % plus every passive `STATDMG n%` line (items, skills, cards) plus `GRANT STATDMG n% FOR ...` while it lasts |
   | 4 | Increased | 1 + the sum of: this swing's DAMAGE grant % (includes Brittle's bonus on a crit), the next-attack multiplier some cards leave (FOLLOW THROUGH ×3 adds +200%, then spent), passive `DAMAGE` % rules (they may read the target), the early-game starter ramp, speed overflow (hero: 0.75 × (floor ÷ raw swing − 1) when the raw swing is under the 2 s floor), animal set outgoing, the Mark of Class charm on cards carrying the hero's top class tag, Focus (+0.15 per stack, cap 3), and for an enemy its damage affixes (HP-gated ones only below their HP line, doubled by the Demon's phase) and its encounter multiplier − 1 (bosses 0.8, `dungeonScaling.bossDamageMultiplier`); never below 0 |
   | 5 | Slot AMP | 1 + actions completed in the chain × (AMP − 1) for a combo card (1.0 otherwise), [combo-strip.md](combo-strip.md) |
   | 6 | AMP mods | 1 + AMP grant % + skill AMP % + passive `AMP` rules %; never below 0 |
   | 7 | INT (hero) | 1 + INT × `combat.intelligenceAmpPerPoint` (0.005); 1.0 while `comboSystem.singleAmpFormula` is on (bal-v99b: on), so INT works only through AMP |
   | 8 | Crit | if crit-eval ≥ crit threshold, or the attack total ≥ 20: × 2.0 (`combatBalance.criticalHitDamageMultiplier`); every other roll × 1.0 (the action-roll and normal-hit bands were removed 2026-12-11) |
   | 9 | Repeat (hero) | × 0.5 on a replayed swing (`combat.retriggerDamageMultiplier`), else 1.0; always 1.0 for an enemy (its dungeon theme scale was removed 2026-12-22). Replaced the old Side bucket 2026-12-14 |

   An enemy's base is not attribute damage: it is `enemySystem.baseDamageCurve` at its level (points, 3.1 at L1, kept
   in basis points) × its identity hit damage, plus any WEAPON_DAMAGE grant ([../07-world/enemies.md](../07-world/enemies.md)).

   Focus and passive `DAMAGE` % add into Increased with every other "+X% damage" bonus; they no longer multiply on
   their own (2026-12-08).
3. **Floor to a whole number**, once. A multi-hit carries each tick's fraction into the next tick.
4. **Convert bonus** (hero material conversion) is added; then **cap** at `combat.maximumDamageCap` (hero) /
   `enemyMaximumDamageCap` (enemy), both 999999. Raw damage of 0 on a single hit becomes 1.

Then every reduction or adjustment is its own step on the whole number, floored before the next one. Reductions never
add together, so stacking them cannot reach 100%:

5. **Weaken.** × 0.5 if the attacker is Weakened (`statusWeakenDamageMultiplier`).
6. **Tags.** × element (fire → earth → water → air → fire: × 1.5 against the weak element) × class (wizard beats
   warrior beats rogue beats wizard: × 1.2) × rarity (1 + 0.05 × (card rarity tier − target rarity tier)), as one step.
7. **Verb payout.** + the CASH / DETONATE payout read from its store before the store is spent.
8. **Prefix damage taken.** × enemy prefix damage-taken (by weapon type, Frozen).
9. **Taken.** × (1 + the defender's passive `TAKEN` %), at least 0. Then the hero's `block` (Bone block affix)
   takes what it can and is spent; a warded hit leaves it alone. The minimum (12) never gives back what a block took.
10. **Armor.** remaining = floor(damage × (100 − percent) ÷ 100), below.
11. **Incoming sets.** × animal set incoming, then × material set incoming, each its own step.
12. **Minimum.** A hit that still deals something deals at least 2 (`combat.minimumDamage`). A multi-hit applies the
    minimum once to the whole swing instead.
13. **Ward.** A `ward` charge on the defender blocks the hit entirely and is spent.
14. **Shield.** An Arcane Shield on the defender halves the hit once (rounded down).
15. **Damage-reduction store.** × (1 − the defender's damage-reduction store), floored (5,000 bp = 50% less; the store
    falls by 1,000 bp each turn). No card or rule sets it today; only a loaded save can carry a value.
16. **Lethal check.** A blow that would drop the defender to 0 runs its `ONLETHAL` lines first
    ([events-and-resolution.md](../03-rules/events-and-resolution.md)).

**Armor** (heroes and enemies alike):

```
status    = 10 × (Harden + Fortify − Expose)          each status capped at 3 stacks
effective = stance(rating) + status                   pierce: only negative rating and negative status count
y         = 8^log10(|effective|)
percent   = 7y ÷ (6y + 512), rounded up to a whole percent; 99% holds until 1,000; sign of effective
```

| Armor | 1 | 5 | 10 | 25 | 50 | 100 | 200 | 300 | 500 | 750 | 1,000 |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Damage removed (added when negative) | 2% | 6% | 10% | 21% | 34% | 50% | 69% | 79% | 89% | 96% | 100% |

The engine reads a table of the armor each percent needs (`ClassDefenseCalculator.ArmorForPercent`), not the formula.

| Input | Value |
|---|---|
| Hero rating | gear armor × (1 + "+n% armor" affixes) + Fortify's card armor + `ARMOR n` rules, × (1 + `ARMOR n%` rules), − wear, − Expose strip (10% per application past the cap, up to 30%), − acid. Base and per-level armor are 0 |
| Enemy rating | the enemy's armor, with the same rules, wear, Expose and acid |
| Below zero | only Expose and acid push armor negative. `ARMOR n%`, stance, strip and wear only change positive armor, and a multiplier alone stops at 999 |
| Stance | the actor's last resolved swing: a named card that hit sets its stance (aggressive × 0.5 `stanceAggressiveBlock`, defensive × 1.5 `stanceDefensiveBlock`, other authored values as written); a miss or unnamed attack sets × 1.0. A landed incoming hit resets it to × 1.0. Only the first tick of an incoming multi-hit uses stance |
| Pierce | a piercing card, or Pierce on the defender, ignores positive armor; negative armor still counts |

**Wear.** A swing whose damage armor reduced costs the defender 10% of the reduced damage in armor, rounded down, at
least 1. A multi-hit pays once for its total. There is no cap per hit, and a fully blocked hit still wears. Wear stops at
0, stays with the hero when gear is swapped, and lasts until the dungeon ends (for an enemy, its life). Pierced hits,
warded hits, damage over time and rule damage wear nothing. Wear is not saved: a loaded hero is always out of the dungeon.
Armor gained for the fight (the `guard` store: Bone armor affixes, Bulwark Blow) wears like other armor and is
taken first; whatever is left of it, and the wear it took, are gone when the next fight starts (2026-12-30).

Example: a 100 hit on 10 armor deals 90 and wears 1 armor. The same hit on 1,000 armor deals 0 and wears 10. With 3
Expose on 0 armor, effective = −30 and the hit deals 124.

**Multi-hit.** Hit count = the card's hits + MULTIHIT grants + chain-position extra hits + gear and `MULTIHIT` rules.
Each tick runs the full formula (tick n uses the attack total minus Rattle × n for the crit check), lands separately,
can be warded and raises `ONEACHHIT` / `ONEACHHITTAKEN`. Pack enemies cap and spread the ticks across bodies.

**Self-targeting cards** deal the damage to the attacker, or to both sides for a self-and-target card.

**Healing.** A heal card heals its amount × 2 on a crit. Every heal is capped at effective max HP; the excess is
counted as overheal (`OVERHEAL`); `ONHEAL` is raised. **Lifesteal**: heal = max(1, floor(damage dealt × (card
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
| Armor wear | per dungeon (enemies: their life) |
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
    AMP["Strip slot AMP, grants,<br/>Focus, DAMAGE rules"] --> RAW
    ROLL["Crit"] --> RAW
    RAW --> SWING["Swing factors"]
    STO["Weaken, tags,<br/>verb payouts, TAKEN"] --> SWING
    SWING --> DEF["Armor"]
    DFD["Defender: rating, stance,<br/>Harden, Fortify, Expose, TAKEN"] --> DEF
    DEF --> HP["HP change"]
    HP -->|"per-hit events, lethal"| RE["Rule engine"]
    HP -->|"lifesteal"| HEAL["Attacker HP"]
    RAW -->|"trace"| LOG["Combat log"]
```

## Data and knobs

| Knob | bal-v99b |
|---|---|
| `combat.armorReductionFactor` (the armor that gives 50%; the curve stretches with it) | 100 |
| `combat.playerBaseArmor` / `playerArmorPerLevel` | 0 / 0 |
| `equipmentScaling.armorMultiplier` / `armorFlatPerPiece` / `armorPerItemLevel` / `armorPerItemTier` | 0.5 / 1.5 / 0.05 / 2 (1 / 0 / 0 / 0 and no late armor in `Arik-balance-test-2-draft`: listed armor is the base armor) |
| `equipmentScaling.armorLatePerItemLevel` above `armorLateStartLevel` (per piece × slot weight; holds level 100 where it was before the overhaul) | 0.3 above 60 |
| `combat.minimumDamage` | 2 |
| `combat.strengthDamagePerPoint` | 0.025 |
| `combat.intelligenceAmpPerPoint` / `comboSystem.singleAmpFormula` | 0.005 / true |
| `combat.attributeDamageScale` (enemy flat damage) | 0.1 |
| `combat.maximumDamageCap` / `enemyMaximumDamageCap` | 999999 / 999999 |
| `combat.speedOverflowDamageEfficiency` | 0.75 |
| `combat.retriggerDamageMultiplier` | 0.5 |
| `combatBalance.criticalHitDamageMultiplier` | 2.0 |
| `combat.stanceAggressiveBlock` / `stanceDefensiveBlock` | 0.5 / 1.5 |
| `combat.statusWeakenDamageMultiplier` / `statusFocusDamagePerStack` | 0.5 / 0.15 |
| `combat.statusHardenDefensePerStack` / `statusFortifyDefensePerStack` / `statusExposeDefensePerStack` / `statusMaxStacks` | 0.10 / 0.10 / 0.10 / 3 |
| `combat.statusExposeArmorStripPerStack` / `statusExposeArmorStripMax` | 0.10 / 0.30 |
| `enemySystem.damageCurve.bands` L1 / L2 / L3 / L4 / L5 / L6 / L7 / L8 / L9 / L10 / L11 / L12 / L13 / L14 / L15 / L16–17 / L18–20 | 0.938 / 1.329 / 1.987 / 1.854 / 1.444 / 1.683 / 1.697 / 1.870 / 1.765 / 1.870 / 3.130 / 3.575 / 3.802 / 4.428 / 4.982 / 6.261 / 6.572 |
| `dungeonScaling.bossDamageMultiplier` | 0.8 |

Every decimal knob is read as basis points, nearest, once (0.025 = 250 bp, 2.0 = 20,000 bp).

Card fields used (Actions data): damage multiplier, hit count, target (enemy, self, self and target), pierce, block
(stance: 0 aggressive, 180+ defensive), lifesteal, heal amount, tags (element, class, rarity).

## Connections

- Reads: [equipment-and-inventory.md](../06-items/equipment-and-inventory.md), [attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [enemies.md](../07-world/enemies.md), [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [statuses-and-stores.md](statuses-and-stores.md).
- Number model: [integer-math.md](../11-onchain/integer-math.md).
- Read by: [turn-and-swing.md](turn-and-swing.md), [combat-log-and-narrative.md](combat-log-and-narrative.md),
  [balance-pipeline.md](../10-tools/balance-pipeline.md), [character-model.md](../05-heroes/character-model.md).
