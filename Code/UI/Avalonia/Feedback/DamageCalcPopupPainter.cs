using System;
using Avalonia.Media;
using Avalonia.Threading;
using RPGGame.Combat.UI;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Feedback
{
    /// <summary>
    /// Paints <see cref="DamageCalcPopup.Current"/> over the combat board: a framed box whose rows (roll, base damage,
    /// each multiplier, armor) type in one by one, then the damage counting up in block digits. A click on the box
    /// skips to the next step.
    /// </summary>
    public static class DamageCalcPopupPainter
    {
        private const int MaxBoxWidth = 44;

        /// <summary>On the board the box spans the middle section up to this many cells.</summary>
        private const int MaxBoardBoxWidth = 90;

        private static readonly Color BoxFill = Color.FromRgb(10, 10, 14);
        private static readonly Color HeroColor = Color.FromRgb(255, 200, 40);
        private static readonly Color EnemyColor = Color.FromRgb(255, 70, 70);
        private static readonly Color LabelColor = Color.FromRgb(150, 150, 160);
        private static readonly Color NeutralColor = Color.FromRgb(235, 235, 235);
        private static readonly Color UpColor = Color.FromRgb(110, 230, 120);
        private static readonly Color DownColor = Color.FromRgb(240, 110, 100);
        private static readonly Color RollColor = Color.FromRgb(120, 200, 255);
        private static readonly Color CritColor = Color.FromRgb(255, 150, 40);
        private static readonly Color MissColor = Color.FromRgb(150, 150, 150);

        private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(16);
        private static DispatcherTimer? _timer;
        private static System.Action? _refresh;
        private static (int X, int Y, int W, int H)? _boxRect;

        public static void SetRefresh(System.Action? refresh)
        {
            _refresh = refresh;
            DamageCalcPopup.SetRequestInvalidate(refresh == null ? null : () => Dispatcher.UIThread.Post(() => _refresh?.Invoke(), DispatcherPriority.Render));
        }

        /// <summary>A click on the popup makes it go faster. Returns true when the click was the popup's.</summary>
        public static bool TryHandleClick(int gridX, int gridY)
        {
            if (DamageCalcPopup.Current == null || _boxRect is not { } r)
                return false;
            if (gridX < r.X || gridX >= r.X + r.W || gridY < r.Y || gridY >= r.Y + r.H)
                return false;
            DamageCalcPopup.Skip();
            return true;
        }

        private static void EnsureTimer()
        {
            if (_refresh == null)
                return;
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = FrameInterval };
                _timer.Tick += (_, _) =>
                {
                    _refresh?.Invoke();
                    if (DamageCalcPopup.Current == null)
                        _timer!.Stop();
                };
            }
            if (!_timer.IsEnabled)
                _timer.Start();
        }

        public static void Paint(DrawingContext context, double contentHeight, double charWidth, double charHeight, double fontSize)
        {
            _boxRect = null;
            if (DamageCalcPopup.Current is not { } showing || charWidth <= 0 || charHeight <= 0)
                return;
            EnsureTimer();
            var b = showing.Breakdown;
            var clock = showing.Clock;
            int step = clock.Step;
            if (step >= clock.StepCount)
                return;

            // Area: the board's middle (between the health bars) when the board is up, else the center column.
            int areaX = LayoutConstants.CENTER_PANEL_X, areaW = LayoutConstants.CENTER_PANEL_WIDTH;
            int areaY = 0;
            int areaH = LayoutConstants.ACTION_INFO_Y > 0 ? LayoutConstants.ACTION_INFO_Y : (int)(contentHeight / charHeight);
            if (areaW < 20 || areaH < 8)
                return;

            int rows = b.Rows.Count;
            bool block = areaH >= rows + 14;
            int bigH = block ? CombatTurnBanner.BlockFont.Height : 1;
            // pad, title, gap, big number, gap, rows, rule, result word, pad
            int contentH = 3 + bigH + 1 + rows + 1 + 1 + 1;
            if (contentH > areaH)
            {
                // Too short for every row: drop the middle multipliers, keep roll and the last row.
                rows = Math.Max(1, rows - (contentH - areaH));
                contentH = Math.Min(contentH, areaH);
            }
            int boxW = Math.Min(MaxBoxWidth, areaW - 2);
            int boxH = contentH;
            int bx = areaX + (areaW - boxW) / 2;
            int by = areaY + Math.Max(0, (areaH - boxH) / 2);
            // On the board the popup covers the middle section (the cards between the turn strip and the hero bar),
            // centered on it both ways; the math sits in a column in its middle.
            var mid = CombatBoardLayout.MiddleRect;
            if (CombatBoardLayout.IsActive && mid.Width >= 24 && mid.Height > 0)
            {
                boxW = Math.Min(mid.Width, MaxBoardBoxWidth);
                bx = mid.X + (mid.Width - boxW) / 2;
                boxH = Math.Max(contentH, Math.Min(mid.Height, areaH));
                by = Math.Clamp(mid.Y + (mid.Height - boxH) / 2, 0, Math.Max(0, areaH - boxH));
            }
            int innerW = Math.Min(boxW - 4, MaxBoxWidth - 4);
            int tx = bx + (boxW - innerW) / 2;
            int topPad = Math.Max(0, (boxH - contentH) / 2);
            _boxRect = (bx, by, boxW, boxH);

            // Fade in on the open step, out on the close step.
            double opacity = step == showing.OpenStep ? clock.StepProgress
                : step == showing.CloseStep ? 1.0 - clock.StepProgress
                : 1.0;
            using var fade = context.PushOpacity(Math.Clamp(opacity, 0.0, 1.0));

            var grid = new PopupGrid(context, charWidth, charHeight, fontSize);
            Color side = b.AttackerIsHero ? HeroColor : EnemyColor;
            bool resultShown = step >= showing.ResultStep;
            Color frame = b.Critical && resultShown
                ? PopupGrid.Lerp(CritColor, HeroColor, 0.5 + 0.5 * Math.Sin(clock.ElapsedMs / 70.0))
                : side;
            grid.Box(bx, by, boxW, boxH, BoxFill, frame);

            // The action leads; the attacker is a short tag in front (YOU for the hero) when it fits.
            string who = b.AttackerIsHero ? "YOU" : b.Attacker.ToUpperInvariant();
            string action = b.ActionName.ToUpperInvariant();
            string title = who.Length + action.Length + 3 <= innerW ? $"{who} ▸ {action}" : action;
            grid.Centered(tx, innerW, by + topPad + 1, title, side);

            // The big number under the title: starts at base damage and changes as each row below lands, then settles
            // on the damage dealt (or MISS).
            int bigY = by + topPad + 3;
            string? big = null;
            Color bigColor = side;
            if (resultShown)
            {
                double rp = clock.ProgressOf(showing.ResultStep);
                if (b.Hit)
                {
                    double from = DamageCalcPopup.RunningAt(b, b.Rows.Count - 1, 1.0) ?? 0;
                    double eased = 1 - Math.Pow(1 - rp, 3);
                    big = ((int)Math.Round(from + (b.Damage - from) * eased)).ToString();
                    bigColor = b.Critical ? CritColor : side;
                }
                else
                {
                    big = "MISS";
                    bigColor = MissColor;
                }
            }
            else
            {
                int current = -1;
                for (int i = 0; i < b.Rows.Count; i++)
                    if (clock.ProgressOf(showing.FirstRowStep + i) > 0)
                        current = i;
                if (current >= 0)
                {
                    double p = clock.ProgressOf(showing.FirstRowStep + current);
                    double vp = p < 0.4 ? 0 : Math.Min(1.0, (p - 0.4) / 0.4);
                    if (DamageCalcPopup.RunningAt(b, current, vp) is { } value)
                    {
                        big = ((int)Math.Round(value)).ToString();
                        // The row that is changing the number tints it, fading back to the side color.
                        var tone = b.Rows[current].Running.HasValue ? b.Rows[current].Tone : DamageCalcPopup.RowTone.Neutral;
                        Color tint = tone switch
                        {
                            DamageCalcPopup.RowTone.Up => UpColor,
                            DamageCalcPopup.RowTone.Down => DownColor,
                            _ => side
                        };
                        bigColor = PopupGrid.Lerp(tint, side, vp);
                    }
                }
            }
            if (big != null)
            {
                if (block)
                    grid.BlockText(tx, innerW, bigY, big, bigColor);
                else
                    grid.Centered(tx, innerW, bigY, big, bigColor);
            }

            // The math rows: each types in on its step (label first, then the value).
            int y = bigY + bigH + 1;
            int firstShown = Math.Max(0, b.Rows.Count - rows) > 0 ? 1 : 0; // keep the roll row when trimming
            for (int i = 0; i < b.Rows.Count; i++)
            {
                if (b.Rows.Count > rows && i >= firstShown && i < firstShown + (b.Rows.Count - rows))
                    continue;
                double p = clock.ProgressOf(showing.FirstRowStep + i);
                if (p <= 0)
                {
                    y++;
                    continue;
                }
                var row = b.Rows[i];
                string label = row.Label;
                string value = row.Value;
                int labelChars = (int)Math.Ceiling(label.Length * Math.Min(1.0, p * 2));
                grid.Text(tx, y, label[..Math.Min(label.Length, labelChars)], LabelColor);
                if (p >= 0.4)
                {
                    double vp = Math.Min(1.0, (p - 0.4) / 0.4);
                    int slide = (int)Math.Round((1 - vp) * 4);
                    Color toneColor = row.Tone switch
                    {
                        DamageCalcPopup.RowTone.Up => UpColor,
                        DamageCalcPopup.RowTone.Down => DownColor,
                        DamageCalcPopup.RowTone.Roll => RollColor,
                        _ => NeutralColor
                    };
                    int vx = tx + innerW - value.Length + slide;
                    if (vx + value.Length <= tx + innerW + 4)
                        grid.Text(vx, y, value, PopupGrid.Lerp(BoxFill, toneColor, vp));
                }
                y++;
            }

            // Rule, then the result word once the number has settled.
            grid.Text(tx, y, new string('─', innerW), Color.FromRgb(70, 70, 80));
            y++;
            if (resultShown)
            {
                double rp = clock.ProgressOf(showing.ResultStep);
                if (rp >= 0.6 || step > showing.ResultStep)
                    grid.Centered(tx, innerW, y, b.ResultWord, b.Hit ? (b.Critical ? CritColor : LabelColor) : MissColor);
            }
        }
    }
}
