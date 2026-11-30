using System.Collections.Generic;
using RPGGame.Combat.Calculators;
using RPGGame.Combat.UI;
using RPGGame.UI.ColorSystem;

namespace RPGGame.Combat.Sequence
{
    /// <summary>
    /// Builds player-facing sequence HUD steps from an already-resolved swing.
    /// Does not re-run combat math.
    /// </summary>
    public static class CombatSequenceBuilder
    {
        internal static List<CombatSequenceStep> From(ActionExecutionResult result, Actor source, Actor? target)
        {
            var steps = new List<CombatSequenceStep>();
            if (result?.SelectedAction == null)
                return steps;

            Actor? displayTarget = result.EffectiveTarget ?? target;
            AppendSwing(steps, result, source, displayTarget);

            if (result.NestedRetriggerResults != null)
            {
                foreach (var nested in result.NestedRetriggerResults)
                {
                    if (nested?.SelectedAction == null)
                        continue;
                    Actor? nestedTarget = nested.EffectiveTarget ?? displayTarget;
                    AppendSwing(steps, nested, source, nestedTarget);
                }
            }

            return steps;
        }

        /// <summary>Stand-in action for a room turn that rolls under its strike threshold (it advances one length).</summary>
        public static readonly Action QuietRoomAction = new() { Name = "Quiet", Length = 1.0, IsComboAction = false };

        /// <summary>
        /// Environment hazards: Setup + Action + optional Defense + Damage / Effects (or a no-effect Action).
        /// With <paramref name="room"/> and <paramref name="action"/>, the room's d20 strike roll plays as ROLL + OUTCOME
        /// and the steps carry swing info, so the combat board tumbles the die like an actor's swing.
        /// </summary>
        public static List<CombatSequenceStep> FromEnvironmental(
            string actionName,
            int damage,
            int? defenseFace,
            Actor? target,
            int? attackFace = null,
            bool hasStatusEffects = false,
            Environment? room = null,
            Action? action = null)
        {
            var steps = new List<CombatSequenceStep>();
            string name = string.IsNullOrWhiteSpace(actionName) ? "hazard" : actionName;
            steps.Add(new CombatSequenceStep(
                CombatSequenceStepKind.Attacker,
                "ATTACKER",
                Plain("Hazard", ColorPalette.Info)));
            bool rolled = room != null && action != null && room.LastStrikeRoll > 0;
            if (rolled)
                AppendStrikeRoll(steps, room!, struck: true);
            steps.Add(new CombatSequenceStep(
                CombatSequenceStepKind.Action,
                "ACTION",
                Plain(name, ColorPalette.Success)));

            if (defenseFace.HasValue && target != null)
            {
                steps.Add(BuildDefenseStep(
                    defenseFace.Value,
                    attackFace ?? DefenseBlockCalculator.NeutralAttackFace,
                    target,
                    action: null));
            }

            // Status effects land on the target, then the damage number.
            if (hasStatusEffects)
            {
                if (target != null)
                    steps.Add(BuildTargetStep(target));
                steps.Add(new CombatSequenceStep(
                    CombatSequenceStepKind.Effect,
                    "EFFECTS",
                    Plain("status", ColorPalette.Info)));
            }

            if (damage > 0)
            {
                steps.Add(new CombatSequenceStep(
                    CombatSequenceStepKind.Damage,
                    "DAMAGE",
                    Plain(damage.ToString(), ColorPalette.Damage),
                    CombatSequenceCue.HealthBar));
            }

            if (rolled)
                AttachStrikeSwing(steps, room!, action!, struck: true, damage);
            return steps;
        }

        /// <summary>
        /// A room turn whose d20 strike roll came up short: ATTACKER, ROLL, OUTCOME (quiet), ACTION (nothing happens).
        /// </summary>
        public static List<CombatSequenceStep> FromEnvironmentalQuiet(Environment room)
        {
            var steps = new List<CombatSequenceStep>
            {
                new(CombatSequenceStepKind.Attacker, "ATTACKER", Plain("Hazard", ColorPalette.Info))
            };
            AppendStrikeRoll(steps, room, struck: false);
            steps.Add(new CombatSequenceStep(CombatSequenceStepKind.Action, "ACTION", Plain("quiet", ColorPalette.Gray)));
            AttachStrikeSwing(steps, room, QuietRoomAction, struck: false, damage: 0);
            return steps;
        }

