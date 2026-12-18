using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>
    /// Item scaling configuration
    /// </summary>
    public class ItemScalingConfig
    {
        public Dictionary<string, double> StartingWeaponDamage { get; set; } = new();
        public Dictionary<string, double> StartingWeaponSpeed { get; set; } = new();
        public Dictionary<string, TierRange> TierDamageRanges { get; set; } = new();
        public double GlobalDamageMultiplier { get; set; }
        public int WeaponDamagePerTier { get; set; }
        public int ArmorValuePerTier { get; set; }
        public double SpeedBonusPerTier { get; set; }
        public int MaxTier { get; set; }
        public double EnchantmentChance { get; set; }

        public void EnsureSanitizedWeaponScalingDefaults()
        {
            if (GlobalDamageMultiplier <= 0)
                GlobalDamageMultiplier = 1.0;
            if (WeaponDamagePerTier <= 0)
                WeaponDamagePerTier = 3;
            if (ArmorValuePerTier <= 0)
                ArmorValuePerTier = 2;
            if (MaxTier <= 0)
                MaxTier = 10;
            if (SpeedBonusPerTier <= 0)
                SpeedBonusPerTier = 0.05;
            if (EnchantmentChance < 0)
                EnchantmentChance = 0;
        }
    }

    /// <summary>
    /// Weapon scaling configuration
    /// </summary>
    public class WeaponScalingConfig
    {
        public StartingWeaponDamageConfig StartingWeaponDamage { get; set; } = new();
        public TierDamageRangesConfig TierDamageRanges { get; set; } = new();
        public double GlobalDamageMultiplier { get; set; }
        public string Description { get; set; } = "";

        public void EnsureSanitizedDefaults()
        {
            if (GlobalDamageMultiplier <= 0)
                GlobalDamageMultiplier = 1.0;
            StartingWeaponDamage ??= new StartingWeaponDamageConfig();
            StartingWeaponDamage.EnsureValidDefaults();
        }
    }

    /// <summary>
    /// Equipment scaling configuration
    /// </summary>
    public class EquipmentScalingConfig
    {
        public int WeaponDamagePerTier { get; set; }
        public int ArmorValuePerTier { get; set; }
        public double SpeedBonusPerTier { get; set; }
        public int MaxTier { get; set; }
        public double EnchantmentChance { get; set; }
        public string Description { get; set; } = "";

        /// <summary>
        /// Armor pieces: catalog armor × this before affixes (0 or less = 1.0, legacy).
        /// </summary>
        public double ArmorMultiplier { get; set; }

        /// <summary>Flat armor added to every armor piece before affixes, times its slot weight (0 = legacy).</summary>
        public double ArmorFlatPerPiece { get; set; }

        /// <summary>Armor per item level on every armor piece before affixes, times its slot weight (0 = legacy).</summary>
        public double ArmorPerItemLevel { get; set; }

        /// <summary>Armor per item tier above 1 on every armor piece before affixes, times its slot weight (0 = legacy).</summary>
        public double ArmorPerItemTier { get; set; }

        /// <summary>Extra armor per item level above <see cref="ArmorLateStartLevel"/> on every armor piece, times its slot weight (0 = off).</summary>
        public double ArmorLatePerItemLevel { get; set; }

        /// <summary>Item level after which <see cref="ArmorLatePerItemLevel"/> starts adding.</summary>
        public int ArmorLateStartLevel { get; set; } = 60;

        /// <summary>Slot weights for the flat and per-level armor (head / chest / legs / feet; missing = 1.0).</summary>
        public Dictionary<string, double> ArmorSlotWeights { get; set; } = new();

        /// <summary>
        /// Base armor for a piece: catalog × <see cref="ArmorMultiplier"/> + slot weight × (flat + per level × item level + per tier × (tier − 1) + late per level × levels above the late start).
        /// Read at armor-total time, so saved items follow the active patch.
        /// </summary>
        public int ScalePieceArmor(int catalogArmor, ItemType slot, int itemLevel, int itemTier = 1)
        {
            double mult = ArmorMultiplier > 0 ? ArmorMultiplier : 1.0;
            double extra = ArmorFlatPerPiece + ArmorPerItemLevel * System.Math.Max(1, itemLevel)
                + ArmorPerItemTier * System.Math.Max(0, itemTier - 1)
                + LateArmor(itemLevel);
            if (extra == 0 && mult == 1.0)
                return catalogArmor;
            return RPGGame.Combat.FixedMath.Times(catalogArmor, mult) + RPGGame.Combat.FixedMath.Units(SlotWeight(slot), extra);
        }

        private double LateArmor(int itemLevel) => ArmorLatePerItemLevel * System.Math.Max(0, itemLevel - ArmorLateStartLevel);

        /// <summary>The late-level part of <see cref="ScalePieceArmor"/> alone (saved items rolled before it existed).</summary>
        public int LatePieceArmor(ItemType slot, int itemLevel) =>
            RPGGame.Combat.FixedMath.Units(SlotWeight(slot), LateArmor(itemLevel));

        private double SlotWeight(ItemType slot)
        {
            string key = slot switch
            {
                ItemType.Head => "head",
                ItemType.Chest => "chest",
                ItemType.Legs => "legs",
                ItemType.Feet => "feet",
                _ => ""
            };
            double weight = 1.0;
            if (ArmorSlotWeights != null)
                foreach (var kv in ArmorSlotWeights)
                    if (string.Equals(kv.Key, key, System.StringComparison.OrdinalIgnoreCase))
                        weight = kv.Value;
            return weight;
        }

        public void EnsureSensibleDefaults()
        {
            ArmorSlotWeights ??= new Dictionary<string, double>();
            if (WeaponDamagePerTier <= 0)
                WeaponDamagePerTier = 3;
            if (ArmorValuePerTier <= 0)
                ArmorValuePerTier = 2;
            if (SpeedBonusPerTier <= 0)
                SpeedBonusPerTier = 0.05;
            if (MaxTier <= 0)
                MaxTier = 10;
            if (EnchantmentChance < 0)
                EnchantmentChance = 0;
        }
    }

    /// <summary>
    /// Rarity scaling configuration
    /// </summary>
    public class RarityScalingConfig
    {
        public RarityMultipliers StatBonusMultipliers { get; set; } = new();
        public RollChanceFormulas RollChanceFormulas { get; set; } = new();
        public MagicFindScalingConfig MagicFindScaling { get; set; } = new();
        public LevelBasedRarityScalingConfig LevelBasedRarityScaling { get; set; } = new();

    }
}
