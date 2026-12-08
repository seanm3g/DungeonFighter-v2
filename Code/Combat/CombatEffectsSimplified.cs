using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions.Conditional;
using RPGGame.Actions.Execution;
using RPGGame.Combat.Formatting;
using RPGGame.UI.ColorSystem;
using RPGGame.Combat.Events;

namespace RPGGame
{
    /// <summary>
    /// Simplified combat effects handler using the effect registry pattern
    /// Replaces the original CombatEffects.cs with cleaner, more maintainable code
    /// </summary>
    public static class CombatEffectsSimplified
    {
        private static readonly EffectHandlerRegistry _effectRegistry = new EffectHandlerRegistry();

        /// <summary>Poison, burn, acid, and bleed from weapon mods use WHEN tokens (default ONCRITICAL).</summary>
        private static bool ShouldApplyEquipmentDoTFromHit(CombatEvent? combatEvent, string? triggerWhen)
        {
            if (combatEvent == null)
                return false;
            string when = string.IsNullOrWhiteSpace(triggerWhen) ? "ONCRITICAL" : triggerWhen.Trim();
            // Ephemeral action carrier so gate can evaluate outcome tokens.
            var carrier = new Action { Triggers = new ConditionalTriggerProperties() };
            return ActionTriggerGate.MatchesConditionToken(when, carrier, combatEvent);
        }

        /// <summary>
        /// Default WHEN for a weapon mod Effect when <see cref="Modification.TriggerWhen"/> is blank.
        /// </summary>
        private const double DefaultPoisonModPercent = 0.5;

        /// <summary>
        /// Modifications.json names the DoT mods' effects BURN / POISON / BLEED / ACID (Flaming, Poisonous, serrated);
        /// the weapon DoT path reads weaponBurn / weaponPoison / weaponBleed / weaponAcid. Map the short names so those
        /// mods apply (they were silently ignored).
        /// </summary>
        public static string NormalizeWeaponDotEffect(string? effect)
        {
            string e = (effect ?? "").Trim();
            return e.ToUpperInvariant() switch
            {
                "POISON" => "weaponPoison",
                "BURN" => "weaponBurn",
                "BLEED" => "weaponBleed",
                "ACID" => "weaponAcid",
                _ => e
            };
        }

        public static string ResolveWeaponModTriggerWhen(Modification? mod)
        {
            if (mod == null)
                return "ONCRITICAL";
            if (!string.IsNullOrWhiteSpace(mod.TriggerWhen))
                return mod.TriggerWhen.Trim();
            string effect = NormalizeWeaponDotEffect(mod.Effect);
            // Prototype 2026-11-09: gear DoTs apply on any landed hit (crit-only gave ~0 damage share).
            if (effect.Equals("weaponPoison", StringComparison.OrdinalIgnoreCase)
                || effect.Equals("weaponBurn", StringComparison.OrdinalIgnoreCase)
                || effect.Equals("weaponBleed", StringComparison.OrdinalIgnoreCase)
                || effect.Equals("weaponAcid", StringComparison.OrdinalIgnoreCase))
                return "ONCONNECT";
            return "ONCRITICAL";
        }

        /// <summary>
        /// When an action has no <see cref="Action.Triggers"/> conditions, poison/burn/acid/bleed from the action itself
        /// also require a critical hit. If the sheet defines trigger conditions, those gate the whole bundle as before.
        /// </summary>
        private static bool ShouldApplyUnconditionalActionDoTFromHit(Action action, CombatEvent? combatEvent)
        {
            if (HasConfiguredStatusTriggers(action))
                return true;
            return combatEvent?.IsCritical ?? false;
        }

        private static bool HasConfiguredStatusTriggers(Action action)
        {
            if (action.Triggers == null)
                return false;
            if (action.Triggers.TriggerConditions != null && action.Triggers.TriggerConditions.Count > 0)
                return true;
            if (action.Triggers.ExactRollTriggerValue > 0)
                return true;
            return !string.IsNullOrWhiteSpace(action.Triggers.RequiredTag);
        }

