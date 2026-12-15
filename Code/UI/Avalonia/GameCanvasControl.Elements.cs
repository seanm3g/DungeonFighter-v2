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
        /// Clears text elements within a specific Y range (inclusive)
        /// Clears ALL text in the Y range across the entire canvas width
        /// This is the standard method for clearing panels/areas - always clears full width
        /// </summary>
        public void ClearTextInRange(int startY, int endY)
        {
            elementManager.ClearTextInRange(startY, endY);
        }
        
        /// <summary>
        /// Clears text elements within a specific rectangular area (inclusive)
        /// Use this only when you need to clear a specific rectangular region (e.g., center panel only)
        /// For clearing full-width panels, use ClearTextInRange() instead
        /// </summary>
        public void ClearTextInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearTextInArea(startX, startY, width, height);
        }

        /// <summary>See <see cref="CanvasElementManager.MaskNonOverlayTextInArea"/>.</summary>
        public void MaskNonOverlayTextInArea(int startX, int startY, int width, int height)
        {
            elementManager.MaskNonOverlayTextInArea(startX, startY, width, height);
        }
        
        /// <summary>
        /// Clears progress bars within a specific rectangular area (inclusive)
        /// Used to clear specific areas of the canvas without affecting other panels
        /// </summary>
        public void ClearProgressBarsInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearProgressBarsInArea(startX, startY, width, height);
        }

        /// <summary>
        /// Clears segmented bars within a specific rectangular area (inclusive).
        /// </summary>
        public void ClearSegmentedBarsInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearSegmentedBarsInArea(startX, startY, width, height);
        }

        /// <summary>
        /// Clears box elements (borders) within a specific rectangular area.
        /// Used when re-rendering a panel without full canvas clear to prevent duplicate borders.
        /// </summary>
        public void ClearBoxesInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearBoxesInArea(startX, startY, width, height);
        }

        /// <summary>See <see cref="CanvasElementManager.ClearOverlayTextInArea"/>.</summary>
        public void ClearOverlayTextInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearOverlayTextInArea(startX, startY, width, height);
        }

        /// <summary>See <see cref="CanvasElementManager.ClearOverlayBoxesInArea"/>.</summary>
        public void ClearOverlayBoxesInArea(int startX, int startY, int width, int height)
        {
            elementManager.ClearOverlayBoxesInArea(startX, startY, width, height);
        }

        /// <summary>
        /// Plain-text snapshot of drawn canvas text in a character-grid rectangle (for clipboard export).
        /// </summary>
        public string GetPlainTextSnapshotInGridRect(int startX, int startY, int width, int height, bool excludeOverlay = true)
        {
            return elementManager.BuildPlainTextSnapshotInRect(startX, startY, width, height, excludeOverlay);
        }

        /// <summary>
        /// Samples non-overlay glyphs and colors in a character-grid rectangle (combat-log / center band).
        /// </summary>
        public void SampleCombatLogCellColors(
            int startX,
            int startY,
            int width,
            int height,
            char[] glyphs,
            Color[] colors)
        {
            elementManager.SampleCellColorsInRect(startX, startY, width, height, glyphs, colors);
        }

        /// <summary>
        /// Gets the element builder for creating canvas elements with convenience methods
        /// </summary>
        public CanvasElementBuilder Builder => elementBuilder;

        /// <summary>
        /// Adds text to the canvas at the specified position
        /// Delegates to element builder for convenience
        /// </summary>
        public void AddText(int x, int y, string text, Color color)
        {
            elementBuilder.AddText(x, y, text, color);
        }

        /// <summary>
        /// Adds text shifted right by a fraction of a cell (sub-cell centering)
        /// </summary>
        public void AddTextNudged(int x, int y, string text, Color color, double nudgeCellsX)
        {
            elementBuilder.AddTextNudged(x, y, text, color, nudgeCellsX);
        }

        /// <summary>
        /// Adds text with glow effect to the canvas at the specified position
        /// </summary>
        public void AddText(int x, int y, string text, Color color, Color glowColor, double glowIntensity = 0.5, int glowRadius = 3)
        {
            elementBuilder.AddText(x, y, text, color, glowColor, glowIntensity, glowRadius);
        }
        
        /// <summary>Adds text drawn at <paramref name="fontScale"/> times the grid font (replaces text at the same cell).</summary>
        public void AddScaledText(int x, int y, string text, Color color, double fontScale)
        {
            elementManager.RemoveText(t => t.X == x && t.Y == y);
            elementManager.AddText(new CanvasText { X = x, Y = y, Content = text, Color = color, FontScale = fontScale });
        }

        /// <summary>Scaled text shifted by a fraction of a cell (does not replace other text at the cell).</summary>
        public void AddScaledTextNudged(int x, int y, string text, Color color, double fontScale, double nudgeCellsX, double nudgeCellsY)
        {
            elementManager.AddText(new CanvasText { X = x, Y = y, Content = text, Color = color, FontScale = fontScale, NudgeCellsX = nudgeCellsX, NudgeCellsY = nudgeCellsY });
        }

        /// <summary>
        /// <see cref="AddScaledText"/> with one color per character: one layer per color at the same cell, other
        /// characters blanked, so scaled glyphs keep their monospace positions.
        /// </summary>
        public void AddScaledText(int x, int y, string text, IReadOnlyList<Color> charColors, double fontScale)
        {
            elementManager.RemoveText(t => t.X == x && t.Y == y);
            foreach (var color in charColors.Take(text.Length).Distinct())
            {
                var layer = new char[text.Length];
                for (int i = 0; i < text.Length; i++)
                    layer[i] = i < charColors.Count && charColors[i] == color ? text[i] : ' ';
                string content = new string(layer).TrimEnd();
                if (content.Trim().Length > 0)
                    elementManager.AddText(new CanvasText { X = x, Y = y, Content = content, Color = color, FontScale = fontScale });
            }
        }

        /// <summary>
        /// Adds full-screen scene text with no merging/dedupe (title screen paints thousands of cells per frame).
        /// Skips center-column zoom and clipping.
        /// </summary>
        public void AddSceneText(int x, int y, string text, Color color)
        {
            elementManager.AddText(new CanvasText { X = x, Y = y, Content = text, Color = color, IgnoresCenterColumn = true });
        }

        /// <summary>
        /// Adds text to the canvas at the specified position without removing existing text
        /// This is used for rendering multi-segment colored text where segments may round to the same position
        /// </summary>
        public void AppendText(int x, int y, string text, Color color)
        {
            elementBuilder.AppendText(x, y, text, color);
        }
        
        /// <summary>
        /// Measures the actual pixel width of text using FormattedText
        /// Returns the width in character units (pixels / charWidth)
        /// </summary>
        public double MeasureTextWidth(string text)
        {
            return coordinateConverter.MeasureTextWidth(text);
        }

        /// <summary>
        /// Adds text to the canvas, optionally centered
        /// </summary>
        public void AddText(int x, int y, string text, Color color, bool centered)
        {
            elementBuilder.AddText(x, y, text, color, centered);
        }

        /// <summary>
        /// Adds a box to the canvas
        /// </summary>
        public void AddBox(int x, int y, int width, int height, Color borderColor, Color backgroundColor = default, int opaqueBackgroundBleedDevicePixels = 0, int borderThicknessPixels = 1, bool aboveBackdrop = false)
        {
            elementBuilder.AddBox(x, y, width, height, borderColor, backgroundColor, opaqueBackgroundBleedDevicePixels, borderThicknessPixels, aboveBackdrop);
        }

        /// <summary>
        /// Draws <paramref name="sourceRect"/> of <paramref name="source"/> in a grid-cell rectangle.
        /// Square and centered unless <paramref name="fillFrame"/> is set, which paints the whole cell.
        /// </summary>
        public void AddImage(int x, int y, int width, int height, IImage source, Rect sourceRect, double paddingPixels = 2, bool fillFrame = false,
            bool pixelAligned = false, Action<DrawingContext>? overlay = null, bool followsAsciiStyle = false, bool isOverlay = false)
        {
            elementManager.AddImage(new CanvasImage
            {
                X = x, Y = y, Width = width, Height = height,
                Source = source, SourceRect = sourceRect, PaddingPixels = paddingPixels, FillFrame = fillFrame,
                PixelAligned = pixelAligned, Overlay = overlay, FollowsAsciiStyle = followsAsciiStyle, IsOverlay = isOverlay
            });
        }

        public bool TryUpdateBox(int x, int y, int width, int height, Color borderColor, Color backgroundColor)
        {
            return elementManager.TryUpdateBox(x, y, width, height, borderColor, backgroundColor);
        }

        /// <summary>See <see cref="Canvas.CanvasElementManager.ClearBoxFill"/>.</summary>
        public Color? ClearBoxFill(int x, int y, int width, int height) => elementManager.ClearBoxFill(x, y, width, height);

        /// <summary>See <see cref="Canvas.CanvasElementManager.TakeBox"/>.</summary>
        public CanvasBox? TakeBox(int x, int y, int width, int height) => elementManager.TakeBox(x, y, width, height);

        /// <summary>See <see cref="Canvas.CanvasElementManager.SetBoxOutset"/>.</summary>
        public void SetBoxOutset(int x, int y, int width, int height, double outsetLeftCells, double outsetRightCells)
        {
            elementManager.SetBoxOutset(x, y, width, height, outsetLeftCells, outsetRightCells);
        }

        /// <summary>See <see cref="CanvasElementBuilder.AddOverlayBox"/>.</summary>
        public void AddOverlayBox(int x, int y, int width, int height, Color borderColor, Color backgroundColor, int opaqueBackgroundBleedDevicePixels = 0, int borderThicknessPixels = 1)
        {
            elementBuilder.AddOverlayBox(x, y, width, height, borderColor, backgroundColor, opaqueBackgroundBleedDevicePixels, borderThicknessPixels);
        }

        /// <summary>See <see cref="CanvasElementBuilder.AddOverlayText"/>.</summary>
        public void AddOverlayText(int x, int y, string text, Color color)
        {
            elementBuilder.AddOverlayText(x, y, text, color);
        }

        /// <summary>Appends overlay text at a cell when the color matches the existing overlay segment.</summary>
        public void AppendOverlayText(int x, int y, string text, Color color)
        {
            elementBuilder.AppendOverlayText(x, y, text, color);
        }

        /// <summary>
        /// Adds a progress bar to the canvas
        /// </summary>
        public void AddProgressBar(int x, int y, int width, double progress, Color foregroundColor, Color backgroundColor, Color borderColor)
        {
            elementBuilder.AddProgressBar(x, y, width, progress, foregroundColor, backgroundColor, borderColor);
        }

        /// <summary>
        /// Adds a multi-segment bar (e.g. d20 threshold outcomes).
        /// </summary>
        public void AddSegmentedBar(
            int x,
            int y,
            int width,
            Layout.ThresholdDisplayFormatting.D20OutcomeSegment[] segments,
            Color borderColor,
            Color dividerColor,
            int totalFaces = 20,
            System.Func<int, Color, Color>? segmentHighlight = null,
            double heightScale = 1.0,
            double verticalOffsetScale = 0.0,
            System.Func<int?>? rollMarkerRoll = null,
            bool rollMarkerBelow = false)
        {
            elementBuilder.AddSegmentedBar(x, y, width, segments, borderColor, dividerColor, totalFaces, segmentHighlight, heightScale, verticalOffsetScale, rollMarkerRoll, rollMarkerBelow);
        }

        /// <summary>
        /// Adds a border (box with no background) to the canvas
        /// </summary>
        public void AddBorder(int x, int y, int width, int height, Color color, int borderThicknessPixels = 1)
        {
            elementBuilder.AddBorder(x, y, width, height, color, borderThicknessPixels);
        }

        /// <summary>
        /// Adds centered text to the canvas
        /// </summary>
        public void AddCenteredText(int y, string text, Color color)
        {
            elementBuilder.AddCenteredText(y, text, color);
        }

        /// <summary>
        /// Adds a title (centered text with padding) to the canvas
        /// </summary>
        public void AddTitle(int y, string title, Color color = default)
        {
            elementBuilder.AddTitle(y, title, color);
        }

        /// <summary>
        /// Adds a menu option to the canvas
        /// </summary>
        public void AddMenuOption(int x, int y, int number, string option, Color color = default, bool isHovered = false)
        {
            elementBuilder.AddMenuOption(x, y, number, option, color, isHovered);
        }

        /// <summary>
        /// Adds an item display to the canvas
        /// </summary>
        public void AddItem(int x, int y, int number, string itemName, string stats, Color nameColor = default, Color statsColor = default, bool isHovered = false)
        {
            elementBuilder.AddItem(x, y, number, itemName, stats, nameColor, statsColor, isHovered);
        }

        /// <summary>
        /// Adds a character stat display to the canvas
        /// </summary>
        public void AddCharacterStat(int x, int y, string statName, int value, int maxValue, Color nameColor = default, Color valueColor = default)
        {
            elementBuilder.AddCharacterStat(x, y, statName, value, maxValue, nameColor, valueColor);
        }

        /// <summary>
        /// Adds a health bar to the canvas with damage delta animation support
        /// </summary>
        public void AddHealthBar(
            int x,
            int y,
            int width,
            int currentHealth,
            int maxHealth,
            Color healthColor = default,
            Color backgroundColor = default,
            string? entityId = null,
            double heightScale = 1.0,
            double verticalOffsetScale = 0.0,
            System.Collections.Generic.IReadOnlyList<double>? dividerFractions = null)
        {
            elementBuilder.AddHealthBar(x, y, width, currentHealth, maxHealth, healthColor, backgroundColor, entityId, heightScale, verticalOffsetScale, dividerFractions);
            
            // Start animation timer if damage delta is active
            if (!string.IsNullOrEmpty(entityId))
            {
                var damageDeltaStartTime = healthTracker.GetDamageDeltaStartTime(entityId);
                if (damageDeltaStartTime.HasValue && damageDeltaAnimationTimer != null && !damageDeltaAnimationTimer.IsEnabled)
                {
                    damageDeltaAnimationTimer.Start();
                }
            }
        }
    }
}
