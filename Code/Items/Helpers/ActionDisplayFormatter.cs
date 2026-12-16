using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;

namespace RPGGame.Items.Helpers
{
    /// <summary>
    /// Formats action information for display
    /// </summary>
    public static class ActionDisplayFormatter
    {
        /// <summary>
        /// Calculates the speed percentage for an action. Under whole-number SPEED this is 100 + the action's SPEED.
        /// </summary>
        public static double CalculateActionSpeedPercentage(Action action) => RPGGame.Combat.Calculators.FlatSpeed.Enabled
            ? 100.0 + RPGGame.Combat.Calculators.FlatSpeed.Action(action.Length)
            : 100.0 / action.Length;

        /// <summary>A speed percentage as shown: "125%", or "+25" under whole-number SPEED.</summary>
        public static string FormatSpeed(double speedPercentage) => RPGGame.Combat.Calculators.FlatSpeed.Enabled
            ? RPGGame.Combat.Calculators.FlatSpeed.Signed(speedPercentage - 100.0)
            : $"{speedPercentage:F0}%";

        /// <summary>
        /// Gets a description of the action speed
        /// </summary>
        public static string GetSpeedDescription(double speedPercentage)
        {
            if (speedPercentage >= 150) return "Very Fast";
            if (speedPercentage >= 120) return "Fast";
            if (speedPercentage >= 100) return "Normal";
            if (speedPercentage >= 80) return "Slow";
            return "Very Slow";
        }

        /// <summary>
        /// Gets the action description text (without stats)
        /// </summary>
        public static string GetActionDescription(Action action)
        {
            return $"      {action.Description}";
        }

        /// <summary>
        /// Gets the action stats text (damage, speed, effects)
        /// </summary>
        public static string GetActionStats(Action action)
        {
            double speedPercentage = CalculateActionSpeedPercentage(action);
            string speedText = GetSpeedDescription(speedPercentage);
            
            var stats = new List<string>();
            stats.Add($"Damage: {action.DamageMultiplier:F1}x");
            stats.Add($"Speed: {FormatSpeed(speedPercentage)} ({speedText})");
            
            var effects = new List<string>();
            if (action.CausesBleed) effects.Add("Causes Bleed");
            if (action.CausesWeaken) effects.Add("Causes Weaken");
            if (action.CausesSlow) effects.Add("Causes Slow");
            if (action.CausesPoison) effects.Add("Causes Poison");
            if (action.CausesStun) effects.Add("Causes Stun");
            
            if (effects.Count > 0)
                stats.Add(string.Join(", ", effects));
            
            return $"      {string.Join(" | ", stats)}";
        }

    }
}

