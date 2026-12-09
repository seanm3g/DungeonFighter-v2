using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using RPGGame;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RPGGame.UI.Avalonia;
using RPGGame.Utils;
using RPGGame.Utils.Testing;
using RPGGame.Data;

namespace RPGGame
{
    class Program
    {
        // Initialization code. Don't use any Avalonia, third-party APIs or any
        // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
        // yet and stuff might break.
        [STAThread]
        public static async Task Main(string[] args)
        {
            // Check if metrics summary is requested
            if (args.Length > 0 && args[0] == "METRICS")
            {
                BuildExecutionMetrics.PrintMetricsSummary();
                return;
            }

            // Start tracking execution time and launch time
            BuildExecutionMetrics.StartExecutionTracking();
            string executionMode = "GUI";

            if (args.Length > 0 && ShouldEnableSimulationFastPacing(args))
                SimulationPacing.EnableFastMode();

            // Any headless mode: --patch <name|path> loads that balance patch for this run only.
            if (args.Length > 0 && ShouldEnableSimulationFastPacing(args))
                RPGGame.Tuning.Profiles.FundamentalsMatrixRunner.ApplyPatchFlag(args);

            // Tool runs: one line saying which code, data and patch produced the numbers below.
            if (args.Length > 0 && ShouldEnableSimulationFastPacing(args) && !args[0].StartsWith("--", StringComparison.Ordinal)
                && args[0] != "MCP")
            {
                Console.WriteLine("Provenance: " + RPGGame.Tuning.RunProvenance.Describe());
                // A tool run on default values (patch or a base of it missing) gives numbers that look real and are not.
                _ = GameConfiguration.Instance;
                if (GameConfiguration.LoadError != null
                    && System.Environment.GetEnvironmentVariable("DF_ALLOW_DEFAULT_CONFIG") != "1")
                {
                    Console.Error.WriteLine("Stopping: the balance patch did not load, so this run would use default values. "
                        + "Set DF_ALLOW_DEFAULT_CONFIG=1 to run on default values anyway.");
                    System.Environment.ExitCode = 3;
                    return;
                }
            }

            try
            {
                // Check if MCP mode is requested
                if (args.Length > 0 && args[0] == "MCP")
                {
                    executionMode = "MCP";
                    // stdout carries the MCP protocol: keep the launch banner off it.
                    Console.SetOut(Console.Error);
                    BuildExecutionMetrics.RecordLaunchTime("MCP");
                    // Run MCP server instead of GUI
                    await RPGGame.MCP.MCPServerProgram.RunMCPServer(args);
                    return;
                }

                // Headless smoke test for MCP gameplay path
                if (args.Length > 0 && args[0].Equals("MCPSMOKE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "MCPSMOKE";
                    BuildExecutionMetrics.RecordLaunchTime("MCPSMOKE");
                    await RPGGame.Game.McpSmokeTest.RunAsync();
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PLAYTODEATH", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PLAYTODEATH";
                    BuildExecutionMetrics.RecordLaunchTime("PLAYTODEATH");
                    await RPGGame.Game.PlayUntilDeath.RunAsync();
                    return;
                }

                if (args.Length > 0 && args[0].Equals("RUNLOG", StringComparison.OrdinalIgnoreCase))
                {
                    // One headless playthrough traced step by step: RUNLOG [--class Warrior] [--max-actions-per-run N]
                    executionMode = "RUNLOG";
                    BuildExecutionMetrics.RecordLaunchTime("RUNLOG");
                    string? cls = RPGGame.Tuning.Profiles.TuningCliArgs.GetFlagValue(args, "--class");
                    var (weaponType, slot, name) = RPGGame.Tuning.ClassPlaythroughClassResolver.ResolveClasses(cls).First();
                    int maxActions = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--max-actions-per-run") ?? 2000;
                    RPGGame.Tuning.PlaythroughFightRecorder.Verbose = args.Any(x => x.Equals("--verbose", StringComparison.OrdinalIgnoreCase));
                    RPGGame.Tuning.ClassPlaythroughRunner.SmartPolicy = args.Any(x => x.Equals("--smart", StringComparison.OrdinalIgnoreCase));
                    // --bot rules | synergy traces the fast rules bot (synergy: set/skill synergy layer) instead of the basic bot.
                    string runlogBot = (RPGGame.Tuning.Profiles.TuningCliArgs.GetFlagValue(args, "--bot") ?? "").ToLowerInvariant();
                    RPGGame.Tuning.ClassPlaythroughRunner.RulesPolicy = runlogBot is "rules" or "synergy";
                    RPGGame.Tuning.PlaythroughRulesPolicy.Synergy = runlogBot == "synergy";
                    // Same mid-game setup as DUNGEONSIM: --start-level N [--hold-level] [--max-dungeons D] [--retreat-below P]
                    RPGGame.Tuning.ClassPlaythroughRunner.StartAtLevel = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--start-level") ?? 0;
                    RPGGame.Tuning.ClassPlaythroughRunner.HoldLevel = args.Any(x => x.Equals("--hold-level", StringComparison.OrdinalIgnoreCase));
                    RPGGame.Tuning.ClassPlaythroughRunner.MaxDungeons = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--max-dungeons") ?? RPGGame.Tuning.ClassPlaythroughRunner.MaxDungeons;
                    RPGGame.Tuning.ClassPlaythroughRunner.RetreatBelowHpPercent = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--retreat-below") ?? 0;
                    var run = await RPGGame.Tuning.ClassPlaythroughRunner.RunAsync(weaponType, slot, name, maxActions, line => Console.WriteLine(line));
                    Console.WriteLine($"=> {name}: level {run.FinalLevel}, dungeons {run.DungeonsCompleted}/{run.DungeonsAttempted}, {run.StopReason}");
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PLAYTODEATHBATCH", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PLAYTODEATHBATCH";
                    BuildExecutionMetrics.RecordLaunchTime("PLAYTODEATHBATCH");
                    int runsPerClass = 3;
                    if (args.Length > 1 && int.TryParse(args[1], out int parsedRuns))
                        runsPerClass = Math.Max(1, parsedRuns);
                    // --stop-at-level N: a run succeeds when the hero reaches level N (survival target).
                    RPGGame.Tuning.ClassPlaythroughRunner.StopAtLevel = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--stop-at-level") ?? 0;
                    // --bot rules | smart | basic (same bots as DUNGEONSIM); --smart is the old spelling of --bot smart.
                    // Default stays basic for old command lines; balance-check passes --bot rules (the calibration bot).
                    string pdBot = (RPGGame.Tuning.Profiles.TuningCliArgs.GetFlagValue(args, "--bot")
                        ?? (args.Any(x => x.Equals("--smart", StringComparison.OrdinalIgnoreCase)) ? "smart" : "basic")).ToLowerInvariant();
                    if (pdBot is not ("smart" or "rules" or "synergy" or "basic"))
                        throw new ArgumentException("PLAYTODEATHBATCH --bot must be smart, rules, synergy or basic.");
                    RPGGame.Tuning.ClassPlaythroughRunner.SmartPolicy = pdBot == "smart";
                    RPGGame.Tuning.ClassPlaythroughRunner.RulesPolicy = pdBot is "rules" or "synergy";
                    RPGGame.Tuning.PlaythroughRulesPolicy.Synergy = pdBot == "synergy";
                    // --retreat-below N: leave a dungeon between rooms when HP < N% of max (0 = never).
                    RPGGame.Tuning.ClassPlaythroughRunner.RetreatBelowHpPercent = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--retreat-below") ?? 0;
                    // --start-level N: raise the hero to level N with collected-loot bag at the first hub (mid-game probes).
                    RPGGame.Tuning.ClassPlaythroughRunner.StartAtLevel = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--start-level") ?? 0;
                    RPGGame.Tuning.ClassPlaythroughRunner.StartLootPerLevel = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--start-loot-per-level") ?? RPGGame.Tuning.ClassPlaythroughRunner.StartLootPerLevel;
                    int maxActions = RPGGame.Tuning.Profiles.TuningCliArgs.GetIntFlag(args, "--max-actions-per-run") ?? 500;
                    // --fights-json F: every real fight (class, level, enemy, hero actions) for per-enemy checks.
                    RPGGame.Tuning.ClassPlaythroughBatchRunner.FightsJsonPath = RPGGame.Tuning.Profiles.TuningCliArgs.GetFlagValue(args, "--fights-json");
                    await RPGGame.Game.PlayUntilDeathBatch.RunAsync(runsPerClass, maxActions, RPGGame.Tuning.Profiles.TuningCliArgs.GetFlagValue(args, "--classes"));
                    return;
                }

                // Single-fight win-rate tuning modes, removed 2026-11-04 (Documentation/BALANCE_PROCESS.md).
                if (args.Length > 0 && new[] { "PLAYTHROUGHTUNING", "TUNING", "TUNEPROFILES", "WRSOLVE", "TUNESIM", "TUNEANALYZE", "TUNEAPPLY", "LEVELSIM", "LEVELANALYZE", "LEVELAPPLY", "LEVELTUNING", "TUNETUNING" }
                    .Contains(args[0], StringComparer.OrdinalIgnoreCase))
                {
                    Console.Error.WriteLine($"{args[0]} was removed on 2026-11-04 with the single-fight win-rate tuning stack. " +
                        "Use DUNGEONSIM (Scripts/dungeon-sim.py), Scripts/bo-solve.py and Scripts/balance-scan.py; see Documentation/BALANCE_PROCESS.md.");
                    System.Environment.ExitCode = 2;
                    return;
                }

                // Check if interactive play mode is requested
                if (args.Length > 0 && args[0].Equals("PLAY", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PLAY";
                    BuildExecutionMetrics.RecordLaunchTime("PLAY");
                    // Run interactive game player using MCP tools
                    await RPGGame.Game.InteractiveMCPGamePlayer.Main(args);
                    return;
                }

                // Check if Claude AI mode is requested
                if (args.Length > 0 && args[0].Equals("CLAUDE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "CLAUDE";
                    BuildExecutionMetrics.RecordLaunchTime("CLAUDE");
                    // Run Claude AI game player with strategic decisions
                    await RPGGame.Game.ClaudeAIGamePlayer.Main(args);
                    return;
                }

                // Rule wiring tools (wiring audit 2026-11-27): lint every owner's rules / regenerate the rules reference.
                if (args.Length > 0 && args[0].Equals("RULELINT", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "RULELINT";
                    var issues = RPGGame.Combat.Rules.RuleLint.Run();
                    Console.WriteLine(RPGGame.Combat.Rules.RuleLint.Report(issues));
                    System.Environment.ExitCode = issues.Any(i => i.Severity == RPGGame.Combat.Rules.RuleLint.Error) ? 1 : 0;
                    return;
                }
                if (args.Length > 0 && args[0].Equals("RULEAUDIT", StringComparison.OrdinalIgnoreCase))
                {
                    // RULEAUDIT [out.md]: rule features sorted by what a fixed-record (on-chain) rule format needs.
                    executionMode = "RULEAUDIT";
                    var hits = RPGGame.Combat.Rules.RuleAudit.Run(out int auditLines);
                    string report = RPGGame.Combat.Rules.RuleAudit.Report(hits, auditLines);
                    if (args.Length > 1)
                        System.IO.File.WriteAllText(args[1], report);
                    Console.WriteLine(report);
                    return;
                }
                if (args.Length > 1 && args[0].Equals("RULEPARSE", StringComparison.OrdinalIgnoreCase))
                {
                    // RULEPARSE <file of rule lines>: each line's parsed fields (compare two spellings of a rule).
                    executionMode = "RULEPARSE";
                    foreach (string line in System.IO.File.ReadAllLines(args[1]))
                        Console.WriteLine(RPGGame.Combat.Rules.RuleLint.Dump(RPGGame.CrossWireRule.Parse(line.Trim(), "parse")));
                    return;
                }
                if (args.Length > 1 && args[0].Equals("RULECHECK", StringComparison.OrdinalIgnoreCase))
                {
                    // RULECHECK <corpus-format json>: every line parses and its owner may use it (content drafts, 2026-11-29).
                    executionMode = "RULECHECK";
                    var entries = RPGGame.Combat.Rules.RuleCorpus.Load(args[1]);
                    var problems = entries.SelectMany(RPGGame.Combat.Rules.RuleCorpus.Problems).ToList();
                    foreach (string problem in problems)
                        Console.WriteLine(problem);
                    Console.WriteLine($"{entries.Count} entries, {problems.Count} problems");
                    return;
                }
                if (args.Length > 0 && args[0].Equals("ONCHAINTABLES", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "ONCHAINTABLES";
                    Console.WriteLine("Wrote " + RPGGame.Combat.OnChainTables.Write(args.Length > 1 ? args[1] : null));
                    return;
                }
                if (args.Length > 0 && args[0].Equals("RULEREF", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "RULEREF";
                    Console.WriteLine("Wrote " + RPGGame.Combat.Rules.RuleReference.Write(args.Length > 1 ? args[1] : null));
                    if (args.Length <= 1)
                    {
                        Console.WriteLine("Wrote " + RPGGame.Combat.Rules.RuleGrid.Write());
                        if (RPGGame.Combat.Rules.RuleCorpus.WriteReport() is { } corpus)
                            Console.WriteLine("Wrote " + corpus);
                    }
                    return;
                }

                // Check if tuning mode is requested
                if (args.Length > 0 && args[0].Equals("STATVALUE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "STATVALUE";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.StatValueRunner.RunAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("ITEMSTATS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "ITEMSTATS";
                    System.Environment.ExitCode = RPGGame.Tuning.Profiles.LootStatsRunner.Run(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("SEQLAB", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "SEQLAB";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.SequenceLabRunner.RunSeqLabAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("CARDSNAP", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "CARDSNAP";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.CardSnapshotRunner.RunAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("ACTIONVALUE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "ACTIONVALUE";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.SequenceLabRunner.RunActionValueAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("SKILLVALUE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "SKILLVALUE";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.SkillValueRunner.RunAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("BUILDLAB", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "BUILDLAB";
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.BuildLadderRunner.RunAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("DUNGEONSIM", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "DUNGEONSIM";
                    System.Environment.ExitCode = await RPGGame.Tuning.DungeonSimRunner.RunAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("FIGHTLOG", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "FIGHTLOG";
                    BuildExecutionMetrics.RecordLaunchTime("FIGHTLOG");
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.FundamentalsMatrixRunner.RunFightLogAsync(args);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("FUNDMATRIX", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "FUNDMATRIX";
                    BuildExecutionMetrics.RecordLaunchTime("FUNDMATRIX");
                    System.Environment.ExitCode = await RPGGame.Tuning.Profiles.FundamentalsMatrixRunner.RunAsync(args);
                    return;
                }

                // Check if unit test suite is requested (run-tests.bat / run-tests.ps1)
                if (args.Length > 0 && (args[0] == "--run-tests" || args.Any(a => a == "--run-tests")))
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    TestAssembly.Run("Runners.ComprehensiveTestRunner", "RunAllTests");
                    System.Environment.ExitCode = TestAssembly.Invoke<int>("Runners.ComprehensiveTestRunner", "ExitCode");
                    // stderr: a test that swaps Console.Out can swallow the stdout summary.
                    Console.Error.WriteLine(TestAssembly.Invoke<string>("Runners.ComprehensiveTestRunner", "SummaryLine"));
                    return;
                }

                if (args.Length > 0 && args[0] == "--run-data-tests")
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    TestAssembly.Run("Runners.DataSystemTestRunner", "RunAllTests");
                    return;
                }

                if (args.Length > 0 && args[0] == "--run-game-system-tests")
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    TestAssembly.Run("Runners.GameSystemTestRunner", "RunAllTests");
                    return;
                }

                if (args.Length > 0 && args[0] == "--list-test-suites")
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    TestAssembly.Run("Runners.FilteredTestRunner", "ListSuites");
                    return;
                }

                if (args.Length > 0 && args[0] == "--run-test-filter")
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    string filter = args.Length > 1 ? string.Join(' ', args.Skip(1)) : "";
                    System.Environment.ExitCode = TestAssembly.Invoke<int>("Runners.FilteredTestRunner", "Run", filter);
                    return;
                }


                // Check if test mode is requested (battle comparison)
                if (args.Length > 0 && args[0] == "TEST")
                {
                    executionMode = "TEST";
                    BuildExecutionMetrics.RecordLaunchTime("TEST");
                    // Run test battle comparison
                    await TestAssembly.Invoke<Task>("TestBattleComparison", "Main", new object[] { args });
                    return;
                }

                if (args.Length > 0 && args[0].Equals("AUDIT_ACTIONS_HEADERS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "AUDIT_ACTIONS_HEADERS";
                    BuildExecutionMetrics.RecordLaunchTime("AUDIT_ACTIONS_HEADERS");
                    string csvPathOrUrl = args.Length > 1
                        ? args[1]
                        : (RPGGame.Data.SheetsConfig.Load().ActionsSheetUrl
                           ?? "https://docs.google.com/spreadsheets/d/1bN3vmkQGdbO_4TkdgRXy_5KeuxUAcPtuarzSOOAyArc/export?format=csv&gid=2020359111");
                    await RPGGame.Data.SpreadsheetParserRunner.AuditHeadersAsync(csvPathOrUrl);
                    return;
                }

                // Check if parse mode is requested (for spreadsheet parser)
                if (args.Length > 0 && args[0].Equals("PARSE", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PARSE";
                    BuildExecutionMetrics.RecordLaunchTime("PARSE");
                    // Run spreadsheet parser — default URL from SheetsConfig (matches live edit layout)
                    string csvPathOrUrl = args.Length > 1
                        ? args[1]
                        : (RPGGame.Data.SheetsConfig.Load().ActionsSheetUrl
                           ?? "https://docs.google.com/spreadsheets/d/1bN3vmkQGdbO_4TkdgRXy_5KeuxUAcPtuarzSOOAyArc/export?format=csv&gid=2020359111");
                    string outputPath = args.Length > 2 ? args[2] : "GameData/Actions.json";
                    await RPGGame.Data.SpreadsheetParserRunner.ParseAndGenerateAsync(csvPathOrUrl, outputPath);
                    return;
                }

                // Check if update actions mode is requested (for updating from Google Sheets)
                if (args.Length > 0 && args[0].Equals("UPDATE_ACTIONS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "UPDATE_ACTIONS";
                    BuildExecutionMetrics.RecordLaunchTime("UPDATE_ACTIONS");
                    // Update Actions.json from Google Sheets
                    string? googleSheetsUrl = args.Length > 1 ? args[1] : null;
                    string? outputPath = args.Length > 2 ? args[2] : null;
                    await RPGGame.Data.ActionUpdateService.UpdateFromGoogleSheetsAsync(googleSheetsUrl, outputPath);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PUSH_ACTIONS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PUSH_ACTIONS";
                    BuildExecutionMetrics.RecordLaunchTime("PUSH_ACTIONS");
                    await RPGGame.Data.ActionSheetsPushService.PushActionsToGoogleSheetsAsync();
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PUSH_ACTION_MODEL", StringComparison.OrdinalIgnoreCase))
                {
                    // PUSH_ACTION_MODEL [tab] [actionsJson] [pushConfig]: card model (body + rules) to its own tab.
                    executionMode = "PUSH_ACTION_MODEL";
                    await RPGGame.Data.ActionModelSheetPush.PushAsync(
                        args.Length > 1 ? args[1] : null, args.Length > 2 ? args[2] : null, args.Length > 3 ? args[3] : null);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PUSH_SHEETS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PUSH_SHEETS";
                    BuildExecutionMetrics.RecordLaunchTime("PUSH_SHEETS");
                    var pushResult = await RPGGame.Data.GameDataSheetsPushService.PushAllGameDataSheetsAsync();
                    foreach (string line in pushResult.SummaryLines)
                        Console.WriteLine(line);
                    return;
                }

                if (args.Length > 0 && args[0].Equals("PULL_SHEETS", StringComparison.OrdinalIgnoreCase))
                {
                    executionMode = "PULL_SHEETS";
                    BuildExecutionMetrics.RecordLaunchTime("PULL_SHEETS");
                    await RPGGame.Data.GameDataSheetsPullService.PullAllFromSheetsConfigAsync();
                    return;
                }

                // Launch Avalonia GUI (execution time tracked until app closes)
                // Launch time will be recorded when the window is ready
                const string guiMutexName = "DungeonFighter-v2-GUI-SingleInstance";
                using var guiMutex = new Mutex(true, guiMutexName, out bool createdNewGuiInstance);
                if (!createdNewGuiInstance)
                {
                    Console.WriteLine("Dungeon Fighter is already running.");
                    return;
                }

                // Only real play feeds the History log; test runs and headless bots stay out of it.
                FighterHistory.RecordingEnabled = true;
                StableRosterSync.Enabled = true;
                StartupTimeline.Mark("Main: starting Avalonia");
                BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            }
            finally
            {
                // Stop tracking execution time (only for non-GUI modes)
                // GUI mode will track until the application closes
                if (executionMode != "GUI")
                {
                    BuildExecutionMetrics.StopExecutionTracking(executionMode);
                }
            }
        }

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
                .WithInterFont()
                .LogToTrace();

        // Utility methods that are still needed by other classes
        public static async Task<WeaponItem?> CreateFallbackWeaponAsync(int playerLevel)
        {
            try
            {
                // Try to load weapon data and create a tier 1 weapon as fallback
                string? filePath = FindGameDataFile("Weapons.json");
                if (filePath == null)
                {
                    Console.WriteLine("   ERROR: Weapons.json file not found in any expected location");
                    return null;
                }

                string json = await File.ReadAllTextAsync(filePath);
                var options = new System.Text.Json.JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };
                var weaponData = System.Text.Json.JsonSerializer.Deserialize<List<WeaponData>>(json, options);
                if (weaponData == null)
                {
                    Console.WriteLine("   ERROR: Failed to deserialize weapon data from Weapons.json");
                    return null;
                }

                // Find a tier 1 weapon
                var tier1Weapons = weaponData.Where(w => w.Tier == 1).ToList();
                if (!tier1Weapons.Any())
                {
                    Console.WriteLine($"   ERROR: No Tier 1 weapons found in Weapons.json (total weapons: {weaponData.Count})");
                    return null;
                }

                // Pick a random tier 1 weapon
                var random = RandomUtility.Ambient;
                var selectedWeapon = tier1Weapons[random.Next(tier1Weapons.Count)];

                var weapon = ItemGenerator.GenerateWeaponItem(selectedWeapon);
                weapon.Rarity = "Common";

                return weapon;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"   ERROR: Exception in CreateFallbackWeapon: {ex.Message}");
                return null;
            }
        }

        public static string? FindGameDataFile(string fileName)
        {
            // Try current directory first
            if (File.Exists(fileName)) return fileName;
            
            // Try GameData subdirectory
            string gameDataPath = Path.Combine("GameData", fileName);
            if (File.Exists(gameDataPath)) return gameDataPath;
            
            // Try parent directory + GameData
            string parentGameDataPath = Path.Combine("..", "GameData", fileName);
            if (File.Exists(parentGameDataPath)) return parentGameDataPath;
            
            return null;
        }

        private static bool ShouldEnableSimulationFastPacing(string[] args)
        {
            if (args.Length == 0)
                return false;

            string cmd = args[0];
            if (cmd.StartsWith("--run-", StringComparison.OrdinalIgnoreCase)
                || cmd.Equals("--list-test-suites", StringComparison.OrdinalIgnoreCase))
                return true;

            return cmd.ToUpperInvariant() switch
            {
                "MCP" or "MCPSMOKE" or "PLAYTODEATH" or "PLAYTODEATHBATCH" or "RUNLOG" or "PLAYTHROUGHTUNING"
                    or "TUNESIM" or "FUNDMATRIX" or "FIGHTLOG" or "SEQLAB" or "ITEMSTATS" or "WRSOLVE" or "STATVALUE" or "ACTIONVALUE" or "SKILLVALUE" or "BUILDLAB" or "DUNGEONSIM" or "TUNEANALYZE" or "TUNEAPPLY" or "TUNETUNING" or "TUNEPROFILES"
                    or "LEVELSIM" or "LEVELANALYZE" or "LEVELAPPLY" or "LEVELTUNING" or "TEST" or "RULELINT" or "RULEREF" or "ONCHAINTABLES" or "RULEAUDIT" or "RULEPARSE" or "RULECHECK" => true,
                _ => false
            };
        }
        
    }
}
