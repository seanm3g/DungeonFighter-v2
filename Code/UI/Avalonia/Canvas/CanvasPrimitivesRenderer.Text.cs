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
        private void RenderText(DrawingContext context, List<CanvasText> textElements, bool overlayPass)
        {
            foreach (var text in textElements)
            {
                if (text.IsOverlay != overlayPass)
                    continue;
                RenderText(context, text);
            }
        }
        
        private void RenderText(DrawingContext context, CanvasText text)
        {
            if (string.IsNullOrEmpty(text.Content))
                return;

            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            double fontSize = ResolveFontSize(text);
            double glyphAdvance = ResolveGlyphAdvance(charWidth, fontSize);
            bool distort = ShouldApplyDistortion(text);
            string content = text.Content;
            var drawText = ResolveInteractiveHighlight(text, content.Length, charWidth, charHeight);

            bool forceMonospace = ShouldForceMonospaceGlyphPlacement(GameFonts.UsesPixelGrid);
            double baseX = (text.X + text.NudgeCellsX) * charWidth;
            double baseY = (text.Y + text.NudgeCellsY) * charHeight;

            textShadowActive = HasDropShadow(text);
            try
            {
                RenderTextBody(context, text, drawText, content, distort, baseX, baseY, charWidth, charHeight, fontSize, glyphAdvance, forceMonospace);
            }
            finally
            {
                textShadowActive = false;
            }
        }

        /// <summary>
        /// Body text gets a faint drop shadow so it reads over room backdrops, except the center column while the
        /// combat board owns it (its cards and bars sit on their own fills).
        /// </summary>
        internal static bool HasDropShadow(CanvasText text) =>
            !text.IsOverlay && (!CombatBoardLayout.IsActive || IsInSidePanel(text.X));

        private void RenderTextBody(
            DrawingContext context,
            CanvasText text,
            CanvasText drawText,
            string content,
            bool distort,
            double baseX,
            double baseY,
            double charWidth,
            double charHeight,
            double fontSize,
            double glyphAdvance,
            bool forceMonospace)
        {
            using (PushCenterColumnClip(context, text, charWidth, charHeight))
            {
                // Outside the wake/burst AABB: idle paint. Pixel fonts still use grid advances so
                // spacing matches the per-glyph wake path (avoids tight→spaced kerning jump).
                if (!distort || !MayAffectDistortedText(text.X, text.Y, content.Length, charWidth, charHeight))
                {
                    DrawTextRun(context, drawText, content, baseX, baseY, fontSize, glyphAdvance, forceMonospace);
                    return;
                }

                // Section headers (═══ LABEL ═══ / ====  LABEL  ====): draw as one block so sway/chromatic
                // does not shift prefix glyphs into the following space.
                if (ShouldRenderHeaderAsDistortionUnit(content))
                {
                    RenderDistortedHeaderLine(context, drawText, content, charWidth, charHeight, fontSize);
                    return;
                }

                // Near the disturbance: sample per glyph, but coalesce unbroken zero-offset runs into one draw.
                var cfg = windFrameConfig ?? windSway?.FrameConfig ?? FallbackWindConfig;
                bool chromaticEnabled = cfg.ChromaticAberrationEnabled;
                double spread = cfg.ChromaticSpreadFraction;
                byte ghostAlpha = WindSwayChromatic.OpacityToAlpha(cfg.ChromaticOpacity);
                bool windChromatic = chromaticEnabled && windFrameActive;

                int i = 0;
                while (i < content.Length)
                {
                    if (content[i] == '\0')
                    {
                        i++;
                        continue;
                    }

                    var pose = SampleDistortionPose(text.X, text.Y, i, charWidth, charHeight);
                    bool moving = Math.Abs(pose.OffsetX) > WindSwayChromatic.IdleEpsilon
                        || Math.Abs(pose.OffsetY) > WindSwayChromatic.IdleEpsilon
                        || Math.Abs(pose.RotationRadians) > WindSwayChromatic.IdleEpsilon;

                    if (!moving)
                    {
                        int runStart = i;
                        i++;
                        while (i < content.Length)
                        {
                            if (content[i] == '\0')
                            {
                                i++;
                                break;
                            }

                            var next = SampleDistortionPose(text.X, text.Y, i, charWidth, charHeight);
                            if (Math.Abs(next.OffsetX) > WindSwayChromatic.IdleEpsilon
                                || Math.Abs(next.OffsetY) > WindSwayChromatic.IdleEpsilon
                                || Math.Abs(next.RotationRadians) > WindSwayChromatic.IdleEpsilon)
                                break;
                            i++;
                        }

                        int runLen = i - runStart;
                        if (runLen <= 0)
                            continue;
                        string run = content.Substring(runStart, runLen);
                        double runX = MonospaceGlyphOriginX(baseX, runStart, glyphAdvance);
                        DrawTextRun(context, drawText, run, runX, baseY, fontSize, glyphAdvance, forceMonospace);
                        continue;
                    }

                    double x = MonospaceGlyphOriginX(baseX, i, glyphAdvance) + pose.OffsetX;
                    double y = baseY + pose.OffsetY;
                    string glyph = GlyphString(content[i]);

                    // Burst chromatic is velocity-only (landed letters stay clean). Wind still uses offset.
                    double chromX = pose.ChromaticX;
                    double chromY = pose.ChromaticY;
                    bool drawChromatic = chromaticEnabled && ghostAlpha > 0
                        && (windChromatic || Math.Abs(chromX) > WindSwayChromatic.IdleEpsilon
                            || Math.Abs(chromY) > WindSwayChromatic.IdleEpsilon);

                    void DrawGlyphPasses()
                    {
                        if (drawChromatic)
                        {
                            var (fdx, fdy) = WindSwayChromatic.ComputeFringe(chromX, chromY, spread);
                            (fdx, fdy) = SnapPixelFontOffset(fdx, fdy, GameFonts.UsesPixelGrid);
                            if (Math.Abs(fdx) > WindSwayChromatic.IdleEpsilon || Math.Abs(fdy) > WindSwayChromatic.IdleEpsilon)
                            {
                                DrawTintedGlyph(context, glyph, x - fdx, y - fdy,
                                    Color.FromArgb(ghostAlpha, 255, 40, 40), fontSize);
                                DrawTintedGlyph(context, glyph, x + fdx, y + fdy,
                                    Color.FromArgb(ghostAlpha, 40, 220, 255), fontSize);
                            }
                        }

                        DrawTextBlock(context, drawText, glyph, x, y, fontSize);
                    }

                    if (Math.Abs(pose.RotationRadians) > WindSwayChromatic.IdleEpsilon)
                    {
                        double cx = x + glyphAdvance * 0.5;
                        double cy = y + charHeight * 0.5;
                        using (context.PushTransform(
                                   CreateRotateAboutPointTransform(cx, cy, pose.RotationRadians)))
                        {
                            DrawGlyphPasses();
                        }
                    }
                    else
                    {
                        DrawGlyphPasses();
                    }

                    i++;
                }
            }
        }

        /// <summary>
        /// When text sits on a clickable hit region and the mouse wake is near, return a
        /// brightened/glow copy; otherwise the original element.
        /// Section headers skip proximity highlight — cyan glow shifts gold/red labels (STR/GEAR).
        /// </summary>
        private CanvasText ResolveInteractiveHighlight(
            CanvasText text,
            int length,
            double charWidth,
            double charHeight)
        {
            if (!interactiveHighlightEnabled
                || text.IsOverlay
                || windSway == null
                || interactiveCells == null
                || interactiveCells.Count == 0
                || ShouldRenderHeaderAsDistortionUnit(text.Content)
                || !InteractiveTextHighlight.TextOverlapsInteractive(text.X, text.Y, length, interactiveCells))
            {
                return text;
            }

            // Sample at the run center so one influence drives the whole label.
            int mid = Math.Max(0, length / 2);
            double influence = windSway.SampleProximityInfluence(
                text.X, text.Y, mid, charWidth, charHeight);
            if (influence <= 1e-3)
                return text;

            Color bright = InteractiveTextHighlight.ApplyBrighten(
                text.Color, influence, interactiveHighlightBrighten);
            bool allowGlow = InteractiveTextHighlight.ShouldApplyProximityGlow(text.Color);
            double glowStrength = allowGlow
                ? Math.Clamp(interactiveHighlightGlow, 0.0, 1.0) * influence
                : 0.0;

            return new CanvasText
            {
                X = text.X,
                Y = text.Y,
                Content = text.Content,
                Color = bright,
                IsOverlay = text.IsOverlay,
                HasGlow = text.HasGlow || glowStrength > 0.05,
                GlowColor = glowStrength > 0.05
                    ? InteractiveTextHighlight.GlowColorForInfluence(influence)
                    : text.GlowColor,
                GlowIntensity = text.HasGlow
                    ? Math.Max(text.GlowIntensity, glowStrength)
                    : glowStrength,
                GlowRadius = text.HasGlow ? text.GlowRadius : 2
            };
        }

        private void DrawTintedGlyph(
            DrawingContext context,
            string content,
            double x,
            double y,
            Color color,
            double fontSize)
        {
            if (CanUseGridRun(content)
                && GetGridGlyphRun(content, fontSize, ResolveGlyphAdvance(coordinateConverter.GetCharWidth(), fontSize)) is { } run)
            {
                DrawGridGlyphRun(context, run, x, y, color);
                return;
            }

            var formatted = GetCachedFormattedText(content, color, fontSize);
            context.DrawText(formatted, SnapDrawPoint(x, y));
        }

        /// <summary>Chromatic ghost of a whole run, placed on the same advances as <see cref="DrawTextRun"/>.</summary>
        private void DrawTintedRun(
            DrawingContext context,
            string content,
            double x,
            double y,
            Color color,
            double fontSize,
            double glyphAdvance,
            bool forceMonospace)
        {
            if (!forceMonospace || content.Length <= 1)
            {
                DrawTintedGlyph(context, content, x, y, color, fontSize);
                return;
            }

            for (int i = 0; i < content.Length; i++)
            {
                char ch = content[i];
                if (ch == '\0')
                    continue;
                DrawTintedGlyph(context, GlyphString(ch), MonospaceGlyphOriginX(x, i, glyphAdvance), y, color, fontSize);
            }
        }

        private void DrawTextBlock(
            DrawingContext context,
            CanvasText text,
            string content,
            double x,
            double y,
            double fontSize)
        {
            if (CanUseGridRun(content)
                && TryDrawGridTextRun(context, text, content, x, y, fontSize,
                    ResolveGlyphAdvance(coordinateConverter.GetCharWidth(), fontSize)))
                return;

            var formatted = GetCachedFormattedText(content, text.Color, fontSize);
            Point origin = SnapDrawPoint(x, y);

            if (textShadowActive && text.Color.A > 0)
            {
                double offset = Math.Max(1, Math.Round(fontSize * TextShadowOffsetPerFontSize));
                var shadowColor = Color.FromArgb((byte)(text.Color.A * TextShadowOpacity), 0, 0, 0);
                context.DrawText(GetCachedFormattedText(content, shadowColor, fontSize), new Point(origin.X + offset, origin.Y + offset));
            }

            if (text.HasGlow)
            {
                TextGlowRenderer.RenderTextWithGlow(
                    context,
                    formatted,
                    origin,
                    text.GlowColor,
                    text.GlowIntensity,
                    text.GlowRadius,
                    content,
                    coordinateConverter.GetTypeface(),
                    fontSize
                );
            }
            else
            {
                context.DrawText(formatted, origin);
            }
        }

        /// <summary>
        /// Draws a text run either as one FormattedText string (proportional/system mono)
        /// or glyph-by-glyph on the snapped cell grid (pixel fonts).
        /// </summary>
        private void DrawTextRun(
            DrawingContext context,
            CanvasText text,
            string content,
            double x,
            double y,
            double fontSize,
            double glyphAdvance,
            bool forceMonospace)
        {
            if (forceMonospace && TryDrawGridTextRun(context, text, content, x, y, fontSize, glyphAdvance))
                return;

            if (!forceMonospace || content.Length <= 1)
            {
                DrawTextBlock(context, text, content, x, y, fontSize);
                return;
            }

            for (int i = 0; i < content.Length; i++)
            {
                char ch = content[i];
                if (ch == '\0')
                    continue;
                DrawTextBlock(
                    context,
                    text,
                    GlyphString(ch),
                    MonospaceGlyphOriginX(x, i, glyphAdvance),
                    y,
                    fontSize);
            }
        }

        /// <summary>Whole-pixel draw origins keep pixel fonts crisp when UI zoom is fractional.</summary>
        private static Point SnapDrawPoint(double x, double y) =>
            new(Math.Round(x), Math.Round(y));
    }
}
