namespace RPGGame.UI.Avalonia.Renderers.Inventory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using global::Avalonia.Media;
    using RPGGame;
    using RPGGame.Handlers.Inventory;
    using RPGGame.UI;
    using RPGGame.UI.Avalonia;
    using RPGGame.UI.Avalonia.Help;
    using RPGGame.UI.Avalonia.Renderers.Helpers;
    using RPGGame.UI.Avalonia.Renderers.Text;
    using RPGGame.UI.Avalonia.Layout;
    using RPGGame.UI.ColorSystem;
    using RPGGame.UI.ColorSystem.Applications.ItemFormatting;
    using RPGGame.UI.ColorSystem.Themes;
    using RPGGame.Items.Helpers;
    using static RPGGame.UI.LeftPanelHoverState;

    public partial class InventoryScreenRenderer
    {
        public static string GetNumpadShortcutHint(int maxWidth)
        {
            if (maxWidth <= 0)
                return string.Empty;

            if (NumpadShortcutHint.Length <= maxWidth)
                return NumpadShortcutHint;

            const string compactMaterialHint = "+ sort | - reqs | * equip | / slot | M material";
            if (compactMaterialHint.Length <= maxWidth)
                return compactMaterialHint;

            const string compactHint = "+ sort | - reqs | * equip | / slot";
            if (compactHint.Length <= maxWidth)
                return compactHint;

            if (maxWidth <= 3)
                return new string('.', maxWidth);

            return compactHint.Substring(0, maxWidth - 3) + "...";
        }

        public static List<InventoryDisplayEntry> BuildDisplayEntries(
            IReadOnlyList<Item> inventory,
            Character character,
            InventoryItemSortMode sortMode,
            bool hideRequirementBlockedItems,
            string? inventoryEquipSlotFilter = null,
            string? inventoryMaterialFilter = null)
        {
            if (inventory == null)
                return new List<InventoryDisplayEntry>();

            IEnumerable<InventoryDisplayEntry> entries = inventory
                .Select((item, index) => new InventoryDisplayEntry(index, item));

            if (hideRequirementBlockedItems)
                entries = entries.Where(entry => entry.Item.MeetsRequirements(character));

            if (!string.IsNullOrEmpty(inventoryEquipSlotFilter))
            {
                entries = entries.Where(entry =>
                    string.Equals(InventoryActionPoolEntries.GetEquipSlotForItem(entry.Item), inventoryEquipSlotFilter, StringComparison.Ordinal));
            }

            if (!string.IsNullOrEmpty(inventoryMaterialFilter))
            {
                entries = entries.Where(entry =>
                    string.Equals(entry.Item.Material?.Trim(), inventoryMaterialFilter, StringComparison.OrdinalIgnoreCase));
            }

            var orderedEntries = sortMode switch
            {
                InventoryItemSortMode.Rarity => entries
                    .OrderByDescending(entry => GetRaritySortRank(entry.Item.Rarity))
                    .ThenBy(entry => GetSlotSortRank(entry.Item))
                    .ThenBy(entry => GetWeaponTypeSortRank(entry.Item))
                    .ThenBy(entry => entry.InventoryIndex)
                    .ToList(),
                InventoryItemSortMode.ItemSlot => entries
                    .OrderBy(entry => GetSlotSortRank(entry.Item))
                    .ThenBy(entry => GetWeaponTypeSortRank(entry.Item))
                    .ThenBy(entry => entry.InventoryIndex)
                    .ToList(),
                _ => entries
                    .OrderBy(entry => entry.InventoryIndex)
                    .ToList()
            };

            return orderedEntries
                .Select((entry, displayIndex) => entry.WithDisplayNumber(displayIndex + 1))
                .ToList();
        }

        /// <summary>
        /// One-line inventory view options (sort / filter / bag slot). Sort and filter clauses use a light highlight color when that option is applied (non-default).
        /// When a bag-slot filter is active, the bag-slot clause uses the same lime applied color as sort/filter highlights so each slot-only filter reads the same; red if the piece in that equipped slot is blocked. With no slot filter (all equip slots), the clause uses the same neutral dim as inactive sort/filter clauses.
        /// </summary>
        public static List<ColoredText> BuildViewSummaryColoredSegments(
            IReadOnlyList<Item> inventory,
            Character character,
            InventoryItemSortMode sortMode,
            bool hideRequirementBlockedItems,
            string? inventoryEquipSlotFilter,
            string? inventoryMaterialFilter = null)
        {
            Color dim = AsciiArtAssets.Colors.DarkGray;
            Color appliedHighlight = ColorPalette.Lime.GetColor();

            string sortLabel = sortMode switch
            {
                InventoryItemSortMode.Rarity => "Rarity",
                InventoryItemSortMode.ItemSlot => "Item slot",
                _ => "Inventory order"
            };

            string filterLabel = hideRequirementBlockedItems
                ? "hiding unmet requirements"
                : "showing all items";

            int hiddenCount = hideRequirementBlockedItems && inventory != null
                ? inventory.Count(item => !item.MeetsRequirements(character))
                : 0;

            string hiddenText = hiddenCount > 0 ? $" ({hiddenCount} hidden)" : "";

            string slotSummary = string.IsNullOrEmpty(inventoryEquipSlotFilter)
                ? "all equip slots"
                : GetInventoryEquipSlotFilterDisplayName(inventoryEquipSlotFilter) + " only";

            bool sortApplied = sortMode != InventoryItemSortMode.InventoryOrder;
            bool filterApplied = hideRequirementBlockedItems;

            Color bagClauseColor = ResolveBagSlotSummaryColor(
                character,
                inventoryEquipSlotFilter,
                slotFilterActive: !string.IsNullOrEmpty(inventoryEquipSlotFilter),
                appliedHighlight,
                dim);

            return new List<ColoredText>
            {
                new ColoredText($"Sort: {sortLabel} (+)", sortApplied ? appliedHighlight : dim),
                new ColoredText(" | ", dim),
                new ColoredText($"Filter: {filterLabel}{hiddenText} (-)", filterApplied ? appliedHighlight : dim),
                new ColoredText(" | ", dim),
                new ColoredText($"Bag slot: {slotSummary} (/)", bagClauseColor),
                new ColoredText(" | ", dim),
                new ColoredText(
                    $"Material: {(string.IsNullOrEmpty(inventoryMaterialFilter) ? "all" : inventoryMaterialFilter + " only")} (M)",
                    string.IsNullOrEmpty(inventoryMaterialFilter) ? dim : appliedHighlight),
            };
        }

        /// <summary>
        /// Color for the bag-slot summary segment: with an active slot filter, lime (same as other applied options) unless the item in that equipped slot is requirement-blocked (red).
        /// With no slot filter, neutral dim (same as inactive sort/filter), not first-row rarity.
        /// </summary>
        internal static Color ResolveBagSlotSummaryColor(
            Character character,
            string? inventoryEquipSlotFilter,
            bool slotFilterActive,
            Color appliedHighlight,
            Color dim)
        {
            if (slotFilterActive && !string.IsNullOrEmpty(inventoryEquipSlotFilter))
            {
                Item? equipped = GetEquippedItemForInventorySlotFilter(character, inventoryEquipSlotFilter);
                if (equipped != null && ItemRendererHelper.IsEquipBlockedForCharacter(equipped, character))
                    return AsciiArtAssets.Colors.Red;
                return appliedHighlight;
            }

            return dim;
        }

        private static Item? GetEquippedItemForInventorySlotFilter(Character character, string slotKey) => slotKey switch
        {
            "weapon" => character.Weapon,
            "head" => character.Head,
            "body" => character.Body,
            "legs" => character.Legs,
            "feet" => character.Feet,
            _ => null
        };

        /// <summary>Short label for inventory slot-only filter (matches equip menu wording).</summary>
        public static string GetInventoryEquipSlotFilterDisplayName(string equipSlotKey) => equipSlotKey switch
        {
            "weapon" => "Weapon",
            "head" => "Head",
            "body" => "Body",
            "legs" => "Legs",
            "feet" => "Feet",
            _ => equipSlotKey
        };

        private static int GetRaritySortRank(string? rarity)
        {
            return (rarity ?? "Common").Trim().ToLowerInvariant() switch
            {
                "transcendent" => 6,
                "mythic" => 5,
                "legendary" => 4,
                "epic" => 3,
                "rare" => 2,
                "uncommon" => 1,
                _ => 0
            };
        }

        private static int GetSlotSortRank(Item item)
        {
            if (item == null)
                return int.MaxValue;

            return item.Type switch
            {
                ItemType.Weapon => 0,
                ItemType.Head => 1,
                ItemType.Chest => 2,
                ItemType.Legs => 3,
                ItemType.Feet => 4,
                ItemType.Charm => 5,
                ItemType.Consumable => 6,
                _ => 99
            };
        }

        private static int GetWeaponTypeSortRank(Item item)
        {
            if (item == null || item.Type != ItemType.Weapon)
                return 0;

            if (!GearActionNames.TryResolveWeaponType(item, out var weaponType))
                return int.MaxValue;

            int orderIndex = Array.IndexOf(ClassPresentationConfig.ClassWeaponOrder, weaponType);
            return orderIndex >= 0 ? orderIndex : int.MaxValue - 1;
        }
    }
}
