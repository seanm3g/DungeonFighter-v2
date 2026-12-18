using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using RPGGame.Data;

namespace RPGGame
{
    public interface IComboMemory
    {
        int LastComboActionIdx { get; set; }
    }

    public class Character : Actor, IComboMemory
    {
        // Flag to disable debug output during balance analysis
        public static bool DisableCharacterCreationDebug = false;
        
        // Core components using composition
        public CharacterStats Stats { get; private set; }
        public CharacterEffects Effects { get; private set; }
        public CharacterEquipment Equipment { get; private set; }
        public CharacterProgression Progression { get; private set; }
        public CharacterActions Actions { get; private set; }

        // Extracted managers
        public CharacterHealthManager Health { get; private set; }
        public CharacterCombatCalculator Combat { get; private set; }
        public GameDisplayManager Display { get; set; }

        // NEW: Simplified facade and managers
        public CharacterFacade Facade { get; private set; }
        private readonly EquipmentManager _equipmentManager;
        private readonly LevelUpManager _levelUpManager;
        
        // Session statistics tracking
        public SessionStatistics SessionStats { get; private set; }

        /// <summary>Potion buffs from room search that last for the current dungeon run only.</summary>
        public DungeonSearchBuffState DungeonSearchBuffs { get; } = new();

        /// <summary>Cadence bonuses scoped to the current combat encounter (cleared at combat end).</summary>
        public CadenceScopedBonusState FightCadenceBuffs { get; } = new();

        /// <summary>Cadence bonuses scoped to the current dungeon run (cleared on dungeon exit/completion).</summary>
        public CadenceScopedBonusState DungeonCadenceBuffs { get; } = new();

        /// <summary>
        /// Tags injected onto all equipped/pool actions while gear with <c>grant_action_tag</c> is worn.
        /// Cleared and rebuilt on equip/unequip / action rebuild — never mutates catalog Action instances.
        /// </summary>

        /// <summary>
        /// When true, the hero must see the Training Ground offer (or complete/skip it) before normal weapon selection.
        /// Cleared when the player skips the tutorial or completes the Training Ground run.
        /// </summary>
        public bool PendingPreWeaponTrainingGround { get; set; }

        /// <summary>
        /// Region id where this character is currently located. Legacy saves default to Ancient Forest.
        /// </summary>
        public string CurrentRegionId { get; set; } = GameConstants.DefaultRegionId;

        /// <summary>
        /// Optional dungeon-selection difficulty anchor. When set, offered dungeons scale around this
        /// level instead of the hero's current level. Null uses the hero's level (default).
        /// </summary>
        public int? DungeonDifficultyAnchorLevel { get; set; }

        /// <summary>Standing Defense multiplier (0–5) from the last named action; 1.0 = 100% of Defense. A hit resets to 1.0.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="StandingBlockPercent"/> is the decimal view).</summary>
        public long StandingBlockPercentBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(1.0);
        public double StandingBlockPercent { get => RPGGame.Combat.FixedMath.FromBp(StandingBlockPercentBp); set => StandingBlockPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }

        /// <summary>Action Interaction Lab only: added to <see cref="GetTotalArmor"/> for sandbox tuning (default 0).</summary>
        public int ActionLabArmorBonus { get; set; }

        /// <summary>Action Interaction Lab only: added to <see cref="ComboSequenceMaxHelper.GetEffectiveMax"/> for sandbox tuning (default 0).</summary>
        public int ActionLabActionSlotBonus { get; set; }

        /// <summary>
        /// Strip slot a <c>strip_replace_next</c> swing stood in for; <see cref="IncrementComboStep"/> advances from it
        /// (the replacement action may also sit earlier in the strip). Cleared once used. Not saved.
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public int? ReplacedStripSlot { get; set; }

        // Health properties (delegated to Health manager)
        public int CurrentHealth 
        { 
            get => Health.CurrentHealth; 
            set => Health.CurrentHealth = value; 
        }
        public int MaxHealth 
        { 
            get => Health.MaxHealth; 
            set => Health.MaxHealth = value; 
        }
        public int CurrentArmor
        {
            get => Health.CurrentArmor;
            set => Health.CurrentArmor = value;
        }

        // Turn system constants
        public const double DEFAULT_ACTION_LENGTH = 1.0; // Default action length defines one turn

