using RPGGame;

namespace RPGGame.Combat.Formatting
{
    /// <summary>
    /// Calculates actual action speed for display purposes
    /// </summary>
    public static class ActionSpeedCalculator
    {
        /// <summary>
        /// Calculates actual action speed based on actor and action
        /// </summary>
        public static double CalculateActualActionSpeed(Actor actor, Action action, bool isCriticalMiss = false)
        {
            if (action == null || action.Length <= 0) return 0;
            
            if (Calculators.FlatSpeed.Enabled && actor is Character flatActor)
            {
                // Whole-number SPEED, same inputs as ActionSpeedSystem (which applies no SPEED_MOD to enemies).
                double flatPct = flatActor is Enemy ? 0
                    : flatActor.Effects.ConsumedSpeedModPercent + CrossWires.ActionSpeedPercent(flatActor, action);
                double flatSeconds = FixedMath.TicksToSeconds(Calculators.SpeedCalculator.FlatActionTicks(flatActor, action.Length, flatPct));
                if (isCriticalMiss || actor.HasCriticalMissPenalty)
                    flatSeconds *= 2.0;
                return ComboChainSpeedScope.Apply(actor, flatSeconds);
            }

            double actionLength = action.Length;

            // Apply consumed SPEED_MOD from ACTION/ABILITY keyword (positive = faster = shorter time)
            if (actor is Character speedModChar && speedModChar is not Enemy)
            {
                // Consumed SPEED_MOD plus base item modifiers scoped to this swing (same as ActionSpeedSystem).
                double pct = speedModChar.Effects.ConsumedSpeedModPercent + CrossWires.ActionSpeedPercent(speedModChar, action);
                if (pct != 0)
                    actionLength = actionLength / (1.0 + pct / 100.0);
            }
            else if (actor is Character enemySpeedMod && enemySpeedMod.Effects.ConsumedSpeedModPercent != 0)
                actionLength = actionLength / (1.0 + enemySpeedMod.Effects.ConsumedSpeedModPercent / 100.0);

            
            // Apply critical miss penalty (doubles action length)
            if (isCriticalMiss || actor.HasCriticalMissPenalty)
            {
                actionLength *= 2.0;
            }
            
            // Enemy must be checked before Character: Enemy subclasses Character, and Enemy uses `new`
            // GetTotalAttackSpeed() for direct-stat dummies (Action Lab). A Character-typed match would bypass that.
            // Free combo swings show the time they add to the chain (combo speed formula), not their solo length.
            if (actor is Enemy enemy)
            {
                return ComboChainSpeedScope.Apply(actor, enemy.GetTotalAttackSpeed() * actionLength);
            }

            if (actor is Character character)
            {
                return ComboChainSpeedScope.Apply(actor, character.GetTotalAttackSpeed() * actionLength);
            }
            
            return 0;
        }
    }
}

