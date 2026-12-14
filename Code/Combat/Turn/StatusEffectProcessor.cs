using System.Collections.Generic;
using Avalonia.Media;
using RPGGame.Actions.Execution;
using RPGGame.Combat.UI;
using RPGGame.UI.ColorSystem;
using RPGGame.Combat.Analytics;

namespace RPGGame.Combat.Turn
{
    /// <summary>
    /// Processes damage over time and status effects for combat entities
    /// </summary>
    public static class StatusEffectProcessor
    {
        private static int GetCharacterCurrentHealth(Actor entity) =>
            entity is Character ch ? ch.CurrentHealth : 0;

        /// <summary>Avoids an extra blank line when the prior parsed line already ends with a newline.</summary>
        private static bool ColoredListEndsWithLineBreak(List<ColoredText> segments)
        {
            for (int i = segments.Count - 1; i >= 0; i--)
            {
                string? t = segments[i]?.Text;
                if (string.IsNullOrEmpty(t)) continue;
                char c = t[t.Length - 1];
                return c == '\n' || c == '\r';
            }
            return false;
        }

        /// <summary>
        /// Processes damage over time effects for both player and enemy
        /// </summary>
        /// <param name="player">The player character</param>
        /// <param name="enemy">The enemy</param>
        public static void ProcessDamageOverTimeEffects(Character player, Enemy enemy)
        {
            bool blankLineAdded = false;
            
            // Process effects for player
            ProcessEntityEffects(player, ref blankLineAdded);
            
            // Use IsAlive (HP > 0), not IsLiving. IsLiving is a template flag (undead/elemental) used for poison/bleed
            // immunity in Enemy overrides — burn still ticks on those enemies; skipping here left burn stacked with no ticks.
            if (enemy.IsAlive)
            {
                ProcessEntityEffects(enemy, ref blankLineAdded);
            }
        }

        /// <summary>
        /// combat.enemyDotFollowsDamageCurve: flat DoT ticks (burn / acid / bleed) on the hero scale with enemy damage growth
        /// at the hero's level: enemySystem.baseDamageCurve at that level ÷ its L1 value (×1 at L1; 2026-12-14, was the retired
        /// damageCurve). Poison (% of max HP) does not. The tick message still shows the unscaled amount.
        /// </summary>
        private static int ScaleHeroDot(Actor entity, int damage)
        {
            if (damage <= 0 || entity is Enemy || entity is not Character hero
                || GameConfiguration.Instance.Combat?.EnemyDotFollowsDamageCurve != true)
                return damage;
            double atOne = RPGGame.Combat.Calculators.DamageCalculator.GetEnemyBaseDamageCurveAt(1);
            double m = atOne > 0 ? RPGGame.Combat.Calculators.DamageCalculator.GetEnemyBaseDamageCurveAt(hero.Level) / atOne : 1.0;
            return Math.Max(1, RPGGame.Combat.FixedMath.Times(damage, m));
        }

        /// <summary>A foe's tick of <paramref name="status"/> scaled by the hero's POTENCY on it (base item modifiers).</summary>
        private static int ScaleFoeDot(Actor entity, string status, int damage)
        {
            if (damage <= 0 || entity is not Enemy)
                return damage;
            double m = entity.DotPotencyMultiplier(status);
            return m == 1.0 ? damage : Math.Max(1, RPGGame.Combat.FixedMath.Times(damage, m));
        }

        /// <summary>Bleed resolves when the afflicted actor finishes their combat turn (including stun).</summary>
        public static void ProcessBleedAfterActorResolvedTurn(Actor entity)
        {
            var results = new List<string>();
            int damage = ScaleHeroDot(entity, ScaleFoeDot(entity, "bleed", CombatEffectsSimplified.ProcessBleedAfterActorTurn(entity, results)));
            damage = Events.TickEvents.Scale(entity, damage); // passive TAKEN lines (2026-11-29)
            if (damage > 0)
            {
                string? barId = HealthBarEntityId.ForActor(entity);
                int hpBefore = GetCharacterCurrentHealth(entity);
                double lowHealthBefore = ActionEventPublisher.GetActorHealthPercentage(entity);

                using (DamageLedger.Tag(DamageLedger.Dot))
                {
                    if (entity is Character character)
                        character.TakeDamage(damage);
                    else if (entity is Enemy enemy)
                        enemy.TakeDamage(damage);
                }

                int actual = hpBefore - GetCharacterCurrentHealth(entity);
                if (barId != null)
                    HealthBarDeltaDamageHint.RecordAfterMitigation(barId, 0, 0, 0, damage, damage, actual);
                ActionEventPublisher.PublishLowHealthThresholdIfCrossed(entity, lowHealthBefore);
                Events.TickEvents.Ticked(entity, "bleed", actual);
            }
            // Simulations mute combat UI (CombatUiMuteScope); without this check bleed ticks print to stdout headless.
            if (results.Count > 0 && !RPGGame.TurnManager.DisableCombatUIOutput)
            {
                TextSpacingSystem.ApplySpacingBefore(TextSpacingSystem.BlockType.PoisonDamage, entity.Name);
                var combinedSegments = new List<ColoredText>();
                for (int i = 0; i < results.Count; i++)
                {
                    if (i > 0 && !ColoredListEndsWithLineBreak(combinedSegments))
                        combinedSegments.Add(new ColoredText(System.Environment.NewLine, Colors.White));
                    combinedSegments.AddRange(ColoredTextParser.Parse(results[i]));
                }
                BlockDisplayManager.DisplaySystemBlock(combinedSegments);
                TextSpacingSystem.RecordBlockDisplayed(TextSpacingSystem.BlockType.PoisonDamage, entity.Name);
            }
        }

