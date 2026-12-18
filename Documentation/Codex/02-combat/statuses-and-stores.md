[Codex](../README.md) › [Combat](README.md) › Statuses and stores

# Statuses and stores

Statuses are what a swing leaves behind: damage over time, a weakness to exploit, a guard, a slower next swing. Heroes
and enemies carry the same set. A **store** is any named quantity on an actor that rules can read, add to and spend:
every status, the hero-side resources (Guard, Focus, Haste, ...) and a few per-fight counters. One read / add / spend
interface over all of them is what lets card verbs and rules (`APPLY`, `ADD`, `CASH`, `DETONATE`, `PURGE`, `STEAL`)
reach any of them by name.

**Zoom out:** [Combat](README.md) · **Related:** [rule-anatomy.md](../03-rules/rule-anatomy.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md), [damage-and-defense.md](damage-and-defense.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)

## Design intent

- One status per job. Expose is the single "breaker" (it absorbed Vulnerability and Armor Break, 2026-11-11); the old
  ids still load as Expose.
- Every status hooks a place combat already reads (Defense, outgoing damage, swing time, the roll, the crit), so every
  store verb and rule condition works on it (tempo statuses, 2026-11-16).
- Stacks count only up to a cap; piling past it buys nothing except Expose's armor strip.
- A crit lands the swing's statuses twice (D2.5).
- Statuses are encounter state: the hero's are wiped at fight end. Material currencies were switched off 2026-11-29
  and removed 2026-12-03; material gear fires `ONMATERIAL` instead ([materials-and-sets.md](../06-items/materials-and-sets.md)).

## How it works

**Statuses** (store id, usual holder, effect, how it ends; bal-v99b):

| Id (card text) | Holder | Effect | Ends |
|---|---|---|---|
| `poison` | foe | each tick: floor(max HP × poison %); the % only grows during a fight (card default 1%, store unit 0.25%, gear DoT line default 0.5%) | fight end |
| `burn` | foe | each tick deals its intensity, then intensity − 1 + new stacks; × (1 + (target level − 1) × 0.1), rounded down | decays to 0 |
| `acid` | foe | as burn, without the level factor; each tick also lowers the holder's Defense rating by the tick's damage for the rest of the fight | decays to 0 |
| `bleed` | foe | as burn (level factor included), but ticks when the holder finishes its own turn | decays to 0 |
| `expose` | foe | −0.15 × K Defense per stack (cap 3); each application at the cap strips 10% armor, up to 30% | 3 of the holder's turns |
| `harden` (**Guard**) | self | +0.15 × K Defense per stack (cap 3) | 3 of the holder's turns |
| `fortify` | self | +0.15 × K Defense per stack (cap 3), + flat armor per stack | the whole fight |
| `focus` | self | +15% outgoing damage per stack (cap 3), added to the hit's other "+X% damage" bonuses (2026-12-08; it used to multiply on its own) | after 3 own actions |
| `weaken` | foe | outgoing damage × 0.5, its own step after the raw hit, rounded down | after the holder's next action |
| `stun` | foe | the holder skips its next turn (one swing time passes) | 1 turn |
| `slow` | foe | swing time ÷ 0.8 | 2 of the holder's turns |
| `brittle` | foe | the next crit against it deals +25% per stack (cap 5), then it is spent | that crit, or 3 holder turns |
| `stagger` | foe | the holder's next action takes +15% per stack (cap 5) longer, then it is spent | holder's next action |
| `haste` | self | own actions take ÷ (1 + 0.10 × stacks) (cap 5), in ticks, rounded down; one stack falls per action | stacks run out |
| `rattle` | foe | −1 per stack (cap 5) to the holder's next attack roll, and to its crit-eval roll | its next attack roll |
| `mark` | foe | the next landed hit on it is a crit | that hit (no time limit) |
| pierce | foe | incoming hits ignore its Defense rating | 3 holder turns |
| confusion | foe | its swings may hit a random target | its next actions |
| disrupt | foe | its combo step resets to 0 | at once |