        private static bool IsDoTStatusEffectType(string effectType) =>
            string.Equals(effectType, "poison", StringComparison.OrdinalIgnoreCase)
            || string.Equals(effectType, "burn", StringComparison.OrdinalIgnoreCase)
            || string.Equals(effectType, "acid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(effectType, "bleed", StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Applies status effects from an action to the target
        /// </summary>
        /// <param name="action">The action being performed</param>
        /// <param name="attacker">The attacking Actor</param>
        /// <param name="target">The target Actor</param>
        /// <param name="results">List to add effect messages to</param>
        /// <param name="combatEvent">Optional combat event for conditional status application</param>
        /// <returns>True if any effects were applied</returns>
        public static bool ApplyStatusEffects(Action action, Actor attacker, Actor target, List<string> results, CombatEvent? combatEvent = null)
        {
            bool effectsApplied = false;
            // Snapshots for material WHENs that read "gained Focus / applied Slow from any source this resolution".
            int focusBefore = attacker.FocusStacks ?? 0;
            var slowTarget = target as Character;
            int slowTurnsBefore = slowTarget?.Effects.SlowTurns ?? 0;
            double slowMultBefore = slowTarget?.Effects.SlowMultiplier ?? 1.0;
            
            // First, apply guaranteed status effects from modifications (for characters only, Attack actions only)
            // Then, check for weapon modification status effect chances (for characters only)
            if (attacker is Character characterAttacker)
            {
                effectsApplied |= ApplyModificationStatusEffects(characterAttacker, target, action, results, combatEvent);
                effectsApplied |= ApplyWeaponModificationStatusEffects(characterAttacker, target, action, results, combatEvent);
            }
            
            // Then apply status effects from the action itself
            var effectTypes = StatusEffectActionResolver.GetEffectTypesFromAction(action);

            bool shouldApplyEffects = ActionTriggerGate.ShouldApplyStatusEffects(action, combatEvent);

            if (shouldApplyEffects)
            {
                // D2.5: a crit amplifies the action's statuses too (extra applications; their log lines are folded into one).
                int applications = combatEvent?.IsCritical == true && combatEvent.Type == CombatEventType.ActionHit && !combatEvent.IsMiss
                    ? GameConfiguration.Instance.Combat.CritEffectApplications
                    : 1;
                foreach (var effectType in effectTypes)
                {
                    // TRIGGERS → owned statuses fire only through the card's rules (ActionRules) on a matching event.
                    if (ActionTriggerOwnership.IsStatusEffectOwned(action, effectType))
                        continue;
                    if (IsDoTStatusEffectType(effectType) && !ShouldApplyUnconditionalActionDoTFromHit(action, combatEvent))
                        continue;
                    var effectRecipient = ActionEffectTargetResolver.ResolveStatusEffectRecipient(
                        action, effectType, attacker, target);
                    var effectAction = StatusEffectActionResolver.ResolveActionForEffectApplication(action, effectType);
                    if (_effectRegistry.ApplyEffect(effectType, effectRecipient, effectAction, results))
                    {
                        effectsApplied = true;
                        int extra = 0;
                        for (int i = 1; i < applications; i++)
                            if (_effectRegistry.ApplyEffect(effectType, effectRecipient, effectAction, new List<string>()))
                                extra++;
                        if (extra > 0)
                            results.Add($"    Critical: {effectType} lands {extra + 1} times");
                    }
                }
            }

            // Base item POTENCY modifiers: the hero's DoTs on this foe tick harder (read at tick time).
            if (attacker is Character potencyHero && potencyHero is not Enemy && target is Enemy potencyFoe
                && combatEvent?.Type == CombatEventType.ActionHit && !combatEvent.IsMiss)
                potencyFoe.DotPotency = CrossWires.PotencyAll(potencyHero, action, potencyFoe);

            // Written enemy rules (2026-11-28): the enemy's own swing events, and hits it takes.
            if (combatEvent != null && !ReferenceEquals(attacker, target))
            {
                if (attacker is Enemy swingingEnemy)
                    RPGGame.Combat.Rules.EnemyRules.OnEvent(swingingEnemy, combatEvent, takeHit: false);
                else if (target is Enemy hitEnemy && combatEvent.Type == CombatEventType.ActionHit && !combatEvent.IsMiss)
                    RPGGame.Combat.Rules.EnemyRules.OnEvent(hitEnemy, combatEvent, takeHit: true);
            }

            // Enemy region / dungeon affixes: the enemy's on-hit rules roll their chance on a landed hit (EnemyRules).
            if (attacker is Enemy affixEnemy && affixEnemy.Affixes.Count > 0
                && combatEvent?.Type == CombatEventType.ActionHit && !combatEvent.IsMiss
                && !ReferenceEquals(attacker, target))
                effectsApplied |= RPGGame.Combat.Rules.EnemyRules.OnHit(affixEnemy, target, results, RandomUtility.Current);

            // A landed hit can drop the Demon to its phase HP: the held signature action joins its sequence.
            if (target is Enemy phaseEnemy && phaseEnemy.IsBoss && phaseEnemy.IsAlive
                && combatEvent?.Type == CombatEventType.ActionHit && !combatEvent.IsMiss)
            {
                var pending = phaseEnemy.PendingPhaseAction;
                if (EnemyAffixRuntime.CheckPhase(phaseEnemy))
                {
                    results.Add(pending != null
                        ? $"{phaseEnemy.Name} enters its second phase: {pending.Name} joins its attacks and its {phaseEnemy.RegionAffixName ?? "region"} power doubles!"
                        : $"{phaseEnemy.Name} enters its second phase!");
                    effectsApplied = true;
                }
            }

            // The card's own rules (SWING rules already ran before damage, ActionExecutionFlow.ApplyHitOutcome).
            effectsApplied |= RPGGame.Combat.Rules.ActionRules.Dispatch(action, combatEvent, attacker, target, results);

            // Room clear runs a dedicated equip pass once in RoomClearedTriggerApplicator
            // (pool actions may call ApplyStatusEffects multiple times).
            // Hit streak updates before item triggers and minting so ONCONSECUTIVEATTACK means the same thing for both.
            if (attacker is Character heroStreak && heroStreak is not Enemy && combatEvent != null)
            {
                if (combatEvent.Type == CombatEventType.ActionHit && !combatEvent.IsMiss)
                    heroStreak.Effects.MaterialConsecutiveConnects++;
                else if ((combatEvent.Type == CombatEventType.ActionMiss || combatEvent.IsMiss)
                         && !CrossWires.Exempt(heroStreak, "STREAK", target))
                    heroStreak.Effects.MaterialConsecutiveConnects = 0;
            }

            if (attacker is Character heroSynth && heroSynth is not Enemy && combatEvent != null)
            {
                RPGGame.Combat.Events.HeroEventHub.SetTarget(heroSynth, target);
                // Cash out before minting so a convert that also matches its own WHEN starts a fresh bank.
                if (combatEvent.Type == CombatEventType.ActionHit && !combatEvent.IsMiss)
                {
                    MaterialSetController.SpendConvertBank(heroSynth, action);
                    VerbPresets.OnConnect(heroSynth, target, action);
                }
                if (combatEvent.Type == CombatEventType.ActionHit || combatEvent.Type == CombatEventType.ActionMiss)
                {
                    ActionCost.Pay(heroSynth, action);
                    AffixTemplates.PayActionCosts(heroSynth);
                }
                bool gainedFocus = (heroSynth.FocusStacks ?? 0) > focusBefore;
                bool appliedSlow = slowTarget != null && !ReferenceEquals(slowTarget, heroSynth)
                    && (slowTarget.Effects.SlowTurns > slowTurnsBefore || slowTarget.Effects.SlowMultiplier < slowMultBefore);
                // Room clears mint once in RoomClearedTriggerApplicator, not once per pool action.
                if (combatEvent.Type != CombatEventType.RoomCleared)
                    MaterialSetController.DispatchCombatEvent(heroSynth, combatEvent, action, gainedFocus: gainedFocus, appliedSlow: appliedSlow);
                results.AddRange(RPGGame.Combat.Rules.RuleEngine.TakeStoppedLines());
            }
            
            return effectsApplied;
        }

        /// <summary>
        /// Applies one status by name (poison, burn, slow, harden, fortify, ...) through the effect registry.
        /// <paramref name="amount"/> &gt; 0 sets poison's % of max HP per tick (default 1).
        /// </summary>
        public static bool ApplyNamedStatus(Actor target, string status, List<string> results, double amount = 0)
        {
            if (target == null || string.IsNullOrWhiteSpace(status))
                return false;
            var carrier = StatusEffectActionResolver.CreateActionWithStatusEffect(status);
            if (carrier != null && amount > 0 && string.Equals(status.Trim(), "poison", StringComparison.OrdinalIgnoreCase))
                carrier.PoisonPercentToAdd = amount;
            return carrier != null && _effectRegistry.ApplyEffect(status.Trim().ToLowerInvariant(), target, carrier, results);
        }

        /// <summary>Fight start: the enemy's and the room's ONFIGHTSTART rules (EnemyRules), each stack applied once.</summary>
        public static void ApplyEnemyStartAffixes(Enemy? enemy, Environment? room)
        {
            if (enemy == null)
                return;
            RPGGame.Combat.Rules.EnemyRules.OnFightStart(enemy, room, new List<string>());
        }

        /// <summary>
        /// Applies guaranteed status effects from modifications to Attack actions
        /// </summary>
        /// <param name="attacker">The attacking character</param>
        /// <param name="target">The target Actor</param>
        /// <param name="action">The action being performed</param>
        /// <param name="results">List to add effect messages to</param>
        /// <returns>True if any effects were applied</returns>
        private static bool ApplyModificationStatusEffects(Character attacker, Actor target, Action action, List<string> results, CombatEvent? combatEvent)
        {
            if (action.Type != ActionType.Attack) return false;
            
            bool effectsApplied = false;
            var statusEffects = attacker.GetModificationStatusEffects();
            
            foreach (var effectName in statusEffects)
            {
                if (IsDoTStatusEffectType(effectName) && !ShouldApplyEquipmentDoTFromHit(combatEvent, "ONCRITICAL"))
                    continue;
                var tempAction = StatusEffectActionResolver.CreateActionWithStatusEffect(effectName);
                if (tempAction != null && _effectRegistry.ApplyEffect(effectName.ToLower(), target, tempAction, results))
                {
                    effectsApplied = true;
                }
            }
            
            return effectsApplied;
        }

        /// <summary>
        /// Applies status effects from weapon modifications based on chance
        /// </summary>
        /// <param name="attacker">The attacking character</param>
        /// <param name="target">The target Actor</param>
        /// <param name="action">The action being performed (used for effect handlers)</param>
        /// <param name="results">List to add effect messages to</param>
        /// <returns>True if any effects were applied</returns>
        private static bool ApplyWeaponModificationStatusEffects(Character attacker, Actor target, Action action, List<string> results, CombatEvent? combatEvent)
        {
            bool effectsApplied = false;

            // Per-mod WHEN (default ONCRITICAL for weapon* DoTs) — sum magnitudes whose WHEN matches.
            double poisonPct = 0;
            int burnAmt = 0, acidAmt = 0, bleedAmt = 0;
            var weapon = attacker.Weapon;
            // Prototype 2026-11-09: DoT prefixes on any equipped piece count, not only the weapon's.
            var gearMods = MaterialSetController.EnumerateEquipped(attacker)
                .Where(i => i?.Modifications != null)
                .SelectMany(i => i!.Modifications)
                .ToList();
            if (gearMods.Count > 0)
            {
                foreach (var mod in gearMods)
                {
                    if (mod == null) continue;
                    string when = ResolveWeaponModTriggerWhen(mod);
                    if (!ShouldApplyEquipmentDoTFromHit(combatEvent, when))
                        continue;
                    string effect = NormalizeWeaponDotEffect(mod.Effect);
                    double v = mod.RolledValue;
                    // Poisonous rolls 0 in the mod table. Poison stacks % of max HP per tick and never decays in a fight, so keep it small.
                    if (v <= 0 && effect.Equals("weaponPoison", StringComparison.OrdinalIgnoreCase))
                        v = DefaultPoisonModPercent;
                    if (effect.Equals("weaponPoison", StringComparison.OrdinalIgnoreCase))
                        poisonPct += v;
                    else if (effect.Equals("weaponBurn", StringComparison.OrdinalIgnoreCase))
                        burnAmt += RPGGame.Combat.FixedMath.Units(v);
                    else if (effect.Equals("weaponAcid", StringComparison.OrdinalIgnoreCase))
                        acidAmt += RPGGame.Combat.FixedMath.Units(v);
                    else if (effect.Equals("weaponBleed", StringComparison.OrdinalIgnoreCase))
                        bleedAmt += RPGGame.Combat.FixedMath.Units(v);
                }
            }

            // Fallback to calculator aggregates only when the weapon has no weapon* DoT mods listed.
            bool hasWeaponDotMods = gearMods.Any(m =>
                {
                    if (m == null) return false;
                    string e = NormalizeWeaponDotEffect(m.Effect);
                    return e.Equals("weaponPoison", StringComparison.OrdinalIgnoreCase)
                           || e.Equals("weaponBurn", StringComparison.OrdinalIgnoreCase)
                           || e.Equals("weaponAcid", StringComparison.OrdinalIgnoreCase)
                           || e.Equals("weaponBleed", StringComparison.OrdinalIgnoreCase);
                });

            if (!hasWeaponDotMods
                && ShouldApplyEquipmentDoTFromHit(combatEvent, "ONCRITICAL"))
            {
                poisonPct = attacker.GetWeaponPoisonPercentPerHit();
                burnAmt = attacker.GetWeaponBurnPerHit();
                acidAmt = attacker.GetWeaponAcidPerHit();
                bleedAmt = attacker.GetWeaponBleedPerHit();
            }

            if (poisonPct > 0)
            {
                var tempPoison = new Action { CausesPoison = true, PoisonPercentToAdd = poisonPct };
                if (_effectRegistry.ApplyEffect("poison", target, tempPoison, results))
                    effectsApplied = true;
            }

            if (burnAmt > 0)
            {
                var tempBurn = new Action { CausesBurn = true, BurnAmountToAdd = burnAmt };
                if (_effectRegistry.ApplyEffect("burn", target, tempBurn, results))
                    effectsApplied = true;
            }

            if (acidAmt > 0)
            {
                var tempAcid = new Action { CausesAcid = true, AcidAmountToAdd = acidAmt };
                if (_effectRegistry.ApplyEffect("acid", target, tempAcid, results))
                    effectsApplied = true;
            }

            if (bleedAmt > 0)
            {
                var tempBleed = new Action { CausesBleed = true, BleedAmountToAdd = bleedAmt };
                if (_effectRegistry.ApplyEffect("bleed", target, tempBleed, results))
                    effectsApplied = true;
            }

            // Check freeze chance
            double freezeChance = attacker.GetModificationFreezeChance();
            if (freezeChance > 0.0)
            {
                double roll = Dice.Roll(1, 100) / 100.0;
                if (roll < freezeChance)
                {
                    // Apply freeze effect (50% speed reduction for 5 turns)
                    var freezeConfig = GameConfiguration.Instance.StatusEffects.Freeze;
                    if (target is Character targetCharacter)
                    {
                        targetCharacter.ApplySlow(freezeConfig.SpeedReduction, (int)freezeConfig.Duration);
                        StatusEffectCombatLogMessageBuilder.AppendIsStatusLine(results, target, "frozen");
                        effectsApplied = true;
                    }
                    else if (target is Enemy)
                    {
                        // For enemies, we can't easily apply slow without modifying the base class
                        // Just add a message for now
                        StatusEffectCombatLogMessageBuilder.AppendIsStatusLine(results, target, "frozen");
                        effectsApplied = true;
                    }
                }
            }
            
            // Check stun chance
            double stunChance = attacker.GetModificationStunChance();
            if (stunChance > 0.0)
            {
                double roll = Dice.Roll(1, 100) / 100.0;
                if (roll < stunChance)
                {
                    var tempAction = new Action
                    {
                        CausesStun = true
                    };
                    if (_effectRegistry.ApplyEffect("stun", target, tempAction, results))
                    {
                        effectsApplied = true;
                    }
                }
            }
            
            return effectsApplied;
        }

        /// <summary>
        /// Poison + burn + acid damage from a single status tick (same <see cref="Actor"/> <c>TakeDamage</c> call).
        /// </summary>
        public readonly record struct StatusEffectDamageBreakdown(int PoisonDamage, int BurnDamage, int AcidDamage)
        {
            public int TotalDamage => PoisonDamage + BurnDamage + AcidDamage;
        }

        /// <summary>
        /// Processes poison then burn then acid for an actor (global tick). Use <see cref="ProcessStatusEffectsWithBreakdown"/> when the UI needs per-type HP delta coloring.
        /// </summary>
        public static int ProcessStatusEffects(Actor actor, List<string> results) =>
            ProcessStatusEffectsWithBreakdown(actor, results).TotalDamage;

        /// <summary>
        /// Processes all active status effects for an Actor at the start of their turn, reporting poison vs burn vs acid amounts separately.
        /// </summary>
        public static StatusEffectDamageBreakdown ProcessStatusEffectsWithBreakdown(Actor actor, List<string> results)
        {
            double currentTime = GameTicker.Instance.GetCurrentGameTime();
            int poison = ProcessPoisonPercentDamage(actor, currentTime, results);
            int burn = ProcessBurnDamage(actor, currentTime, results);
            int acid = ProcessAcidDamage(actor, currentTime, results);
            return new StatusEffectDamageBreakdown(poison, burn, acid);
        }

        /// <summary>Bleed pulse when the afflicted actor has completed a turn (including stunned skip).</summary>
        public static int ProcessBleedAfterActorTurn(Actor actor, List<string> results)
        {
            if (actor.BleedIntensity <= 0 && actor.PendingBleedFromHits <= 0)
                return 0;
            int damage = actor.ProcessBleedOnAction();
            bool stillActive = actor.BleedIntensity > 0 || actor.PendingBleedFromHits > 0;
            if (damage > 0)
            {
                if (DeveloperModeState.IsNarrativeCombatLog)
                {
                    results.Add(ColoredTextRenderer.RenderAsMarkup(
                        DamageFormatter.FormatNarrativeDoTTick(actor, "bleed", damage, stillActive)));
                    return damage;
                }

                var builder = new ColoredTextBuilder();
                DamageFormatter.AddActorTakesDamage(builder, actor, damage, "bleed");
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            if (stillActive)
            {
                if (!DeveloperModeState.IsNarrativeCombatLog)
                {
                    var builder = new ColoredTextBuilder();
                    DamageFormatter.AddEffectStacksRemain(builder, "bleed", ColorPalette.Error, actor.BleedIntensity + actor.PendingBleedFromHits);
                    results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
                }
            }
            else
            {
                if (!DeveloperModeState.IsNarrativeCombatLog)
                {
                    var builder = new ColoredTextBuilder();
                    DamageFormatter.AddActorNoLongerAffected(builder, actor, "bleeding", ColorPalette.Error);
                    results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
                }
            }
            return damage > 0 ? damage : 0;
        }

        private static int ProcessPoisonPercentDamage(Actor actor, double currentTime, List<string> results)
        {
            if (actor.PoisonPercentOfMaxHealth <= 0)
                return 0;
            int damage = actor.ProcessPoison(currentTime);
            if (damage <= 0)
                return 0;

            bool stillActive = actor.PoisonPercentOfMaxHealth > 0;
            if (DeveloperModeState.IsNarrativeCombatLog)
            {
                results.Add(ColoredTextRenderer.RenderAsMarkup(
                    DamageFormatter.FormatNarrativeDoTTick(actor, "poison", damage, stillActive)));
                return damage;
            }

            var damageBuilder = new ColoredTextBuilder();
            DamageFormatter.AddActorTakesDamage(damageBuilder, actor, damage, "poison");
            results.Add(ColoredTextRenderer.RenderAsMarkup(damageBuilder.Build()));

            if (stillActive)
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddPoisonPercentRemain(builder, ColorPalette.Green, actor.PoisonPercentOfMaxHealth);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            else
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddActorNoLongerAffected(builder, actor, "poisoned", ColorPalette.Green);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            return damage;
        }

        private static int ProcessBurnDamage(Actor actor, double currentTime, List<string> results)
        {
            if (actor.BurnIntensity <= 0 && actor.PendingBurnFromHits <= 0)
                return 0;
            int damage = actor.ProcessBurn(currentTime);
            if (damage <= 0)
                return 0;

            int displayIntensity = actor.BurnIntensity + actor.PendingBurnFromHits;
            bool stillActive = displayIntensity > 0;
            if (DeveloperModeState.IsNarrativeCombatLog)
            {
                results.Add(ColoredTextRenderer.RenderAsMarkup(
                    DamageFormatter.FormatNarrativeDoTTick(actor, "burn", damage, stillActive)));
                return damage;
            }

            var damageBuilder = new ColoredTextBuilder();
            DamageFormatter.AddActorTakesDamage(damageBuilder, actor, damage, "burn");
            results.Add(ColoredTextRenderer.RenderAsMarkup(damageBuilder.Build()));

            if (stillActive)
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddEffectStacksRemain(builder, "burn", ColorPalette.Orange, displayIntensity);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            else
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddActorNoLongerAffected(builder, actor, "burning", ColorPalette.Orange);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            return damage;
        }

        private static int ProcessAcidDamage(Actor actor, double currentTime, List<string> results)
        {
            if (actor.AcidIntensity <= 0 && actor.PendingAcidFromHits <= 0)
                return 0;
            int damage = actor.ProcessAcid(currentTime);
            if (damage <= 0)
                return 0;

            int displayIntensity = actor.AcidIntensity + actor.PendingAcidFromHits;
            bool stillActive = displayIntensity > 0;
            if (DeveloperModeState.IsNarrativeCombatLog)
            {
                results.Add(ColoredTextRenderer.RenderAsMarkup(
                    DamageFormatter.FormatNarrativeDoTTick(actor, "acid", damage, stillActive)));
                return damage;
            }

            var damageBuilder = new ColoredTextBuilder();
            DamageFormatter.AddActorTakesDamage(damageBuilder, actor, damage, "acid");
            results.Add(ColoredTextRenderer.RenderAsMarkup(damageBuilder.Build()));

            if (stillActive)
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddEffectStacksRemain(builder, "acid", ColorPalette.Lime, displayIntensity);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            else
            {
                var builder = new ColoredTextBuilder();
                DamageFormatter.AddActorNoLongerAffected(builder, actor, "corroding", ColorPalette.Lime);
                results.Add(ColoredTextRenderer.RenderAsMarkup(builder.Build()));
            }
            return damage;
        }

        /// <summary>
        /// Checks if an Actor can act based on status effects
        /// </summary>
        /// <param name="Actor">The Actor to check</param>
        /// <param name="results">List to add effect messages to</param>
        /// <returns>True if the Actor can act, false if stunned or otherwise incapacitated</returns>
        public static bool CanEntityAct(Actor Actor, List<string> results)
        {
            // Check for stun effect
            if (Actor.IsStunned)
            {
                StatusEffectCombatLogMessageBuilder.AppendIsStatusLine(results, Actor, "stunned", " and cannot act!");
                return false;
            }
            
            return true;
        }

        /// <summary>
        /// Applies environmental debuffs to entities using the effect registry
        /// </summary>
        /// <param name="source">The source of the debuff (usually environment)</param>
        /// <param name="target">The target Actor</param>
        /// <param name="action">The action causing the debuff</param>
        /// <param name="debuffType">Type of debuff to apply</param>
        /// <param name="results">List to add effect messages to</param>
        /// <returns>True if debuff was applied</returns>
        public static bool ApplyEnvironmentalDebuff(Actor source, Actor target, Action action, string debuffType, List<string> results)
        {
            // Use the effect registry to apply environmental effects
            bool applied = _effectRegistry.ApplyEffect(debuffType, target, action, results);
            
            if (applied)
            {
                // Modify the result message to indicate environmental source
                if (results.Count > 0)
                {
                    string lastResult = results[results.Count - 1];
                    results[results.Count - 1] = lastResult.Replace($"[{target.Name}]", $"[{target.Name}]").Replace("!", " by the environment!");
                }
            }
            
            return applied;
        }

        /// <summary>
        /// Gets the effect type description for an action using the registry
        /// </summary>
        /// <param name="action">The action to describe</param>
        /// <returns>Description of the effect type</returns>
        public static string GetEffectType(Action action)
        {
            return _effectRegistry.GetEffectType(action);
        }

    }
}

