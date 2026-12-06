using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;
using RPGGame.UI.ColorSystem;
using RPGGame.UI.Avalonia.Canvas;
using RPGGame.UI.Avalonia.Effects;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia
{

    public partial class GameCanvasControl
    {
        private long _lastPaintTimestamp;

        public override void Render(DrawingContext context)
        {
            long paintStart = Canvas.FrameTimingLog.Now();
            if (Canvas.FrameTimingLog.Enabled && !IsAuxiliaryLayoutCanvas)
            {
                if (_lastPaintTimestamp != 0)
                    Canvas.FrameTimingLog.Add("paintGap", Canvas.FrameTimingLog.MsSince(_lastPaintTimestamp));
                _lastPaintTimestamp = paintStart;
            }
            try { RenderCore(context); }
            finally
            {
                if (Canvas.FrameTimingLog.Enabled)
                    Canvas.FrameTimingLog.Add(IsAuxiliaryLayoutCanvas ? "paintAux" : "paint", Canvas.FrameTimingLog.MsSince(paintStart));
            }
        }

        private void RenderCore(DrawingContext context)
        {
            // Update effective visible width before rendering (bounds are now available)
            if (!IsAuxiliaryLayoutCanvas)
                UpdateEffectiveVisibleWidth();

            Color clear = ClearBackgroundColor.A == 0 ? Colors.Black : ClearBackgroundColor;
            context.FillRectangle(new SolidColorBrush(clear), new Rect(0, 0, Bounds.Width, Bounds.Height));

            Size content = GetContentPixelSize();
            Point origin = GetContentOriginOffset();

            // Don't call base.Render() to prevent any default Control rendering
            renderer.SetInteractiveHitRegions(InteractiveHitRegionsProvider?.Invoke());
            var textElements = elementManager.TextElements.ToList();
            var location = new LocationCrossfade.Location(
                MenuSceneProvider?.Invoke() ?? RPGGame.UI.TitleScreen.MenuScene.None, BackdropProvider?.Invoke());
            var (incomingOpacity, outgoingOpacity) = locationFade.Update(location);
            var outgoing = locationFade.Outgoing;

            // Title screen hands its whole frame over as one scene (thousands of runs) instead of canvas elements.
            var sceneUnderlay = TitleScene ?? menuScene.BuildFrame(GridWidth, GridHeight, textElements, location.Scene);
            var outgoingSceneUnderlay = outgoing.Scene != location.Scene
                ? menuScene.BuildFrame(GridWidth, GridHeight, textElements, outgoing.Scene)
                : null;
            var backdrop = location.Backdrop;
            if (backdrop != null)
                backdrop.Opacity = incomingOpacity;
            var outgoingBackdrop = outgoing.Backdrop != null && !ReferenceEquals(outgoing.Backdrop.Source, backdrop?.Source)
                ? outgoing.Backdrop
                : null;
            if (outgoingBackdrop != null)
                outgoingBackdrop.Opacity = outgoingOpacity;
            // Ascii room plates with light rays animate too, so they share the scene repaint timer.
            bool backdropAnimates = backdrop?.Look?.AnimatesLightRays() == true || outgoingBackdrop?.Look?.AnimatesLightRays() == true;
            UpdateMenuSceneTimer(sceneUnderlay != null || locationFade.IsActive || backdropAnimates);
            using (context.PushTransform(Matrix.CreateTranslation(origin.X, origin.Y)))
            {
                renderer.Render(
                    context,
                    content.Width,
                    content.Height,
                    textElements,
                    elementManager.BoxElements.ToList(),
                    elementManager.ProgressBars.ToList(),
                    elementManager.SegmentedBars.ToList(),
                    Colors.Transparent,
                    fillBackground: false,
                    images: elementManager.Images.ToList(),
                    backdrop: backdrop,
                    sceneUnderlay: sceneUnderlay,
                    sceneUnderlayOpacity: locationFade.IsActive ? incomingOpacity : 1,
                    outgoingBackdrop: outgoingBackdrop,
                    outgoingSceneUnderlay: outgoingSceneUnderlay,
                    outgoingSceneUnderlayOpacity: outgoingOpacity);

                if (!IsAuxiliaryLayoutCanvas)
                    CombatTurnSpotlight.Paint(context, content.Width, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(),
                        elementManager.ProgressBars.Where(b => b.IsHealthBar));
                DrawConnectorLines(context);
                if (!IsAuxiliaryLayoutCanvas)
                    ComboTension.Paint(context, content.Width, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight());
                DrawWakeRadiusDebugOverlay(context);
                if (!IsAuxiliaryLayoutCanvas)
                    CombatTurnBanner.Paint(context, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(), coordinateConverter.GetFontSize());
                if (!IsAuxiliaryLayoutCanvas)
                    DamageCalcPopupPainter.Paint(context, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(), coordinateConverter.GetFontSize());
                if (!IsAuxiliaryLayoutCanvas)
                    LootRevealPopupPainter.Paint(context, content.Width, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(), coordinateConverter.GetFontSize());
                if (!IsAuxiliaryLayoutCanvas)
                    CombatTransitionWipe.Paint(context, content.Height, coordinateConverter.GetCharWidth());
                if (!IsAuxiliaryLayoutCanvas)
                    TutorialCoachPopup.Paint(context, content.Width, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(), coordinateConverter.GetFontSize());
                if (!IsAuxiliaryLayoutCanvas)
                    CombatEscapeMenu.Paint(context, content.Width, content.Height,
                        coordinateConverter.GetCharWidth(), coordinateConverter.GetCharHeight(), coordinateConverter.GetFontSize());
            }
        }

        private void DrawConnectorLines(DrawingContext context)
        {
            var lines = elementManager.Lines;
            if (lines.Count == 0)
                return;
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            // Lines paint after the whole canvas pass, so keep them out of hover tooltip frames (overlay boxes):
            // the combat board's stacked option borders otherwise struck through an enemy status tooltip.
            Geometry? clip = null;
            foreach (var box in elementManager.BoxElements)
            {
                if (!box.IsOverlay || box.Width <= 0 || box.Height <= 0)
                    continue;
                var rect = new RectangleGeometry(new Rect(
                    (box.X - box.OutsetLeftCells) * charWidth, box.Y * charHeight,
                    (box.Width + box.OutsetLeftCells + box.OutsetRightCells) * charWidth, box.Height * charHeight));
                clip = new CombinedGeometry(GeometryCombineMode.Exclude,
                    clip ?? new RectangleGeometry(new Rect(0, 0, Math.Max(1, Bounds.Width), Math.Max(1, Bounds.Height))), rect);
            }
            using (clip != null ? context.PushGeometryClip(clip) : (IDisposable?)null)
            {
                foreach (var line in lines.ToList())
                {
                    var pen = new Pen(new SolidColorBrush(line.Color), line.ThicknessPixels);
                    context.DrawLine(pen,
                        new Point(line.X1 * charWidth, line.Y1 * charHeight),
                        new Point(line.X2 * charWidth, line.Y2 * charHeight));
                }
            }
        }

        /// <summary>Adds a connector line between grid points (fractional cells allowed).</summary>
        public void AddLine(double x1, double y1, double x2, double y2, Color color, double thicknessPixels = 1.5)
        {
            elementManager.AddLine(new CanvasLine { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Color = color, ThicknessPixels = thicknessPixels });
        }

        public void ClearLinesInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearLinesInArea(startX, startY, width, height);
        }

        private void DrawWakeRadiusDebugOverlay(DrawingContext context)
        {
            if (!windSwayField.ShowWakeRadiusDebug)
                return;

            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            if (!windSwayField.TryGetWakeDebugEllipse(
                    charWidth, charHeight,
                    out double cx, out double cy, out double rx, out double ry, out double rotationRadians))
                return;

            var pen = new Pen(new SolidColorBrush(Color.FromArgb(200, 80, 220, 255)), 1.5);
            // Avalonia matrices are row-vector (p' = p * M): rotate about local origin, then translate to cursor.
            // Translation * Rotation would spin the oval around world (0,0) as facing changes.
            using (context.PushTransform(CreateWakeDebugTransform(cx, cy, rotationRadians)))
            {
                context.DrawEllipse(null, pen, new Point(0, 0), rx, ry);
            }

            // Crosshair at cursor for size reference.
            var cross = new Pen(new SolidColorBrush(Color.FromArgb(180, 255, 200, 80)), 1);
            context.DrawLine(cross, new Point(cx - 6, cy), new Point(cx + 6, cy));
            context.DrawLine(cross, new Point(cx, cy - 6), new Point(cx, cy + 6));
        }

        /// <summary>
        /// Local→world transform for the wake debug oval: rotate about (0,0), then place at the cursor.
        /// Avalonia uses row-vector composition (<c>p' = p * M</c>), so rotation must be left of translation.
        /// </summary>
        internal static Matrix CreateWakeDebugTransform(double centerX, double centerY, double rotationRadians)
            => Matrix.CreateRotation(rotationRadians) * Matrix.CreateTranslation(centerX, centerY);

        // Public methods for adding elements
        public void Clear()
        {
            elementManager.Clear();
            TitleScene = null;
        }

        /// <summary>
        /// Full-screen procedural title frame painted under all elements on the fast scene path
        /// (<see cref="RPGGame.UI.TitleScreen.TitleSceneBuilder"/>). Cleared by <see cref="Clear"/>. UI thread only.
        /// </summary>
        public RPGGame.UI.TitleScreen.TitleSceneFrame? TitleScene { get; set; }

        /// <summary>
        /// Picture drawn behind the text each frame (the dungeon room's environment plate); null = none.
        /// Asked at paint time so every render path, reactive or imperative, shows the same backdrop.
        /// </summary>
        public Func<CanvasBackdrop?>? BackdropProvider { get; set; }

        /// <summary>
        /// Which animated inn scene the current screen shows behind it (screens outside a run).
        /// Asked at paint time; the scene keeps repainting itself until a paint finds <see cref="RPGGame.UI.TitleScreen.MenuScene.None"/>
        /// (and while a location change is still crossfading, <see cref="LocationCrossfade"/>).
        /// </summary>
        public Func<RPGGame.UI.TitleScreen.MenuScene>? MenuSceneProvider { get; set; }

        private void UpdateMenuSceneTimer(bool shown)
        {
            if (!shown)
            {
                menuSceneTimer?.Stop();
                return;
            }

            if (menuSceneTimer == null)
            {
                menuSceneTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(RPGGame.UI.TitleScreen.MenuSceneBackdrop.FrameIntervalMs)
                };
                menuSceneTimer.Tick += (_, _) => InvalidateVisual();
            }
            if (!menuSceneTimer.IsEnabled)
                menuSceneTimer.Start();
        }
    }
}
