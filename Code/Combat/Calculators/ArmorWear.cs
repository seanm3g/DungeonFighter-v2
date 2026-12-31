using System;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// Armor wears down as it works (2026-12-16): a swing whose damage armor reduced costs the defender 10% of the reduced
    /// damage in armor (rounded down, at least 1). The loss lasts for the dungeon (<see cref="Character.ClearDungeonRunTempEffects"/>)
    /// or, for an enemy, its life. It stops at 0: only Expose and Acid push armor negative. Damage that skips armor
    /// (Pierce, damage over time, rule damage) and warded hits wear nothing. There is no cap per hit, by design.
    /// Armor gained for the fight (guard) wears first, and that part of the loss ends with the fight (user 2026-12-30).
    /// </summary>
    public static class ArmorWear
    {
        public const int PercentOfReduced = 10;

        /// <summary>Armor one swing costs for <paramref name="reduced"/> damage removed by armor.</summary>
        public static int LossFor(int reduced) => reduced <= 0 ? 0 : Math.Max(1, reduced * PercentOfReduced / 100);

        /// <summary>
        /// Live swings only: wears <paramref name="target"/>'s armor for the whole swing's <paramref name="reduced"/> damage
        /// (a multi-hit passes the sum of its hits). Returns the armor lost.
        /// </summary>
        public static int Apply(Actor? target, int reduced)
        {
            if (target is not Character defender)
                return 0;
            // Braced (Skull Splitter, BarbarianKit): wear is doubled until the hero's next turn.
            int loss = Take(defender, LossFor(reduced) * BarbarianKit.WearMultiplier(defender));
            defender.LastHitArmorLost = loss;
            return loss;
        }

        /// <summary>Takes up to <paramref name="amount"/> armor, never below 0: fight armor first, the rest as dungeon wear.</summary>
        internal static int Take(Character defender, int amount)
        {
            int loss = Math.Min(amount, Math.Max(0, defender.GetMaxArmor()));
            defender.ArmorWear += loss - Stores.Spend(defender, BarbarianKit.Guard, loss);
            return loss;
        }
    }
}
