using System;
using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>
    /// Item mod affinity (<c>lootSystem.itemGeneration.affinity</c>; Documentation/ITEM_MOD_AFFINITY_2026-11-30.md).
    /// A family's roll weight on an item = its weight × one multiplier per channel whose tokens its tags match:
    /// material, class (weapons lean hard, armor neutral by default), slot, dungeon identity, and the lines already rolled.
    /// A channel the family's tags don't touch stays ×1.
    /// </summary>
    public sealed class ItemAffinityConfig
    {
        /// <summary>Family tags meet the material's tokens (name, trigger event, keyword, <see cref="MaterialTags"/>).</summary>
        public double MaterialMatch { get; set; } = 2.5;

        /// <summary>Weapon: the family carries the weapon's class tag.</summary>
        public double WeaponClassMatch { get; set; } = 2.5;

        /// <summary>Weapon: the family carries only other classes' tags.</summary>
        public double WeaponOffClass { get; set; } = 0.4;

        /// <summary>Armor: the family carries the base's class tag.</summary>
        public double ArmorClassMatch { get; set; } = 1.0;

        /// <summary>Armor: the family carries only other classes' tags.</summary>
        public double ArmorOffClass { get; set; } = 1.0;

        /// <summary>Family tags meet the slot's tokens (<see cref="SlotTags"/> + the slot's Listener event family).</summary>
        public double SlotMatch { get; set; } = 1.75;

        /// <summary>Family tags meet the dungeon identity's tokens (its material, region element, affix status).</summary>
        public double DungeonMatch { get; set; } = 1.5;

        /// <summary>Per tag shared with the base modifier, weapon type and lines already rolled (the old influence).</summary>
        public double CoherencePerMatch { get; set; } = 0.25;
        public double CoherenceCap { get; set; } = 2.0;

        /// <summary>Cap on a family's whole multiplier.</summary>
        public double Cap { get; set; } = 8.0;

        /// <summary>Cap on the pool pick's tilt (its best family), so affinity reshapes lines more than the pool mix.</summary>
        public double PoolTiltCap { get; set; } = 3.0;

        /// <summary>Only the top N item-level steps a family's tiers allow can roll (0 = every eligible tier). A level-60
        /// item rolls the L25 / L40 / L60 versions, never the L1 one. Tier roll-ups still climb past it.</summary>
        public int TierWindow { get; set; } = 3;

        /// <summary>Extra tokens per material, beyond its name, trigger event and keyword.</summary>
        public Dictionary<string, List<string>> MaterialTags { get; set; } = DefaultMaterialTags();

        /// <summary>Tokens per slot (weapon / head / chest / legs / feet).</summary>
        public Dictionary<string, List<string>> SlotTags { get; set; } = DefaultSlotTags();

        public static Dictionary<string, List<string>> DefaultMaterialTags() => new(StringComparer.OrdinalIgnoreCase)
        {
            ["Iron"] = new() { "health", "heal", "armor" },
            ["Steel"] = new() { "combo", "damage" },
            ["Bone"] = new() { "bleed", "reflect", "health" },
            ["Bronze"] = new() { "speed" },
            ["Gold"] = new() { "slow", "magicfind", "luck" },
            ["Mithril"] = new() { "combo", "hit", "speed" },
            ["Glass"] = new() { "crit" },
            ["Shadow"] = new() { "multihit", "speed" },
            ["Obsidian"] = new() { "mark" },
            ["Willow"] = new() { "combo", "amp" },
            ["Silver"] = new() { "focus", "amp", "int" },
            ["Crystal"] = new() { "hit", "expose" },
            ["Stone"] = new() { "harden", "armor", "fortify" },
            ["Unknown"] = new() { "focus" },
            ["Strange"] = new() { "expose" },
            ["Celestial"] = new() { "fortify" },
            ["Wood"] = new() { "burn" },
            ["Cloth"] = new() { "temphp", "armor" },
        };

        public static Dictionary<string, List<string>> DefaultSlotTags() => new(StringComparer.OrdinalIgnoreCase)
        {
            ["weapon"] = new() { "damage", "crit", "hit", "multihit", "amp", "onconnect", "oncritical", "onkill",
                "bleed", "burn", "poison", "expose", "stun", "weaken", "heal", "opener", "finisher", "bloodprice" },
            ["head"] = new() { "int", "intelligence", "tec", "technique", "focus", "amp", "crit", "hit", "onfocus", "onfirsthit" },
            ["chest"] = new() { "health", "armor", "defense", "ontakehit", "reflect", "regen", "temphp", "fortify", "harden" },
            ["legs"] = new() { "combo", "oncombo", "oncomboend", "onconsecutiveattack", "slot", "str", "strength", "step" },
            ["feet"] = new() { "speed", "onturn", "agi", "agility", "onmiss", "onaftermiss", "magicfind", "luck", "haste" },
        };

        public void EnsureSensibleDefaults()
        {
            MaterialTags = MaterialTags == null || MaterialTags.Count == 0
                ? DefaultMaterialTags()
                : new Dictionary<string, List<string>>(MaterialTags, StringComparer.OrdinalIgnoreCase);
            SlotTags = SlotTags == null || SlotTags.Count == 0
                ? DefaultSlotTags()
                : new Dictionary<string, List<string>>(SlotTags, StringComparer.OrdinalIgnoreCase);
            if (Cap < 1) Cap = 1;
            if (PoolTiltCap < 1) PoolTiltCap = 1;
            if (CoherenceCap < 1) CoherenceCap = 1;
            TierWindow = Math.Max(0, TierWindow);
        }
    }
}
