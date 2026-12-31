using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Tests;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Runs named test suites matching a substring filter.
    /// Used by <c>dotnet run -- --run-test-filter &lt;pattern&gt;</c>.
    /// </summary>
    public static class FilteredTestRunner
    {
        public sealed class TestSuiteEntry
        {
            public TestSuiteEntry(string runner, string name, System.Action execute)
            {
                Runner = runner;
                Name = name;
                Execute = execute;
            }

            public string Runner { get; }
            public string Name { get; }
            public System.Action Execute { get; }
        }

        public static int Run(string? filter)
        {
            TestResultCollector.Clear();
            TestBase.ClearBalancePacingForTests();

            if (string.IsNullOrWhiteSpace(filter))
            {
                PrintUsage();
                return 1;
            }

            string? runnerPrefix = null;
            string pattern = filter.Trim();
            int colon = pattern.IndexOf(':');
            if (colon > 0)
            {
                runnerPrefix = pattern[..colon].Trim();
                pattern = pattern[(colon + 1)..].Trim();
            }

            if (pattern.Equals("list", StringComparison.OrdinalIgnoreCase)
                && runnerPrefix == null)
            {
                ListSuites();
                return 0;
            }

            var catalog = BuildCatalog();
            var scoped = catalog
                .Where(entry => runnerPrefix == null
                                || entry.Runner.Equals(runnerPrefix, StringComparison.OrdinalIgnoreCase))
                .ToList();
            // An exact suite name runs just that suite; otherwise substring matches.
            var matches = scoped.Where(entry => TestRunFilter.IsExact(entry.Name, pattern)).ToList();
            if (matches.Count == 0)
                matches = scoped.Where(entry => TestRunFilter.Matches(entry.Name, pattern)).ToList();
            // Any test class with a static RunAllTests() can be run by its exact name, listed here or not.
            if (matches.Count == 0 && runnerPrefix == null && FindSuiteClass(pattern) is { } suiteType)
                matches.Add(new TestSuiteEntry("class", suiteType.Name,
                    () => suiteType.GetMethod("RunAllTests", Type.EmptyTypes)!.Invoke(null, null)));

            if (matches.Count == 0)
            {
                Console.WriteLine($"No test suites matched filter '{filter}'.");
                Console.WriteLine();
                ListSuites(pattern);
                return 1;
            }

            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine($"  FILTERED TEST RUN: {filter}");
            Console.WriteLine($"  Suites matched: {matches.Count}");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            foreach (var entry in matches)
            {
                Console.WriteLine($"=== {entry.Runner} / {entry.Name} ===\n");
                entry.Execute();
                Console.WriteLine();
            }

            var (total, passed, failed, successRate) = TestResultCollector.GetStatistics();
            Console.WriteLine("=== Filtered Test Run Summary ===");
            Console.WriteLine($"Total Tests: {total}");
            Console.WriteLine($"Passed: {passed}");
            Console.WriteLine($"Failed: {failed}");
            Console.WriteLine($"Success Rate: {successRate:F1}%");
            Console.WriteLine(failed == 0 ? "\n✅ All matched tests passed!" : $"\n❌ {failed} test(s) failed");

            return failed > 0 ? 1 : 0;
        }

        public static void ListSuites(string? highlight = null)
        {
            Console.WriteLine("Available test suites (use with --run-test-filter <pattern>):");
            Console.WriteLine("  Runners: game-system, data, mcp, comprehensive (prefix with runner:, e.g. game-system:Fundamentals)");
            Console.WriteLine();

            string? lastRunner = null;
            foreach (var entry in BuildCatalog().OrderBy(e => e.Runner).ThenBy(e => e.Name))
            {
                if (entry.Runner != lastRunner)
                {
                    Console.WriteLine($"[{entry.Runner}]");
                    lastRunner = entry.Runner;
                }

                string marker = highlight != null && TestRunFilter.Matches(entry.Name, highlight) ? " *" : "";
                Console.WriteLine($"  {entry.Name}{marker}");
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("Usage:");
            Console.WriteLine("  dotnet run -- --run-test-filter <pattern>");
            Console.WriteLine("  dotnet run -- --list-test-suites");
            Console.WriteLine();
            Console.WriteLine("Examples:");
            Console.WriteLine("  dotnet run -- --run-test-filter FundamentalsSimulation");
            Console.WriteLine("  dotnet run -- --run-test-filter EnemyProgression");
            Console.WriteLine("  dotnet run -- --run-test-filter game-system:Tuning");
            Console.WriteLine("  dotnet run -- --run-test-filter \"High WR\"   (matches suite names only)");
        }

        /// <summary>A test class (in DF.Tests) named <paramref name="name"/> (with or without "Tests") that has a static RunAllTests().</summary>
        private static Type? FindSuiteClass(string name) =>
            typeof(FilteredTestRunner).Assembly.GetTypes()
                .Where(t => t.IsClass && t.IsAbstract && t.IsSealed && TestRunFilter.IsExact(t.Name, name)
                            && t.GetMethod("RunAllTests", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static, Type.EmptyTypes) != null)
                .OrderBy(t => t.FullName, StringComparer.Ordinal)
                .FirstOrDefault();

        private static IReadOnlyList<TestSuiteEntry> BuildCatalog()
        {
            var list = new List<TestSuiteEntry>();
            list.AddRange(GameSystemTestRunner.GetSuiteEntries());
            list.AddRange(DataSystemTestRunner.GetSuiteEntries());
            list.AddRange(MCPSystemTestRunner.GetSuiteEntries());
            list.Add(new TestSuiteEntry("data", "ActionBonusMechanics", () => RPGGame.Tests.Unit.Data.ActionBonusMechanicsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "ActionBonusMechanicsFlow", RunActionBonusMechanicsFlow));
            list.Add(new TestSuiteEntry("data", "JsonArraySheetConverterEnemies", RunJsonArraySheetConverterEnemies));
            list.Add(new TestSuiteEntry("data", "JsonArraySheetConverterWeapons", RunJsonArraySheetConverterWeapons));
            list.Add(new TestSuiteEntry("data", "ActionCadenceEditorSync", () => RPGGame.Tests.Unit.Data.ActionCadenceEditorSyncTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CadenceCardLineFormatter", () => RPGGame.Tests.Unit.UI.CadenceCardLineFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DungeonThemeColors", () => RPGGame.Tests.Unit.UI.DungeonThemeColorsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ItemTooltipFormatter", () => RPGGame.Tests.Unit.UI.ItemTooltipFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ItemStatFormatter", () => RPGGame.Tests.Unit.UI.ItemStatFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ItemComparisonTable", () => RPGGame.Tests.Unit.UI.ItemComparisonTableTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "LeftPanelTooltipBuilder", () => RPGGame.Tests.Unit.UI.LeftPanelTooltipBuilderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "InventoryAffixSynergy", () => RPGGame.Tests.Unit.UI.InventoryAffixSynergyTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "LeftPanelSectionVisibility", () => RPGGame.Tests.Unit.UI.LeftPanelSectionVisibilityTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "LeftPanelViewport", () => RPGGame.Tests.Unit.UI.LeftPanelViewportTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "StatsPanelStateManager", () => RPGGame.Tests.Unit.UI.StatsPanelStateManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ColoredTextBuilder", () => RPGGame.Tests.Unit.ColoredTextBuilderTest.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ColoredTextMerger", () => RPGGame.Tests.Unit.ColoredTextMergerTest.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextDelayConfiguration", () => RPGGame.Tests.Unit.TextDelayConfigurationTest.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "BattleNarrativeManagers", () => RPGGame.BattleNarrativeManagersTest.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ScreenTransitionProtocol", () => RPGGame.Tests.UI.ScreenTransitionProtocolTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "HoverTooltipDetailState", () => RPGGame.Tests.Unit.UI.HoverTooltipDetailStateTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "HoverTooltipDrawing", () => RPGGame.Tests.Unit.UI.HoverTooltipDrawingTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "StatusEffectDisplayLines", () => RPGGame.Tests.Unit.UI.StatusEffectDisplayLinesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "InventoryRightPanelLayout", () => RPGGame.Tests.Unit.UI.InventoryRightPanelLayoutTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatActionStripBuilder", () => RPGGame.Tests.Unit.UI.CombatActionStripBuilderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatLogProseHover", () => RPGGame.Tests.Unit.UI.CombatLogProseHoverTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatLogDualView", () => RPGGame.Tests.Unit.UI.CombatLogDualViewTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatLogCopyInput", () => RPGGame.Tests.Unit.UI.CombatLogCopyInputTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatLogDisplay", () => RPGGame.Tests.Unit.CombatLogDisplayTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "BlockMessageCollector", () => RPGGame.Tests.Unit.UI.BlockDisplay.BlockMessageCollectorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "HeroDefenseHudFormatter", () => RPGGame.Tests.Unit.UI.HeroDefenseHudFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "StatTooltipFormatter", () => RPGGame.Tests.Unit.UI.StatTooltipFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionCardConsistency", () => RPGGame.Tests.Unit.Data.ActionCardConsistencyTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionCardExternalBonusCollector",() => RPGGame.Tests.Unit.UI.ActionCardExternalBonusCollectorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TitleScreenAsciiSpacing", () => RPGGame.Tests.Unit.UI.TitleScreen.TitleScreenAsciiSpacingTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TitleScreenAnimation", () => RPGGame.Tests.Unit.UI.TitleScreen.TitleScreenAnimationTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TitleToMenuBootstrap", () => RPGGame.Tests.Unit.UI.TitleScreen.TitleToMenuBootstrapTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "LayoutConstantsCenterPanelHit", () => RPGGame.Tests.Unit.UI.LayoutConstantsCenterPanelHitTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "EffectiveVisibleWidth", () => RPGGame.Tests.Unit.UI.EffectiveVisibleWidthRegressionTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CenterColumnTextZoom", () => RPGGame.Tests.Unit.UI.CenterColumnTextZoomTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DungeonSelectionHoverLayout", () => RPGGame.Tests.Unit.UI.DungeonSelectionHoverLayoutTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "WeaponSelectionRenderer", () => RPGGame.Tests.Unit.UI.WeaponSelectionRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "MainWindowStartupSizing", () => RPGGame.Tests.Unit.UI.MainWindowStartupSizingTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "PreWeaponPathIntroRenderer", () => RPGGame.Tests.Unit.UI.PreWeaponPathIntroRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextAnimationCompositor", () => RPGGame.Tests.Unit.UI.TextAnimationCompositorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ColoredTextCoordinator", () => RPGGame.Tests.Unit.UI.ColoredTextCoordinatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TravelRouteColoredTextFormatter", () => RPGGame.Tests.Unit.UI.TravelRouteColoredTextFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DeathScreenRenderer", () => RPGGame.Tests.Unit.UI.DeathScreenRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ColorSystemApplication", () => RPGGame.Tests.Unit.ColorSystemApplicationTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DungeonCompletionHandler", () => RPGGame.Tests.Unit.Game.Handlers.DungeonCompletionHandlerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("actions", "ActionMechanics", () => RPGGame.Tests.Unit.Data.ActionMechanicsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("actions", "ActionSequence", () => RPGGame.Tests.Unit.ActionSequenceTests.RunAllTests()));
            list.Add(new TestSuiteEntry("actions", "ActionSystem", () => RPGGame.Tests.Unit.ActionSystemTests.RunAllTests()));
            list.Add(new TestSuiteEntry("items", "GearActionNames", () => RPGGame.Tests.Unit.GearActionNamesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "WindSwayField", () => RPGGame.Tests.Unit.UI.WindSwayFieldTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "InteractiveTextHighlight", () => RPGGame.Tests.Unit.UI.InteractiveTextHighlightTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextClickBurstField", () => RPGGame.Tests.Unit.UI.TextClickBurstFieldTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextEmphasisPulseField", () => RPGGame.Tests.Unit.UI.TextEmphasisPulseFieldTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "EmphasisExplosionGif", () => RPGGame.Tests.Unit.UI.EmphasisExplosionGifTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionTextEmphasisWordLocator", () => RPGGame.Tests.Unit.UI.ActionTextEmphasisWordLocatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionTextEmphasisTrigger", () => RPGGame.Tests.Unit.UI.ActionTextEmphasisTriggerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StatusCombatModifiers", () => RPGGame.Tests.Unit.Combat.StatusCombatModifiersTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ArchetypeCombat", () => RPGGame.Tests.Unit.Combat.ArchetypeCombatTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "EnemyIdentity", () => RPGGame.Tests.Unit.Combat.EnemyIdentityTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "EnemyRoomAffix", () => RPGGame.Tests.Unit.World.EnemyRoomAffixTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "EnemyActionSequence", () => RPGGame.Tests.Unit.Combat.EnemyActionSequenceTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ClassTags", () => RPGGame.Tests.Unit.ClassTagsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ClassTreeEffects", () => RPGGame.Tests.Unit.ClassTreeEffectsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CustomNodeRules", () => RPGGame.Tests.Unit.CustomNodeRulesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "RuleEngineOrder", () => RPGGame.Tests.Unit.RuleEngineOrderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ActionRules", () => RPGGame.Tests.Unit.ActionRulesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StatusTriggerSkill", () => RPGGame.Tests.Unit.StatusTriggerSkillTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "SynergyPass", () => RPGGame.Tests.Unit.Combat.SynergyPassTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "GrantVerb", () => RPGGame.Tests.Unit.Combat.GrantVerbTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "RuleParser", () => RPGGame.Tests.Unit.Combat.RuleParserTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "MixedMaterials", () => RPGGame.Tests.Unit.MixedMaterialsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "HybridTrees", () => RPGGame.Tests.Unit.HybridTreesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "BuildGlue", () => RPGGame.Tests.Unit.Combat.BuildGlueTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ThresholdManager", () => RPGGame.Tests.Unit.Combat.ThresholdManagerTests.RunAllTests()));            list.Add(new TestSuiteEntry("combat", "ActionTextEffectCatalog", () => RPGGame.Tests.Unit.Combat.ActionTextEffectCatalogTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ActionTextEmphasisTypewriter", () => RPGGame.Tests.Unit.Combat.ActionTextEmphasisTypewriterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "GameFonts", () => RPGGame.Tests.Unit.UI.GameFontsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CanvasPrimitiveStacking", () => RPGGame.Tests.Unit.UI.CanvasPrimitiveStackingTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "KeyInputConverter", () => RPGGame.Tests.Unit.UI.KeyInputConverterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "NarrativeVideoCellMask", () => RPGGame.Tests.Unit.UI.NarrativeVideoCellMaskTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "HotkeyHelpCatalog", () => RPGGame.Tests.Unit.UI.HotkeyHelpCatalogTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "MenuMouseScrollHint", () => RPGGame.Tests.Unit.UI.MenuMouseScrollHintTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DungeonCompletionRenderer", () => RPGGame.Tests.Unit.UI.DungeonCompletionRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "Dungeon", () => RPGGame.Tests.Unit.World.DungeonTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "DungeonMapGenerator", () => RPGGame.Tests.Unit.World.DungeonMapGeneratorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "DungeonTraversalStrategy", () => RPGGame.Tests.Unit.World.DungeonTraversalStrategyTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "Environment", () => RPGGame.Tests.Unit.World.EnvironmentTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "DungeonManager", () => RPGGame.Tests.Unit.World.DungeonManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "TravelSystem", () => RPGGame.Tests.Unit.World.TravelSystemTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "FeatureScenario", () => RPGGame.Tests.Unit.FeatureScenarioTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "DungeonEnemyGeneration", () => RPGGame.Tests.Unit.DungeonEnemyGenerationTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "RoomGenerator", () => RPGGame.Tests.Unit.World.RoomGeneratorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionBonusBorderShimmer", () => RPGGame.Tests.Unit.UI.ActionBonusBorderShimmerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ComboTension", () => RPGGame.Tests.Unit.UI.ComboTensionTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatTransitionWipe", () => RPGGame.Tests.Unit.UI.CombatTransitionWipeTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ThresholdBarFeedback", () => RPGGame.Tests.Unit.UI.ThresholdBarFeedbackTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "HeroActionStripFeedback", () => RPGGame.Tests.Unit.UI.HeroActionStripFeedbackTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionsTabManager", () => RPGGame.Tests.Unit.UI.ActionsTabManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "ActionSetVisibility", () => RPGGame.Tests.Unit.Data.ActionSetVisibilityTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "ActionMechanicsRegistry", () => RPGGame.Tests.Unit.Data.ActionMechanicsRegistryTests.RunAll()));
            list.Add(new TestSuiteEntry("data", "ActionMechanicsCadenceMatrix", () => RPGGame.Tests.Unit.Data.ActionMechanicsCadenceMatrixTests.RunAll()));
            list.Add(new TestSuiteEntry("data", "ActionExecutionFlow", () => RPGGame.Tests.Unit.ActionExecutionFlowTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatDelayManager", () => RPGGame.Tests.Unit.Combat.CombatDelayManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("config", "CharacterRevealRhythmCalculator", () => RPGGame.Tests.Unit.Config.CharacterRevealRhythmCalculatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatUiMuteScope", () => RPGGame.Tests.Unit.Combat.CombatUiMuteScopeTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "HealthBarDeltaDamageHint", () => RPGGame.Tests.Unit.Combat.HealthBarDeltaDamageHintTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatEffectsSimplified", () => RPGGame.Tests.Unit.Combat.CombatEffectsSimplifiedTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ActionTriggerGate", () => RPGGame.Tests.Unit.ActionTriggerGateTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "MaterialSet", () => RPGGame.Tests.Unit.Combat.MaterialSetControllerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "MaterialSetTempo", () => RPGGame.Tests.Unit.Combat.MaterialSetTempoTests.RunAllTests()));
            list.Add(new TestSuiteEntry("world", "EnemyPrefix", () => RPGGame.Tests.Unit.World.EnemyPrefixTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "LeatherSetBonus", () => RPGGame.Tests.Unit.Combat.LeatherSetBonusTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CharmAnimal", () => RPGGame.Tests.Unit.Combat.CharmAndAnimalLadderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ActionTriggerBundleApplicator", () => RPGGame.Tests.Unit.ActionTriggerBundleApplicatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StripMutation", () => RPGGame.Tests.Unit.StripMutationTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "Retrigger", () => RPGGame.Tests.Unit.RetriggerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "RollProbabilityContent", () => RPGGame.Tests.Unit.RollProbabilityContentTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "WeaponModTriggerBridge", () => RPGGame.Tests.Unit.WeaponModTriggerBridgeTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "TriggerEvents", () => RPGGame.Tests.Unit.TriggerEventsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "Stores", () => RPGGame.Tests.Unit.StoresTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "VerbPresets", () => RPGGame.Tests.Unit.VerbPresetsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "HeroEventHub", () => RPGGame.Tests.Unit.HeroEventHubTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CardSet", () => RPGGame.Tests.Unit.CardSetTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CardGrantThen", () => RPGGame.Tests.Unit.Combat.CardGrantThenTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "GroundUpCards", () => RPGGame.Tests.Unit.GroundUpCardTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "GroundUpLive", () => RPGGame.Tests.Unit.GroundUpCardLiveTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "TestBarbarianV1", () => RPGGame.Tests.Unit.TestBarbarianV1Tests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ReactionLines", () => RPGGame.Tests.Unit.ReactionLinesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "AffixMods", () => RPGGame.Tests.Unit.AffixModsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "RuleWiring", () => RPGGame.Tests.Unit.RuleWiringTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "AffixTemplates", () => RPGGame.Tests.Unit.AffixTemplatesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CrossWires", () => RPGGame.Tests.Unit.CrossWiresTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "BotDecision", () => RPGGame.Tests.Unit.BotDecisionTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ItemRules", () => RPGGame.Tests.Unit.ItemRulesTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StunProcessor", () => RPGGame.Tests.Unit.Combat.StunProcessorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("actions", "ActionSpeedSystem", () => RPGGame.Tests.Unit.Actions.ActionSpeedSystemTests.RunAllTests()));
            list.Add(new TestSuiteEntry("actions", "ActionSelectorRollBased", () => RPGGame.Tests.Unit.Actions.ActionSelectorRollBasedTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "MultiHit", () => RPGGame.Tests.Unit.MultiHitTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "PackEnemy", () => RPGGame.Tests.Unit.Combat.PackEnemyTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "DamageCalculator", () => RPGGame.Tests.Unit.Combat.DamageCalculatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "DefenseBlock", () => RPGGame.Tests.Unit.Combat.DefenseBlockCalculatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ArmorOverhaul", () => RPGGame.Tests.Unit.Combat.ArmorOverhaulTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "ClassDefense", () => RPGGame.Tests.Unit.Combat.ClassDefenseCalculatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatSequenceBuilder", () => RPGGame.Tests.Unit.Combat.CombatSequenceBuilderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatSequencePresenter", () => RPGGame.Tests.Unit.Combat.CombatSequencePresenterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatSequenceFlavorPresenter", () => RPGGame.Tests.Unit.Combat.CombatSequenceFlavorPresenterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "WeaponBaseModCadence", () => RPGGame.Tests.Unit.Combat.WeaponBaseModCadenceTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "SpeedCalculator", () => RPGGame.Tests.Unit.Combat.SpeedCalculatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "FlatSpeed", () => RPGGame.Tests.Unit.Combat.FlatSpeedTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StrengthCurve", () => RPGGame.Tests.Unit.Combat.StrengthCurveTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "DamageFormatter", () => RPGGame.Tests.Unit.Combat.DamageFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatResults", () => RPGGame.Tests.Unit.Combat.CombatResultsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "VictoryLimerickValidator", () => RPGGame.Tests.Unit.Combat.VictoryLimerickValidatorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "VictoryHeroEpithet", () => RPGGame.Tests.Unit.Combat.VictoryHeroEpithetTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "BattleLimerickPacketBuilder", () => RPGGame.Tests.Unit.Combat.BattleLimerickPacketBuilderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatScenePacketBuilder", () => RPGGame.Tests.Unit.Combat.CombatScenePacketBuilderTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "CombatSceneLiveFeed", () => RPGGame.Tests.Unit.Combat.CombatSceneLiveFeedTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "VictoryLimerickService", () => RPGGame.Tests.Unit.Combat.VictoryLimerickServiceTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "VictoryVerseAttribution", () => RPGGame.Tests.Unit.Combat.VictoryVerseAttributionTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "OpenAiChatClient", () => RPGGame.Tests.Unit.Services.OpenAiChatClientTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "StatusEffects", () => RPGGame.Tests.Unit.StatusEffectsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("combat", "EnvironmentRollModifier", RunEnvironmentRollModifier));
            list.Add(new TestSuiteEntry("entity", "ActorClearTempEffects", () => RPGGame.Tests.Unit.Entity.ActorClearTempEffectsTests.RunAllTests()));
            list.Add(new TestSuiteEntry("entity", "CharacterHealthManager", () => RPGGame.Tests.Unit.Entity.CharacterHealthManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("entity", "GearModEffect", () => RPGGame.Tests.Unit.Entity.GearModEffectTests.RunAllTests()));
            list.Add(new TestSuiteEntry("entity", "EnemyAttributeGrowth", () => RPGGame.Tests.Unit.Entity.EnemyAttributeGrowthTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "DeveloperSimMode", () => RPGGame.Tests.Unit.Tuning.DeveloperSimModeTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "LabBalance", () => RPGGame.Tests.Unit.Tuning.LabBalanceTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "ActionInteractionLab", () => RPGGame.Tests.Unit.ActionInteractionLabTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "ActionInteractionLabCatalog", RunActionInteractionLabCatalog));
            list.Add(new TestSuiteEntry("game", "ActionInteractionLabSession", RunActionInteractionLabSession));
            list.Add(new TestSuiteEntry("data", "FlavorText", () => RPGGame.Tests.Unit.FlavorTextBankCatalogTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "FlavorTextSheetConverter", () => RPGGame.Tests.Unit.Data.FlavorTextSheetConverterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "SkillTreesSheetConverter", () => RPGGame.Tests.Unit.Data.SkillTreesSheetConverterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("data", "ActionModelConverter", () => RPGGame.Tests.Unit.Data.ActionModelConverterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "FlavorTextWindowPlacement", () => RPGGame.Tests.Unit.UI.FlavorTextWindowPlacementTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ActionLabWindowPlacement", () => RPGGame.Tests.Unit.UI.ActionLabWindowPlacementTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "SettingsMenuHandler", () => RPGGame.Tests.Unit.Game.Handlers.SettingsMenuHandlerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ApplicationShutdownHelper", () => RPGGame.Tests.Unit.UI.ApplicationShutdownHelperTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "BlockDisplayManager", () => RPGGame.Tests.Unit.UI.BlockDisplayManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DeveloperModeState", () => RPGGame.Tests.Unit.UI.DeveloperModeStateTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "BlockDelayManager", () => RPGGame.Tests.Unit.UI.BlockDisplay.BlockDelayManagerTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "AudioCueDispatcher", () => RPGGame.Tests.Unit.Audio.AudioCueDispatcherTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "EntityNameExtractor", () => RPGGame.Tests.Unit.UI.BlockDisplay.EntityNameExtractorTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "DisplayBufferReplaceLast", () => RPGGame.Tests.Unit.UI.BlockDisplay.DisplayBufferReplaceLastTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextWrappingHelper", () => RPGGame.Tests.Unit.UI.TextWrappingHelperTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ItemComparisonRenderer", () => RPGGame.Tests.Unit.UI.ItemComparisonRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "ItemDisplayFormatter", () => RPGGame.Tests.Unit.UI.ItemDisplayFormatterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "InventoryRenderer", () => RPGGame.Tests.Unit.UI.InventoryRendererTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "InventoryDragDrop", () => RPGGame.Tests.Unit.UI.InventoryDragDropTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "CombatCenterPanelEnemyLineAlignment", () => RPGGame.Tests.Unit.UI.CombatCenterPanelEnemyLineAlignmentTests.RunAllTests()));
            list.Add(new TestSuiteEntry("ui", "TextSpacingSystem", () => RPGGame.Tests.Unit.UI.Spacing.TextSpacingSystemTests.RunAllTests()));
            list.Add(new TestSuiteEntry("game", "GameStateManagerMultiCharacter", () => RPGGame.Tests.Unit.GameStateManagerMultiCharacterTests.RunAllTests()));
            list.Add(new TestSuiteEntry("persistence", "SaveLoad", () => RPGGame.Tests.Unit.SaveLoadSystemTests.RunAllTests()));
            list.Add(new TestSuiteEntry("comprehensive", "Comprehensive", () => ComprehensiveTestRunner.RunAllTests()));
            return list;
        }

        private static void RunEnvironmentRollModifier()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.Combat.EnvironmentRollModifierTests.RunAll(ref run, ref pass, ref fail);
            Console.WriteLine($"EnvironmentRollModifier: {pass}/{run} passed");
        }

        private static void RunActionBonusMechanicsFlow()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.Data.ActionBonusMechanics.ActionBonusMechanicsFlowTests.RunAll(ref run, ref pass, ref fail);
        }

        private static void RunJsonArraySheetConverterEnemies()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.Data.JsonArraySheetConverter.JsonArraySheetConverterEnemiesTests.RunAll(ref run, ref pass, ref fail);
        }

        private static void RunJsonArraySheetConverterWeapons()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.Data.JsonArraySheetConverter.JsonArraySheetConverterWeaponsTests.RunAll(ref run, ref pass, ref fail);
        }

        private static void RunActionInteractionLabCatalog()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.ActionInteractionLab.ActionInteractionLabCatalogTests.RunAll(ref run, ref pass, ref fail);
        }

        private static void RunActionInteractionLabSession()
        {
            int run = 0, pass = 0, fail = 0;
            RPGGame.Tests.Unit.ActionInteractionLab.ActionInteractionLabSessionTests.RunAll(ref run, ref pass, ref fail);
        }
    }
}
