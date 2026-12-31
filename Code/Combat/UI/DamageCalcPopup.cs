using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using RPGGame.Actions.RollModification;
using RPGGame.UI;

namespace RPGGame.Combat.UI
{
    /// <summary>
    /// The damage popup over an on-screen fight: each swing's math (roll, base damage, every multiplier, armor) plays
    /// in as timed rows, then the damage counts up as the result. <see cref="Stage"/> records a swing when it resolves;
    /// the combat loop then awaits <see cref="PlayPendingAsync"/>, so the fight holds while the popup plays. It runs on
    /// a clock, not input: a click (<see cref="Skip"/>) only makes it go faster. Muted and headless fights never stage.
    /// </summary>
    public static class DamageCalcPopup
    {
        /// <summary>Switch: false keeps fights popup-free (the log still shows the roll line).</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Pacing inputs at 1x combat speed, scaled by the speed setting like the turn callout.</summary>
        public const int OpenBaseMs = 280;
        /// <summary>The first row's length; each later row adds <see cref="RowStepMs"/>, so the more modified the
        /// damage gets, the slower each further modification reveals.</summary>
        public const int RowBaseMs = 400;
        public const int RowStepMs = 50;
        public const int ResultBaseMs = 1040;
        public const int HoldBaseMs = 1300;
        public const int CloseBaseMs = 280;

        public enum RowTone { Neutral, Up, Down, Roll }

        /// <param name="Running">The damage after this row applies (shown as the popup's big number); null when the
        /// row does not change it (the roll, a miss's to-hit line).</param>
        public readonly record struct Row(string Label, string Value, RowTone Tone, double? Running = null);

        /// <param name="Damage">Damage dealt (0 on a miss).</param>
        /// <param name="ResultWord">CRITICAL / COMBO / HIT / MISS…, shown under the number.</param>
        public sealed record Breakdown(string Attacker, string ActionName, bool AttackerIsHero, List<Row> Rows, int Damage,
            bool Hit, bool Critical, string ResultWord);

        /// <summary>One breakdown on screen and its clock. Steps: open, each row, the result count-up, hold, close.</summary>
        public sealed class Showing
        {
            public Showing(Breakdown breakdown, TimedReveal clock)
            {
                Breakdown = breakdown;
                Clock = clock;
            }

            public Breakdown Breakdown { get; }
            public TimedReveal Clock { get; }

            public int OpenStep => 0;
            public int FirstRowStep => 1;
            public int ResultStep => 1 + Breakdown.Rows.Count;
            public int HoldStep => ResultStep + 1;
            public int CloseStep => ResultStep + 2;
        }

        private static readonly object Gate = new();
        private static readonly Queue<Breakdown> Pending = new();
        private static Showing? _current;
        private static System.Action? _requestInvalidate;

        public static Showing? Current { get { lock (Gate) return _current; } }

        /// <summary>Called (off the UI thread) when a popup starts or ends; the canvas posts its repaint.</summary>
        public static void SetRequestInvalidate(System.Action? invalidate) => _requestInvalidate = invalidate;

        public static void Reset()
        {
            lock (Gate)
            {
                Pending.Clear();
                _current = null;
            }
        }

        /// <summary>A click on the popup: the current step ends now.</summary>
        public static void Skip()
        {
            Showing? showing;
            lock (Gate)
                showing = _current;
            showing?.Clock.Skip();
            _requestInvalidate?.Invoke();
        }

        private static bool OnScreenFight =>
            Enabled && CombatTurnQueue.IsBound && !CombatManager.DisableCombatUIOutput && !CombatUiMuteScope.IsMuted
            && UIManager.GetCustomUIManager() != null;

        /// <summary>Records <paramref name="result"/>'s math for the popup (attacks and spells only; a no-op off screen).</summary>
        internal static void Stage(ActionExecutionResult result, Actor source, Actor target)
        {
            if (!OnScreenFight || result?.SelectedAction == null)
                return;
            if (result.SelectedAction.Type != ActionType.Attack && result.SelectedAction.Type != ActionType.Spell)
                return;
            var breakdown = Build(result, source, target);
            if (breakdown == null)
                return;
            lock (Gate)
                Pending.Enqueue(breakdown);
        }

