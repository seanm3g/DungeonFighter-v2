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
        private void RenderBoxes(DrawingContext context, List<CanvasBox> boxElements, bool overlayPass, bool aboveBackdrop = false)
        {
            foreach (var box in boxElements)
            {
                if (box.IsOverlay != overlayPass)
                    continue;
                if (!overlayPass && box.AboveBackdrop != aboveBackdrop)
                    continue;
                RenderBox(context, box);
            }
        }
        
        private static void RenderImages(DrawingContext context, List<CanvasImage> images, double charWidth, double charHeight, double fontSize, bool overlayPass)
        {
            if (images.Count == 0)
                return;
            if (overlayPass && !images.Exists(i => i.IsOverlay))
                return;
            // Icons are drawn at whatever size the cell grid gives them; filter so scaling stays smooth.
            // Pixel-aligned images (the travel map) are already at screen size, so they skip the costly filter.
            var smooth = new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality };
            var exact = new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None };
            var look = RPGGame.UI.Avalonia.Effects.RoomBackdropSettings.Current;
            foreach (var image in images)
            {
                if (image.IsOverlay != overlayPass)
                    continue;
                double pad = Math.Max(0, image.PaddingPixels);
                double w = image.Width * charWidth - 2 * pad;
                double h = image.Height * charHeight - 2 * pad;
                if (w <= 0 || h <= 0 || image.Source == null)
                    continue;
                double x = image.X * charWidth + pad;
                double y = image.Y * charHeight + pad;
                double dw = w;
                double dh = h;
                if (!image.FillFrame)
                {
                    double side = Math.Min(w, h);
                    x += (w - side) / 2;
                    y += (h - side) / 2;
                    dw = dh = side;
                }
                if (image.FollowsAsciiStyle && look.IsItemAscii &&image.Source is global::Avalonia.Media.Imaging.Bitmap bitmap)
                {
                    var grid = new Rect(image.X * charWidth, image.Y * charHeight, image.Width * charWidth, image.Height * charHeight);
                    context.Custom(new ItemArtAsciiDrawOperation(grid, new Rect(x, y, dw, dh), bitmap, image.SourceRect, look, charWidth, charHeight, fontSize));
                }
                else
                {
                    using (context.PushRenderOptions(image.PixelAligned ? exact : smooth))
                        context.DrawImage(image.Source, image.SourceRect, new Rect(x, y, dw, dh));
                }
                if (image.Overlay != null)
                {
                    using (context.PushTransform(Matrix.CreateTranslation(image.X * charWidth, image.Y * charHeight)))
                        image.Overlay(context);
                }
            }
        }

        /// <summary>
        /// Menu-screen inn (<see cref="RPGGame.UI.TitleScreen.MenuSceneBackdrop"/>): plain grid runs under every
        /// element, with no wind sway, click burst or interactive highlight.
        /// </summary>
        private void RenderSceneUnderlay(DrawingContext context, RPGGame.UI.TitleScreen.TitleSceneFrame scene, double charWidth, double charHeight, double opacity = 1)
        {
            if (opacity <= 0)
                return;
            using var fade = opacity < 1 ? context.PushOpacity(opacity) : (IDisposable?)null;
            foreach (var block in scene.Blocks)
                context.FillRectangle(GetCachedBrush(block.Color),
                    new Rect(block.X * charWidth, block.Y * charHeight, block.Width * charWidth, block.Height * charHeight));

            double fontSize = coordinateConverter.GetFontSize();
            double glyphAdvance = ResolveGlyphAdvance(charWidth, fontSize);
            bool forceMonospace = ShouldForceMonospaceGlyphPlacement(GameFonts.UsesPixelGrid);
            // Heavy drop shadow: a solid extrusion down-right (~a fifth of a row) plus a 1px dark outline.
            int shadowDepth = (int)Math.Max(2, Math.Round(charHeight * 0.2));
            var shadowOffsets = new List<(double X, double Y)> { (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, -1), (-1, 1) };
            for (int k = 1; k <= shadowDepth; k++)
                shadowOffsets.Add((k, k));
            foreach (var run in scene.Texts)
            {
                double x = run.X * charWidth;
                double y = run.Y * charHeight;
                if (run.Shadow)
                {
                    // Drop shadow: same glyphs, near-black, stamped at every shadow offset.
                    var shadowColor = Color.FromRgb(4, 2, 3);
                    foreach (var (ox, oy) in shadowOffsets)
                    {
                        double sx = x + ox, sy = y + oy;
                        if (!TryDrawSceneGlyphRun(context, run.Text, sx, sy, fontSize, glyphAdvance, shadowColor))
                        {
                            var shadowText = new CanvasText { X = run.X, Y = run.Y, Content = run.Text, Color = shadowColor, IgnoresCenterColumn = true };
                            DrawTextRun(context, shadowText, run.Text, sx, sy, fontSize, glyphAdvance, forceMonospace);
                        }
                    }
                }
                if (TryDrawSceneGlyphRun(context, run.Text, x, y, fontSize, glyphAdvance, run.Color))
                    continue;
                var text = new CanvasText { X = run.X, Y = run.Y, Content = run.Text, Color = run.Color, IgnoresCenterColumn = true };
                DrawTextRun(context, text, run.Text, x, y, fontSize, glyphAdvance, forceMonospace);
            }
        }

        private void RenderBackdrop(DrawingContext context, CanvasBackdrop backdrop, double charWidth, double charHeight)
        {
            double inset = Math.Max(0, backdrop.InsetPixels);
            var dest = new Rect(
                backdrop.X * charWidth + inset,
                backdrop.Y * charHeight + inset,
                backdrop.Width * charWidth - 2 * inset,
                backdrop.Height * charHeight - 2 * inset);
            if (dest.Width <= 0 || dest.Height <= 0 || backdrop.Source == null || backdrop.Source.Width <= 0 || backdrop.Source.Height <= 0)
                return;

            // Skia draw op: cover crop, color filters, blur and blend mode (Ascii style: glyphs on the grid cells).
            var grid = new Rect(backdrop.X * charWidth, backdrop.Y * charHeight, backdrop.Width * charWidth, backdrop.Height * charHeight);
            double fadeCell = backdrop.FadeHorizontal ? charWidth : charHeight;
            (double, double)? fade = backdrop.HasFade
                ? (backdrop.FadeStart * fadeCell, backdrop.FadeEnd * fadeCell)
                : null;
            context.Custom(new RoomBackdropDrawOperation(dest, backdrop.Source, backdrop.Look, grid, charWidth, charHeight, coordinateConverter.GetFontSize(), backdrop.Opacity, fade, backdrop.FadeHorizontal));
        }

        private void RenderBox(DrawingContext context, CanvasBox box)
        {
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            
            double x = (box.X - box.OutsetLeftCells) * charWidth;
            double y = box.Y * charHeight;
            double width = (box.Width + box.OutsetLeftCells + box.OutsetRightCells) * charWidth;
            double height = box.Height * charHeight;

            // Opaque fill first so panel lines behind the box are hidden; border draws on top.
            if (box.BackgroundColor != Colors.Transparent)
            {
                double b = System.Math.Max(0, box.OpaqueBackgroundBleedDevicePixels);
                var fillRect = b > 0
                    ? new Rect(x - b, y - b, width + 2 * b, height + 2 * b)
                    : new Rect(x, y, width, height);
                context.FillRectangle(new SolidColorBrush(box.BackgroundColor), fillRect);
            }

            double penThickness = System.Math.Max(1, box.BorderThicknessPixels);
            var pen = new Pen(new SolidColorBrush(box.BorderColor), penThickness);
            context.DrawRectangle(null, pen, InsetRectForStroke(x, y, width, height, penThickness));
        }
        
        private void RenderProgressBars(DrawingContext context, List<CanvasProgressBar> progressBars)
        {
            foreach (var progressBar in progressBars)
            {
                RenderProgressBar(context, progressBar);
            }
        }
        
        private void RenderProgressBar(DrawingContext context, CanvasProgressBar progressBar)
        {
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            
            double x = progressBar.X * charWidth;
            double y = progressBar.Y * charHeight + (progressBar.VerticalOffsetScale * charHeight);
            double width = progressBar.Width * charWidth;
            double height = charHeight * progressBar.HeightScale;

            // Background
            context.FillRectangle(new SolidColorBrush(progressBar.BackgroundColor), new Rect(x, y, width, height));

            // Calculate current health from progress
            int currentHealth = (int)(progressBar.Progress * progressBar.MaxHealth);
            
            // Render damage delta overlay (default white; DoT chunks use poison/burn/bleed colors from builder)
            if (progressBar.PreviousHealth.HasValue && progressBar.DamageDeltaStartTime.HasValue)
            {
                int previousHealth = progressBar.PreviousHealth.Value;
                int damageDelta = previousHealth - currentHealth;
                
                if (damageDelta > 0)
                {
                    // Calculate elapsed time since damage
                    var elapsed = System.DateTime.Now - progressBar.DamageDeltaStartTime.Value;
                    double solidDuration = 1.0; // Stay solid for 1 second
                    double fadeDuration = 2.0; // Total duration: 1 second solid + 1 second fade = 2 seconds
                    
                    if (elapsed.TotalSeconds < fadeDuration)
                    {
                        double alpha;
                        if (elapsed.TotalSeconds < solidDuration)
                        {
                            // Stay at full opacity for 1 second
                            alpha = 1.0;
                        }
                        else
                        {
                            // Fade from 1.0 to 0.0 over the next 1 second
                            double fadeProgress = (elapsed.TotalSeconds - solidDuration) / (fadeDuration - solidDuration);
                            alpha = 1.0 - fadeProgress;
                            alpha = System.Math.Max(0.0, System.Math.Min(1.0, alpha));
                        }
                        
                        // Calculate the position and width of the damage delta overlay
                        // The delta starts at the current health position and extends to previous health
                        double previousProgress = (double)previousHealth / progressBar.MaxHealth;
                        double currentProgress = progressBar.Progress;
                        
                        // Delta overlay starts at current health and extends to previous health
                        double deltaStartX = x + (width * currentProgress);
                        double deltaWidth = width * (previousProgress - currentProgress);
                        
                        if (deltaWidth > 0)
                        {
                            var segs = progressBar.DamageDeltaSegments;
                            int segSum = 0;
                            if (segs != null)
                            {
                                for (int i = 0; i < segs.Count; i++)
                                    segSum += segs[i].Amount;
                            }

                            if (segs != null && segs.Count > 0 && segSum == damageDelta)
                            {
                                double cursorX = deltaStartX;
                                double maxW = progressBar.MaxHealth > 0 ? width / progressBar.MaxHealth : 0;
                                for (int i = 0; i < segs.Count; i++)
                                {
                                    var seg = segs[i];
                                    double segW = maxW * seg.Amount;
                                    if (segW <= 0)
                                        continue;
                                    var brushColor = Color.FromArgb(
                                        (byte)(255 * alpha),
                                        seg.Color.R,
                                        seg.Color.G,
                                        seg.Color.B);
                                    context.FillRectangle(new SolidColorBrush(brushColor), new Rect(cursorX, y, segW, height));
                                    cursorX += segW;
                                }
                            }
                            else
                            {
                                // Default: single white delta (normal damage or unknown composition / mismatch)
                                var defaultDeltaColor = Color.FromArgb(
                                    (byte)(255 * alpha),
                                    Colors.White.R,
                                    Colors.White.G,
                                    Colors.White.B
                                );
                                context.FillRectangle(new SolidColorBrush(defaultDeltaColor), new Rect(deltaStartX, y, deltaWidth, height));
                            }
                        }
                    }
                }
            }

            // Progress (current health)
            double progressWidth = width * progressBar.Progress;
            context.FillRectangle(new SolidColorBrush(progressBar.ForegroundColor), new Rect(x, y, progressWidth, height));

            // Pack body dividers sit inside the fill so they do not paint over the white border.
            const double barPenThickness = 1;
            if (progressBar.DividerFractions != null)
            {
                var dividerBrush = new SolidColorBrush(Colors.Black);
                double dividerY = y + barPenThickness;
                double dividerHeight = System.Math.Max(0, height - 2 * barPenThickness);
                foreach (double fraction in progressBar.DividerFractions)
                {
                    if (fraction <= 0 || fraction >= 1)
                        continue;
                    double dividerX = x + (width * fraction);
                    context.FillRectangle(dividerBrush, new Rect(dividerX, dividerY, 1, dividerHeight));
                }
            }

            // Border (drawn last so edges stay clean over fill and dividers)
            var pen = new Pen(new SolidColorBrush(progressBar.BorderColor), barPenThickness);
            context.DrawRectangle(null, pen, InsetRectForStroke(x, y, width, height, barPenThickness));
        }

        private void RenderSegmentedBars(DrawingContext context, List<CanvasSegmentedBar> segmentedBars)
        {
            foreach (var bar in segmentedBars)
                RenderSegmentedBar(context, bar);
        }

        private void RenderSegmentedBar(DrawingContext context, CanvasSegmentedBar bar)
        {
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();

            double x = bar.X * charWidth;
            double y = bar.Y * charHeight + (bar.VerticalOffsetScale * charHeight);
            double width = bar.Width * charWidth;
            double height = charHeight * bar.HeightScale;
            int totalFaces = bar.TotalFaces > 0 ? bar.TotalFaces : 20;
            double faceWidth = width / totalFaces;

            double cursorX = x;
            for (int i = 0; i < bar.Segments.Count; i++)
            {
                var segment = bar.Segments[i];
                if (segment.FaceCount <= 0)
                    continue;

                var segmentColor = bar.SegmentHighlight?.Invoke(i, segment.Color) ?? segment.Color;
                double segWidth = faceWidth * segment.FaceCount;
                context.FillRectangle(new SolidColorBrush(segmentColor), new Rect(cursorX, y, segWidth, height));

                if (i < bar.Segments.Count - 1)
                {
                    double dividerX = cursorX + segWidth;
                    context.FillRectangle(new SolidColorBrush(bar.DividerColor), new Rect(dividerX, y, 1, height));
                }

                cursorX += segWidth;
            }

            const double barPenThickness = 1;
            var pen = new Pen(new SolidColorBrush(bar.BorderColor), barPenThickness);
            context.DrawRectangle(null, pen, InsetRectForStroke(x, y, width, height, barPenThickness));

            int? rollMarker = bar.RollMarkerRoll?.Invoke();
            if (rollMarker.HasValue && rollMarker.Value >= 1 && rollMarker.Value <= totalFaces)
                RenderRollCaret(context, x, y, width, height, totalFaces, rollMarker.Value, bar.RollMarkerBelow);
        }

        /// <summary>
        /// Pixel caret centered on the rolled d20 face: above the bar pointing down, or below it pointing up when
        /// <paramref name="below"/> (the top bar of a pair, so both carets face the space between the bars).
        /// </summary>
        private static void RenderRollCaret(
            DrawingContext context,
            double barLeftX,
            double barTopY,
            double barWidthPx,
            double barHeightPx,
            int totalFaces,
            int roll,
            bool below)
        {
            double faceWidth = barWidthPx / totalFaces;
            double centerX = barLeftX + (roll - 0.5) * faceWidth;
            double tipY = below ? barTopY + barHeightPx : barTopY;
            double caretHeight = System.Math.Clamp(barHeightPx * 0.85, 3, 6);
            double baseY = below ? tipY + caretHeight : tipY - caretHeight;
            double halfWidth = System.Math.Clamp(faceWidth * 0.22, 2, 4);

            var geometry = new StreamGeometry();
            using (var figure = geometry.Open())
            {
                figure.BeginFigure(new Point(centerX, tipY), true);
                figure.LineTo(new Point(centerX - halfWidth, baseY));
                figure.LineTo(new Point(centerX + halfWidth, baseY));
                figure.EndFigure(true);
            }

            context.DrawGeometry(
                new SolidColorBrush(AsciiArtAssets.Colors.Gold),
                null,
                geometry);
        }

        /// <summary>
        /// Shrinks the logical rect by half the pen thickness on each side so the stroke stays inside pixel bounds.
        /// </summary>
        private static Rect InsetRectForStroke(double x, double y, double width, double height, double penThickness)
        {
            double half = penThickness / 2.0;
            double w = System.Math.Max(0, width - 2 * half);
            double h = System.Math.Max(0, height - 2 * half);
            return new Rect(x + half, y + half, w, h);
        }
    }
}
