using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// Each equipped weapon type has one required card (the starter weapon's plain hit, <see cref="WeaponCards.Required"/>)
    /// that must stay in the player's combo sequence until the matching weapon-path class reaches its first named tier.
    /// </summary>
    public static class WeaponRequiredComboAction
    {
        public const string WeaponBasicTag = "weapon_basic";

        /// <summary>The required card for this weapon type (<see cref="WeaponCards.Required"/>), or null when the set has none.</summary>
        public static string? TryGetRequiredBasicActionName(WeaponType weaponType) => WeaponCards.Required(weaponType);

        /// <summary>True when <paramref name="action"/> is <paramref name="item"/>'s weapon-type required card (item cards and loot reveals hide it).</summary>
        public static bool IsRequiredCardOf(Item? item, string? action) =>
            GearActionNames.TryResolveWeaponType(item, out var weaponType)
            && string.Equals(TryGetRequiredBasicActionName(weaponType), action, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// True when <paramref name="action"/> is the required basic for the character's currently equipped weapon.
        /// </summary>
        public static bool IsRequiredBasicForEquippedWeapon(Character? character, Action? action)
        {
            if (action == null)
                return false;
            if (!TryGetWeaponTypeWithActiveRequirement(character, out var weaponType))
                return false;
            var required = TryGetRequiredBasicActionName(weaponType);
            return !string.IsNullOrEmpty(required) &&
                   string.Equals(action.Name, required, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// False when removing this instance would leave the sequence without the required basic (same name) for the equipped weapon.
        /// </summary>
        public static bool CanRemoveFromCombo(Character? character, Action? action)
        {
            if (character == null || action == null)
                return true;
            if (!TryGetWeaponTypeWithActiveRequirement(character, out var weaponType))
                return true;
            var requiredName = TryGetRequiredBasicActionName(weaponType);
            if (string.IsNullOrEmpty(requiredName) ||
                !string.Equals(action.Name, requiredName, StringComparison.OrdinalIgnoreCase))
                return true;

            var combo = character.GetComboActions();
            int withName = combo.Count(a => a != null &&
                string.Equals(a.Name, requiredName, StringComparison.OrdinalIgnoreCase));
            return withName > 1;
        }

        /// <summary>
        /// If the actor is a character with a weapon equipped and the required basic is missing from the combo but present in the pool, adds it.
        /// </summary>
        public static void EnsureRequiredBasicInCombo(Actor actor)
        {
            if (actor is not Character character)
                return;
            if (!TryGetWeaponTypeWithActiveRequirement(character, out var weaponType))
                return;
            var requiredName = TryGetRequiredBasicActionName(weaponType);
            if (string.IsNullOrEmpty(requiredName))
                return;

            var combo = character.GetComboActions();
            if (combo.Any(a => a != null && string.Equals(a.Name, requiredName, StringComparison.OrdinalIgnoreCase)))
                return;

            if (character.ActionPool == null)
                return;

            foreach (var (poolAction, _) in character.ActionPool)
            {
                if (poolAction != null &&
                    string.Equals(poolAction.Name, requiredName, StringComparison.OrdinalIgnoreCase) &&
                    poolAction.IsComboAction)
                {
                    int max = ComboSequenceMaxHelper.GetEffectiveMax(character);
                    ComboSequenceMaxHelper.MakeRoomForOneComboAction(character, max);
                    character.AddToCombo(poolAction);
                    return;
                }
            }
        }

        /// <summary>
        /// The starter weapon basic is only compulsory until the player reaches the first named tier
        /// for that weapon path (e.g. Mace points become the Barbarian path).
        /// </summary>
        public static bool IsRequirementActiveForWeaponPath(Character? character, WeaponType weaponType)
        {
            if (character?.Progression == null)
                return false;

            var presentation = GameConfiguration.Instance.ClassPresentation.EnsureNormalized();
            int classPoints = character.Progression.GetClassPoints(weaponType);
            return presentation.GetTierBandIndex(classPoints) < 1;
        }

        private static bool TryGetWeaponTypeWithActiveRequirement(Character? character, out WeaponType weaponType)
        {
            weaponType = WeaponType.Sword;
            if (character == null)
                return false;
            if (!GearActionNames.TryResolveWeaponType(character.Equipment?.Weapon, out weaponType))
                return false;
            return IsRequirementActiveForWeaponPath(character, weaponType);
        }
    }
}
