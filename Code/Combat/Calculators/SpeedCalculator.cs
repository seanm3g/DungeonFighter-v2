using System;
using RPGGame.Items;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// Every swing-time input, resolved once. Combat, tooltips and item screens all read this so the numbers agree.
    /// <para>Swing seconds = max(floor, base × AGI factor × weapon factor × archetype × tempo).</para>
    /// </summary>
    public sealed class SpeedBreakdown
    {
        /// <summary>Fixed base attack time (<see cref="CombatConfig.BaseAttackTime"/>, 8s).</summary>
        public double BaseSeconds { get; init; }
        /// <summary>Agility used for the curve (effective AGI; enemy identity uses its reference AGI).</summary>
        public int Agility { get; init; }
        /// <summary>AGI curve × overflow: 1.0 at <see cref="CombatConfig.AgilityMin"/>, lower is faster.</summary>
        public double AgilityFactor { get; init; }
        /// <summary>Weapon catalog <c>attackSpeed</c> after spread and clamp (1.0 when unarmed).</summary>
        public double WeaponBaseFactor { get; init; }
        /// <summary>Weapon speed points: weapon tier bonus + gear <c>AttackSpeed</c> + WEAPON_SPEED actions.</summary>
        public double WeaponSpeedPoints { get; init; }
        /// <summary>Weapon base ÷ class/mod multipliers ÷ (1 + points × % per point). Lower is faster.</summary>
        public double WeaponFactor { get; init; }
        /// <summary>Enemy archetype / identity attack-time multiplier (1.0 for heroes).</summary>
        public double ArchetypeFactor { get; init; } = 1.0;
        /// <summary>Slow debuff time multiplier (1.0 when not slowed).</summary>
        public double SlowFactor { get; init; } = 1.0;
        /// <summary>Standing set-bonus speed % (animal ladder), applied as ÷ (1 + %).</summary>
        public double SetSpeedPercent { get; init; }
        /// <summary>Slow and set bonuses combined (the tempo layer on the swing).</summary>
        public double TempoFactor => SlowFactor / (1.0 + SetSpeedPercent / 100.0);
        /// <summary>True when the swing came from whole-number SPEED (<see cref="FlatSpeedConfig"/>); the fields below are then set.</summary>
        public bool IsFlat { get; init; }
        /// <summary>Whole-number SPEED: the starting number, then what each source adds.</summary>
        public int FlatBase { get; init; }
        public int FlatWeapon { get; init; }
        public int FlatAgility { get; init; }
        /// <summary>Set, rule, class and item-mod speed % read as SPEED (1% = 1).</summary>
        public double FlatBonus { get; init; }
        /// <summary>The sum before an action is added and before the limits.</summary>
        public double FlatTotal => FlatBase + FlatWeapon + FlatAgility + FlatSpeed.Points(WeaponSpeedPoints) + FlatBonus;
        /// <summary>AGI's swing-time multiplier when <see cref="FlatSpeed.AgilityCurve"/> is on (1.0 otherwise).</summary>
        public double FlatAgilityFactor { get; init; } = 1.0;
        /// <summary>Multiplies the time after SPEED sets it: Slow, an enemy's type, and the AGI curve.</summary>
        public double FlatTimeFactor => SlowFactor * ArchetypeFactor * FlatAgilityFactor;
        /// <summary>SPEED to show: the limited sum with Slow and enemy type folded in.</summary>
        public int DisplaySpeed => (int)Math.Max(1, Math.Round(FlatSpeed.Clamp(FlatTotal) / Math.Max(0.0001, FlatTimeFactor)));
        /// <summary>Swing before the floor, in whole ticks (100 per second, floored).</summary>
        public long RawTicks { get => _rawTicks; init => _rawTicks = value; }
        /// <summary>Minimum swing in whole ticks.</summary>
        public long FloorTicks { get => _floorTicks; init => _floorTicks = value; }
        /// <summary>The swing: max(floor, raw), in ticks. This is what combat schedules.</summary>
        public long FinalTicks => Math.Max(FloorTicks, RawTicks);
        /// <summary>Swing before the floor, in seconds (display; set from seconds floors to ticks).</summary>
        public double RawSeconds { get => RPGGame.Combat.FixedMath.TicksToSeconds(RawTicks); init => RawTicks = RPGGame.Combat.FixedMath.ToTicks(value); }
        public double FloorSeconds { get => RPGGame.Combat.FixedMath.TicksToSeconds(FloorTicks); init => FloorTicks = RPGGame.Combat.FixedMath.ToTicks(value); }
        public double FinalSeconds => RPGGame.Combat.FixedMath.TicksToSeconds(FinalTicks);

        internal SpeedBreakdown WithTicks(long raw, long floor)
        {
            var copy = (SpeedBreakdown)MemberwiseClone();
            copy._rawTicks = raw;
            copy._floorTicks = floor;
            return copy;
        }
        private long _rawTicks;
        private long _floorTicks;
    }

    /// <summary>
    /// Attack time in seconds. Core ingredients are fixed base time, agility and weapon speed;
    /// slow and set bonuses form a tempo layer on top. Per-action length and SPEED_MOD apply in <see cref="ActionSpeedSystem"/>.
    /// </summary>
    public static class SpeedCalculator
    {
        /// <summary>
        /// Weapon sheet <c>attackSpeed</c> / <see cref="WeaponItem.BaseAttackSpeed"/>: 1 = baseline cadence;
        /// values above 1 lengthen swing spacing (slower); below 1 shorten it (faster).
        /// </summary>
        public static double GetWeaponAttackTimeMultiplier(WeaponItem w)
        {
            double m = w.BaseAttackSpeed;
            if (m <= 0 || double.IsNaN(m) || double.IsInfinity(m))
                m = 1.0;
            var combat = GameConfiguration.Instance.Combat;
            m = 1.0 + (m - 1.0) * Math.Max(0.0, combat.WeaponSpeedSpread);
            double clampMin = combat.WeaponAttackTimeClampMin > 0 ? combat.WeaponAttackTimeClampMin : 0.5;
            double clampMax = combat.WeaponAttackTimeClampMax > clampMin ? combat.WeaponAttackTimeClampMax : 1.5;
            return Math.Max(clampMin, Math.Min(clampMax, m));
        }

        /// <summary>Time divisor for weapon speed points: 1 + points × % per point (floored at 0.1 for negative points).</summary>
        public static double GetWeaponSpeedPointDivisor(double points)
        {
            double pct = GameConfiguration.Instance.Combat.GetWeaponSpeedPercentPerPoint();
            return Math.Max(0.1, 1.0 + points * pct / 100.0);
        }

        /// <summary>
        /// The weapon on its own (no wielder): catalog speed ÷ its own speed points. Used by item screens and value models.
        /// </summary>
        public static double GetWeaponItemTimeFactor(WeaponItem w)
        {
            double points = EquipmentBonusCalculator.GetItemWeaponSpeedPoints(w);
            if (FlatSpeed.Enabled)
                return FlatSpeed.Ticks(FlatSpeed.Clamp(FlatSpeed.Base + FlatSpeed.Weapon(w) + FlatSpeed.Points(points)))
                    / (double)FlatSpeed.Ticks(FlatSpeed.Clamp(FlatSpeed.Base + FlatSpeed.Weapon(null)));
            return GetWeaponAttackTimeMultiplier(w) / GetWeaponSpeedPointDivisor(points);
        }

        /// <summary>An actor's speed as shown: "7.19s", or "139 (7.19s)" under whole-number SPEED.</summary>
        public static string FormatActorSpeed(Character actor)
        {
            // Enemy hides Character.GetTotalAttackSpeed (lab dummies), so match it first.
            double seconds = actor is Enemy e ? e.GetTotalAttackSpeed() : actor.GetTotalAttackSpeed();
            string time = seconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "s";
            return FlatSpeed.Enabled ? $"{GetBreakdown(actor).DisplaySpeed} ({time})" : time;
        }

        /// <summary>A weapon's speed as shown: "0.93×", or "+32" under whole-number SPEED.</summary>
        public static string FormatWeaponSpeed(WeaponItem w) => FlatSpeed.Enabled
            ? FlatSpeed.Signed(GetWeaponItemSpeed(w))
            : w.GetTotalAttackSpeed().ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "×";

        /// <summary>The SPEED <paramref name="w"/> adds: its own plus its weapon speed points.</summary>
        public static int GetWeaponItemSpeed(WeaponItem w) =>
            (int)Math.Round(FlatSpeed.Weapon(w) + FlatSpeed.Points(EquipmentBonusCalculator.GetItemWeaponSpeedPoints(w)));

        /// <summary>
        /// One action in ticks under whole-number SPEED: SPEED takes the action's own plus <paramref name="speedPercent"/>
        /// (1% = 1), is limited once, then Slow and enemy type scale the time. Critical misses, Stagger and Haste are the caller's.
        /// </summary>
        public static long FlatActionTicks(Actor actor, double length, double speedPercent)
        {
            if (length <= 0)
                return 0;
            return FlatActionTicksAt(GetBreakdown(actor), FlatSpeed.Action(length) + speedPercent);
        }

        /// <summary><see cref="FlatActionTicks"/> for an action SPEED that already holds every modifier.</summary>
        public static long FlatActionTicksAt(SpeedBreakdown b, double actionSpeed) =>
            Math.Max(FlatSpeed.FloorTicks, FlatSpeed.Ticks(FlatSpeed.Clamp(b.FlatTotal + actionSpeed), b.FlatTimeFactor));

        /// <summary>Fills in the time for a whole-number SPEED breakdown.</summary>
        private static SpeedBreakdown Flat(int agility, int baseSpeed, int weapon, int agi, double points, double bonus, double slow, double type, double agiTime = 1.0)
        {
            var b = new SpeedBreakdown
            {
                IsFlat = true,
                BaseSeconds = FixedMath.TicksToSeconds(FlatSpeed.Ticks(baseSpeed)),
                Agility = agility,
                AgilityFactor = agiTime,
                FlatAgilityFactor = agiTime,
                WeaponBaseFactor = 1.0,
                WeaponFactor = 1.0,
                FlatBase = baseSpeed,
                FlatWeapon = weapon,
                FlatAgility = agi,
                FlatBonus = bonus,
                WeaponSpeedPoints = points,
                SlowFactor = slow,
                ArchetypeFactor = type,
                SetSpeedPercent = 0
            };
            // The sum is limited below only: SPEED past the top shows as a raw time under the floor (overflow damage).
            long raw = FlatSpeed.Ticks(Math.Max(FlatSpeed.Clamp(b.FlatTotal), (long)Math.Floor(b.FlatTotal + 1e-6)), b.FlatTimeFactor);
            return b.WithTicks(raw, FlatSpeed.FloorTicks);
        }

        /// <summary>
        /// Agility time multiplier: <see cref="CombatConfig.AgilityMinSpeedMultiplier"/> at <see cref="CombatConfig.AgilityMin"/>
        /// down to <see cref="CombatConfig.AgilityMaxSpeedMultiplier"/> at <see cref="CombatConfig.AgilityMax"/>, shaped by
        /// <see cref="CombatConfig.AgilitySpeedCurveExponent"/>.
        /// </summary>
        public static double GetAgilitySpeedMultiplier(int agility)
        {
            var combat = GameConfiguration.Instance.Combat;
            int agilityMin = combat.AgilityMin;
            int agilityMax = combat.AgilityMax;
            agility = Math.Max(agilityMin, Math.Min(agilityMax, agility));
            double agilityRange = agilityMax - agilityMin;
            double normalizedProgress = agilityRange > 0 ? (agility - agilityMin) / agilityRange : 0.0;
            double exponent = combat.AgilitySpeedCurveExponent > 0 ? combat.AgilitySpeedCurveExponent : 0.5;
            double curvedProgress = Math.Pow(normalizedProgress, exponent);
            return combat.AgilityMinSpeedMultiplier + (combat.AgilityMaxSpeedMultiplier - combat.AgilityMinSpeedMultiplier) * curvedProgress;
        }

        /// <summary>
        /// Calculates attack speed for any Actor (shared logic)
        /// </summary>
        /// <param name="actor">The Actor to calculate attack speed for</param>
        /// <returns>Attack speed in seconds</returns>
        public static double CalculateAttackSpeed(Actor actor) => GetBreakdown(actor).FinalSeconds;

        /// <summary>
        /// Overflow damage multiplier for a hero whose raw swing is faster than <see cref="CombatConfig.MinimumAttackTime"/>:
        /// 1 + <see cref="CombatConfig.SpeedOverflowDamageEfficiency"/> × (minimum / raw − 1). 1.0 when off, for enemies,
        /// or when the swing is above the floor.
        /// </summary>
        public static double GetSpeedOverflowDamageMultiplier(Actor actor)
        {
            var combat = GameConfiguration.Instance.Combat;
            if (actor is not Character || actor is Enemy || combat.SpeedOverflowDamageEfficiency <= 0)
                return 1.0;
            var b = GetBreakdown(actor);
            double raw = b.RawSeconds;
            if (raw <= 0 || raw >= b.FloorSeconds)
                return 1.0;
            return 1.0 + combat.SpeedOverflowDamageEfficiency * (b.FloorSeconds / raw - 1.0);
        }

        /// <summary>
        /// Swing for <paramref name="hero"/> as if wielding <paramref name="weapon"/> instead of the equipped one
        /// (null = unarmed). Item screens use this to show a weapon as seconds for the current character.
        /// </summary>
        public static SpeedBreakdown GetBreakdownWithWeapon(Character hero, WeaponItem? weapon)
        {
            var combat = GameConfiguration.Instance.Combat;
            return HeroBreakdown(hero, combat.BaseAttackTime, Math.Max(0.01, combat.MinimumAttackTime), weapon, overrideWeapon: true);
        }

        /// <summary>
        /// <paramref name="hero"/>'s swing with <paramref name="item"/> worn (swapped into its slot when it is not)
        /// and the same swing without that item's weapon speed points. Both are floored seconds; null when the item has none.
        /// </summary>
        public static (double WithoutSeconds, double WithSeconds)? GetItemSpeedPointSwing(Character hero, Item item)
        {
            double p = EquipmentBonusCalculator.GetItemWeaponSpeedPoints(item);
            if (hero == null || Math.Abs(p) < 1e-9)
                return null;

            SpeedBreakdown b;
            if (item is WeaponItem w)
                b = GetBreakdownWithWeapon(hero, w);
            else
            {
                b = GetBreakdown(hero);
                Item? replaced = item switch
                {
                    HeadItem => hero.Head,
                    ChestItem => hero.Body,
                    LegsItem => hero.Legs,
                    FeetItem => hero.Feet,
                    _ => null
                };
                bool worn = ReferenceEquals(item, hero.Head) || ReferenceEquals(item, hero.Body) ||
                            ReferenceEquals(item, hero.Legs) || ReferenceEquals(item, hero.Feet);
                if (!worn)
                {
                    double swapped = b.WeaponSpeedPoints + p - EquipmentBonusCalculator.GetItemWeaponSpeedPoints(replaced!);
                    b = Rescale(b, b.WeaponSpeedPoints, swapped);
                }
            }

            var without = Rescale(b, b.WeaponSpeedPoints, b.WeaponSpeedPoints - p);
            return (without.FinalSeconds, b.FinalSeconds);
        }

        /// <summary>Same breakdown with weapon speed points moved from <paramref name="from"/> to <paramref name="to"/>.</summary>
        private static SpeedBreakdown Rescale(SpeedBreakdown b, double from, double to)
        {
            if (b.IsFlat)
                return Flat(b.Agility, b.FlatBase, b.FlatWeapon, b.FlatAgility, to, b.FlatBonus, b.SlowFactor, b.ArchetypeFactor, b.FlatAgilityFactor);
            double ratio = GetWeaponSpeedPointDivisor(from) / GetWeaponSpeedPointDivisor(to);
            return new SpeedBreakdown
            {
                BaseSeconds = b.BaseSeconds,
                Agility = b.Agility,
                AgilityFactor = b.AgilityFactor,
                WeaponBaseFactor = b.WeaponBaseFactor,
                WeaponSpeedPoints = to,
                WeaponFactor = b.WeaponFactor * ratio,
                ArchetypeFactor = b.ArchetypeFactor,
                SlowFactor = b.SlowFactor,
                SetSpeedPercent = b.SetSpeedPercent,
                RawSeconds = Math.Max(0.001, b.RawSeconds * ratio),
                FloorSeconds = b.FloorSeconds
            };
        }

        /// <summary>
        /// The swing in whole ticks (Codex 11-onchain/integer-math.md). Each factor is a function of the build only, so it
        /// becomes basis points once (a port precomputes the AGI curve as a table); then
        /// <code>
        /// ticks = floor( base ticks × AGI × WEAPON × SLOW × 10,000 / (10,000 + SPEED bp) )
        /// </code>
        /// where SPEED sums every "+X% speed" bonus (set bonuses and WHILE -> SPEED lines) in one bucket. The accumulator
        /// truncates at 1/10,000 of a tick; one floor at the end.
        /// </summary>
        public static long SwingTicks(double baseSeconds, double agilityFactor, double weaponFactor, double slowFactor, double setSpeedPct, double ruleSpeedPct)
        {
            long speedBp = Math.Max(-RPGGame.Combat.FixedMath.One / 2,
                RPGGame.Combat.FixedMath.PctToBp(setSpeedPct) + RPGGame.Combat.FixedMath.PctToBp(ruleSpeedPct));
            var acc = RPGGame.Combat.FixedMath.Acc.Of(RPGGame.Combat.FixedMath.ToTicks(baseSeconds))
                .Mul(RPGGame.Combat.FixedMath.ToBp(agilityFactor))
                .Mul(RPGGame.Combat.FixedMath.ToBp(weaponFactor))
                .Mul(RPGGame.Combat.FixedMath.ToBp(slowFactor))
                .Div(RPGGame.Combat.FixedMath.One + speedBp);
            return acc.Whole;
        }

        /// <summary>Resolves every swing-time input for <paramref name="actor"/>.</summary>
        public static SpeedBreakdown GetBreakdown(Actor actor)
        {
            var combat = GameConfiguration.Instance.Combat;
            double baseSeconds = combat.BaseAttackTime;
            double floor = Math.Max(0.01, combat.MinimumAttackTime);

            // Enemy : Character, so enemies must be matched first or the archetype branch never runs.
            if (actor is Enemy enemy)
                return EnemyBreakdown(enemy, baseSeconds, floor);
            if (actor is Character hero)
                return HeroBreakdown(hero, baseSeconds, floor, null, overrideWeapon: false);

            return new SpeedBreakdown
            {
                BaseSeconds = baseSeconds,
                AgilityFactor = 1.0,
                WeaponBaseFactor = 1.0,
                WeaponFactor = 1.0,
                RawSeconds = baseSeconds,
                FloorSeconds = floor
            };
        }

        /// <summary>
        /// Hero AGI as the speed curve counts it: above <see cref="CombatConfig.HeroAgilitySpeedSoftCap"/> only
        /// <see cref="CombatConfig.HeroAgilitySpeedOverCapEfficiency"/> of each point counts. Unchanged when the cap is off.
        /// </summary>
        public static int GetHeroSpeedAgility(int agility, int uncappedAgility = 0)
        {
            var combat = GameConfiguration.Instance.Combat;
            int cap = combat.HeroAgilitySpeedSoftCap;
            int exempt = combat.HeroAgilitySoftCapExemptsSets ? Math.Clamp(uncappedAgility, 0, Math.Max(0, agility)) : 0;
            int capped = agility - exempt;
            if (cap <= 0 || capped <= cap)
                return agility;
            double share = Math.Clamp(combat.HeroAgilitySpeedOverCapEfficiency, 0.0, 1.0);
            return cap + RPGGame.Combat.FixedMath.Times(capped - cap, share) + exempt;
        }

        private static SpeedBreakdown HeroBreakdown(Character hero, double baseSeconds, double floor, WeaponItem? weaponOverride, bool overrideWeapon)
        {
            var combat = GameConfiguration.Instance.Combat;

            // Agility: curve, then overflow past the max keeps making the raw swing faster (feeds overflow damage).
            int agi = GetHeroSpeedAgility(hero.GetEffectiveAgility(), MaterialSetController.GetSetAndConvertAgility(hero));
            double agilityFactor = GetAgilitySpeedMultiplier(agi);
            double perPoint = combat.AgilityOverflowSpeedPerPoint;
            if (perPoint > 0 && agi > combat.AgilityMax)
                agilityFactor /= 1.0 + (agi - combat.AgilityMax) * perPoint;

            // Weapon: catalog speed ÷ weapon-type class multiplier ÷ item speed mods ÷ weapon speed points
            // (points from every equipped item + WEAPON_SPEED actions).
            double weaponBase = 1.0;
            double points = hero.GetEquipmentAttackSpeedBonus() + hero.Effects.ConsumedWeaponSpeedFlat;
            WeaponItem? wielded = hero.Weapon as WeaponItem;
            if (overrideWeapon)
            {
                if (wielded != null)
                    points -= EquipmentBonusCalculator.GetItemWeaponSpeedPoints(wielded);
                wielded = weaponOverride;
                if (wielded != null)
                    points += EquipmentBonusCalculator.GetItemWeaponSpeedPoints(wielded);
            }
            double classSpeed = 1.0;
            if (wielded is WeaponItem w)
            {
                weaponBase = GetWeaponAttackTimeMultiplier(w);
                double cs = ClassBalanceHelper.GetSpeedMultiplier(w.WeaponType);
                if (cs > 0)
                    classSpeed = cs;
            }
            double modSpeed = Math.Max(0.0001, hero.GetModificationSpeedMultiplier());
            double weaponFactor = weaponBase / classSpeed / modSpeed / GetWeaponSpeedPointDivisor(points);

            if (FlatSpeed.Enabled)
            {
                // Every AGI point counts (no soft cap): the brackets do the fading.
                int fullAgi = hero.GetEffectiveAgility();
                double bonus = (classSpeed - 1.0) * 100.0 + (modSpeed - 1.0) * 100.0
                    + Math.Max(0, AnimalSetController.GetGeneralSpeedPct(hero) + AnimalSetController.GetTaxonSpeedPct(hero)
                        + MaterialSetController.GetSetSpeedPercent(hero))
                    + Math.Max(-50, CrossWires.Passive(hero, "SPEED"));
                // AGI curve on: AGI multiplies the time instead of adding SPEED.
                bool curve = FlatSpeed.AgilityCurve;
                return Flat(fullAgi, FlatSpeed.Base, FlatSpeed.Weapon(wielded), curve ? 0 : FlatSpeed.Agility(fullAgi), points, bonus,
                    hero.SlowTurns > 0 ? 1.0 / Math.Max(0.1, hero.SlowMultiplier) : 1.0, 1.0,
                    curve ? FlatSpeed.AgilityTime(fullAgi) : 1.0);
            }

            // Tempo: slow debuff and standing set-bonus speed %.
            double slowFactor = hero.SlowTurns > 0 ? 1.0 / Math.Max(0.1, hero.SlowMultiplier) : 1.0;
            double setPct = Math.Max(0, AnimalSetController.GetGeneralSpeedPct(hero) + AnimalSetController.GetTaxonSpeedPct(hero)
                + MaterialSetController.GetSetSpeedPercent(hero));

            // Item / skill rules: WHILE -> SPEED ±n% (+ = faster), floored at -50%.
            double ruleSpeed = Math.Max(-50, CrossWires.Passive(hero, "SPEED"));
            long rawTicks = SwingTicks(baseSeconds, agilityFactor, weaponFactor, slowFactor, setPct + 0, ruleSpeed);
            return new SpeedBreakdown
            {
                BaseSeconds = baseSeconds,
                Agility = agi,
                AgilityFactor = agilityFactor,
                WeaponBaseFactor = weaponBase,
                WeaponSpeedPoints = points,
                WeaponFactor = weaponFactor,
                SlowFactor = slowFactor,
                SetSpeedPercent = setPct,
                RawTicks = Math.Max(1, rawTicks),
                FloorSeconds = floor
            };
        }

        private static SpeedBreakdown EnemyBreakdown(Enemy enemy, double baseSeconds, double floor)
        {
            // Base speed = an L1 hero's (2026-12-14): the hero's starting AGI, flat with level. Tempo, archetype and identity
            // shape still make an enemy faster or slower than that base.
            int agi = GameConfiguration.Instance.Attributes.PlayerBaseAttributes?.Agility ?? 0;
            double agilityFactor = GetAgilitySpeedMultiplier(agi);

            double weaponBase = enemy.Weapon is WeaponItem w ? GetWeaponAttackTimeMultiplier(w) : 1.0;
            double points = enemy.Effects.ConsumedWeaponSpeedFlat;
            double weaponFactor = weaponBase / GetWeaponSpeedPointDivisor(points);

            double archetype = (enemy.Identity?.AttackTime
                ?? ArchetypeManager.GetArchetypeAttackTimeMultiplier(enemy.AttackProfile))
                * EnemyAffixRuntime.AttackTimeMultiplier(enemy); // region speed affix (Windswept)
            double slowFactor = enemy.SlowTurns > 0 ? 1.0 / Math.Max(0.1, enemy.SlowMultiplier) : 1.0;

            // combat.enemyAttackTimeMultiplier is no longer applied (2026-12-14): enemies start from the L1 hero's swing.
            // Written enemy lines: WHILE -> SPEED ±n% (+ = faster), floored at -50% (2026-11-28).
            double ruleSpeed = Math.Max(-50, CrossWires.Passive(enemy, "SPEED"));
            if (FlatSpeed.Enabled)
            {
                // A lab dummy's authored swing time is its whole SPEED. Other enemies: the type (and the weapon's own speed)
                // scales the time, because enemy hit size is calibrated to it (EnemyIdentity.HitDamage).
                bool direct = enemy.UsesDirectCombatStats();
                return Flat(agi, direct ? FlatSpeed.FromSeconds(enemy.AttackSpeed) : FlatSpeed.EnemyBase, 0, 0,
                    direct ? 0 : points, direct ? 0 : ruleSpeed, direct ? 1.0 : slowFactor, direct ? 1.0 : weaponBase * archetype);
            }
            long rawTicks = SwingTicks(baseSeconds, agilityFactor, weaponFactor * archetype, slowFactor, 0, ruleSpeed);
            return new SpeedBreakdown
            {
                BaseSeconds = baseSeconds,
                Agility = agi,
                AgilityFactor = agilityFactor,
                WeaponBaseFactor = weaponBase,
                WeaponSpeedPoints = points,
                WeaponFactor = weaponFactor,
                ArchetypeFactor = archetype,
                SlowFactor = slowFactor,
                RawTicks = Math.Max(1, rawTicks),
                FloorSeconds = floor
            };
        }
    }
}
