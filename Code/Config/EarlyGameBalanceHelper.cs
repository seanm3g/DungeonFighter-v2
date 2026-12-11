using System;
using System.Linq;

namespace RPGGame
{
    public static class EarlyGameBalanceHelper
    {
        public static int GetStartingWeaponDamageOverride(WeaponType weaponType, WeaponScalingConfig? scaling = null)
        {
            scaling ??= GameConfiguration.Instance?.WeaponScaling;
            if (scaling?.StartingWeaponDamage == null)
                return 0;

            return weaponType switch
            {
                WeaponType.Mace => scaling.StartingWeaponDamage.Mace,
                WeaponType.Sword => scaling.StartingWeaponDamage.Sword,
                WeaponType.Dagger => scaling.StartingWeaponDamage.Dagger,
                WeaponType.Wand => scaling.StartingWeaponDamage.Wand,
                _ => 0
            };
        }

        public static int GetStartingClassPointsBonus(WeaponType weaponType, EarlyGameConfig? earlyGame = null)
        {
            earlyGame ??= GameConfiguration.Instance?.EarlyGame;
            if (earlyGame?.StartingClassPointsBonus == null)
                return 0;

            return weaponType switch
            {
                WeaponType.Mace => earlyGame.StartingClassPointsBonus.Mace,
                WeaponType.Sword => earlyGame.StartingClassPointsBonus.Sword,
                WeaponType.Dagger => earlyGame.StartingClassPointsBonus.Dagger,
                WeaponType.Wand => earlyGame.StartingClassPointsBonus.Wand,
                _ => 0
            };
        }

        /// <summary>
        /// Applies configured bonus class points and refreshes class actions for the chosen weapon path.
        /// </summary>
        public static void ApplyStartingClassPointsBonus(Character character, WeaponType weaponType)
        {
            int bonus = GetStartingClassPointsBonus(weaponType);
            if (bonus <= 0)
                return;

            for (int i = 0; i < bonus; i++)
                character.Progression.AwardClassPoint(weaponType);

            character.Actions.AddClassActions(character, character.Progression, weaponType);
        }

        public static string GetClassBalanceKey(WeaponType weaponType) =>
            weaponType switch
            {
                WeaponType.Mace => "barbarian",
                WeaponType.Sword => "warrior",
                WeaponType.Dagger => "rogue",
                WeaponType.Wand => "wizard",
                _ => weaponType.ToString().ToLowerInvariant()
            };

        public static ClassMultipliers GetClassMultipliers(string classKey)
        {
            var balance = GameConfiguration.Instance.ClassBalance;
            return classKey.ToLowerInvariant() switch
            {
                "barbarian" => balance.Barbarian,
                "warrior" => balance.Warrior,
                "rogue" => balance.Rogue,
                "wizard" => balance.Wizard,
                _ => new ClassMultipliers { DamageMultiplier = 1, HealthMultiplier = 1, SpeedMultiplier = 1 }
            };
        }
    }
}
