using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.UI.Avalonia;
using RPGGame.UI.Avalonia.Effects;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia.Canvas
{

    public partial class CanvasPrimitivesRenderer
    {
        // ── Grid glyph runs ──
        // Pixel-font text and title / inn scenes are drawn on the cell grid. FormattedText bakes the brush in (so
        // each new color re-shapes the text) and drawing glyph-by-glyph made one per character plus its shadow,
        // so these paths use GlyphRuns laid out at the grid advance, cached by text and size only and colored by
        // the brush at draw time.
        private readonly Dictionary<(string Text, double FontSize, double Advance), GlyphRun?> _gridGlyphRuns = new();
        private readonly Dictionary<double, double> _gridGlyphBaselines = new();
        private IGlyphTypeface? _gridGlyphTypeface;
        private Typeface? _gridGlyphTypefaceSource;
        private const int GridGlyphRunCacheLimit = 8192;

        /// <summary>Called once per paint: drops cached runs when the font changes or the cache grows past its cap.</summary>
        private void PrepareGridGlyphs()
        {
            Typeface typeface = coordinateConverter.GetTypeface();
            if (!Equals(_gridGlyphTypefaceSource, typeface))
            {
                _gridGlyphRuns.Clear();
                _gridGlyphBaselines.Clear();
                _gridGlyphTypefaceSource = typeface;
                try { _gridGlyphTypeface = typeface.GlyphTypeface; }
                catch { _gridGlyphTypeface = null; /* font not resolvable: FormattedText fallback */ }
            }
            else if (_gridGlyphRuns.Count > GridGlyphRunCacheLimit)
            {
                _gridGlyphRuns.Clear();
            }
        }

        /// <summary>The cached grid run for <paramref name="content"/>, or null when the font lacks one of its glyphs.</summary>
        private GlyphRun? GetGridGlyphRun(string content, double fontSize, double advance)
        {
            var glyphTypeface = _gridGlyphTypeface;
            if (glyphTypeface == null || string.IsNullOrEmpty(content))
                return null;

            var key = (content, fontSize, advance);
            if (!_gridGlyphRuns.TryGetValue(key, out var run))
                _gridGlyphRuns[key] = run = BuildGridGlyphRun(glyphTypeface, content, fontSize, advance);
            return run;
        }

        private void DrawGridGlyphRun(DrawingContext context, GlyphRun run, double x, double y, Color color)
        {
            Point origin = SnapDrawPoint(x, y);
            using (context.PushTransform(Matrix.CreateTranslation(origin.X, origin.Y)))
                context.DrawGlyphRun(GetCachedBrush(color), run);
        }

        private bool TryDrawSceneGlyphRun(DrawingContext context, string content, double x, double y, double fontSize, double advance, Color color)
        {
            var run = GetGridGlyphRun(content, fontSize, advance);
            if (run == null)
                return false;
            DrawGridGlyphRun(context, run, x, y, color);
            return true;
        }

        /// <summary>
        /// Grid glyph-run version of <see cref="DrawTextBlock"/>: drop shadow, glow (same layers as
        /// <see cref="TextGlowRenderer"/>) and the text, all from one cached run recolored per draw. False to fall back.
        /// </summary>
        private bool TryDrawGridTextRun(DrawingContext context, CanvasText text, string content, double x, double y, double fontSize, double glyphAdvance)
        {
            var run = GetGridGlyphRun(content, fontSize, glyphAdvance);
            if (run == null)
                return false;

            Point origin = SnapDrawPoint(x, y);
            if (textShadowActive && text.Color.A > 0)
            {
                double offset = Math.Max(1, Math.Round(fontSize * TextShadowOffsetPerFontSize));
                var shadowColor = Color.FromArgb((byte)(text.Color.A * TextShadowOpacity), 0, 0, 0);
                DrawGridGlyphRun(context, run, origin.X + offset, origin.Y + offset, shadowColor);
            }

            if (text.HasGlow && text.GlowIntensity > 0 && text.GlowRadius > 0)
            {
                int passes = Math.Max(1, text.GlowRadius);
                for (int i = passes; i > 0; i--)
                {
                    double offset = i * 0.5;
                    double alpha = text.GlowIntensity * (1.0 - (double)i / passes) * 0.5;
                    byte a = (byte)Math.Clamp(255 * alpha, 0, 255);
                    if (a == 0)
                        continue;
                    var glow = GetCachedBrush(Color.FromArgb(a, text.GlowColor.R, text.GlowColor.G, text.GlowColor.B));
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        for (int dy = -1; dy <= 1; dy++)
                        {
                            if (dx == 0 && dy == 0)
                                continue;
                            using (context.PushTransform(Matrix.CreateTranslation(origin.X + dx * offset, origin.Y + dy * offset)))
                                context.DrawGlyphRun(glow, run);
                        }
                    }
                }
            }

            DrawGridGlyphRun(context, run, origin.X, origin.Y, text.Color);
            return true;
        }

        /// <summary>Grid runs line up with FormattedText for pixel fonts (grid advances) and for any single glyph.</summary>
        private static bool CanUseGridRun(string content) => GameFonts.UsesPixelGrid || content.Length == 1;

        private GlyphRun? BuildGridGlyphRun(IGlyphTypeface glyphTypeface, string content, double fontSize, double advance)
        {
            var infos = new global::Avalonia.Media.TextFormatting.GlyphInfo[content.Length];
            for (int i = 0; i < content.Length; i++)
            {
                char ch = content[i];
                // '\0' marks skipped cells, surrogates need shaping: leave both to the FormattedText path.
                if (ch == '\0' || char.IsSurrogate(ch))
                    return null;
                ushort glyph = glyphTypeface.GetGlyph(ch);
                if (glyph == 0 && ch != ' ')
                    return null;
                infos[i] = new global::Avalonia.Media.TextFormatting.GlyphInfo(glyph, i, advance);
            }

            // Same vertical placement as FormattedText drawn at the cell's top-left.
            if (!_gridGlyphBaselines.TryGetValue(fontSize, out double baseline))
                _gridGlyphBaselines[fontSize] = baseline = GetCachedFormattedText("X", Colors.White, fontSize).Baseline;
            return new GlyphRun(glyphTypeface, fontSize, content.AsMemory(), infos, new Point(0, baseline));
        }
    }
}
