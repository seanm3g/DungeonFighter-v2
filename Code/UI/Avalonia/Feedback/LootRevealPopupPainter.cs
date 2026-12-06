using System;
using System.Collections.Generic;
using Avalonia.Media;
using Avalonia.Threading;
using RPGGame.LootReveal;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Feedback
{
    /// <summary>
    /// Paints <see cref="LootRevealPopup.Current"/> over the dungeon completion screen: the screen dims, and a box in
    /// the item's rarity color plays its steps (anticipation, the drop, each part, a forging bar with the name
    /// resolving out of noise, then the item and its verdict). Clicking anywhere on the screen skips to the next step.
    /// </summary>
    public static class LootRevealPopupPainter
    {
        private const int MaxBoxWidth = 76;
        private const string Hint = "click to speed up";

        private static readonly Color BoxFill = Color.FromRgb(10, 10, 14);
        private static readonly Color Dim = Color.FromArgb(170, 0, 0, 0);
        private static readonly Color HintColor = Color.FromRgb(100, 100, 110);
        private static readonly Color BarEmpty = Color.FromRgb(45, 45, 55);
        private static readonly Color Gold = Color.FromRgb(255, 200, 40);

        private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(16);
        private static DispatcherTimer? _timer;
        private static System.Action? _refresh;

        public static void SetRefresh(System.Action? refresh) => _refresh = refresh;

        /// <summary>Starts the repaint clock (call after <see cref="LootRevealPopup.Start"/>, from any thread).</summary>
        public static void Kick() => Dispatcher.UIThread.Post(EnsureTimer, DispatcherPriority.Render);

        /// <summary>
        /// While the popup is up every click is its own: during the reveal it skips a step; once every item has
        /// played, a click on CONTINUE returns <paramref name="continueToken"/> "1" for the completion handler.
        /// </summary>
        public static bool TryHandleClick(int gridX, int gridY, out string? continueToken)
        {
            continueToken = null;
            if (LootRevealPopup.Current is not { } popup)
                return false;
            if (popup.AwaitingContinue)
            {
                if (_continueButton is { } b && gridX >= b.X && gridX < b.X + b.W && gridY >= b.Y && gridY < b.Y + b.H)
                    continueToken = "1";
                return true;
            }
            LootRevealPopup.Skip();
            _refresh?.Invoke();
            return true;
        }

        private const int ContinueButtonH = 3;
        private const string ContinueLabel = "CONTINUE";
        private static (int X, int Y, int W, int H)? _continueButton;

        /// <summary>The completion screen's CONTINUE button, drawn in the popup under the last item.</summary>
        private static void PaintContinueButton(DrawingContext context, PopupGrid grid, int tx, int innerW, int y)
        {
            int w = Math.Min(innerW, ContinueLabel.Length + 10);
            int x = tx + (innerW - w) / 2;
            var accent = RPGGame.UI.ColorSystem.ColorPaletteExtensions.GetColor(RPGGame.UI.ColorSystem.ColorPalette.Success);
            grid.Fill(x, y, w, ContinueButtonH, Color.FromRgb(236, 236, 236));
            context.DrawRectangle(null, new Pen(new SolidColorBrush(accent), 3), grid.Cells(x, y, w, ContinueButtonH));
            grid.Centered(x, w, y + ContinueButtonH / 2, ContinueLabel, Color.FromRgb(20, 20, 20));
            _continueButton = (x, y, w, ContinueButtonH);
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
                    // The popup's clock ends the reveal; tick it even if nothing repaints.
                    LootRevealPopup.Current?.Tick();
                    _refresh?.Invoke();
                    if (LootRevealPopup.Current == null)
                        _timer!.Stop();
                };
            }
            if (!_timer.IsEnabled)
                _timer.Start();
        }

        public static Color RarityColor(int rank) => rank switch
        {
            0 => Color.FromRgb(200, 200, 200),
            1 => Color.FromRgb(90, 220, 100),
            2 => Color.FromRgb(80, 150, 255),
            3 => Color.FromRgb(190, 100, 255),
            4 => Color.FromRgb(255, 150, 30),
            _ => Color.FromRgb(255, 70, 110)
        };

        /// <summary>The block-letter word for the drop callout.</summary>
        private static string RarityWord(int rank) => rank switch
        {
            0 => "COMMON",
            1 => "UNCOMMON",
            2 => "RARE",
            3 => "EPIC",
            4 => "LEGENDARY",
            _ => "MYTHIC"
        };

        public static void Paint(DrawingContext context, double contentWidth, double contentHeight, double charWidth, double charHeight,
            double fontSize)
        {
            if (LootRevealPopup.Current is not { } popup || charWidth <= 0 || charHeight <= 0)
                return;
            EnsureTimer();
            var clock = popup.Clock;
            int stepIndex = Math.Min(clock.Step, popup.Steps.Count - 1);
            var step = popup.Steps[stepIndex];
            if (popup.Items.Count == 0)
                return;
            int item = Math.Clamp(step.Item, 0, popup.Items.Count - 1);
            var plan = popup.Items[item];
            int rank = plan.Rank;
            double p = clock.Step >= popup.Steps.Count ? 1.0 : clock.StepProgress;
            double t = clock.ElapsedMs;
            var phase = step.Phase;

            double opacity = phase == LootRevealPopup.Phase.Open ? p
                : phase == LootRevealPopup.Phase.Close ? 1.0 - p
                : 1.0;
            using var fade = context.PushOpacity(Math.Clamp(opacity, 0.0, 1.0));

            int gridW = (int)(contentWidth / charWidth);
            int gridH = (int)(contentHeight / charHeight);
            var grid = new PopupGrid(context, charWidth, charHeight, fontSize);
            Color rarity = RarityColor(rank);
            bool dropped = AtOrAfter(popup, stepIndex, item, LootRevealPopup.Phase.Drop);
            bool revealed = AtOrAfter(popup, stepIndex, item, LootRevealPopup.Phase.Reveal);
            bool building = phase == LootRevealPopup.Phase.Build;

            // Backdrop: near-black, tinted toward the rarity as the item builds; anticipation pulses it.
            double tint = phase == LootRevealPopup.Phase.Anticipation ? 0.10 + 0.10 * Math.Sin(t / 110.0)
                : building ? 0.06 + 0.12 * p * Math.Min(1.0, rank / 3.0)
                : revealed ? 0.08 * Math.Min(1.0, rank / 2.0)
                : 0.0;
            grid.Fill(0, 0, gridW + 1, gridH + 1, Color.FromArgb(215, 0, 0, 0));
            if (tint > 0)
                grid.Fill(0, 0, gridW + 1, gridH + 1, Color.FromArgb((byte)(255 * Math.Clamp(tint, 0, 1)), rarity.R, rarity.G, rarity.B));

            int boxW = Math.Min(MaxBoxWidth, gridW - 4);
            int innerW = boxW - 6;
            if (innerW < 20 || gridH < 20)
                return;

            // Every part wrapped to the box; the box is sized for the whole item so it never jumps while it plays.
            var partLines = new List<(int Part, string Text)>();
            for (int i = 0; i < plan.Parts.Count; i++)
                foreach (var line in Wrap(Plain(plan.Parts[i]), innerW))
                    partLines.Add((i, line));
            int blockH = CombatTurnBanner.BlockFont.Height;
            // frame, title, gap, block callout, gap, [parts], gap, bar, gap, name (3 rows), verdict, gap,
            // hint / CONTINUE button (3 rows), frame
            int fixedRows = 2 + 1 + 1 + blockH + 1 + 1 + 1 + 1 + 3 + 1 + 1 + ContinueButtonH;
            int partRows = Math.Max(0, Math.Min(partLines.Count, gridH - 4 - fixedRows));
            int boxH = fixedRows + partRows;
            int bx = (gridW - boxW) / 2;
            int by = Math.Max(0, (gridH - boxH) / 2);

            // The reveal hits: the box shakes (Epic and up) as the item lands.
            if (phase == LootRevealPopup.Phase.Reveal && rank >= 3 && p < 0.5)
                bx += (int)Math.Round(Math.Sin(t / 18.0) * (rank - 2) * (1 - p * 2));

            // Light rays behind the box from the drop on (Uncommon and up), turning slowly, strongest once revealed.
            if (dropped && rank >= 1)
            {
                double strength = (revealed ? 1.0 : building ? 0.4 + 0.6 * p : 0.35) * Math.Min(1.0, 0.35 + rank * 0.18);
                PaintRays(context, (bx + boxW / 2.0) * charWidth, (by + boxH / 2.0) * charHeight,
                    Math.Max(contentWidth, contentHeight), rarity, 6 + rank * 3, t, strength);
            }

            // Outer glow rings, then the box.
            Color frame = revealed && rank >= 2
                ? PopupGrid.Lerp(rarity, Color.FromRgb(255, 255, 255), 0.25 + 0.25 * Math.Sin(t / 90.0))
                : phase == LootRevealPopup.Phase.Anticipation ? PopupGrid.Lerp(HintColor, rarity, 0.5 + 0.5 * Math.Sin(t / 120.0))
                : rarity;
            if (dropped && rank >= 1)
                for (int ring = 3; ring >= 1; ring--)
                {
                    byte a = (byte)Math.Clamp((revealed ? 70 : 35) * (4 - ring) / 3.0 * (0.6 + 0.4 * Math.Sin(t / 160.0 + ring)), 0, 255);
                    var pen = new Pen(new SolidColorBrush(Color.FromArgb(a, rarity.R, rarity.G, rarity.B)), ring * charWidth * 0.6);
                    context.DrawRectangle(null, pen, grid.Cells(bx - ring * 0.5, by - ring * 0.35, boxW + ring, boxH + ring * 0.7));
                }
            grid.Box(bx, by, boxW, boxH, BoxFill, frame);
            int tx = bx + 3;
            int y = by + 1;
            grid.Centered(tx, innerW, y, $"LOOT {step.Item + 1} OF {popup.Items.Count}", Gold);
            y += 2;

            // The callout: pulsing blocks while it teases, then the rarity in block letters, sliding in letter by letter.
            if (phase == LootRevealPopup.Phase.Anticipation)
            {
                int beats = Math.Max(1, LootRevealPopup.AnticipationBeats(rank));
                int lit = Math.Min(3, 1 + step.Part * 3 / beats + (p > 0.5 ? 1 : 0));
                for (int d = 0; d < 3; d++)
                {
                    Color c = d < lit ? PopupGrid.Lerp(HintColor, rarity, 0.5 + 0.5 * Math.Sin(t / 90.0 + d)) : BarEmpty;
                    grid.Fill(bx + boxW / 2 - 7 + d * 5, y + 1, 3, 3, c);
                }
            }
            else if (dropped)
            {
                double dp = phase == LootRevealPopup.Phase.Drop ? p : 1.0;
                string word = RarityWord(rank);
                int shown = Math.Max(1, (int)Math.Ceiling(word.Length * Math.Min(1.0, dp * 1.8)));
                Color wc = dp < 1 ? PopupGrid.Lerp(Color.FromRgb(255, 255, 255), rarity, dp) : rarity;
                if (PopupGrid.BlockWidth(word) <= innerW)
                {
                    // Lay the whole word out so letters don't shift as they appear, then clip to the shown part.
                    int ww = PopupGrid.BlockWidth(word);
                    int wx = tx + (innerW - ww) / 2;
                    int clipW = PopupGrid.BlockWidth(word[..shown]) + 1;
                    using (context.PushClip(grid.Cells(wx, y, clipW, blockH + 1)))
                        grid.BlockText(wx, ww, y, word, wc);
                }
                else
                    grid.Centered(tx, innerW, y + blockH / 2, word[..shown], wc);
            }
            y += blockH + 1;

            // Parts, one step each: typed in, the latest at full brightness.
            int partsVisible = phase == LootRevealPopup.Phase.Part ? step.Part + 1
                : AtOrAfter(popup, stepIndex, item, LootRevealPopup.Phase.Build) ? plan.Parts.Count
                : 0;
            var visibleLines = partLines.FindAll(l => l.Part < partsVisible);
            int skip = Math.Max(0, visibleLines.Count - partRows);
            for (int i = skip; i < visibleLines.Count; i++)
            {
                var (part, text) = visibleLines[i];
                bool typing = phase == LootRevealPopup.Phase.Part && part == step.Part;
                string shownText = typing ? text[..Math.Min(text.Length, (int)Math.Ceiling(text.Length * Math.Min(1.0, p * 1.5)))] : text;
                grid.Text(tx, y + i - skip, shownText, PartColor(text, typing));
            }
            y += partRows + 1;

            // Build: a forging bar whose head glows; the name resolves out of noise as it fills.
            string name = (plan.Item.Name ?? "?").ToUpperInvariant();
            if (building || revealed)
            {
                double bp = building ? 1 - Math.Pow(1 - p, 2) : 1.0;
                int barW = Math.Max(4, innerW - 10);
                int filled = (int)Math.Round(barW * bp);
                Color fill = building ? PopupGrid.Lerp(rarity, Color.FromRgb(255, 255, 255), 0.3 + 0.3 * Math.Sin(t / 50.0)) : rarity;
                grid.Text(tx, y, "[", HintColor);
                grid.Text(tx + 1, y, new string('█', filled), fill);
                grid.Text(tx + 1 + filled, y, new string('░', barW - filled), BarEmpty);
                grid.Text(tx + 1 + barW, y, "]", HintColor);
                grid.Text(tx + barW + 3, y, revealed ? "FORGED" : "FORGING", revealed ? rarity : PartColorBase);
            }
            y += 2;

            if (building)
                grid.Centered(tx, innerW, y + 1, Scramble(name, p, t), PopupGrid.Lerp(HintColor, rarity, p));
            else if (revealed)
            {
                double rp = phase == LootRevealPopup.Phase.Reveal ? p : 1.0;
                Color nameColor = PopupGrid.Lerp(Color.FromRgb(255, 255, 255), rarity, rp);
                // The name on its own band: a lit strip in the rarity color, framed by rules that grow out from it.
                int bandW = Math.Min(innerW, name.Length + 8);
                int bandX = tx + (innerW - bandW) / 2;
                grid.Fill(bandX, y + 1, bandW, 1, Color.FromArgb((byte)(40 + 50 * (1 - rp)), rarity.R, rarity.G, rarity.B));
                int ruleW = (int)Math.Round(innerW * Math.Min(1.0, rp * 1.5));
                string rule = new string('═', Math.Max(0, ruleW));
                grid.Centered(tx, innerW, y, rule, PopupGrid.Lerp(BoxFill, rarity, rp));
                grid.Centered(tx, innerW, y + 2, rule, PopupGrid.Lerp(BoxFill, rarity, rp));
                string title = rank >= 2 ? $"* {name} *" : name;
                grid.Centered(tx, innerW, y + 1, title.Length > innerW ? name : title, nameColor);
            }
            y += 3;

            if (AtOrAfter(popup, stepIndex, item, LootRevealPopup.Phase.Verdict))
            {
                double vp = phase == LootRevealPopup.Phase.Verdict ? p : 1.0;
                Color vc = plan.Verdict switch
                {
                    LootVerdict.Upgrade or LootVerdict.NewSlot => Color.FromRgb(110, 230, 120),
                    LootVerdict.Sidegrade => Color.FromRgb(240, 210, 80),
                    _ => Color.FromRgb(240, 110, 100)
                };
                string verdict = Plain(plan.VerdictLine);
                if (verdict.Length > innerW)
                    verdict = verdict[..innerW];
                grid.Centered(tx, innerW, y, verdict, PopupGrid.Lerp(BoxFill, vc, vp));
            }
            y += 2;
            int footY = Math.Min(y, by + boxH - 1 - ContinueButtonH);
            if (popup.AwaitingContinue)
                PaintContinueButton(context, grid, tx, innerW, footY);
            else
            {
                _continueButton = null;
                grid.Centered(tx, innerW, footY + ContinueButtonH / 2, Hint, HintColor);
            }

            // Sparkles around the box once it's revealed (Rare and up): more and brighter the rarer it is.
            if (revealed && rank >= 2)
                PaintSparkles(grid, bx, by, boxW, boxH, rarity, rank, t);

            // The flash as the item lands, brighter for rarer items.
            if (phase == LootRevealPopup.Phase.Reveal && rank >= 1)
            {
                double f = Math.Pow(1 - p, 2) * (0.25 + 0.12 * rank);
                Color flash = PopupGrid.Lerp(Color.FromRgb(255, 255, 255), rarity, 0.3);
                grid.Fill(0, 0, gridW + 1, gridH + 1, Color.FromArgb((byte)(255 * Math.Clamp(f, 0, 0.85)), flash.R, flash.G, flash.B));
            }
        }

        /// <summary>Soft rays from the box center out past the screen edge, turning slowly.</summary>
        private static void PaintRays(DrawingContext context, double cx, double cy, double length, Color color, int count, double t,
            double strength)
        {
            double turn = t / 6000.0;
            for (int i = 0; i < count; i++)
            {
                double a0 = turn + i * Math.PI * 2 / count;
                double half = Math.PI / count * 0.35;
                var geo = new StreamGeometry();
                using (var g = geo.Open())
                {
                    g.BeginFigure(new global::Avalonia.Point(cx, cy), true);
                    g.LineTo(new global::Avalonia.Point(cx + Math.Cos(a0 - half) * length, cy + Math.Sin(a0 - half) * length));
                    g.LineTo(new global::Avalonia.Point(cx + Math.Cos(a0 + half) * length, cy + Math.Sin(a0 + half) * length));
                    g.EndFigure(true);
                }
                byte a = (byte)Math.Clamp(60 * strength * (0.7 + 0.3 * Math.Sin(t / 300.0 + i)), 0, 255);
                context.DrawGeometry(new SolidColorBrush(Color.FromArgb(a, color.R, color.G, color.B)), null, geo);
            }
        }

        private static readonly string Sparks = "*+.";

        /// <summary>Glyphs twinkling on a ring around the box; positions are fixed per slot, brightness cycles.</summary>
        private static void PaintSparkles(PopupGrid grid, int bx, int by, int boxW, int boxH, Color color, int rank, double t)
        {
            int count = 6 * rank;
            for (int i = 0; i < count; i++)
            {
                int h = (i * 7919 + 13) & 0x7fffffff;
                double phase = (t / 400.0 + (h % 100) / 25.0) % 2.0;
                double lum = phase < 1 ? phase : 2 - phase;
                if (lum < 0.2)
                    continue;
                // Pick a point on a ring 2..5 cells outside the box.
                int side = h % 4, off = 2 + (h / 4) % 4;
                int x, y;
                if (side < 2)
                {
                    x = bx - 4 + (h / 16) % (boxW + 8);
                    y = side == 0 ? by - off : by + boxH - 1 + off;
                }
                else
                {
                    y = by - 2 + (h / 16) % (boxH + 4);
                    x = side == 2 ? bx - off * 2 : bx + boxW - 1 + off * 2;
                }
                char c = Sparks[(int)(lum * 2.99)];
                grid.Text(x, y, c.ToString(), PopupGrid.Lerp(Color.FromRgb(20, 20, 30), PopupGrid.Lerp(color, Color.FromRgb(255, 255, 255), 0.4), lum));
            }
        }

        private static Color PartColor(string text, bool typing)
        {
            Color c = text.StartsWith("▸") ? Color.FromRgb(90, 220, 230)
                : text.StartsWith("◆") || text.StartsWith("★") ? Gold
                : text.StartsWith("breaks") ? Color.FromRgb(240, 110, 100)
                : PartColorBase;
            return typing ? PopupGrid.Lerp(c, Color.FromRgb(255, 255, 255), 0.35) : c;
        }

        private static readonly Color PartColorBase = Color.FromRgb(200, 200, 205);

        /// <summary>True when the popup is at <paramref name="phase"/> of <paramref name="item"/> or past it (same item).</summary>
        private static bool AtOrAfter(LootRevealPopup popup, int stepIndex, int item, LootRevealPopup.Phase phase)
        {
            int at = popup.Steps.FindIndex(s => s.Item == item && s.Phase == phase);
            return at >= 0 && stepIndex >= at && popup.Steps[stepIndex].Item == item;
        }

        private static readonly char[] Noise = { '░', '▒', '▓', '#', '%', '*', '+', '=' };

        /// <summary>The name with its first <paramref name="progress"/> share resolved and the rest flickering noise.</summary>
        private static string Scramble(string name, double progress, double elapsedMs)
        {
            name = name.ToUpperInvariant();
            int resolved = (int)Math.Floor(name.Length * progress);
            var chars = name.ToCharArray();
            int seed = (int)(elapsedMs / 60);
            for (int i = resolved; i < chars.Length; i++)
                if (chars[i] != ' ')
                    chars[i] = Noise[Math.Abs((i * 31 + seed * 17) % Noise.Length)];
            return new string(chars);
        }

        /// <summary>The game font lacks some arrows and dashes the builder's lines use: swap them for ASCII.</summary>
        private static string Plain(string text) =>
            (text ?? "").Replace("→", "->").Replace("−", "-").Replace("—", "-").Replace("×", "x");

        private static IEnumerable<string> Wrap(string text, int width)
        {
            text ??= "";
            while (text.Length > width)
            {
                int cut = text.LastIndexOf(' ', width);
                if (cut <= width / 3)
                    cut = width;
                yield return text[..cut].TrimEnd();
                text = "  " + text[cut..].TrimStart();
            }
            yield return text;
        }
    }
}