        public Character(string? name = null, int level = 1)
            : base(name ?? FlavorText.GenerateCharacterName())
        {
            // Initialize components
            Stats = new CharacterStats(level);
            Effects = new CharacterEffects { Owner = this };
            Equipment = new CharacterEquipment();
            Progression = new CharacterProgression(level);
            Actions = new CharacterActions();

            // Initialize managers
            Health = new CharacterHealthManager(this);
            Combat = new CharacterCombatCalculator(this);
            Display = new GameDisplayManager(this, new List<Item>()); // Will be updated with actual inventory later

            // Initialize new managers
            _equipmentManager = new EquipmentManager(this);
            _levelUpManager = new LevelUpManager(this);
            Facade = new CharacterFacade(this);
            
            // Initialize session statistics
            SessionStats = new SessionStatistics();
            SessionStats.StartingLevel = level;

            // Initialize health based on tuning config
            var tuning = GameConfiguration.Instance;
            int baseHealth = tuning.Character.PlayerBaseHealth;
            int healthPerLevel = tuning.Character.HealthPerLevel;
            
            // Fallback to sensible defaults if config values are 0 (e.g., in tests or if config not loaded)
            if (baseHealth <= 0)
            {
                baseHealth = 60; // Default base health
            }
            if (healthPerLevel <= 0)
            {
                healthPerLevel = 3; // Default health per level
            }
            
            Health.MaxHealth = baseHealth + (level - 1) * healthPerLevel;
            Health.CurrentHealth = Health.MaxHealth;

            // Ensure actions are loaded from JSON before adding them
            // This ensures ActionLoader has initialized before we try to get actions
            if (ActionLoader.GetAllActionNames().Count == 0)
            {
                ActionLoader.LoadActions();
            }
            
            // Don't add actions here - they will be added when weapon is equipped
            // Actions will be added via AddWeaponActions when weapon is selected in GameInitializer
            
            // Actions will be added when weapon is equipped in GameInitializer
            // No emergency fallback needed - weapon selection ensures at least one action
        }

        // IComboMemory implementation
        public int LastComboActionIdx 
        { 
            get => Effects.LastComboActionIdx; 
            set => Effects.LastComboActionIdx = value; 
        }

        // Health management (delegated to Health manager)
        public void TakeDamage(int amount) => Health.TakeDamage(amount);
        public List<string> TakeDamageWithNotifications(int amount) => Health.TakeDamageWithNotifications(amount);
        public (int finalDamage, int shieldReduction, bool shieldUsed) CalculateDamageWithShield(int amount) => Health.CalculateDamageWithShield(amount);
        public int GetMaxArmor() => Health.GetMaxArmor();

        /// <summary>Armor lost to hits this dungeon (<see cref="Combat.Calculators.ArmorWear"/>). Not saved: a loaded game is never mid-dungeon.</summary>
        public int ArmorWear { get; set; }
        /// <summary>Reduction percent the last resolved hit on this character used (null before any hit), for the combat log.</summary>
        public int? LastHitArmorPercent { get; set; }
        /// <summary>Armor the last resolved swing wore off, for the combat log.</summary>
        public int LastHitArmorLost { get; set; }
        /// <summary>No-op retained for call-site compatibility; armor is flat DR and does not refresh per room.</summary>
        public void RefreshRoomArmor() => Health.RefreshRoomArmor();
        public void Heal(int amount) => Health.Heal(amount);
        public bool IsAlive => Health.IsAlive;
        public int GetEffectiveMaxHealth() => Health.GetEffectiveMaxHealth();
        public double GetHealthPercentage() => Health.GetHealthPercentage();
        public bool MeetsHealthThreshold(double threshold) => Health.MeetsHealthThreshold(threshold);
        public void ApplyHealthMultiplier(double multiplier) => Health.ApplyHealthMultiplier(multiplier);

        // Equipment management (delegated to EquipmentManager)
        public bool TryEquipItem(
            Item item,
            string slot,
            out Item? replacedItem,
            out string? failureReason,
            bool ignoreAttributeRequirements = false) =>
            _equipmentManager.TryEquipItem(item, slot, out replacedItem, out failureReason, ignoreAttributeRequirements);

        public Item? EquipItem(Item item, string slot) => _equipmentManager.EquipItem(item, slot);
        public Item? UnequipItem(string slot) => _equipmentManager.UnequipItem(slot);

        // UpdateActionsAfterGearChange is now handled by EquipmentManager

