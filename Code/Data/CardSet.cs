using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace RPGGame.Data
{
    /// <summary>
    /// The active card set (2026-11-27, Documentation/CARD_REDESIGN_2026-11-27.md): <c>GameData/CardSets/&lt;id&gt;/</c> holds an
    /// Actions.json that replaces the card catalog and an ActionAliases.json that maps every retired card name to a card
    /// in the set, so saves, starter tables, enemy kits, skill nodes and material converts keep resolving.
    /// Chosen by env <c>DF_CARD_SET</c>, else <see cref="GameSettings.CardSet"/>, else the shipped <c>defaultCardSet</c>; none or "default" = the normal catalog.
    /// Written by <c>Scripts/build-card-set.py</c>.
    /// </summary>
    public static class CardSet
    {
        public const string Folder = "CardSets";

        /// <summary>The active set id, or null.</summary>
        public static string? ActiveId
        {
            get
            {
                string? id = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
                if (string.IsNullOrWhiteSpace(id))
                    id = GameSettings.Instance?.CardSet;
                // Neither names a set: play the shipped one (ShippedPatchDefaults.json defaultCardSet).
                if (string.IsNullOrWhiteSpace(id))
                    id = RPGGame.Config.ShippedPatchDefaults.Load().DefaultCardSet;
                return string.IsNullOrWhiteSpace(id) || id.Trim().Equals("default", StringComparison.OrdinalIgnoreCase) ? null : id.Trim();
            }
        }

        private static string? SetDir()
        {
            string? id = ActiveId;
            if (id == null || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return null;
            string dir = GameConstants.GetGameDataFilePath(Path.Combine(Folder, id));
            return Directory.Exists(dir) ? dir : null;
        }

        /// <summary>The set's Actions.json when a set is active and present; null = use GameData/Actions.json.</summary>
        public static string? ActionsPath()
        {
            string? dir = SetDir();
            if (dir == null)
            {
                if (ActiveId != null)
                    ErrorHandler.LogWarning($"Card set '{ActiveId}' not found under GameData/{Folder}; using Actions.json.", "CardSet");
                return null;
            }
            string path = Path.Combine(dir, GameConstants.ActionsJson);
            return File.Exists(path) ? path : null;
        }

        /// <summary>A file in the active set's folder (e.g. <c>rules-bot.json</c>), or null when no set is active or it lacks one.</summary>
        public static string? FilePath(string fileName)
        {
            string? dir = SetDir();
            string? path = dir == null ? null : Path.Combine(dir, fileName);
            return path != null && File.Exists(path) ? path : null;
        }

        /// <summary>
        /// The active set's copy of <paramref name="fileName"/> read as <typeparamref name="T"/>, or null when no set is
        /// active, it lacks the file or the file is unreadable. Loaders add these rows to the base file (2026-11-29:
        /// EnemyPrefixes.json, EnemyAffixes.json dungeons, RoomAffixes.json affixes).
        /// </summary>
        public static T? Overlay<T>(string fileName, JsonSerializerOptions options) where T : class
        {
            string? path = FilePath(fileName);
            if (path == null)
                return null;
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), options);
            }
            catch (Exception ex)
            {
                ErrorHandler.LogWarning($"Card set file unreadable ({path}): {ex.Message}", "CardSet");
                return null;
            }
        }

        /// <summary>Joins two <c>;</c>-separated rule texts.</summary>
        public static string JoinRules(string? a, string? b) =>
            string.IsNullOrWhiteSpace(a) ? (b ?? "") : string.IsNullOrWhiteSpace(b) ? a : $"{a.TrimEnd().TrimEnd(';')}; {b.Trim()}";

        /// <summary>Retired card name → card in the set (empty when no set is active).</summary>
        public static IReadOnlyDictionary<string, string> Aliases()
        {
            string? dir = SetDir();
            string path = dir == null ? "" : Path.Combine(dir, "ActionAliases.json");
            if (dir == null || !File.Exists(path))
                return new Dictionary<string, string>();
            try
            {
                return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path))
                    ?? new Dictionary<string, string>();
            }
            catch (Exception ex)
            {
                ErrorHandler.LogWarning($"Card set aliases unreadable ({path}): {ex.Message}", "CardSet");
                return new Dictionary<string, string>();
            }
        }

        /// <summary>
        /// Reloads what the active set replaces or overlays (cards, skill trees, enemy prefixes and affixes, room affixes)
        /// after <c>DF_CARD_SET</c> changes mid-process. Item mod and modification overlays only add rows and stay loaded.
        /// </summary>
        public static void ReloadCatalogs()
        {
            ActionLoader.ReloadActions(ActionsPath() ?? GameConstants.GetGameDataFilePath(GameConstants.ActionsJson));
            if (GameConfiguration.Instance is { } config)
                config.SkillTrees = SkillTreesConfig.TryLoadFromGameDataFile() ?? SkillTreesConfig.CreateEmpty();
            EnemyPrefixLoader.SetForTests(null);
            AffixDataLoader.SetForTests(null, null);
            RPGGame.Combat.Rules.RuleBook.Invalidate();
        }
    }
}