        private static void ProcessEntityEffects(Actor entity, ref bool blankLineAdded)
        {
            var results = new List<string>();
            var breakdown = CombatEffectsSimplified.ProcessStatusEffectsWithBreakdown(entity, results);
            // Poison is already a % of max HP, so it scales with level by itself; only flat burn / acid follow the curve
            // (scaling poison too made a 0.25% tick ~12% of max HP at L58, the Pyramids / Venom deaths of 2026-11-13).
            breakdown = new CombatEffectsSimplified.StatusEffectDamageBreakdown(
                ScaleFoeDot(entity, "poison", breakdown.PoisonDamage),
                ScaleFoeDot(entity, "burn", breakdown.BurnDamage),
                ScaleFoeDot(entity, "acid", breakdown.AcidDamage));
            int damage = breakdown.PoisonDamage + ScaleHeroDot(entity, breakdown.BurnDamage + breakdown.AcidDamage);
            int requested = damage;
            damage = Events.TickEvents.Scale(entity, damage); // passive TAKEN lines (2026-11-29)

            if (damage > 0)
            {
                string? barId = HealthBarEntityId.ForActor(entity);
                int hpBefore = GetCharacterCurrentHealth(entity);
                double lowHealthBefore = ActionEventPublisher.GetActorHealthPercentage(entity);

                // TakeDamage is defined on Character and Enemy, not Actor
                using (DamageLedger.Tag(DamageLedger.Dot))
                {
                    if (entity is Character character)
                    {
                        character.TakeDamage(damage);
                    }
                    else if (entity is Enemy enemy)
                    {
                        enemy.TakeDamage(damage);
                    }
                }

                int actual = hpBefore - GetCharacterCurrentHealth(entity);
                if (barId != null)
                    HealthBarDeltaDamageHint.RecordAfterMitigation(
                        barId,
                        breakdown.PoisonDamage,
                        breakdown.BurnDamage,
                        breakdown.AcidDamage,
                        bleedRequested: 0,
                        requestedTotal: damage,
                        actualHpLost: actual);
                ActionEventPublisher.PublishLowHealthThresholdIfCrossed(entity, lowHealthBefore);
                // ONTICK / ONTICKTAKEN per status, each with its share of the HP lost (2026-11-29).
                if (actual > 0 && requested > 0)
                {
                    double share = (double)actual / requested;
                    int burnAcid = breakdown.BurnDamage + breakdown.AcidDamage;
                    int scaledBurnAcid = requested - breakdown.PoisonDamage;
                    void tick(string status, double raw) => Events.TickEvents.Ticked(entity, status, (int)(((long)raw * actual) / requested));
                    tick("poison", breakdown.PoisonDamage);
                    if (burnAcid > 0)
                    {
                        tick("burn", scaledBurnAcid * (double)breakdown.BurnDamage / burnAcid);
                        tick("acid", scaledBurnAcid * (double)breakdown.AcidDamage / burnAcid);
                    }
                }
            }
            
            // Simulations mute combat UI (CombatUiMuteScope); without this check DoT ticks print to stdout headless.
            if (results.Count > 0 && !RPGGame.TurnManager.DisableCombatUIOutput)
            {
                // Apply spacing for poison damage (context-aware)
                // The spacing system will add blank lines between consecutive poison damage blocks
                TextSpacingSystem.ApplySpacingBefore(TextSpacingSystem.BlockType.PoisonDamage, entity.Name);
                blankLineAdded = true;
                
                // Combine ALL status effect messages into a single block
                // Parse each message separately and combine with explicit newlines to ensure proper line breaks
                var combinedSegments = new List<ColoredText>();
                for (int i = 0; i < results.Count; i++)
                {
                    if (i > 0 && !ColoredListEndsWithLineBreak(combinedSegments))
                    {
                        // Add explicit newline segment between messages to ensure proper line breaks
                        // This prevents the "no longer affected" message from wrapping onto the previous line
                        combinedSegments.Add(new ColoredText(System.Environment.NewLine, Colors.White));
                    }
                    
                    // Parse each message separately
                    var messageSegments = ColoredTextParser.Parse(results[i]);
                    combinedSegments.AddRange(messageSegments);
                }
                
                BlockDisplayManager.DisplaySystemBlock(combinedSegments);
                // Record as poison damage block for spacing system (only once for the entire block)
                TextSpacingSystem.RecordBlockDisplayed(TextSpacingSystem.BlockType.PoisonDamage, entity.Name);
            }
        }
    }
}

