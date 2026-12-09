using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame
{
    public abstract class Actor
    {
        public List<(Action action, double probability)> ActionPool { get; private set; }
        public string Name { get; set; }
        
        // Common effect properties (consolidated from CharacterEffects)
        // Weaken debuff system
        public bool IsWeakened { get; set; } = false; // Whether entity is weakened
        public int WeakenTurns { get; set; } = 0; // Number of turns weakened
        /// <summary>Stored × 10,000 (integer state; <see cref="WeakenMultiplier"/> is the decimal view).</summary>
        public long WeakenMultiplierBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(0.5);
        public double WeakenMultiplier { get => RPGGame.Combat.FixedMath.FromBp(WeakenMultiplierBp); set => WeakenMultiplierBp = RPGGame.Combat.FixedMath.ToBp(value); } // Damage reduction when weakened (50% outgoing damage)
        
        // Stun debuff system
        public bool IsStunned { get; set; } = false; // Whether entity is stunned
        public int StunTurnsRemaining { get; set; } = 0; // Number of turns stunned

        /// <summary>
        /// Opening-roll edge for the current fight (surprise / scouting): the next N attack rolls use 2d20 keep highest.
        /// Consumed in <c>ActionExecutionFlow</c> when the roll is made.
        /// </summary>
        public int EncounterAdvantageRolls { get; set; }

        /// <summary>Consumes one opening advantage roll when available.</summary>
        public bool TryConsumeEncounterAdvantage()
        {
            if (EncounterAdvantageRolls <= 0)
                return false;
            EncounterAdvantageRolls--;
            return true;
        }
        
        // Roll penalty system (for effects like Dust Cloud)
        public int RollPenalty { get; set; } = 0; // Penalty to dice rolls
        public int RollPenaltyTurns { get; set; } = 0; // Attack/spell rolls remaining while penalty applies
        
        /// <summary>Cumulative max-HP poison (%); only increases when poison is applied; global DoT tick reads it without reducing.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="PoisonPercentOfMaxHealth"/> is the decimal view).</summary>
        public long PoisonPercentOfMaxHealthBp { get; set; }
        public double PoisonPercentOfMaxHealth { get => RPGGame.Combat.FixedMath.FromBp(PoisonPercentOfMaxHealthBp); set => PoisonPercentOfMaxHealthBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Whole ticks (integer state; <see cref="LastPoisonTickTime"/> is the seconds view).</summary>
        public long LastPoisonTickTimeTicks { get; set; }
        public double LastPoisonTickTime { get => RPGGame.Combat.FixedMath.TicksToSeconds(LastPoisonTickTimeTicks); set => LastPoisonTickTimeTicks = RPGGame.Combat.FixedMath.ToTicks(value); }

        /// <summary>Burn intensity: global tick deals this much damage, then decays by 1 and merges <see cref="PendingBurnFromHits"/>.</summary>
        public int BurnIntensity { get; set; }
        public int PendingBurnFromHits { get; set; }
        /// <summary>Whole ticks (integer state; <see cref="LastBurnTickTime"/> is the seconds view).</summary>
        public long LastBurnTickTimeTicks { get; set; }
        public double LastBurnTickTime { get => RPGGame.Combat.FixedMath.TicksToSeconds(LastBurnTickTimeTicks); set => LastBurnTickTimeTicks = RPGGame.Combat.FixedMath.ToTicks(value); }

        /// <summary>Acid intensity: global tick deals this much damage and shreds armor by the same amount, then decays like burn.</summary>
        public int AcidIntensity { get; set; }
        public int PendingAcidFromHits { get; set; }
        /// <summary>Whole ticks (integer state; <see cref="LastAcidTickTime"/> is the seconds view).</summary>
        public long LastAcidTickTimeTicks { get; set; }
        public double LastAcidTickTime { get => RPGGame.Combat.FixedMath.TicksToSeconds(LastAcidTickTimeTicks); set => LastAcidTickTimeTicks = RPGGame.Combat.FixedMath.ToTicks(value); }
        /// <summary>Cumulative flat armor shredded by acid ticks this encounter (cleared with temp effects).</summary>
        public int AcidArmorReduction { get; set; }

        /// <summary>Bleed intensity: same decay math as burn, resolved when the afflicted actor takes an action.</summary>
        public int BleedIntensity { get; set; }
        public int PendingBleedFromHits { get; set; }

        /// <summary>
        /// POTENCY from the hero who last hit this foe (base item modifiers, "+20% bleed damage"): status id → percent.
        /// Its bleed / burn / poison / acid ticks are scaled by it (<see cref="DotPotencyMultiplier"/>).
        /// </summary>
        public Dictionary<string, double>? DotPotency { get; set; }

        /// <summary>1 + POTENCY% for <paramref name="status"/> (1 when none).</summary>
        public double DotPotencyMultiplier(string status) =>
            DotPotency != null && DotPotency.TryGetValue(status, out double pct) ? Math.Max(0, 1.0 + pct / 100.0) : 1.0;
        /// <summary>True when bleed intensity or pending bleed from hits is non-zero.</summary>
        public bool IsBleeding => BleedIntensity > 0 || PendingBleedFromHits > 0;
        
        // Damage reduction system
        /// <summary>Stored × 10,000 (integer state; <see cref="DamageReduction"/> is the decimal view).</summary>
        public long DamageReductionBp { get; set; }
        public double DamageReduction { get => RPGGame.Combat.FixedMath.FromBp(DamageReductionBp); set => DamageReductionBp = RPGGame.Combat.FixedMath.ToBp(value); }
        
        // Critical miss system - doubles action speed for next turn
        public bool HasCriticalMissPenalty { get; set; } = false;
        public int CriticalMissPenaltyTurns { get; set; } = 0;
        
        // Advanced status effects (Phase 2)
        public int? HardenStacks { get; set; } = null;
        public int HardenTurns { get; set; } = 0;
        public int? FortifyStacks { get; set; } = null;
        public int FortifyTurns { get; set; } = 0;
        public int? FortifyArmorBonus { get; set; } = null;
        public int? FocusStacks { get; set; } = null;
        public int FocusTurns { get; set; } = 0;
        public int? ExposeStacks { get; set; } = null;
        public int ExposeTurns { get; set; } = 0;
        /// <summary>Expose tier 2: fraction of armor stripped while Exposed (see <see cref="ExposeStatus"/>).</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="ExposeArmorStrip"/> is the decimal view).</summary>
        public long ExposeArmorStripBp { get; set; }
        public double ExposeArmorStrip { get => RPGGame.Combat.FixedMath.FromBp(ExposeArmorStripBp); set => ExposeArmorStripBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int? HPRegenStacks { get; set; } = null;
        public int HPRegenTurns { get; set; } = 0;
        public int? HPRegenAmount { get; set; } = null;
        public bool HasPierce { get; set; } = false;
        public int PierceTurns { get; set; } = 0;
        public int? ReflectStacks { get; set; } = null;
        public int ReflectTurns { get; set; } = 0;
        public int? ReflectPercentage { get; set; } = null;
        public bool IsSilenced { get; set; } = false;
        public int SilenceTurns { get; set; } = 0;
        public int? StatDrainStacks { get; set; } = null;
        public int StatDrainTurns { get; set; } = 0;
        public int? StatDrainAmount { get; set; } = null;
        public bool HasAbsorb { get; set; } = false;
        public int AbsorbTurns { get; set; } = 0;
        public int AbsorbThreshold { get; set; } = 0;
        public int AbsorbedDamage { get; set; } = 0;
        public int? TemporaryHP { get; set; } = null;
        public int TemporaryHPTurns { get; set; } = 0;
        public bool IsConfused { get; set; } = false;
        public int ConfusionTurns { get; set; } = 0;
        /// <summary>Stored × 10,000 (integer state; <see cref="ConfusionChance"/> is the decimal view).</summary>
        public long ConfusionChanceBp { get; set; }
        public double ConfusionChance { get => RPGGame.Combat.FixedMath.FromBp(ConfusionChanceBp); set => ConfusionChanceBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public bool IsMarked { get; set; } = false;
        public int MarkTurns { get; set; } = 0;
        /// <summary>Brittle (TempoStatuses): the next crit against this actor deals more, then it is spent.</summary>
        public int BrittleStacks { get; set; }
        public int BrittleTurns { get; set; }
        /// <summary>Stagger (TempoStatuses): this actor's next action takes longer, then it is spent.</summary>
        public int StaggerStacks { get; set; }
        /// <summary>Haste (TempoStatuses): this actor's actions take less time; one stack falls off per own action.</summary>
        public int HasteStacks { get; set; }
        protected Actor(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Actor name cannot be null or empty", nameof(name));

            Name = name;
            ActionPool = new List<(Action, double)>();
        }

        public virtual void AddAction(Action action, double probability)
        {
            if (probability < 0 || probability > 1)
                throw new ArgumentException("Probability must be between 0 and 1", nameof(probability));

            // Remove any existing action with the same name
            ActionPool.RemoveAll(item => item.action.Name == action.Name);
            ActionPool.Add((action, probability));
        }

        /// <summary>
        /// Adds an action to the action pool, allowing duplicates.
        /// Used when an item has the same action multiple times (e.g., ARCANE ECHO appearing twice).
        /// Each duplicate will have a unique ComboOrder to distinguish it.
        /// </summary>
        public virtual void AddActionAllowDuplicates(Action action, double probability)
        {
            if (probability < 0 || probability > 1)
                throw new ArgumentException("Probability must be between 0 and 1", nameof(probability));

            // Ensure this action has a unique ComboOrder
            // Find the highest ComboOrder for actions with the same name
            int maxComboOrder = ActionPool
                .Where(item => item.action.Name == action.Name)
                .Select(item => item.action.ComboOrder)
                .DefaultIfEmpty(0)
                .Max();

            // Set this action's ComboOrder to be unique
            action.ComboOrder = maxComboOrder + 1;

            // Add without removing existing actions
            ActionPool.Add((action, probability));
        }

        public virtual void RemoveAction(Action action)
        {
            ActionPool.RemoveAll(item => item.action.Name == action.Name && item.action.ComboOrder == action.ComboOrder);
        }

        /// <summary>
        /// Removes all instances of an action by name from the action pool
        /// Used when removing gear that may have added duplicate actions
        /// </summary>
        public virtual void RemoveAllActionsByName(string actionName)
        {
            ActionPool.RemoveAll(item => item.action.Name == actionName);
        }
        
        /// <summary>
        /// Applies a roll penalty to the actor (subtracted from roll bonus on attack/spell rolls).
        /// </summary>
        /// <param name="penalty">Amount to reduce rolls by</param>
        /// <param name="attacksRemaining">How many resolved Attack/Spell rolls keep this penalty; decremented in <see cref="ConsumeRollPenaltyAfterCombatRoll"/>.</param>
        public void ApplyRollPenalty(int penalty, int attacksRemaining)
        {
            RollPenalty = penalty;
            RollPenaltyTurns = Math.Max(0, attacksRemaining);
        }

        /// <summary>
        /// Call after a combat action that used the d20 for hit/miss (one consumption per action; multihit damage still applies <see cref="RollPenalty"/> per damage tick in <see cref="RPGGame.Actions.Execution.MultiHitProcessor"/>).
        /// </summary>
        public void ConsumeRollPenaltyAfterCombatRoll(Action? resolvedAction)
        {
            if (resolvedAction == null) return;
            if (resolvedAction.Type != ActionType.Attack && resolvedAction.Type != ActionType.Spell) return;
            if (RollPenaltyTurns <= 0 || RollPenalty == 0) return;
            RollPenaltyTurns--;
            if (RollPenaltyTurns <= 0)
            {
                RollPenaltyTurns = 0;
                RollPenalty = 0;
            }
        }

        /// <summary>
        /// Confusion lasts for a number of resolved actions; each non-self combat action decrements duration.
        /// </summary>
        /// <summary>Weaken and Focus last for this actor's next resolved actions; each action uses one turn.</summary>
        public void ConsumeOwnActionStatuses()
        {
            if (WeakenTurns > 0)
            {
                WeakenTurns--;
                if (WeakenTurns == 0)
                    IsWeakened = false;
            }
            FocusTurns = TickStackStatus(FocusTurns, 1, () => FocusStacks = null);
            TempoStatuses.AfterOwnAction(this);
        }

        private static int TickStackStatus(int turns, int ticks, System.Action clear)
        {
            if (turns <= 0)
                return 0;
            int left = Math.Max(0, turns - ticks);
            if (left == 0)
                clear();
            return left;
        }

        public void ConsumeConfusionAfterCombatAction(Action? resolvedAction)
        {
            if (!IsConfused || ConfusionTurns <= 0 || resolvedAction == null)
                return;
            if (resolvedAction.Target == TargetType.Self || resolvedAction.Target == TargetType.Environment)
                return;

            ConfusionTurns = Math.Max(0, ConfusionTurns - 1);
            if (ConfusionTurns == 0)
            {
                IsConfused = false;
                ConfusionChance = 0.0;
            }
        }

        public Action? SelectAction()
        {
            if (ActionPool.Count == 0)
                return null;

            // Check if actor is stunned (now works for all actors since stun properties are in base class)
            if (IsStunned)
                return null;

            // Reserve-pool actions are available for combo strip / explicit picks, not default weighted rolls.
            var rollable = ActionPool
                .Where(item => !ActionTagSyncHelper.IsReservePool(item.action.Tags))
                .ToList();
            if (rollable.Count == 0)
                return null;

            double totalProbability = rollable.Sum(item => item.probability);
            if (totalProbability <= 0)
                return rollable.Last().action;

            // Weighted pick: weights in basis points, one draw in [0, total), walk in pool order.
            return RandomUtility.Current.Pick(rollable, item => item.probability).action;
        }

        /// <summary>
        /// Updates temporary effects that decay over time
        /// </summary>
        /// <param name="actionLength">Length of the action in turns</param>
        public virtual void UpdateTempEffects(double actionLength = 1.0)
        {
            // Calculate how many turns this action represents
            double turnsPassed = actionLength / 1.0; // Using 1.0 as default action length
            
            // Update stun effects
            if (StunTurnsRemaining > 0)
            {
                StunTurnsRemaining = Math.Max(0, StunTurnsRemaining - (int)Math.Ceiling(turnsPassed));
                if (StunTurnsRemaining == 0)
                    IsStunned = false;
            }
            
            // Roll penalty uses attack-based consumption (ConsumeRollPenaltyAfterCombatRoll), not time decay here.

            // Weaken, Confusion and Focus change this actor's own swings: consumed after its action
            // (ConsumeOwnActionStatuses), not here, or they expire before the swing they should affect.

            // Incoming-damage statuses cover the opponent's swings until this actor acts again.
            int ticks = (int)Math.Ceiling(turnsPassed);
            HardenTurns = TickStackStatus(HardenTurns, ticks, () => HardenStacks = null);
            ExposeTurns = TickStackStatus(ExposeTurns, ticks, () => { ExposeStacks = null; ExposeArmorStrip = 0; });
            BrittleTurns = TickStackStatus(BrittleTurns, ticks, () => BrittleStacks = 0);
            
            // Update damage reduction decay (per turn, not per action)
            if (DamageReduction > 0)
            {
                DamageReductionBp = Math.Max(0, DamageReductionBp - 1000L * (long)Math.Ceiling(turnsPassed)); // −10% (1,000 bp) per turn
            }
            
            // Update critical miss penalty
            if (CriticalMissPenaltyTurns > 0)
            {
                CriticalMissPenaltyTurns = Math.Max(0, CriticalMissPenaltyTurns - (int)Math.Ceiling(turnsPassed));
                if (CriticalMissPenaltyTurns == 0)
                    HasCriticalMissPenalty = false;
            }

            // Pierce: incoming attacks ignore flat armor while turns remain
            if (PierceTurns > 0)
            {
                PierceTurns = Math.Max(0, PierceTurns - (int)Math.Ceiling(turnsPassed));
                if (PierceTurns == 0)
                    HasPierce = false;
            }
        }
        
        /// <summary>Max HP used for poison % damage ticks (character/enemy override).</summary>
        public virtual int GetMaxHealthForPoisonDot() => 1;

        /// <summary>A DoT ticks when whole ticks since its last tick reach the interval in ticks (500 = 5 s).</summary>
        static bool DotTickDue(double now, double last, double interval) =>
            RPGGame.Combat.FixedMath.ToTicks(now) - RPGGame.Combat.FixedMath.ToTicks(last) >= RPGGame.Combat.FixedMath.ToTicks(interval);

        static double GetStatusDotTickIntervalSeconds()
        {
            double interval = GameConfiguration.Instance.Poison.TickInterval;
            return interval > 0 ? interval : 5.0;
        }

        /// <summary>
        /// Poison: on global tick, deal damage from cumulative % of max HP; stored % is unchanged.
        /// </summary>
        public virtual int ProcessPoison(double currentTime)
        {
            if (PoisonPercentOfMaxHealth <= 0)
                return 0;
            double interval = GetStatusDotTickIntervalSeconds();
            // GameTicker.Reset() zeros combat time; tick stamps can still hold pre-reset wall-clock values.
            // Then currentTime - LastPoisonTickTime is negative and no DoT ever runs until real time catches up.
            if (LastPoisonTickTime > currentTime)
                LastPoisonTickTime = 0;
            if (!DotTickDue(currentTime, LastPoisonTickTime, interval))
                return 0;
            LastPoisonTickTime = currentTime;
            int maxHp = Math.Max(1, GetMaxHealthForPoisonDot());
            return RPGGame.Combat.FixedMath.PctOf(maxHp, PoisonPercentOfMaxHealth);
        }

        /// <summary>
        /// Burn: on global tick, deal current intensity damage, then intensity = max(0, intensity - 1) + pending.
        /// </summary>
        public virtual int ProcessBurn(double currentTime)
        {
            if (BurnIntensity <= 0 && PendingBurnFromHits <= 0)
                return 0;
            double interval = GetStatusDotTickIntervalSeconds();
            if (LastBurnTickTime > currentTime)
                LastBurnTickTime = 0;
            if (!DotTickDue(currentTime, LastBurnTickTime, interval))
                return 0;
            LastBurnTickTime = currentTime;
            int pending = PendingBurnFromHits;
            PendingBurnFromHits = 0;
            int damage = BurnIntensity > 0 ? BurnIntensity : pending;
            if (BurnIntensity > 0)
                BurnIntensity = Math.Max(0, BurnIntensity - 1) + pending;
            else
                BurnIntensity = Math.Max(0, damage - 1);
            return ScaleDotTickDamage(damage);
        }

        /// <summary>
        /// Burn / bleed tick damage × (1 + (level − 1) × <see cref="CombatConfig.DotDamagePerLevel"/>), level = this actor's
        /// (the target's), so a level 1 target takes exactly its intensity. Stacks are flat integers, so without it a
        /// 1-stack bleed did 1 damage at L60. 0 = legacy.
        /// </summary>
        protected int ScaleDotTickDamage(int damage)
        {
            double k = GameConfiguration.Instance.Combat?.DotDamagePerLevel ?? 0;
            if (k <= 0 || damage <= 0)
                return damage;
            int level = this is Character c ? Math.Max(1, c.Level) : 1;
            return (int)RPGGame.Combat.FixedMath.ApplyBp(damage, RPGGame.Combat.FixedMath.One + (level - 1) * RPGGame.Combat.FixedMath.ToBp(k));
        }

        /// <summary>
        /// Acid: on global tick, deal current intensity damage, add that amount to <see cref="AcidArmorReduction"/>,
        /// then intensity = max(0, intensity - 1) + pending (same decay as burn).
        /// </summary>
        public virtual int ProcessAcid(double currentTime)
        {
            if (AcidIntensity <= 0 && PendingAcidFromHits <= 0)
                return 0;
            double interval = GetStatusDotTickIntervalSeconds();
            if (LastAcidTickTime > currentTime)
                LastAcidTickTime = 0;
            if (!DotTickDue(currentTime, LastAcidTickTime, interval))
                return 0;
            LastAcidTickTime = currentTime;
            int pending = PendingAcidFromHits;
            PendingAcidFromHits = 0;
            int damage = AcidIntensity > 0 ? AcidIntensity : pending;
            if (damage > 0)
                AcidArmorReduction += damage;
            if (AcidIntensity > 0)
                AcidIntensity = Math.Max(0, AcidIntensity - 1) + pending;
            else
                AcidIntensity = Math.Max(0, damage - 1);
            return damage;
        }

        /// <summary>
        /// Bleed: same intensity math as burn, invoked when the afflicted actor finishes taking an action (not global tick).
        /// </summary>
        public virtual int ProcessBleedOnAction()
        {
            if (BleedIntensity <= 0 && PendingBleedFromHits <= 0)
                return 0;
            int pending = PendingBleedFromHits;
            PendingBleedFromHits = 0;
            int damage = BleedIntensity > 0 ? BleedIntensity : pending;
            if (BleedIntensity > 0)
                BleedIntensity = Math.Max(0, BleedIntensity - 1) + pending;
            else
                BleedIntensity = Math.Max(0, damage - 1);
            return ScaleDotTickDamage(damage);
        }

        /// <summary>Label for poison DoT messaging (bleed uses a separate pipeline).</summary>
        public virtual string GetDamageTypeText() => "poison";

        /// <summary>Adds poison % of max HP (monotone; only increases).</summary>
        public virtual void ApplyPoisonPercent(double deltaPercent)
        {
            if (deltaPercent <= 0) return;
            PoisonPercentOfMaxHealth += deltaPercent;
        }

        public virtual void QueueBurnFromHit(int amount)
        {
            if (amount <= 0) return;
            PendingBurnFromHits += amount;
        }

        public virtual void QueueAcidFromHit(int amount)
        {
            if (amount <= 0) return;
            PendingAcidFromHits += amount;
        }

        public virtual void QueueBleedFromHit(int amount)
        {
            if (amount <= 0) return;
            PendingBleedFromHits += amount;
        }

        /// <summary>Legacy entry: bleeding maps to <see cref="QueueBleedFromHit"/>; poison maps to <see cref="ApplyPoisonPercent"/>.</summary>
        public virtual void ApplyPoison(int damage, int stacks = 1, bool isBleeding = false)
        {
            int d = Math.Max(1, damage);
            int s = Math.Max(1, stacks);
            if (isBleeding)
                QueueBleedFromHit(d * s);
            else
                ApplyPoisonPercent(s);
        }

        /// <summary>Legacy entry: maps to <see cref="QueueBurnFromHit"/>.</summary>
        public virtual void ApplyBurn(int damage, int stacks = 1)
        {
            int d = Math.Max(1, damage);
            int s = Math.Max(1, stacks);
            QueueBurnFromHit(d * s);
        }

        /// <summary>Legacy entry: maps to <see cref="QueueAcidFromHit"/>.</summary>
        public virtual void ApplyAcid(int damage, int stacks = 1)
        {
            int d = Math.Max(1, damage);
            int s = Math.Max(1, stacks);
            QueueAcidFromHit(d * s);
        }
        
        /// <summary>
        /// Applies weaken debuff to the actor
        /// </summary>
        /// <param name="turns">Number of turns to be weakened</param>
        public virtual void ApplyWeaken(int turns)
        {
            IsWeakened = true;
            WeakenTurns = turns;
        }
        
        /// <summary>
        /// Clears all temporary effects from the actor
        /// </summary>
        public virtual void ClearAllTempEffects()
        {
            PoisonPercentOfMaxHealth = 0;
            LastPoisonTickTime = 0;
            BurnIntensity = 0;
            PendingBurnFromHits = 0;
            LastBurnTickTime = 0;
            AcidIntensity = 0;
            PendingAcidFromHits = 0;
            LastAcidTickTime = 0;
            AcidArmorReduction = 0;
            BleedIntensity = 0;
            PendingBleedFromHits = 0;
            
            // Clear stun effects
            IsStunned = false;
            StunTurnsRemaining = 0;
            
            // Clear weaken effects
            IsWeakened = false;
            WeakenTurns = 0;
            
            // Clear roll penalty effects
            RollPenalty = 0;
            RollPenaltyTurns = 0;
            
            // Clear damage reduction
            DamageReduction = 0.0;

            HasCriticalMissPenalty = false;
            CriticalMissPenaltyTurns = 0;

            BrittleStacks = 0;
            BrittleTurns = 0;
            StaggerStacks = 0;
            HasteStacks = 0;

            HardenStacks = null;
            HardenTurns = 0;
            FortifyStacks = null;
            FortifyTurns = 0;
            FortifyArmorBonus = null;
            FocusStacks = null;
            FocusTurns = 0;
            ExposeStacks = null;
            ExposeTurns = 0;
            ExposeArmorStrip = 0;
            HPRegenStacks = null;
            HPRegenTurns = 0;
            HPRegenAmount = null;
            HasPierce = false;
            PierceTurns = 0;
            ReflectStacks = null;
            ReflectTurns = 0;
            ReflectPercentage = null;
            IsSilenced = false;
            SilenceTurns = 0;
            StatDrainStacks = null;
            StatDrainTurns = 0;
            StatDrainAmount = null;
            HasAbsorb = false;
            AbsorbTurns = 0;
            AbsorbThreshold = 0;
            AbsorbedDamage = 0;
            TemporaryHP = null;
            TemporaryHPTurns = 0;
            IsConfused = false;
            ConfusionTurns = 0;
            ConfusionChance = 0.0;
            IsMarked = false;
            MarkTurns = 0;
            StatusSources.Clear();
        }

        /// <summary>Last action or item that applied a status, keyed by effect id (harden, bleed, …).</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public Dictionary<string, string> StatusSources { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public void NoteStatusSource(string? effectId, string? source)
        {
            if (string.IsNullOrWhiteSpace(effectId) || string.IsNullOrWhiteSpace(source))
                return;
            StatusSources[effectId.Trim()] = source.Trim();
        }

        public string GetStatusSource(string? effectId)
        {
            if (string.IsNullOrWhiteSpace(effectId))
                return "";
            return StatusSources.TryGetValue(effectId.Trim(), out string? source) ? source : "";
        }

        public abstract string GetDescription();

        public override string ToString()
        {
            return $"{Name} - {GetDescription()}";
        }
    }
}

