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
        private (double OffsetX, double OffsetY) SampleDistortionOffset(
            int gridX,
            int gridY,
            int glyphIndex,
            double charWidth,
            double charHeight)
        {
            var pose = SampleDistortionPose(gridX, gridY, glyphIndex, charWidth, charHeight);
            return (pose.OffsetX, pose.OffsetY);
        }

        private DistortionPose SampleDistortionPose(
            int gridX,
            int gridY,
            int glyphIndex,
            double charWidth,
            double charHeight)
        {
            double ox = 0;
            double oy = 0;
            double rot = 0;
            double chromX = 0;
            double chromY = 0;

            if (windSway != null && ShouldSampleWind(gridX))
            {
                var (wx, wy) = windSway.SampleOffset(gridX, gridY, glyphIndex, charWidth, charHeight);
                ox += wx;
                oy += wy;
                // Wind chromatic still follows sway offset.
                chromX += wx;
                chromY += wy;
            }

            if (clickBurst != null && burstFrameActive && (burstFrameConfig?.Enabled ?? true))
            {
                var burst = clickBurst.Sample(gridX, gridY, glyphIndex, charWidth, charHeight);
                ox += burst.OffsetX;
                oy += burst.OffsetY;
                rot += burst.RotationRadians;
                // Burst chromatic is velocity-only — landed scatter stays a clean letter.
                double velScale = Math.Max(0, burstFrameConfig?.ChromaticVelocitySeconds ?? 0);
                chromX += burst.VelocityX * velScale;
                chromY += burst.VelocityY * velScale;
            }

            if (emphasisPulse != null && pulseFrameActive && (pulseFrameConfig?.Enabled ?? true))
            {
                var pulse = emphasisPulse.Sample(gridX, gridY, glyphIndex, charWidth, charHeight);
                ox += pulse.OffsetX;
                oy += pulse.OffsetY;
                double pulseScale = Math.Max(0, pulseFrameConfig?.ChromaticVelocitySeconds ?? 0);
                chromX += pulse.VelocityX * pulseScale;
                chromY += pulse.VelocityY * pulseScale;
            }

            bool pixelGrid = GameFonts.UsesPixelGrid;
            (ox, oy) = SnapPixelFontOffset(ox, oy, pixelGrid);
            (chromX, chromY) = SnapPixelFontOffset(chromX, chromY, pixelGrid);

            return new DistortionPose(ox, oy, rot, chromX, chromY);
        }

        private readonly struct DistortionPose
        {
            public DistortionPose(double offsetX, double offsetY, double rotationRadians, double chromaticX, double chromaticY)
            {
                OffsetX = offsetX;
                OffsetY = offsetY;
                RotationRadians = rotationRadians;
                ChromaticX = chromaticX;
                ChromaticY = chromaticY;
            }

            public double OffsetX { get; }
            public double OffsetY { get; }
            public double RotationRadians { get; }
            public double ChromaticX { get; }
            public double ChromaticY { get; }
        }

        private bool MayAffectDistortedText(int gridX, int gridY, int length, double charWidth, double charHeight)
        {
            if (clickBurst != null && clickBurst.MayAffectText(gridX, gridY, length, charWidth, charHeight))
                return true;

            if (emphasisPulse != null && emphasisPulse.MayAffectText(gridX, gridY, length, charWidth, charHeight))
                return true;

            if (windSway != null && ShouldSampleWind(gridX)
                && windSway.MayAffectText(gridX, gridY, length, charWidth, charHeight))
            {
                return true;
            }

            return false;
        }

        private bool ShouldSampleWind(int gridX)
        {
            // Use BeginFrame snapshot — avoids locked IsActive/Config per text element.
            if (!windFrameActive || windSway == null)
                return false;
            var cfg = windFrameConfig ?? windSway.FrameConfig;
            if (!cfg.Enabled)
                return false;
            if (!cfg.SidePanelsOnly)
                return true;
            return IsInSidePanel(gridX);
        }

        /// <summary>
        /// Panel section titles must sway as one string; per-glyph offset makes the prefix run into the label space.
        /// </summary>
        internal static bool ShouldRenderHeaderAsDistortionUnit(string content)
        {
            if (string.IsNullOrEmpty(content))
                return false;

            if (content.StartsWith(AsciiArtAssets.UIText.HeaderPrefix + " ", StringComparison.Ordinal))
                return true;

            // Left panel: ====  LABEL  ====
            return content.StartsWith("====  ", StringComparison.Ordinal);
        }

        private void RenderDistortedHeaderLine(
            DrawingContext context,
            CanvasText text,
            string content,
            double charWidth,
            double charHeight,
            double fontSize)
        {
            var pose = SampleDistortionPose(text.X, text.Y, 0, charWidth, charHeight);
            double baseX = (text.X + text.NudgeCellsX) * charWidth;
            double baseY = (text.Y + text.NudgeCellsY) * charHeight;
            bool moving = Math.Abs(pose.OffsetX) > WindSwayChromatic.IdleEpsilon
                || Math.Abs(pose.OffsetY) > WindSwayChromatic.IdleEpsilon
                || Math.Abs(pose.RotationRadians) > WindSwayChromatic.IdleEpsilon;

            bool forceMonospace = ShouldForceMonospaceGlyphPlacement(GameFonts.UsesPixelGrid);
            double glyphAdvance = ResolveGlyphAdvance(charWidth, fontSize);

            // Stay on the same idle advances when the wake AABB is entered but offset is still 0;
            // DrawTextBlock(FormattedText) would tighten kerning vs DrawTextRun(forceMonospace).
            if (!moving)
            {
                DrawTextRun(context, text, content, baseX, baseY, fontSize, glyphAdvance, forceMonospace);
                return;
            }

            var cfg = windFrameConfig ?? windSway?.FrameConfig ?? FallbackWindConfig;
            bool chromaticEnabled = cfg.ChromaticAberrationEnabled;
            double spread = cfg.ChromaticSpreadFraction;
            byte ghostAlpha = WindSwayChromatic.OpacityToAlpha(cfg.ChromaticOpacity);

            double x = baseX + pose.OffsetX;
            double y = baseY + pose.OffsetY;

            void DrawHeaderPasses()
            {
                if (chromaticEnabled && ghostAlpha > 0)
                {
                    var (fdx, fdy) = WindSwayChromatic.ComputeFringe(pose.ChromaticX, pose.ChromaticY, spread);
                    (fdx, fdy) = SnapPixelFontOffset(fdx, fdy, GameFonts.UsesPixelGrid);
                    if (Math.Abs(fdx) > WindSwayChromatic.IdleEpsilon || Math.Abs(fdy) > WindSwayChromatic.IdleEpsilon)
                    {
                        DrawTintedRun(context, content, x - fdx, y - fdy,
                            Color.FromArgb(ghostAlpha, 255, 40, 40), fontSize, glyphAdvance, forceMonospace);
                        DrawTintedRun(context, content, x + fdx, y + fdy,
                            Color.FromArgb(ghostAlpha, 40, 220, 255), fontSize, glyphAdvance, forceMonospace);
                    }
                }

                // Same grid advances as the idle path: one FormattedText would re-kern the
                // ═══ fallback glyphs and the header would snap wider/narrower each frame.
                DrawTextRun(context, text, content, x, y, fontSize, glyphAdvance, forceMonospace);
            }

            if (Math.Abs(pose.RotationRadians) > WindSwayChromatic.IdleEpsilon)
            {
                double cx = x + content.Length * glyphAdvance * 0.5;
                double cy = y + charHeight * 0.5;
                using (context.PushTransform(
                           CreateRotateAboutPointTransform(cx, cy, pose.RotationRadians)))
                {
                    DrawHeaderPasses();
                }
            }
            else
            {
                DrawHeaderPasses();
            }
        }

        private bool ShouldApplyDistortion(CanvasText text)
        {
            if (IsInventoryCenterColumn(text.X, text.Y))
                return false;
            bool burst = burstFrameActive && (burstFrameConfig?.Enabled ?? true);
            bool pulse = pulseFrameActive && (pulseFrameConfig?.Enabled ?? true);
            return DistortionAppliesToBodyText(
                text.IsOverlay,
                burst,
                pulse,
                ShouldSampleWind(text.X));
        }

        /// <summary>
        /// Body text (not overlay) uses per-glyph distortion when click-burst, emphasis pulse,
        /// or wind applies. Pulse is independent of wind so F7 SLAM still shoves neighbors
        /// while the rest of the sentence is typing.
        /// </summary>
        internal static bool DistortionAppliesToBodyText(
            bool isOverlay,
            bool burstActive,
            bool pulseActive,
            bool windApplies)
        {
            if (isOverlay)
                return false;
            return burstActive || pulseActive || windApplies;
        }

        /// <summary>
        /// Rotate about an arbitrary point under Avalonia row-vector composition (<c>p' = p * M</c>).
        /// Must be <c>T(-C) * R * T(C)</c> — the column-vector order <c>T(C) * R * T(-C)</c> spins around world (0,0).
        /// </summary>
        internal static Matrix CreateRotateAboutPointTransform(
            double centerX,
            double centerY,
            double rotationRadians)
            => Matrix.CreateTranslation(-centerX, -centerY)
               * Matrix.CreateRotation(rotationRadians)
               * Matrix.CreateTranslation(centerX, centerY);
    }
}
