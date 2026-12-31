using System;
using System.Collections.Generic;
using Avalonia.Media;
using RPGGame.UI.ColorSystem;

namespace RPGGame
{
    /// <summary>
    /// Manages character health, healing, damage, and health-related calculations
    /// Extracted from Character class to follow Single Responsibility Principle
    /// </summary>
    public class CharacterHealthManager
    {
        private readonly Character character;

        public CharacterHealthManager(Character character)
        {
            this.character = character;
        }

        // Health properties
        private int _currentHealth;
        public int CurrentHealth 
        { 
            get
            {
                if (character is Enemy packEnemy && packEnemy.IsPack)
                    return packEnemy.PackCurrentHealth;
                return _currentHealth;
            }
            set 
            {
                if (character is Enemy packEnemy && packEnemy.IsPack && !RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
                {
                    int maxHealth = GetEffectiveMaxHealth();
                    if (value >= maxHealth)
                        packEnemy.RestorePackFull();
                    else
                        packEnemy.AssignPackHealth(value);
                    _currentHealth = packEnemy.PackCurrentHealth;
                    return;
                }

                int max = GetEffectiveMaxHealth();
                if (RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
                    _currentHealth = Math.Min(value, max);
                else
                    _currentHealth = Math.Max(0, Math.Min(value, max));
            }
        }
        private int _maxHealth;
        public int MaxHealth
        {
            get => _maxHealth;
            set
            {
                _maxHealth = value;
                if (character is Enemy packEnemy && packEnemy.IsPack && value > 0 && packEnemy.PackMaxHealth != value)
                    packEnemy.ResizePack(value);
            }
        }

        /// <summary>
        /// Effective armor for display/compat: signed armor from gear and combat modifiers, worn down by
        /// hits for the dungeon (<see cref="Combat.Calculators.ArmorWear"/>). Prefer <see cref="GetMaxArmor"/> /
        /// <see cref="GetEffectiveArmor"/> for new code.
        /// </summary>
        public int CurrentArmor
        {
            get => GetEffectiveArmor();
            set { /* Armor is derived from gear/effects; kept for save/API compatibility. */ }
        }

        /// <summary>Armor rating now; same as <see cref="GetEffectiveArmor"/>.</summary>
        public int GetMaxArmor() => GetEffectiveArmor();

        /// <summary>Armor rating now: <see cref="GetFullArmor"/> − dungeon wear, then Expose strip and acid (acid can push it below 0).</summary>
        public int GetEffectiveArmor()
        {
            int armor = GetFullArmor();
            if (armor > 0)
                {
                // Dungeon wear is on the other armor only: hits spend fight armor (guard) directly (ArmorWear.Take).
                int guard = Math.Min(armor, BarbarianKit.GuardArmor(character));
                armor = Math.Max(0, armor - guard - character.ArmorWear) + guard;
            }
            // Sunder (BarbarianKit) stacks, like acid, can push armor below 0.
            return ExposeStatus.ApplyArmorStrip(character, armor) - Math.Max(0, character.AcidArmorReduction)
                - BarbarianKit.ShredArmor(character);
        }

        /// <summary>Armor before wear, strip and acid: gear (or the enemy's armor) + base + level + fortify + ARMOR rules.</summary>
        public int GetFullArmor()
        {
            int max = character is Enemy enemy
                ? enemy.Armor
                : character.GetTotalArmor();
            if (character is not Enemy)
            {
                max += Math.Max(0, GameConfiguration.Instance.Combat.PlayerBaseArmor);
                max += Math.Max(0, character.Level) * Math.Max(0, GameConfiguration.Instance.Combat.PlayerArmorPerLevel);
            }
            if (character.FortifyArmorBonus is int fortifyBonus && fortifyBonus > 0)
                max += fortifyBonus;
            max += CrossWires.ArmorFlat(character); // WHILE -> ARMOR n (flat), e.g. Level 2 - Barbarian
            max += BarbarianKit.GuardArmor(character); // Iron Will: armor gained on connects, for the fight
            // WHILE -> ARMOR n%: hero rules, and an enemy's written lines (2026-11-28).
            double rulePct = CrossWires.Passive(character, "ARMOR");
            // A percent only changes positive armor, and never reaches immunity by itself.
            if (rulePct != 0 && max > 0)
            {
                int scaled = Math.Max(0, max + RPGGame.Combat.FixedMath.PctOf(max, rulePct));
                max = scaled > max
                    ? Math.Max(max, (int)Math.Min(scaled, Combat.Calculators.ClassDefenseCalculator.MultiplierCap()))
                    : scaled;
            }
            return max;
        }

        /// <summary>
        /// No-op retained for call-site compatibility. Armor wear lasts for the dungeon and does not refresh per room.
        /// </summary>
        public void RefreshRoomArmor() { }

        /// <summary>
        /// Makes the character take damage with shield and damage reduction calculations
        /// </summary>
        /// <param name="amount">Base damage amount</param>
        public void TakeDamage(int amount)
        {
            TakeDamageWithNotifications(amount);
        }

        /// <summary>
        /// Makes the character take damage and returns notification messages.
        /// Attack armor mitigation is applied in <see cref="Combat.Calculators.DamageCalculator"/>;
        /// this path still applies shield and percent damage reduction for non-attack damage sources.
        /// </summary>
        /// <param name="amount">Base damage amount</param>
        /// <returns>List of notification messages</returns>
        public List<string> TakeDamageWithNotifications(int amount)
        {
            var report = Combat.Analytics.DamageLedger.Report;
            int before = CurrentHealth;
            var notes = TakeDamageCore(amount);
            // ONLETHAL (2026-11-28): a blow that would kill resolves its cheat-death rules first.
            if (before > 0 && CurrentHealth <= 0)
            {
                // OVERKILL (2026-11-29): damage past the HP the blow needed.
                Combat.Rules.Tallies.LastOverkill = Math.Max(0, amount - before);
                Combat.Events.StateEvents.OnLethal(character, before);
                // KILLS: the foe facing this one counts the kill.
                if (CurrentHealth <= 0 && Combat.Events.HeroEventHub.CurrentTarget(character) is Character killer && !ReferenceEquals(killer, character))
                    Combat.Rules.Tallies.Count(killer, "KILLS");
            }
            report?.Invoke(character, before - CurrentHealth, Combat.Analytics.DamageLedger.CurrentSource);
            Combat.Events.StateEvents.OnHealthChanged(character, before, CurrentHealth); // ONHPBELOW / ONHEAL (2026-11-28)
            return notes;
        }

        private List<string> TakeDamageCore(int amount)
        {
            int originalAmount = amount;
            bool shieldUsed = false;
            character.Effects.LastArmorAbsorbed = 0;

            // Apply shield damage reduction (50% reduction) if shield is active
            if (character.Effects.HasShield)
            {
                int reducedAmount = amount / 2; // Reduce damage by half (floor)
                int shieldReduction = amount - reducedAmount;
                amount = reducedAmount;
                character.Effects.HasShield = false; // Consume the shield
                shieldUsed = true;

                // Display shield message using ColoredText
                var shieldBuilder = new ColoredTextBuilder();
                shieldBuilder.Add("[", Colors.White);
                shieldBuilder.Add(character.Name, ColorPalette.Player);
                shieldBuilder.Add("]'s Arcane Shield reduces damage by ", Colors.White);
                shieldBuilder.Add(shieldReduction.ToString(), ColorPalette.Success);
                shieldBuilder.Add("!", Colors.White);
                // Pass character for multi-character support
                TextDisplayIntegration.DisplayCombatAction(shieldBuilder.Build(), new List<ColoredText>(), null, null, character);
            }

            // Apply damage reduction if active
            if (character.DamageReduction > 0)
            {
                amount = (int)RPGGame.Combat.FixedMath.ApplyBp(amount, Math.Max(0, RPGGame.Combat.FixedMath.One - character.DamageReductionBp));
            }

            // Temporary HP soaks damage before real HP (2026-12-06: it was granted by cards, skills, CASH and gear
            // but no damage path ever spent it).
            if (amount > 0)
                amount -= Stores.Spend(character, "temphp", amount);

            if (amount < 0)
            {
                if (character is Enemy healingPack && healingPack.IsPack && !RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
                {
                    healingPack.HealLivingBodies(-amount);
                    _currentHealth = healingPack.PackCurrentHealth;
                    return new List<string>();
                }
                CurrentHealth = Math.Min(GetEffectiveMaxHealth(), CurrentHealth - amount);
                return new List<string>();
            }

            if (character is Enemy packEnemy && packEnemy.IsPack && !RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
            {
                packEnemy.DamageFrontBody(amount);
                _currentHealth = packEnemy.PackCurrentHealth;
            }
            else if (RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
                CurrentHealth -= amount;
            else
                CurrentHealth = Math.Max(0, CurrentHealth - amount);

            // Store shield usage for display purposes
            if (shieldUsed)
            {
                character.Effects.LastShieldReduction = originalAmount - amount;
            }

            // Check for health milestones and leadership changes
            // Note: Health milestone checking is now handled by CombatManager
            return new List<string>(); // Return empty list since milestone checking moved to CombatManager
        }

        /// <summary>
        /// Calculates damage with shield reduction without actually applying it
        /// </summary>
        /// <param name="amount">Base damage amount</param>
        /// <returns>Tuple of (final damage, shield reduction, shield used)</returns>
        public (int finalDamage, int shieldReduction, bool shieldUsed) CalculateDamageWithShield(int amount)
        {
            int originalAmount = amount;
            bool shieldUsed = false;
            int shieldReduction = 0;

            // Apply shield damage reduction (50% reduction) if shield is active
            if (character.Effects.HasShield)
            {
                int reducedAmount = amount / 2; // Reduce damage by half (floor)
                shieldReduction = amount - reducedAmount;
                amount = reducedAmount;
                shieldUsed = true;
            }

            // Apply damage reduction if active
            if (character.DamageReduction > 0)
            {
                amount = (int)RPGGame.Combat.FixedMath.ApplyBp(amount, Math.Max(0, RPGGame.Combat.FixedMath.One - character.DamageReductionBp));
            }

            int armor = GetEffectiveArmor();
            if (amount > 0 && armor > 0)
                amount = Math.Max(0, amount - armor);

            return (amount, shieldReduction, shieldUsed);
        }

        /// <summary>
        /// Heals the character by the specified amount
        /// </summary>
        /// <param name="amount">Amount to heal</param>
        public void Heal(int amount)
        {
            if (amount <= 0)
                return;
            int before = CurrentHealth;
            if (character is Enemy packEnemy && packEnemy.IsPack && !RPGGame.Tuning.DeveloperSimMode.ContinuePastZeroHp)
            {
                packEnemy.HealLivingBodies(amount);
                _currentHealth = packEnemy.PackCurrentHealth;
            }
            else
                CurrentHealth = Math.Min(GetEffectiveMaxHealth(), CurrentHealth + amount);
            // OVERHEAL (2026-11-29): the part of the heal past max HP.
            Combat.Rules.Tallies.LastOverheal = Math.Max(0, amount - (CurrentHealth - before));
            Combat.Events.StateEvents.OnHealthChanged(character, before, CurrentHealth); // ONHEAL (2026-11-28)
        }

        /// <summary>
        /// Checks if the character is alive
        /// </summary>
        public bool IsAlive => CurrentHealth > 0;

        /// <summary>
        /// Gets the effective maximum health including equipment bonuses
        /// </summary>
        /// <returns>Effective maximum health</returns>
        public int GetEffectiveMaxHealth()
        {
            int max = MaxHealth + character.Equipment.GetEquipmentHealthBonus(character);
            // MAXHP rules and grants (2026-11-29; heroes only).
            if (character is not Enemy)
                max += Combat.Rules.MaxHpBonus.For(character, max);
            return max;
        }

        /// <summary>
        /// Gets the current health percentage
        /// </summary>
        /// <returns>Health percentage as a decimal (0.0 to 1.0)</returns>
        public double GetHealthPercentage()
        {
            int effectiveMaxHealth = GetEffectiveMaxHealth();
            // Handle division by zero when max health is 0
            if (effectiveMaxHealth <= 0)
            {
                return 0.0;
            }
            return (double)CurrentHealth / effectiveMaxHealth;
        }

        /// <summary>
        /// Checks if the character meets a health threshold
        /// </summary>
        /// <param name="threshold">Health threshold (0.0 to 1.0)</param>
        /// <returns>True if health percentage is at or below threshold</returns>
        public bool MeetsHealthThreshold(double threshold)
        {
            return GetHealthPercentage() <= threshold;
        }

        /// <summary>
        /// Applies a health multiplier to maximum health
        /// </summary>
        /// <param name="multiplier">Health multiplier</param>
        public void ApplyHealthMultiplier(double multiplier)
        {
            MaxHealth = RPGGame.Combat.FixedMath.Times(MaxHealth, multiplier);
            CurrentHealth = MaxHealth;
        }

        /// <summary>
        /// Adjusts current health when equipment changes affect maximum health
        /// </summary>
        /// <param name="oldMaxHealth">Previous maximum health</param>
        /// <param name="newMaxHealth">New maximum health</param>
        public void AdjustHealthForMaxHealthChange(int oldMaxHealth, int newMaxHealth)
        {
            if (newMaxHealth > oldMaxHealth)
            {
                // If max health increased, grant only the added max HP (no full heal —
                // full heals happen on level up, dungeon clear, or leaving a dungeon early).
                // Set directly to avoid clamping issues during equipment change
                _currentHealth = Math.Min(newMaxHealth, _currentHealth + (newMaxHealth - oldMaxHealth));
            }
            else if (newMaxHealth < oldMaxHealth)
            {
                // If max health decreased, maintain health percentage but cap at new max
                double healthPercentage = (double)_currentHealth / oldMaxHealth;
                int newCurrentHealth = (int)RPGGame.Combat.FixedMath.FloorDiv((long)newMaxHealth * _currentHealth, oldMaxHealth);
                // Set directly to avoid clamping issues during equipment change
                _currentHealth = Math.Max(0, Math.Min(newCurrentHealth, newMaxHealth));
            }
            // If equal, no adjustment needed
        }

        /// <summary>
        /// Processes health regeneration for the character
        /// </summary>
        public void ProcessHealthRegeneration()
        {
            int healthRegen = character.Equipment.GetEquipmentHealthRegenBonus(character);
            if (healthRegen > 0 && CurrentHealth < GetEffectiveMaxHealth())
            {
                int oldHealth = CurrentHealth;
                // Use negative damage to heal (TakeDamage with negative value heals)
                TakeDamage(-healthRegen);
                // Cap at max health
                if (CurrentHealth > GetEffectiveMaxHealth())
                {
                    TakeDamage(CurrentHealth - GetEffectiveMaxHealth());
                }
                int actualRegen = CurrentHealth - oldHealth;
                if (actualRegen > 0 && !CombatManager.DisableCombatUIOutput)
                {
                    UIManager.WriteLine($"[{character.Name}] regenerates {actualRegen} health ({CurrentHealth}/{GetEffectiveMaxHealth()})");
                    UIManager.WriteLine(""); // Add blank line after regeneration message
                }
            }
        }
    }
}