        // XP and leveling (delegated to LevelUpManager)
        public void AddXP(int amount) => Facade.AddXP(amount);
        public List<LevelUpInfo> AddXPWithLevelUpInfo(int amount) => Facade.AddXPWithLevelUpInfo(amount);
        public void LevelUp() => _levelUpManager.LevelUp();

        /// <summary>
        /// Action Interaction Lab: apply <paramref name="delta"/> level steps with the same stat, health, and class-point rules as normal <see cref="LevelUp"/>.
        /// Level is clamped to 1–99. Does not print level-up banners.
        /// </summary>
        public void ApplyActionLabLevelDelta(int delta)
        {
            if (delta == 0)
                return;

            const int minLevel = 1;
            const int maxLevel = 99;
            int start = Level;
            int target = Math.Clamp(start + delta, minLevel, maxLevel);
            if (target == start)
                return;

            int steps = target - start;
            if (steps > 0)
            {
                for (int i = 0; i < steps; i++)
                    _levelUpManager.LevelUpWithInfo(levelAlreadyIncremented: false);
            }
            else
            {
                for (int i = 0; i < -steps; i++)
                    _levelUpManager.LevelDownWithInfo();
            }
        }

        // Stat accessors (delegated to Facade)
        public int Strength { get => Facade.Strength; set => Facade.Strength = value; }
        public int Agility { get => Facade.Agility; set => Facade.Agility = value; }
        public int Technique { get => Facade.Technique; set => Facade.Technique = value; }
        public int Intelligence { get => Facade.Intelligence; set => Facade.Intelligence = value; }

        public int Level { get => Facade.Properties.Level; set => Facade.Properties.Level = value; }
        public int XP { get => Facade.Properties.XP; set => Facade.Properties.XP = value; }

        // Equipment accessors (delegated to Facade)
        public List<Item> Inventory => Facade.Properties.Inventory;
        public Item? Head => Facade.Properties.Head;
        public Item? Body => Facade.Properties.Body;
        public Item? Legs => Facade.Properties.Legs;
        public Item? Weapon { get => Facade.Properties.Weapon; set => Facade.Properties.Weapon = value; }
        public Item? Feet => Facade.Properties.Feet;
        public Item? Charm => Facade.Properties.Charm;

        public void AddToInventory(Item item) => Facade.AddToInventory(item);

        /// <summary>Adds a dropped or rewarded item to the bag and records its first-event unlocks (Items, Synergies, LootDepth).</summary>
        public void ReceiveLoot(Item item)
        {
            if (item == null) return;
            AddToInventory(item);
            Unlocks.OnItemReceived(item);
        }

        /// <summary>Which ladder systems have arrived for this character (Rebuild 0.3). Saved with the character.</summary>
        public SystemUnlocks Unlocks { get; set; } = new();

        /// <summary>
        /// Re-checks the state-based first events (strip length, worn materials, skill points) after a level-up,
        /// a gear change or a load. Returns true when something new opened.
        /// </summary>
        public bool RefreshSystemUnlocks()
        {
            bool any = false;
            try { any |= Unlocks.OnStripLengthChanged(ComboSequenceMaxHelper.GetEffectiveMax(this)); } catch { /* config not loaded */ }
            any |= Unlocks.OnEquipmentChanged(new[] { Equipment.Head, Equipment.Body, Equipment.Legs, Equipment.Feet, Equipment.Weapon });
            try
            {
                if (Equipment.Weapon is WeaponItem w)
                    any |= Unlocks.OnSkillPointAvailable(Progression.GetAvailableSkillPoints(w.WeaponType));
            }
            catch { /* skill trees not loaded */ }
            return any;
        }
        public bool RemoveFromInventory(Item item) => Facade.RemoveFromInventory(item);

        // Effects accessors (delegated to Facade)
        public int ComboStep { get => Facade.Properties.ComboStep; set => Facade.Properties.ComboStep = value; }
        
        /// <summary>
        /// Increments ComboStep and wraps it within the combo sequence bounds.
        /// When <see cref="ActionUtilities.UsesOrderedComboSequence"/> is true (effective INT at or above
        /// <see cref="GameConstants.ComboSequenceIntelligenceThreshold"/>), applies combo routing from the last action.
        /// Below that INT threshold, advances linearly to the next strip slot so authored jumps/skips/repeats do not run.
        /// </summary>
        /// <param name="lastAction">The action that was just executed (for routing)</param>
        public void IncrementComboStep(Action? lastAction = null)
        {
            AdvanceComboStep(lastAction);
            // Still in a chain (a plain wrap or a STOP set the step to 0, which ended it): one more action completed.
            if (ComboStep != 0)
                Effects.ChainActionsCompleted++;
        }