Silence, stat drain, HP regen and absorb mark the holder for 3 turns (absorb 5); silence is visible to rule conditions
(`IF SILENCED`), and none of the four changes damage, stats or HP by itself. The Temporary HP status adds 10 to the
`temphp` store; incoming damage is taken from that store before HP
([damage-and-defense.md](damage-and-defense.md)).

**Ticks.** Poison, burn and acid tick together, on both sides, in the after-turn step of each enemy turn, and only when
500 ticks (5 s) of combat clock passed since that type last ticked; the last tick time per type is kept in ticks. Bleed ticks after the holder's own turn (stun skips count). On
the hero, burn, acid and bleed ticks are × enemy BASE damage at the hero's level ÷ BASE at L1 (`enemySystem.baseDamageCurve`,
×1 at L1; `combat.enemyDotFollowsDamageCurve`); poison is not (it is already a percent). The hero's POTENCY base-modifier lines
multiply that hero's DoT ticks on a foe. Enemy tags scale or block statuses (StatusAffinities: 0 = immune, never
applied; below 1 resists ticks; above 1 weak to ticks). A passive `TAKEN` line scales ticks too. Every tick raises
`ONTICK` (holder's foe) and `ONTICKTAKEN` (holder) with the HP actually lost.

**Timers.** At the start of the holder's swing (and on a stun skip) one turn passes for stun, Guard, Expose, Brittle,
pierce, slow and the crit-miss penalty, so incoming-damage statuses cover the opponent's swings until the holder has
acted. Weaken, Focus and confusion are spent after the holder's own action; Rattle after its attack roll.

**Applying a status**:

```mermaid
flowchart LR
    SRC["card status · gear DoT line ·<br/>rule APPLY / ADD · enemy affix"] --> G{"CONVERT · IMMUNE ·<br/>resist charge?"}
    G -->|lands| AFF{"tag immunity?"}
    AFF -->|no| F[("status on the holder")]
    F --> READ["read by Defense, damage,<br/>speed, roll, crit"]
    F --> TICK["DoT ticks"]
    F --> EV["ONSTATUSAPPLY / ONSUFFER"]
    F --> SP["spent by CASH, DETONATE,<br/>PURGE, STEAL, CLEANSE"]
```

A source's passive `CONVERT` turns it into another status; the target's `IMMUNE` stops it; a `resist` charge cancels
it. A status put on through a rule (`APPLY` / `ADD`) lasts 3 turns by default.

**Per swing, in order** (on the hit event, and again on the miss, kill, health-milestone and combo-ended events):
the hero's always-on modification statuses (Attack cards only); gear DoT lines whose own WHEN matches (default
`ONCRITICAL`) and freeze / stun chances; the card's own status columns (unless a card rule owns that status),
applied twice on a crit hit; enemy written lines and on-hit affixes; the Demon's phase check; the card's rules; the
hit streak; CASH / DETONATE spends; HP costs; the `ONMATERIAL` pass. Then one `ONSTATUSAPPLY` per status the
hit added.

**Stores**:

| Kind | Ids | Notes |
|---|---|---|
| Status | `expose`, `poison` (unit = 0.25% max HP), `bleed`, `burn`, `acid`, `weaken`, `slow`, `stun`, `brittle`, `stagger`, `rattle`, `mark` | `ONSTATUSAPPLY` / `ONSUFFER` when they land |
| Resource | `harden`, `fortify`, `focus`, `haste`, `temphp`, `salvage` (each turns one later plain miss into a hit) | `ONGAIN` when added |
| Fight counter | `loaded`, `ward` (each blocks one incoming hit), `resist` (each cancels one incoming status) | cleared at fight start |
| Retired material names | one per material keyword (RAGE, GRAZE, ...) | still parse in rule text; always read 0 and take no adds (currencies removed 2026-12-03) |

**Numbers** (2026-12-08). Every amount a status or store holds is an integer: stacks, intensities and store units
are whole numbers; fractional state (poison % of max HP, the Weaken multiplier, Expose's armor strip, confusion chance,
the slow multiplier) is held in basis points (10,000 = 1.0), and tick times in ticks. Every amount computed from them
rounds down ([integer math](../11-onchain/integer-math.md)).

