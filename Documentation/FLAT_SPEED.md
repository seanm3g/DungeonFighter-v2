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

After SPEED sets the time: Slow, critical miss (×2), Stagger and Haste multiply it. Combo chains price those times as before.

Enemies are `135 + action + bonuses`, then their type (archetype, identity, tempo, affixes, weapon) multiplies the time.
Type is not added to the sum because `EnemyIdentity.HitDamage` is calibrated to it: a flat +100 action would make a slow
enemy several times faster, not twice.

Code: `Combat/Calculators/FlatSpeed.cs` (arithmetic), `SpeedCalculator` (gathers sources), `ActionSpeedSystem` (schedules),
`Config/FlatSpeedConfig.cs` (knobs). `ONCHAINTABLES` writes `flatSpeed` and `flatAgilitySpeed` when it is on.
