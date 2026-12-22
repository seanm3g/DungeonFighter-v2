using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using RPGGame.Config;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Config
{
    /// <summary>
    /// One patch fixes balance, cards and skill trees (<c>"cardSet"</c>, 2026-12-22), and a settings reset leaves no local
    /// choice behind that changes gameplay.
    /// </summary>
    public static class PatchCardSetTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Patch card set Tests ===\n");
            _run = _passed = _failed = 0;
            CardSetComesFromTheChain();
            PatchBeatsLocalSetting();
            NamedSetsExist();
            ResetClearsEveryGameSetting();
            TestBase.PrintSummary("Patch card set Tests", _run, _passed, _failed);
        }

        private static void CardSetComesFromTheChain()
        {
            TestBase.SetCurrentTestName(nameof(CardSetComesFromTheChain));
            string dir = Path.Combine(Path.GetTempPath(), "df-patch-set-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string Write(string name, string json)
                {
                    string path = Path.Combine(dir, name + ".json");
                    File.WriteAllText(path, json);
                    return path;
                }
                string root = Write("root", "{\"cardSet\":\"set-a\"}");
                string child = Write("child", "{\"base\":\"root\"}");
                string other = Write("other", "{\"base\":\"child\",\"cardSet\":\"set-b\"}");
                string none = Write("none", "{}");
                string broken = Write("broken", "{\"base\":\"not-here\"}");
                TestBase.AssertEqual("set-a", BalancePatchOverlay.GetCardSet(root), "a patch names its card set", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual("set-a", BalancePatchOverlay.GetCardSet(child), "an overlay takes its base's", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual("set-b", BalancePatchOverlay.GetCardSet(other), "an overlay can name another", ref _run, ref _passed, ref _failed);
                TestBase.AssertTrue(BalancePatchOverlay.GetCardSet(none) == null, "no card set named = null", ref _run, ref _passed, ref _failed);
                TestBase.AssertTrue(BalancePatchOverlay.GetCardSet(broken) == null, "a broken chain = null", ref _run, ref _passed, ref _failed);
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void PatchBeatsLocalSetting()
        {
            TestBase.SetCurrentTestName(nameof(PatchBeatsLocalSetting));
            string? env = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            string? setting = GameSettings.Instance.CardSet;
            string before = PatchProfileService.LoadProfile().ActiveBalancePatch;
            string? named = PatchProfileService.ListPatches(PatchCategory.Balance).FirstOrDefault(n =>
                BalancePatchOverlay.GetCardSet(PatchProfileService.GetPatchFilePath(PatchCategory.Balance, n)) != null);
            if (named == null)
                return;
            string set = BalancePatchOverlay.GetCardSet(PatchProfileService.GetPatchFilePath(PatchCategory.Balance, named))!;
            string? plain = PatchProfileService.ListPatches(PatchCategory.Balance).FirstOrDefault(n =>
                BalancePatchOverlay.GetCardSet(PatchProfileService.GetPatchFilePath(PatchCategory.Balance, n)) == null);
            try
            {
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", null);
                GameSettings.Instance.CardSet = "default";
                PatchProfileService.SetActivePatch(PatchCategory.Balance, named);
                TestBase.AssertEqual(set, CardSet.ActiveId, "the patch's set wins over the local setting", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(set, GameConfiguration.Instance.CardSet, "Save As keeps the set", ref _run, ref _passed, ref _failed);
                TestBase.AssertTrue(CardSet.FilePath(GameConstants.SkillTreesJson)?.Contains(set) == true, "skill trees come from the patch's set", ref _run, ref _passed, ref _failed);
                if (plain != null)
                {
                    PatchProfileService.SetActivePatch(PatchCategory.Balance, plain);
                    TestBase.AssertTrue(CardSet.ActiveId == null, "a patch without a set leaves the local setting in charge", ref _run, ref _passed, ref _failed);
                }
            }
            finally
            {
                PatchProfileService.SetActivePatch(PatchCategory.Balance, before);
                GameSettings.Instance.CardSet = setting;
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", env);
                CardSet.ReloadCatalogs();
            }
        }

        private static void NamedSetsExist()
        {
            TestBase.SetCurrentTestName(nameof(NamedSetsExist));
            foreach (string name in PatchProfileService.ListPatches(PatchCategory.Balance))
            {
                string path = PatchProfileService.GetPatchFilePath(PatchCategory.Balance, name);
                if (BalancePatchOverlay.GetCardSet(path) is not { } set || set == "default")
                    continue;
                string dir = GameConstants.GetGameDataFilePath(Path.Combine(CardSet.Folder, set));
                TestBase.AssertTrue(File.Exists(Path.Combine(dir, GameConstants.ActionsJson)), $"{name}: card set {set} is here", ref _run, ref _passed, ref _failed);
            }
        }

        /// <summary>Changes every setting away from its default, so a setting added later but left out of the reset fails here.</summary>
        private static void ResetClearsEveryGameSetting()
        {
            TestBase.SetCurrentTestName(nameof(ResetClearsEveryGameSetting));
            GameSettings Dirty(int by)
            {
                var s = new GameSettings();
                foreach (var p in typeof(GameSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
                {
                    object? v = p.GetValue(s);
                    if (p.PropertyType == typeof(bool)) p.SetValue(s, by == 1 ? !(bool)v! : v);
                    else if (p.PropertyType == typeof(double)) p.SetValue(s, (double)v! + by);
                    else if (p.PropertyType == typeof(int)) p.SetValue(s, (int)v! + by);
                    else if (p.PropertyType == typeof(int?)) p.SetValue(s, by);
                    else if (p.PropertyType == typeof(string)) p.SetValue(s, "changed" + by);
                    else TestBase.AssertTrue(false, $"{p.Name}: teach this test its type", ref _run, ref _passed, ref _failed);
                }
                s.ResetToDefaults();
                return s;
            }
            string a = JsonSerializer.Serialize(Dirty(1)), b = JsonSerializer.Serialize(Dirty(2));
            TestBase.AssertEqual(a, b, "two different setups are the same after a reset", ref _run, ref _passed, ref _failed);
            var reset = Dirty(1);
            TestBase.AssertTrue(reset.CardSet == null && reset.ActionsActiveSetMaxTier == null && reset.EnemyHealthMultiplier == 1 && reset.PlayerHealthMultiplier == 1,
                "nothing local still changes gameplay", ref _run, ref _passed, ref _failed);
        }
    }
}
