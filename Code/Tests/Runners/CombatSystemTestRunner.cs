using System;
using RPGGame;
using RPGGame.Tests.Unit;
using RPGGame.Tests.Unit.Combat;

namespace RPGGame.Tests.Runners
{
    /// <summary>
    /// Test runner for Combat system tests
    /// </summary>
    public static class CombatSystemTestRunner
    {
        /// <summary>
        /// Runs all Combat system tests
        /// </summary>
        public static void RunAllTests()
        {
            Console.WriteLine(GameConstants.StandardSeparator);
            Console.WriteLine("  COMBAT SYSTEM TEST SUITE");
            Console.WriteLine($"{GameConstants.StandardSeparator}\n");

            ComprehensiveTestRunner.RunSuiteSafely("StatusCombatModifiersTests", () => RPGGame.Tests.Unit.Combat.StatusCombatModifiersTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ArchetypeCombatTests", () => RPGGame.Tests.Unit.Combat.ArchetypeCombatTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("EnemyIdentityTests", () => RPGGame.Tests.Unit.Combat.EnemyIdentityTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ClassTagsTests", () => RPGGame.Tests.Unit.ClassTagsTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ClassTreeEffectsTests", () => RPGGame.Tests.Unit.ClassTreeEffectsTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CustomNodeRulesTests", () => RPGGame.Tests.Unit.CustomNodeRulesTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("RuleEngineOrderTests", () => RPGGame.Tests.Unit.RuleEngineOrderTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ActionRulesTests", () => RPGGame.Tests.Unit.ActionRulesTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("StatusTriggerSkillTests", () => RPGGame.Tests.Unit.StatusTriggerSkillTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("SynergyPassTests", () => RPGGame.Tests.Unit.Combat.SynergyPassTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("GrantVerbTests", () => RPGGame.Tests.Unit.Combat.GrantVerbTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("RuleParserTests", () => RPGGame.Tests.Unit.Combat.RuleParserTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("MixedMaterialsTests", () => RPGGame.Tests.Unit.MixedMaterialsTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("HybridTreesTests", () => RPGGame.Tests.Unit.HybridTreesTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("BuildGlueTests", () => RPGGame.Tests.Unit.Combat.BuildGlueTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CombatManagerTests", () => CombatManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatDelayManagerTests", () => CombatDelayManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatUiMuteScopeTests", () => CombatUiMuteScopeTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatStateManagerTests", () => CombatStateManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatTurnHandlerTests", () => CombatTurnHandlerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatEffectsTests", () => CombatEffectsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatResultsTests", () => CombatResultsTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DefenseBlockCalculatorTests", () => DefenseBlockCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ArmorOverhaulTests", () => ArmorOverhaulTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ClassDefenseCalculatorTests", () => ClassDefenseCalculatorTests.RunAllTests());
            Console.WriteLine();
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("TurnManagerTests", () => TurnManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DamageCalculatorTests", () => DamageCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("WeaponBaseModCadenceTests", () => WeaponBaseModCadenceTests.RunAllTests());
            Console.WriteLine();
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("HitCalculatorTests", () => HitCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("SpeedCalculatorTests", () => SpeedCalculatorTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("FlatSpeedTests", () => FlatSpeedTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("StrengthCurveTests", () => StrengthCurveTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("StatusEffectCalculatorTests", () => StatusEffectCalculatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ThresholdManagerTests", () => ThresholdManagerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BattleNarrativeTests", () => BattleNarrativeTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("VictoryLimerickValidatorTests", () => VictoryLimerickValidatorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("VictoryHeroEpithetTests", () => VictoryHeroEpithetTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BattleLimerickPacketBuilderTests", () => BattleLimerickPacketBuilderTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatScenePacketBuilderTests", () => CombatScenePacketBuilderTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatSceneLiveFeedTests", () => CombatSceneLiveFeedTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("VictoryLimerickServiceTests", () => VictoryLimerickServiceTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("VictoryVerseAttributionTests", () => VictoryVerseAttributionTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("OpenAiChatClientTests", () => RPGGame.Tests.Unit.Services.OpenAiChatClientTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatEffectsSimplifiedTests", () => CombatEffectsSimplifiedTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ActionTriggerGateTests", () => ActionTriggerGateTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("MaterialSetControllerTests", () => MaterialSetControllerTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("LeatherSetBonusTests", () => LeatherSetBonusTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CharmAndAnimalLadderTests", () => CharmAndAnimalLadderTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ActionTriggerBundleApplicatorTests", () => ActionTriggerBundleApplicatorTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("StripMutationTests", () => StripMutationTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("RetriggerTests", () => RetriggerTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("RollProbabilityContentTests", () => RollProbabilityContentTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("WeaponModTriggerBridgeTests", () => WeaponModTriggerBridgeTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("TriggerEventsTests", () => TriggerEventsTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("StoresTests", () => StoresTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("VerbPresetsTests", () => VerbPresetsTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("HeroEventHubTests", () => HeroEventHubTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("AffixTemplatesTests", () => AffixTemplatesTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("CrossWiresTests", () => CrossWiresTests.RunAllTests());
            ComprehensiveTestRunner.RunSuiteSafely("ItemRulesTests", () => ItemRulesTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("StunProcessorTests", () => StunProcessorTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("ActionEffectTargetTests", () => ActionEffectTargetTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("HealthBarDeltaDamageHintTests", () => HealthBarDeltaDamageHintTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BattleEventAnalyzerTests", () => BattleEventAnalyzerTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("DamageFormatterTests", () => DamageFormatterTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("PackEnemyTests", () => PackEnemyTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("BattleNarrativeFormattersTests", () => BattleNarrativeFormattersTests.RunAllTests());
            Console.WriteLine();
            ComprehensiveTestRunner.RunSuiteSafely("CombatResultsColoredTextTests", () => CombatResultsColoredTextTests.RunAllTests());
            Console.WriteLine();
            int run = 0, pass = 0, fail = 0;
            ActionMechanicTagProcessorTests.RunAll(ref run, ref pass, ref fail);
            Console.WriteLine($"ActionMechanicTagProcessor: {pass}/{run} passed\n");
            ActionRollTagProcessorTests.RunAll(ref run, ref pass, ref fail);
            Console.WriteLine($"ActionRollTagProcessor: {pass}/{run} passed\n");
            EnvironmentRollModifierTests.RunAll(ref run, ref pass, ref fail);
            Console.WriteLine($"EnvironmentRollModifier: {pass}/{run} passed\n");
        }
    }
}
