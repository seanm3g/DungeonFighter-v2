# Card text style (2026-11-30)

One grammar for every card description, so cards read the same way and every number in a card's rules is on the card.
Applies to the ground-up set. The shipped JSON (`GameData/CardSets/groundup-2026-11-29/Actions.json`) is the source of
truth since 2026-12-03; `python Scripts/lint-card-text.py` fails when a description is missing a value from its rules.

## Shape

- One effect per sentence. Sentences end with a period.
- Order: what always happens first, then conditional effects, then triggered effects.
- A conditional or triggered effect starts with its condition and a colon: `Close: Guard 2.`
- Every value is written out. No "more", "harder", "heavy", "big", "doubles".

## Effects

| Effect | Write | Example |
|---|---|---|
| Status on the foe / resource on you | `<Name> N` (the name says who gets it) | `Bleed 1.` `Guard 2.` `Temp HP 10.` |
| Several foes | `<Name> N on every foe` / `on a random foe` | `Burn 1 on every foe.` |
| Bonus on this swing | `+N% damage` / `+N% AMP` / `+N% speed` | `+30% damage.` |
| Scaling bonus | `+N% damage per <thing>` | `+10% damage per Guard.` `+10% damage per Bleed on the foe.` |
| Bonus on a later roll | `+N <bonus> on your next roll` / `next N rolls` / `next Payoff` / `the next card` | `+2 combo on your next 3 rolls.` |
| Ramping grant | list each step | `+1, +2, +3 combo on your next 3 rolls.` |
| Cash | `Cash <what> at N%` | `Cash the foe's Stagger at 100%.` |
| HP cost | `Pay N% max HP, then <effect>` | `Pay 5% max HP, then Acid 2.` |
| Heal | `Heal N% max HP` or `heal N HP` | `Kill: heal 10 HP.` |
| Replays | `replay your opener / finisher / Lead card / the next card` | `Link: replay the next card.` |

## Conditions and triggers (the part before the colon)

| Rule | Write |
|---|---|
| `IF SLOTSLEFT=0` / `IF SLOT=1` | `Close:` / `Lead:` |
| `ONCOMBO` (the roll links) | `Link:`, with a place `Link at Close:`, `Link from turn 4:` |
| `IF STEP>=n` | `Combo step n+:` |
| `IF TARGET HP<n` / `IF HP<n` | `Foe below n% HP:` / `Below n% HP:` |
| `IF <store>>=n` / `IF TARGET <status>>=n` | `With n+ Guard:` / `Foe with n+ Stagger:` |
| `IF PREFIX x` | `Armored foe:` |
| `ONCRITICAL` / `ONKILL` / `ONEACHHIT` / `ONFIRSTHIT` | `Crit:` / `Kill:` / `Each hit:` / `First hit:` |
| `ONAFTERMISS` / `ONEVEN` / `ONODD` | `After a miss:` / `Even roll:` / `Odd roll:` |
| `ONGAIN:x` / `ONSTATUSAPPLY:x` / `ONCASH` / `ONSELFCOST` | `When you gain X:` / `When you apply X:` / `When you cash:` / `When you pay HP:` |
| `ONCOMBOEND` | `When the chain ends:` |
| `ONCE` | `Once per fight:` |

## Upgrades

When a condition adds more of the same effect, write the total and `instead`, so both values are on the card:
`-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2` → `Bleed 1. Close: Bleed 3 instead.`
When it adds a different effect, or stacks on a bonus, write just the addition: `Focus 1. Close: Brittle 2.`

## Words

Statuses, resources and positions are capitalized (Bleed, Guard, Temp HP, Lead, Close, Payoff); roles are not (opener,
finisher). "Foe" for the target, "you" for the hero, "stack" for a status unit, "combo step" for chain depth.
