using RPGGame;
using RPGGame.ActionInteractionLab;
using RPGGame.Actions.Conditional;
using RPGGame.Actions.RollModification;
using RPGGame.Combat;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.Events;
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
        /// <summary>
        /// Gear CRIT shift plus the HIT / COMBO points that could not move a threshold stuck on its floor, spilled into
        /// CRIT at half rate (rounded down: 1 stuck point spills nothing, 2 spill 1).
        /// </summary>
        internal static int CritShiftWithSpill(int gearCrit, int stuckHitComboPoints) =>
            gearCrit + Math.Max(0, stuckHitComboPoints) / 2;

        private static void SelectActionAndResolveRoll(
            Actor source,
            Actor? target,
            ActionExecutionResult result,
            IDictionary<Actor, Action> lastUsedActions,
            IDictionary<Actor, bool> lastCriticalMissStatus,
            Action? forcedAction)
        {
            // Reset before combo vs normal selection so <see cref="ActionSelector"/> does not read stale
            // <see cref="Combat.ThresholdManager"/> state left by the previous attack's ApplyThresholdOverrides.
            var thresholdManager = RollModificationManager.GetThresholdManager();
            thresholdManager.ResetThresholds(source);
            if (target != null)
                thresholdManager.ResetThresholds(target);

            if (source is Character techMilestoneCharacter)
                TechniqueMilestoneThresholdBonuses.Apply(thresholdManager, techMilestoneCharacter);

            // Catalog + suffix + prefix (Swift/HIT, etc.) dice stats: literal threshold shifts, same sign as TECH milestones / FIFO HIT.
            if (source is Character gearCharacter && gearCharacter is not Enemy)
            {
                int eqHit = gearCharacter.Equipment.GetEquipmentStatBonus("HIT", gearCharacter);
                int eqCombo = gearCharacter.Equipment.GetEquipmentStatBonus("COMBO", gearCharacter);
                int eqCrit = gearCharacter.Equipment.GetEquipmentStatBonus("CRIT", gearCharacter);
                // Prototype 2026-11-09: COMBO first (HIT is clamped to COMBO - 2), and whatever HIT / COMBO cannot move
                // because a threshold sits on its floor spills into CRIT at half rate, so those lines keep a use late.
                int overflow = 0;
                if (eqCombo != 0)
                {
                    // Stored base, not the slot-risen value: the rise's cap at 20 would hide how far the base moved.
                    int before = thresholdManager.GetStoredComboThreshold(gearCharacter);
                    thresholdManager.AdjustComboThreshold(gearCharacter, eqCombo);
                    if (eqCombo > 0)
                        overflow += Math.Max(0, eqCombo - (before - thresholdManager.GetStoredComboThreshold(gearCharacter)));
                }
                if (eqHit != 0)
                {
                    int before = thresholdManager.GetHitThreshold(gearCharacter);
                    thresholdManager.AdjustHitThreshold(gearCharacter, eqHit);
                    if (eqHit > 0)
                        overflow += Math.Max(0, eqHit - (before - thresholdManager.GetHitThreshold(gearCharacter)));
                }
                int critShift = CritShiftWithSpill(eqCrit, overflow);
                if (critShift != 0)
                    thresholdManager.AdjustCriticalHitThreshold(gearCharacter, critShift);
                DungeonSearchBuffThresholdApplicator.Apply(gearCharacter, thresholdManager);
                CadenceScopedBuffApplicator.ApplyThresholds(gearCharacter, thresholdManager);
            }

            if (CombatTriggerContext.TryGetCritFaceMin(source, out int critFaceMin))
                thresholdManager.SetCriticalHitThreshold(source, critFaceMin);
            // Mark: the next hit that lands on the target is a critical.
            TempoStatuses.BeforeRoll(source, target, thresholdManager);

            // Consume replace_next_roll (Loaded Dice, etc.) before combo-vs-normal selection so the forced
            // face gates strip picks. Applying it only after SelectActionByEntityType allowed a high raw d20
            // to select SLAM/etc. while the log showed the replaced below-threshold face with combo amp.
            int? replaceFace = null;
            if (CombatTriggerContext.TryConsumePendingReplaceRollFace(source, out int replacedFace))
                replaceFace = replacedFace;

            // Anchor (STRIP anchor): this turn starts the sequence from the anchored slot, then Anchor is spent. Before
            // replace-next, so a replacement stands in for the anchored slot. Retriggers / forced swings leave it alone.
            if (forcedAction == null && RetriggerDepth == 0)
                StripMutationApplier.ApplyAnchor(source, consume: true);

            bool actionChoiceLocked = forcedAction != null;
            Action? selected = forcedAction;
            if (selected == null && StripMutationApplier.TryConsumeReplaceNext(source, out var stripReplace) && stripReplace != null)
            {
                selected = stripReplace;
                actionChoiceLocked = true;
                // The strip advances from the slot this swing replaced, not from wherever the replacement sits.
                if (source is Character replacedHero)
                {
                    int stripLen = ActionUtilities.GetComboActions(replacedHero).Count;
                    replacedHero.ReplacedStripSlot = stripLen > 0 ? replacedHero.ComboStep % stripLen : null;
                }
            }
            result.SelectedAction = selected ?? ActionSelector.SelectActionByEntityType(source, replaceFace);
            if (result.SelectedAction == null) return;
            lastUsedActions[source] = result.SelectedAction;
            // Forced retrigger skips SelectActionByEntityType (which stores a new d20). Roll fresh so the
            // encore does not reuse the outer swing's face (e.g. natural 20).
            if (forcedAction != null && RetriggerDepth > 0)
                ActionSelector.SetStoredActionRoll(source, Dice.Roll(1, 20));
            result.BaseRoll = ActionSelector.GetActionRoll(source);
            // Forced / strip-replaced actions skip selection; still apply the consumed replace face to the die.
            if (replaceFace.HasValue)
            {
                result.BaseRoll = replaceFace.Value;
                ActionSelector.SetStoredActionRoll(source, replaceFace.Value);
            }
            if (source is Character character && !(character is Enemy) && forcedAction == null)
            {
                Action beforeUnique = result.SelectedAction!;
                result.SelectedAction = ActionUtilities.HandleUniqueActionChance(character, result.SelectedAction);
                if (!ReferenceEquals(beforeUnique, result.SelectedAction))
                    actionChoiceLocked = true;
            }

            // Stance is applied after miss salvage so the final hit/miss and named vs unnamed swing win.

            // Roll and threshold bonuses: TURN (consumed per roll), ACTION (peek slot + bank; redeem on hit+combo only — miss/non-combo keep pending)
            int actionBonusAccumulator = 0, actionBonusHit = 0, actionBonusCombo = 0, actionBonusCrit = 0, actionBonusCritMiss = 0;
            bool pendingAdvantage = false, pendingDisadvantage = false;
            if (source is Character actionBonusCharacter && !(actionBonusCharacter is Enemy))
            {
                // 1. ACTION cadence: legacy slot-based pending (peeked per roll) + bank peeked until hit+combo redeems (miss keeps pending)
                var comboActions = ActionUtilities.GetComboActions(actionBonusCharacter);
                int comboLength = comboActions.Count;
                var pendingActionRollBonuses = new List<ActionAttackBonusItem>();
                if (comboLength > 0)
                {
                    int currentSlot = ActionUtilities.GetComboSlotForPendingBonuses(
                        actionBonusCharacter, result.SelectedAction, comboActions);
                    var slotBonuses = actionBonusCharacter.Effects.GetPendingActionBonusesForSlot(currentSlot);
                    if (slotBonuses.Count > 0)
                    {
                        result.PendingActionCadenceLayerPeekedForRoll = true;
                        pendingActionRollBonuses.AddRange(slotBonuses);
                    }
                }
                // Additive bank sticks to PendingActionCadencePreviewSlot so miss→ComboStep=0
                // does not redeem on the wrong strip action (e.g. Rapid Strike after failing Slam).
                if (comboLength > 0)
                {
                    int currentSlotForBank = ActionUtilities.GetComboSlotForPendingBonuses(
                        actionBonusCharacter, result.SelectedAction, comboActions);
                    if (actionBonusCharacter.Effects.ShouldPeekActionCadenceBankForExecutedSlot(currentSlotForBank))
                    {
                        var fifoPeeked = actionBonusCharacter.Effects.PeekPendingActionBonusesNextHeroRoll();
                        if (fifoPeeked.Count > 0)
                        {
                            result.PendingActionCadenceLayerPeekedForRoll = true;
                            pendingActionRollBonuses.AddRange(fifoPeeked);
                        }
                    }
                }
                else
                {
                    var fifoPeeked = actionBonusCharacter.Effects.PeekPendingActionBonusesNextHeroRoll();
                    if (fifoPeeked.Count > 0)
                    {
                        result.PendingActionCadenceLayerPeekedForRoll = true;
                        pendingActionRollBonuses.AddRange(fifoPeeked);
                    }
                }
                if (pendingActionRollBonuses.Count > 0)
                {
                    RollModificationManager.ApplyDeferredThresholdPackageSetPhase(source, pendingActionRollBonuses);
                    foreach (var bonus in pendingActionRollBonuses)
                    {
                        switch ((bonus.Type ?? "").ToUpper())
                        {
                            case "ACCURACY": actionBonusAccumulator += (int)bonus.Value; break;
                            case "HIT": actionBonusHit += (int)bonus.Value; break;
                            case "COMBO": actionBonusCombo += (int)bonus.Value; break;
                            case "CRIT": actionBonusCrit += (int)bonus.Value; break;
                            case "CRIT_MISS": actionBonusCritMiss += (int)bonus.Value; break;
                        }
                    }
                    RollModificationManager.CollectAdvantageFlags(pendingActionRollBonuses, ref pendingAdvantage, ref pendingDisadvantage);
                }
                // 2. Consume TURN bonuses (roll-based; consumed per roll, apply only on hit for stat bonuses)
                var turnBonuses = actionBonusCharacter.Effects.GetAndConsumeTurnBonuses(result.SelectedAction);
                // RELEASE verb: every queued buff lands on this swing.
                double? releaseRate = VerbPresets.GetSpec(result.SelectedAction) is { Kind: VerbKind.Release } releaseSpec
                    ? releaseSpec.Rate : null;
                // An item / skill RELEASE queued for this swing (wiring audit 2026-11-27).
                if (VerbPresets.TryTakeRelease(actionBonusCharacter, out double ruleRelease))
                    releaseRate = Math.Max(releaseRate ?? 0, ruleRelease);
                if (releaseRate is { } rate)
                {
                    var strip = ActionUtilities.GetComboActions(actionBonusCharacter);
                    int releaseSlot = strip.Count > 0
                        ? ActionUtilities.GetComboSlotForPendingBonuses(actionBonusCharacter, result.SelectedAction, strip)
                        : -1;
                    turnBonuses.AddRange(actionBonusCharacter.Effects.ReleaseQueuedBonuses(1.0 + rate / 100.0, releaseSlot));
                }
                RollModificationManager.ApplyDeferredThresholdPackageSetPhase(source, turnBonuses);
                actionBonusCharacter.Effects.AccumulateConsumedModifierBonuses(turnBonuses);
                actionBonusCharacter.Effects.SetConsumedTurnBonusesThisRoll(turnBonuses);
                if (turnBonuses.Any(b => DynamicAttributeCategoryResolver.IsStatOrDynamicCategoryType((b.Type ?? "").ToUpper())))
                {
                    result.TurnStatSnapshot = TempStatSnapshot.Capture(actionBonusCharacter);
                    ApplyStatBonusesFromCadenceItems(actionBonusCharacter, turnBonuses, duration: 1);
                }
                foreach (var bonus in turnBonuses)
                {
                    switch (bonus.Type.ToUpper())
                    {
                        case "ACCURACY": actionBonusAccumulator += (int)bonus.Value; break;
                        case "HIT": actionBonusHit += (int)bonus.Value; break;
                        case "COMBO": actionBonusCombo += (int)bonus.Value; break;
                        case "CRIT": actionBonusCrit += (int)bonus.Value; break;
                        case "CRIT_MISS": actionBonusCritMiss += (int)bonus.Value; break;
                    }
                }
                RollModificationManager.CollectAdvantageFlags(turnBonuses, ref pendingAdvantage, ref pendingDisadvantage);
                // 3. Fight/Dungeon scoped bonuses (persistent for scope; peek without consumption)
                var scopedBonuses = new List<ActionAttackBonusItem>();
                scopedBonuses.AddRange(actionBonusCharacter.FightCadenceBuffs.CopyBonuses());
                scopedBonuses.AddRange(actionBonusCharacter.DungeonCadenceBuffs.CopyBonuses());
                if (scopedBonuses.Count > 0)
                {
                    RollModificationManager.ApplyDeferredThresholdPackageSetPhase(source, scopedBonuses);
                    actionBonusCharacter.Effects.AccumulateConsumedModifierBonuses(scopedBonuses);
                    foreach (var bonus in scopedBonuses)
                    {
                        switch ((bonus.Type ?? "").ToUpper())
                        {
                            case "ACCURACY": actionBonusAccumulator += (int)bonus.Value; break;
                            case "HIT": actionBonusHit += (int)bonus.Value; break;
                            case "COMBO": actionBonusCombo += (int)bonus.Value; break;
                            case "CRIT": actionBonusCrit += (int)bonus.Value; break;
                            case "CRIT_MISS": actionBonusCritMiss += (int)bonus.Value; break;
                        }
                    }
                    RollModificationManager.CollectAdvantageFlags(scopedBonuses, ref pendingAdvantage, ref pendingDisadvantage);
                }
                // 4. Passive item / skill rules (WHILE -> HIT / COMBO / CRIT ±n, e.g. the class cadence nodes). The
                // THRESHOLDS panel already showed these (CadenceScopedBuffApplicator.AccumulateRollBonuses) but the roll
                // never applied them (playtest 11-21). Same call as the panel (no action), so display and roll agree.
                actionBonusHit += RPGGame.Combat.FixedMath.Units(CrossWires.Passive(actionBonusCharacter, "HIT"));
                actionBonusCombo += RPGGame.Combat.FixedMath.Units(CrossWires.Passive(actionBonusCharacter, "COMBO"));
                actionBonusCrit += RPGGame.Combat.FixedMath.Units(CrossWires.Passive(actionBonusCharacter, "CRIT"));

                LeatherSetBonus.CollectAdvantageFlags(actionBonusCharacter, ref pendingAdvantage, ref pendingDisadvantage, consume: RetriggerDepth == 0);
            }
            else if (source is Enemy enemyAttacker)
            {
                // Written enemy lines: WHILE -> HIT / CRIT ±n (2026-11-28).
                actionBonusHit += RPGGame.Combat.FixedMath.Units(CrossWires.Passive(enemyAttacker, "HIT"));
                actionBonusCrit += RPGGame.Combat.FixedMath.Units(CrossWires.Passive(enemyAttacker, "CRIT"));
                // Fumble-routed ACTION cadence: consume one layer per enemy attack roll only (not on hero turns)
                var layer = enemyAttacker.Effects.ConsumePendingActionBonusesNextHeroRoll();
                if (layer.Count > 0)
                {
                    RollModificationManager.ApplyDeferredThresholdPackageSetPhase(source, layer);
                    enemyAttacker.Effects.AccumulateConsumedModifierBonuses(layer);
                    foreach (var bonus in layer)
                    {
                        switch ((bonus.Type ?? "").ToUpper())
                        {
                            case "ACCURACY": actionBonusAccumulator += (int)bonus.Value; break;
                            case "HIT": actionBonusHit += (int)bonus.Value; break;
                            case "COMBO": actionBonusCombo += (int)bonus.Value; break;
                            case "CRIT": actionBonusCrit += (int)bonus.Value; break;
                            case "CRIT_MISS": actionBonusCritMiss += (int)bonus.Value; break;
                        }
                    }
                    RollModificationManager.CollectAdvantageFlags(layer, ref pendingAdvantage, ref pendingDisadvantage);
                }
            }
            // Surprise / scouting opener: the first roll of the fight is made with advantage.
            if (source.TryConsumeEncounterAdvantage())
                pendingAdvantage = true;
            result.ModifiedBaseRoll = RollModificationManager.ApplyMultiDiceRoll(
                result.BaseRoll, pendingAdvantage, pendingDisadvantage, result.SelectedAction, source, target,
                out var multiDiceDetail);
            result.MultiDiceRollDetail = multiDiceDetail;
            if (source is Character envHero && envHero is not Enemy)
            {
                var structure = EnvironmentRollModifier.ResolveStructureRollShift(
                    CombatEnvironmentContext.CurrentRoom, envHero, result.ModifiedBaseRoll);
                result.ModifiedBaseRoll = structure.Roll;
                result.StructureRollShift = structure.AppliedDelta;
                result.StructureRollLabel = structure.Label;
            }
            RollModificationManager.ApplyThresholdOverrides(result.SelectedAction, source, target);
            ActionRollTagProcessor.ApplyRollTags(result.SelectedAction, source);
            EnvironmentRollModifier.ApplyUnstableThresholdShift(CombatEnvironmentContext.CurrentRoom, source);
            // Exposed terrain: everyone in the room crits a face lower.
            if (CombatEnvironmentContext.CurrentRoom is { CritShift: not 0 } critRoom && source is Character)
                RollModificationManager.GetThresholdManager().AdjustCriticalHitThreshold(source, critRoom.CritShift);
            // Tiny prefix: the hero needs a higher roll to hit it.
            if (source is Character evasionHero && evasionHero is not Enemy && target is Enemy evasive
                && EnemyAffixRuntime.Evasion(evasive) is int evade and > 0)
                RollModificationManager.GetThresholdManager().AdjustHitThreshold(source, -evade);
            // FIFO / TURN ACCURACY: shift hit and combo thresholds only (not crit or crit miss).
            if (actionBonusAccumulator != 0)
            {
                thresholdManager.AdjustHitThreshold(source, actionBonusAccumulator);
                thresholdManager.AdjustComboThreshold(source, actionBonusAccumulator);
            }
            // Pending queue: SET_* deferred overrides first, then deltas (crit miss → crit → combo → hit).
            if (actionBonusCritMiss != 0 && source is Character cmBonusCharacter)
                thresholdManager.AdjustCriticalMissThreshold(cmBonusCharacter, actionBonusCritMiss);
            if (actionBonusCrit != 0 && source is Character critBonusCharacter)
                thresholdManager.AdjustCriticalHitThreshold(critBonusCharacter, actionBonusCrit);
            if (actionBonusCombo != 0 && source is Character comboBonusCharacter)
                thresholdManager.AdjustComboThreshold(comboBonusCharacter, actionBonusCombo);
            if (actionBonusHit != 0 && source is Character hitBonusCharacter)
                thresholdManager.AdjustHitThreshold(hitBonusCharacter, actionBonusHit);

            // Persistent + temporary combo-threshold bonuses (gear-derived ComboBonus and short-lived TempComboBonus).
            // These lower the required combo threshold, and must affect both action selection previews and combat resolution.
            if (source is Character comboThresholdBonusCharacter && comboThresholdBonusCharacter is not Enemy)
            {
                int temp = comboThresholdBonusCharacter.Effects.ConsumeTempComboBonus();
                int bonus = comboThresholdBonusCharacter.Effects.ComboBonus + temp;
                if (bonus != 0)
                    thresholdManager.AdjustComboThreshold(comboThresholdBonusCharacter, bonus);
            }

            if (!actionChoiceLocked
                && TryReconcileSelectedActionToResolvedDie(source, result, lastUsedActions))
            {
                ActionRollTagProcessor.ApplyRollTags(result.SelectedAction, source);
            }

            bool hadCritMissPenalty = source.HasCriticalMissPenalty;
            int critMissPenaltyTurns = source.CriticalMissPenaltyTurns;
            RefreshRollOutcomeFlags(
                source, result, thresholdManager, lastCriticalMissStatus, consumeRollBonus: true);
            // What the first pass spent (temp roll bonus): a Luck re-roll of this same roll keeps it.
            int spentRollBonus = result.RollBonus - ActionUtilities.CalculateRollBonus(source, result.SelectedAction, false);
            result.Hit = CombatCalculator.CalculateHit(source, target, result.RollBonus, result.AttackRoll);
            if (!actionChoiceLocked
                && TryReconcileSelectedActionToResolvedDie(source, result, lastUsedActions))
            {
                ActionRollTagProcessor.ApplyRollTags(result.SelectedAction, source);
                RefreshRollOutcomeFlags(
                    source, result, thresholdManager, lastCriticalMissStatus, consumeRollBonus: false);
                result.Hit = CombatCalculator.CalculateHit(source, target, result.RollBonus, result.AttackRoll);
            }

            if (!result.Hit && !result.IsCriticalMiss && CombatTriggerContext.TryConsumeMissSalvage(source))
            {
                result.Hit = true;
                result.MissSalvaged = true;
            }
            // Leather's trigger: a failed roll. Luck rolls the die again, once per failed roll, and the better face stands.
            if (!result.Hit && RetriggerDepth == 0 && source is Character luckHero && luckHero is not Enemy
                && LeatherSetBonus.TrySpendReroll(luckHero))
            {
                int failedFace = result.ModifiedBaseRoll;
                int newFace = RollModificationManager.ApplyMultiDiceRoll(
                    Dice.RollLuckDie(20), pendingAdvantage, pendingDisadvantage, result.SelectedAction, source, target);
                newFace = EnvironmentRollModifier.ResolveStructureRollShift(
                    CombatEnvironmentContext.CurrentRoom, luckHero, newFace).Roll;
                result.MultiDiceRollDetail = MultiDiceRollDetail.FromTwoDice(MultiDiceLuckMode.Advantage, failedFace, newFace);
                if (newFace > failedFace)
                {
                    result.ModifiedBaseRoll = newFace;
                    source.HasCriticalMissPenalty = hadCritMissPenalty;
                    source.CriticalMissPenaltyTurns = critMissPenaltyTurns;
                    if (!actionChoiceLocked && TryReconcileSelectedActionToResolvedDie(source, result, lastUsedActions))
                        ActionRollTagProcessor.ApplyRollTags(result.SelectedAction, source);
                    RefreshRollOutcomeFlags(
                        source, result, thresholdManager, lastCriticalMissStatus, consumeRollBonus: false, spentRollBonus);
                    result.Hit = CombatCalculator.CalculateHit(source, target, result.RollBonus, result.AttackRoll);
                }
                result.StatusEffectMessages.Add(
                    $"{luckHero.Name}'s Luck re-rolls {failedFace} into {newFace} ({LeatherSetBonus.RollsLeft(luckHero)} left).");
            }
            // TEST_Barbarian_v1: Frenzy turns a plain HIT into a combo-keeping hit; Grit Teeth may save a miss (re-roll).
            if (RetriggerDepth == 0 && source is Character rerollHero && rerollHero is not Enemy)
                BarbarianKit.AfterRoll(rerollHero, result, result.StatusEffectMessages);
            // Mark is spent by the hit; Brittle by a crit (its bonus rides this swing's damage).
            TempoStatuses.AfterRoll(source, target, result.Hit, result.IsCritical);

            // Named hit sets that action's stance. A miss or unnamed normal hit sets neutral.
            // A salvaged miss counts as a hit, so it takes the action's stance.
            StandingBlock.ApplyFromResolvedSwing(source, result.SelectedAction, result.Hit);
            ActionEventPublisher.PublishActionExecuted(
                source, target, result.SelectedAction, result.AttackRoll, result.IsCombo, result.IsCritical, result.NaturalRollValue);
            // Sheet accuracy + threshold adjustments (and deferred overrides when not TURN cadence) queue for the next application.
            RollModificationManager.EnqueueDeferredRollModThresholdAdjustmentsForNextRoll(result.SelectedAction, source, target);
        }

        /// <summary>
        /// Named combo vs unnamed normal must follow the luck-resolved face (the number after <c>→</c>), not the first d20.
        /// </summary>
        private static bool TryReconcileSelectedActionToResolvedDie(
            Actor source,
            ActionExecutionResult result,
            IDictionary<Actor, Action> lastUsedActions)
        {
            if (result.SelectedAction == null)
                return false;

            Action? resolved = ActionSelector.ResolveActionForResolvedDie(source, result.ModifiedBaseRoll);
            if (resolved == null)
                return false;
            if (ActionsMatchForComboVsNormal(result.SelectedAction, resolved))
                return false;

            result.SelectedAction = resolved;
            lastUsedActions[source] = resolved;
            return true;
        }

        private static bool ActionsMatchForComboVsNormal(Action current, Action resolved)
        {
            if (ReferenceEquals(current, resolved))
                return true;
            bool currentUnnamed = string.IsNullOrEmpty(current.Name) && !current.IsComboAction;
            bool resolvedUnnamed = string.IsNullOrEmpty(resolved.Name) && !resolved.IsComboAction;
            if (currentUnnamed && resolvedUnnamed)
                return true;
            return current.IsComboAction
                && resolved.IsComboAction
                && string.Equals(current.Name, resolved.Name, StringComparison.Ordinal);
        }

        private static void RefreshRollOutcomeFlags(
            Actor source,
            ActionExecutionResult result,
            ThresholdManager thresholdManager,
            IDictionary<Actor, bool> lastCriticalMissStatus,
            bool consumeRollBonus,
            int spentRollBonus = 0)
        {
            result.RollBonus = ActionUtilities.CalculateRollBonus(source, result.SelectedAction, consumeRollBonus) + spentRollBonus;
            result.AttackRoll = result.ModifiedBaseRoll + result.RollBonus;
            result.NaturalRollValue = result.ModifiedBaseRoll;
            // Only a roll that would have been a plain hit outside the chain "ends the chain"; a roll in the miss band
            // is just a miss.
            result.WasMidChain = source is Character { ComboStep: > 0 }
                && (GameConfiguration.Instance.ComboSystem?.MissBelowComboMidChain ?? true)
                && result.AttackRoll > thresholdManager.GetHitThresholdOutsideChain(source);
            int hitThreshold = thresholdManager.GetHitThreshold(source);
            int criticalMissThreshold = thresholdManager.GetCriticalMissThreshold(source);
            int critThresholdRoll = CombatCalculator.GetCritThresholdEvaluationRoll(
                result.AttackRoll, result.RollBonus, source.RollPenalty);
            result.IsCriticalMiss = critThresholdRoll <= criticalMissThreshold && critThresholdRoll <= hitThreshold;
            if (result.IsCriticalMiss)
            {
                source.HasCriticalMissPenalty = true;
                source.CriticalMissPenaltyTurns = 1;
            }
            lastCriticalMissStatus[source] = result.IsCriticalMiss;
            result.IsCombo = result.SelectedAction != null
                && result.SelectedAction.IsComboAction
                && result.AttackRoll >= thresholdManager.GetComboThreshold(source);
            result.IsCritical = critThresholdRoll >= thresholdManager.GetCriticalHitThreshold(source);
            if (CombatTriggerContext.TryGetCritFaceMin(source, out int naturalCritMin)
                && result.ModifiedBaseRoll >= naturalCritMin)
                result.IsCritical = true;
            result.ResolvedCritMissThreshold = criticalMissThreshold;
            result.ResolvedHitThreshold = hitThreshold;
            result.ResolvedComboThreshold = thresholdManager.GetComboThreshold(source);
            result.ResolvedCritThreshold = thresholdManager.GetCriticalHitThreshold(source);
        }
    }
}
