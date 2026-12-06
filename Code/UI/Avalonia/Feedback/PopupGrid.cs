using System;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Feedback
{
    /// <summary>Draws timed popups on the canvas character grid: cell fills, framed boxes, glyph-per-cell text and block numbers.</summary>
    internal readonly struct PopupGrid
    {
        private readonly DrawingContext _context;
        private readonly double _cw, _ch, _fontSize;

        public PopupGrid(DrawingContext context, double cw, double ch, double fontSize)
        {
            _context = context;
            _cw = cw;
            _ch = ch;
            _fontSize = fontSize;
        }

        public DrawingContext Context => _context;
        public double CharWidth => _cw;
        public double CharHeight => _ch;

        public Rect Cells(double x, double y, double w, double h) => new(x * _cw, y * _ch, w * _cw, h * _ch);

        public void Fill(double x, double y, double w, double h, Color color) =>
            _context.FillRectangle(new SolidColorBrush(color), Cells(x, y, w, h));

        public void Text(int x, int y, string text, Color color)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var brush = new SolidColorBrush(color);
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == ' ')
                    continue;
                var glyph = new FormattedText(text[i].ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    GameFonts.ActiveTypeface, _fontSize, brush);
                _context.DrawText(glyph, new Point((x + i) * _cw, y * _ch));
            }
        }

        public void Centered(int x, int w, int y, string text, Color color) =>
            Text(x + Math.Max(0, (w - text.Length) / 2), y, text.Length > w ? text[..w] : text, color);

        /// <summary>Filled box with a double-line frame in <paramref name="frame"/>.</summary>
        public void Box(int x, int y, int w, int h, Color fill, Color frame)
        {
            if (w < 2 || h < 2)
                return;
            Fill(x, y, w, h, fill);
            Text(x, y, "╔" + new string('═', w - 2) + "╗", frame);
            for (int r = 1; r < h - 1; r++)
            {
                Text(x, y + r, "║", frame);
                Text(x + w - 1, y + r, "║", frame);
            }
            Text(x, y + h - 1, "╚" + new string('═', w - 2) + "╝", frame);
        }

        /// <summary>Block letters (<see cref="CombatTurnBanner.BlockFont"/>) centered in a w-wide column at row y, one cell per pixel.</summary>
        public int BlockText(int x, int w, int y, string text, Color color)
        {
            var block = CombatTurnBanner.BlockFont.Render(text);
            int bw = block.Count > 0 ? block[0].Length : 0;
            if (bw == 0 || bw > w)
            {
                Centered(x, w, y + 2, text, color);
                return 1;
            }
            int lx = x + (w - bw) / 2;
            Color shadow = Color.FromRgb((byte)(color.R / 4), (byte)(color.G / 4), (byte)(color.B / 4));
            for (int pass = 0; pass < 2; pass++)
            {
                double d = pass == 0 ? 0.3 : 0.0;
                for (int r = 0; r < block.Count; r++)
                    for (int c = 0; c < block[r].Length; c++)
                    {
                        if (block[r][c] != '#')
                            continue;
                        int end = c;
                        while (end + 1 < block[r].Length && block[r][end + 1] == '#')
                            end++;
                        double x0 = Math.Round((lx + c + d) * _cw), y0 = Math.Round((y + r + d) * _ch);
                        double x1 = Math.Round((lx + end + 1 + d) * _cw), y1 = Math.Round((y + r + 1 + d) * _ch);
                        _context.FillRectangle(new SolidColorBrush(pass == 0 ? shadow : color), new Rect(x0, y0, x1 - x0, y1 - y0));
                        c = end;
                    }
            }
            return CombatTurnBanner.BlockFont.Height;
        }

        /// <summary>Block-letter width of <paramref name="text"/> in cells.</summary>
        public static int BlockWidth(string text)
        {
            var block = CombatTurnBanner.BlockFont.Render(text);
            return block.Count > 0 ? block[0].Length : 0;
        }

        public static Color Lerp(Color a, Color b, double t)
        {
            t = Math.Clamp(t, 0, 1);
            return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
        }
    }
}
