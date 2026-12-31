using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RPGGame.Data.ItemGeneration;

namespace RPGGame.UI.Avalonia.Settings
{
    /// <summary>One rarity's odds: <paramref name="Open"/> = the first roll can pick it.</summary>
    public sealed record RarityChance(string Name, bool Open, double FirstRollPercent, double FinalPercent);

    /// <summary>
    /// One bar per rarity across dungeon levels 1 to 100: coloured from the level it opens at, a white line at the current
    /// level, then the first-roll chance and the chance with step-ups. Style from the user's "Item rarity roll" page.
    /// </summary>
    public sealed class RarityChanceTable : StackPanel
    {
        private static readonly Dictionary<string, Color> RarityColor = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Common"] = Color.Parse("#d5d0de"), ["Uncommon"] = Color.Parse("#6fdc7c"), ["Rare"] = Color.Parse("#6cb8ff"),
            ["Epic"] = Color.Parse("#cf94ff"), ["Legendary"] = Color.Parse("#ffa347"), ["Mythic"] = Color.Parse("#ff7285")
        };
        private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#f5f0ff"));
        private static readonly IBrush Dark = new SolidColorBrush(Color.Parse("#1f1730"));
        private static readonly IBrush Soft = new SolidColorBrush(Color.Parse("#c9bedf"));
        private static readonly IBrush TrackBrush = new SolidColorBrush(Color.Parse("#161616"));

        public void Show(IReadOnlyList<RarityChance> odds, int dungeonLevel, int magicFind)
        {
            Children.Clear();
            Children.Add(Row(Text("Rarity", Soft), Text("Dungeon levels 1 to 100 where the first roll can pick it", Soft),
                Text("First roll", Soft, right: true), Text("With step-up", Soft, right: true), 2));
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            foreach (var o in odds)
            {
                IBrush color = new SolidColorBrush(RarityColor.GetValueOrDefault(o.Name, Colors.White));
                int opens = RarityLevelWeights.IsActive(cfg) ? RarityLevelWeights.OpensAt(cfg, o.Name, magicFind) : o.Open ? 1 : 0;
                Children.Add(Row(Text(o.Name, color, bold: true), Track(opens, dungeonLevel, color, o.Open),
                    Text(o.Open ? Percent(o.FirstRollPercent) : "locked", Ink, right: true), Text(OneIn(o.FinalPercent), Ink, right: true), 5));
            }
        }

        public static string Percent(double p) =>
            p >= 1 ? p.ToString("0.0", CultureInfo.InvariantCulture) + "%"
            : p >= 0.001 ? p.ToString("0.000", CultureInfo.InvariantCulture) + "%" : p > 0 ? "<0.001%" : "0%";

        /// <summary>"1 in 48": three significant figures, shortened from a million up.</summary>
        public static string OneIn(double percent)
        {
            if (percent <= 0)
                return "never";
            double x = 100 / percent;
            if (x < 10)
                return "1 in " + x.ToString("0.0", CultureInfo.InvariantCulture);
            double step = Math.Pow(10, Math.Floor(Math.Log10(x)) - 2);
            x = Math.Round(x / step) * step;
            string s = x >= 1e9 ? (x / 1e9).ToString("0.##", CultureInfo.InvariantCulture) + "B"
                : x >= 1e6 ? (x / 1e6).ToString("0.##", CultureInfo.InvariantCulture) + "M"
                : x.ToString(x < 100 ? "0.#" : "#,0", CultureInfo.InvariantCulture);
            return "1 in " + s;
        }

        private static Control Track(int opens, int level, IBrush color, bool open)
        {
            var track = new Grid { Height = 24 };
            track.Children.Add(new Border { Background = TrackBrush, CornerRadius = new CornerRadius(4) });
            double at = opens > 0 ? opens - 1 : 99;
            var bar = Split(at);
            if (opens > 0)
                bar.Children.Add(At(1, new Border { Background = color, CornerRadius = new CornerRadius(4), Opacity = open ? 1 : 0.4 }));
            // The label sits inside the bar, or to its left when the bar is too short to hold it.
            bool inside = opens > 0 && opens <= 75;
            var label = Text(opens > 0 ? $"opens at {opens}" : "never opens", inside && open ? Dark : Ink, bold: true);
            label.FontSize = 12;
            label.Margin = new Thickness(7, 0);
            label.HorizontalAlignment = inside ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            bar.Children.Add(At(inside ? 1 : 0, label));
            track.Children.Add(bar);

            var now = Split(level - 1);
            now.Margin = new Thickness(0, -4);
            now.Children.Add(At(1, new Border { Background = Ink, Width = 3, Margin = new Thickness(-1.5, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left }));
            track.Children.Add(now);
            return track;
        }

        /// <summary>Two columns split at <paramref name="at"/> out of 99 (dungeon level 1 = left edge, 100 = right edge).</summary>
        private static Grid Split(double at) => new()
        {
            ClipToBounds = false,
            ColumnDefinitions = { new ColumnDefinition(at, GridUnitType.Star), new ColumnDefinition(99 - at, GridUnitType.Star) }
        };

        private static Grid Row(Control name, Control track, Control first, Control final, double pad)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("84,*,84,104"), Margin = new Thickness(0, pad) };
            foreach (var (c, i) in new[] { (name, 0), (track, 1), (first, 2), (final, 3) })
                row.Children.Add(At(i, c));
            return row;
        }

        private static T At<T>(int column, T control) where T : Control
        {
            Grid.SetColumn(control, column);
            return control;
        }

        private static TextBlock Text(string text, IBrush brush, bool bold = false, bool right = false) => new()
        {
            Text = text, Foreground = brush, FontSize = 13, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal,
            VerticalAlignment = VerticalAlignment.Center, TextAlignment = right ? TextAlignment.Right : TextAlignment.Left,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    }
}
