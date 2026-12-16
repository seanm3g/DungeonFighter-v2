using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using RPGGame.Combat.Calculators;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Renderers
{
    /// <summary>
    /// The action card look shared by the fight strips, the board's NOW card and the Actions screen: notched frame,
    /// "CLASS / TIER II" header over the painting, title, description, and DAMAGE / SPEED / BLOCK boxes along the bottom.
    /// Rows are handed out by <see cref="Plan"/>, so a short card drops the art first and then folds the boxes to one row.
    /// </summary>
    public static class ActionCardFace
    {
        private static readonly Color CardFill = Color.FromRgb(18, 15, 26);
        private static readonly Color StatFill = Color.FromRgb(38, 33, 49);
        private static readonly Color TitleColor = Color.FromRgb(250, 246, 225);
        private static readonly Color BodyColor = Color.FromRgb(200, 198, 208);
        private static readonly Color EnemyAccent = Color.FromRgb(214, 96, 80);

        private const double TagScale = 0.75;
        private const double MaxTitleScale = 1.6;
        /// <summary>Header row plus this many rows below it is the least art worth drawing.</summary>
        private const int MinArtRows = 3;

        public sealed class Spec
        {
            public Character? User { get; init; }
            public Action? Action { get; init; }
            public Color Frame { get; init; }
            public int FrameThickness { get; init; } = 1;
            /// <summary>Set when the caller flashes the card; null uses the card's own fill.</summary>
            public Color? Fill { get; init; }
            /// <summary>Overrides the title color (the required weapon basic stays red).</summary>
            public Color? Title { get; init; }
            /// <summary>Extra lines under the description, as room allows.</summary>
            public IReadOnlyList<(string Text, Color Color)> ExtraLines { get; init; } = Array.Empty<(string, Color)>();
            /// <summary>Short status on the tag row ("required", "in sequence").</summary>
            public string Note { get; init; } = "";
            public Color NoteColor { get; init; }
            public double Brightness { get; init; } = 1.0;
        }

        // --- Text (no canvas) ---

        /// <summary>The class(es) whose action this is, the enemy's name, or what kind of action it is when no class owns it.</summary>
        public static string ClassLabel(Character? user, Action? action)
        {
            if (user is Enemy enemy)
                return (enemy.Name ?? "Enemy").ToUpperInvariant();
            var tags = action?.Tags ?? new List<string>();
            var classes = ClassTags.All
                .Where(c => tags.Any(t => string.Equals(t?.Trim(), c, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            return classes.Count > 0 ? string.Join("+", classes).ToUpperInvariant() : "ANY CLASS";
        }

        /// <summary>"TIER II" for the hero's current skill rank in a ranked action; "" when the action has no ranks.</summary>
        public static string TierLabel(Character? user, Action? action)
        {
            if (user == null || user is Enemy || ActionRankText.RankedNodeFor(action) is not { } node)
                return "";
            return "TIER " + Roman(Math.Max(1, CrossWires.EffectiveSkillRank(user, node.Id)));
        }

        public static string Header(Character? user, Action? action)
        {
            string tier = TierLabel(user, action);
            string cls = ClassLabel(user, action);
            return tier.Length > 0 ? $"{cls} / {tier}" : cls;
        }

        /// <summary>Base damage from the card data: <c>130%</c>, or <c>25%x4</c> for a multihit.</summary>
        public static string DamageText(Action action)
        {
            string text = (action.DamageMultiplier * 100.0).ToString("0.#", CultureInfo.InvariantCulture) + "%";
            int hits = action.Advanced?.MultiHitCount ?? 1;
            return hits > 1 ? $"{text}x{hits}" : text;
        }

        /// <summary>The action's tags without the class and weapon ones, which the header already says.</summary>
        public static string TagsText(Action action) =>
            string.Join(", ", ActionNameColors.DisplayTags(action)
                .Where(t => !ClassTags.All.Contains(t) && !Enum.TryParse<WeaponType>(t, ignoreCase: true, out _)));

        public static string SpeedText(Action action) => RPGGame.Combat.Calculators.FlatSpeed.Enabled
            ? RPGGame.Combat.Calculators.FlatSpeed.Signed(RPGGame.Combat.Calculators.FlatSpeed.Action(action.Length))
            : action.Length.ToString("0.00", CultureInfo.InvariantCulture);

        public static string BlockText(Action action) => StandingBlock.FormatPercentPoints(action.BlockPercent);

        internal static string Roman(int n) => n switch
        {
            1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X",
            _ => n.ToString(CultureInfo.InvariantCulture)
        };

        /// <summary>Class color for the frame, header and stat labels.</summary>
        public static Color Accent(Character? user, Action? action)
        {
            if (user is Enemy)
                return EnemyAccent;
            return ActionNameColors.Classify(action) is ActionNameColors.Source.Class or ActionNameColors.Source.Hybrid
                ? ActionNameColors.Resolve(action)
                : AsciiArtAssets.Colors.Gray;
        }

        // --- Layout ---

        /// <summary>Rows inside the border. <see cref="Art"/> includes the header row drawn over it.</summary>
        public readonly record struct Rows(int Header, int Art, int Title, int Body, int Stats);

        /// <summary>
        /// Splits a card <paramref name="cardH"/> rows tall: stats and title first, then the body its lines need (at least
        /// a few rows, so art lines up between neighbours), then the art, which is dropped when too little is left.
        /// </summary>
        public static Rows Plan(int cardH, int bodyLines, bool hasArt)
        {
            int inside = Math.Max(0, cardH - 2);
            int stats = inside >= 8 ? 2 : inside >= 3 ? 1 : 0;
            int title = inside >= 13 ? 2 : Math.Min(1, inside);
            int header = inside >= 5 ? 1 : 0;
            int free = inside - stats - title - header;
            if (!hasArt || header == 0)
                return new Rows(header, 0, title, Math.Max(0, free), stats);
            int wanted = Math.Max(bodyLines, inside >= 13 ? 4 : 3);
            int art = header + Math.Max(0, free - wanted);
            if (art < MinArtRows)
                art = header + free - bodyLines >= MinArtRows ? MinArtRows : 0;
            return art == 0
                ? new Rows(header, 0, title, Math.Max(0, free), stats)
                : new Rows(header, art, title, free - (art - header), stats);
        }

        // --- Drawing ---

        /// <summary>Draws the whole card, replacing any plain box the caller already put at this rect.</summary>
        public static void Draw(GameCanvasControl canvas, int x, int y, int w, int h, Spec spec)
        {
            if (w < 4 || h < 3 || spec.Action == null)
                return;
            var action = spec.Action;
            canvas.TakeBox(x, y, w, h);
            Color Shade(Color c) => spec.Brightness >= 1.0 ? c : ActionInfoStripLayout.DarkenRgb(c, spec.Brightness);

            int innerX = x + 1, innerW = w - 2;
            double cw = canvas.GetCharWidth(), ch = canvas.GetCharHeight();
            var accent = Shade(Accent(spec.User, action));
            var fill = spec.Fill ?? CardFill;

            var lines = CombatActionStripBuilder.BuildActionStripDescriptionLines(action, innerW, h, spec.User is Enemy ? null : spec.User)
                .Select(l => (Text: l, Color: BodyColor)).ToList();
            lines.AddRange(spec.ExtraLines);
            bool hasArt = ActionArt.Enabled && ActionArt.TryGet(action.Name, out _);
            string tags = TagsText(action);
            bool hasTagRow = spec.Note.Length > 0 || tags.Length > 0;
            // Only a note has to fit; tags use a row when one is spare.
            var rows = Plan(h, lines.Count + (spec.Note.Length > 0 ? 1 : 0), hasArt);

            int artY = y + 1;
            int titleY = artY + Math.Max(rows.Header, rows.Art);
            int bodyY = titleY + rows.Title;
            int statsY = y + h - 1 - rows.Stats;

            // Frame, fill and stat boxes in one picture under the text.
            canvas.AddImage(x, y, w, h, new Painter(spec.Frame, spec.FrameThickness, fill, Shade(StatFill), accent,
                StatsY: rows.Stats > 0 ? (statsY - y) * ch : 0, CellW: cw),
                new Rect(0, 0, 1, 1), paddingPixels: 0, fillFrame: true);

            string header = Fit(Header(spec.User, action), innerW);
            if (rows.Art > 0)
                DrawArt(canvas, action.Name, innerX, artY, innerW, rows.Art, header.Length, fill, spec.Brightness, cw, ch);
            if (rows.Header > 0)
                canvas.AddText(innerX, artY, header, accent);

            if (rows.Header > 0)
            {
                // A one-row title has no slack above it, so the divider takes the last pixels of the row before.
                bool below = rows.Title == 2;
                canvas.AddImage(innerX, below ? titleY : titleY - 1, innerW, 1, new DividerPainter(accent, below, Ticks: below || rows.Art > 0),
                    new Rect(0, 0, 1, 1), paddingPixels: 0, fillFrame: true);
            }

            string name = string.IsNullOrEmpty(action.Name) ? "?" : action.Name.ToUpperInvariant();
            var titleColor = Shade(spec.Title ?? TitleColor);
            if (rows.Title == 2)
            {
                double scale = Math.Clamp((double)innerW / name.Length, 1.0, MaxTitleScale);
                // Centered in its two rows, below the divider.
                canvas.AddScaledTextNudged(innerX, titleY, Fit(name, innerW), titleColor, scale, 0, Math.Max(0.1, (2 - scale) / 2));
            }
            else if (rows.Title == 1)
                canvas.AddText(innerX, titleY, Fit(name, innerW), titleColor);

            int noteRows = spec.Note.Length > 0 && rows.Body > 0 ? 1 : 0;
            int textRows = Math.Min(lines.Count, rows.Body - noteRows);
            for (int i = 0; i < textRows; i++)
            {
                string text = lines[i].Text;
                // Say so when the card is too short for the rest.
                if (i == textRows - 1 && textRows < lines.Count)
                    text = text.Length > innerW - 3 ? text[..Math.Max(0, innerW - 3)] + "..." : text + "...";
                if (text.Length > 0)
                    canvas.AddText(innerX, bodyY + i, Fit(text, innerW), Shade(lines[i].Color));
            }

            if (hasTagRow && rows.Body > textRows)
            {
                int tagY = statsY - 1;
                if (spec.Note.Length > 0)
                    canvas.AddText(innerX, tagY, Fit(spec.Note, innerW), spec.NoteColor);
                double advance = Advance(cw, TagScale);
                int room = (int)((innerW - (spec.Note.Length > 0 ? spec.Note.Length + 1 : 0)) * cw / advance);
                if (tags.Length > 0 && room >= 6)
                {
                    string shown = Fit(tags, room);
                    DrawScaled(canvas, innerX + innerW - shown.Length * advance / cw, tagY, shown, Shade(AsciiArtAssets.Colors.Gray), TagScale, (1 - TagScale) / 2);
                }
            }

            DrawStats(canvas, action, innerX, innerW, statsY, rows.Stats, accent, Shade(Colors.White));
        }

        private static void DrawStats(GameCanvasControl canvas, Action action, int innerX, int innerW, int y, int rows, Color label, Color value)
        {
            if (rows <= 0)
                return;
            double third = innerW / 3.0;
            var stats = new[] { ("DAMAGE", "DMG", DamageText(action)), ("SPEED", "SPD", SpeedText(action)), ("BLOCK", "BLK", BlockText(action)) };
            for (int i = 0; i < stats.Length; i++)
            {
                var (full, brief, number) = stats[i];
                double left = innerX + i * third;
                void Centered(string text, int row, Color color) =>
                    DrawScaled(canvas, left + Math.Max(0, (third - text.Length) / 2), row, text, color, 1.0, 0);
                if (rows >= 2)
                {
                    Centered(full.Length < third ? full : brief, y, label);
                    Centered(number, y + 1, value);
                }
                else if (brief.Length + 1 + number.Length < third)
                {
                    double start = left + (third - brief.Length - 1 - number.Length) / 2;
                    DrawScaled(canvas, start, y, brief, label, 1.0, 0);
                    DrawScaled(canvas, start + brief.Length + 1, y, number, value, 1.0, 0);
                }
                else
                    Centered(number, y, value);
            }
        }

        private static void DrawArt(GameCanvasControl canvas, string? name, int x, int y, int w, int rows, int headerLength,
            Color fill, double brightness, double cw, double ch)
        {
            if (!ActionArt.TryGet(name, out var art))
                return;
            double shade = 1.0 - Math.Clamp(brightness, 0.0, 1.0);
            double plateW = Math.Min(w, headerLength + 0.5) * cw;
            // The header sits on a plate cut out of the painting's top left corner.
            canvas.AddImage(x, y, w, rows, art, ActionArt.CoverCrop(art, w * cw, rows * ch), paddingPixels: 0, fillFrame: true,
                overlay: dc =>
                {
                    if (shade > 0)
                        dc.FillRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Round(shade * 255), 0, 0, 0)), new Rect(0, 0, w * cw, rows * ch));
                    dc.FillRectangle(new SolidColorBrush(fill), new Rect(0, 0, plateW, ch));
                }, followsAsciiStyle: true);
        }

        /// <summary>Text at a fractional column (kept on its cell, shifted by the remainder).</summary>
        private static void DrawScaled(GameCanvasControl canvas, double x, int y, string text, Color color, double scale, double nudgeY)
        {
            int cell = (int)Math.Floor(x);
            canvas.AddScaledTextNudged(cell, y, text, color, scale, x - cell, nudgeY);
        }

        private static double Advance(double cw, double scale) => Math.Max(1.0, Math.Round(cw * scale));

        private static string Fit(string text, int max) =>
            text.Length <= max ? text : max <= 3 ? text[..Math.Max(0, max)] : text[..(max - 3)] + "...";

        /// <summary>Three ticks, then a rule, at the top or bottom of its row: the line between the painting and the title.</summary>
        private sealed record DividerPainter(Color Accent, bool AtTop, bool Ticks) : IImage
        {
            public Size Size => new(1, 1);

            public void Draw(DrawingContext context, Rect sourceRect, Rect r)
            {
                var accent = new SolidColorBrush(Accent);
                if (!Ticks)
                {
                    // Header text shares this row: a bare hairline under it.
                    context.FillRectangle(accent, new Rect(r.X, r.Bottom - 1, r.Width, 1));
                    return;
                }
                double y = AtTop ? r.Y + 1 : r.Bottom - 5;
                for (int i = 0; i < 3; i++)
                    context.FillRectangle(accent, new Rect(r.X + i * 5, y, 3, 5));
                context.FillRectangle(accent, new Rect(r.X + 18, y + 2, Math.Max(0, r.Width - 18), 2));
            }
        }

        /// <summary>Everything else on the card that isn't text or the painting, in pixels from the card's top left.</summary>
        private sealed record Painter(Color Frame, int Thickness, Color Fill, Color Stat, Color Accent,
            double StatsY, double CellW) : IImage
        {
            private const double Notch = 4;
            private const double StatGap = 3;

            public Size Size => new(1, 1);

            public void Draw(DrawingContext context, Rect sourceRect, Rect r)
            {
                double t = Math.Max(2, Thickness + 1);
                FillNotched(context, new SolidColorBrush(Frame), r);
                FillNotched(context, new SolidColorBrush(Fill), r.Deflate(t));

                var accent = new SolidColorBrush(Accent);
                double left = r.X + CellW, width = r.Width - 2 * CellW;
                if (StatsY > 0)
                {
                    double boxW = (width - 2 * StatGap) / 3;
                    double bottom = r.Bottom - t - 2;
                    for (int i = 0; i < 3; i++)
                    {
                        double bx = left + i * (boxW + StatGap);
                        context.FillRectangle(new SolidColorBrush(Stat), new Rect(bx, r.Y + StatsY, boxW, Math.Max(1, bottom - r.Y - StatsY)));
                        context.FillRectangle(accent, new Rect(bx, r.Y + StatsY - 2, boxW, 2));
                    }
                }
            }

            /// <summary>A rectangle whose corners step in twice.</summary>
            private static void FillNotched(DrawingContext context, IBrush brush, Rect r)
            {
                if (r.Width <= 4 * Notch || r.Height <= 4 * Notch)
                {
                    context.FillRectangle(brush, r);
                    return;
                }
                context.FillRectangle(brush, r.Deflate(new Thickness(2 * Notch, 0)));
                context.FillRectangle(brush, r.Deflate(new Thickness(Notch, Notch)));
                context.FillRectangle(brush, r.Deflate(new Thickness(0, 2 * Notch)));
            }
        }
    }
}
