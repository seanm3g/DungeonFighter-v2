using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.Actions;
using RPGGame.Actions.RollModification;
using RPGGame.Data;
using RPGGame.Items.Helpers;
using RPGGame.UI.Avalonia.Managers;
using RPGGame.Combat.Rules;

namespace RPGGame
{
    public static partial class CombatActionStripBuilder
    {
        /// <summary>
        /// Swing line for tooltips: sheet % damage/speed (base or effective+amp), not flat/seconds on the strip cards
        /// (<see cref="BuildPanelData"/> when <paramref name="panelIndex"/> is a valid combo slot; otherwise intrinsic action only).
        /// </summary>
        private static string BuildTooltipSwingModsLine(Character? character, Action action, int panelIndex, ActionStripDamageLineMode mode)
        {
            if (character != null && panelIndex >= 0)
            {
                var panels = BuildPanelData(character);
                if (panelIndex < panels.Count)
                {
                    var info = panels[panelIndex];
                    return FormatStripSwingPercentLine(in info, character, action, mode, panelIndex);
                }
            }

            int hits = character != null
                ? RollModificationManager.GetEffectiveMultiHitCountForModifierScaling(action, character)
                : Math.Max(1, action.Advanced?.MultiHitCount ?? 1);

            double baseDamagePct = action.DamageMultiplier * 100.0;
            double baseSpeedPct = action.Length > 0
                ? ActionDisplayFormatter.CalculateActionSpeedPercentage(action)
                : 0;
            if (mode == ActionStripDamageLineMode.EffectiveWithComboAmp && character != null)
                baseDamagePct *= GetStripSwingDisplayAmp(character, action, panelIndex);
            return $"{FormatSwingDamagePercentLine(hits, baseDamagePct)} | {FormatSwingSpeedPercentLine(baseSpeedPct)}";
        }

        private static string FormatTooltipActionName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "?";
            return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(name.Trim().ToLowerInvariant());
        }

        /// <summary>
        /// Row-1 spreadsheet fields (HERO / ENEMY base stats), one display line each: e.g. <c>enemy damage +10%</c>, <c>Hero Amp +10%</c>.
        /// </summary>
        private static List<string> BuildSpreadsheetFriendlyModLines(Action action)
        {
            var lines = new List<string>();
            if (action == null)
                return lines;

            static string F(double v, bool asPercent)
            {
                string n = v.ToString("0.#", CultureInfo.InvariantCulture);
                if (!asPercent)
                    return v > 0 ? $"+{n}" : n;
                return v > 0 ? $"+{n}%" : $"{n}%";
            }

            void tryPercent(string? raw, string label)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return;
                double v = SpreadsheetActionData.ParseNumericValue(raw.Trim());
                if (Math.Abs(v) < 1e-9)
                    return;
                lines.Add($"{label} {F(v, asPercent: true)}");
            }

