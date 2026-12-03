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
        /// <summary>
        /// Updates LayoutConstants with current grid dimensions and effective visible width
        /// </summary>
        private void UpdateLayoutConstants()
        {
            if (IsAuxiliaryLayoutCanvas)
                return;
            LayoutConstants.UpdateUiZoom(GameFonts.ActiveZoom);
            LayoutConstants.UpdateGridDimensions(GridWidth, GridHeight);
            UpdateEffectiveVisibleWidth();
        }
        
        /// <summary>
        /// Updates effective visible width based on actual canvas bounds
        /// </summary>
        private void UpdateEffectiveVisibleWidth()
        {
            if (IsAuxiliaryLayoutCanvas)
                return;
            if (coordinateConverter == null)
                return;
            coordinateConverter.EnsureCharWidthMeasured();
            double charWidth = coordinateConverter.GetCharWidth();
            if (charWidth <= 0)
                return;
            // Use the laid-out pixel width so center/right panels track horizontal resize.
            // GridWidth already matches floor(width/charWidth) from CalculateScaleAndGrid.
            double widthForLayout = Bounds.Width > 0
                ? Bounds.Width
                : GridWidth * charWidth;
            LayoutConstants.UpdateEffectiveVisibleWidth(widthForLayout, charWidth);
        }

        /// <summary>
        /// Calculates scale factor and grid dimensions based on available space.
        /// Main canvas: font scale fills available height; column count shrinks with width.
        /// </summary>
        private void CalculateScaleAndGrid(double availableWidth, double availableHeight)
        {
            coordinateConverter.SetScaleFactor(1.0);
            coordinateConverter.EnsureCharWidthMeasured();
            double baseCharWidth = coordinateConverter.GetCharWidth();
            double baseCharHeight = coordinateConverter.GetCharHeight();

            double scaleFactor;
            int targetW;
            int targetH;
            if (IsAuxiliaryLayoutCanvas)
            {
                (scaleFactor, targetW, targetH) = CanvasGridSizer.CalculateFixedGrid(
                    availableWidth,
                    availableHeight,
                    baseCharWidth,
                    baseCharHeight,
                    AuxiliaryGridWidth,
                    AuxiliaryGridHeight);
            }
            else if (availableWidth > 0 && availableHeight > 0
                     && availableWidth != double.PositiveInfinity
                     && availableHeight != double.PositiveInfinity)
            {
                // UI zoom scales center-column glyphs only; grid stays window-fit 100%.
                (scaleFactor, targetW, targetH) = CanvasGridSizer.Calculate(
                    availableWidth,
                    availableHeight,
                    baseCharWidth,
                    baseCharHeight);
            }
            else
            {
                scaleFactor = 1.0;
                targetW = BASE_GRID_WIDTH;
                targetH = BASE_GRID_HEIGHT;
            }

            coordinateConverter.SetScaleFactor(scaleFactor);
            // Font size may snap to whole pixels; recompute column count from the snapped cell width.
            coordinateConverter.EnsureCharWidthMeasured();
            double snappedCharWidth = coordinateConverter.GetCharWidth();
            if (!IsAuxiliaryLayoutCanvas
                && availableWidth > 0
                && !double.IsInfinity(availableWidth)
                && snappedCharWidth > 0)
            {
                targetW = Math.Max(
                    CanvasGridSizer.AbsoluteMinGridWidth + CanvasGridSizer.OuterPaddingRight,
                    (int)Math.Floor(availableWidth / snappedCharWidth + 1e-6));
            }

            GridWidth = targetW;
            GridHeight = targetH;

            if (!IsAuxiliaryLayoutCanvas)
            {
                // Keep LayoutConstants in sync during measure/arrange (Bounds may still be stale).
                LayoutConstants.UpdateUiZoom(GameFonts.ActiveZoom);
                LayoutConstants.UpdateGridDimensions(GridWidth, GridHeight);
                double charWidth = coordinateConverter.GetCharWidth();
                if (charWidth > 0)
                    LayoutConstants.UpdateEffectiveVisibleWidth(
                        CanvasGridSizer.LayoutColumnCount(GridWidth) * charWidth,
                        charWidth);

                if (_lastLaidOutGridWidth >= 0
                    && (_lastLaidOutGridWidth != GridWidth || _lastLaidOutGridHeight != GridHeight))
                {
                    GridDimensionsChanged?.Invoke();
                }

                _lastLaidOutGridWidth = GridWidth;
                _lastLaidOutGridHeight = GridHeight;
            }
        }

        /// <summary>
        /// Pixel size of the full character grid at the current font scale (may exceed the viewport when zoomed in).
        /// </summary>
        public Size GetContentPixelSize()
        {
            coordinateConverter.EnsureCharWidthMeasured();
            double width = GridWidth * coordinateConverter.GetCharWidth();
            double height = IsAuxiliaryLayoutCanvas
                ? GridHeight * coordinateConverter.GetCharHeight()
                : CanvasGridSizer.CanvasRowCount(GridHeight) * coordinateConverter.GetCharHeight();
            return new Size(width, height);
        }

        /// <summary>
        /// Top-left of the character grid inside the control. Centers zoomed content so UI stays oriented on screen.
        /// </summary>
        public Point GetContentOriginOffset()
        {
            Size content = GetContentPixelSize();
            var (ox, oy) = CanvasGridSizer.CalculateContentOrigin(
                Bounds.Width, Bounds.Height, content.Width, content.Height);
            return new Point(ox, oy);
        }

        /// <summary>Maps a pointer position in control space to character-grid content pixels.</summary>
        public Point ScreenToContentPixels(Point screenPosition)
        {
            Point origin = GetContentOriginOffset();
            return new Point(screenPosition.X - origin.X, screenPosition.Y - origin.Y);
        }

        /// <summary>Maps a pointer position in control space to character-grid indices.</summary>
        public (int X, int Y) ScreenToGrid(Point screenPosition)
        {
            double charWidth = GetCharWidth();
            double charHeight = GetCharHeight();
            if (charWidth <= 0 || charHeight <= 0)
                return (0, 0);

            Point content = ScreenToContentPixels(screenPosition);
            int gridX = (int)Math.Floor(content.X / charWidth);
            int gridY = (int)Math.Floor(content.Y / charHeight);
            return (gridX, gridY);
        }

        /// <summary>
        /// Measures the control size and calculates scale factor based on available space
        /// </summary>
        protected override Size MeasureOverride(Size availableSize)
        {
            CalculateScaleAndGrid(availableSize.Width, availableSize.Height);

            // Prefer the allocated viewport so Ctrl+/- zoom cannot fight the fixed window size.
            if (availableSize.Width > 0
                && availableSize.Height > 0
                && !double.IsInfinity(availableSize.Width)
                && !double.IsInfinity(availableSize.Height))
            {
                return availableSize;
            }

            return GetContentPixelSize();
        }
        
        /// <summary>
        /// Called when the control is arranged - recalculates scale if size changed
        /// </summary>
        protected override Size ArrangeOverride(Size finalSize)
        {
            CalculateScaleAndGrid(finalSize.Width, finalSize.Height);
            // Fill the stretch slot; content is centered inside via GetContentOriginOffset.
            return finalSize;
        }

        /// <summary>
        /// Exposes character width for coordinate conversion
        /// </summary>
        public double GetCharWidth()
        {
            return coordinateConverter.GetCharWidth();
        }

        /// <summary>
        /// Exposes character height for coordinate conversion
        /// </summary>
        public double GetCharHeight()
        {
            return coordinateConverter.GetCharHeight();
        }
    }
}
