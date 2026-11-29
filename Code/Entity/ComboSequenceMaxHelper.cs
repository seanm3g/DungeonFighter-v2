using System;

namespace RPGGame
{
    /// <summary>
    /// Effective max combo sequence length from <see cref="LootSystemConfig"/> plus class-tier upgrades, Wizard (Wand) weapon bonus, and all equipped gear:
    /// catalog <see cref="Item.ExtraActionSlots"/> and affix <c>ExtraActionSlots</c> lines (see <see cref="EquipmentBonusCalculator.GetStatBonus"/>).
    /// No ceiling (2026-11-29, user): the strip is as long as level, class tiers, gear, STRIPSLOT rules and the lab add up to;
    /// <see cref="LootSystemConfig.ComboSequenceAbsoluteMax"/> is no longer read here.
    /// </summary>
    public static class ComboSequenceMaxHelper
    {
        public static int GetEffectiveMax(Character? character)
        {
            var loot = GameConfiguration.Instance?.LootSystem;
            int baseMax = loot?.ComboSequenceBaseMax ?? 2;
            if (baseMax < 1)
                baseMax = 1;
            int gearSlots = character?.Equipment?.GetEquipmentStatBonus("ExtraActionSlots", character) ?? 0;
            // The equipped weapon type's intrinsic slot (e.g. Wand) rides in the gear total but is a class slot: keep it under the level cap.
            int weaponTypeSlots = character?.Equipment != null
                ? ClassPresentationConfig.GetEquippedWeaponComboSlotBonus(character.Equipment.Weapon is WeaponItem w ? w.WeaponType : null)
                : 0;
            gearSlots -= Math.Max(0, Math.Min(gearSlots, weaponTypeSlots));
            int classSlots = character?.Progression?.GetClassUpgradeActionSlotBonus() ?? 0;
            int labSlots = character?.ActionLabActionSlotBonus ?? 0;
            // Passive STRIPSLOT n rules (2026-11-29): extra strip slots from skills and gear lines, past the level cap like item slots.
            if (character != null && character is not Enemy)
                gearSlots += Math.Max(0, (int)Math.Round(CrossWires.Passive(character, "STRIPSLOT")));
            int earned = baseMax + Math.Max(0, classSlots) + Math.Max(0, weaponTypeSlots);
            // lootSystem.comboSlotCapByLevel: base / class / weapon-type slots only count up to what the hero's level allows; item slots bypass it.
            int levelCap = character != null && character is not Enemy ? loot?.GetComboSlotCapForLevel(character.Level) ?? 0 : 0;
            if (levelCap > 0)
                earned = Math.Min(earned, Math.Max(1, levelCap));
            return earned + Math.Max(0, gearSlots) + Math.Max(0, labSlots);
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
