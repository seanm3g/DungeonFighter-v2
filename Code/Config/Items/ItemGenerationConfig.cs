using System;
using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>One roll-up: after a ranked roll, <see cref="Chance"/> to step up a rank; each success rolls again at
    /// chance × <see cref="Decay"/>^n, at most <see cref="Max"/> steps.</summary>
    public sealed class RollUpRule
    {
        public double Chance { get; set; }
        public double Decay { get; set; } = 0.5;
        public int Max { get; set; } = 1;

        public RollUpRule() { }

        public RollUpRule(double chance, double decay, int max)
        {
            Chance = chance;
            Decay = decay;
            Max = max;
        }

        /// <summary>Steps gained (0..Max). <paramref name="chanceScale"/> multiplies the chance (magic find).</summary>
        public int Roll(Random rng, double chanceScale = 1.0)
        {
            int steps = 0;
            double chance = Math.Clamp(Chance * chanceScale, 0, 1);
            while (steps < Max && rng.Chance(chance))
            {
                steps++;
                chance *= Decay;
            }
            return steps;
        }
    }

    /// <summary>
    /// Item generation knobs (<c>lootSystem.itemGeneration</c> in a balance patch). Design:
    /// Documentation/ITEM_GENERATION_REDESIGN_2026-11-14.md. Rarity line counts live in <c>RarityTable.json</c>, mod
    /// families and tiers in <c>ItemMods.json</c>.
    /// </summary>
    public sealed class ItemGenerationConfig
    {
        /// <summary>Slot roll weights (weapon / head / chest / legs / feet).</summary>
        public Dictionary<string, double> SlotWeights { get; set; } = new()
        {
            ["weapon"] = 4, ["head"] = 1, ["chest"] = 1, ["legs"] = 1, ["feet"] = 1
        };

        /// <summary>Share of drops on the hero's class bases; the rest split evenly over the other classes.</summary>
        public double HeroClassShare { get; set; } = 0.40;

        /// <summary>Chance a weapon takes one of its base class's three set materials (else any of the 12).</summary>
        public double WeaponClassMaterialShare { get; set; } = 0.9;

        /// <summary>Chance armor takes one of its base class's three set materials (else the rarity-matched pool).</summary>
        public double ArmorClassMaterialShare { get; set; } = 0.5;

        /// <summary>
        /// Each line (after the guaranteed actions) picks its pool by these weights × the item's influence tilt, among
        /// the pools that still have something this item can roll. The one dial for how often each kind of line shows up.
        /// </summary>
        public Dictionary<string, double> PoolWeights { get; set; } = DefaultPoolWeights();

        /// <summary>
        /// Rebuild 2.1 (D0.7, D5.6): Commons are stats and a material only: no base modifier, no action, no mechanic
        /// lines. Starter gear keeps its action. False restores the old Commons.
        /// </summary>
        public bool CommonsArePlain { get; set; } = true;

        /// <summary>
        /// Base items carry their catalog modifier (user 2026-12-30: off in the draft patch). Off = no built-in effect:
        /// a piece's material trigger only fires its rolled material lines. Saved items drop theirs on load, and get their
        /// base's one back when this is on again.
        /// </summary>
        public bool BaseModifiers { get; set; } = true;

        /// <summary>
        /// Each material gives its piece a flat attribute (Iron +4 STR). User 2026-12-30: off in the draft patch. Loaded gear
        /// follows the setting. See <see cref="Data.ItemGeneration.MaterialStats"/>.
        /// </summary>
        public bool MaterialStats { get; set; } = true;

        /// <summary>
        /// Base armor gives its catalog STR / AGI / TEC / INT. User 2026-12-30: off in the draft patch, so a base piece is just
        /// armor and attributes come only from affixes. Items keep the numbers; the setting decides whether they count or show.
        /// </summary>
        public bool BaseAttributes { get; set; } = true;

        /// <summary>
        /// Actions a skill tree node unlocks can also roll on items. User 2026-12-30: off in the draft patch (WAR CRY and the
        /// like come only from their tree). Saved items keep theirs. See <see cref="Data.GearActionPools.CanRollOnGear"/>.
        /// </summary>
        public bool SkillTreeActionsOnItems { get; set; } = true;

        /// <summary>
        /// Actions are split by weapon type (user 2026-12-30: on in the draft patch): a weapon rolls its own class's actions,
        /// hybrids with that class, or neutral ones; armor rolls neutral ones only. The hero's first card
        /// (<see cref="Data.ItemGeneration.FirstCard"/>) still lands on whatever drops first. Off = any action on any item.
        /// </summary>
        public bool ActionsByWeaponType { get; set; } = false;

        /// <summary>
        /// Leather's luck is an affix (user 2026-12-30; draft patch): Leather triggers on a failed roll, and each worn
        /// <c>Luck n</c> gives n re-rolls a fight. All starting gear, weapon included, is Leather with Luck 1. Off = the
        /// 3-piece Leather set's Lucky (2d20 keep highest). See <see cref="LeatherSetBonus"/>.
        /// </summary>
        public bool LeatherLuckAffix { get; set; } = false;

        /// <summary>
        /// Fixed affix slots per rarity (user 2026-12-30; draft patch): rarity → group (action, material, prefix, suffix,
        /// mechanic) → [count] or [min, max]. Replaces line counts, pool weights, suffix kinds, bare and plain Commons.
        /// Empty = off. See <see cref="Data.ItemGeneration.AffixSlots"/>.
        /// </summary>
        public Dictionary<string, Dictionary<string, int[]>> AffixSlots { get; set; } = new();

        /// <summary>
        /// Chance a Common rolls no lines at all: just its material and base (user 2026-11-30). The rest roll the
        /// rarity's usual line count (RarityTable MinLines / MaxLines / Explode).
        /// </summary>
        public double BareCommonChance { get; set; } = 0.5;

        /// <summary>Action lines every item gets before the weighted lines (they count toward the rarity's line count).</summary>
        public int GuaranteedActionLines { get; set; } = 1;

        /// <summary>
        /// Suffix kinds each rarity always gets (common = descriptor, uncommon = animal, rare = poetic phrase). Suffix
        /// lines count toward the rarity's line count; weighted lines fill the rest with prefixes and actions.
        /// </summary>
        public Dictionary<string, List<string>> SuffixKinds { get; set; } = DefaultSuffixKinds();

        /// <summary>Chance an item whose rarity doesn't guarantee a poetic (rare) suffix rolls one anyway. 0 by user call
        /// (2026-11-15): poetic phrases only on Rare and up.</summary>
        public double PoeticSuffixChance { get; set; } = 0.0;

        public static Dictionary<string, List<string>> DefaultSuffixKinds() => new(StringComparer.OrdinalIgnoreCase)
        {
            ["Common"] = new() { "common" },
            ["Uncommon"] = new() { "uncommon" },
            ["Rare"] = new() { "rare" },
            ["Epic"] = new() { "rare" },
            ["Legendary"] = new() { "uncommon", "rare" },
            ["Mythic"] = new() { "common", "uncommon", "rare" },
        };

        public IReadOnlyList<string> SuffixKindsFor(string? rarity)
        {
            if (rarity != null && SuffixKinds != null)
                foreach (var kv in SuffixKinds)
                    if (string.Equals(kv.Key, rarity.Trim(), StringComparison.OrdinalIgnoreCase))
                        return kv.Value ?? new List<string>();
            return new[] { "common" };
        }

        /// <summary>
        /// Rarity weights by dungeon level and magic find (<see cref="RarityLevelWeights"/>): rarity name → start weight and
        /// scaler. Empty = the fixed weights (<c>itemAffixByRarity.rarityWeights</c>, else RarityTable.json).
        /// </summary>
        public Dictionary<string, RarityLevelWeight> RarityByDungeonLevel { get; set; } = new();

        public RollUpRule ItemLevelRollUp { get; set; } = new(0.10, 0.5, 5);
        /// <summary>
        /// Rarity roll-up (user 2026-11-15): 2% per step, no decay, any number of steps (up to Mythic). A rolled-up item
        /// keeps its drop rarity for line values (tier gates such as the common-only highs) and gets the higher rarity's
        /// line count, suffix kinds and name.
        /// </summary>
        public RollUpRule RarityRollUp { get; set; } = new(0.02, 1.0, 5);
        public RollUpRule TierRollUp { get; set; } = new(0.08, 0.5, 2);

        public static Dictionary<string, double> DefaultPoolWeights() => new()
        {
            ["stat"] = 50, ["mechanic"] = 0, ["material"] = 25, ["action"] = 15
        };

        /// <summary>Roll-up chances × (1 + magic find / 100 × this). The rarity roll-up skips it while
        /// <see cref="RarityByDungeonLevel"/> is set: magic find is already in the weights.</summary>
        public double MagicFindRollUpScale { get; set; } = 1.0;

        /// <summary>Retired 2026-11-30 (read by nothing): see <see cref="Affinity"/>. Kept so old patches still load.</summary>
        public double InfluenceAffinity { get; set; } = 0.5;
        public double InfluenceCap { get; set; } = 3.0;

        /// <summary>Mod affinity by material, class, slot, dungeon and item level (Documentation/ITEM_MOD_AFFINITY_2026-11-30.md).</summary>
        public ItemAffinityConfig Affinity { get; set; } = new();

        /// <summary>Chance a weapon's action comes from its own class's actions (else the rest of the gear pool).</summary>
        public double WeaponActionClassShare { get; set; } = 0.7;

        /// <summary>
        /// Weapon swing time × (1 − this × (tier − 1)): higher tiers swing faster. Damage has no item-level term; each
        /// base's catalog range (damageMin..damageMax) already carries its tier (user 2026-11-15).
        /// </summary>
        public double WeaponSpeedPerTier { get; set; } = 0.04;

        /// <summary>Catalog attributes on armor (STR / AGI / TEC / INT) × (1 + this × (item level − 1)).</summary>
        public double AttributePerItemLevel { get; set; } = 0.02;

        /// <summary>Percent magnitudes on a base item's implicit (next-action / this-swing damage, amp, speed)
        /// × (1 + this × (item level − 1)). Implicits that already scale (scaleFrom) or are discrete never scale.</summary>
        public double ImplicitPercentPerItemLevel { get; set; } = 0.01;

        /// <summary>Flat magnitudes on a base item's implicit (heal, armor, weapon damage) × (1 + this × (item level − 1)).</summary>
        public double ImplicitFlatPerItemLevel { get; set; } = 0.02;

        /// <summary>Pack rule: this many equipped pieces with the same animal suffix (stat suffix family) form a pack.</summary>
        public int AnimalPackPieces { get; set; } = 2;

        /// <summary>Pack rule: lines of a packed animal count × this.</summary>
        public double AnimalPackMultiplier { get; set; } = 2.0;

        /// <summary>
        /// Animals strengthen lines instead of being lines (user 2026-12-30; draft patch): after an item's lines roll it may
        /// gain one animal matching its stats. Replaces animal suffixes and packs. See <see cref="Data.ItemGeneration.AnimalAffixes"/>.
        /// </summary>
        public bool AnimalAffixes { get; set; } = false;

        /// <summary>Chance that an item with an animal's stats gains an animal (0–1).</summary>
        public double AnimalChance { get; set; } = 0.25;

        /// <summary>Single animal: % added to its stat line on the item, and % more per other worn piece with it.</summary>
        public int AnimalSinglePercent { get; set; } = 20;
        public int AnimalSinglePerExtraPercent { get; set; } = 10;

        /// <summary>Double animal: % added to both its stat lines on the item, and % more per other worn piece with it.</summary>
        public int AnimalDoublePercent { get; set; } = 40;
        public int AnimalDoublePerExtraPercent { get; set; } = 20;

        /// <summary>A hybrid line (two stats in one keyword) rolls each part at this share of a single-stat line.</summary>
        public double HybridPartShare { get; set; } = 0.6;

        public void EnsureSensibleDefaults()
        {
            SlotWeights ??= new Dictionary<string, double>();
            if (PoolWeights == null || PoolWeights.Count == 0)
                PoolWeights = DefaultPoolWeights();
            else
                PoolWeights = new Dictionary<string, double>(PoolWeights, StringComparer.OrdinalIgnoreCase);
            GuaranteedActionLines = Math.Max(0, GuaranteedActionLines);
            if (SuffixKinds == null || SuffixKinds.Count == 0)
                SuffixKinds = DefaultSuffixKinds();
            PoeticSuffixChance = Math.Clamp(PoeticSuffixChance, 0, 1);
            BareCommonChance = Math.Clamp(BareCommonChance, 0, 1);
            AnimalChance = Math.Clamp(AnimalChance, 0, 1);
            ItemLevelRollUp ??= new RollUpRule(0.10, 0.5, 5);
            RarityRollUp ??= new RollUpRule(0.02, 1.0, 5);
            RarityByDungeonLevel ??= new Dictionary<string, RarityLevelWeight>();
            WeaponSpeedPerTier = Math.Clamp(WeaponSpeedPerTier, 0, 0.2);
            TierRollUp ??= new RollUpRule(0.08, 0.5, 2);
            HeroClassShare = Math.Clamp(HeroClassShare, 0, 1);
            if (InfluenceCap < 1)
                InfluenceCap = 1;
            Affinity ??= new ItemAffinityConfig();
            Affinity.EnsureSensibleDefaults();
        }
    }
}
