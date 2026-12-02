using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using RPGGame.Entity.Services;

[assembly: InternalsVisibleTo("DF.Tests")]

namespace RPGGame.Utils.Testing
{
    /// <summary>
    /// Calls test suites in DF.Tests.dll by name. The game does not reference the test project, so
    /// test code stays out of DF.dll and its compile; building Code/Tests/Tests.csproj copies
    /// DF.Tests.dll next to DF.exe, and this loads it from there on first use.
    /// </summary>
    public static class TestAssembly
    {
        public const string FileName = "DF.Tests.dll";
        private const string RootNamespace = "RPGGame.Tests.";
        private static readonly object _lock = new object();
        private static Assembly? _assembly;
        private static int _depth;

        public static string NotBuiltMessage =>
            $"{FileName} was not found next to DF.exe. Build the tests first: dotnet build Code/Tests/Tests.csproj";

        /// <summary>True when DF.Tests.dll is present and loads.</summary>
        public static bool IsAvailable => TryLoad() != null;

        /// <summary>Runs a public static method, e.g. <c>Run("Runners.ComprehensiveTestRunner", "RunAllTests")</c>.</summary>
        public static void Run(string typeName, string methodName, params object?[] args) =>
            Invoke(typeName, methodName, args);

        /// <summary>Runs a public static method and returns its result.</summary>
        public static T Invoke<T>(string typeName, string methodName, params object?[] args) =>
            (T)Invoke(typeName, methodName, args)!;

        private static object? Invoke(string typeName, string methodName, object?[] args)
        {
            var assembly = TryLoad() ?? throw new InvalidOperationException(NotBuiltMessage);
            var type = assembly.GetType(RootNamespace + typeName)
                ?? throw new MissingMemberException($"{FileName} has no type {RootNamespace}{typeName}. Rebuild the tests.");
            var method = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
                .FirstOrDefault(m => m.Name == methodName && AcceptsArgCount(m, args.Length))
                ?? throw new MissingMethodException($"{type.FullName}.{methodName} with {args.Length} argument(s) was not found. Rebuild the tests.");
            // Trailing optional parameters the caller left out get their declared defaults.
            var parameters = method.GetParameters();
            var callArgs = parameters.Select((p, i) => i < args.Length ? args[i] : p.DefaultValue).ToArray();
            // Tests save throwaway heroes; keep them out of GameData so they never reach the load menu.
            string? previousSaveDir = CharacterFileManager.SaveDirectoryOverride;
            string testSaveDir = Path.Combine(Path.GetTempPath(), "DF.Tests", "Saves");
            Directory.CreateDirectory(testSaveDir);
            CharacterFileManager.SaveDirectoryOverride = testSaveDir;
            // Tests must not change the checkout's patch selection or patch files: snapshot them, restore after.
            var patchSnapshot = _depth++ == 0 ? PatchFileSnapshot.Take() : null;
            // Material currencies are off in play (2026-11-29) but their subsystem keeps its tests: run with them on; the
            // material-trigger tests turn them off for their own checks.
            var previousCurrencies = RPGGame.Combat.Rules.MaterialTrigger.CurrenciesOverride;
            RPGGame.Combat.Rules.MaterialTrigger.CurrenciesOverride = true;
            // The game ships a card set (ShippedPatchDefaults defaultCardSet, 2026-12-02); the suites use the base catalog
            // (GameData/Actions.json, SkillTrees.json) as fixture data, whatever the local settings pick. Card-set suites
            // (GroundUpCard*, EnemyRoomAffix) switch to their set themselves.
            string? previousCardSet = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            bool pinCardSet = _depth == 1 && previousCardSet != "default";
            if (pinCardSet)
            {
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", "default");
                RPGGame.Data.CardSet.ReloadCatalogs();
            }
            try
            {
                return method.Invoke(null, callArgs);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw;
            }
            finally
            {
                CharacterFileManager.SaveDirectoryOverride = previousSaveDir;
                RPGGame.Combat.Rules.MaterialTrigger.CurrenciesOverride = previousCurrencies;
                if (pinCardSet)
                {
                    System.Environment.SetEnvironmentVariable("DF_CARD_SET", previousCardSet);
                    RPGGame.Data.CardSet.ReloadCatalogs();
                }
                _depth--;
                patchSnapshot?.RestoreAndReport();
            }
        }

        private static bool AcceptsArgCount(MethodInfo method, int count)
        {
            var parameters = method.GetParameters();
            return count <= parameters.Length && parameters.Skip(count).All(p => p.IsOptional);
        }

        private static Assembly? TryLoad()
        {
            lock (_lock)
            {
                if (_assembly != null)
                    return _assembly;
                string path = Path.Combine(AppContext.BaseDirectory, FileName);
                if (!File.Exists(path))
                    return null;
                _assembly = Assembly.LoadFrom(path);
                return _assembly;
            }
        }
    }

    /// <summary>
    /// Bytes of GameData/PatchProfile.json and every GameData/Patches/**/*.json before a test run. After the run, a file a
    /// test changed or deleted is written back and named on stderr; a new file is only named.
    /// </summary>
    internal sealed class PatchFileSnapshot
    {
        private readonly string _root;
        private readonly System.Collections.Generic.Dictionary<string, byte[]> _files;

        private PatchFileSnapshot(string root, System.Collections.Generic.Dictionary<string, byte[]> files)
        {
            _root = root;
            _files = files;
        }

        public static PatchFileSnapshot? Take()
        {
            try
            {
                string root = GameConstants.ResolveGameDataPath();
                var files = new System.Collections.Generic.Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (string f in Watched(root))
                    files[f] = File.ReadAllBytes(f);
                return new PatchFileSnapshot(root, files);
            }
            catch
            {
                return null;
            }
        }

        private static System.Collections.Generic.IEnumerable<string> Watched(string root)
        {
            string profile = Path.Combine(root, "PatchProfile.json");
            if (File.Exists(profile))
                yield return Path.GetFullPath(profile);
            string patches = Path.Combine(root, "Patches");
            if (Directory.Exists(patches))
                foreach (string f in Directory.GetFiles(patches, "*.json", SearchOption.AllDirectories))
                    yield return Path.GetFullPath(f);
        }

        public void RestoreAndReport()
        {
            try
            {
                foreach (var (path, bytes) in _files)
                {
                    if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
                        continue;
                    File.WriteAllBytes(path, bytes);
                    Console.Error.WriteLine($"Test run changed {Path.GetRelativePath(_root, path)}; restored it.");
                }
                foreach (string f in Watched(_root))
                    if (!_files.ContainsKey(f))
                        Console.Error.WriteLine($"Test run created {Path.GetRelativePath(_root, f)} (left in place).");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Could not restore patch files after tests: {ex.Message}");
            }
        }
    }
}