        /// <summary>The popup's rows for one swing; null when there is nothing to show.</summary>
        internal static Breakdown? Build(ActionExecutionResult result, Actor source, Actor target)
        {
            // A miss has no damage math to show; the log line carries it.
            if (result?.SelectedAction == null || !result.Hit)
                return null;
            var rows = new List<Row>();

            int face = result.ModifiedBaseRoll;
            int total = result.AttackRoll != 0 ? result.AttackRoll : face + result.RollBonus;
            var dice = result.MultiDiceRollDetail;
            string die = dice.HasLuckDetail && dice.Mode != MultiDiceLuckMode.Cancelled
                ? $"2d20 {dice.HighDie},{dice.LowDie} kept {face}"
                : $"d20 {face}";
            string roll = result.RollBonus != 0 ? $"{die} {result.RollBonus:+0;-0} = {total}" : die;
            rows.Add(new Row("Roll", roll, RowTone.Roll));

            bool attackerIsHero = source is Character && source is not Enemy;
            string actionName = string.IsNullOrWhiteSpace(result.SelectedAction.Name) ? "Attack" : result.SelectedAction.Name;

            var trace = result.DamageTrace;
            int damage = Math.Max(0, result.Damage);
            if (trace != null && trace.BaseDamage > 0)
            {
                // An enemy's BASE is fractional (level curve × hit shape): show it unrounded so later rows add up.
                double exactBase = trace.ExactBaseDamage > 0 ? trace.ExactBaseDamage : trace.BaseDamage;
                double running = exactBase;
                string baseText = Math.Abs(exactBase - Math.Round(exactBase)) > 0.005 ? $"{exactBase:0.##}" : $"{exactBase:0}";
                rows.Add(new Row("Base damage", baseText, RowTone.Neutral, running));
                // Card %: always shown, even at 100%, so the card's own damage is never hidden.
                double card = trace.CardMultiplier > 0 ? trace.CardMultiplier : 1.0;
                running *= card;
                rows.Add(new Row("Card", $"{card * 100:0.#}%",
                    card > 1.001 ? RowTone.Up : card < 0.999 ? RowTone.Down : RowTone.Neutral, running));
                // The INCREASED bucket: its parts add (1 + sum), so each row is a +% and the running value climbs by it.
                double cardStep = running;
                double increasedSum = 0;
                AddIncreased(rows, "Card bonus", trace.CardBonusPercent, cardStep, ref increasedSum, ref running);
                AddIncreased(rows, "Banked bonus", trace.BankedBonusPercent, cardStep, ref increasedSum, ref running);
                // The passive "+X% damage" sources, one row each (lines from the same item or skill merge).
                double partsSum = 0;
                var merged = new List<(string Label, double Percent)>();
                foreach (var (label, pct) in trace.IncreasedParts)
                {
                    partsSum += pct;
                    int at = merged.FindIndex(m => m.Label == label);
                    if (at >= 0)
                        merged[at] = (label, merged[at].Percent + pct);
                    else
                        merged.Add((label, pct));
                }
                foreach (var (label, pct) in merged)
                    AddIncreased(rows, label, pct, cardStep, ref increasedSum, ref running);
                // Anything the parts don't account for stays under the old catch-all label.
                AddIncreased(rows, "Damage bonus", trace.OtherIncreasedPercent - partsSum, cardStep, ref increasedSum, ref running);
                AddMultiplier(rows, "AMP", trace.Amp, ref running);
                AddMultiplier(rows, "Strength", trace.StrengthMultiplier, ref running);
                if (!string.IsNullOrEmpty(trace.RollBand))
                    AddMultiplier(rows, Capitalize(trace.RollBand), trace.RollBandMultiplier, ref running);
                if (!string.IsNullOrEmpty(trace.LastBucketLabel))
                    AddMultiplier(rows, trace.LastBucketLabel, trace.LastBucketMultiplier, ref running);
                double known = exactBase * trace.ActionMultiplier * trace.Amp * trace.StrengthMultiplier
                    * trace.RollBandMultiplier * trace.LastBucketMultiplier;
                double other = known > 0 && trace.PreRoundTotal > 0 ? trace.PreRoundTotal / known : 1.0;
                if (Math.Abs(other - 1.0) > 0.005)
                    AddMultiplier(rows, "Other bonuses", other, ref running);
                if (trace.ConvertFlat != 0)
                {
                    running += trace.ConvertFlat;
                    rows.Add(new Row("Convert", $"{trace.ConvertFlat:+0;-0}", trace.ConvertFlat > 0 ? RowTone.Up : RowTone.Down, running));
                }
                if (trace.BeforeArmor != trace.Raw)
                {
                    int delta = trace.BeforeArmor - trace.Raw;
                    running = trace.BeforeArmor;
                    rows.Add(new Row("Status & tags", $"{delta:+0;-0}", delta > 0 ? RowTone.Up : RowTone.Down, running));
                }
                if (trace.Blocked > 0)
                {
                    running = trace.BeforeArmor - trace.Blocked;
                    rows.Add(new Row("Blocked", $"-{trace.Blocked}", RowTone.Down, running));
                }
                if (trace.Block != 0)
                {
                    running = Math.Max(0, trace.BeforeArmor - trace.Blocked - trace.Block);
                    rows.Add(new Row("Armor", $"{-trace.Block:+0;-0}", trace.Block > 0 ? RowTone.Down : RowTone.Up, running));
                }
            }
            int hits = Math.Max(1, result.ResolvedMultiHitCount);
            if (hits > 1)
                rows.Add(new Row("Hits", $"x{hits}", RowTone.Up, damage));

            string word2 = result.IsCritical && result.IsCombo ? "CRITICAL ACTION"
                : result.IsCritical ? "CRITICAL"
                : result.IsCombo ? "ACTION HIT"
                : "DAMAGE";
            return new Breakdown(source.Name ?? "", actionName, attackerIsHero, rows, damage, true,
                result.IsCritical, word2);
        }

