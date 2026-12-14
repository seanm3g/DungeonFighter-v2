using System;

namespace RPGGame
{
    /// <summary>
    /// Effective max combo sequence length. Heroes (2026-11-30, user: "weapons dictate the length of the combo"):
    /// <see cref="LootSystemConfig.ComboSequenceBaseMax"/> (1 = a starter weapon or none) + <see cref="WeaponTierSlots"/>
    /// (<see cref="LootSystemConfig.ComboSlotsPerWeaponTier"/> × tier for a non-starter weapon), then all equipped gear's
    /// <see cref="Item.ExtraActionSlots"/> lines, passive STRIPSLOT rules and Action Lab slots on top. Class tiers, the Wand
    /// bonus and <see cref="LootSystemConfig.ComboSlotCapByLevel"/> no longer add or cap hero slots. Enemies keep the older
    /// formula (base + class tiers + Wand + gear). No ceiling. <see cref="LootSystemConfig.ComboSlotFloorByLevel"/> sets a
    /// minimum for the weapon part by hero level (2026-12-14).
    /// </summary>
    public static class ComboSequenceMaxHelper
    {
        /// <summary>Strip slots this weapon adds over the base: per-tier knob × tier, 0 for a starter or a non-weapon.</summary>
        public static int WeaponTierSlots(Item? weapon)
        {
            if (weapon is not WeaponItem w || w.IsStarterItem)
                return 0;
            int perTier = Math.Max(0, GameConfiguration.Instance?.LootSystem?.ComboSlotsPerWeaponTier ?? 1);
            return perTier * Math.Max(1, w.Tier);
        }

        /// <summary>Strip length the weapon alone gives: base + <see cref="WeaponTierSlots"/>.</summary>
        public static int WeaponStripLength(Item? weapon) => BaseMax() + WeaponTierSlots(weapon);

        private static int BaseMax() => Math.Max(1, GameConfiguration.Instance?.LootSystem?.ComboSequenceBaseMax ?? 1);

        public static int GetEffectiveMax(Character? character)
        {
            int baseMax = BaseMax();
            int gearSlots = character?.Equipment?.GetEquipmentStatBonus("ExtraActionSlots", character) ?? 0;
            // The equipped weapon type's intrinsic slot (Wand) rides in the gear total; it is not a gear slot.
            int weaponTypeSlots = character?.Equipment != null
                ? ClassPresentationConfig.GetEquippedWeaponComboSlotBonus(character.Equipment.Weapon is WeaponItem w ? w.WeaponType : null)
                : 0;
            gearSlots -= Math.Max(0, Math.Min(gearSlots, weaponTypeSlots));
            int labSlots = character?.ActionLabActionSlotBonus ?? 0;

            if (character is Enemy)
            {
                int classSlots = character.Progression?.GetClassUpgradeActionSlotBonus() ?? 0;
                return baseMax + Math.Max(0, classSlots) + Math.Max(0, weaponTypeSlots) + Math.Max(0, gearSlots) + Math.Max(0, labSlots);
            }

            // Passive STRIPSLOT n rules (2026-11-29): extra strip slots from skills and gear lines.
            if (character != null)
                gearSlots += Math.Max(0, RPGGame.Combat.FixedMath.Units(CrossWires.Passive(character, "STRIPSLOT")));
            int weaponSlots = WeaponTierSlots(character?.Equipment?.Weapon);
            // Level floor (2026-12-14): the weapon's strip is never shorter than the hero's level allows.
            int levelFloor = character != null
                ? GameConfiguration.Instance?.LootSystem?.GetComboSlotFloorForLevel(character.Level) ?? 0
                : 0;
            int weaponStrip = Math.Max(baseMax + weaponSlots, levelFloor);
            return weaponStrip + Math.Max(0, gearSlots) + Math.Max(0, labSlots);
        }

        /// <summary>
        /// Removes non-required combo actions from the end of the ordered sequence until count ≤ <paramref name="maxAllowed"/>.
        /// </summary>
        public static void TrimComboSequenceToMax(Character character, int maxAllowed)
        {
            if (character == null || maxAllowed < 1)
                return;

            var combo = character.GetComboActions();
            while (combo.Count > maxAllowed)
            {
                bool removed = false;
                for (int i = combo.Count - 1; i >= 0; i--)
                {
                    Action? a = combo[i];
                    if (a == null)
                        continue;
                    if (!WeaponRequiredComboAction.CanRemoveFromCombo(character, a))
                        continue;
                    character.RemoveFromCombo(a, ignoreWeaponRequirement: false);
                    removed = true;
                    break;
                }

                if (!removed)
                    break;
                combo = character.GetComboActions();
            }
        }

        /// <summary>
        /// Drops removable actions while at or above max so one more <see cref="Character.AddToCombo"/> can succeed.
        /// </summary>
        public static void MakeRoomForOneComboAction(Character character, int maxAllowed)
        {
            while (character.GetComboActions().Count >= maxAllowed)
            {
                if (!TryRemoveOneRemovableFromComboEnd(character))
                    break;
            }
        }

        private static bool TryRemoveOneRemovableFromComboEnd(Character character)
        {
            var combo = character.GetComboActions();
            for (int i = combo.Count - 1; i >= 0; i--)
            {
                Action? a = combo[i];
                if (a == null)
                    continue;
                if (!WeaponRequiredComboAction.CanRemoveFromCombo(character, a))
                    continue;
                return character.RemoveFromCombo(a, ignoreWeaponRequirement: false);
            }

            return false;
        }
    }
}
