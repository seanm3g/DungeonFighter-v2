using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame
{
    /// <summary>
    /// Turn order for combat entities, on the integer clock (Codex 11-onchain/integer-math.md): every next-action time
    /// and duration is whole ticks (100 per second). The next actor is the one with the lowest next-action tick; a tie
    /// goes to the one added first (hero, then enemy, then room), never to a name.
    /// </summary>
    public class ActionSpeedSystem
    {
        private List<CombatEntity> entities = new List<CombatEntity>();

        public void AddEntity(Actor entity, double baseSpeed)
        {
            entities.Add(new CombatEntity
            {
                Entity = entity,
                BaseSpeed = baseSpeed,
                NextActionTicks = GameTicker.Instance.CurrentTicks // Start ready to act immediately
            });
        }

        public void RemoveEntity(Actor entity)
        {
            entities.RemoveAll(e => e.Entity == entity);
        }

        /// <summary>
        /// Sets an entity's action time to force turn order
        /// Used for exploration mechanics (first attack, surprise)
        /// </summary>
        public void SetEntityActionTime(Actor entity, double actionTime)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity != null)
            {
                combatEntity.NextActionTicks = RPGGame.Combat.FixedMath.ToTicks(actionTime);
            }
        }

        public Actor? GetNextEntityToAct()
        {
            long now = GameTicker.Instance.CurrentTicks;

            // Lowest next-action tick among the ready; strict < keeps the earlier-added entity on a tie.
            CombatEntity? bestEntity = null;
            foreach (var entity in entities)
            {
                if (IsEntityAlive(entity.Entity) && entity.NextActionTicks <= now
                    && (bestEntity == null || entity.NextActionTicks < bestEntity.NextActionTicks))
                    bestEntity = entity;
            }

            return bestEntity?.Entity;
        }

        // Fallback when an entity must move forward but has no real action (empty pool, unknown entity).
        // Snaps to global time — prefer AdvanceOwnTimeline / ExecuteAction for combat participants.
        public void AdvanceEntityTurn(Actor entity, double turnDuration = 1.0)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return;

            long now = Math.Max(GameTicker.Instance.CurrentTicks, combatEntity.NextActionTicks);
            long ticks = RPGGame.Combat.FixedMath.ToTicks(turnDuration);
            // One extra tick so entities with identical speeds don't act on the same tick.
            combatEntity.NextActionTicks = now + ticks + 1;
            GameTicker.Instance.AdvanceTicks(ticks);
        }

        /// <summary>
        /// Advances readiness by <paramref name="duration"/> from the entity's own NextActionTime
        /// (same contract as <see cref="ExecuteAction"/>). Does not snap to global game time.
        /// Stun skips use this so one stun turn equals one attack-time slot for that entity.
        /// </summary>
        public void AdvanceOwnTimeline(Actor entity, double duration)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return;

            long ticks = RPGGame.Combat.FixedMath.ToTicks(duration);
            combatEntity.NextActionTicks += ticks;
            GameTicker.Instance.AdvanceTicks(ticks);
        }

        /// <summary>
        /// Schedules a turn's opening swing and starts a new combo chain for <paramref name="entity"/>.
        /// </summary>
        public double ExecuteAction(Actor entity, Action action, bool isCriticalMiss = false)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return 0.0;

            long ticks = ComputeDurationTicks(combatEntity, action, isCriticalMiss);
            combatEntity.ChainCharged = combatEntity.ChainSum = ticks;
            combatEntity.ChainCount = 1;
            Spend(combatEntity, ticks);
            return RPGGame.Combat.FixedMath.TicksToSeconds(ticks);
        }

        /// <summary>
        /// Prices a free combo swing that follows <see cref="ExecuteAction"/> in the same turn. A chain of n swings costs
        /// avg swing × (1 + <paramref name="growth"/> × (n − 1)): the first swing is one full average swing and each extra
        /// combo action adds growth × avg (0 = extras free, 1 = sum). Only the increase over what the chain already paid is
        /// spent. Returns the extra time charged.
        /// </summary>
        public double ExecuteChainedAction(Actor entity, Action action, bool isCriticalMiss, double growth)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return 0.0;

            long swing = ComputeDurationTicks(combatEntity, action, isCriticalMiss);
            combatEntity.ChainSum += swing;
            combatEntity.ChainCount++;
            long chainCost = ChainCostTicks(combatEntity.ChainSum, combatEntity.ChainCount, growth);
            long extra = Math.Max(0, chainCost - combatEntity.ChainCharged);
            combatEntity.ChainCharged += extra;
            Spend(combatEntity, extra);
            return RPGGame.Combat.FixedMath.TicksToSeconds(extra);
        }

        /// <summary>
        /// Time a free combo swing of <paramref name="swing"/> seconds would add to <paramref name="entity"/>'s current chain
        /// (what <see cref="ExecuteChainedAction"/> will charge), without changing anything. Falls back to
        /// <paramref name="swing"/> when the entity has no chain open.
        /// </summary>
        public double PreviewChainedActionCost(Actor entity, double swing, double growth)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null || combatEntity.ChainCount <= 0)
                return swing;
            long chainCost = ChainCostTicks(combatEntity.ChainSum + RPGGame.Combat.FixedMath.ToTicks(swing), combatEntity.ChainCount + 1, growth);
            return RPGGame.Combat.FixedMath.TicksToSeconds(Math.Max(0, chainCost - combatEntity.ChainCharged));
        }

        /// <summary>Chain cost in seconds (display); see <see cref="ChainCostTicks"/>.</summary>
        public static double ChainCost(double sumOfSwings, int swings, double growth) =>
            RPGGame.Combat.FixedMath.TicksToSeconds(ChainCostTicks(RPGGame.Combat.FixedMath.ToTicks(sumOfSwings), swings, growth));

        /// <summary>
        /// Chain cost in ticks = floor(sum × (10,000 + growth bp × (n − 1)) ÷ (n × 10,000)), growth clamped to [0, 1]:
        /// avg swing × (1 + growth × (n − 1)) with one floor.
        /// </summary>
        public static long ChainCostTicks(long sumOfSwings, int swings, double growth)
        {
            if (swings <= 0) return 0;
            long g = RPGGame.Combat.FixedMath.ToBp(Math.Clamp(growth, 0.0, 1.0));
            return RPGGame.Combat.FixedMath.FloorDiv(sumOfSwings * (RPGGame.Combat.FixedMath.One + g * (swings - 1)),
                swings * RPGGame.Combat.FixedMath.One);
        }

        private static void Spend(CombatEntity combatEntity, long duration)
        {
            // Schedule the next action from this entity's own readiness time, not max(global, self).
            // Using global game time here snapped fast fighters to the slow actor's timeline after
            // AdvanceGameTime(longSlow), so a quick foe only got one swing during a long hero recovery.
            combatEntity.NextActionTicks += duration;

            // Advance combat time by this action's duration so poison/burn global ticks can use the same clock
            // as action speeds. The background ticker is always started from GameCoordinator, so we cannot
            // gate on IsRunning: stepped combat (Action Lab) often calls GetCurrentGameTime rarely enough that
            // wall-clock deltas never reach TickInterval between DoT checks.
            GameTicker.Instance.AdvanceTicks(duration);
        }

        /// <summary>
        /// One swing in ticks; consumes that swing's per-swing speed mods and any critical-miss penalty:
        /// floor(attack ticks × card length bp × (2 on a critical miss) ÷ (10,000 + SPEED_MOD bp)), then Stagger / Haste.
        /// </summary>
        private static long ComputeDurationTicks(CombatEntity combatEntity, Action action, bool isCriticalMiss)
        {
            var entity = combatEntity.Entity;
            long attackTicks;
            double lengthMultiplier = action.Length;
            double speedModPct = 0;
            bool isFlat = RPGGame.Combat.Calculators.FlatSpeed.Enabled;
            RPGGame.Combat.Calculators.SpeedBreakdown? flat = null;
            
            // Enemy before Character: Enemy subclasses Character (Enemy.GetTotalAttackSpeed honours lab direct stats).
            if (entity is Enemy enemy)
            {
                attackTicks = RPGGame.Combat.FixedMath.ToTicks(enemy.GetTotalAttackSpeed());
                if (isFlat)
                    flat = RPGGame.Combat.Calculators.SpeedCalculator.GetBreakdown(enemy);
            }
            else if (entity is Character character)
            {
                // The swing's WEAPON_SPEED points were cleared with the other consumed mods; put them back while timing it.
                double lastWeaponSpeed = character.Effects.TakeLastSwingWeaponSpeedFlat();
                if (lastWeaponSpeed != 0)
                    character.Effects.ConsumedWeaponSpeedFlat += lastWeaponSpeed;
                attackTicks = RPGGame.Combat.FixedMath.ToTicks(character.GetTotalAttackSpeed());
                if (isFlat)
                    flat = RPGGame.Combat.Calculators.SpeedCalculator.GetBreakdown(character);
                if (lastWeaponSpeed != 0)
                    character.Effects.ConsumedWeaponSpeedFlat -= lastWeaponSpeed;

                // Consumed SPEED_MOD and per-swing item speed: faster = shorter.
                speedModPct += character.Effects.ConsumedSpeedModPercent;
                speedModPct += character.Effects.TakeLastSwingSpeedModPercent();
                speedModPct += CrossWires.ActionSpeedPercent(character, action);
            }
            else if (entity is Environment)
            {
                // Rooms act on their own slow base speed.
                attackTicks = RPGGame.Combat.FixedMath.ToTicks(combatEntity.BaseSpeed);
            }
            else
            {
                attackTicks = RPGGame.Combat.FixedMath.TicksPerSecond;
            }

            // Whole-number SPEED: the action and its speed mods add to SPEED instead of scaling the swing.
            if (entity is Character && isFlat)
            {
                attackTicks = lengthMultiplier <= 0 || flat == null
                    ? 0
                    : RPGGame.Combat.Calculators.SpeedCalculator.FlatActionTicksAt(flat, RPGGame.Combat.Calculators.FlatSpeed.Action(lengthMultiplier) + speedModPct);
                lengthMultiplier = 1.0;
                speedModPct = 0;
            }

            var acc = RPGGame.Combat.FixedMath.Acc.Of(attackTicks).Mul(RPGGame.Combat.FixedMath.ToBp(lengthMultiplier));
            // Critical miss: the swing takes twice as long.
            if (entity is not Environment && (isCriticalMiss || entity.HasCriticalMissPenalty))
                acc.Mul(2 * RPGGame.Combat.FixedMath.One);
            if (speedModPct != 0)
                acc.Div(Math.Max(RPGGame.Combat.FixedMath.One / 10, RPGGame.Combat.FixedMath.One + RPGGame.Combat.FixedMath.PctToBp(speedModPct)));
            long actionTicks = acc.Whole;

            // Stagger (spent) and Haste (TempoStatuses).
            if (entity is not Environment)
                actionTicks = TempoStatuses.AdjustTicks(entity, actionTicks);

            // Clear critical miss penalty after action is executed
            if (entity.HasCriticalMissPenalty)
            {
                entity.HasCriticalMissPenalty = false;
                entity.CriticalMissPenaltyTurns = 0;
            }
            
            return actionTicks;
        }

        public bool IsEntityReady(Actor entity)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return false;

            return combatEntity.NextActionTicks <= GameTicker.Instance.CurrentTicks;
        }

        public double GetTimeUntilReady(Actor entity)
        {
            var combatEntity = entities.FirstOrDefault(e => e.Entity == entity);
            if (combatEntity == null) return 0.0;

            return RPGGame.Combat.FixedMath.TicksToSeconds(Math.Max(0, combatEntity.NextActionTicks - GameTicker.Instance.CurrentTicks));
        }

        /// <summary>Advances the clock; at least one tick, so a wait loop always moves.</summary>
        public void AdvanceTime(double timeAmount)
        {
            GameTicker.Instance.AdvanceTicks(Math.Max(1, RPGGame.Combat.FixedMath.ToTicks(timeAmount)));
        }

        public void Reset()
        {
            entities.Clear();
            GameTicker.Instance.Reset();
        }
        
        public double GetCurrentTime()
        {
            return GameTicker.Instance.GetCurrentGameTime();
        }
        
        public double GetNextReadyTime()
        {
            CombatEntity? nextEntity = null;
            foreach (var entity in entities)
            {
                if (IsEntityAlive(entity.Entity) && (nextEntity == null || entity.NextActionTicks < nextEntity.NextActionTicks))
                    nextEntity = entity;
            }

            if (nextEntity == null)
                return -1.0; // Return -1 to indicate no entities exist

            long now = GameTicker.Instance.CurrentTicks;
            // If the next entity is already ready, return a time slightly in the future
            // to prevent infinite loops in the combat system
            if (nextEntity.NextActionTicks <= now)
                return RPGGame.Combat.FixedMath.TicksToSeconds(now + 10);

            return RPGGame.Combat.FixedMath.TicksToSeconds(nextEntity.NextActionTicks);
        }

        /// <summary>Copy of every entity's readiness (alive or not) for turn-order previews; safe to call from the UI thread.</summary>
        public List<CombatEntity> GetScheduleSnapshot()
        {
            var copy = new List<CombatEntity>(entities.Count);
            foreach (var e in entities.ToArray())
            {
                if (IsEntityAlive(e.Entity))
                    copy.Add(new CombatEntity { Entity = e.Entity, BaseSpeed = e.BaseSpeed, NextActionTicks = e.NextActionTicks });
            }
            return copy;
        }

        public string GetTurnOrderInfo()
        {
            // Optimized: Single pass with manual sorting instead of LINQ
            var aliveEntities = new List<CombatEntity>();
            foreach (var entity in entities)
            {
                if (IsEntityAlive(entity.Entity))
                {
                    aliveEntities.Add(entity);
                }
            }
            
            // Manual insertion sort for small lists (more efficient than LINQ for < 10 items)
            for (int i = 1; i < aliveEntities.Count; i++)
            {
                var key = aliveEntities[i];
                int j = i - 1;
                while (j >= 0 && aliveEntities[j].NextActionTicks > key.NextActionTicks)
                {
                    aliveEntities[j + 1] = aliveEntities[j];
                    j--;
                }
                aliveEntities[j + 1] = key;
            }

            var info = new List<string>();
            long now = GameTicker.Instance.CurrentTicks;
            foreach (var entity in aliveEntities)
            {
                double timeUntilReady = RPGGame.Combat.FixedMath.TicksToSeconds(Math.Max(0, entity.NextActionTicks - now));
                string status = timeUntilReady <= 0.0 ? "READY" : $"Ready in {timeUntilReady:F1}s";
                info.Add($"{entity.Entity.Name}: {status}");
            }

            return string.Join(" | ", info);
        }

        private bool IsEntityAlive(Actor entity)
        {
            if (entity is Character character)
                return character.IsAlive;
            else if (entity is Enemy enemy)
                return enemy.IsAlive;
            else
                return true; // Environment and other entities are always "alive"
        }
    }

    public class CombatEntity
    {
        public Actor Entity { get; set; } = null!;
        public double BaseSpeed { get; set; }
        /// <summary>When this entity next acts, in whole ticks (the scheduler's truth).</summary>
        public long NextActionTicks { get; set; }
        /// <summary>Seconds view of <see cref="NextActionTicks"/> (setting floors to a tick).</summary>
        public double NextActionTime
        {
            get => RPGGame.Combat.FixedMath.TicksToSeconds(NextActionTicks);
            set => NextActionTicks = RPGGame.Combat.FixedMath.ToTicks(value);
        }

        /// <summary>Current combo chain in ticks: time already spent, every swing's time summed, and swing count.</summary>
        internal long ChainCharged, ChainSum;
        internal int ChainCount;
    }
}