        /// <summary>One additive part of the INCREASED bucket: shown as +X%, running = before-bucket × (1 + parts so far).</summary>
        private static void AddIncreased(List<Row> rows, string label, double percent, double beforeBucket,
            ref double sum, ref double running)
        {
            if (Math.Abs(percent) <= 0.05)
                return;
            sum += percent;
            running = beforeBucket * Math.Max(0, 1.0 + sum / 100.0);
            rows.Add(new Row(label, $"{percent:+0.#;-0.#}%", percent > 0 ? RowTone.Up : RowTone.Down, running));
        }

        private static void AddMultiplier(List<Row> rows, string label, double mult, ref double running)
        {
            if (Math.Abs(mult - 1.0) <= 0.001)
                return;
            running *= mult;
            rows.Add(new Row(label, $"x{mult:0.##}", mult > 1 ? RowTone.Up : RowTone.Down, running));
        }

        /// <summary>The big number while row <paramref name="index"/> is revealing at progress <paramref name="p"/>
        /// (0..1): eases from the value before that row to the value after it. Null before any row sets a value.</summary>
        public static double? RunningAt(Breakdown breakdown, int index, double p)
        {
            double? before = null, after = null;
            for (int i = 0; i <= index && i < breakdown.Rows.Count; i++)
            {
                if (breakdown.Rows[i].Running is not { } v)
                    continue;
                if (i < index)
                    before = v;
                else
                    after = v;
            }
            if (after is not { } target)
                return before;
            if (before is not { } from)
                return target;
            double eased = 1 - Math.Pow(1 - Math.Clamp(p, 0, 1), 3);
            return from + (target - from) * eased;
        }

        private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

        /// <summary>The step lengths for one breakdown; later swings in a busy turn play faster.</summary>
        public static int[] StepLengths(Breakdown breakdown, double speed = 1.0)
        {
            int Scale(int ms) => Math.Max(1, (int)Math.Round(DeveloperModeState.ScaleDelayMs(ms) / Math.Max(1.0, speed)));
            var steps = new List<int> { Scale(OpenBaseMs) };
            for (int i = 0; i < breakdown.Rows.Count; i++)
                steps.Add(Scale(RowBaseMs + RowStepMs * i));
            steps.Add(Scale(breakdown.Hit ? ResultBaseMs : ResultBaseMs / 2));
            steps.Add(Scale(HoldBaseMs));
            steps.Add(Scale(CloseBaseMs));
            return steps.ToArray();
        }

        /// <summary>Plays every staged breakdown in turn and returns once the last has closed.</summary>
        public static async Task PlayPendingAsync()
        {
            while (true)
            {
                Breakdown? next;
                int left;
                lock (Gate)
                {
                    if (Pending.Count == 0)
                        return;
                    next = Pending.Dequeue();
                    left = Pending.Count;
                }
                if (!OnScreenFight || DeveloperModeState.ScaleDelayMs(RowBaseMs) <= 0)
                {
                    lock (Gate)
                        Pending.Clear();
                    return;
                }
                var showing = new Showing(next, new TimedReveal(StepLengths(next, speed: 1.0 + Math.Min(2, left))));
                lock (Gate)
                    _current = showing;
                _requestInvalidate?.Invoke();
                try
                {
                    while (!showing.Clock.IsDone && !DungeonRunScope.IsAbandoned)
                        await Task.Delay(16);
                    await DeveloperModeState.WaitWhilePausedAsync();
                }
                finally
                {
                    lock (Gate)
                    {
                        if (ReferenceEquals(_current, showing))
                            _current = null;
                    }
                    _requestInvalidate?.Invoke();
                }
            }
        }
    }
}
