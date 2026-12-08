using System;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// Damage and Defense scaling from turn-limited statuses (knobs in <see cref="CombatConfig"/>).
    /// Weaken / Focus change the holder's outgoing damage (Vulnerability folded into Expose, 2026-11-11);
    /// Harden / Expose add / remove Defense (in units of the DR constant K, so they matter at every level and
    /// Expose can push Defense below zero: the holder then takes extra damage).
    /// Stacks only count while their turns remain and are capped by <see cref="CombatConfig.StatusMaxStacks"/>.
    /// </summary>
    public static class StatusCombatModifiers
    {
        private static int ActiveStacks(int? stacks, int turns)
        {
            if (turns <= 0 || (stacks ?? 0) <= 0)
                return 0;
            int cap = GameConfiguration.Instance.Combat.StatusMaxStacks;
            return cap > 0 ? Math.Min(stacks!.Value, cap) : stacks!.Value;
        }

        /// <summary>Display only: multiplier on damage this actor deals (Weaken lowers it, Focus raises it). Combat uses <see cref="FocusIncreasedBp"/> and <see cref="WeakenBp"/>.</summary>
        public static double OutgoingDamageMultiplier(Actor? attacker)
        {
            if (attacker == null)
                return 1.0;
            var combat = GameConfiguration.Instance.Combat;
            double multiplier = 1.0;
            if (attacker.IsWeakened && attacker.WeakenTurns > 0)
                multiplier *= Math.Clamp(combat.StatusWeakenDamageMultiplier, 0.0, 1.0);
            multiplier *= 1.0 + ActiveStacks(attacker.FocusStacks, attacker.FocusTurns) * combat.StatusFocusDamagePerStack;
            return multiplier;
        }

        /// <summary>Focus as an INCREASED damage bonus in basis points: active stacks × per-stack bp.</summary>
        public static long FocusIncreasedBp(Actor? attacker)
        {
            if (attacker == null)
                return 0;
            return ActiveStacks(attacker.FocusStacks, attacker.FocusTurns)
                * FixedMath.ToBp(GameConfiguration.Instance.Combat.StatusFocusDamagePerStack);
        }

        /// <summary>Weaken as a reduction step in basis points (10,000 when not weakened).</summary>
        public static long WeakenBp(Actor? attacker)
        {
            if (attacker == null || !attacker.IsWeakened || attacker.WeakenTurns <= 0)
                return FixedMath.One;
            return FixedMath.ToBp(Math.Clamp(GameConfiguration.Instance.Combat.StatusWeakenDamageMultiplier, 0.0, 1.0));
        }

        /// <summary>
        /// Defense points from Harden / Fortify minus Expose, in whole rating points: K × Σ(stacks × per-stack bp) / 10,000,
        /// floored. <paramref name="kPoints"/> is the DR constant K.
        /// </summary>
        public static long DefenseBonusPoints(Actor? defender, long kPoints)
        {
            if (defender == null)
                return 0;
            var combat = GameConfiguration.Instance.Combat;
            long bp = ActiveStacks(defender.HardenStacks, defender.HardenTurns) * FixedMath.ToBp(combat.StatusHardenDefensePerStack)
                      + ActiveStacks(defender.FortifyStacks, defender.FortifyTurns) * FixedMath.ToBp(combat.StatusFortifyDefensePerStack)
                      - ActiveStacks(defender.ExposeStacks, defender.ExposeTurns) * FixedMath.ToBp(combat.StatusExposeDefensePerStack);
            return FixedMath.ApplyBp(kPoints, bp);
        }

        /// <summary>Defense added by Harden (and Fortify, when <see cref="CombatConfig.StatusFortifyDefensePerStack"/> is set) minus Defense removed by Expose, given the DR constant <paramref name="k"/>.</summary>
        public static double DefenseBonus(Actor? defender, double k)
        {
            if (defender == null)
                return 0.0;
            var combat = GameConfiguration.Instance.Combat;
            return k * (ActiveStacks(defender.HardenStacks, defender.HardenTurns) * combat.StatusHardenDefensePerStack
                        + ActiveStacks(defender.FortifyStacks, defender.FortifyTurns) * combat.StatusFortifyDefensePerStack
                        - ActiveStacks(defender.ExposeStacks, defender.ExposeTurns) * combat.StatusExposeDefensePerStack);
        }
    }
}
