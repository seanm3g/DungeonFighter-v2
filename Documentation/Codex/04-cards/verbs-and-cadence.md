[Codex](../README.md) › [Cards](README.md) › Verbs and cadence

# Verbs and cadence

Two kinds of card effect need more than "apply a status": **verbs** that spend what a build has stored (CASH, DETONATE)
or pull queued bonuses onto one swing (RELEASE), and **timed grants** that land a bonus later, on the next rolls, the next
strip slots, or for the fight (GRANT, the cadence engine). Both started as their own data columns; since 2026-11-24 both
are written as card rules, and items and skills can use them too.

**Zoom out:** [Cards](README.md) · **Zoom in:** [CADENCE_TIMING_2026-11-15.md](../../CADENCE_TIMING_2026-11-15.md), [CARD_RULES_PLAN_2026-11-23.md](../../CARD_RULES_PLAN_2026-11-23.md), [BUILD_SYSTEM_CONDENSED.md §4](../../BUILD_SYSTEM_CONDENSED.md), [RULE_WIRING.md §7](../../RULE_WIRING.md) · **Related:** [card-data-model.md](card-data-model.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md), [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md)

## Design intent

- **Build, then pay out.** Statuses and resources accumulate; a few generic verbs turn them into damage or something else.
  Most cards read a store rather than owning a mechanic ([BUILD_SYSTEM_CONDENSED.md](../../BUILD_SYSTEM_CONDENSED.md)).
