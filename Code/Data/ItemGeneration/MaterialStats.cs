using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame.Data.ItemGeneration
{
    /// <summary>
    /// The flat attribute a material gives its piece (Iron +4 STR; <c>PrefixMaterialQuality.json</c>).
    /// <c>lootSystem.itemGeneration.materialStats</c> false (user 2026-12-30; draft patch) = a material gives no attribute,
    /// only its name, trigger and set. Set passives (<c>combat.materialSet*PerPiece</c>) are separate knobs.
    /// </summary>
    public static class MaterialStats
    {
        private static Dictionary<string, Modification>? _templates;

        public static bool Enabled => GameConfiguration.Instance?.LootSystem?.ItemGeneration?.MaterialStats ?? true;

        /// <summary>Takes the attribute off a material entry; the material itself stays.</summary>
        public static void Strip(Modification material)
        {
            material.Effect = "";
            material.Description = "Material";
            material.MinValue = material.MaxValue = material.RolledValue = 0;
        }

        /// <summary>Loaded gear follows the current setting: the attribute goes when it is off and returns when it is on again.</summary>
        public static void Migrate(Item item)
        {
            var material = item.Modifications?.LastOrDefault(m => m != null && m.GetPrefixCategory() == ModificationPrefixCategory.Material);
            if (material == null)
                return;
            if (!Enabled)
            {
                Strip(material);
                return;
            }
            if (!string.IsNullOrEmpty(material.Effect))
                return;
            _templates ??= (LootDataCache.Load().Modifications ?? new List<Modification>())
                .Where(m => m.GetPrefixCategory() == ModificationPrefixCategory.Material && !string.IsNullOrWhiteSpace(m.Name))
                .GroupBy(m => m.Name.Trim(), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            if (!_templates.TryGetValue(material.Name?.Trim() ?? "", out var template))
                return;
            material.Effect = template.Effect;
            material.Description = template.Description;
            material.MinValue = template.MinValue;
            material.MaxValue = template.MaxValue;
            material.RolledValue = template.MaxValue; // Material values are fixed (min = max).
        }
    }
}
