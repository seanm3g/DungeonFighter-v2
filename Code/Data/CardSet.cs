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
    /// Chosen by env <c>DF_CARD_SET</c>, else the active balance patch's <c>"cardSet"</c> (2026-12-22, so one patch fixes
    /// balance, cards and skill trees), else <see cref="GameSettings.CardSet"/>, else the shipped <c>defaultCardSet</c>; none or "default" = the normal catalog.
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
                    id = GameConfiguration.PatchCardSet;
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

        // ------------------------------------------------------------------ replaced base files (2026-12-07)

        /// <summary>The set manifest: <c>set.json</c> <c>{"replaces": ["Dungeons.json", ...]}</c>.</summary>
        public const string ManifestFile = "set.json";

        private sealed class Manifest
        {
            [System.Text.Json.Serialization.JsonPropertyName("replaces")]
            public List<string> Replaces { get; set; } = new();
            /// <summary>AffixFeatures keys this set switches off (region, dungeon, prefix, room, terrain, wander, demon, kits).</summary>
            [System.Text.Json.Serialization.JsonPropertyName("featuresOff")]
            public List<string> FeaturesOff { get; set; } = new();
            /// <summary>false = rooms' environmental hazards never act.</summary>
            [System.Text.Json.Serialization.JsonPropertyName("hazards")]
            public bool Hazards { get; set; } = true;
            /// <summary>false = no post-fight room search (consumables).</summary>
            [System.Text.Json.Serialization.JsonPropertyName("roomSearch")]
            public bool RoomSearch { get; set; } = true;
            /// <summary>false = gear never rolls cards (cards come only from class levels).</summary>
            [System.Text.Json.Serialization.JsonPropertyName("gearActions")]
            public bool GearActions { get; set; } = true;
        }

        // Files never redirected: the ones that decide which set is active.
        private static readonly HashSet<string> NeverReplaced = new(StringComparer.OrdinalIgnoreCase)
            { "GeneralSettings.json", "ShippedPatchDefaults.json", "PatchProfile.json", ManifestFile };

        [ThreadStatic] private static bool _resolving;
        private static string? _manifestFor;
        private static HashSet<string> _replaces = new(StringComparer.OrdinalIgnoreCase);
        private static Manifest _manifest = new();
        private static readonly object _manifestLock = new();

        /// <summary>
        /// The active set's copy of a base GameData file it replaces outright (listed in its <c>set.json</c>
        /// <c>replaces</c>, minimal mode 2026-12-07: Dungeons, Enemies, EnemyAffixes, ...), or null. The GameData path
        /// resolvers return this path in place of the base file, so every loader reads the set's copy.
        /// </summary>
        public static string? Replacement(string fileName)
        {
            if (_resolving || string.IsNullOrEmpty(fileName) || fileName.IndexOfAny(new[] { '/', '\\' }) >= 0
                || NeverReplaced.Contains(fileName) || !fileName.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                return null;
            _resolving = true;
            try
            {
                string? dir = SetDir();
                if (dir == null)
                    return null;
                lock (_manifestLock)
                {
                    LoadManifest(dir);
                    if (!_replaces.Contains(fileName))
                        return null;
                }
                string path = Path.Combine(dir, fileName);
                return File.Exists(path) ? path : null;
            }
            catch
            {
                return null;
            }
            finally
            {
                _resolving = false;
            }
        }

        // Reads set.json once per set folder; call under _manifestLock.
        private static void LoadManifest(string dir)
        {
            if (string.Equals(_manifestFor, dir, StringComparison.OrdinalIgnoreCase))
                return;
            _replaces = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _manifest = new Manifest();
            string mp = Path.Combine(dir, ManifestFile);
            if (File.Exists(mp))
            {
                try
                {
                    _manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(mp)) ?? new Manifest();
                    foreach (string f in _manifest.Replaces)
                        _replaces.Add(f.Trim());
                }
                catch (Exception ex)
                {
                    ErrorHandler.LogWarning($"Card set manifest unreadable ({mp}): {ex.Message}", "CardSet");
                }
            }
            _manifestFor = dir;
        }

        private static Manifest? ActiveManifest()
        {
            if (_resolving)
                return null;
            _resolving = true;
            try
            {
                string? dir = SetDir();
                if (dir == null)
                    return null;
                lock (_manifestLock)
                {
                    LoadManifest(dir);
                    return _manifest;
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                _resolving = false;
            }
        }

        /// <summary>True when the active set's manifest switches off this <see cref="AffixFeatures"/> key.</summary>
        public static bool FeatureOff(string key) =>
            ActiveManifest() is { } m && m.FeaturesOff.Exists(k =>
                k.Equals(key, StringComparison.OrdinalIgnoreCase) || k.Equals(AffixFeatures.AllKey, StringComparison.OrdinalIgnoreCase));

        /// <summary>False when the active set switches environmental hazards off.</summary>
        public static bool HazardsOn => ActiveManifest()?.Hazards ?? true;

        /// <summary>False when the active set switches the post-fight room search off.</summary>
        public static bool RoomSearchOn => ActiveManifest()?.RoomSearch ?? true;

        /// <summary>False when the active set stops gear from rolling cards.</summary>
        public static bool GearActionsOn => ActiveManifest()?.GearActions ?? true;

        /// <summary>True when the active set replaces <paramref name="fileName"/> (its rows are then not overlaid too).</summary>
        public static bool Replaces(string fileName) => Replacement(fileName) != null;

        /// <summary>
        /// The active set's copy of <paramref name="fileName"/> read as <typeparamref name="T"/>, or null when no set is
        /// active, it lacks the file or the file is unreadable. Loaders add these rows to the base file (2026-11-29:
        /// EnemyPrefixes.json, EnemyAffixes.json dungeons, RoomAffixes.json affixes).
        /// </summary>
        public static T? Overlay<T>(string fileName, JsonSerializerOptions options) where T : class
        {
            if (Replaces(fileName))
                return null; // the base path already is the set's copy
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
        /// Reloads what the active set replaces or overlays (cards, skill trees, loot tables, enemies, rooms, prefixes and
        /// affixes) after the set changes mid-process. Heroes already loaded keep their old cards until the game restarts.
        /// </summary>
        public static void ReloadCatalogs()
        {
            ActionLoader.ReloadActions(ActionsPath() ?? GameConstants.GetGameDataFilePath(GameConstants.ActionsJson));
            if (GameConfiguration.Instance is { } config)
                config.SkillTrees = SkillTreesConfig.TryLoadFromGameDataFile() ?? SkillTreesConfig.CreateEmpty();
            RPGGame.Data.ItemGeneration.BaseModifierRoller.Reload();
            GameDataSheetsPullService.ReloadRuntimeCachesAfterPull();
            EnemyPrefixLoader.SetForTests(null);
            AffixDataLoader.SetForTests(null, null);
            RPGGame.Combat.Rules.RuleBook.Invalidate();
        }
    }
}
