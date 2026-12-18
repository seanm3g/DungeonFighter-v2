# Whole-number SPEED (2026-12-15)

Higher is faster, and every source adds to one sum. Switched on by `combat.flatSpeed.enabled`; patch `speed-v1` (base
`plan-v1`) turns it on. Patches without it keep the multiplied seconds formula.

```
SPEED   = 100 + weapon + AGI + action + bonuses      (25 to 500)
seconds = 1000 / SPEED
```

| Source | SPEED |
|---|---|
| Weapon | `100 × 1.28 ÷ time multiplier − 90`, rounded, +10 to +100. 1.28 is the slowest weapon (1.4) after `weaponSpeedSpread`. Unarmed +35 |
| AGI | 0.6 per point from 10 to 50, 0.4 to 100, 0.25 to 200, then 0.15; rounded down. No soft cap |
| Action | `100 ÷ length − 100`, rounded: 0.8 = +25, 1.5 = −33 |
| Weapon speed points | +10 each |
| Set, rule, mod and SPEED_MOD % | +1% = +1 |

**AGI curve (2026-12-18, `agilityCurvePower`, on in `speed-v1` at 1.2):** when the power is above 0, AGI's SPEED is
`agilityCurveMaxSpeed × (1 − (1 − AGI ÷ agilityCurveEnd)^power)`, floored (max 200, end 1000). The left-over share runs 1 at
AGI 0 to 0 at 1000, so each point gives less than the one before and nothing past 1000. At p 1.2: AGI 10 +2, 50 +11,
100 +23, 200 +46, 300 +69, 500 +112, 700 +152, 1000 +200. Power 0 = the brackets above.

After SPEED sets the time: Slow, critical miss (×2), Stagger and Haste multiply it. Combo chains price those times as before.

Enemies are `135 + action + bonuses`, then their type (archetype, identity, tempo, affixes, weapon) multiplies the time.
Type is not added to the sum because `EnemyIdentity.HitDamage` is calibrated to it: a flat +100 action would make a slow
enemy several times faster, not twice.

Code: `Combat/Calculators/FlatSpeed.cs` (arithmetic), `SpeedCalculator` (gathers sources), `ActionSpeedSystem` (schedules),
`Config/FlatSpeedConfig.cs` (knobs). `ONCHAINTABLES` writes `flatSpeed` and `flatAgilitySpeed` when it is on (to AGI 1000 with the curve).
