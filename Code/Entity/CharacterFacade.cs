using System;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>
    /// Facade pattern for Character to provide a simplified interface
    /// Hides complex internal structure and provides clean, organized access to functionality
    /// </summary>
    public class CharacterFacade
    {
        private readonly Character _character;
        private readonly CharacterPropertyDelegator _properties;
        private readonly EquipmentManager _equipment;
        private readonly LevelUpManager _levelUp;

        public CharacterFacade(Character character)
        {
            _character = character;
            _properties = new CharacterPropertyDelegator(character);
            _equipment = new EquipmentManager(character);
            _levelUp = new LevelUpManager(character);
        }

        // === PROPERTY ACCESS ===
        public CharacterPropertyDelegator Properties => _properties;

        // === HEALTH MANAGEMENT ===
        public void TakeDamage(int amount) => _character.Health.TakeDamage(amount);
        public List<string> TakeDamageWithNotifications(int amount) => _character.Health.TakeDamageWithNotifications(amount);
        public (int finalDamage, int shieldReduction, bool shieldUsed) CalculateDamageWithShield(int amount) => _character.Health.CalculateDamageWithShield(amount);
        public void Heal(int amount) => _character.Health.Heal(amount);
        public bool IsAlive => _character.Health.IsAlive;
        public int GetEffectiveMaxHealth() => _character.Health.GetEffectiveMaxHealth();
        public double GetHealthPercentage() => _character.Health.GetHealthPercentage();
        public bool MeetsHealthThreshold(double threshold) => _character.Health.MeetsHealthThreshold(threshold);
        public void ApplyHealthMultiplier(double multiplier) => _character.Health.ApplyHealthMultiplier(multiplier);

        // === EQUIPMENT MANAGEMENT ===
        public bool TryEquipItem(Item item, string slot, out Item? replacedItem, out string? failureReason) =>
            _character.TryEquipItem(item, slot, out replacedItem, out failureReason);

        public Item? EquipItem(Item item, string slot) => _equipment.EquipItem(item, slot);
        public Item? UnequipItem(string slot) => _equipment.UnequipItem(slot);
        public void AddToInventory(Item item) => _equipment.AddToInventory(item);
        public bool RemoveFromInventory(Item item) => _equipment.RemoveFromInventory(item);

        // === LEVELING AND PROGRESSION ===
        public void AddXP(int amount)
        {
            int oldLevel = _character.Progression.Level;
            _character.Progression.AddXP(amount);

            // Progression.AddXP already incremented Level per threshold; apply rewards without bumping Level again.
            int levelsGained = _character.Progression.Level - oldLevel;
            for (int i = 0; i < levelsGained; i++)
            {
                _levelUp.ApplyProgressionLevelRewardsAndDisplay(oldLevel + i + 1);
            }
        }
        
        /// <summary>
        /// Adds XP and returns level-up information for any levels gained
        /// </summary>
        public List<LevelUpInfo> AddXPWithLevelUpInfo(int amount)
        {
            int oldLevel = _character.Progression.Level;
            _character.Progression.AddXP(amount);
            
            // Apply character-level changes for each level gained and collect info
            int levelsGained = _character.Progression.Level - oldLevel;
            var levelUpInfos = new List<LevelUpInfo>();
            for (int i = 0; i < levelsGained; i++)
            {
                // Level was already incremented by Progression.AddXP(); pass the level this reward step represents
                var levelUpInfo = _levelUp.LevelUpWithInfo(levelAlreadyIncremented: true, displayedNewLevel: oldLevel + i + 1);
                levelUpInfos.Add(levelUpInfo);
            }
            
            return levelUpInfos;
        }

        // === STAT ACCESS ===
        public int Strength 
        { 
            get => _character.Stats.GetEffectiveStrength(
                ExtraAttributeBonus("STR"),
                _character.Equipment.GetModificationGodlikeBonus());
            set => _character.Stats.Strength = value;
        }
        public int Agility 
        { 
            get => _character.Stats.GetEffectiveAgility(ExtraAttributeBonus("AGI"));
            set => _character.Stats.Agility = value;
        }
        public int Technique 
        { 
            get => _character.Stats.GetEffectiveTechnique(ExtraAttributeBonus("TEC"));
            set => _character.Stats.Technique = value;
        }
        public int Intelligence 
        { 
            get => _character.Stats.GetEffectiveIntelligence(ExtraAttributeBonus("INT"));
            set => _character.Stats.Intelligence = value;
        }

        // === EFFECTIVE STAT METHODS ===
        public int GetEffectiveStrength() => _character.Stats.GetEffectiveStrength(
            ExtraAttributeBonus("STR"),
            _character.Equipment.GetModificationGodlikeBonus());
        public int GetEffectiveAgility() => _character.Stats.GetEffectiveAgility(ExtraAttributeBonus("AGI"));
        public int GetEffectiveTechnique() => _character.Stats.GetEffectiveTechnique(ExtraAttributeBonus("TEC"));
        public int GetEffectiveIntelligence() => _character.Stats.GetEffectiveIntelligence(ExtraAttributeBonus("INT"));

        /// <summary>
        /// Gear, consumable/cadence buffs, and standing skill-tree attribute (e.g. Puberty +10 STR).
        /// </summary>
        private int ExtraAttributeBonus(string code)
        {
            int skill = SkillEffectRouter.Instance.GetSkillAttributeBonus(_character, code)
                + MaterialSetController.GetSetAttributeBonus(_character, code.ToUpperInvariant() == "TECH" ? "TEC" : code);
            return code.ToUpperInvariant() switch
            {
                "STR" => _character.Equipment.GetEquipmentStatBonus("STR", _character)
                    + _character.DungeonSearchBuffs.StrengthBonus
                    + _character.FightCadenceBuffs.StrengthBonus
                    + _character.DungeonCadenceBuffs.StrengthBonus
                    + skill,
                "AGI" => _character.Equipment.GetEquipmentStatBonus("AGI", _character)
                    + _character.DungeonSearchBuffs.AgilityBonus
                    + _character.FightCadenceBuffs.AgilityBonus
                    + _character.DungeonCadenceBuffs.AgilityBonus
                    + skill,
                "TEC" => _character.Equipment.GetEquipmentStatBonus("TEC", _character)
                    + _character.DungeonSearchBuffs.TechniqueBonus
                    + _character.FightCadenceBuffs.TechniqueBonus
                    + _character.DungeonCadenceBuffs.TechniqueBonus
                    + skill,
                "INT" => _character.Equipment.GetEquipmentStatBonus("INT", _character)
                    + _character.DungeonSearchBuffs.IntelligenceBonus
                    + _character.FightCadenceBuffs.IntelligenceBonus
                    + _character.DungeonCadenceBuffs.IntelligenceBonus
                    + skill,
                _ => skill
            };
        }

        /// <summary>
        /// Effective value of the character's primary attribute (highest effective stat;
        /// ties prefer STR, then AGI, then TECH, then INT).
        /// </summary>
        public int GetEffectivePrimaryAttributeValue()
        {
            // Every enemy's primary is STR (2026-12-14), so enemy STAT damage reads STR twice like a Barbarian's.
            if (_character is Enemy)
                return GetEffectiveStrength();
            if (HybridTrees.PrimaryAttributeHybrid(_character) is HybridInfo hybrid)
                return HybridTrees.SecondaryAttribute(_character, hybrid);
            string primaryCode = DynamicAttributeCategoryResolver.GetRankedAttributeCodes(_character)[0];
            return primaryCode switch
            {
                DynamicAttributeCategoryResolver.CodeStrength => GetEffectiveStrength(),
                DynamicAttributeCategoryResolver.CodeAgility => GetEffectiveAgility(),
                DynamicAttributeCategoryResolver.CodeTechnique => GetEffectiveTechnique(),
                DynamicAttributeCategoryResolver.CodeIntelligence => GetEffectiveIntelligence(),
                _ => 0
            };
        }

        /// <summary>
        /// Attribute contribution to base damage: floor((effective STR + effective primary) × AttributeDamageScale).
        /// Direct-stat lab enemies use their Damage field only (no double-count / no scale).
        /// </summary>
        public int GetAttributeDamageBonus()
        {
            if (_character is Enemy enemy && enemy.UsesDirectCombatStats())
                return enemy.GetEffectiveStrength();
            if (_character is not Enemy && GameConfiguration.Instance.Combat.StrengthDamagePerPoint > 0)
                return 0;
            int sum = GetEffectiveStrength() + GetEffectivePrimaryAttributeValue();
            double scale = GameConfiguration.Instance.Combat.AttributeDamageScale;
            if (scale <= 0)
                scale = 0.05;
            if (_character is not Enemy)
                scale *= StatDamageBoost(_character); // flat mode: the stat damage boost raises STR's flat damage instead
            return Math.Max(0, RPGGame.Combat.FixedMath.Times(sum, scale));
        }

        /// <summary>
        /// Stat that drives hero damage: STR + the primary, so every class's damage grows with its level points.
        /// A STR-primary hero (Barbarian) counts STR twice.
        /// </summary>
        public int GetDamageAttributeValue() => GetEffectiveStrength() + GetEffectivePrimaryAttributeValue();

        /// <summary>
        /// Damage multiplier from STR + primary (1.0 in legacy flat mode). See <see cref="CombatConfig.StrengthDamagePerPoint"/>.
        /// Enemies use it too since 2026-12-14 (their primary is STR, so it is 1 + 2·STR·k).
        /// </summary>
        public double GetStrengthDamageMultiplier()
        {
            var combat = GameConfiguration.Instance.Combat;
            if (combat.StrengthDamagePerPoint <= 0 || (_character is Enemy direct && direct.UsesDirectCombatStats()))
                return 1.0;
            int str = Math.Max(0, GetDamageAttributeValue());
            return 1.0 + StrengthDamageBonus(str) * StatDamageBoost(_character);
        }

        /// <summary>
        /// STR's damage bonus before the stat damage boost, for S = STR + primary: the curve when
        /// <see cref="CombatConfig.StrengthCurvePower"/> is above 0, else S × <see cref="CombatConfig.StrengthDamagePerPoint"/>.
        /// </summary>
        public static double StrengthDamageBonus(int damageAttribute)
        {
            var combat = GameConfiguration.Instance.Combat;
            int s = Math.Max(0, damageAttribute);
            if (combat.StrengthCurvePower <= 0)
                return s * combat.StrengthDamagePerPoint;
            int end = Math.Max(1, combat.StrengthCurveEnd);
            double left = 1.0 - Math.Min(s, end) / (double)end;
            return combat.StrengthCurveMaxBonus * (1.0 - Math.Pow(left, combat.StrengthCurvePower));
        }

        /// <summary>
        /// The skill effect id that adds to the stat damage boost (TEST_Barbarian_v1 Brute Force, 2026-12-11): its
        /// <c>rankValues</c> are the % per rank.
        /// </summary>
        public const string StatDamageEffectId = "str_damage_pct";

        /// <summary>Passive rule stat for the stat damage boost: <c>WHILE -> STATDMG n%</c> on items, skills or cards.</summary>
        public const string StatDamageStat = "STATDMG";

        /// <summary>The stat damage boost in %: the <see cref="StatDamageEffectId"/> skill rank (Brute Force), every
        /// passive <c>STATDMG n%</c> line, <c>GRANT STATDMG n%</c> for the fight / dungeon / turns, and this swing's
        /// <c>GRANT STATDMG n% FOR rolls|slots</c>. Any source adds here.</summary>
        public static double StatDamageBoostPercent(Character hero) =>
            hero is Enemy ? 0
                : SkillRanks.RankValue(hero, StatDamageEffectId) + CrossWires.Passive(hero, StatDamageStat)
                  + CadenceScopedBuffApplicator.StatDamageBoostPercent(hero) + hero.Effects.ConsumedStatDamageModPercent;

        /// <summary>× on the damage STR + primary gives: 1 + <see cref="StatDamageBoostPercent"/> / 100, never below 0.</summary>
        public static double StatDamageBoost(Character hero) =>
            Math.Max(0, 1.0 + StatDamageBoostPercent(hero) / 100.0);

        /// <summary>Hero AMP multiplier from INT (1.0 for enemies or when off). See <see cref="CombatConfig.IntelligenceAmpPerPoint"/>.</summary>
        public double GetIntelligenceAmpMultiplier()
        {
            var combat = GameConfiguration.Instance.Combat;
            if (_character is Enemy || combat.IntelligenceAmpPerPoint <= 0 || GameConfiguration.Instance.ComboSystem.SingleAmpFormula)
                return 1.0;
            int intel = Math.Max(0, GetEffectiveIntelligence());
            return 1.0 + intel * combat.IntelligenceAmpPerPoint;
        }

        // === ACTION MANAGEMENT ===
        public List<Action> GetComboActions() => _character.Actions.GetComboActions();
        public List<Action> GetActionPool() => _character.Actions.GetActionPool(_character);
        public void AddToCombo(Action action)
        {
            int max = ComboSequenceMaxHelper.GetEffectiveMax(_character);
            if (_character.GetComboActions().Count >= max)
                return;

            _character.Actions.AddToCombo(action, max);
            // Reset combo step to first action when actions are added to combo
            _character.ComboStep = 0;
        }
        /// <param name="ignoreWeaponRequirement">When true, skips the required-weapon-basic guard (used when rebuilding the whole sequence, e.g. reorder).</param>
        /// <returns>False when the action is the required weapon basic for the equipped weapon and cannot be removed.</returns>
        public bool RemoveFromCombo(Action action, bool ignoreWeaponRequirement = false)
        {
            if (!ignoreWeaponRequirement && !WeaponRequiredComboAction.CanRemoveFromCombo(_character, action))
                return false;
            _character.Actions.RemoveFromCombo(action);
            // Reset combo step to first action when actions are removed from combo
            _character.ComboStep = 0;
            return true;
        }
        public void InitializeDefaultCombo() => _character.Actions.InitializeDefaultCombo(_character, _character.Equipment.Weapon);
        /// <summary>Sets the combo sequence to <paramref name="actions"/> in order, uncapped, and restarts at slot 1.</summary>
        public void SetComboSequenceInOrder(IEnumerable<Action> actions)
        {
            _character.Actions.SetComboSequenceInOrder(actions);
            _character.ComboStep = 0;
        }
        public bool RestoreComboFromActionNames(IReadOnlyList<string> actionNames) => _character.Actions.RestoreComboFromActionNames(_character, actionNames);
        public double CalculateTurnsFromActionLength(double actionLength) => _character.Actions.CalculateTurnsFromActionLength(actionLength);
        public void RemoveItemActions() => _character.Actions.RemoveItemActions(_character);
        public void ApplyRollBonusesFromGear(Item gear) => _character.Actions.ApplyRollBonusesFromGear(_character, gear);

        // === EFFECT MANAGEMENT ===
        public void SetTempComboBonus(int bonus, int turns) => _character.Effects.SetTempComboBonus(bonus, turns);
        public int ConsumeTempComboBonus() => _character.Effects.ConsumeTempComboBonus();
        public void ActivateComboMode() => _character.Effects.ActivateComboMode();
        public void DeactivateComboMode() => _character.Effects.DeactivateComboMode();
        public void ResetCombo() => _character.Effects.ResetCombo();
        public void ApplyStatBonus(int bonus, string statType, int duration)
        {
            string resolved = statType;
            string? concrete = DynamicAttributeCategoryResolver.TryResolveToConcreteStatCode(_character, statType);
            if (concrete != null)
                resolved = concrete;
            _character.Stats.ApplyStatBonus(bonus, resolved, duration);
        }
        public void UpdateTempEffects(double actionLength = 1.0)
        {
            // Update base class effects directly (avoid circular call)
            _character.Stats.UpdateTempEffects(actionLength);
            _character.Effects.UpdateTempEffects(actionLength);
            // Update base Actor effects (stun, weaken, roll penalty, poison, burn, damage reduction)
            double turnsPassed = actionLength / 1.0; // Using 1.0 as default action length
            
            // Update stun effects
            if (_character.StunTurnsRemaining > 0)
            {
                _character.StunTurnsRemaining = Math.Max(0, _character.StunTurnsRemaining - (int)Math.Ceiling(turnsPassed));
                if (_character.StunTurnsRemaining == 0)
                    _character.IsStunned = false;
            }
            
            // Roll penalty: attack-based consumption in Actor.ConsumeRollPenaltyAfterCombatRoll (not time decay).

            // Update weaken debuff
            if (_character.WeakenTurns > 0)
            {
                _character.WeakenTurns = Math.Max(0, _character.WeakenTurns - (int)Math.Ceiling(turnsPassed));
                if (_character.WeakenTurns == 0)
                {
                    _character.IsWeakened = false;
                }
            }
            
            // Poison %, burn intensity, and bleed intensity do not decay from action length (see global DoT tick / bleed-on-action).
        }
        public void ApplySlow(double speedReduction, int duration) => _character.Effects.ApplySlow(speedReduction, duration);
        public void ApplyPoison(int damage, int stacks = 1, bool isBleeding = false) => _character.ApplyPoison(damage, stacks, isBleeding);
        public void ApplyBurn(int damage, int stacks = 1) => _character.ApplyBurn(damage, stacks);
        public void ApplyAcid(int damage, int stacks = 1) => _character.ApplyAcid(damage, stacks);
        public void ApplyShield() => _character.Effects.ApplyShield();
        public bool ConsumeShield() => _character.Effects.ConsumeShield();
        public void ApplyWeaken(int turns) => _character.ApplyWeaken(turns);
        public int ProcessPoison(double currentTime) => _character.ProcessPoison(currentTime);
        public int ProcessBurn(double currentTime) => _character.ProcessBurn(currentTime);
        public int ProcessAcid(double currentTime) => _character.ProcessAcid(currentTime);
        public void ClearAllTempEffects() => _character.ClearAllTempEffects();
        public void ClearEncounterTempEffects() => _character.ClearEncounterTempEffects();
        public void ClearDungeonRunTempEffects() => _character.ClearDungeonRunTempEffects();
        public void ClearDungeonSearchBuffs() => _character.ClearDungeonSearchBuffs();
        public bool UseReroll() => _character.Effects.UseReroll();
        public void ResetRerollUsage() => _character.Effects.ResetRerollUsage();
        public void ResetRerollCharges() => _character.Effects.ResetRerollCharges();
        public int GetRemainingRerollCharges() => _character.Effects.GetRemainingRerollCharges(_character.Equipment.GetTotalRerollCharges());
        public bool UseRerollCharge() => _character.Effects.UseRerollCharge();

        // === EQUIPMENT BONUSES ===
        public int GetEquipmentDamageBonus() => _character.Equipment.GetEquipmentDamageBonus(_character);
        public int GetEquipmentHealthBonus() => _character.Equipment.GetEquipmentHealthBonus(_character);
        public int GetEquipmentRollBonus() => _character.Equipment.GetEquipmentRollBonus(_character);
        /// <summary>Gear magic find plus passive FIND n rules (2026-11-29).</summary>
        public int GetMagicFind() => _character.Equipment.GetMagicFind(_character) + RPGGame.Combat.FixedMath.Units(CrossWires.Passive(_character, "FIND"));
        public double GetEquipmentAttackSpeedBonus() => _character.Equipment.GetEquipmentAttackSpeedBonus(_character);
        public int GetEquipmentHealthRegenBonus() => _character.Equipment.GetEquipmentHealthRegenBonus(_character);
        public int GetTotalArmor() => _character.Equipment.GetTotalArmor(_character);
        public int GetTotalRerollCharges() => _character.Equipment.GetTotalRerollCharges();
        public int GetModificationMagicFind() => _character.Equipment.GetModificationMagicFind();
        public int GetModificationRollBonus() => _character.Equipment.GetModificationRollBonus();
        public int GetModificationDamageBonus() => _character.Equipment.GetModificationDamageBonus();
        public int GetModificationMultiHitBonus() => _character.Equipment.GetModificationMultiHitBonus();
        public double GetModificationSpeedMultiplier() => _character.Equipment.GetModificationSpeedMultiplier();
        public double GetModificationDamageMultiplier() => _character.Equipment.GetModificationDamageMultiplier();
        public double GetModificationLifesteal() => _character.Equipment.GetModificationLifesteal();
        public int GetModificationGodlikeBonus() => _character.Equipment.GetModificationGodlikeBonus();
        public int GetWeaponBleedPerHit() => _character.Equipment.GetWeaponBleedPerHit();
        public double GetWeaponPoisonPercentPerHit() => _character.Equipment.GetWeaponPoisonPercentPerHit();
        public int GetWeaponBurnPerHit() => _character.Equipment.GetWeaponBurnPerHit();
        public int GetWeaponAcidPerHit() => _character.Equipment.GetWeaponAcidPerHit();
        public double GetModificationFreezeChance() => _character.Equipment.GetModificationFreezeChance();
        public double GetModificationStunChance() => _character.Equipment.GetModificationStunChance();
        public double GetModificationUniqueActionChance() => _character.Equipment.GetModificationUniqueActionChance();
        public List<string> GetModificationStatusEffects() => _character.Equipment.GetModificationStatusEffects();
        public double GetArmorSpikeDamage() => _character.Equipment.GetArmorSpikeDamage();
        public List<ArmorStatus> GetEquippedArmorStatuses() => _character.Equipment.GetEquippedArmorStatuses();
        public bool HasAutoSuccess() => _character.Equipment.HasAutoSuccess();

        // === PROGRESSION ===
        public string GetCurrentClass() =>
            AttributeClassNameComposer.ComposeDisplayClass(
                _character.Progression,
                GameConfiguration.Instance.ClassPresentation);

        public string GetFullNameWithQualifier() =>
            _character.Progression.GetFullNameWithQualifier(_character.Name, _character.Stats);
        public int GetNextClassThreshold(string className) => _character.Progression.GetNextClassThreshold(className);
        public string GetClassUpgradeInfo() => _character.Progression.GetClassUpgradeInfo();
        public void AwardClassPoint(WeaponType weaponType) => _character.Progression.AwardClassPoint(weaponType);

        // === COMBAT CALCULATIONS ===
        public double GetComboAmplifier() => _character.Combat.GetComboAmplifier();
        public double GetCurrentComboAmplification() => _character.Combat.GetCurrentComboAmplification();
        public double GetNextComboAmplification() => _character.Combat.GetNextComboAmplification();
        public string GetComboInfo() => _character.Combat.GetComboInfo();
        public int GetAttacksPerTurn() => _character.Combat.GetAttacksPerTurn();
        public double GetTotalAttackSpeed() => _character.Combat.GetTotalAttackSpeed();
        public int GetIntelligenceRollBonus() => _character.Combat.GetIntelligenceRollBonus();
        public void SetTechniqueForTesting(int value) => _character.Combat.SetTechniqueForTesting(value);
        public bool MeetsStatThreshold(string statType, double threshold) => _character.Combat.MeetsStatThreshold(statType, threshold);

        // === ENVIRONMENT ACTIONS ===
        public void AddEnvironmentActions(Environment environment) => _character.Actions.AddEnvironmentActions(_character, environment);
        public void ClearEnvironmentActions() => _character.Actions.ClearEnvironmentActions(_character);

        // === UNIQUE ACTIONS ===
        public List<Action> GetAvailableUniqueActions() => _character.Actions.GetAvailableUniqueActions(_character.Weapon as WeaponItem);

        // === DISPLAY METHODS ===
        public string GetDescription() => _character.Display.GetDescription();
        public void DisplayCharacterInfo() => _character.Display.DisplayCharacterInfo();

        // === SAVE/LOAD METHODS ===
        public void SaveCharacter(string? characterId = null, string? filename = null, bool markDead = false) => CharacterSaveManager.SaveCharacter(_character, characterId, filename, markDead);
        public Task SaveCharacterAsync(
            string? characterId = null,
            string? filename = null,
            bool markDead = false,
            System.Threading.CancellationToken cancellationToken = default) =>
            CharacterSaveManager.SaveCharacterAsync(_character, characterId, filename, markDead, cancellationToken);
        public static async Task<Character?> LoadCharacterAsync(
            string? characterId = null,
            string? filename = null,
            System.Threading.CancellationToken cancellationToken = default) =>
            await CharacterSaveManager.LoadCharacterAsync(characterId, filename, cancellationToken).ConfigureAwait(false);
        public static void DeleteSaveFile(string? filename = null) => CharacterSaveManager.DeleteSaveFile(filename);

        // === DIRECT ACCESS TO UNDERLYING CHARACTER ===
        public Character Character => _character;
    }
}