        private static void AppendStrikeRoll(List<CombatSequenceStep> steps, Environment room, bool struck)
        {
            int need = room.LastStrikeRollThreshold;
            steps.Add(new CombatSequenceStep(
                CombatSequenceStepKind.Roll,
                "ROLL",
                Plain(room.LastStrikeRoll.ToString(), ColorPalette.White)));
            steps.Add(new CombatSequenceStep(
                CombatSequenceStepKind.Outcome,
                "OUTCOME",
                struck ? Plain($"strikes ({need}+)", ColorPalette.Success) : Plain($"quiet ({need}+)", ColorPalette.Gray)));
        }

        /// <summary>Room rolls hit on <c>LastStrikeRollThreshold</c>+ with no crit or combo bands.</summary>
        private static void AttachStrikeSwing(List<CombatSequenceStep> steps, Environment room, Action action, bool struck, int damage)
        {
            var thresholds = new CombatSequenceThresholds(21, 21, room.LastStrikeRollThreshold, 0);
            var swing = new CombatSequenceSwingInfo(room, action, room.LastStrikeRoll,
                struck ? CombatSequenceSwingOutcome.Hit : CombatSequenceSwingOutcome.Miss, isCritical: false, damage, thresholds);
            foreach (var step in steps)
                step.Swing = swing;
        }

        private static void AppendSwing(
            List<CombatSequenceStep> steps,
            ActionExecutionResult result,
            Actor source,
            Actor? target)
        {
            var selected = result.SelectedAction!;
            int firstStep = steps.Count;
            steps.Add(BuildAttackerStep(source));
            steps.Add(BuildRollStep(result));
            steps.Add(BuildOutcomeStep(result));
            steps.Add(BuildActionStep(selected, result.Hit));

            if (result.Hit
                && target is Character
                && (selected.Type == ActionType.Attack || selected.Type == ActionType.Spell))
            {
                steps.Add(BuildDefenseStep(result.DefenseFace ?? 0, result.ModifiedBaseRoll, target, selected));
            }

            // Status effects land before the damage number (the board's beat order): a TARGET + EFFECTS pair per line.
            if (result.StatusEffectMessages != null)
            {
                Actor? fallback = selected.Target == TargetType.Self ? source : target ?? source;
                foreach (string message in result.StatusEffectMessages)
                    AppendEffect(steps, message, source, target, fallback);
            }

            if (result.Hit && selected.Type == ActionType.Heal)
            {
                var healBeats = CombatSequenceMathBeats.ForHeal(result.HealAmount);
                steps.Add(new CombatSequenceStep(
                    CombatSequenceStepKind.Heal,
                    "HEAL",
                    Last(healBeats),
                    CombatSequenceCue.HealthBar,
                    healBeats));
            }
            else if (result.Hit
                && result.Damage > 0
                && (selected.Type == ActionType.Attack || selected.Type == ActionType.Spell))
            {
                var damageBeats = CombatSequenceMathBeats.ForDamage(result, selected);
                steps.Add(new CombatSequenceStep(
                    CombatSequenceStepKind.Damage,
                    "DAMAGE",
                    Last(damageBeats),
                    CombatSequenceCue.HealthBar,
                    damageBeats));
            }

            var outcome = result.IsCombo && result.Hit
                ? CombatSequenceSwingOutcome.Combo
                : result.Hit ? CombatSequenceSwingOutcome.Hit : CombatSequenceSwingOutcome.Miss;
            int roll = result.AttackRoll != 0 ? result.AttackRoll : result.ModifiedBaseRoll + result.RollBonus;
            CombatSequenceThresholds? thresholds = null;
            if (result.ResolvedCritThreshold is int crit && result.ResolvedComboThreshold is int combo
                && result.ResolvedHitThreshold is int hit && result.ResolvedCritMissThreshold is int critMiss)
                thresholds = new CombatSequenceThresholds(crit, combo, hit + 1, critMiss);
            var swing = new CombatSequenceSwingInfo(source, selected, roll, outcome, result.IsCritical, result.Hit ? result.Damage : 0, thresholds,
                isCriticalMiss: !result.Hit && result.IsCriticalMiss, isChainBreak: result.IsChainBreak);
            for (int i = firstStep; i < steps.Count; i++)
                steps[i].Swing = swing;
        }

