using RPGGame;
using RPGGame.ActionInteractionLab;
using RPGGame.Actions;
using RPGGame.Actions.Conditional;
using RPGGame.Actions.RollModification;
using RPGGame.Combat;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.Events;
using RPGGame.Combat.Sequence;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.Utils;
using RPGGame.Data;
using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame.Actions.Execution
{
    internal static partial class ActionExecutionFlow
    {
        /// <summary>The hero took a damaging hit from another actor: take-hit rules (ONTAKEHIT, Bone's trigger).</summary>
        private static void DispatchTakeHit(Actor source, Actor target, int damage, CombatEvent hitEvent, Action selected)
        {
            if (damage > 0 && target is Character hurtHero && hurtHero is not Enemy && !ReferenceEquals(source, target))
                MaterialSetController.DispatchCombatEvent(hurtHero, hitEvent, selected, takeHitOnly: true);
        }

        private static void ApplyHitOutcome(Actor source, Actor target, ActionExecutionResult result, BattleNarrative? battleNarrative)
        {
            var selected = result.SelectedAction;
            if (selected == null) return;
            // Health milestones fire on the hit that crosses one (below: compare before vs after).
            double thresholdHealthBefore = target is Enemy thresholdFoe && thresholdFoe.MaxHealth > 0
                ? (double)thresholdFoe.CurrentHealth / thresholdFoe.MaxHealth : 0;

            CombatSequenceBuilder.SnapshotHealthHolds(result, source, target);
            PackCombat.SnapshotHeadlines(result, source, target);
            // Statuses this hit lands, from any path (same-swing items, on-hit skills, the action, gear, bundles).
            var statusBefore = StatusApplySnapshot.Take(target);

            if (source is Character turnBonusCharacter && !(turnBonusCharacter is Enemy))
            {
                // TURN stat bonuses were tentatively applied before the roll (Selection); kept on hit, reverted on miss.
                turnBonusCharacter.Effects.GetAndClearConsumedTurnBonusesThisRoll();
                ResolvePendingActionCadenceBonuses(turnBonusCharacter, selected, result);
                // The card's SWING rules (BERSERKER: +1% damage per 1% HP missing) land before damage.
                RPGGame.Combat.Rules.ActionRules.Dispatch(
                    selected,
                    new CombatEvent(CombatEventType.ActionHit, source)
                    {
                        Target = target,
                        Action = selected,
                        NaturalRollValue = result.NaturalRollValue,
                        RollValue = result.ModifiedBaseRoll + result.RollBonus,
                        IsCombo = result.IsCombo,
                        IsCritical = result.IsCritical,
                        IsMiss = false
                    },
                    source,
                    target,
                    result.StatusEffectMessages,
                    swingOnly: true);
                // Item, set and skill SWING lines on this hit's events land here too, before damage.
                RPGGame.Combat.Rules.RuleEngine.DispatchOwnedSwing(
                    turnBonusCharacter, target, selected,
                    new CombatEvent(CombatEventType.ActionHit, source)
                    {
                        Target = target, Action = selected, NaturalRollValue = result.NaturalRollValue,
                        RollValue = result.ModifiedBaseRoll + result.RollBonus, IsCombo = result.IsCombo,
                        IsCritical = result.IsCritical, IsMiss = false
                    },
                    result.StatusEffectMessages);
            }
            // Rebuild Q7 (D2.5): from here on a crit amplifies heals, cadence grants, trigger bundles and rule amounts
            // too (same-swing mods above are already in; damage-read effects scale through the crit damage).
            using var critScope = CritAmplifier.Begin(source, result.IsCritical);
            long pfHit = RPGGame.Diagnostics.ToolProfiler.Start();
            var hitEvent = ActionEventPublisher.PublishActionHit(
                source, target, selected, result.AttackRoll, result.IsCombo, result.IsCritical, result.NaturalRollValue);
            RPGGame.Diagnostics.ToolProfiler.Stop("Hit.PublishActionHit", pfHit);

            if (selected.Type == ActionType.Attack || selected.Type == ActionType.Spell)
            {
                Actor primaryRecipient = ActionEffectTargetResolver.ResolvePrimaryRecipient(selected, source, target);
                double targetLowHealthBefore = ActionEventPublisher.GetActorHealthPercentage(primaryRecipient);
                double sourceLowHealthBefore = selected.Target == TargetType.SelfAndTarget
                    ? ActionEventPublisher.GetActorHealthPercentage(source)
                    : double.NaN;

                double damageMultiplier = ActionUtilities.CalculateDamageMultiplier(source, selected);
                int totalRoll = result.ModifiedBaseRoll + result.RollBonus;
                result.DefenseFace = null;
                int multiHitCount = selected.Advanced.MultiHitCount;
                if (source is Character multiHitCharacter && multiHitCharacter.Effects.ConsumedMultiHitMod != 0)
                    multiHitCount = Math.Max(1, multiHitCount + (int)Math.Max(0, multiHitCharacter.Effects.ConsumedMultiHitMod));
                multiHitCount = Math.Max(1, multiHitCount + ChainPositionBonusApplier.GetMultiHitDelta(source, selected, ActionUtilities.GetComboActions(source), ActionUtilities.GetComboStep(source)));
                ActionUtilities.ResolveGearMultiHitForSwing(source, selected);
                multiHitCount += ActionUtilities.GetGearMultiHitBonus(source, selected);
                multiHitCount = PackCombat.ResolveOutgoingHitCount(source, multiHitCount);
                // Capture before ACTION cadence deposits next-action Multihit (must not inflate this swing's log / deferred layers).
                result.ResolvedMultiHitCount = multiHitCount;
                var block = selected.Target == TargetType.Self ? null : new HitEvents.SwingBlock(source, target);
                if (multiHitCount > 1)
                {
                    int targetLivingBefore = target is Enemy livingTarget ? livingTarget.LivingBodyCount : 0;
                    int targetHpBefore = target is Character livingTargetHp ? livingTargetHp.CurrentHealth : 0;
                    result.Damage = MultiHitProcessor.ProcessMultiHit(
                        source, target, selected, damageMultiplier, totalRoll,
                        result.ModifiedBaseRoll, result.RollBonus, result.BaseRoll, battleNarrative,
                        source.RollPenalty, null, result.ModifiedBaseRoll, block);
                    PackCombat.AccountAfterDamage(result, target, targetLivingBefore, targetHpBefore, replaceDamage: true);
                    hitEvent.Damage = result.Damage; // rules (HEAL n%, REFLECT) read the hit's damage
                    // Take-hit rules fire once for the whole swing, as for a one-hit swing below.
                    if (selected.Target != TargetType.Self)
                        DispatchTakeHit(source, target, result.Damage, hitEvent, selected);
                    ActionEffectTargetResolver.ApplyLifestealHealing(source, selected, result.Damage);
                }
                else
                {
                    DamageCalculator.BeginSequenceTrace();
                    long pfDmg = RPGGame.Diagnostics.ToolProfiler.Start();
                    result.Damage = selected.DamageMultiplier > 0
                        ? CombatCalculator.CalculateDamage(source, target, selected, damageMultiplier, result.RollBonus, totalRoll, true, null, result.ModifiedBaseRoll, block: block)
                        : 0;
                    RPGGame.Diagnostics.ToolProfiler.Stop("Hit.CalculateDamage", pfDmg);
                    int reducedByArmor = selected.DamageMultiplier > 0 ? DamageCalculator.LastArmorReduced : 0;
                    result.DamageTrace = DamageCalculator.TakeSequenceTrace();
                    hitEvent.Damage = result.Damage; // rules (HEAL n%, REFLECT) read the hit's damage
                    // A ward charge on the target blocks the hit (2026-11-28).
                    if (result.Damage > 0 && selected.Target != TargetType.Self)
                    {
                        result.Damage = RPGGame.Combat.Events.HitEvents.Ward(source, target, result.Damage);
                        hitEvent.Damage = result.Damage;
                        if (result.Damage <= 0)
                            reducedByArmor = 0; // the ward took the hit, not the armor
                    }
                    if (selected.Target != TargetType.Self)
                        ArmorWear.Apply(target, reducedByArmor);
                    if (result.Damage > 0)
                    {
                        int targetLivingBefore = target is Enemy livingTarget ? livingTarget.LivingBodyCount : 0;
                        int targetHpBefore = target is Character livingTargetHp ? livingTargetHp.CurrentHealth : 0;
                        int sourceLivingBefore = source is Enemy livingSource ? livingSource.LivingBodyCount : 0;
                        int sourceHpBefore = source is Character sourceHp ? sourceHp.CurrentHealth : 0;
                        if (selected.Target == TargetType.SelfAndTarget)
                        {
                            ActionUtilities.ApplyDamage(target, result.Damage);
                            ActionUtilities.ApplyDamage(source, result.Damage);
                        }
                        else if (selected.Target == TargetType.Self)
                            ActionUtilities.ApplyDamage(source, result.Damage);
                        else
                            ActionUtilities.ApplyDamage(target, result.Damage);
                        if (selected.Target == TargetType.Self)
                            PackCombat.AccountAfterDamage(result, source, sourceLivingBefore, sourceHpBefore, replaceDamage: true);
                        else
                            PackCombat.AccountAfterDamage(result, target, targetLivingBefore, targetHpBefore, replaceDamage: true);
                        // The per-hit layer (2026-11-28): a one-hit swing is hit 1.
                        if (selected.Target != TargetType.Self)
                            RPGGame.Combat.Events.HitEvents.Landed(source, target, 0, result.Damage);

                        DispatchTakeHit(source, target, result.Damage, hitEvent, selected);
                    }
                    if (source is Character sourceCharacter)
                        ActionStatisticsTracker.RecordAttackAction(sourceCharacter, totalRoll, result.BaseRoll, result.RollBonus, result.Damage, selected, target as Enemy, result.IsCritical);
                    if (primaryRecipient is Character targetCharacter && result.Damage > 0)
                        ActionStatisticsTracker.RecordDamageReceived(targetCharacter, result.Damage);
                    if (selected.Target == TargetType.SelfAndTarget && source is Character selfCharacter && result.Damage > 0)
                        ActionStatisticsTracker.RecordDamageReceived(selfCharacter, result.Damage);
                    ActionUtilities.CreateAndAddBattleEvent(source, primaryRecipient, selected, result.Damage, totalRoll, result.RollBonus, true, result.IsCombo, 0, 0, result.IsCritical, result.BaseRoll, battleNarrative);
                    ActionEffectTargetResolver.ApplyLifestealHealing(source, selected, result.Damage);
                }

                if (block?.Message is { } blockLine)
                    result.StatusEffectMessages.Add(blockLine);
                result.StatusEffectMessages.AddRange(BlockPool.TakeRollLines());
                ActionEventPublisher.PublishLowHealthThresholdIfCrossed(primaryRecipient, targetLowHealthBefore);
                if (selected.Target == TargetType.SelfAndTarget && !ReferenceEquals(source, target))
                    ActionEventPublisher.PublishLowHealthThresholdIfCrossed(source, sourceLowHealthBefore);
            }
            else if (selected.Type == ActionType.Heal)
            {
                Actor healRecipient = ActionEffectTargetResolver.ResolvePrimaryRecipient(selected, source, target);
                result.HealAmount = ActionUtilities.CalculateHealAmount(source, selected) * CritAmplifier.For(source);
                ActionUtilities.ApplyHealing(healRecipient, result.HealAmount);
                if (healRecipient is Character healCharacter)
                {
                    ActionStatisticsTracker.RecordHealingReceived(healCharacter, result.HealAmount);
                    if (selected.Advanced.MaxHealthIncrease > 0)
                        ActionUtilities.ApplyMaxHealthIncrease(healCharacter, selected.Advanced.MaxHealthIncrease);
                }
                ActionUtilities.CreateAndAddBattleEvent(source, healRecipient, selected, 0, result.BaseRoll + result.RollBonus, result.RollBonus, true, result.IsCombo, 0, result.HealAmount, false, result.BaseRoll, battleNarrative);
            }
            else if (selected.Type == ActionType.Buff || selected.Type == ActionType.Debuff)
            {
                Actor effectRecipient = ActionEffectTargetResolver.ResolvePrimaryRecipient(selected, source, target);
                if (selected.Type == ActionType.Buff && effectRecipient is Character buffCharacter && selected.Advanced.MaxHealthIncrease > 0)
                    ActionUtilities.ApplyMaxHealthIncrease(buffCharacter, selected.Advanced.MaxHealthIncrease);
                int totalRoll = result.ModifiedBaseRoll + result.RollBonus;
                ActionUtilities.CreateAndAddBattleEvent(source, effectRecipient, selected, 0, totalRoll, result.RollBonus, true, result.IsCombo, 0, 0, result.IsCritical, result.BaseRoll, battleNarrative);
            }
            else
            {
                Actor displayRecipient = ActionEffectTargetResolver.ResolvePrimaryRecipient(selected, source, target);
                ActionUtilities.CreateAndAddBattleEvent(source, displayRecipient, selected, 0, result.ModifiedBaseRoll + result.RollBonus, result.RollBonus, true, result.IsCombo, 0, 0, false, result.BaseRoll, battleNarrative);
            }

            if (selected.ActionAttackBonuses != null && source is Character bonusSourceCharacter && !(bonusSourceCharacter is Enemy))
            {
                bonusSourceCharacter.Effects.AddActionAttackBonuses(selected.ActionAttackBonuses, selected, bonusSourceCharacter);
                // ACTION cadence: FIFO layers â€” one layer consumed per hero attack roll (enemy turns do not count).
                // Spreadsheet Count / duration = number of consecutive hero actions that receive one application each.
                bool grantOnComboSuccess = result.IsCombo && selected.IsComboAction;
                if (grantOnComboSuccess)
                {
                    var comboActions = ActionUtilities.GetComboActions(bonusSourceCharacter);
                    if (comboActions.Count > 0)
                    {
                        int previewSlot = ActionUtilities.GetNextComboSlotForPendingBonuses(
                            bonusSourceCharacter, selected, comboActions);
                        foreach (var group in selected.ActionAttackBonuses.BonusGroups)
                        {
                            var ct = CadenceKeywords.NormalizeCadenceType(
                                string.IsNullOrEmpty(group.CadenceType) ? group.Keyword : group.CadenceType);
                            if (!CadenceKeywords.IsAction(ct) || group.Bonuses == null)
                                continue;
                            DepositActionCadenceGroup(bonusSourceCharacter, selected, group, comboActions, previewSlot);
                        }
                    }
                }
            }
            // Sheet accuracy (hero / enemy columns) is omitted from this roll when cadence is not TURN
            // (see Action.DefersSheetCombatPackagesToNextHeroRoll). On a successful hit only: queue hero ACCURACY
            // FIFO layers (same pipeline as peeked ACCURACY in ActionExecutionFlow / ActionSelector) â€” not SetTempRollBonus,
            // so the HUD shows a single "Accuracy" line. Enemy debuff uses RollPenalty on the target for their next N attack/spell rolls (N = duration).
            if (Action.DefersSheetCombatPackagesToNextHeroRoll(selected))
            {
                bool actionCadenceDeferred = CadenceKeywords.IsAction(selected.Cadence);
                if (!actionCadenceDeferred || result.IsCombo)
                {
                int accTurns = selected.Advanced.RollBonusDuration > 0
                    ? selected.Advanced.RollBonusDuration
                    : (selected.ComboBonusDuration > 0 ? selected.ComboBonusDuration : 1);
                if (accTurns < 1) accTurns = 1;

                if (actionCadenceDeferred && selected.IsComboAction && source is Character comboClipHero && !(comboClipHero is Enemy))
                {
                    var comboActionsForClip = ActionUtilities.GetComboActions(comboClipHero);
                    if (comboActionsForClip.Count > 0)
                    {
                        int remaining = ActionUtilities.CountRemainingComboActionsAfter(selected, comboActionsForClip);
                        if (remaining >= 0)
                            accTurns = Math.Min(accTurns, remaining);
                    }
                }

                // Use this swing's resolved hit count — not strip peek after bank deposit (would apply Rapid Strike's +1 MH to itself).
                int hitLayers = Math.Max(1, result.ResolvedMultiHitCount);

                if (selected.Advanced.RollBonus != 0 && accTurns > 0
                    && !Actions.Conditional.ActionTriggerOwnership.IsMechanicOwned(selected, "hero_accuracy"))
                {
                    int scaledRollBonus = selected.Advanced.RollBonus * hitLayers * CritAmplifier.For(source);
                    if (source is Character heroAcc && !(heroAcc is Enemy))
                    {
                        if (CadenceKeywords.IsFight(selected.Cadence) || CadenceKeywords.IsDungeon(selected.Cadence))
                        {
                            CadenceScopedBuffApplicator.DepositToScope(heroAcc, CadenceKeywords.Normalize(selected.Cadence),
                                new List<ActionAttackBonusItem>
                                {
                                    new ActionAttackBonusItem { Type = "ACCURACY", Value = scaledRollBonus }
                                }, accTurns);
                        }
                        else
                        {
                            int? accPreview = null;
                            var accCombo = ActionUtilities.GetComboActions(heroAcc);
                            if (accCombo.Count > 0)
                                accPreview = ActionUtilities.GetNextComboSlotForPendingBonuses(heroAcc, selected, accCombo);
                            heroAcc.Effects.AccumulatePendingActionCadenceBank(new List<ActionAttackBonusItem>
                            {
                                new ActionAttackBonusItem { Type = "ACCURACY", Value = scaledRollBonus }
                            }, accTurns, accPreview);
                        }
                    }
                    else if (source is Enemy enemyAcc)
                    {
                        enemyAcc.Effects.AccumulatePendingActionCadenceBank(new List<ActionAttackBonusItem>
                        {
                            new ActionAttackBonusItem { Type = "ACCURACY", Value = scaledRollBonus }
                        }, accTurns);
                    }
                }

                if (!ReferenceEquals(source, target) && selected.Advanced.EnemyRollBonus < 0 && accTurns > 0
                    && !Actions.Conditional.ActionTriggerOwnership.IsMechanicOwned(selected, "enemy_accuracy"))
                    target.ApplyRollPenalty(-selected.Advanced.EnemyRollBonus * hitLayers, accTurns);
                }
            }
            if (source is Character modSourceCharacter && !(modSourceCharacter is Enemy))
            {
                int? nextComboSlot = null;
                if (result.IsCombo && selected.IsComboAction && CadenceKeywords.IsAction(selected.Cadence))
                {
                    var comboActions = ActionUtilities.GetComboActions(modSourceCharacter);
                    if (comboActions.Count > 0)
                        nextComboSlot = ActionUtilities.GetNextComboSlotForPendingBonuses(modSourceCharacter, selected, comboActions);
                }
                modSourceCharacter.Effects.AddModifierBonusesFromAction(selected, nextComboSlot, useEnemySpreadsheetMods: false, modSourceCharacter);
                var enemyTargetMods = CharacterEffectsState.BuildModifierBonusesFromActionFields(selected, useEnemySpreadsheetMods: true);
                enemyTargetMods = Actions.Conditional.ActionTriggerOwnership.FilterOutOwnedSheetMods(
                    selected, enemyTargetMods, useEnemySpreadsheetMods: true);
                if (enemyTargetMods.Count > 0 && target is Enemy enemyReceivingMods)
                    enemyReceivingMods.Effects.AddPendingActionBonusesNextHeroRoll(enemyTargetMods);
            }
            else if (source is Enemy enemyModSource)
            {
                int? nextComboSlot = null;
                if (result.IsCombo && selected.IsComboAction && CadenceKeywords.IsAction(selected.Cadence))
                {
                    var enemyComboActions = ActionUtilities.GetComboActions(enemyModSource);
                    if (enemyComboActions.Count > 0)
                        nextComboSlot = ActionUtilities.GetNextComboSlotForPendingBonuses(enemyModSource, selected, enemyComboActions);
                }
                enemyModSource.Effects.AddModifierBonusesFromAction(selected, nextComboSlot, useEnemySpreadsheetMods: true);
            }
            CombatEffectsSimplified.ApplyStatusEffects(selected, source, target, result.StatusEffectMessages, hitEvent);
            statusBefore.PublishGained(source, target, selected);

            if (source is Character mechanicHero && mechanicHero is not Enemy)
                ActionMechanicTagProcessor.QueueNextActionBonuses(mechanicHero, selected);

            if (selected.Name == "FOLLOW THROUGH" && source is Character followThroughCharacter && !(followThroughCharacter is Enemy))
            {
                followThroughCharacter.Effects.NextTurnDamageMultiplier = 3.0;
                var followStatEntries = GetStatBonusEntries(selected);
                var firstFollow = followStatEntries.Count > 0 ? followStatEntries[0] : null;
                if (firstFollow != null && (firstFollow.Value != 0 || !string.IsNullOrEmpty(firstFollow.Type)))
                {
                    followThroughCharacter.Effects.NextTurnStatBonus = firstFollow.Value;
                    followThroughCharacter.Effects.NextTurnStatBonusType = firstFollow.Type;
                    followThroughCharacter.Effects.NextTurnStatBonusDuration = CadenceToStatBonusDuration(selected.Cadence);
                }
            }
            else
            {
                var statEntries = GetStatBonusEntries(selected);
                if (statEntries.Count > 0 && source is Character statBonusCharacter && !(statBonusCharacter is Enemy)
                    && !DefersStatBonusToCadenceQueue(selected))
                {
                    if (CadenceKeywords.IsFight(selected.Cadence) || CadenceKeywords.IsDungeon(selected.Cadence))
                    {
                        int stackTimes = selected.ComboBonusDuration > 0 ? selected.ComboBonusDuration : 1;
                        var items = new List<ActionAttackBonusItem>();
                        foreach (var entry in statEntries)
                        {
                            if (entry.Value == 0 && string.IsNullOrEmpty(entry.Type)) continue;
                            string statType = (entry.Type ?? "").ToUpper();
                            if (string.IsNullOrEmpty(statType)) continue;
                            items.Add(new ActionAttackBonusItem { Type = statType, Value = entry.Value * CritAmplifier.For(statBonusCharacter) });
                        }
                        if (items.Count > 0)
                            CadenceScopedBuffApplicator.DepositToScope(statBonusCharacter, CadenceKeywords.Normalize(selected.Cadence), items, stackTimes);
                    }
                    else
                    {
                        int duration = CadenceToStatBonusDuration(selected.Cadence);
                        foreach (var entry in statEntries)
                        {
                            if (entry.Value == 0 && string.IsNullOrEmpty(entry.Type)) continue;
                            string statType = (entry.Type ?? "").ToUpper();
                            if (string.IsNullOrEmpty(statType)) continue;
                            if (!DynamicAttributeCategoryResolver.IsStatOrDynamicCategoryType(statType)) continue;
                            string concrete = DynamicAttributeCategoryResolver.ResolveStatBonusTypeToConcreteCode(statBonusCharacter, statType);
                            if (concrete != DynamicAttributeCategoryResolver.CodeStrength && concrete != DynamicAttributeCategoryResolver.CodeAgility
                                && concrete != DynamicAttributeCategoryResolver.CodeTechnique && concrete != DynamicAttributeCategoryResolver.CodeIntelligence)
                                continue;
                            int currentBonus = ReadTempStatBonusForResolvedCode(statBonusCharacter, concrete);
                            statBonusCharacter.ApplyStatBonus(currentBonus + entry.Value * CritAmplifier.For(statBonusCharacter), statType, duration);
                        }
                    }
                }
            }

            if (target is Enemy enemyTarget)
            {
                if (enemyTarget.CurrentHealth <= 0)
                {
                    var deathEvent = ActionEventPublisher.PublishEnemyDeath(
                        source, target, selected, result.Damage, result.AttackRoll);
                    CombatEffectsSimplified.ApplyStatusEffects(
                        selected, source, target, result.StatusEffectMessages, deathEvent);
                }
                else
                {
                    double healthPercentage = (double)enemyTarget.CurrentHealth / enemyTarget.MaxHealth;
                    var thresholds = GetHealthThresholds(selected);
                    // "Each time your hit pushes an enemy past a health milestone" (TriggerEvents): only a milestone this
                    // hit crossed counts (2026-11-29: it fired on every hit while the foe stayed below one).
                    var candidates = thresholds.Where(t => t >= healthPercentage && t < thresholdHealthBefore).OrderBy(t => t).ToList();
                    if (candidates.Count > 0)
                    {
                        var thresholdEvent = ActionEventPublisher.PublishHealthThreshold(
                            source, target, selected, candidates[0], result.AttackRoll);
                        CombatEffectsSimplified.ApplyStatusEffects(
                            selected, source, target, result.StatusEffectMessages, thresholdEvent);
                    }
                }
            }

            // Heroes and enemies (Enemy : Character) share combo-step advancement on successful combo-threshold rolls.
            // Nested retriggers do not move the strip; retrigger_next advances once after the encore.
            if (RetriggerDepth == 0 && source is Character comboCharacter)
            {
                int comboStepBeforeAdvance = comboCharacter.ComboStep;
                // Must match the effective combo threshold used for IsCombo / UI (per-roll COMBO bonuses, action roll mods, cascades).
                int comboThreshold = RollModificationManager.GetThresholdManager().GetComboThreshold(comboCharacter);
                // Only advance combo step when the executed action was a combo action (prevents skipping slots on normal attacks)
                if (selected.IsComboAction)
                {
                    if (comboCharacter.ComboStep == 0)
                    {
                        if (result.AttackRoll >= comboThreshold)
                            comboCharacter.IncrementComboStep(selected);
                    }
                    else if (comboCharacter.ComboStep == 1)
                    {
                        if (result.AttackRoll >= comboThreshold)
                            comboCharacter.IncrementComboStep(selected);
                        else
                            comboCharacter.ComboStep = 0;
                    }
                    else if (comboCharacter.ComboStep >= 2)
                    {
                        if (result.AttackRoll >= comboThreshold)
                            comboCharacter.IncrementComboStep(selected);
                        else
                            comboCharacter.ComboStep = 0;
                    }

                    // Action Interaction Lab: on a successful combo hit, advance the strip if threshold logic did not
                    // (sandbox UX â€” avoids catalog stuck on slot 1 when attack total is below combo threshold).
                    if (ActionInteractionLabSession.Current is { } labForStrip
                        && !(comboCharacter is Enemy)
                        && result.Hit
                        && comboCharacter.ComboStep == comboStepBeforeAdvance
                        && string.Equals(comboCharacter.Name, labForStrip.LabPlayer.Name, StringComparison.Ordinal))
                    {
                        comboCharacter.IncrementComboStep(selected);
                    }
                }
                else if ((selected.Type == ActionType.Attack || selected.Type == ActionType.Spell)
                         && !result.KeepChain // Frenzy's HIT keeps the chain (BarbarianKit)
                         && ComboSystemConfig.EffectiveResetChainOnNormalHit(GameConfiguration.Instance.ComboSystem))
                {
                    // A completed normal (non-combo) attack breaks the chain â€” start the combo sequence over
                    // (comboSystem.resetChainOnNormalHit = false keeps the chain until a miss).
                    comboCharacter.ResetCombo();
                }

                TryApplyComboEndedTriggers(comboCharacter, target, selected, result, comboStepBeforeAdvance);
            }

            CombatTriggerContext.NotifySwingResolved(source, selected, connected: true, missed: false);
        }

        /// <summary>
        /// When a combo chain returns to step 0 from a higher step, publish ComboEnded and apply ONCOMBOEND statuses.
        /// </summary>
        private static void TryApplyComboEndedTriggers(
            Character comboCharacter,
            Actor target,
            Action selected,
            ActionExecutionResult result,
            int comboStepBefore)
        {
            if (comboStepBefore <= 0 || comboCharacter.ComboStep != 0)
                return;

            var ended = ActionEventPublisher.PublishComboEnded(
                comboCharacter, target, selected, result.AttackRoll, result.IsCombo, result.IsCritical, comboStepBefore);
            CombatEffectsSimplified.ApplyStatusEffects(
                selected, comboCharacter, target, result.StatusEffectMessages, ended);
            RPGGame.Combat.Rules.ActionRules.DispatchChainEnded(comboCharacter, target, selected, ended, comboStepBefore, result.StatusEffectMessages);
        }

        private static void ApplyMissOutcome(Actor source, Actor target, ActionExecutionResult result, BattleNarrative? battleNarrative)
        {
            if (source is Character modMissCharacter && !(modMissCharacter is Enemy))
            {
                modMissCharacter.Effects.AddModifierBonusesFromAction(result.SelectedAction, useEnemySpreadsheetMods: false);
                modMissCharacter.Effects.GetAndClearConsumedTurnBonusesThisRoll(); // Discard; TURN bonuses consumed on roll but not applied on miss
                modMissCharacter.Effects.BreakTurnBonusesOnMiss(); // timing.untilMiss grants end here
                if (result.TurnStatSnapshot is { } snapshot)
                    TempStatSnapshot.Restore(modMissCharacter, snapshot);
            }
            else if (source is Enemy enemyMiss)
            {
                enemyMiss.Effects.AddModifierBonusesFromAction(result.SelectedAction, useEnemySpreadsheetMods: true);
            }
            if (source is Character heroMissCadence && !(heroMissCadence is Enemy)
                && result.SelectedAction != null
                && result.PendingActionCadenceLayerPeekedForRoll)
            {
                ResolvePendingActionCadenceBonuses(heroMissCadence, result.SelectedAction, result);
            }
            // Critical miss (fumble): ACTION cadence affects the enemy â€” duration counts down on the enemy's attack rolls, not the hero's.
            if (result.IsCriticalMiss
                && target is Enemy enemyForFumble
                && source is Character heroFumble
                && !(heroFumble is Enemy)
                && result.SelectedAction?.ActionAttackBonuses?.BonusGroups != null)
            {
                foreach (var group in result.SelectedAction.ActionAttackBonuses.BonusGroups)
                {
                    var ct = CadenceKeywords.NormalizeCadenceType(
                        string.IsNullOrEmpty(group.CadenceType) ? group.Keyword : group.CadenceType);
                    if (!CadenceKeywords.IsAction(ct) || group.Bonuses == null)
                        continue;
                    int layers = ActionCadenceDurationResolver.GetRequestedLayerCount(result.SelectedAction, group);
                    if (layers < 1) layers = 1;
                    var payload = CloneActionAttackBonusItems(group.Bonuses);
                    enemyForFumble.Effects.AccumulatePendingActionCadenceBank(payload, layers);
                }
            }
            var missEvent = ActionEventPublisher.PublishActionMiss(source, target, result.SelectedAction!, result.AttackRoll, result.IsCriticalMiss, result.IsChainBreak);
            if (result.SelectedAction != null)
            {
                CombatEffectsSimplified.ApplyStatusEffects(
                    result.SelectedAction, source, target, result.StatusEffectMessages, missEvent);
            }
            // The strip card that was up hears the miss (its ONMISS / ONCRITICALMISS lines); the swing itself was plain.
            if (RetriggerDepth == 0 && source is Character upHero && target != null)
            {
                var strip = ActionUtilities.GetComboActions(upHero);
                if (strip.Count > 0)
                {
                    var up = strip[((upHero.ComboStep % strip.Count) + strip.Count) % strip.Count];
                    if (up != null && !ReferenceEquals(up, result.SelectedAction))
                        RPGGame.Combat.Rules.ActionRules.DispatchMissed(up, missEvent, source, target, result.StatusEffectMessages);
                }
            }
            if (source is Character characterMiss)
                ActionStatisticsTracker.RecordMissAction(characterMiss, result.BaseRoll, result.RollBonus);
            // Exemption rules (WHILE -> EXEMPT COMBO): the miss doesn't end the hero's combo.
            // Grit Teeth (BarbarianKit): the saved miss keeps the combo and re-rolls.
            if (RetriggerDepth == 0 && source is Character comboCharacterMiss && !result.KeepChain
                && !(comboCharacterMiss is not Enemy && CrossWires.Exempt(comboCharacterMiss, "COMBO", target)))
            {
                int stepBeforeMiss = comboCharacterMiss.ComboStep;
                comboCharacterMiss.ComboStep = 0;
                if (result.SelectedAction != null && stepBeforeMiss > 0)
                {
                    var ended = ActionEventPublisher.PublishComboEnded(
                        comboCharacterMiss, target, result.SelectedAction, result.AttackRoll, false, false, stepBeforeMiss);
                    CombatEffectsSimplified.ApplyStatusEffects(
                        result.SelectedAction, comboCharacterMiss, target!, result.StatusEffectMessages, ended);
                    RPGGame.Combat.Rules.ActionRules.DispatchChainEnded(comboCharacterMiss, target!, result.SelectedAction, ended, stepBeforeMiss, result.StatusEffectMessages);
                }
            }
            ActionUtilities.CreateAndAddBattleEvent(source, target!, result.SelectedAction!, 0, result.ModifiedBaseRoll + result.RollBonus, result.RollBonus, false, false, 0, 0, false, result.BaseRoll, battleNarrative);
            CombatTriggerContext.NotifySwingResolved(source, result.SelectedAction, connected: false, missed: true);
        }

        /// <summary>
        /// One ACTION-cadence group from a combo hit. ×1 with no timing → the additive bank (next action).
        /// ×N spreads one copy onto each of the next N strip slots (per-slot queue, redeemed when that slot lands a combo);
        /// <see cref="CadenceTiming"/> picks the start slot (slot / delay), scales per application (ramp / decay / perSlot),
        /// gates on this action's slot (slotIf), or keeps the old all-on-one-action burst (shape charge).
        /// </summary>
        /// <param name="layerCount">GRANT ... FOR slots k (rules): the rule's k, instead of the swinging card's own duration.</param>
        /// <param name="amplifyCrit">False when the caller already amplified the amount (rule grants).</param>
        internal static void DepositActionCadenceGroup(
            Character hero, Action selected, ActionAttackBonusGroup group, List<Action> comboActions, int previewSlot,
            int? layerCount = null, bool amplifyCrit = true)
        {
            var timing = group.Timing;
            int n = comboActions.Count;
            int sourceSlot = ActionUtilities.GetComboSlotForPendingBonuses(hero, selected, comboActions);
            if (timing != null && !timing.SlotIfHolds(sourceSlot, n))
                return;
            double perSlot = (timing?.PerSlot == true ? sourceSlot + 1 : 1) * (timing?.PerTagFactor(comboActions, hero) ?? 1)
                * (amplifyCrit ? CritAmplifier.For(hero) : 1); // Q7: a crit's ACTION grants are amplified
            int Requested() => layerCount ?? ActionCadenceDurationResolver.GetRequestedLayerCount(selected, group);
            int Granted()
            {
                if (layerCount == null)
                    return ActionCadenceDurationResolver.ResolveGrantedLayers(selected, group, comboActions, selected);
                int remaining = ActionUtilities.CountRemainingComboActionsAfter(selected, comboActions);
                return remaining >= 0 ? Math.Min(layerCount.Value, remaining) : layerCount.Value;
            }
            if (perSlot <= 0)
                return;

            if (timing?.IsCharge == true)
            {
                // Charge: all copies on the next combo action (clipped at strip end, the pre-2026-11-15 ACTION ×N).
                int layers = Granted();
                if (layers > 0)
                    hero.Effects.AccumulatePendingActionCadenceBank(CadenceTiming.Scale(group.Bonuses, perSlot), layers, previewSlot);
                return;
            }

            // Explicit placement (slot / delay) may wrap the strip into the next combo cycle.
            if (!string.IsNullOrWhiteSpace(timing?.Slot) || (timing?.Delay ?? 0) > 0)
            {
                int requested = Math.Max(1, Requested());
                SpreadActionCadence(hero, group, timing, sourceSlot, n, requested, perSlot);
                return;
            }

            // "Next N actions": clipped to the slots left in this combo cycle (a finisher's ×N grants nothing,
            // but its ×1 "next action" carries to the next cycle's opener).
            int granted = Granted();
            if (granted <= 0)
            {
                // Playtest 11-21: a "Next action" (×1) grant from the finisher carries to the next cycle's opener
                // (previewSlot wraps to slot 0) instead of vanishing — WIND UP last on the starter strip did nothing.
                if (n > 0 && Requested() <= 1)
                    hero.Effects.AccumulatePendingActionCadenceBank(CadenceTiming.Scale(group.Bonuses, perSlot), 1, previewSlot);
                return;
            }
            if (granted == 1)
            {
                hero.Effects.AccumulatePendingActionCadenceBank(CadenceTiming.Scale(group.Bonuses, perSlot), 1, previewSlot);
                return;
            }
            SpreadActionCadence(hero, group, timing, sourceSlot, n, granted, perSlot);
        }

        private static void SpreadActionCadence(
            Character hero, ActionAttackBonusGroup group, CadenceTiming? timing, int sourceSlot, int n, int count, double perSlot)
        {
            var slots = CadenceTiming.ResolveActionSlots(timing, sourceSlot, n, count);
            for (int k = 0; k < slots.Count; k++)
            {
                double factor = perSlot * (timing?.ShapeFactor(k + 1, slots.Count) ?? 1);
                hero.Effects.AddPendingActionBonuses(slots[k], CadenceTiming.Scale(group.Bonuses, factor));
            }
        }

        /// <summary>
        /// ACTION cadence slot + bank: peeked during roll prep for threshold/roll help.
        /// Redeemed (consumed + applied) only on hit+combo. Miss and non-combo hit leave
        /// pending bonuses in place so the next-action strip stays updated until a combo lands.
        /// </summary>
        private static void ResolvePendingActionCadenceBonuses(Character hero, Action selectedAction, ActionExecutionResult result)
        {
            if (!result.PendingActionCadenceLayerPeekedForRoll)
                return;

            // Stay pending across misses / normal hits; only combo redeems the bank and slot.
            if (!result.IsCombo)
                return;

            var slotConsumed = new List<ActionAttackBonusItem>();
            var bankConsumed = new List<ActionAttackBonusItem>();
            var comboActions = ActionUtilities.GetComboActions(hero);
            if (comboActions.Count > 0)
            {
                int currentSlot = ActionUtilities.GetComboSlotForPendingBonuses(hero, selectedAction, comboActions);
                slotConsumed = hero.Effects.ConsumePendingActionBonusesForSlot(currentSlot);
                if (hero.Effects.ShouldPeekActionCadenceBankForExecutedSlot(currentSlot))
                    bankConsumed = hero.Effects.ConsumePendingActionBonusesNextHeroRoll();
            }
            else if (hero.Effects.ShouldPeekActionCadenceBankForExecutedSlot(0))
            {
                bankConsumed = hero.Effects.ConsumePendingActionBonusesNextHeroRoll();
            }

            int duration = CadenceToStatBonusDuration(CadenceKeywords.Action);
            ApplyStatBonusesFromCadenceItems(hero, slotConsumed, duration);
            ApplyStatBonusesFromCadenceItems(hero, bankConsumed, duration);
            hero.Effects.AccumulateConsumedModifierBonuses(slotConsumed);
            hero.Effects.AccumulateConsumedModifierBonuses(bankConsumed);
        }

        /// <summary>
        /// Gold strip flash: any successful combo action hit.
        /// Non-combo hits do not flash; the combo card keeps its solid white border.
        /// </summary>
        internal static bool ShouldFlashComboComplete(Character hero, int stripIndexForResolvedSwing, ActionExecutionResult result)
        {
            if (!result.Hit || result.SelectedAction?.IsComboAction != true)
                return false;
            return true;
        }
    }
}
