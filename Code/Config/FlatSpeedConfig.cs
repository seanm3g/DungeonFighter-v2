using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>One stretch of the AGI → SPEED line: every AGI point up to <see cref="UpTo"/> gives <see cref="PerPoint"/>.</summary>
    public class AgilitySpeedBracket
    {
        /// <summary>Last AGI this rate covers; 0 = no end.</summary>
        public int UpTo { get; set; }
        public double PerPoint { get; set; }
    }

    /// <summary>
    /// Whole-number SPEED (<c>combat.flatSpeed</c>, 2026-12-15): higher is faster and every source adds to one sum.
    /// <para>SPEED = Base + weapon + AGI + action + bonuses; seconds = <see cref="SecondsNumerator"/> ÷ SPEED.</para>
    /// Off by default: patches without it keep the multiplied seconds formula. Rules: Documentation/FLAT_SPEED.md.
    /// </summary>
    public class FlatSpeedConfig
    {
        public bool Enabled { get; set; }
        /// <summary>Hero SPEED before anything is added.</summary>
        public int Base { get; set; } = 100;
        /// <summary>Enemy SPEED before its type (archetype, identity, tempo, affixes) scales the time.</summary>
        public int EnemyBase { get; set; } = 135;
        /// <summary>Seconds one action takes at 1 SPEED: 1000 = 10s at 100.</summary>
        public int SecondsNumerator { get; set; } = 1000;
        public int Minimum { get; set; } = 25;
        public int Maximum { get; set; } = 500;

        /// <summary>SPEED with no weapon.</summary>
        public int Unarmed { get; set; } = 35;
        public int WeaponMinimum { get; set; } = 10;
        public int WeaponMaximum { get; set; } = 100;
        /// <summary>Catalog <c>attackSpeed</c> that gives <see cref="WeaponMinimum"/>: the slowest weapon.</summary>
        public double SlowestWeaponAttackSpeed { get; set; } = 1.4;
        /// <summary>SPEED per weapon speed point (gear <c>AttackSpeed</c>, tier bonus, WEAPON_SPEED actions).</summary>
        public double PerWeaponSpeedPoint { get; set; } = 10;

        /// <summary>
        /// AGI → SPEED curve (2026-12-18): when above 0, AGI gives <see cref="AgilityCurveMaxSpeed"/> × (1 − (1 − AGI ÷
        /// <see cref="AgilityCurveEnd"/>)^power) SPEED, floored. What is left, (1 − t)^power, runs 1 at AGI 0 to 0 at the end,
        /// so early points give the most and points at the end give nothing. 0 = use <see cref="AgilityBrackets"/>.
        /// </summary>
        public double AgilityCurvePower { get; set; }
        /// <summary>AGI where the curve gives its last SPEED.</summary>
        public int AgilityCurveEnd { get; set; } = 1000;
        /// <summary>SPEED the curve gives at <see cref="AgilityCurveEnd"/>.</summary>
        public int AgilityCurveMaxSpeed { get; set; } = 200;

        /// <summary>AGI that gives +0; points above it walk <see cref="AgilityBrackets"/>.</summary>
        public int AgilityStart { get; set; } = 10;
        /// <summary>Replaced whole by a patch that names it. Empty = <see cref="DefaultAgilityBrackets"/>.</summary>
        public List<AgilitySpeedBracket> AgilityBrackets { get; set; } = new();

        public static readonly IReadOnlyList<AgilitySpeedBracket> DefaultAgilityBrackets = new[]
        {
            new AgilitySpeedBracket { UpTo = 50, PerPoint = 0.6 },
            new AgilitySpeedBracket { UpTo = 100, PerPoint = 0.4 },
            new AgilitySpeedBracket { UpTo = 200, PerPoint = 0.25 },
            new AgilitySpeedBracket { UpTo = 0, PerPoint = 0.15 },
        };

        public IReadOnlyList<AgilitySpeedBracket> GetAgilityBrackets() =>
            AgilityBrackets is { Count: > 0 } ? AgilityBrackets : DefaultAgilityBrackets;
    }
}