        /// <summary>Combo actions completed in the current chain (linear AMP counts these).</summary>
        public int ChainActionsCompleted => Effects.ChainActionsCompleted;

        private void AdvanceComboStep(Action? lastAction)
        {
            var comboActions = GetComboActions();
            if (comboActions.Count == 0)
            {
                // If no combo actions, just increment (shouldn't happen in normal gameplay)
                ComboStep++;
                return;
            }
            
            // Apply combo routing if action has routing properties
            if (lastAction != null && this is Character character)
            {
                // Which strip slot just ran: a strip replacement advances from the slot it replaced; otherwise prefer the
                // current step's slot when it holds this action, so repeated actions (STAB > X > STAB > STAB) do not
                // jump back to their first copy; else the first slot with this action.
                int stepSlot = ComboStep % comboActions.Count;
                int currentSlotIndex;
                if (ReplacedStripSlot is int replaced && replaced >= 0 && replaced < comboActions.Count)
                    currentSlotIndex = replaced;
                else if (stepSlot >= 0 && comboActions[stepSlot].Name == lastAction.Name)
                    currentSlotIndex = stepSlot;
                else
                    currentSlotIndex = comboActions.FindIndex(a => a.Name == lastAction.Name);
                ReplacedStripSlot = null;
                if (currentSlotIndex < 0)
                {
                    // If action not found in combo, use ComboStep as fallback
                    currentSlotIndex = ComboStep % comboActions.Count;
                }

                Entity.Actions.ComboRouting.RoutingResult routingResult =
                    ActionUtilities.UsesOrderedComboSequence(character)
                        ? Entity.Actions.ComboRouting.ComboRouter.RouteCombo(character, lastAction, currentSlotIndex, comboActions)
                        : new Entity.Actions.ComboRouting.RoutingResult
                        {
                            ContinueCombo = true,
                            NextSlotIndex = (currentSlotIndex + 1) % comboActions.Count
                        };
                
                if (!routingResult.ContinueCombo)
                {
                    // Stop combo early - reset to 0
                    ComboStep = 0;
                    return;
                }
                
                // Apply routing to determine next slot
                int nextSlotIndex = routingResult.NextSlotIndex;
                if (nextSlotIndex < 0) nextSlotIndex = 0;
                if (nextSlotIndex >= comboActions.Count) nextSlotIndex = nextSlotIndex % comboActions.Count;
                // Jumped-over slots never fired this run: the strip must not draw them lit (STRIP JUMP to slot 3).
                RPGGame.Actions.Conditional.CombatTriggerContext.GetOrCreateStripState(this)
                    .RecordAdvance(currentSlotIndex, nextSlotIndex);
                
                // Update ComboStep to point to the next slot
                // ComboStep tracks absolute position, so we need to calculate the new absolute step
                // Find the action at nextSlotIndex and set ComboStep to match
                if (nextSlotIndex < comboActions.Count)
                {
                    // Calculate new ComboStep: find how many full cycles we've done, then add the slot index
                    int cycles = ComboStep / comboActions.Count;
                    int newComboStep = (cycles * comboActions.Count) + nextSlotIndex;
                    
                    // STRIP loop (SWITCHBACK, Infinite Loop): back to the opener with the chain still alive, so the step
                    // carries into the next lap instead of resetting (2026-11-29: a loop at the Close was the same as the
                    // plain wrap, which ends the chain).
                    if (routingResult.RoutingAction == Entity.Actions.ComboRouting.ComboRouter.RoutingAction.LoopToStart
                        && nextSlotIndex <= currentSlotIndex)
                    {
                        ComboStep = ((cycles + 1) * comboActions.Count) + nextSlotIndex;
                    }
                    // If the new step would be the same as current, increment to next cycle
                    // This ensures we always advance when IncrementComboStep is called
                    else if (newComboStep == ComboStep)
                    {
                        // We're at the same absolute step, so advance to next cycle
                        ComboStep = ((cycles + 1) * comboActions.Count) + nextSlotIndex;
                    }
                    else
                    {
                        ComboStep = newComboStep;
                    }
                }
                else
                {
                    // Default: just increment and wrap
                    ComboStep = (ComboStep + 1) % comboActions.Count;
                }
            }
            else
            {
                // Default: just increment and wrap
                ComboStep = (ComboStep + 1) % comboActions.Count;
            }
        }
        public double ComboAmplifier => Facade.Properties.ComboAmplifier;
        public int ComboBonus => Facade.Properties.ComboBonus;
        public int TempComboBonus => Facade.Properties.TempComboBonus;
        public int TempComboBonusTurns => Facade.Properties.TempComboBonusTurns;
        public int EnemyRollPenalty => Facade.Properties.EnemyRollPenalty;
        public int EnemyRollPenaltyTurns => Facade.Properties.EnemyRollPenaltyTurns;
        public double SlowMultiplier => Facade.Properties.SlowMultiplier;
        public int SlowTurns => Facade.Properties.SlowTurns;
        public bool HasShield => Facade.Properties.HasShield;
        public int LastShieldReduction => Facade.Properties.LastShieldReduction;
        public bool ComboModeActive => Facade.Properties.ComboModeActive;
        public int TempStrengthBonus => Facade.Properties.TempStrengthBonus;
        public int TempAgilityBonus => Facade.Properties.TempAgilityBonus;
        public int TempTechniqueBonus => Facade.Properties.TempTechniqueBonus;
        public int TempIntelligenceBonus => Facade.Properties.TempIntelligenceBonus;
        public int TempStatBonusTurns => Facade.Properties.TempStatBonusTurns;
        public Action? LastAction => Facade.Properties.LastAction;
        public bool SkipNextTurn => Facade.Properties.SkipNextTurn;
        public bool GuaranteeNextSuccess => Facade.Properties.GuaranteeNextSuccess;
        public int ExtraAttacks => Facade.Properties.ExtraAttacks;
        public int ExtraDamage => Facade.Properties.ExtraDamage;
        public double LengthReduction => Facade.Properties.LengthReduction;
        public int LengthReductionTurns => Facade.Properties.LengthReductionTurns;
        public double ComboAmplifierMultiplier => Facade.Properties.ComboAmplifierMultiplier;
        public int ComboAmplifierTurns => Facade.Properties.ComboAmplifierTurns;
        public int RerollCharges => Facade.Properties.RerollCharges;
        public bool UsedRerollThisTurn => Facade.Properties.UsedRerollThisTurn;