        private static CombatSequenceStep BuildAttackerStep(Actor source)
        {
            var builder = new ColoredTextBuilder();
            EntityColorHelper.AppendActorNameColored(builder, source);
            return new CombatSequenceStep(CombatSequenceStepKind.Attacker, "ATTACKER", builder.Build());
        }

        private static CombatSequenceStep BuildTargetStep(Actor who)
        {
            var builder = new ColoredTextBuilder();
            EntityColorHelper.AppendActorNameColored(builder, who);
            return new CombatSequenceStep(CombatSequenceStepKind.Target, "TARGET", builder.Build());
        }

        /// <summary>
        /// One status line as TARGET (the actor it names, else <paramref name="fallback"/>) then EFFECTS (the line with
        /// that name and its "is" / "'s" joiner taken off, e.g. "Goblin is weakened!" → Goblin / weakened).
        /// </summary>
        private static void AppendEffect(List<CombatSequenceStep> steps, string? message, Actor source, Actor? target, Actor? fallback)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;
            // Status lines carry color markup; parse it like the combat log does instead of printing raw codes.
            var segments = TrimSegments(ColoredTextParser.Parse(message.Trim()));
            if (segments.Count == 0)
                return;

            string text = string.Concat(segments.ConvertAll(s => s.Text));
            Actor? who = null;
            foreach (var candidate in new[] { target, source })
            {
                string? name = candidate?.Name;
                if (string.IsNullOrEmpty(name))
                    continue;
                int at = text.StartsWith("[", System.StringComparison.Ordinal) ? 1 : 0;
                if (string.CompareOrdinal(text, at, name, 0, name.Length) != 0)
                    continue;
                who = candidate;
                int cut = at + name.Length;
                string rest = text.Substring(cut);
                if (at == 1 && rest.StartsWith("]", System.StringComparison.Ordinal))
                    rest = rest.Substring(1);
                string joined = rest.TrimStart();
                foreach (string joiner in new[] { "'s ", "is " })
                {
                    if (joined.StartsWith(joiner, System.StringComparison.Ordinal))
                    {
                        joined = joined.Substring(joiner.Length);
                        break;
                    }
                }
                segments = TrimSegments(DropLeading(segments, text.Length - joined.Length));
                break;
            }

            who ??= fallback;
            if (segments.Count > 0 && segments[^1].Text.EndsWith("!", System.StringComparison.Ordinal))
            {
                segments[^1].Text = segments[^1].Text.TrimEnd('!');
                segments = TrimSegments(segments);
            }
            if (segments.Count == 0)
                return;

            if (who != null)
                steps.Add(BuildTargetStep(who));
            steps.Add(new CombatSequenceStep(CombatSequenceStepKind.Effect, "EFFECTS", segments));
        }

        /// <summary>Removes the first <paramref name="count"/> characters across <paramref name="segments"/>.</summary>
        private static List<ColoredText> DropLeading(List<ColoredText> segments, int count)
        {
            while (count > 0 && segments.Count > 0)
            {
                var first = segments[0];
                if (first.Text.Length <= count)
                {
                    count -= first.Text.Length;
                    segments.RemoveAt(0);
                }
                else
                {
                    first.Text = first.Text.Substring(count);
                    count = 0;
                }
            }
            return segments;
        }

