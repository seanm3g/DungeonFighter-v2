using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace RPGGame.UI.Avalonia
{
    /// <summary>
    /// Card art for actions, packed by df-darkfantasy's <c>pack_action_art.py</c>: one painting per action at
    /// <c>GameData/ActionArt/&lt;slug&gt;.webp</c>, the slug being the action name lowercased with spaces as underscores
    /// and apostrophes dropped ("BRUTE SWING" → <c>brute_swing</c>). Each bitmap is loaded the first time it is asked for
    /// and kept; a missing file is remembered so it is not retried every frame.
    /// </summary>
    public static class ActionArt
    {
        private const string Folder = "ActionArt";
        private const string Ext = ".webp";

        private static readonly object Gate = new();
        private static readonly Dictionary<string, Bitmap?> Cache = new(StringComparer.OrdinalIgnoreCase);
        private static string? _dir;

        /// <summary>File name (no extension) the art for <paramref name="actionName"/> is packed under.</summary>
        public static string Slug(string actionName) =>
            actionName.Trim().ToLowerInvariant().Replace(" ", "_").Replace("'", "");

        /// <summary>The painting for <paramref name="actionName"/>; false when none was packed.</summary>
        public static bool TryGet(string? actionName, out Bitmap bitmap)
        {
            bitmap = null!;
            if (string.IsNullOrWhiteSpace(actionName))
                return false;
            string key = Slug(actionName);
            lock (Gate)
            {
                if (!Cache.TryGetValue(key, out var bmp))
                {
                    bmp = Load(key);
                    Cache[key] = bmp;
                }
                if (bmp == null)
                    return false;
                bitmap = bmp;
                return true;
            }
        }

        /// <summary>
        /// The centred part of <paramref name="bitmap"/> with the aspect ratio of a <paramref name="width"/> ×
        /// <paramref name="height"/> frame, so a square painting fills a wide card without stretching.
        /// </summary>
        public static Rect CoverCrop(Bitmap bitmap, double width, double height)
        {
            double bw = bitmap.PixelSize.Width, bh = bitmap.PixelSize.Height;
            if (width <= 0 || height <= 0 || bw <= 0 || bh <= 0)
                return new Rect(0, 0, bw, bh);
            double frame = width / height;
            if (bw / bh > frame)
            {
                double w = bh * frame;
                return new Rect((bw - w) / 2, 0, w, bh);
            }
            double h = bw / frame;
            return new Rect(0, (bh - h) / 2, bw, h);
        }

        /// <summary>Share of black laid over card art so the card text stays readable (more on a fired, dimmed card).</summary>
        public const double CardScrim = 0.62;

        /// <summary>
        /// The action's painting under a card's text: it fills the card inside its border, cropped to the card's shape,
        /// under a dark scrim. Call after the card's box and before its text. The box's own fill is dropped so the art
        /// shows (board boxes paint above images); a fill other than <paramref name="plainFill"/> (a card flashing its
        /// firing beat) tints the scrim instead, so the flash still reads. No art packed: nothing changes.
        /// </summary>
        public static void DrawCardBackground(GameCanvasControl canvas, string? actionName, int x, int y, int w, int h,
            double brightness = 1.0, Color? plainFill = null)
        {
            if (w < 3 || h < 3 || !TryGet(actionName, out var art))
                return;
            double wPx = w * canvas.GetCharWidth(), hPx = h * canvas.GetCharHeight();
            var crop = CoverCrop(art, wPx, hPx);
            double scrim = Math.Clamp(1.0 - (1.0 - CardScrim) * Math.Clamp(brightness, 0.0, 1.0), 0.0, 1.0);
            var fill = canvas.ClearBoxFill(x, y, w, h);
            var tint = fill is { } f && f.A == 255 && f != (plainFill ?? Colors.Black) && f != Colors.Black ? f : Colors.Black;
            var scrimBrush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(scrim * 255), tint.R, tint.G, tint.B));
            canvas.AddImage(x, y, w, h, art, crop, paddingPixels: 1, fillFrame: true,
                overlay: dc => dc.FillRectangle(scrimBrush, new Rect(1, 1, wPx - 2, hPx - 2)),
                followsAsciiStyle: true);
        }

        private static Bitmap? Load(string key)
        {
            try
            {
                _dir ??= GameConstants.ResolveGameDataPath(Folder);
                string path = Path.Combine(_dir, key + Ext);
                return File.Exists(path) ? new Bitmap(path) : null;
            }
            catch (Exception ex)
            {
                DebugLogger.Log("ActionArt", $"Could not load {key}{Ext}: {ex.Message}");
                return null;
            }
        }
    }
}
