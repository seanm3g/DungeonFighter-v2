[Codex](../README.md) › [Cards](README.md) › Verbs and cadence

# Verbs and cadence

Two kinds of card effect need more than "apply a status": **verbs** that spend what a build has stored (CASH, DETONATE)
or pull queued bonuses onto one swing (RELEASE), and **timed grants** that land a bonus later, on the next rolls, the next
strip slots, or for the fight (GRANT and its cadence timing). Both are written as card rules; items, skills, rooms and
dungeons may use them too, and enemies use a subset.

**Zoom out:** [Cards](README.md) · **Related:** [card-data-model.md](card-data-model.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md), [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md), [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md)

## Design intent

- **Build, then pay out.** Statuses and resources accumulate; a few generic verbs turn them into damage or something else.
  Most cards read a store rather than owning a mechanic (2026-11-11).
- **Two generic verbs** (2026-11-19): CASH IN (`CASH FULLEST 75`, your fullest store) and DETONATE (`DETONATE 100`, the
  target's largest status). Store-named cashes (`CASH stagger 100`), RELEASE and APPLY remain. The retired verb cards load
  as their nearest card: LIQUIDATE, RECKONING, INDEX, MARK, TRANSMUTE, INVEST, PALM → CASH IN; BARRIER → BULWARK;
  DISTILL → DETONATE.
- **One store, many payouts** (2026-11-18): `CASH ... INTO <payout>` turns a spend into damage, healing, an attribute or
  another store.
- **One timed-bonus verb** (2026-11-24): GRANT with a span and optional timing words.
- **Slot-aware timing** (2026-11-15): a grant on the next N strip slots puts one copy on each slot (the old "all on the
  next action" is the `CHARGE` shape); grants can ramp, decay, wait, skip slots or key off the card's slot.
- **CASH pays where it is written.** On a card it pays into this hit; on an item or skill it spends now and the damage
  lands on your next hit.

## How it works

### Verbs

| Card line | Does |
|---|---|
| `-> CASH store\|FULLEST n [INTO payout]` | spends all of the store; default payout: this hit gains (units × per-unit %) × n% damage, added before armor; the spend happens after the hit connects |
| `-> DETONATE n` | the same on the target's spendable status with the most units (ties: registry order) |
| `-> RELEASE n` | every queued next-rolls grant and every grant waiting on a later strip slot lands on this swing at ×(1 + n/100) |
| `-> APPLY status n` / `-> ADD resource n` | n of a status on the target / a resource on you |

FULLEST is your fullest material store while currencies are on; with currencies off (`combat.materialCurrencies` false)
it is your fullest resource (harden, fortify, focus, haste, temp HP, ward, ...). A status or resource cashed for damage pays
8% of the hit per unit (`combat.verbStatusCashPercentPerUnit`). A cash raises ONCASH for the store.

**Payouts** (per unit at 100% cash; `combat.cashIntoPerUnit` overrides any rate):

| Payout | Per unit |
|---|---|
| `DAMAGE` (default) | % of the hit, as above |
| `HEAL` | 0.75% max HP, at most 2% max HP per cash (`healCapPercent`) |
| `STR`, `AGI`, `TEC`, `INT`, `PRIMARY` | 2% of that attribute for the fight (`attribute`); PRIMARY = the cashed material's class stat, else your highest attribute; raises ONGAIN for it |
| `temphp` | 5% max HP |
| `harden`, `fortify`, `haste` | 0.5 stacks |
| `focus` | 0.34 stacks |
| `bleed`, `burn`, `poison` | 1 stack on the target |
| `expose`, `stagger`, `brittle`, `rattle`, `slow` | 0.34 stacks on the target |
| `weaken`, `acid` | 0.2 |
| `mark`, `stun` | 0.1 |

Resources land on you, statuses on the target. Every payout is scaled by the cash's n% (`CASH FULLEST 50 INTO harden`
pays half). Fractions round down over the whole cash, at least 1 when anything was spent.

**In the base Actions data:** CASH IN (`CASH FULLEST 75`); DETONATE (`DETONATE 100`); ten payout cards at
`CASH FULLEST 100 INTO x`: RESTORE (HEAL), SURGE (PRIMARY), BULWARK (temphp), GRIT TEETH (harden), CENTER (focus),
BLOODLET (bleed), QUICKEN (haste), IGNITE (burn), LAY BARE (expose), STEEL NERVE (fortify); four named cashes: TOPPLE
(stagger), SHATTERPOINT (brittle), FLASH CUT (haste), MIND BREAK (rattle); UNLEASH (`RELEASE 25`) and CODA (`RELEASE 40`).

### Cost

A card's `cost` field `HP n` pays n% of max HP (rounded) when the card resolves, hit or miss, never dropping below 1 HP,
and raises ONSELFCOST; heroes only. The rule verb `PAY n` / `PAY n%` does the same from any owner and pairs with THEN:
`-> PAY 5% THEN GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff` (ground-up BLOOD OATH). The base BLOOD OATH uses the field.

### GRANT

```
GRANT stat n[%] [FOR swing | rolls k | slots k | turns k | fight | dungeon] [timing words] [PER ...]
```

| Span | Lasts | Engine |
|---|---|---|
| `FOR swing` | this swing, before damage (stats DAMAGE, SPEED, AMP) | this-swing bonus |
| `FOR rolls k` (default, k = 1) | your next k rolls, hit or miss | next-rolls grant |
| `FOR slots k` | one copy on each of the next k strip slots, from the slot after the granting card | strip-slot grant |
| `FOR turns k` | the fight, taken back at the start of your kth turn | standing bonus |
| `FOR fight` / `FOR dungeon` | the fight / the dungeon | standing bonus |

Stats for rolls, slots, turns, fight and dungeon: DAMAGE, SPEED, AMP, MULTIHIT, WEAPONDAMAGE, WEAPONSPEED (percent),
HIT, COMBO, CRIT, ACCURACY (roll points), STR, AGI, TEC, INT (attribute points; raise ONGAIN), ADVANTAGE / DISADVANTAGE
(roll two d20, keep the higher / lower). MAXHP takes fight or dungeon only (heroes; heals what it adds). Negative amounts
are allowed; zero is not. NEXT (`NEXT stat n [FOR k]` = FOR rolls k) and BUFF (`BUFF stat n FOR fight|dungeon`) are older
spellings.

### Cadence timing

Rolls and slots grants take optional timing words. Each roll asks every pending grant whether it pays now and at what
multiplier.

| Word | Span | Meaning |
|---|---|---|
| `RAMP` | rolls, slots | ×1, ×2, ×3 … over the duration |
| `DECAY` | rolls, slots | ×N … ×1 |
| `CHARGE` | slots | all N copies on the next strip action (the pre-2026-11-15 behaviour) |
| `SLOT n\|first\|last` | slots | the slot the grant starts on (clamped to the strip); explicit placement may wrap into the next cycle |
| `DELAY n` | slots / rolls | skip n slots (1 = the action after next) / wait n rolls (waiting rolls do not spend the duration) |
| `EVERY n` | rolls | only every nth roll of the duration pays (ramp / decay count paid pulses) |
| `PERSLOT` | both | × the granting card's 1-based strip slot |
| `SLOTIF 3\|>=3\|<=2\|first\|last\|odd\|even` | both | only grants when the granting card sits in a matching slot |
| `UNTILMISS` | rolls | a miss ends the grant |
| `IFTAG tag` | rolls | waits for a card with the tag; other cards neither get it nor spend it |
| `PERTAG tag` | both | × the number of strip cards with the tag |

How strip-slot grants behave:

- A copy waits on its slot and is redeemed when that slot lands a combo; a miss leaves it waiting.
- Grants are clipped to the slots left in the current combo cycle, so a finisher's plain `FOR slots k` grants nothing.
- Status effects in an old-style cadence bundle are not gated by its slot condition.

A card may also carry the old `cadenceBundlesJson` form (cadence TURN = rolls, ACTION = slots, FIGHT, DUNGEON; a duration;
mechanics; the same timing fields). Three base cards keep it for dice effects with no rule form: LUCK (advantage on the
next action), UNLUCK (disadvantage), EXPLODING DICE (natural 20s roll again and add). A card's bundles share one duration,
the first bundle's.

**Grants in the base Actions data:** 90 GRANT lines: 46 on rolls, 27 on slots, 10 dungeon, 7 fight. Timing words in use:
IFTAG 5, DELAY 4, SLOT 4, RAMP 3, SLOTIF 3, PERTAG 3, PERSLOT 2, DECAY 1, EVERY 1, UNTILMISS 1. Examples:

| Card | Grant |
|---|---|
| WIND UP | `ONCOMBO -> GRANT DAMAGE 25% FOR slots 1` |
| GATHERING STORM | +10 / +20 / +30% damage on the next 3 rolls (RAMP) |
| LIT FUSE | +50% damage on the 3rd roll (DELAY 2) |
| HEADSMAN'S PROMISE | the finisher +60% damage (SLOT last) |
| MARCHING DRUM | +3 COMBO on rolls 2, 4, 6 (EVERY 2 over 6) |
| CRESCENDO | +25% AMP per slot (PERSLOT) |
| RISING CHORD | +5 / +10 / +15 / +20% AMP on the next 4 slots (RAMP) |
| LATE BLOOM | +1 COMBO, +15% damage on 3 rolls, only from slot 3+ (SLOTIF >=3) |
| BLOOD FRENZY | +10..+40% damage over 4 rolls until a miss (RAMP, UNTILMISS) |

### Mechanic tag fallback

A card tagged `swift`, `bludgeon`, `focus` or `insight` queues +10% speed, +15% damage, +10% AMP or +2 accuracy on the next
roll after a hit, unless the card GRANTs that stat itself.

## System flow

| State | Lifetime |
|---|---|
| Next-rolls grants (with timing and remaining count) | until spent; cleared at fight end |
| Strip-slot grants (per slot queue) | until redeemed or clipped; per fight |
| Standing grants | fight, dungeon, or k turns |
| Queued item / skill RELEASE | until your next swing |
| Item / skill CASH damage | your next hit |

Order on a hero roll: tentative next-rolls bonuses apply before the roll; on a hit they are kept, on a miss reverted (and
UNTILMISS grants end). RELEASE pulls every queued grant onto the swing. Standing fight / dungeon grants are read on every
roll without being spent. SWING grants resolve before damage. A card CASH adds damage before armor and spends after the
hit connects; the card's `cost` pays after the swing resolves.

```mermaid
flowchart LR
    CARD["Card rules"] -->|"GRANT rolls"| NR["Next-rolls grants"]
    CARD -->|"GRANT slots"| SL["Strip-slot grants"]
    CARD -->|"GRANT fight / dungeon / turns"| ST["Standing grants"]
    CARD -->|"CASH, DETONATE"| SPEND["Store spend"]
    STORES["Stores and statuses"] --> SPEND
    SPEND -->|"payout"| HIT["This hit's damage"]
    SPEND -->|"payout"| STORES
    SPEND -->|"ONCASH"| ENG["Rule engine"]
    NR --> ROLL["Hero roll"]
    SL --> ROLL
    ST --> ROLL
    CARD -->|"RELEASE"| ROLL
    ROLL --> HIT
```

## Data and knobs

| Knob | Value |
|---|---|
| `combat.verbStatusCashPercentPerUnit` | 8 (% of the hit per status / resource unit) |
| `combat.cashIntoPerUnit` | per-payout rate overrides (defaults above) |
| `combat.materialConvertPercentPerUnit`, `combat.materialConvertPercentByKeyword` | mint cash rates (currencies on only) |
| `combat.materialCurrencies` | false |
| `combatBalance.actionMechanics.swiftSpeedPercent` / `bludgeonDamagePercent` | 10 / 15 |

Data: Actions `rules`, `cost`, `cadenceBundlesJson`.

## Connections

- Stores and statuses being spent: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Rolls the grants change: [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md); slots and cycles:
  [../02-combat/combo-strip.md](../02-combat/combo-strip.md); damage order: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).
- The same verbs on other owners: [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md).
- How the bot places timed cards: [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).
