using System;
using System.Collections.Generic;

namespace RPGGame.Combat.Sequence
{
    /// <summary>
    /// Snapshot of one swing's damage formula for the sequence HUD (filled while damage is calculated).
    /// </summary>
    public sealed class CombatSequenceDamageTrace
    {
        public int BaseDamage { get; set; }

        /// <summary>Base before its floor: an enemy's level-curve BASE is fractional (e.g. 11.74); a hero's equals <see cref="BaseDamage"/>.</summary>
        public double ExactBaseDamage { get; set; }

        /// <summary>The formula's last bucket: "Repeat" (a hero retrigger's trim); empty and 1.0 when it doesn't apply.</summary>
        public string LastBucketLabel { get; set; } = "";
        public double LastBucketMultiplier { get; set; } = 1.0;
        /// <summary>Action multiplier including <see cref="NextActionDamageModPercent"/> (the product the damage used).</summary>
        public double ActionMultiplier { get; set; } = 1.0;

        /// <summary>The card's own damage % (e.g. 1.6 for a 160% card), the first factor of <see cref="ActionMultiplier"/>.</summary>
        public double CardMultiplier { get; set; } = 1.0;

        /// <summary>Consumed DAMAGE_MOD % this swing (the card's own SWING DAMAGE plus banked bonuses), folded into <see cref="ActionMultiplier"/>.</summary>
        public double NextActionDamageModPercent { get; set; }

        /// <summary>The INCREASED bucket's three parts, in % (they add: the bucket is 1 + their sum / 100).
        /// Card bonus: the swinging card's own SWING DAMAGE lines. Banked bonus: DAMAGE_MOD earlier cards, grants,
        /// statuses, skills and item SWING lines queued for this swing, plus a next-attack multiplier (Follow Through).
        /// Other: every passive "+X% damage" (items, skills, Focus, speed overflow, sets, charms).</summary>
        public double CardBonusPercent { get; set; }
        public double BankedBonusPercent { get; set; }
        public double OtherIncreasedPercent { get; set; }

        /// <summary><see cref="OtherIncreasedPercent"/> by source, in %: one entry per passive line (named by its item,
        /// skill, room or dungeon), plus Focus, Speed overflow, Animal set, Class charm, Enemy affixes, Pack scale.</summary>
        public List<(string Label, double Percent)> IncreasedParts { get; } = new();

        public double Amp { get; set; } = 1.0;
        public int ConvertFlat { get; set; }
        public int Raw { get; set; }
        public int Block { get; set; }
        public int Final { get; set; }
        public bool CritDamage { get; set; }

        /// <summary>Hero STR damage multiplier (1.0 for enemies / legacy flat mode).</summary>
        public double StrengthMultiplier { get; set; } = 1.0;

        /// <summary>Roll band that scaled damage: "crit" or empty (no other roll scales damage).</summary>
        public string RollBand { get; set; } = "";
        public double RollBandMultiplier { get; set; } = 1.0;

        /// <summary>Damage before the final floor, after every multiplier in <see cref="Calculators.DamageCalculator.CalculateRawDamage"/>.</summary>
        public double PreRoundTotal { get; set; }

        /// <summary>Raw damage after status/set outgoing and tag modifiers, before the target's armor.</summary>
        public int BeforeArmor { get; set; }

        /// <summary>Taken off <see cref="BeforeArmor"/> by the block store, before armor.</summary>
        public int Blocked { get; set; }
    }
}
