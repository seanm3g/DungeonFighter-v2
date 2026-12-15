using System;
using RPGGame;
using RPGGame.Tests.Unit.Audio;
using RPGGame.Tests.Unit.Handlers.Inventory;
using RPGGame.Tests.Unit.UI;
using RPGGame.Tests.Unit.UI.TitleScreen;
using RPGGame.Tests.Unit.UI.Spacing;
using RPGGame.Tests.Unit.UI.Chunking;
using RPGGame.Tests.Unit.UI.BlockDisplay;
using RPGGame.Tests.Unit.UI.Services;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for UI system tests
    /// </summary>
    public static class UISystemTestRunner
    {
        /// <summary>
        /// Runs all UI system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  UI SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            // Core UI Tests
            ComprehensiveTestRunner.RunSuiteSafely("UIManagerTests", () => UIManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BlockDisplayManagerTests", () => BlockDisplayManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatActionInfoStateTests", () => CombatActionInfoStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionStripHoverStateTests", () => ActionStripHoverStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonThemeColorsTests", () => DungeonThemeColorsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatLogProseHoverTests", () => CombatLogProseHoverTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatLogDualViewTests", () => CombatLogDualViewTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("RightPanelActionHoverStateTests", () => RightPanelActionHoverStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("LeftPanelHoverStateTests", () => LeftPanelHoverStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryAffixSynergyTests", () => InventoryAffixSynergyTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("LeftPanelTooltipBuilderTests", () => LeftPanelTooltipBuilderTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("LeftPanelSectionVisibilityTests", () => LeftPanelSectionVisibilityTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("LeftPanelViewportTests", () => LeftPanelViewportTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ThresholdModificationTooltipBuilderTests", () => ThresholdModificationTooltipBuilderTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("StatTooltipFormatterTests", () => StatTooltipFormatterTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("HeroDefenseHudFormatterTests", () => HeroDefenseHudFormatterTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ItemTooltipFormatterTests", () => ItemTooltipFormatterTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("HoverTooltipDetailStateTests", () => HoverTooltipDetailStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("KeyInputConverterTests", () => KeyInputConverterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("HeroNamePanelColoredTextTests", () => HeroNamePanelColoredTextTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("AnimalEnemyNameColoredTextTests", () => AnimalEnemyNameColoredTextTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasInteractionManagerHitTestTests", () => CanvasInteractionManagerHitTestTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatActionStripBuilderTests", () => CombatActionStripBuilderTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionCardExternalBonusCollectorTests", () => ActionCardExternalBonusCollectorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CadenceCardLineFormatterTests", () => CadenceCardLineFormatterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionCardFaceTests", () => ActionCardFaceTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ActionInfoStripLayoutTests", () => ActionInfoStripLayoutTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("HeroActionStripFeedbackTests", () => HeroActionStripFeedbackTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionBonusBorderShimmerTests", () => ActionBonusBorderShimmerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboTensionTests", () => ComboTensionTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CombatTransitionWipeTests", () => CombatTransitionWipeTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ThresholdBarFeedbackTests", () => ThresholdBarFeedbackTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("AudioCueDispatcherTests", () => AudioCueDispatcherTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemRendererHelperBlockedSlotTests", () => ItemRendererHelperBlockedSlotTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemRendererHelperWeaponNameColorTests", () => ItemRendererHelperWeaponNameColorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EffectiveVisibleWidthRegressionTests", () => EffectiveVisibleWidthRegressionTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CenterColumnTextZoomTests", () => CenterColumnTextZoomTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("DungeonSelectionHoverLayoutTests", () => DungeonSelectionHoverLayoutTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("MainWindowStartupSizingTests", () => MainWindowStartupSizingTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("HotkeyHelpCatalogTests", () => HotkeyHelpCatalogTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("MenuMouseScrollHintTests", () => MenuMouseScrollHintTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DisplayRendererClearBandRegressionTests", () => DisplayRendererClearBandRegressionTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatMessageHandlerTests", () => CombatMessageHandlerTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ColoredTextCoordinatorTests", () => ColoredTextCoordinatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("LayoutConstantsCenterPanelHitTests", () => LayoutConstantsCenterPanelHitTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatSequencePresenterTests", () => RPGGame.Tests.Unit.Combat.CombatSequencePresenterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatLogCopyInputTests", () => CombatLogCopyInputTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasElementManagerSnapshotTests", () => CanvasElementManagerSnapshotTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("RightPanelContentTextTests", () => RightPanelContentTextTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("LayoutCharacterResolutionTests", () => LayoutCharacterResolutionTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ThresholdDisplayFormattingTests", () => ThresholdDisplayFormattingTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryRightPanelLayoutTests", () => InventoryRightPanelLayoutTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryActionPoolEntriesTests", () => InventoryActionPoolEntriesTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("StatusEffectDisplayLinesTests", () => StatusEffectDisplayLinesTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("HoverTooltipDrawingTests", () => HoverTooltipDrawingTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasPrimitiveStackingTests", () => CanvasPrimitiveStackingTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ColoredTextBuilderTest", () => RPGGame.Tests.Unit.ColoredTextBuilderTest.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ColoredTextMergerTest", () => RPGGame.Tests.Unit.ColoredTextMergerTest.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("TextDelayConfigurationTest", () => RPGGame.Tests.Unit.TextDelayConfigurationTest.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("BattleNarrativeManagersTest", () => RPGGame.BattleNarrativeManagersTest.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ScreenTransitionProtocolTests", () => RPGGame.Tests.UI.ScreenTransitionProtocolTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("WindSwayFieldTests", () => WindSwayFieldTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InteractiveTextHighlightTests", () => InteractiveTextHighlightTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TextClickBurstFieldTests", () => TextClickBurstFieldTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TextEmphasisPulseFieldTests", () => TextEmphasisPulseFieldTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EmphasisExplosionGifTests", () => EmphasisExplosionGifTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionTextEmphasisWordLocatorTests", () => ActionTextEmphasisWordLocatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionTextEmphasisTriggerTests", () => ActionTextEmphasisTriggerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("GameFontsTests", () => GameFontsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("NarrativeVideoCellMaskTests", () => NarrativeVideoCellMaskTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("StatsPanelStateManagerTests", () => StatsPanelStateManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("PrimaryStatRowHighlightColorsTests", () => PrimaryStatRowHighlightColorsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboReordererMoveTests", () => ComboReordererMoveTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ComboPointerInputTests", () => ComboPointerInputTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryAutoEquipEmptySlotsTests", () => InventoryAutoEquipEmptySlotsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryMenuStripRightClickTests", () => InventoryMenuStripRightClickTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionStripReorderPolicyTests", () => ActionStripReorderPolicyTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemDisplayFormatterTests", () => ItemDisplayFormatterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemComparisonRendererTests", () => ItemComparisonRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemStatFormatterTests", () => ItemStatFormatterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("WeaponSelectionRendererTests", () => WeaponSelectionRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("PreWeaponPathIntroRendererTests", () => PreWeaponPathIntroRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TextAnimationCompositorTests", () => TextAnimationCompositorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TitleScreenAsciiSpacingTests", () => TitleScreenAsciiSpacingTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("TitleScreenAnimationTests", () => TitleScreenAnimationTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("TitleToMenuBootstrapTests", () => TitleToMenuBootstrapTests.RunAllTests());
            Console.WriteLine();
            
            // Spacing System Tests
            ComprehensiveTestRunner.RunSuiteSafely("TextSpacingSystemTests", () => TextSpacingSystemTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SpacingFormatterTests", () => SpacingFormatterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SpacingValidatorTests", () => SpacingValidatorTests.RunAllTests());
            Console.WriteLine();
            
            // Chunking System Tests
            ComprehensiveTestRunner.RunSuiteSafely("ChunkStrategyFactoryTests", () => ChunkStrategyFactoryTests.RunAllTests());
            Console.WriteLine();
            
            // Block Display Tests
            ComprehensiveTestRunner.RunSuiteSafely("BlockDelayManagerTests", () => BlockDelayManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DeveloperModeStateTests", () => DeveloperModeStateTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BlockMessageCollectorTests", () => BlockMessageCollectorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("EntityNameExtractorTests", () => EntityNameExtractorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DisplayBufferReplaceLastTests", () => DisplayBufferReplaceLastTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TextWrappingHelperTests", () => TextWrappingHelperTests.RunAllTests());
            Console.WriteLine();
            
            // UI Services Tests
            ComprehensiveTestRunner.RunSuiteSafely("MessageRouterTests", () => MessageRouterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("MessageFilterServiceTests", () => MessageFilterServiceTests.RunAllTests());
            Console.WriteLine();
            
            // Canvas UI Tests
            ComprehensiveTestRunner.RunSuiteSafely("CanvasUICoordinatorTests", () => CanvasUICoordinatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasRendererTests", () => CanvasRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SettingsManagerTests", () => SettingsManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SettingsPanelCatalogTests", () => SettingsPanelCatalogTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SettingsInputApplierTests", () => SettingsInputApplierTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SettingsApplyServiceTests", () => SettingsApplyServiceTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SettingsSaveRevampTests", () => SettingsSaveRevampTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionsTabManagerTests", () => ActionsTabManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonRendererTests", () => DungeonRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DungeonCompletionRendererTests", () => DungeonCompletionRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DeathScreenRendererTests", () => DeathScreenRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemModifiersTabManagerTests", () => ItemModifiersTabManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemSuffixesTabManagerTests", () => ItemSuffixesTabManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemSuffixesDataCoordinatorTests", () => ItemSuffixesDataCoordinatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemsTabManagerTests", () => ItemsTabManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ItemsDataServiceTests", () => ItemsDataServiceTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("KeywordColorSystemTests", () => KeywordColorSystemTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DisplayRendererTests", () => DisplayRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatCenterPanelEnemyLineAlignmentTests", () => CombatCenterPanelEnemyLineAlignmentTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatCenterPanelContentAlignmentTests", () => CombatCenterPanelContentAlignmentTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasContextCombatLogAlignmentTests", () => CanvasContextCombatLogAlignmentTests.RunAllTests());
            Console.WriteLine();
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("GameCanvasControlTests", () => GameCanvasControlTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CanvasTextManagerTests", () => CanvasTextManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("MenuRendererTests", () => MenuRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatRendererTests", () => CombatRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryRendererTests", () => InventoryRendererTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("InventoryDragDropTests", () => InventoryDragDropTests.RunAllTests());
        }
    }
}
