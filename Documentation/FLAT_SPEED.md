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

**AGI curve (2026-12-18, `agilityCurvePower`, on in `speed-v1` at 1.2):** when the power is above 0, heroes' AGI adds no
SPEED and instead multiplies the time by `(1 − AGI ÷ agilityCurveEnd)^power` (end 1000): 1.0 at AGI 0, 0 at 1000 (kept at
1 bp), each point worth less than the one before. At p 1.2: AGI 10 ×0.988, 50 ×0.940, 100 ×0.881, 200 ×0.765, 300 ×0.652,
500 ×0.435. Enemies are unaffected. Power 0 = the AGI brackets above.

After SPEED sets the time: AGI curve, Slow, critical miss (×2), Stagger and Haste multiply it. Combo chains price those times as before.

Enemies are `135 + action + bonuses`, then their type (archetype, identity, tempo, affixes, weapon) multiplies the time.
Type is not added to the sum because `EnemyIdentity.HitDamage` is calibrated to it: a flat +100 action would make a slow
enemy several times faster, not twice.

Code: `Combat/Calculators/FlatSpeed.cs` (arithmetic), `SpeedCalculator` (gathers sources), `ActionSpeedSystem` (schedules),
`Config/FlatSpeedConfig.cs` (knobs). `ONCHAINTABLES` writes `flatSpeed` and `flatAgilitySpeed` when it is on, plus `flatAgilityTimeBp` when the AGI curve is on.
