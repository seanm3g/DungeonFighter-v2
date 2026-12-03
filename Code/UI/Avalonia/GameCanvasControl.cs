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
    /// <summary>
    /// Canvas control for rendering game UI elements.
    /// Facade coordinator that delegates to specialized canvas components.
    /// Refactored to separate control lifecycle from rendering logic.
    /// </summary>
    public partial class GameCanvasControl : Control
    {
        // Specialized canvas components using composition pattern
        private readonly CanvasElementManager elementManager;
        private readonly CanvasCoordinateConverter coordinateConverter;
        private readonly CanvasPrimitivesRenderer renderer;
        private readonly HealthTracker healthTracker;
        private readonly CanvasElementBuilder elementBuilder;
        private readonly WindSwayField windSwayField = new();
        private readonly TextClickBurstField clickBurstField = new();
        private readonly TextEmphasisPulseField emphasisPulseField = new();
        private readonly TextEmphasisExplosionPlayer emphasisExplosionPlayer = new();
        private DispatcherTimer? damageDeltaAnimationTimer;
        private DispatcherTimer? windSwaySettleTimer;
        private DispatcherTimer? menuSceneTimer;
        private readonly RPGGame.UI.TitleScreen.MenuSceneBackdrop menuScene = new();
        private readonly LocationCrossfade locationFade = new();
        /// <summary>TickCount64 of last pointer-driven Refresh; used to throttle highlight/wind moves.</summary>
        private long _lastPointerRefreshTickMs = -1;
        /// <summary>True when a throttled pointer move still needs one catch-up paint.</summary>
        private bool _pointerRefreshCatchupPending;
        
        // Base grid dimensions (original design size)
        private const int BASE_GRID_WIDTH = CanvasGridSizer.DesignGridWidth;
        private const int BASE_GRID_HEIGHT = CanvasGridSizer.DesignGridHeight;
        
        // Grid properties (now calculated dynamically)
        private int _gridWidth = BASE_GRID_WIDTH;
        private int _gridHeight = BASE_GRID_HEIGHT;
        private int _lastLaidOutGridWidth = -1;
        private int _lastLaidOutGridHeight = -1;

        /// <summary>
        /// Raised when the character-grid width or height changes after measure/arrange (window resize).
        /// Subscribers should force a full layout re-render so panels pick up new column counts.
        /// </summary>
        public event System.Action? GridDimensionsChanged;

        /// <summary>
        /// When true, this control does not update global <see cref="LayoutConstants"/> (compact auxiliary windows, e.g. Action Lab tools).
        /// </summary>
        public bool IsAuxiliaryLayoutCanvas { get; }

        /// <summary>Logical width when <see cref="IsAuxiliaryLayoutCanvas"/> is true.</summary>
        public int AuxiliaryGridWidth { get; }

        /// <summary>Logical height when <see cref="IsAuxiliaryLayoutCanvas"/> is true.</summary>
        public int AuxiliaryGridHeight { get; }
        
        public int GridWidth 
        { 
            get => _gridWidth;
            private set
            {
                if (_gridWidth != value)
                {
                    _gridWidth = value;
                    UpdateLayoutConstants();
                }
            }
        }
        
        public int GridHeight 
        { 
            get => _gridHeight;
            private set
            {
                if (_gridHeight != value)
                {
                    _gridHeight = value;
                    UpdateLayoutConstants();
                }
            }
        }
        
        public int ViewportWidth => GridWidth;
        public int ViewportHeight => GridHeight;
        
        // Center point (half of GridWidth)
        public int CenterX => GridWidth / 2;

        /// <summary>
        /// Solid fill drawn under all canvas elements each frame (default black).
        /// Title screen sets a dark complementary tint during idle; reset to black afterward.
        /// </summary>
        public Color ClearBackgroundColor { get; set; } = Colors.Black;

        /// <summary>Main game canvas (XAML and default construction).</summary>
        public GameCanvasControl()
            : this(false, 30, 54)
        {
        }

        /// <param name="isAuxiliaryLayoutCanvas">Compact canvas that must not update global <see cref="LayoutConstants"/>.</param>
        public GameCanvasControl(bool isAuxiliaryLayoutCanvas, int auxiliaryGridWidth = 30, int auxiliaryGridHeight = 54)
        {
            IsAuxiliaryLayoutCanvas = isAuxiliaryLayoutCanvas;
            AuxiliaryGridWidth = Math.Max(8, auxiliaryGridWidth);
            AuxiliaryGridHeight = Math.Max(8, auxiliaryGridHeight);
            Focusable = true;
            // Control has no Background in Avalonia; hit-testing is handled by a transparent Border wrapper in MainWindow.axaml.
            this.coordinateConverter = new CanvasCoordinateConverter();
            this.elementManager = new CanvasElementManager();
            this.renderer = new CanvasPrimitivesRenderer(coordinateConverter);
            this.healthTracker = new HealthTracker();
            this.elementBuilder = new CanvasElementBuilder(elementManager, healthTracker, CenterX);
            ReloadWindSwayConfig();
            renderer.SetWindSwayField(windSwayField);
            renderer.SetClickBurstField(clickBurstField);
            renderer.SetEmphasisPulseField(emphasisPulseField);
            renderer.SetEmphasisExplosionPlayer(emphasisExplosionPlayer);
            InitializeDamageDeltaTimer();
            InitializeWindSwaySettleTimer();
            if (!IsAuxiliaryLayoutCanvas)
                UpdateLayoutConstants();
        }

        /// <summary>
        /// Gets the health tracker for tracking previous health values
        /// </summary>
        public HealthTracker HealthTracker => healthTracker;
        
        /// <summary>
        /// Cleans up resources when control is disposed
        /// </summary>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            damageDeltaAnimationTimer?.Stop();
            damageDeltaAnimationTimer = null;
            windSwaySettleTimer?.Stop();
            windSwaySettleTimer = null;
            base.OnDetachedFromVisualTree(e);
        }

        public void Refresh()
        {
            if (Dispatcher.UIThread.CheckAccess())
                InvalidateVisual();
            else
                Dispatcher.UIThread.Post(InvalidateVisual, DispatcherPriority.Render);
        }

        /// <summary>
        /// Re-measures the grid after <see cref="GameFonts"/> changes (F3) so column/row counts
        /// and glyph metrics match the new typeface.
        /// </summary>
        public void ApplyActiveFont()
        {
            void Apply()
            {
                coordinateConverter.InvalidateCharMetrics();
                InvalidateMeasure();
                InvalidateArrange();
                InvalidateVisual();
            }

            if (Dispatcher.UIThread.CheckAccess())
                Apply();
            else
                Dispatcher.UIThread.Post(Apply, DispatcherPriority.Render);
        }
    }
}
