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
    /// and kept; a missing file is remembered so it is not retried every frame. Shown on cards between the title and the
    /// text (<see cref="DrawCardArt"/>) when Settings → Gameplay "Show card art" is on.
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

        /// <summary>Settings → Gameplay "Show card art": off, cards are text only.</summary>
        public static bool Enabled => GameSettings.Instance.ShowActionArt;

        /// <summary>
        /// Rows the art band takes on a card <paramref name="cardH"/> rows tall (border included): about two fifths of
        /// the inside. 0 when art is switched off, none was packed for the action, or the card is too short to fit it.
        /// </summary>
        public static int ArtRows(string? actionName, int cardH)
        {
            int inside = cardH - 2;
            if (!Enabled || inside < 5 || !TryGet(actionName, out _))
                return 0;
            return Math.Clamp(inside * 2 / 5, 2, 8);
        }

        /// <summary>
        /// Card art laid out like a trading card: the painting fills a band <paramref name="artRows"/> rows tall starting
        /// at row <paramref name="artY"/> (under the title), inside the card's side borders; the title and text rows keep
        /// the card's fill. Call after the card's box and before its text. Board boxes paint above images, so the box's
        /// fill is lifted and repainted under the art (a flashing fill keeps its color). <paramref name="brightness"/>
        /// below 1 darkens the painting with the card's text (a fired or dimmed card).
        /// </summary>
        public static void DrawCardArt(GameCanvasControl canvas, string? actionName, int x, int y, int w, int h,
            int artY, int artRows, double brightness = 1.0, Color? plainFill = null)
        {
            if (artRows <= 0 || w < 3 || h < 3 || !TryGet(actionName, out var art))
                return;
            double cw = canvas.GetCharWidth(), ch = canvas.GetCharHeight();
            double wPx = w * cw, hPx = h * ch;
            var fill = canvas.ClearBoxFill(x, y, w, h) ?? plainFill ?? Colors.Black;
            var fillBrush = new SolidColorBrush(fill);
            // Card fill under everything (a near-empty draw of the art carries the overlay that paints it).
            canvas.AddImage(x, y, w, h, art, new Rect(0, 0, 1, 1), paddingPixels: 0, fillFrame: true,
                overlay: dc => dc.FillRectangle(fillBrush, new Rect(1, 1, wPx - 2, hPx - 2)));
            int bandW = w - 2;
            var crop = CoverCrop(art, bandW * cw, artRows * ch);
            double shade = 1.0 - Math.Clamp(brightness, 0.0, 1.0);
            System.Action<DrawingContext>? dim = shade <= 0 ? null
                : dc => dc.FillRectangle(new SolidColorBrush(Color.FromArgb((byte)Math.Round(shade * 255), 0, 0, 0)),
                    new Rect(0, 0, bandW * cw, artRows * ch));
            canvas.AddImage(x + 1, artY, bandW, artRows, art, crop, paddingPixels: 0, fillFrame: true,
                overlay: dim, followsAsciiStyle: true);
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