        // Class points accessors (delegated to Facade)
        public int BarbarianPoints => Facade.Properties.BarbarianPoints;
        public int WarriorPoints => Facade.Properties.WarriorPoints;
        public int RoguePoints => Facade.Properties.RoguePoints;
        public int WizardPoints => Facade.Properties.WizardPoints;

        // Combo sequence accessor (delegated to Facade)
        public List<Action> ComboSequence => Facade.Properties.ComboSequence;

        // All other methods delegated to Facade for clean separation
        public List<Action> GetComboActions() => Facade.GetComboActions();
        public List<Action> GetActionPool() => Facade.GetActionPool();
        public void AddToCombo(Action action) => Facade.AddToCombo(action);
        public bool RemoveFromCombo(Action action, bool ignoreWeaponRequirement = false) =>
            Facade.RemoveFromCombo(action, ignoreWeaponRequirement);
        public void InitializeDefaultCombo() => Facade.InitializeDefaultCombo();
        public bool RestoreComboFromActionNames(IReadOnlyList<string> actionNames) => Facade.RestoreComboFromActionNames(actionNames);
        public int GetEffectiveStrength() => Facade.GetEffectiveStrength();
        public int GetEffectiveAgility() => Facade.GetEffectiveAgility();
        public int GetEffectiveTechnique() => Facade.GetEffectiveTechnique();
        public int GetEffectiveIntelligence() => Facade.GetEffectiveIntelligence();
        public int GetEffectivePrimaryAttributeValue() => Facade.GetEffectivePrimaryAttributeValue();
        public int GetAttributeDamageBonus() => Facade.GetAttributeDamageBonus();
        public double GetStrengthDamageMultiplier() => Facade.GetStrengthDamageMultiplier();
        public double GetIntelligenceAmpMultiplier() => Facade.GetIntelligenceAmpMultiplier();
        public double CalculateTurnsFromActionLength(double actionLength) => Facade.CalculateTurnsFromActionLength(actionLength);
        public void RemoveItemActions() => Facade.RemoveItemActions();
        public void ApplyRollBonusesFromGear(Item gear) => Facade.ApplyRollBonusesFromGear(gear);
        public void SetTempComboBonus(int bonus, int turns) => Facade.SetTempComboBonus(bonus, turns);
        public int ConsumeTempComboBonus() => Facade.ConsumeTempComboBonus();
        public void ActivateComboMode() => Facade.ActivateComboMode();
        public void DeactivateComboMode() => Facade.DeactivateComboMode();
        public void ResetCombo() => Facade.ResetCombo();
        public void ApplyStatBonus(int bonus, string statType, int duration) => Facade.ApplyStatBonus(bonus, statType, duration);
        public override void UpdateTempEffects(double actionLength = DEFAULT_ACTION_LENGTH) 
        {
            // Update base class effects (stun, weaken, roll penalty, poison, burn, damage reduction)
            base.UpdateTempEffects(actionLength);
            
            // Update character-specific effects
            Stats.UpdateTempEffects(actionLength);
            Effects.UpdateTempEffects(actionLength);
        }
        public void ApplySlow(double speedReduction, int duration) => Facade.ApplySlow(speedReduction, duration);
        public override void ApplyPoison(int damage, int stacks = 1, bool isBleeding = false) => base.ApplyPoison(damage, stacks, isBleeding);
        public override void ApplyBurn(int damage, int stacks = 1) => base.ApplyBurn(damage, stacks);
        public override void ApplyAcid(int damage, int stacks = 1) => base.ApplyAcid(damage, stacks);
        public void ApplyShield() => Facade.ApplyShield();
        public bool ConsumeShield() => Facade.ConsumeShield();
        public override void ApplyWeaken(int turns) => base.ApplyWeaken(turns);
        public override int GetMaxHealthForPoisonDot() => GetEffectiveMaxHealth();