Every store has a read, an add and a spend. Spending reports how much was spent (CASH pays per unit). A store running
out raises `ONLOSE` (holder) / `ONWEAROFF` (holder's foe). Guard, Focus and Fortify applied by a card reset to 3 turns;
added through a rule they keep the longer of the current turns and 3.

## System flow

| Owns | Lifetime |
|---|---|
| Every status's stacks / intensity and turns on each actor | per fight (hero's wiped at fight end; carried stores per `persist` skill nodes) |
| Last tick time per DoT type per actor (ticks) | per fight |
| Fight counters | per fight |
| Prevention state (resist, immune, convert, mutes) | per fight |

- **Reads**: card status columns ([card-data-model.md](../04-cards/card-data-model.md)), rule verbs
  ([rule-vocabulary.md](../03-rules/rule-vocabulary.md)), gear DoT and POTENCY lines
  ([base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), enemy and room affixes, enemy tags, the
  combat clock, the enemy damage curve and actor levels.
- **Produces**: Defense, damage, speed and roll inputs; DoT HP loss; store amounts for rule keys and conditions.
- **Raises**: `ONSTATUSAPPLY`, `ONSUFFER`, `ONGAIN`, `ONLOSE`, `ONWEAROFF`, `ONTICK`, `ONTICKTAKEN`, `ONSTOREFULL`
  (Expose reaching its cap).
- **Hears**: swing outcomes, turn starts and ends, fight start and end.

```mermaid
flowchart LR
    CARD["Card statuses"] --> GATE["Prevention, immunity"]
    RULES["Rule verbs"] --> GATE
    GEAR["Gear DoT lines"] --> GATE
    AFX["Enemy / room affixes"] --> GATE
    GATE --> STORE[("Stores on each actor")]
    CLK["Combat clock, turns"] -->|"ticks, decay"| STORE
    STORE -->|"Defense, Focus, Weaken"| DMG["Damage"]
    STORE -->|"stun, slow, Stagger, Haste"| TC["Turn clock"]
    STORE -->|"Rattle, Mark, Brittle"| DICE["Dice"]
    STORE -->|"amounts, events"| RE["Rule engine"]
    STORE -->|"status lines"| LOG["Combat log"]
```

## Data and knobs

| Knob | bal-v99b |
|---|---|
| `combat.statusMaxStacks` (Focus, Guard, Fortify, Expose) | 3 |
| `combat.statusFocusDamagePerStack` | 0.15 |
| `combat.statusHardenDefensePerStack` / `statusFortifyDefensePerStack` / `statusExposeDefensePerStack` | 0.10 each (10 armor) |
| `combat.statusExposeArmorStripPerStack` / `statusExposeArmorStripMax` | 0.10 / 0.30 |
| `combat.statusWeakenDamageMultiplier` | 0.5 |
| `combat.statusBrittleCritDamagePerStack` / `statusStaggerLengthPerStack` / `statusHasteSpeedPerStack` / `statusExtraMaxStacks` | 0.25 / 0.15 / 0.10 / 5 |
| `combat.dotDamagePerLevel` / `enemyDotFollowsDamageCurve` | 0.1 / true |
| `poison.tickInterval` | 5 s (500 ticks) |
| `statusEffects.effects.Freeze.speedReduction` / `duration` (Slow) | 0.2 / 2 |
| `statusEffects.effects.Stun.skipTurns` | 1 |
| `combat.critAmplifiesEffects`, `combat.criticalHitMultiplier` | true, 2 |
| `combat.verbStatusCashPercentPerUnit` (CASH / DETONATE on a status) | 8% of the hit per unit |

Data: StatusAffinities (enemy tag, status, multiplier). Card fields (Actions data): causes-status flags, poison %,
burn / bleed / acid amounts, fortify armor per stack.

## Connections

- Written by: [card-data-model.md](../04-cards/card-data-model.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md),
  [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md),
  [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md), [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- Read by: [damage-and-defense.md](damage-and-defense.md), [turn-and-swing.md](turn-and-swing.md),
  [dice-and-rolls.md](dice-and-rolls.md), [rule-anatomy.md](../03-rules/rule-anatomy.md),
  [skill-trees.md](../05-heroes/skill-trees.md) (carried stores), [combat-display.md](../08-ui/combat-display.md).
