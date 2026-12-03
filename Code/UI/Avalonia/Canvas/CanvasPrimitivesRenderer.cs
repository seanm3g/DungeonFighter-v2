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

    /// <summary>
    /// Low-level drawing of canvas primitives (boxes, progress bars, text) to a <see cref="DrawingContext"/>.
    /// Distinct from <see cref="RPGGame.UI.Avalonia.Renderers.CanvasRenderer"/>, which orchestrates full-screen game UI.
    /// </summary>
    public partial class CanvasPrimitivesRenderer
    {
        private readonly CanvasCoordinateConverter coordinateConverter;
        private WindSwayField? windSway;
        private TextClickBurstField? clickBurst;
        private TextEmphasisPulseField? emphasisPulse;
        private TextEmphasisExplosionPlayer? explosionPlayer;
        private HashSet<long>? interactiveCells;
        private int _interactiveCellsFingerprint = int.MinValue;
        private double interactiveHighlightBrighten = 0.55;
        private double interactiveHighlightGlow = 0.40;
        private bool interactiveHighlightEnabled;
        /// <summary>True for the current paint while <see cref="WindSwayField.BeginFrame"/> succeeded.</summary>
        private bool windFrameActive;
        /// <summary>True for the current paint while <see cref="TextClickBurstField.BeginFrame"/> succeeded.</summary>
        private bool burstFrameActive;
        /// <summary>True for the current paint while <see cref="TextEmphasisPulseField.BeginFrame"/> succeeded.</summary>
        private bool pulseFrameActive;
        private WindSwayConfig? windFrameConfig;
        private TextClickBurstConfig? burstFrameConfig;
        private TextEmphasisPulseConfig? pulseFrameConfig;
        /// <summary>True while <see cref="RenderText(DrawingContext, CanvasText)"/> paints text that takes a drop shadow.</summary>
        private bool textShadowActive;
        private const double TextShadowOpacity = 0.55;
        private const double TextShadowOffsetPerFontSize = 0.06;

        // Per-paint FormattedText / brush reuse (cleared at Render start).
        private readonly Dictionary<(string Text, uint ColorArgb, double FontSize), FormattedText> _formattedTextCache = new();
        private readonly Dictionary<uint, SolidColorBrush> _brushCache = new();
        private double _cachedFontSize = -1;
        private double _cachedCenterFontScale = -1;
        private Typeface? _cachedTypeface;

        /// <summary>Avoid per-glyph <c>char.ToString()</c> allocations on the distortion paint path.</summary>
        private static readonly string[] AsciiGlyphStrings = CreateAsciiGlyphStrings();
        private static readonly WindSwayConfig FallbackWindConfig = new();

        public CanvasPrimitivesRenderer(CanvasCoordinateConverter coordinateConverter)
        {
            this.coordinateConverter = coordinateConverter ?? throw new ArgumentNullException(nameof(coordinateConverter));
        }

        /// <summary>Optional mouse-driven wind field for per-glyph side-panel sway.</summary>
        public void SetWindSwayField(WindSwayField? field) => windSway = field;

        /// <summary>Optional click-charge explode/reform field (any non-overlay text).</summary>
        public void SetClickBurstField(TextClickBurstField? field) => clickBurst = field;

        /// <summary>Optional F7 DistortionPulse neighbor-push field.</summary>
        public void SetEmphasisPulseField(TextEmphasisPulseField? field) => emphasisPulse = field;

        /// <summary>Optional DistortionPulse explosion GIF (letter-masked overlay on body text).</summary>
        public void SetEmphasisExplosionPlayer(TextEmphasisExplosionPlayer? player) => explosionPlayer = player;

        /// <summary>
        /// Clickable hit regions used to brighten interactive text when the mouse wake is near.
        /// Pass null/empty to disable for this paint.
        /// Rebuilds the cell set only when the region fingerprint changes.
        /// </summary>
        public void SetInteractiveHitRegions(IReadOnlyList<ClickableElement>? elements)
        {
            int fingerprint = InteractiveTextHighlight.FingerprintClickableRegions(elements);
            if (interactiveCells == null || fingerprint != _interactiveCellsFingerprint)
            {
                interactiveCells = InteractiveTextHighlight.BuildInteractiveCells(elements);
                _interactiveCellsFingerprint = fingerprint;
            }

            // Prefer paint-frame config when available; otherwise read live (pre-BeginFrame).
            var cfg = windFrameConfig ?? windSway?.Config;
            interactiveHighlightEnabled = cfg?.InteractiveHighlightEnabled ?? true;
            interactiveHighlightBrighten = cfg?.InteractiveHighlightBrighten ?? 0.55;
            interactiveHighlightGlow = cfg?.InteractiveHighlightGlow ?? 0.40;
        }
        
        /// <summary>
        /// Renders all canvas elements to the drawing context.
        /// Non-overlay boxes and text render first; overlay boxes/text render last so hover tooltips'
        /// opaque fills sit above center-panel narrative but below tooltip copy.
        /// </summary>
        public void Render(
            DrawingContext context,
            double boundsWidth,
            double boundsHeight,
            List<CanvasText> textElements,
            List<CanvasBox> boxElements,
            List<CanvasProgressBar> progressBars,
            List<CanvasSegmentedBar> segmentedBars,
            Color clearBackground = default,
            bool fillBackground = true,
            List<CanvasImage>? images = null,
            CanvasBackdrop? backdrop = null,
            RPGGame.UI.TitleScreen.TitleSceneFrame? sceneUnderlay = null,
            double sceneUnderlayOpacity = 1,
            CanvasBackdrop? outgoingBackdrop = null,
            RPGGame.UI.TitleScreen.TitleSceneFrame? outgoingSceneUnderlay = null,
            double outgoingSceneUnderlayOpacity = 0)
        {
            // default(Color) / transparent → solid black (normal game backdrop)
            if (fillBackground)
            {
                if (clearBackground.A == 0)
                    clearBackground = Colors.Black;

                // Clear the canvas
                context.FillRectangle(GetCachedBrush(clearBackground), new Rect(0, 0, boundsWidth, boundsHeight));
            }

            ClearDrawCachesIfFontChanged();
            PrepareGridGlyphs();

            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            windFrameActive = windSway != null && windSway.BeginFrame(charWidth, charHeight);
            windFrameConfig = windFrameActive ? windSway!.FrameConfig : null;
            burstFrameActive = clickBurst != null && clickBurst.BeginFrame(charWidth, charHeight);
            burstFrameConfig = burstFrameActive ? clickBurst!.FrameConfig : null;
            pulseFrameActive = emphasisPulse != null && emphasisPulse.BeginFrame(charWidth, charHeight);
            pulseFrameConfig = pulseFrameActive ? emphasisPulse!.FrameConfig : null;

            // Refresh highlight knobs from frame snapshot once BeginFrame has run.
            if (windFrameConfig != null)
            {
                interactiveHighlightEnabled = windFrameConfig.InteractiveHighlightEnabled;
                interactiveHighlightBrighten = windFrameConfig.InteractiveHighlightBrighten;
                interactiveHighlightGlow = windFrameConfig.InteractiveHighlightGlow;
            }

            try
            {
                // Location crossfade (LocationCrossfade): the outgoing picture goes under the incoming one in each slot.
                if (outgoingSceneUnderlay != null)
                    RenderSceneUnderlay(context, outgoingSceneUnderlay, charWidth, charHeight, outgoingSceneUnderlayOpacity);
                if (sceneUnderlay != null)
                    RenderSceneUnderlay(context, sceneUnderlay, charWidth, charHeight, sceneUnderlayOpacity);
                RenderBoxes(context, boxElements, overlayPass: false);
                if (outgoingBackdrop != null)
                    RenderBackdrop(context, outgoingBackdrop, charWidth, charHeight);
                if (backdrop != null)
                    RenderBackdrop(context, backdrop, charWidth, charHeight);
                if (images != null)
                    RenderImages(context, images, charWidth, charHeight, coordinateConverter.GetFontSize(), overlayPass: false);
                RenderBoxes(context, boxElements, overlayPass: false, aboveBackdrop: true);
                RenderProgressBars(context, progressBars);
                RenderSegmentedBars(context, segmentedBars);
                RenderText(context, textElements, overlayPass: false);
                // DistortionPulse GIF overlays body letters only (opacity mask like narrative video).
                explosionPlayer?.Draw(context, textElements, charWidth, charHeight);
                RenderBoxes(context, boxElements, overlayPass: true);
                if (images != null)
                    RenderImages(context, images, charWidth, charHeight, coordinateConverter.GetFontSize(), overlayPass: true);
                RenderText(context, textElements, overlayPass: true);
            }
            finally
            {
                if (pulseFrameActive)
                    emphasisPulse!.EndFrame();
                if (burstFrameActive)
                    clickBurst!.EndFrame();
                if (windFrameActive)
                    windSway!.EndFrame();
                windFrameActive = false;
                burstFrameActive = false;
                pulseFrameActive = false;
                windFrameConfig = null;
                burstFrameConfig = null;
                pulseFrameConfig = null;
            }
        }

        private void ClearDrawCachesIfFontChanged()
        {
            double fontSize = coordinateConverter.GetFontSize();
            double centerScale = CenterColumnTextZoom.FontScale;
            Typeface typeface = coordinateConverter.GetTypeface();
            if (_cachedFontSize != fontSize
                || Math.Abs(_cachedCenterFontScale - centerScale) > 1e-9
                || !Equals(_cachedTypeface, typeface))
            {
                _formattedTextCache.Clear();
                _brushCache.Clear();
                _cachedFontSize = fontSize;
                _cachedCenterFontScale = centerScale;
                _cachedTypeface = typeface;
            }
        }

        private SolidColorBrush GetCachedBrush(Color color)
        {
            uint key = color.ToUInt32();
            if (_brushCache.TryGetValue(key, out var brush))
                return brush;
            if (_brushCache.Count >= 4096)
                _brushCache.Clear();
            brush = new SolidColorBrush(color);
            _brushCache[key] = brush;
            return brush;
        }

        private double ResolveFontSize(CanvasText text) =>
            (!text.IgnoresCenterColumn && CenterColumnTextZoom.IsCenterColumnX(text.X)
                ? CenterColumnTextZoom.ScaledFontSize(coordinateConverter.GetFontSize())
                : coordinateConverter.GetFontSize())
            * (text.FontScale > 0 ? text.FontScale : 1.0);

        /// <summary>
        /// Monospace advance for the font size actually drawn. Rounded so center-column zoom
        /// does not place per-glyph draws on fractional X (pixel fonts jump when Round flips).
        /// </summary>
        private double ResolveGlyphAdvance(double charWidth, double fontSize)
        {
            double baseSize = coordinateConverter.GetFontSize();
            if (baseSize <= 0 || Math.Abs(fontSize - baseSize) < 1e-9)
                return Math.Max(1.0, charWidth);
            return Math.Max(1.0, Math.Round(charWidth * (fontSize / baseSize)));
        }

        /// <summary>
        /// Pixel fonts must always paint on the snapped cell grid. A multi-character
        /// <see cref="FormattedText"/> draw uses the face's natural advances (often a
        /// fraction tighter than <see cref="CanvasCoordinateConverter.SnapCellMetric"/>),
        /// so switching to per-glyph wake placement looked like a sudden kerning jump.
        /// </summary>
        internal static bool ShouldForceMonospaceGlyphPlacement(bool usesPixelGrid) => usesPixelGrid;

        /// <summary>Grid X for glyph <paramref name="glyphIndex"/> in a monospace run.</summary>
        internal static double MonospaceGlyphOriginX(double baseX, int glyphIndex, double glyphAdvance) =>
            baseX + glyphIndex * glyphAdvance;

        /// <summary>Stable single-character string for FormattedText cache keys (ASCII interned).</summary>
        internal static string GlyphString(char ch)
        {
            if (ch < AsciiGlyphStrings.Length)
                return AsciiGlyphStrings[ch];
            return ch.ToString();
        }

        private static string[] CreateAsciiGlyphStrings()
        {
            var table = new string[128];
            for (int i = 0; i < table.Length; i++)
                table[i] = ((char)i).ToString();
            return table;
        }

        /// <summary>
        /// Snaps sway/burst offsets to whole pixels for bitmap fonts so draw-origin Round
        /// cannot flicker letters between adjacent device pixels.
        /// </summary>
        internal static (double X, double Y) SnapPixelFontOffset(double x, double y, bool usesPixelGrid)
        {
            if (!usesPixelGrid)
                return (x, y);
            return (Math.Round(x), Math.Round(y));
        }

        private FormattedText GetCachedFormattedText(string content, Color color, double fontSize)
        {
            var key = (content, color.ToUInt32(), fontSize);
            if (_formattedTextCache.TryGetValue(key, out var formatted))
                return formatted;

            formatted = new FormattedText(
                content,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                coordinateConverter.GetTypeface(),
                fontSize,
                GetCachedBrush(color)
            )
            {
                MaxTextWidth = double.PositiveInfinity,
                MaxTextHeight = double.PositiveInfinity,
                Trimming = TextTrimming.None
            };
            // Cap cache growth for long unique runs (combat log lines). Start over when full: refusing new entries
            // kept a session's first 512 texts forever and re-shaped everything else on every paint.
            if (_formattedTextCache.Count >= 2048)
                _formattedTextCache.Clear();
            _formattedTextCache[key] = formatted;
            return formatted;
        }

        private IDisposable? PushCenterColumnClip(DrawingContext context, CanvasText text, double charWidth, double charHeight)
        {
            if (text.IgnoresCenterColumn || !CenterColumnTextZoom.SidePanelsVisible || !CenterColumnTextZoom.IsCenterColumnX(text.X))
                return null;

            int leftCol = LayoutConstants.LEFT_PANEL_X + LayoutConstants.LEFT_PANEL_WIDTH;
            int rightCol = LayoutConstants.RIGHT_PANEL_X;
            double left = leftCol * charWidth;
            double width = Math.Max(0, (rightCol - leftCol) * charWidth);
            double height = LayoutConstants.CENTER_COLUMN_FULL_HEIGHT * charHeight;
            return context.PushClip(new Rect(left, 0, width, height));
        }
        
        /// <summary>
        /// Inventory hub: the center panel and its top tab strip (Inventory / Skills / Actions / Trade Up) stay still —
        /// no wind sway, click burst or emphasis pulse. The action strip along the bottom keeps its effects.
        /// </summary>
        internal static bool IsInventoryCenterColumn(int gridX, int gridY)
        {
            if (!LayoutConstants.ActionStripAtBottom)
                return false;
            int start = LayoutConstants.CENTER_PANEL_X;
            int end = start + LayoutConstants.CENTER_PANEL_WIDTH;
            return gridX >= start && gridX < end && gridY < LayoutConstants.ACTION_INFO_Y;
        }

        /// <summary>Left or right character-panel columns (excludes center combat log / strip).</summary>
        internal static bool IsInSidePanel(int gridX)
        {
            int leftStart = LayoutConstants.LEFT_PANEL_X;
            int leftEnd = leftStart + LayoutConstants.LEFT_PANEL_WIDTH;
            if (gridX >= leftStart && gridX < leftEnd)
                return true;

            int rightStart = LayoutConstants.RIGHT_PANEL_X;
            int rightEnd = rightStart + LayoutConstants.RIGHT_PANEL_WIDTH;
            return gridX >= rightStart && gridX < rightEnd;
        }
    }
}