        public override int ProcessPoison(double currentTime) => base.ProcessPoison(currentTime);
        public override int ProcessBurn(double currentTime) => base.ProcessBurn(currentTime);
        public override int ProcessAcid(double currentTime) => base.ProcessAcid(currentTime);
        /// <summary>Clears encounter-scoped temp state (TURN/ACTION queues, fight cadence, combat status) but preserves dungeon-scoped cadence.</summary>
        public void ClearEncounterTempEffects()
        {
            base.ClearAllTempEffects();
            Effects.ClearAllTempEffects();
            FightCadenceBuffs.Clear();
            Stats.TempStrengthBonus = 0;
            Stats.TempAgilityBonus = 0;
            Stats.TempTechniqueBonus = 0;
            Stats.TempIntelligenceBonus = 0;
            Stats.TempStatBonusTurns = 0;
        }

        /// <summary>Clears dungeon-run scoped cadence bonuses, room-search potion buffs, and material keyword currency.</summary>
        public void ClearDungeonRunTempEffects()
        {
            ArmorWear = 0;
            DungeonCadenceBuffs.Clear();
            CrossWires.ClearDungeonRuleState(this);
            ClearDungeonSearchBuffs();
            Effects.ClearMaterialKeywordBank();
        }

        public override void ClearAllTempEffects()
        {
            ClearEncounterTempEffects();
            ClearDungeonRunTempEffects();
        }

        /// <summary>Clears room-search potion bonuses for the current dungeon run.</summary>
        public void ClearDungeonSearchBuffs() => DungeonSearchBuffs.Clear();