- **Two generic verbs** (2026-11-19, D6.4 / D6.6): CASH IN (`CASH FULLEST 75`, your fullest store) and DETONATE
  (`DETONATE 100`, the target's largest status). Store-named cashes (`CASH stagger 100`), RELEASE and APPLY remain.
  LIQUIDATE, RECKONING, INDEX, MARK, TRANSMUTE, INVEST and PALM load as CASH IN; BARRIER as BULWARK; DISTILL as DETONATE.
- **One currency, many payouts** (2026-11-18): `CASH ... INTO <payout>` turns a spend into damage, healing, an attribute
  or another store.
- **One timed-bonus verb** (2026-11-24): GRANT with a span (`FOR swing | rolls k | slots k | turns k | fight | dungeon`)
  and optional timing words. SWING, NEXT, BUFF and the cadence columns are older spellings of the same engines.
- **Slot-aware timing** (2026-11-15): ACTION ×N puts one copy on each of the next N strip slots (it used to stack N on the
  next action, now `CHARGE`), and grants can ramp, decay, wait, skip, or key off the slot.
- **Card verbs differ by owner on purpose.** On a card, CASH pays into this hit; on an item or skill it spends now and the
  damage lands on your next hit (RULE_WIRING §12).

## How it works

### Verbs

| Verb (card line) | Does | Engine |
|---|---|---|
| `-> CASH store\|FULLEST n [INTO payout]` | spends the store; default payout is damage on this hit, % of the hit per unit spent × n% | `VerbPresets.GetDamageBonus` adds it before armor in `DamageCalculator`; `VerbPresets.OnConnect` spends after a connecting hit |
| `-> DETONATE n` | as CASH on the target's spendable status with the most units | `VerbPresets.LargestTargetStatus` |
| `-> RELEASE n` | every queued TURN grant and other-slot ACTION grant lands on this swing at +n% | `Effects.ReleaseQueuedBonuses` in roll selection |
| `-> APPLY status n` / `-> ADD resource n` | puts n on the target / on you | plain card rule (`ActionRules.FromVerb` for the old verb column) |

FULLEST is your fullest material store while currencies are on, else your fullest resource (harden, fortify, focus, haste,
temp HP, ward, ...) (`FullestStore`, `VerbPresets.ResolveStore`). Statuses and resources pay
`combat.verbStatusCashPercentPerUnit` (8) % of the hit per unit; a material mint pays its convert rate.

**Payouts** (`CashPayout`, per unit at 100% cash; patch `combat.cashIntoPerUnit` overrides `DefaultRates`):

| Payout | Per unit |
|---|---|
| `DAMAGE` (default) | % of the hit, as above |
| `HEAL` | 0.75% max HP, at most 2% max HP per cash (`healCapPercent`) |
| `STR` / `AGI` / `TEC` / `INT` / `PRIMARY` | 2% of that attribute for the fight (PRIMARY = the cashed material's class stat, else your top attribute) |
| `temphp` | 5% max HP |
| `harden`, `fortify`, `haste` | 0.5 stacks; `focus` 0.34 |
| `bleed`, `burn`, `poison` | 1 stack on the target |
| `expose`, `stagger`, `brittle`, `rattle`, `slow` | 0.34; `weaken`, `acid` 0.2; `mark`, `stun` 0.1 |

Fractions round down over the whole cash, at least 1 when anything was spent. In the base catalog 10 cards cash into a
payout (RESTORE, SURGE, BULWARK, GRIT TEETH, CENTER, BLOODLET, QUICKEN, IGNITE, LAY BARE, STEEL NERVE); four cash a named
status (TOPPLE stagger, SHATTERPOINT brittle, FLASH CUT haste, MIND BREAK rattle); UNLEASH and CODA release at +25 / +40.

### Cost

A card's `cost` column `HP n` pays n% of max HP when the card resolves, hit or miss, never below 1 HP, and raises
ONSELFCOST (`ActionCost.Pay`; heroes only). The rule verb `PAY n` / `PAY n%` does the same from any owner and chains with
THEN (`-> PAY 5% THEN GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff`); the ground-up cards use PAY, the base catalog uses the
column (BLOOD OATH).

### GRANT and its engines

```mermaid
flowchart LR
    G["GRANT stat n FOR span"] --> P["ParseGrant"]
    P -->|"swing"| SW["SWING<br/>this swing, pre-damage"]
    P -->|"rolls k (default)"| TURN["NEXT: TURN group<br/>Effects.TurnBonuses"]
    P -->|"slots k"| ACT["ACTION group<br/>DepositActionCadenceGroup"]
    P -->|"fight / dungeon"| BUFF["BUFF: Fight / Dungeon<br/>CadenceBuffs"]
    P -->|"turns k"| BT["BUFF + DelayedRules<br/>takes it back"]
    TURN --> ROLL["Each hero roll<br/>consume / peek"]
    ACT --> ROLL
    BUFF --> ROLL
```

| Span | Lasts | Stats |
|---|---|---|
| `FOR swing` | this swing (card SWING lines run before damage) | DAMAGE, SPEED, AMP |
| `FOR rolls k` (default k = 1) | your next k rolls, hit or miss (TURN) | DAMAGE, SPEED, AMP, MULTIHIT, HIT, COMBO, CRIT, ACCURACY, STR, AGI, TEC, INT, WEAPONDAMAGE, WEAPONSPEED, ADVANTAGE, DISADVANTAGE |
| `FOR slots k` | one copy on each of the next k strip slots, redeemed when that slot lands a combo; clipped at the strip end (ACTION) | as rolls |
| `FOR turns k` | the fight, taken back after k of your turns | as rolls |
| `FOR fight` / `FOR dungeon` | the fight / the dungeon | as rolls; `MAXHP` (heroes) on fight / dungeon only |

Timing words (rolls and slots spans only; `CadenceTiming`):

| Word | Meaning |
|---|---|
| `RAMP` / `DECAY` | ×1, ×2 … ×N / ×N … ×1 over the duration |
| `CHARGE` | slots: all N copies on the next action |
| `SLOT n\|first\|last` | slots: start slot |
| `DELAY n` | slots: skip n slots; rolls: wait n rolls |
| `EVERY n` | rolls: only every nth roll pays |
| `PERSLOT` | × this card's 1-based strip slot |
| `SLOTIF 3\|>=3\|<=2\|first\|last\|odd\|even` | only when this card sits in a matching slot |
| `UNTILMISS` | rolls: a miss ends it |
| `IFTAG tag` | rolls: waits for, and counts down only on, a card with the tag |
| `PERTAG tag` | × strip cards with the tag |

The base catalog has 90 GRANT lines: 46 on rolls, 27 on slots, 10 dungeon, 7 fight; IFTAG is the most used timing word (5).
Fight and dungeon grants are applied on every hero roll by `CadenceScopedBuffApplicator`.

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/Verbs/VerbPresets.cs` | `VerbKind`, `VerbSpec.Parse`, `GetSpec` (verb column or written verb rule), `GetDamageBonus`, `DamagePercentPerUnit`, `OnConnect`, `CashFromRule` (items / skills: spend now, damage next hit), `QueueRelease` / `TryTakeRelease`, `LargestTargetStatus`, `Describe` |
| `Code/Combat/Verbs/CashPayout.cs` | payout keywords, `DefaultRates`, rate lookup |
| `Code/Combat/Verbs/FullestStore.cs` | FULLEST (and legacy ATTUNED): fullest mint, or fullest resource with currencies off |
| `Code/Combat/Verbs/ActionCost.cs` | the `cost` column |
| `Code/Combat/CrossWires.cs` · `ParseGrant`, `QueueNext`, `DepositSlots`, `NextBonusType` | GRANT parsing and the TURN / ACTION / BUFF paths |
| `Code/Data/CadenceTiming.cs` | timing options and the per-roll multiplier |
| `Code/Actions/Execution/ActionExecutionFlow.Selection.cs` | consumes TURN grants per roll, applies RELEASE |
| `Code/Combat/CadenceScopedBuffApplicator.cs` | fight / dungeon grants each roll |
| `Code/Data/ActionCadenceBundle.cs`, `ActionCadenceDurationResolver.cs` | the legacy `cadenceBundlesJson` path (3 base cards, enemy kits) |
| `Code/Data/ActionLoader.cs` | retired verb card aliases |

**Extension point.** A new payout is a store id with `CanAdd` (or a keyword in `CashPayout`) plus a default rate; a new
grant stat goes in `CrossWireRule.NextStats` and `NextBonusType`, and must be read in roll selection.

## Data and knobs

| Knob | Default |
|---|---|
| `combat.verbStatusCashPercentPerUnit` | 8 (% of the hit per status / resource unit) |
| `combat.cashIntoPerUnit` | overrides `CashPayout.DefaultRates` per key |
| `combat.materialConvertPercentPerUnit`, `combat.materialConvertPercentByKeyword` | mint cash rates (currencies on only) |
| `combat.materialCurrencies` | false (FULLEST reads resources) |

Data: `rules` and `cost` in Actions.json; `cadenceBundlesJson` on LUCK, UNLUCK, EXPLODING DICE.

## Connections

- Stores and statuses being spent: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Rolls and bands the grants change: [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md); slots and the strip:
  [../02-combat/combo-strip.md](../02-combat/combo-strip.md); damage order: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md).
- The same verbs on items and skills: [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md).
- Bot strip placement of timed cards (`RulesSynergy.TimingPosition`): [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).

## Loose ends

- `VerbPresets.ResolveStore`'s summary says FULLEST is "the fullest material store"; with currencies off (the default)
  it is the fullest resource. `FullestStore`'s class summary has the same lag.
- `CashPayout` documents `CASH ATTUNED 100 INTO harden`; ATTUNED is the pre-2026-11-19 spelling.
- CADENCE_TIMING_2026-11-15.md describes the timing as `cadenceBundlesJson` fields; in the base catalog it now lives on
  GRANT lines, and only three cards keep a cadence bundle. Its "Open" note (the bot does not know `timing`) predates the
  bot reading GRANT timing (CARD_RULES_PLAN, option b).
- Status cards from the old status columns applied at a different strength than rule APPLY (CARD_RULES_PLAN "status
  strength"); enemy kits still use bundles, so the enemy side keeps the old strength.
