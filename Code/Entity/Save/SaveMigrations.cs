using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// Every fixup a loaded save goes through, in one place (2026-12-03). Saves carry no format version: each step is
    /// idempotent and brings the save up to the current catalogs (skill trees, item bases, slot switches), so all of them
    /// run on every load. Add a new step here, with the date and the change that needs it, rather than inline in the
    /// serializer or converters.
    /// <list type="bullet">
    /// <item>Items: <see cref="Item(RPGGame.Item)"/>, called by <c>ItemTypeConverter</c> for every saved item.</item>
    /// <item>Character: <see cref="SkillRanks"/>, <see cref="OffSlotCharm"/>, <see cref="Unlocks"/>, called by
    /// <c>CharacterSerializer.CreateCharacterFromSaveData</c>.</item>
    /// </list>
    /// </summary>
    public static class SaveMigrations
    {
        /// <summary>
        /// A saved item: legacy material names, legacy implicit triggers and stale base modifiers
        /// (<see cref="ItemSaveMigration"/>, 2026-11-15/17/30), then Rebuild 2.1: a Common keeps its stats while its
        /// modifier and rolled actions drop (<see cref="CommonItemRules.MakePlain"/>; starters keep their action).
        /// </summary>
        public static void Item(RPGGame.Item item)
        {
            ItemSaveMigration.Migrate(item);
            CommonItemRules.MakePlain(item);
            ArmorScale(item);
        }

        /// <summary>
        /// Armor overhaul (2026-12-16): gear armor is a third of what it was, plus the late-level armor. Armor baked in at roll time
        /// (<see cref="RPGGame.Item.DefenseRolled"/>) is converted once, marked by <see cref="RPGGame.Item.ArmorRescaled"/>;
        /// other pieces scale from the catalog when read.
        /// </summary>
        public static void ArmorScale(RPGGame.Item item)
        {
            if (!item.DefenseRolled || item.ArmorRescaled)
                return;
            int late = GameConfiguration.Instance?.EquipmentScaling?.LatePieceArmor(item.Type, item.Level) ?? 0;
            int Third(int armor) => armor <= 0 ? armor : Math.Max(1, (armor + 1) / 3) + late;
            switch (item)
            {
                case HeadItem h: h.Armor = Third(h.Armor); break;
                case ChestItem c: c.Armor = Third(c.Armor); break;
                case LegsItem l: l.Armor = Third(l.Armor); break;
                case FeetItem f: f.Armor = Third(f.Armor); break;
                default: return;
            }
            item.ArmorRescaled = true;
        }

        /// <summary>
        /// Learned skill ranks from a save: ranks (or the pre-rank node id list, as rank 1); nodes no longer in
        /// SkillTrees.json drop (their points are already free, spend is summed per tree); a node whose max rank dropped
        /// (2026-11-18 rule redesign: 5-rank nodes became rank 1) is clamped, so the extra points come back to the tree.
        /// </summary>
        public static Dictionary<string, int> SkillRanks(IDictionary<string, int>? savedRanks, IEnumerable<string>? legacyNodeIds)
        {
            var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (savedRanks != null && savedRanks.Count > 0)
            {
                foreach (var kv in savedRanks)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key) || kv.Value <= 0) continue;
                    ranks[kv.Key.Trim()] = kv.Value;
                }
            }
            else if (legacyNodeIds != null)
            {
                foreach (string id in legacyNodeIds.Where(id => !string.IsNullOrWhiteSpace(id)))
                    ranks[id.Trim()] = 1;
            }

            var skillTrees = GameConfiguration.Instance.SkillTrees;
            if (skillTrees != null && skillTrees.Trees.Count > 0)
                foreach (string id in ranks.Keys.ToList())
                {
                    var node = skillTrees.GetNode(id);
                    if (node == null)
                        ranks.Remove(id);
                    else if (node.MaxRank > 0 && ranks[id] > node.MaxRank)
                        ranks[id] = node.MaxRank;
                }
            return ranks;
        }

        /// <summary>Rebuild 2.5: with the charm slot off, an equipped charm moves to the bag.</summary>
        public static void OffSlotCharm(Character character)
        {
            if (!LootSystemConfig.CharmSlotOn && character.Equipment.Charm != null)
            {
                character.Equipment.Inventory.Add(character.Equipment.Charm);
                character.Equipment.Charm = null;
            }
        }

        /// <summary>Ladder unlocks (Rebuild 0.3): a save from before the record existed opens every rung its state shows.</summary>
        public static void Unlocks(Character character, IEnumerable<string>? savedUnlocks)
        {
            if (savedUnlocks != null)
                character.Unlocks.Restore(savedUnlocks);
            else
                character.Unlocks = SystemUnlocks.InferFromCharacter(character);
        }
    }
}