        public bool UseReroll() => Facade.UseReroll();
        public void ResetRerollUsage() => Facade.ResetRerollUsage();
        public void ResetRerollCharges() => Facade.ResetRerollCharges();
        public int GetRemainingRerollCharges() => Facade.GetRemainingRerollCharges();
        public bool UseRerollCharge() => Facade.UseRerollCharge();
        public int GetEquipmentDamageBonus() => Facade.GetEquipmentDamageBonus();
        public int GetEquipmentHealthBonus() => Facade.GetEquipmentHealthBonus();
        public int GetEquipmentRollBonus() => Facade.GetEquipmentRollBonus();
        public int GetMagicFind() => Facade.GetMagicFind();
        public double GetEquipmentAttackSpeedBonus() => Facade.GetEquipmentAttackSpeedBonus();
        public int GetEquipmentHealthRegenBonus() => Facade.GetEquipmentHealthRegenBonus();
        public int GetTotalArmor() => Facade.GetTotalArmor() + ActionLabArmorBonus;
        public int GetTotalRerollCharges() => Facade.GetTotalRerollCharges();
        public int GetModificationMagicFind() => Facade.GetModificationMagicFind();
        public int GetModificationRollBonus() => Facade.GetModificationRollBonus();
        public int GetModificationDamageBonus() => Facade.GetModificationDamageBonus();
        public int GetModificationMultiHitBonus() => Facade.GetModificationMultiHitBonus();
        public double GetModificationMultiHitTotal() => Equipment.GetModificationMultiHitTotal();
        /// <summary>Fractional gear MULTI-HIT meter (0..1); pays one extra hit when it fills.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="GearMultiHitCharge"/> is the decimal view).</summary>
        public long GearMultiHitChargeBp { get; set; }
        public double GearMultiHitCharge { get => RPGGame.Combat.FixedMath.FromBp(GearMultiHitChargeBp); set => GearMultiHitChargeBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Extra hit the meter paid for the swing being resolved (0 or 1).</summary>
        public int GearMultiHitSwingExtra { get; set; }
        public double GetModificationSpeedMultiplier() => Facade.GetModificationSpeedMultiplier();
        public double GetModificationDamageMultiplier() => Facade.GetModificationDamageMultiplier();
        public double GetModificationLifesteal() => Facade.GetModificationLifesteal();
        public int GetModificationGodlikeBonus() => Facade.GetModificationGodlikeBonus();
        public int GetWeaponBleedPerHit() => Facade.GetWeaponBleedPerHit();
        public double GetWeaponPoisonPercentPerHit() => Facade.GetWeaponPoisonPercentPerHit();
        public int GetWeaponBurnPerHit() => Facade.GetWeaponBurnPerHit();
        public int GetWeaponAcidPerHit() => Facade.GetWeaponAcidPerHit();
        public double GetModificationFreezeChance() => Facade.GetModificationFreezeChance();
        public double GetModificationStunChance() => Facade.GetModificationStunChance();
        public double GetModificationUniqueActionChance() => Facade.GetModificationUniqueActionChance();
        public List<string> GetModificationStatusEffects() => Facade.GetModificationStatusEffects();
        public double GetArmorSpikeDamage() => Facade.GetArmorSpikeDamage();
        public List<ArmorStatus> GetEquippedArmorStatuses() => Facade.GetEquippedArmorStatuses();
        public bool HasAutoSuccess() => Facade.HasAutoSuccess();
        public string GetCurrentClass() => Facade.GetCurrentClass();
        public string GetFullNameWithQualifier() => Facade.GetFullNameWithQualifier();
        public int GetNextClassThreshold(string className) => Facade.GetNextClassThreshold(className);
        public string GetClassUpgradeInfo() => Facade.GetClassUpgradeInfo();
        public void AwardClassPoint(WeaponType weaponType) => Facade.AwardClassPoint(weaponType);
        public double GetComboAmplifier() => Facade.GetComboAmplifier();

        /// <summary>HUD: total sheet <c>AMP_MOD</c> (percent points) queued for the next hero damage swing.</summary>
        public double PeekQueuedSheetAmpModPercentForDisplay() =>
            CharacterEffectsState.PeekSheetAmpModPercentQueuedForNextHeroDamageRoll(this);

        public double GetCurrentComboAmplification() => Facade.GetCurrentComboAmplification();
        public double GetNextComboAmplification() => Facade.GetNextComboAmplification();
        public string GetComboInfo() => Facade.GetComboInfo();
        public int GetAttacksPerTurn() => Facade.GetAttacksPerTurn();
        public double GetTotalAttackSpeed() => Facade.GetTotalAttackSpeed();
        public int GetIntelligenceRollBonus() => Facade.GetIntelligenceRollBonus();
        public void SetTechniqueForTesting(int value) => Facade.SetTechniqueForTesting(value);
        public bool MeetsStatThreshold(string statType, double threshold) => Facade.MeetsStatThreshold(statType, threshold);
        public void AddEnvironmentActions(Environment environment) => Facade.AddEnvironmentActions(environment);
        public void ClearEnvironmentActions() => Facade.ClearEnvironmentActions();
        public List<Action> GetAvailableUniqueActions() => Facade.GetAvailableUniqueActions();
        public override string GetDescription() => Facade.GetDescription();
        public override string ToString() => base.ToString();
        public void DisplayCharacterInfo() => Facade.DisplayCharacterInfo();
        public void SaveCharacter(string? characterId = null, string? filename = null, bool markDead = false) => Facade.SaveCharacter(characterId, filename, markDead);
        public Task SaveCharacterAsync(
            string? characterId = null,
            string? filename = null,
            bool markDead = false,
            System.Threading.CancellationToken cancellationToken = default) =>
            Facade.SaveCharacterAsync(characterId, filename, markDead, cancellationToken);
        public static async Task<Character?> LoadCharacterAsync(
            string? characterId = null,
            string? filename = null,
            System.Threading.CancellationToken cancellationToken = default)
        {
            var loaded = await CharacterFacade.LoadCharacterAsync(characterId, filename, cancellationToken).ConfigureAwait(false);
            // Loading always lands at the hub, never mid-dungeon. Saves can be written mid-fight (window close) or
            // before the end-of-dungeon heal, so restore the hub state: run effects cleared and full HP.
            if (loaded != null && loaded.IsAlive)
                DungeonRunRecovery.RestoreAfterLeavingDungeon(loaded);
            return loaded;
        }
        public static void DeleteSaveFile(string? filename = null) => CharacterFacade.DeleteSaveFile(filename);
        
        // Session statistics methods
        public void RecordEnemyDefeat() => SessionStats.RecordEnemyDefeat();
        public void RecordDamageDealt(int damage, bool isCritical = false) => SessionStats.RecordDamageDealt(damage, isCritical);
        public void RecordDamageReceived(int damage) => SessionStats.RecordDamageReceived(damage);
        public void RecordHealingReceived(int healing) => SessionStats.RecordHealingReceived(healing);
        public void RecordAction(bool hit, bool isCritical = false, bool isCriticalMiss = false) => SessionStats.RecordAction(hit, isCritical, isCriticalMiss);
        public void RecordCombo(int comboStep, int comboDamage) => SessionStats.RecordCombo(comboStep, comboDamage);
        public void RecordItemCollected(Item item) => SessionStats.RecordItemCollected(item);
        public void RecordItemEquipped() => SessionStats.RecordItemEquipped();
        public void RecordDungeonCompleted() => SessionStats.RecordDungeonCompleted();
        public void RecordRoomExplored() => SessionStats.RecordRoomExplored();
        public void RecordRoomCleared() => SessionStats.RecordRoomCleared();
        public void RecordEncounterSurvived() => SessionStats.RecordEncounterSurvived();
        public void RecordLevelUp(int newLevel) => SessionStats.RecordLevelUp(newLevel);
        public void RecordXPGain(int xp) => SessionStats.RecordXPGain(xp);
        public void RecordHealthStatus(double healthPercentage) => SessionStats.RecordHealthStatus(healthPercentage);
        public void RecordPerfectCombat() => SessionStats.RecordPerfectCombat();
        public void RecordOneShotKill() => SessionStats.RecordOneShotKill();
        public void EndTurn() => SessionStats.EndTurn();
        public string GetDefeatSummary() => SessionStats.GetDefeatSummary();
        public void ResetSessionStatistics()
        {
            SessionStats = new SessionStatistics
            {
                StartingLevel = Level,
                FinalLevel = Level
            };
        }

        /// <summary>Restores this life's statistics from a save so History bests survive reloads.</summary>
        public void RestoreSessionStatistics(SessionStatistics stats)
        {
            SessionStats = stats ?? throw new ArgumentNullException(nameof(stats));
            SessionStats.CurrentTurnDamage = 0;
        }

        /// <summary>
        /// Heroes and enemies must not carry room/environment hazard actions; those belong on <see cref="Environment"/> only.
        /// The hero (non-<see cref="Enemy"/>) must not gain actions tagged <c>enemy</c>; those are reserved for enemy action pools.
        /// </summary>
        public override void AddAction(Action action, double probability)
        {
            if (action == null || GameDataTagHelper.HasEnvironmentTag(action.Tags))
                return;
            if (this is not Enemy && GameDataTagHelper.HasEnemyTag(action.Tags))
                return;
            base.AddAction(action, probability);
        }

        /// <inheritdoc cref="AddAction"/>
        public override void AddActionAllowDuplicates(Action action, double probability)
        {
            if (action == null || GameDataTagHelper.HasEnvironmentTag(action.Tags))
                return;
            if (this is not Enemy && GameDataTagHelper.HasEnemyTag(action.Tags))
                return;
            base.AddActionAllowDuplicates(action, probability);
        }
    }
}