            void tryMultihit(string? raw, string label)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    return;
                double v = SpreadsheetActionData.ParseNumericValue(raw.Trim());
                if (Math.Abs(v) < 1e-9)
                    return;
                lines.Add($"{label} {F(v, asPercent: false)}");
            }

            tryPercent(action.EnemySpeedMod, "enemy action speed");
            tryPercent(action.EnemyDamageMod, "enemy damage");
            tryMultihit(action.EnemyMultiHitMod, "enemy multihit");
            tryPercent(action.EnemyAmpMod, "enemy amp");

            tryPercent(action.SpeedMod, "Hero action speed");
            tryPercent(action.DamageMod, "Hero damage");
            tryMultihit(action.MultiHitMod, "Hero multihit");
            tryPercent(action.AmpMod, "Hero Amp");

            return lines;
        }

        private static void AddSegment(List<string> segments, string? segment)
        {
            if (segments == null || string.IsNullOrWhiteSpace(segment))
                return;
            if (!segments.Contains(segment))
                segments.Add(segment);
        }

        private static string FormatSignedValue(double value, string suffix = "")
        {
            string n = Math.Abs(value % 1) < 0.0001
                ? value.ToString("0", CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
            return value >= 0 ? $"+{n}{suffix}" : $"{n}{suffix}";
        }

        private static string FormatValue(double value, string suffix = "")
        {
            string n = Math.Abs(value % 1) < 0.0001
                ? value.ToString("0", CultureInfo.InvariantCulture)
                : value.ToString("0.##", CultureInfo.InvariantCulture);
            return $"{n}{suffix}";
        }

        private static string FormatTarget(TargetType target) => target switch
        {
            TargetType.Self => "Self",
            TargetType.SingleTarget => "Enemy",
            TargetType.Environment => "Environment",
#pragma warning disable CS0618
            TargetType.AreaOfEffect => "Environment",
#pragma warning restore CS0618
            TargetType.SelfAndTarget => "Self + Enemy",
            _ => target.ToString()
        };

        private static string BuildActionMetadataLine(Action action)
        {
            string comboText = action.IsComboAction ? "combo action" : "non-combo action";
            return $"Type {action.Type} | Target {FormatTarget(action.Target)} | {comboText}";
        }

        /// <summary>
        /// Sheet-defined hero/enemy accuracy lines (timing differs from <see cref="CombatCalculator.CalculateRollBonus"/> when cadence defers packages).
        /// </summary>
        private static IEnumerable<string> EnumerateSheetAccuracyModifierLines(Action action)
        {
            if (action?.Advanced == null)
                yield break;

            bool deferred = Action.DefersSheetCombatPackagesToNextHeroRoll(action);
            string timing = deferred ? "on hit: next roll" : "current roll";
            if (action.Advanced.RollBonus != 0)
                yield return $"Hero accuracy {FormatSignedValue(action.Advanced.RollBonus)} ({timing})";
            if (action.Advanced.EnemyRollBonus != 0)
            {
                string enemyTiming = deferred && action.Advanced.EnemyRollBonus < 0
                    ? "on hit: target roll penalty"
                    : timing;
                yield return $"Enemy accuracy {FormatSignedValue(action.Advanced.EnemyRollBonus)} ({enemyTiming})";
            }
            if (action.Advanced.RollBonusDuration > 0)
                yield return $"Accuracy duration: {action.Advanced.RollBonusDuration} roll(s)";
        }

        private static void AppendAccuracyLines(List<string> segments, Action action)
        {
            foreach (var line in EnumerateSheetAccuracyModifierLines(action))
                AddSegment(segments, line);
        }

        private static void AppendRollMechanicLines(List<string> segments, Action action)
        {
            var rm = action.RollMods;
            if (rm == null)
                return;

            if (rm.MultipleDiceCount > 1)
                AddSegment(segments, $"Roll dice: {rm.MultipleDiceCount}d20 {rm.MultipleDiceMode}");
            if (rm.ExplodingDice)
                AddSegment(segments, $"Roll dice: explode on {rm.ExplodingDiceThreshold}+");
            if (rm.AllowReroll && rm.RerollChance > 0)
                AddSegment(segments, $"Roll dice: reroll chance {FormatValue(rm.RerollChance * 100, "%")}");
            if (rm.Additive != 0)
                AddSegment(segments, $"Roll modifier: {FormatSignedValue(rm.Additive)}");
            if (Math.Abs(rm.Multiplier - 1.0) > 0.0001)
                AddSegment(segments, $"Roll multiplier: {FormatValue(rm.Multiplier, "x")}");
            if (rm.Min != 1 || rm.Max != 20)
                AddSegment(segments, $"Roll clamp: {rm.Min}-{rm.Max}");
        }

        private static void AppendThresholdLines(List<string> segments, Action action)
        {
            var rm = action.RollMods;
            if (rm == null)
                return;

            string hero = GetThresholdText(action);
            if (!string.IsNullOrEmpty(hero))
                AddSegment(segments, $"Hero thresholds {hero}");

            var enemyParts = new List<string>();
            if (rm.EnemyHitThresholdAdjustment != 0) enemyParts.Add($"H:{rm.EnemyHitThresholdAdjustment:+0;-0;0}");
            if (rm.EnemyComboThresholdAdjustment != 0) enemyParts.Add($"C:{rm.EnemyComboThresholdAdjustment:+0;-0;0}");
            if (rm.EnemyCriticalHitThresholdAdjustment != 0) enemyParts.Add($"Cr:{rm.EnemyCriticalHitThresholdAdjustment:+0;-0;0}");
            if (rm.EnemyCriticalMissThresholdAdjustment != 0) enemyParts.Add($"Cm:{rm.EnemyCriticalMissThresholdAdjustment:+0;-0;0}");
            if (enemyParts.Count > 0)
                AddSegment(segments, $"Enemy thresholds {string.Join(" ", enemyParts)}");

            var overrides = new List<string>();
            if (rm.HitThresholdOverride > 0) overrides.Add($"H={rm.HitThresholdOverride}");
            if (rm.ComboThresholdOverride > 0) overrides.Add($"C={rm.ComboThresholdOverride}");
            if (rm.CriticalHitThresholdOverride > 0) overrides.Add($"Cr={rm.CriticalHitThresholdOverride}");
            if (rm.CriticalMissThresholdOverride > 0) overrides.Add($"Cm={rm.CriticalMissThresholdOverride}");
            if (overrides.Count > 0)
            {
                string both = rm.ApplyThresholdAdjustmentsToBoth ? " (source + target)" : "";
                AddSegment(segments, $"Set thresholds {string.Join(" ", overrides)}{both}");
            }
        }

        private static void AppendTriggerLine(List<string> segments, Action action)
        {
            var conditions = action.Triggers?.TriggerConditions;
            if (conditions == null || conditions.Count == 0)
                return;
            AddSegment(segments, "Triggers: " + string.Join(", ", conditions.Where(c => !string.IsNullOrWhiteSpace(c))));
        }

        private static void AppendStatusLine(List<string> segments, Action action)
        {
            if (action == null)
                return;

            var parts = new List<string>();
            if (action.CausesWeaken) parts.Add("Weaken");
            if (action.CausesStun) parts.Add("Stun");
            if (action.CausesBleed) parts.Add($"Bleed +{(action.BleedAmountToAdd > 0 ? action.BleedAmountToAdd : 1)}");
            if (action.CausesPoison) parts.Add($"Poison +{FormatValue(action.PoisonPercentToAdd > 0 ? action.PoisonPercentToAdd : 1, "% max HP")}");
            if (action.CausesBurn) parts.Add($"Burn +{(action.BurnAmountToAdd > 0 ? action.BurnAmountToAdd : 1)}");
            if (action.CausesAcid) parts.Add($"Acid +{(action.AcidAmountToAdd > 0 ? action.AcidAmountToAdd : 1)}");
            if (action.CausesSlow) parts.Add("Slow");
            if (action.CausesVulnerability) parts.Add("Vulnerability");
            if (action.CausesHarden) parts.Add("Guard");
            if (action.CausesFocus) parts.Add("Focus");
            if (action.CausesExpose) parts.Add("Expose");
            if (action.CausesHPRegen) parts.Add("HP Regen");
            if (action.CausesArmorBreak) parts.Add("Armor Break");
            if (action.CausesPierce) parts.Add("Pierce");
            if (action.CausesSilence) parts.Add("Silence");
            if (action.CausesAbsorb) parts.Add("Absorb");
            if (action.CausesTemporaryHP) parts.Add("Temporary HP");
            if (action.CausesConfusion) parts.Add("Confusion");
            if (action.CausesMark) parts.Add("Mark");
            if (action.CausesDisrupt) parts.Add("Disrupt");
            if (action.CausesStatDrain) parts.Add("Stat Drain");

            if (parts.Count == 0)
                return;

            bool hasDot = action.CausesPoison || action.CausesBurn || action.CausesAcid || action.CausesBleed;
            bool hasTrigger = action.Triggers?.TriggerConditions != null && action.Triggers.TriggerConditions.Count > 0;
            string dotNote = hasDot
                ? hasTrigger ? " (trigger-gated)" : " (DoT applies on crit)"
                : "";
            AddSegment(segments, $"Statuses: {string.Join(", ", parts)}{dotNote}");
        }

        private static string FormatStatBonusDuration(Action action)
        {
            string cadence = (action.Cadence ?? "").Trim();
            if (!string.IsNullOrEmpty(cadence))
                return cadence;
            int duration = action.Advanced?.StatBonusDuration ?? 0;
            return duration > 0 ? $"{duration} turn(s)" : "next use";
        }

        private static void AppendAdvancedMechanicLines(List<string> segments, Action action)
        {
            var adv = action.Advanced;
            if (adv == null)
                return;

            if (action.ComboBonusAmount > 0 && action.ComboBonusDuration > 0)
                AddSegment(segments, $"Combo bonus: +{action.ComboBonusAmount} for {action.ComboBonusDuration} turn(s)");

            if (adv.StatBonuses != null && adv.StatBonuses.Count > 0)
            {
                var parts = adv.StatBonuses
                    .Where(s => s != null && (s.Value != 0 || !string.IsNullOrWhiteSpace(s.Type)))
                    .Select(s => $"{s.Type} {FormatSignedValue(s.Value)}")
                    .ToList();
                if (parts.Count > 0)
                    AddSegment(segments, $"Stat bonus ({FormatStatBonusDuration(action)}): {string.Join(", ", parts)}");
            }
            else if (adv.StatBonus != 0 && !string.IsNullOrWhiteSpace(adv.StatBonusType))
            {
                AddSegment(segments, $"Stat bonus ({FormatStatBonusDuration(action)}): {adv.StatBonusType} {FormatSignedValue(adv.StatBonus)}");
            }

            if (adv.LifestealPercent > 0)
                AddSegment(segments, $"Lifesteal: {adv.LifestealPercent * 100:F0}%");
            if (adv.SkipNextTurn)
                AddSegment(segments, adv.GuaranteeNextSuccess ? "Skips next turn; guarantees next success." : "Skips next turn.");
            if (adv.RepeatLastAction)
                AddSegment(segments, "Repeats last action.");
            if (adv.EnemyRollPenalty != 0)
                AddSegment(segments, $"Enemy roll penalty: {FormatSignedValue(-adv.EnemyRollPenalty)}");
            if (Math.Abs(adv.ConditionalDamageMultiplier - 1.0) > 0.0001)
                AddSegment(segments, $"Conditional damage: {FormatValue(adv.ConditionalDamageMultiplier, "x")}");
            if (adv.HealAmount > 0)
                AddSegment(segments, $"Heal: {adv.HealAmount}");
            if (adv.HealthThreshold > 0)
                AddSegment(segments, $"Health threshold: {FormatValue(adv.HealthThreshold * 100, "%")}");
            if (adv.ComboAmplifierMultiplier != 1.0)
                AddSegment(segments, $"Combo amp multiplier: {FormatValue(adv.ComboAmplifierMultiplier, "x")}");
            if (adv.ExtraAttacks != 0)
                AddSegment(segments, $"Extra attacks: {FormatSignedValue(adv.ExtraAttacks)}");
            if (adv.ExtraDamage != 0)
                AddSegment(segments, $"Extra damage: {FormatSignedValue(adv.ExtraDamage)}");
            if (adv.DamageReduction != 0)
                AddSegment(segments, $"Damage reduction: {FormatValue(adv.DamageReduction * 100, "%")}");
            if (adv.SelfAttackChance > 0)
                AddSegment(segments, $"Self-attack chance: {FormatValue(adv.SelfAttackChance * 100, "%")}");
            if (adv.ResetEnemyCombo)
                AddSegment(segments, "Resets enemy combo.");
            if (adv.StunEnemy)
                AddSegment(segments, adv.StunDuration > 0 ? $"Stuns enemy for {adv.StunDuration} turn(s)" : "Stuns enemy.");
            if (adv.ReduceLengthNextActions && adv.LengthReduction > 0)
                AddSegment(segments, $"Reduces next action length by {FormatValue(adv.LengthReduction * 100, "%")} for {adv.LengthReductionDuration} turn(s)");

            AppendThresholdEntryLines(segments, adv);
            AppendAccumulationLines(segments, adv);
        }

        private static void AppendThresholdEntryLines(List<string> segments, AdvancedMechanicsProperties adv)
        {
            if (adv.Thresholds == null || adv.Thresholds.Count == 0)
                return;

            var parts = adv.Thresholds
                .Where(t => t != null)
                .Select(t =>
                {
                    string who = string.IsNullOrWhiteSpace(t.Qualifier) ? "" : $"{t.Qualifier} ";
                    string op = string.IsNullOrWhiteSpace(t.Operator) ? "<=" : t.Operator;
                    string value = string.Equals(t.ValueKind, "%", StringComparison.OrdinalIgnoreCase) || t.Value <= 1.0
                        ? FormatValue(t.Value * 100, "%")
                        : FormatValue(t.Value);
                    return $"{who}{t.Type} {op} {value}";
                })
                .ToList();
            if (parts.Count > 0)
                AddSegment(segments, $"Threshold rules: {string.Join("; ", parts)}");
        }

        private static void AppendAccumulationLines(List<string> segments, AdvancedMechanicsProperties adv)
        {
            if (adv.Accumulations == null || adv.Accumulations.Count == 0)
                return;

            var parts = adv.Accumulations
                .Where(a => a != null)
                .Select(a =>
                {
                    string value = string.Equals(a.ValueKind, "%", StringComparison.OrdinalIgnoreCase)
                        ? FormatSignedValue(a.Value, "%")
                        : FormatSignedValue(a.Value);
                    return $"{a.Type} -> {a.ModifiesParam} {value}";
                })
                .ToList();
            if (parts.Count > 0)
                AddSegment(segments, $"Accumulation: {string.Join("; ", parts)}");
        }

        private static void AppendComboRoutingLines(List<string> segments, Action action)
        {
            var route = action.ComboRouting;
            if (route == null)
                return;

            var parts = new List<string>();
            if (route.JumpToSlot > 0) parts.Add($"jump to slot {route.JumpToSlot}");
            if (route.JumpRelativeSlots > 0) parts.Add($"shift +{route.JumpRelativeSlots} slot(s)");
            if (route.SkipNext) parts.Add("skip next slot");
            if (route.RepeatPrevious) parts.Add("repeat previous slot");
            if (route.LoopToStart) parts.Add("loop to start");
            if (route.StopEarly) parts.Add("stop chain early");
            if (route.DisableSlot) parts.Add("disable slot");
            if (route.RandomAction) parts.Add("random next slot");
            if (route.TriggerOnlyInSlot > 0) parts.Add($"only in slot {route.TriggerOnlyInSlot}");
            if (!string.IsNullOrWhiteSpace(route.ChainPosition)) parts.Add($"position {route.ChainPosition}");
            if (!string.IsNullOrWhiteSpace(route.ChainLength)) parts.Add($"chain length {route.ChainLength}");
            if (!string.IsNullOrWhiteSpace(route.Reset)) parts.Add($"reset {route.Reset}");
            if (parts.Count > 0)
                AddSegment(segments, $"Combo route: {string.Join("; ", parts)}");

            if (ChainPositionBonusApplier.IsModifyChainPositionEnabled(route))
            {
                if (route.ChainPositionBonuses != null && route.ChainPositionBonuses.Count > 0)
                {
                    var bonusParts = route.ChainPositionBonuses
                        .Where(b => b != null)
                        .Select(b =>
                        {
                            string param = ChainPositionBonusApplier.GetDisplayNameForModifiesParam(b.ModifiesParam);
                            string value = string.Equals(b.ValueKind, "%", StringComparison.OrdinalIgnoreCase)
                                ? FormatSignedValue(b.Value, "%")
                                : FormatSignedValue(b.Value);
                            string basis = string.IsNullOrWhiteSpace(b.PositionBasis) ? "ComboSlotIndex1" : b.PositionBasis;
                            return $"{param} {value} per {basis}";
                        })
                        .ToList();
                    if (bonusParts.Count > 0)
                        AddSegment(segments, $"Chain position bonuses: {string.Join("; ", bonusParts)}");
                }
                else
                    AddSegment(segments, "Chain position scaling enabled.");
            }
        }

        /// <summary>
        /// Combo routing lines for action hover tooltips (opener/finisher tags).
        /// </summary>
        private static void AppendComboRoleAndWeaponRequirementNotation(List<string> segments, Character? character, Action? action)
        {
            foreach (var line in BuildActionStripComboRoleLines(character, action))
                segments.Add(line);
        }

        /// <summary>Optional declarative mechanics line from loaded action data (readability only).</summary>
        private static void AppendDeclaredMechanicsLine(List<string> segments, Action action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Name))
                return;

            var data = ActionLoader.GetActionData(action.Name);
            if (data?.Mechanics == null || data.Mechanics.Count == 0)
                return;

            AddSegment(segments, $"Mechanics: {string.Join(", ", data.Mechanics)}");
        }

        /// <summary>
        /// Primary tooltip segments: combo roles, swing % damage/speed, amp calc.
        /// </summary>
        private static List<string> BuildPrimaryStatSegments(Character? character, Action action, int panelIndex, ActionStripDamageLineMode swingLineMode)
            => BuildPrimaryStatEntries(character, action, panelIndex, swingLineMode).Select(e => e.Text).ToList();

        /// <summary>
        /// Stat lines with a <c>Dim</c> flag: results (roles, %, hit/time, bonuses) read first; derivations
        /// (AMP formula, card math, what combat adds) are dimmed in the colored tooltip.
        /// </summary>
        private static List<(string Text, bool Dim)> BuildPrimaryStatEntries(Character? character, Action action, int panelIndex, ActionStripDamageLineMode swingLineMode)
        {
            var segments = new List<string>();
            AppendComboRoleAndWeaponRequirementNotation(segments, character, action);
            segments.Add(BuildTooltipSwingModsLine(character, action, panelIndex, swingLineMode));
            AddSegment(segments, HeroDefenseHudFormatter.FormatActionBlockTooltip(action));
            var entries = segments.Select(s => (s, false)).ToList();
            if (character == null)
                return entries;

            var math = BuildCardMathLines(character, action, panelIndex, swingLineMode);
            if (!string.IsNullOrEmpty(math.Summary))
                entries.Add((math.Summary, false));
            foreach (var bonus in ActionCardExternalBonusCollector.BuildLines(character, action, panelIndex))
            {
                if (!string.IsNullOrWhiteSpace(bonus.Text))
                    entries.Add((bonus.Text, false));
            }
            foreach (string line in math.Derivation)
                entries.Add((line, true));
            string ampCalc = FormatSwingAmpCalculationLine(character, action, panelIndex);
            if (!string.IsNullOrEmpty(ampCalc))
                entries.Add((ampCalc, true));
            return entries;
        }

        /// <summary>
        /// How the strip card's flat damage and seconds are derived (<see cref="ConvertDamagePercentToFlat"/>,
        /// <see cref="GetStripSwingDisplayValues"/>) and what combat stacks on top.
        /// <c>Summary</c> is the card's numbers; <c>Derivation</c> is the short math behind them.
        /// </summary>
        private static (string Summary, List<string> Derivation) BuildCardMathLines(Character character, Action action, int panelIndex, ActionStripDamageLineMode mode)
        {
            var derivation = new List<string>();
            int baseAttack = Math.Max(1, character.Combat.GetTotalDamage());
            double damagePct;
            double speedPct = 100;
            int damage;
            double seconds = -1;
            var panels = panelIndex >= 0 ? BuildPanelData(character) : null;
            if (panels != null && panelIndex < panels.Count)
            {
                var info = panels[panelIndex];
                GetStripSwingDisplayPercents(in info, character, action, mode, out damagePct, out speedPct, panelIndex);
                GetStripSwingDisplayValues(in info, character, action, mode, out damage, out seconds, panelIndex);
            }
            else
            {
                damagePct = action.DamageMultiplier * 100.0;
                if (mode == ActionStripDamageLineMode.EffectiveWithComboAmp)
                    damagePct *= GetStripSwingDisplayAmp(character, action, panelIndex);
                damage = ConvertDamagePercentToFlat(character, action, damagePct);
            }

            var summary = new List<string>();
            if (action.DamageMultiplier > 0 && character is Enemy enemyAttacker)
            {
                // Enemy cards use the enemy damage legs (ConvertDamagePercentToFlat → enemy path).
                summary.Add($"Hit ≈ {damage} before your Armor");
                double enemyBase = Math.Max(1.0, Combat.FixedMath.FromBp(Combat.Calculators.DamageCalculator.GetEnemyBaseDamageBp(enemyAttacker)));
                double strMult = enemyAttacker.GetStrengthDamageMultiplier();
                double dungeon = Combat.FixedMath.FromBp(Combat.Calculators.DamageCalculator.GetEnemyDungeonBp(enemyAttacker));
                double scaling = Combat.Calculators.DamageCalculator.GetEnemyDamageScaling(enemyAttacker);
                double other = strMult * dungeon > 0 ? scaling / (strMult * dungeon) : 1.0;
                string otherPart = Math.Abs(other - 1.0) > 0.005 ? $" × bonus {other:0.##}" : "";
                derivation.Add($"Hit = {enemyBase:0.#} base × {damagePct:0.#}% × STR {strMult:0.##}{otherPart} × dungeon {dungeon:0.##}");
            }
            else if (action.DamageMultiplier > 0)
            {
                summary.Add($"Hit ≈ {damage}");
                derivation.Add($"Hit = {baseAttack} attack × {damagePct:0.#}%");
            }
            if (seconds > 0)
            {
                summary.Add($"Time ≈ {seconds:0.0}s");
                string speedNote = Math.Abs(speedPct - 100) > 0.5 ? $" at {speedPct:0}% speed" : "";
                if (Combat.Calculators.FlatSpeed.Enabled)
                {
                    var b = Combat.Calculators.SpeedCalculator.GetBreakdown(character);
                    derivation.Add($"SPEED = {Math.Floor(b.FlatTotal):0} {Combat.Calculators.FlatSpeed.Signed(speedPct - 100)} action = {Combat.Calculators.FlatSpeed.Clamp(b.FlatTotal + speedPct - 100)}; " +
                        $"time = {GameConfiguration.Instance.Combat.FlatSpeed.SecondsNumerator} ÷ SPEED" +
                        (Math.Abs(b.FlatTimeFactor - 1.0) > 0.005 ? $" × {b.FlatTimeFactor:0.##} ({(character is Enemy ? "enemy type" : Combat.Calculators.FlatSpeed.AgilityCurve ? "AGI, slow" : "slow")})" : ""));
                }
                else
                derivation.Add($"Time = {character.GetTotalAttackSpeed():0.00}s attack × length {action.Length:0.##}{speedNote}");
            }
            if (action.DamageMultiplier > 0)
            {
                double critMult = GameConfiguration.Instance.CombatBalance.CriticalHitDamageMultiplier;
                derivation.Add($"In combat: roll band (crit ×{(critMult > 0 ? critMult : 2.0):0.##}), then enemy armor.");
            }
            return (string.Join(" | ", summary), derivation);
        }

        /// <summary>
        /// Trigger section lines: WHEN conditions and catalog trigger bundles.
        /// </summary>
        private static List<string> BuildPrimaryTriggerSegments(Action action, Character? hero = null)
        {
            var segments = new List<string>();
            var conditions = action.Triggers?.TriggerConditions;
            if (conditions != null && conditions.Count > 0)
            {
                var cleaned = conditions.Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
                if (cleaned.Count > 0)
                    segments.Add(string.Join(", ", cleaned));
            }

            foreach (var summary in ItemTriggerBundleDisplay.FormatSummaries(action.Triggers?.Bundles))
                AddSegment(segments, summary);

            foreach (string line in CardRuleLines(action, hero))
                AddSegment(segments, line);

            return segments;
        }

        /// <summary>
        /// The card's written rules (2026-11-24) as trigger lines, "On crit: heal 10 HP". The card's verb rule is left out:
        /// the verb line already shows it.
        /// </summary>
        internal static IEnumerable<string> CardRuleLines(Action action, Character? hero = null)
        {
            var rules = RPGGame.Combat.Rules.ActionRules.Written(action);
            if (rules.Count == 0)
                yield break;
            string? verbText = string.IsNullOrWhiteSpace(action.Verb) ? VerbPresets.VerbTextFromRules(action.Rules, action.Name) : null;
            bool applyVerbSkipped = false;
            foreach (var rule in rules)
            {
                if (rule.Verb is "CASH" or "DETONATE" or "RELEASE")
                    continue;
                if (!applyVerbSkipped && verbText != null && verbText.StartsWith("APPLY ", StringComparison.OrdinalIgnoreCase)
                    && rule.Verb is "APPLY" or "ADD" && verbText.Split(' ')[1].Equals(rule.Store, StringComparison.OrdinalIgnoreCase))
                {
                    applyVerbSkipped = true;
                    continue;
                }
                // In game a ranked action shows only the hero's current rank's line (the skill tree shows them all).
                var shown = UI.ActionRankText.ForCurrentRank(hero, rule);
                if (shown == null)
                    continue;
                yield return RuleDescriber.Describe(shown); // "On crit: heal 10 HP"
            }
        }

        /// <summary>
        /// Extended (Alt) mechanical segments: metadata, accuracy, cadence, rolls, statuses, routing, advanced.
        /// </summary>
        private static List<string> BuildExtendedDetailSegments(Action action)
        {
            var segments = new List<string>();
            AppendDeclaredMechanicsLine(segments, action);
            AppendAccuracyLines(segments, action);
            segments.AddRange(BuildSpreadsheetFriendlyModLines(action));

            if (action.ActionAttackBonuses?.BonusGroups != null)
            {
                foreach (var group in action.ActionAttackBonuses.BonusGroups)
                {
                    if (group?.Bonuses == null || group.Bonuses.Count == 0)
                        continue;
                    int displayCount = ActionCadenceDurationResolver.GetDisplayCount(action, group);
                    foreach (string line in UI.CadenceCardLineFormatter.FormatGroupLines(group, displayCount))
                        AddSegment(segments, line);
                }
            }

            AppendRollMechanicLines(segments, action);
            AppendThresholdLines(segments, action);
            AppendStatusLine(segments, action);
            AppendComboRoutingLines(segments, action);
            AppendAdvancedMechanicLines(segments, action);

            return segments;
        }

        /// <summary>
        /// Ordered mechanical segments after the title line (legacy full dump used by strip summaries).
        /// </summary>
        private static List<string> BuildMechanicalDetailSegments(Character? character, Action action, int panelIndex, ActionStripDamageLineMode swingLineMode)
        {
            var segments = BuildPrimaryStatSegments(character, action, panelIndex, swingLineMode);
            AppendTriggerLine(segments, action);
            foreach (var summary in ItemTriggerBundleDisplay.FormatSummaries(action.Triggers?.Bundles))
                AddSegment(segments, summary);
            segments.AddRange(BuildExtendedDetailSegments(action));
            return segments;
        }

        private static string ResolveActionRarityLabel(Action action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Name))
                return "";
            var data = ActionLoader.GetActionData(action.Name);
            string rarity = (data?.Rarity ?? "").Trim();
            return rarity;
        }

        /// <summary>
        /// Builds wrapped lines for the action strip hover tooltip.
        /// Default: Name, Rarity, Stats, Triggers. Hold Alt for remaining mechanical detail.
        /// </summary>
        /// <param name="character">Player whose combo is shown.</param>
        /// <param name="panelIndex">0-based combo slot.</param>
        /// <param name="maxWidth">Maximum characters per line (inner width).</param>
        /// <param name="maxLines">Cap on total lines (excluding hard truncation).</param>
        /// <param name="includeExtendedDetails">When true (Alt held), append metadata / cadence / roll / status detail.</param>
        public static List<string> BuildActionTooltipLines(Character? character, int panelIndex, int maxWidth, int maxLines = 28, ActionStripDamageLineMode swingLineMode = ActionStripDamageLineMode.EffectiveWithComboAmp, bool includeExtendedDetails = false)
        {
            var result = new List<string>();
            if (character == null || panelIndex < 0 || maxWidth < 4)
                return result;

            var actions = character.GetComboActions();
            if (actions == null || panelIndex >= actions.Count)
                return result;

            return BuildActionTooltipLinesCore(character, actions[panelIndex], panelIndex, maxWidth, maxLines, swingLineMode, includeExtendedDetails);
        }

        /// <summary>
        /// Tooltip lines for an action that may or may not be in the current combo (e.g. pool row on the inventory right panel).
        /// When the action is already in the sequence, delegates to <see cref="BuildActionTooltipLines"/>.
        /// </summary>
        public static List<string> BuildActionTooltipLinesForAction(Character? character, Action? action, int maxWidth, int maxLines = 28, ActionStripDamageLineMode swingLineMode = ActionStripDamageLineMode.EffectiveWithComboAmp, bool includeExtendedDetails = false)
        {
            var result = new List<string>();
            if (character == null || action == null || maxWidth < 4)
                return result;

            var combo = character.GetComboActions();
            for (int i = 0; i < combo.Count; i++)
            {
                if (ReferenceEquals(combo[i], action))
                    return BuildActionTooltipLines(character, i, maxWidth, maxLines, swingLineMode, includeExtendedDetails);
            }

            return BuildActionTooltipLinesCore(character, action, -1, maxWidth, maxLines, swingLineMode, includeExtendedDetails);
        }

        private static List<string> BuildActionTooltipLinesCore(
            Character? character,
            Action action,
            int panelIndex,
            int maxWidth,
            int maxLines,
            ActionStripDamageLineMode swingLineMode,
            bool includeExtendedDetails)
        {
            var result = new List<string>();
            void AddWrapped(string? paragraph)
            {
                AddWrappedTooltipParagraph(result, paragraph, maxWidth, maxLines);
            }

            result.Add(FormatTooltipActionName(action.Name));
            if (result.Count >= maxLines) return result;

            string rarity = ResolveActionRarityLabel(action);
            if (!string.IsNullOrEmpty(rarity))
                AddWrapped(rarity);
            if (result.Count >= maxLines) return result;

            string tagText = ActionNameColors.DisplayTagsText(action);
            if (tagText.Length > 0)
                AddWrapped("Tags: " + tagText);
            if (result.Count >= maxLines) return result;

            var does = HoverEffectCopy.BuildActionDoesLines(character, action);
            if (does.Count > 0)
            {
                AddWrapped("Does");
                foreach (string segment in does)
                {
                    if (result.Count >= maxLines) return result;
                    AddWrapped(segment);
                }
            }
            if (result.Count >= maxLines) return result;

            var stats = BuildPrimaryStatSegments(character, action, panelIndex, swingLineMode);
            if (stats.Count > 0)
            {
                AddWrapped("Stats");
                foreach (string segment in stats)
                {
                    if (result.Count >= maxLines) return result;
                    AddWrapped(segment);
                }
            }

            var triggers = BuildPrimaryTriggerSegments(action, character);
            if (triggers.Count > 0 && result.Count < maxLines)
            {
                AddWrapped("Triggers");
                foreach (string segment in triggers)
                {
                    if (result.Count >= maxLines) return result;
                    AddWrapped(segment);
                }
            }

            if (!includeExtendedDetails)
            {
                var extended = BuildExtendedDetailSegments(action);
                if (extended.Count > 0 && result.Count < maxLines)
                    AddWrapped("Hold Alt for more");
                return result;
            }

            foreach (string segment in BuildExtendedDetailSegments(action))
            {
                if (result.Count >= maxLines)
                    return result;
                AddWrapped(segment);
            }

            return result;
        }

        /// <summary>
        /// Word-wraps a single paragraph to fixed-width lines.
        /// </summary>
        internal static List<string> WrapTextToLines(string text, int maxWidth)
        {
            var lines = new List<string>();
            if (string.IsNullOrEmpty(text) || maxWidth < 1)
                return lines;

            var words = text.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            var current = new System.Text.StringBuilder();
            foreach (var word in words)
            {
                if (word.Length > maxWidth)
                {
                    if (current.Length > 0)
                    {
                        lines.Add(current.ToString());
                        current.Clear();
                    }
                    for (int o = 0; o < word.Length; o += maxWidth)
                        lines.Add(word.Substring(o, Math.Min(maxWidth, word.Length - o)));
                    continue;
                }

                int extra = current.Length == 0 ? word.Length : word.Length + 1;
                if (current.Length + extra > maxWidth)
                {
                    lines.Add(current.ToString());
                    current.Clear();
                }
                if (current.Length > 0)
                    current.Append(' ');
                current.Append(word);
            }
            if (current.Length > 0)
                lines.Add(current.ToString());
            return lines;
        }

        /// <summary>
        /// Adds one wrapped tooltip paragraph, inserting a blank line between existing paragraphs when there is room.
        /// </summary>
        internal static void AddWrappedTooltipParagraph(List<string> result, string? paragraph, int maxWidth, int maxLines)
        {
            if (result == null || result.Count >= maxLines || string.IsNullOrWhiteSpace(paragraph))
                return;

            var wrappedLines = WrapTextToLines(paragraph.Trim(), maxWidth);
            if (wrappedLines.Count == 0)
                return;

            if (result.Count > 0 && result[result.Count - 1].Length > 0 && result.Count + 1 < maxLines)
                result.Add("");

            foreach (var line in wrappedLines)
            {
                if (result.Count >= maxLines)
                    break;
                result.Add(line);
            }
        }
    }
}
