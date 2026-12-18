using System;
using System.Collections.Generic;
using System.Globalization;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// Result of the armor curve applied to one incoming hit.
    /// </summary>
    public readonly struct HeroMitigationResult
    {
        public double BlockPercent { get; init; }
        public double ActionMult { get; init; }
        public double EffectiveDefense { get; init; }
        public double K { get; init; }
        public double DrPercent { get; init; }
        public int Rating { get; init; }
        public int Remaining { get; init; }
        public int ReducedAmount { get; init; }
    }

    /// <summary>
    /// Signed armor for heroes and enemies (2026-12-16): remaining = incoming × (100 − percent) / 100.
    /// 10 armor = 10%, 100 = 50%, 1,000 = 100% (immune); negative armor mirrors it as extra damage (−1,000 = double).
    /// effective = rating × stance + status armor. Stance and Pierce only change positive armor.
    /// Tick 0 of an incoming multi-hit uses the standing stance; later ticks use 1.0×. A live hit then resets standing
    /// to 100% and wears the armor down (<see cref="ArmorWear"/>).
    /// </summary>
    public static class ClassDefenseCalculator
    {
        /// <summary>Most armor a multiplier (stance, ARMOR n%) can reach: immunity needs the full rating without them.</summary>
        public const int MultiplierArmorCap = 999;

        /// <summary>
        /// Armor needed for 1%, 2%, … 100% (index 0 = 1%) at K = 100. From y = 8^log10(armor), reduction = 7y / (6y + 512),
        /// rounded up to a whole percent; 99% holds until 1,000. A table keeps every machine on the same whole numbers.
        /// </summary>
        private static readonly int[] PercentThresholds =
        {
            1, 1, 2, 3, 4, 5, 6, 7, 8, 9,
            11, 12, 13, 14, 16, 17, 18, 20, 21, 23,
            25, 26, 28, 30, 31, 33, 35, 37, 39, 41,
            43, 45, 47, 50, 52, 54, 57, 59, 62, 65,
            67, 70, 73, 76, 79, 83, 86, 89, 93, 97,
            101, 104, 109, 113, 117, 122, 126, 131, 136, 142,
            147, 153, 159, 165, 171, 178, 185, 192, 200, 208,
            216, 225, 234, 243, 254, 264, 275, 287, 300, 313,
            327, 342, 357, 374, 392, 411, 431, 453, 477, 502,
            529, 559, 591, 626, 665, 707, 754, 805, 863, 1000
        };

        public static IReadOnlyList<int> ArmorForPercent => PercentThresholds;

        public const double DefaultArmorReductionK = 100.0;

        public static double GetBlockPercent(Character? hero) =>
            StandingBlock.ClampMultiplier(hero?.StandingBlockPercent ?? StandingBlock.DefaultBlockPercent);

        /// <summary>Armor rating (gear and rules, or enemy Armor, after wear, strip and acid), before stance. Can be negative.</summary>
        public static int GetBaseDefenseRating(Character? defender) =>
            defender == null ? 0 : defender.GetMaxArmor();

        /// <summary>Live panel armor: rating × stance (100% = base).</summary>
        public static int GetDisplayedDefense(Character? defender) =>
            (int)ApplyStance(GetBaseDefenseRating(defender), GetBlockPercent(defender));

        /// <summary>Panel text: <c>42/50</c> while hits have worn the armor down, else <c>50</c>.</summary>
        public static string FormatArmor(Character? defender)
        {
            int now = GetDisplayedDefense(defender);
            return defender != null && defender.ArmorWear > 0
                ? $"{now}/{defender.Health.GetFullArmor()}"
                : now.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Stance on a rating: only positive armor changes, and a multiplier alone never reaches immunity.</summary>
        public static long ApplyStance(long rating, double multiplier)
        {
            if (rating <= 0)
                return rating;
            long scaled = FixedMath.ApplyBp(rating, FixedMath.ToBp(multiplier));
            return scaled > rating ? Math.Max(rating, Math.Min(scaled, MultiplierCap())) : scaled;
        }

        /// <summary><see cref="MultiplierArmorCap"/> at the current K.</summary>
        public static long MultiplierCap() => GetKPoints() * 10 - 1;

        /// <summary>K: the armor that gives 50% (Combat.ArmorReductionFactor, default 100). The curve stretches with it: 10 × K = immune.</summary>
        public static double GetK()
        {
            double k = GameConfiguration.Instance?.Combat?.ArmorReductionFactor ?? DefaultArmorReductionK;
            if (k <= 0)
                return DefaultArmorReductionK;
            return k;
        }

        public static double ResolveActionMult(Character hero, int mitigationHitIndex)
        {
            if (mitigationHitIndex > 0)
                return StandingBlock.DefaultBlockPercent;
            return GetBlockPercent(hero);
        }

        /// <summary>
        /// Armor reduction for a Character (hero or enemy). Pierce ignores positive armor; negative armor still counts.
        /// <paramref name="mitigationHitIndex"/> 0 uses the standing stance; later ticks use 1.0×.
        /// Changes nothing (the live damage path calls <see cref="StandingBlock.ConsumeAfterHit"/> and <see cref="ArmorWear.Apply"/>).
        /// </summary>
        public static HeroMitigationResult ApplyIncoming(Character hero, int incoming, bool pierce, int mitigationHitIndex = 0)
        {
            // Integer math (Codex 11-onchain/integer-math.md):
            //   effective = stance(rating) + status armor      (pierce: only negative rating and negative status count)
            //   percent   = whole percent from the threshold table, sign of effective
            //   remaining = floor(incoming × (10,000 − percent × 100) / 10,000)
            int start = Math.Max(0, incoming);
            int rating = GetBaseDefenseRating(hero);
            long kPoints = GetKPoints();
            double actionMult = pierce ? 0.0 : ResolveActionMult(hero, mitigationHitIndex);
            long statusPoints = StatusCombatModifiers.DefenseBonusPoints(hero, kPoints);
            long effective = pierce
                ? Math.Min(0, rating) + Math.Min(0, statusPoints)
                : ApplyStance(rating, actionMult) + statusPoints;
            long drBp = ComputeDrBp(effective, kPoints);
            int remaining = (int)Math.Max(0, FixedMath.ApplyBp((long)start, FixedMath.One - drBp));

            return new HeroMitigationResult
            {
                BlockPercent = pierce ? 0.0 : GetBlockPercent(hero),
                ActionMult = actionMult,
                EffectiveDefense = effective,
                K = kPoints,
                DrPercent = FixedMath.FromBp(drBp),
                Rating = rating,
                Remaining = remaining,
                ReducedAmount = start - remaining
            };
        }

        /// <summary>K as whole armor points (combat.armorReductionFactor, default 100).</summary>
        public static long GetKPoints() => Math.Max(1, (long)Math.Round(GetK(), MidpointRounding.AwayFromZero));

        /// <summary>Reduction in basis points, always whole percents: −10,000 (double damage) to 10,000 (immune).</summary>
        public static long ComputeDrBp(long effective, long kPoints) =>
            ArmorPercent(effective, kPoints) * (FixedMath.One / 100);

        /// <summary>Whole percent of damage removed by <paramref name="effective"/> armor (negative = added).</summary>
        public static int ArmorPercent(long effective, long kPoints = 100)
        {
            if (effective == 0 || kPoints <= 0)
                return 0;
            long scaled = Math.Abs(effective) * 100;
            int lo = 0, hi = PercentThresholds.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (scaled >= PercentThresholds[mid] * kPoints) lo = mid + 1;
                else hi = mid;
            }
            return effective < 0 ? -lo : lo;
        }

        /// <summary>Sequence HUD DEFENSE: damage reduction percent only (e.g. <c>12%</c>).</summary>
        public static List<string> FormatHudLines(Character hero, bool pierce)
        {
            var mit = ApplyIncoming(hero, 100, pierce, mitigationHitIndex: 0);
            int drPts = (int)Math.Round(mit.DrPercent * 100.0, MidpointRounding.AwayFromZero);
            if (pierce)
                return new List<string> { "pierce", "0%" };
            return new List<string> { $"{drPts}%" };
        }

        /// <summary>Combat-log footer: damage reduction, then the armor this hit wore off.</summary>
        public static string FormatCombatFooter(Character hero, bool pierce)
        {
            // The hit already wore the armor, so read the reduction it was resolved with.
            int drPts = hero.LastHitArmorPercent
                ?? (int)Math.Round(ApplyIncoming(hero, 100, pierce, mitigationHitIndex: 0).DrPercent * 100.0, MidpointRounding.AwayFromZero);
            string text = $"reduction: {drPts}%";
            return hero.LastHitArmorLost > 0 ? $"{text}, armor -{hero.LastHitArmorLost}" : text;
        }

        public static string FormatDrLine(Character hero)
        {
            var mit = ApplyIncoming(hero, 100, pierce: false, mitigationHitIndex: 0);
            int drPts = (int)Math.Round(mit.DrPercent * 100.0, MidpointRounding.AwayFromZero);
            return $"DR {drPts}%";
        }

        public static string FormatKInvariant(double k) =>
            k.ToString("0.##", CultureInfo.InvariantCulture);

    }
}