        private static CombatSequenceStep BuildActionStep(Action selected, bool hit)
        {
            if (string.IsNullOrWhiteSpace(selected.Name))
            {
                // Plain HIT already lives in OUTCOME; leave ACTION blank so the cell is not redundant.
                if (hit)
                    return new CombatSequenceStep(CombatSequenceStepKind.Action, "ACTION", new List<ColoredText>());
                return new CombatSequenceStep(CombatSequenceStepKind.Action, "ACTION", Plain("miss", ColorPalette.Miss));
            }

            return new CombatSequenceStep(
                CombatSequenceStepKind.Action,
                "ACTION",
                Plain(selected.Name, ColorPalette.Success));
        }

        private static CombatSequenceStep BuildRollStep(ActionExecutionResult result)
        {
            var beats = CombatSequenceMathBeats.ForRoll(result);
            return new CombatSequenceStep(
                CombatSequenceStepKind.Roll,
                "ROLL",
                Last(beats),
                CombatSequenceCue.ThresholdBar,
                beats);
        }

        private static CombatSequenceStep BuildOutcomeStep(ActionExecutionResult result)
        {
            var beats = CombatSequenceMathBeats.ForOutcome(result);
            return new CombatSequenceStep(
                CombatSequenceStepKind.Outcome,
                "OUTCOME",
                Last(beats),
                CombatSequenceCue.StripFlashAndSfx,
                beats);
        }

        private static CombatSequenceStep BuildDefenseStep(
            int defenseFace,
            int attackFace,
            Actor target,
            Action? action)
        {
            var beats = CombatSequenceMathBeats.ForDefense(defenseFace, attackFace, target, action);
            return new CombatSequenceStep(CombatSequenceStepKind.Defense, "DEFENSE", Last(beats), mathBeats: beats);
        }

        private static List<ColoredText> Last(List<List<ColoredText>> beats) =>
            beats.Count > 0 ? beats[beats.Count - 1] : new List<ColoredText>();

        private static List<ColoredText> TrimSegments(List<ColoredText> segments)
        {
            while (segments.Count > 0 && string.IsNullOrWhiteSpace(segments[0].Text))
                segments.RemoveAt(0);
            while (segments.Count > 0 && string.IsNullOrWhiteSpace(segments[segments.Count - 1].Text))
                segments.RemoveAt(segments.Count - 1);
            if (segments.Count > 0)
            {
                segments[0].Text = segments[0].Text.TrimStart();
                segments[segments.Count - 1].Text = segments[segments.Count - 1].Text.TrimEnd();
            }
            return segments;
        }

        private static List<ColoredText> Plain(string text, ColorPalette palette)
        {
            var builder = new ColoredTextBuilder();
            builder.Add(text, palette);
            return builder.Build();
        }

        internal static void SnapshotHealthHolds(ActionExecutionResult result, Actor source, Actor? target)
        {
            if (result == null)
                return;
            result.HealthBarHolds.Clear();
            var selected = result.SelectedAction;
            if (selected == null)
                return;

            Actor? combatTarget = result.EffectiveTarget ?? target;
            if (selected.Type == ActionType.Heal)
            {
                Actor recipient = combatTarget ?? source;
                AddHold(result, recipient);
                return;
            }

            if (selected.Type != ActionType.Attack && selected.Type != ActionType.Spell)
                return;

            if (selected.Target == TargetType.Self)
                AddHold(result, source);
            else
            {
                AddHold(result, combatTarget);
                if (selected.Target == TargetType.SelfAndTarget)
                    AddHold(result, source);
            }
        }

        private static void AddHold(ActionExecutionResult result, Actor? actor)
        {
            if (actor == null)
                return;
            string? id = HealthBarEntityId.ForActor(actor);
            if (id == null)
                return;
            int health = ActionUtilities.GetEntityHealth(actor);
            result.HealthBarHolds.Add((id, health));
            // Hold the painted bar now, before Execute applies damage: a frame painted between the hit and SetPending
            // would otherwise show the drop and then snap back (bar flicker as the turn starts). SetPending re-applies
            // the same values; an earlier hold (outer swing of a retrigger) is kept so the bar stays at pre-swing HP.
            if (CombatSequencePresenter.ShouldPlay() || CombatSequenceFlavorPresenter.ShouldPlay())
                HealthBarDisplayHold.SetIfAbsent(id, health);
        }
    }
}
