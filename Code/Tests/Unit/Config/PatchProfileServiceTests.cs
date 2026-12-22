using System;
using System.IO;
using System.Linq;
using RPGGame.Config;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Config
{
    public static class PatchProfileServiceTests
    {
        public static void RunAllTests()
        {
            Console.WriteLine("=== PatchProfileService Tests ===\n");

            int testsRun = 0, testsPassed = 0, testsFailed = 0;

            TestListAndActivePatch(ref testsRun, ref testsPassed, ref testsFailed);
            TestGameSettingsAlwaysUseDefault(ref testsRun, ref testsPassed, ref testsFailed);
            TestSanitizePatchName(ref testsRun, ref testsPassed, ref testsFailed);
            TestCreateAndSwitchPatch(ref testsRun, ref testsPassed, ref testsFailed);
            TestCreateAndSwitchBalancePatch(ref testsRun, ref testsPassed, ref testsFailed);
            TestAudioDefaultSeededFromTemplate(ref testsRun, ref testsPassed, ref testsFailed);
            TestFirstRunUsesShippedBalanceDefault(ref testsRun, ref testsPassed, ref testsFailed);
            TestShippedDefaultFallsBackWhenPatchMissing(ref testsRun, ref testsPassed, ref testsFailed);
            TestSetShippedDefaultBalancePersists(ref testsRun, ref testsPassed, ref testsFailed);
            TestFollowsShippedBalanceUnlessPicked(ref testsRun, ref testsPassed, ref testsFailed);

            TestBase.PrintSummary("PatchProfileService Tests", testsRun, testsPassed, testsFailed);
        }

        private static void TestListAndActivePatch(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestListAndActivePatch));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string gsPath = Path.Combine(root, "Patches", "GameSettings", "alpha.json");
                Directory.CreateDirectory(Path.GetDirectoryName(gsPath)!);
                File.WriteAllText(gsPath, "{}");

                var names = PatchProfileService.ListPatches(PatchCategory.GameSettings);
                TestBase.AssertTrue(names.Contains("alpha"), "lists committed patch", ref testsRun, ref testsPassed, ref testsFailed);

                string active = PatchProfileService.GetActivePatchFilePath(PatchCategory.GameSettings);
                TestBase.AssertTrue(active.EndsWith("default.json", StringComparison.OrdinalIgnoreCase),
                    "game settings always resolve to default patch path", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestGameSettingsAlwaysUseDefault(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestGameSettingsAlwaysUseDefault));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string customGs = Path.Combine(root, "Patches", "GameSettings", "custom.json");
                Directory.CreateDirectory(Path.GetDirectoryName(customGs)!);
                File.WriteAllText(customGs, "{}");

                var profile = PatchProfileService.LoadProfile();
                profile.ActiveGameSettingsPatch = "custom";
                PatchProfileService.SaveProfile(profile);

                string gsActive = PatchProfileService.GetActivePatchFilePath(PatchCategory.GameSettings);
                TestBase.AssertTrue(gsActive.EndsWith("default.json", StringComparison.OrdinalIgnoreCase),
                    "game settings always use repo default patch", ref testsRun, ref testsPassed, ref testsFailed);

                bool threw = false;
                try { PatchProfileService.SetActivePatch(PatchCategory.GameSettings, "custom"); }
                catch (InvalidOperationException) { threw = true; }
                TestBase.AssertTrue(threw, "cannot switch game settings patch locally", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestAudioDefaultSeededFromTemplate(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestAudioDefaultSeededFromTemplate));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string templateDir = Path.Combine(root, "Patches", "Audio");
                Directory.CreateDirectory(templateDir);
                File.WriteAllText(Path.Combine(templateDir, "default.template.json"),
                    "{\"masterVolume\":0.25,\"cueMap\":{\"Menu_Select\":{\"file\":\"SFX/test.wav\",\"volume\":1.0}},\"stateMusicMap\":{\"MainMenu\":\"Menu_Select\"}}");

                string active = PatchProfileService.GetActivePatchFilePath(PatchCategory.Audio);
                TestBase.AssertTrue(File.Exists(active), "creates local default audio patch", ref testsRun, ref testsPassed, ref testsFailed);
                string content = File.ReadAllText(active);
                TestBase.AssertTrue(content.Contains("SFX/test.wav"), "seeds cue bindings from template", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertFalse(content.Contains("masterVolume"), "strips bus volume from seeded patch", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestSanitizePatchName(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestSanitizePatchName));
            TestBase.AssertEqual("my-patch", PatchProfileService.SanitizePatchName(" my-patch "), "trims", ref testsRun, ref testsPassed, ref testsFailed);
            TestBase.AssertEqual("bad-name", PatchProfileService.SanitizePatchName("bad name"), "spaces become dashes", ref testsRun, ref testsPassed, ref testsFailed);
            TestBase.AssertEqual("my-audio-volumes", PatchProfileService.SanitizePatchName("my_audio_volumes"), "underscores become dashes", ref testsRun, ref testsPassed, ref testsFailed);
            TestBase.AssertEqual("my-audio-volumes", PatchProfileService.SanitizePatchName("my--audio---volumes"), "collapses repeated dashes", ref testsRun, ref testsPassed, ref testsFailed);
            bool threw = false;
            try { PatchProfileService.SanitizePatchName("   "); }
            catch { threw = true; }
            TestBase.AssertTrue(threw, "rejects empty after normalization", ref testsRun, ref testsPassed, ref testsFailed);
        }

        private static void TestCreateAndSwitchPatch(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestCreateAndSwitchPatch));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                PatchProfileService.CreatePatch(PatchCategory.Audio, "test-audio", "{\"masterVolume\":0.5}", switchActive: true);
                TestBase.AssertTrue(File.Exists(Path.Combine(root, "Patches", "Audio", "test-audio.json")), "creates patch file", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertEqual("test-audio", PatchProfileService.LoadProfile().ActiveAudioPatch, "switches active patch", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestCreateAndSwitchBalancePatch(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestCreateAndSwitchBalancePatch));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                PatchProfileService.CreatePatch(PatchCategory.Balance, "test-balance", "{\"combat\":{}}", switchActive: true);
                TestBase.AssertTrue(File.Exists(Path.Combine(root, "Patches", "Balance", "test-balance.json")), "creates balance patch file", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertEqual("test-balance", PatchProfileService.LoadProfile().ActiveBalancePatch, "switches active balance patch", ref testsRun, ref testsPassed, ref testsFailed);

                string active = PatchProfileService.GetActivePatchFilePath(PatchCategory.Balance);
                TestBase.AssertTrue(active.EndsWith("test-balance.json", StringComparison.OrdinalIgnoreCase),
                    "resolves active balance patch path", ref testsRun, ref testsPassed, ref testsFailed);

                PatchProfileService.SetActivePatch(PatchCategory.Balance, "test-balance");
                TestBase.AssertEqual("test-balance", PatchProfileService.LoadProfile().ActiveBalancePatch,
                    "SetActivePatch succeeds for balance", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestFirstRunUsesShippedBalanceDefault(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestFirstRunUsesShippedBalanceDefault));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string balanceDir = Path.Combine(root, "Patches", "Balance");
                Directory.CreateDirectory(balanceDir);
                File.WriteAllText(Path.Combine(balanceDir, "default.json"), "{\"combat\":{}}");
                File.WriteAllText(Path.Combine(balanceDir, "7-11-26.json"), "{\"combat\":{\"shipped\":true}}");
                File.WriteAllText(Path.Combine(root, ShippedPatchDefaults.FileName),
                    "{\"defaultBalancePatch\":\"7-11-26\",\"defaultAudioPatch\":\"default\"}");

                var profile = PatchProfileService.LoadProfile();
                TestBase.AssertEqual("7-11-26", profile.ActiveBalancePatch,
                    "first-run profile uses shipped balance default", ref testsRun, ref testsPassed, ref testsFailed);

                string active = PatchProfileService.GetActivePatchFilePath(PatchCategory.Balance);
                TestBase.AssertTrue(active.EndsWith("7-11-26.json", StringComparison.OrdinalIgnoreCase),
                    "active balance path resolves to shipped default", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestShippedDefaultFallsBackWhenPatchMissing(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestShippedDefaultFallsBackWhenPatchMissing));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string balanceDir = Path.Combine(root, "Patches", "Balance");
                Directory.CreateDirectory(balanceDir);
                File.WriteAllText(Path.Combine(balanceDir, "default.json"), "{\"combat\":{}}");
                File.WriteAllText(Path.Combine(root, ShippedPatchDefaults.FileName),
                    "{\"defaultBalancePatch\":\"missing-patch\",\"defaultAudioPatch\":\"default\"}");

                TestBase.AssertEqual("default", ShippedPatchDefaults.ResolveDefaultBalancePatchName(),
                    "resolve falls back to default when shipped patch file is missing",
                    ref testsRun, ref testsPassed, ref testsFailed);

                var profile = PatchProfileService.LoadProfile();
                TestBase.AssertEqual("default", profile.ActiveBalancePatch,
                    "first-run uses default when shipped patch is missing",
                    ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestSetShippedDefaultBalancePersists(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestSetShippedDefaultBalancePersists));
            string root = CreateTempGameDataRoot();
            try
            {
                PatchProfileServiceTestHooks.OverrideGameDataRoot(root);

                string balanceDir = Path.Combine(root, "Patches", "Balance");
                Directory.CreateDirectory(balanceDir);
                File.WriteAllText(Path.Combine(balanceDir, "default.json"), "{}");
                File.WriteAllText(Path.Combine(balanceDir, "season-one.json"), "{\"combat\":{}}");

                ShippedPatchDefaults.SetDefaultBalancePatch("season-one");
                ShippedPatchDefaults.InvalidateCache();

                TestBase.AssertEqual("season-one", ShippedPatchDefaults.Load().DefaultBalancePatch,
                    "persists shipped default balance name", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertEqual("season-one", ShippedPatchDefaults.ResolveDefaultBalancePatchName(),
                    "resolve returns persisted shipped default", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertTrue(File.Exists(ShippedPatchDefaults.GetFilePath()),
                    "writes ShippedPatchDefaults.json", ref testsRun, ref testsPassed, ref testsFailed);
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static void TestFollowsShippedBalanceUnlessPicked(ref int testsRun, ref int testsPassed, ref int testsFailed)
        {
            TestBase.SetCurrentTestName(nameof(TestFollowsShippedBalanceUnlessPicked));
            string root = CreateTempGameDataRoot();
            try
            {
                string balanceDir = Path.Combine(root, "Patches", "Balance");
                Directory.CreateDirectory(Path.Combine(balanceDir, "archive"));
                foreach (string name in new[] { "default", "season-one", "season-two", "mine", "archive/7-30-26" })
                    File.WriteAllText(Path.Combine(balanceDir, name + ".json"), "{}");
                string profilePath = Path.Combine(root, PatchProfileService.ProfileFileName);
                string shippedPath = Path.Combine(root, ShippedPatchDefaults.FileName);

                void Ship(string name) => File.WriteAllText(shippedPath, $"{{\"defaultBalancePatch\":\"{name}\"}}");
                void Profile(string json) => File.WriteAllText(profilePath, json);
                // A fresh launch: every cache dropped, profile read from disk.
                string Launch()
                {
                    PatchProfileServiceTestHooks.OverrideGameDataRoot(root);
                    return PatchProfileService.LoadProfile().ActiveBalancePatch;
                }

                Ship("season-one");
                Profile("{\"activeBalancePatch\":\"7-30-26\"}");
                TestBase.AssertEqual("season-one", Launch(), "old profile on a former default moves to the shipped patch", ref testsRun, ref testsPassed, ref testsFailed);
                TestBase.AssertTrue(File.ReadAllText(profilePath).Contains("season-one"), "the move is saved", ref testsRun, ref testsPassed, ref testsFailed);
                Ship("season-two");
                TestBase.AssertEqual("season-two", Launch(), "follows the next shipped default", ref testsRun, ref testsPassed, ref testsFailed);

                PatchProfileService.SetActivePatch(PatchCategory.Balance, "mine");
                Ship("season-one");
                TestBase.AssertEqual("mine", Launch(), "a picked patch stays when the default changes", ref testsRun, ref testsPassed, ref testsFailed);
                PatchProfileService.SetActivePatch(PatchCategory.Balance, "season-one");
                Ship("season-two");
                TestBase.AssertEqual("season-two", Launch(), "picking the shipped default follows it again", ref testsRun, ref testsPassed, ref testsFailed);

                Profile("{\"activeBalancePatch\":\"mine\"}");
                TestBase.AssertEqual("mine", Launch(), "old profile on a patch that never shipped stays", ref testsRun, ref testsPassed, ref testsFailed);
                Profile("{\"activeBalancePatch\":\"7-30-26\",\"followedBalancePatch\":\"season-two\"}");
                TestBase.AssertEqual("7-30-26", Launch(), "an active patch set by a tool counts as picked", ref testsRun, ref testsPassed, ref testsFailed);

                foreach (string broken in new[] { "{\"defaultBalancePatch\":\"not-here\"}", "<<<<<<< HEAD" })
                {
                    File.WriteAllText(shippedPath, broken);
                    Profile("{\"activeBalancePatch\":\"season-one\",\"followedBalancePatch\":\"season-one\"}");
                    TestBase.AssertEqual("season-one", Launch(), "a broken shipped default moves nobody", ref testsRun, ref testsPassed, ref testsFailed);
                }
            }
            finally
            {
                PatchProfileServiceTestHooks.RestoreGameDataRoot();
                try { Directory.Delete(root, true); } catch { }
            }
        }

        private static string CreateTempGameDataRoot()
        {
            string dir = Path.Combine(Path.GetTempPath(), "df-patch-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>Test-only hook to redirect patch paths without touching GameConstants.</summary>
    internal static class PatchProfileServiceTestHooks
    {
        public static void OverrideGameDataRoot(string root) =>
            PatchProfileService.SetGameDataRootForTests(root);

        /// <summary>
        /// Undo <see cref="OverrideGameDataRoot"/>: re-resolve the real GameData root and drop every cached patch path, so
        /// later suites (audio cues, settings) read the real active patches, not the deleted temp root. Call it in every
        /// finally that overrides the root.
        /// </summary>
        public static void RestoreGameDataRoot()
        {
            PatchProfileService.SetGameDataRootForTests(null!);
            GameSettings.InvalidatePatchPathCache();
            RPGGame.Audio.AudioConfig.InvalidatePatchPathCache();
            GeneralSettingsStore.InvalidateCache();
        }
    }
}
