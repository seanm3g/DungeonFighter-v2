using System;
using System.Linq;
using RPGGame.Entity.Services;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Tests for the per-weapon-type required basic combo action.
    /// </summary>
    public static class WeaponRequiredComboActionTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== WeaponRequiredComboAction Tests ===\n");

            TestCannotRemoveLastRequiredBasicForSword();
            TestWandRequiredBasicIsStarterOnly();
            TestRestoreComboReInjectsRequiredBasic();
            TestCanRemoveRequiredBasicAfterClassTier();
            TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier();

            TestBase.PrintSummary("WeaponRequiredComboAction Tests", _testsRun, _testsPassed, _testsFailed);
        }

        /// <summary>The active card set's Sword required card (its starter card).</summary>
        private static string? SwordRequired => WeaponRequiredComboAction.TryGetRequiredBasicActionName(WeaponType.Sword);

        private static void TestCannotRemoveLastRequiredBasicForSword()
        {
            Console.WriteLine("--- TestCannotRemoveLastRequiredBasicForSword ---");
            ActionLoader.LoadActions();
            var requiredCard = ActionLoader.GetAction(SwordRequired ?? "");
            if (requiredCard == null)
            {
                TestBase.AssertTrue(false, "TestCannotRemoveLastRequiredBasicForSword: no Sword required card", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            var character = TestDataBuilders.Character().WithName("WeaponReqRemove").Build();
            var sword = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Sword).Build();
            character.EquipItem(sword, "weapon");
            CharacterSerializer.RebuildCharacterActions(character);

            var requiredInCombo = character.GetComboActions()
                .FirstOrDefault(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase));
            if (requiredInCombo == null)
            {
                TestBase.AssertTrue(false, "TestCannotRemoveLastRequiredBasicForSword: Sword required card not in combo after rebuild", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            bool removed = character.RemoveFromCombo(requiredInCombo);
            TestBase.AssertFalse(removed, "RemoveFromCombo should refuse the last required weapon basic", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(
                character.GetComboActions().Any(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase)),
                $"{SwordRequired} should remain in sequence",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestWandRequiredBasicIsStarterOnly()
        {
            Console.WriteLine("\n--- TestWandRequiredBasicIsStarterOnly ---");
            ActionLoader.LoadActions();

            // The Wand's required card is its starter card.
            var required = WeaponRequiredComboAction.TryGetRequiredBasicActionName(WeaponType.Wand);
            TestBase.AssertTrue(
                required != null && RPGGame.Data.WeaponCards.StartingCards(WeaponType.Wand).Contains(required, StringComparer.OrdinalIgnoreCase),
                $"Wand required card is a Wand starting card, got '{required}'",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var requiredAction = required == null ? null : ActionLoader.GetAction(required);
            // Any other spell card is not compelled; built in code so the test does not depend on catalog names.
            var otherSpell = TestDataBuilders.CreateMockAction("OTHER SPELL", ActionType.Spell);
            if (requiredAction == null)
            {
                TestBase.AssertTrue(false, $"Wand required card '{required}' should load from the catalog", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            var character = TestDataBuilders.Character().WithName("WeaponReqWand").Build();
            var wand = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Wand).Build();
            character.EquipItem(wand, "weapon");

            TestBase.AssertTrue(
                WeaponRequiredComboAction.IsRequiredBasicForEquippedWeapon(character, requiredAction),
                $"{required} should be required for equipped Wand",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertFalse(
                WeaponRequiredComboAction.IsRequiredBasicForEquippedWeapon(character, otherSpell),
                $"Another spell should not be required when {required} is the Wand's required card",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestRestoreComboReInjectsRequiredBasic()
        {
            Console.WriteLine("\n--- TestRestoreComboReInjectsRequiredBasic ---");
            ActionLoader.LoadActions();
            if (ActionLoader.GetAction(SwordRequired ?? "") == null)
            {
                TestBase.AssertTrue(false, "TestRestoreComboReInjectsRequiredBasic: no Sword required card", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            var character = TestDataBuilders.Character().WithName("WeaponReqRestore").Build();
            var sword = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Sword).Build();
            character.EquipItem(sword, "weapon");
            CharacterSerializer.RebuildCharacterActions(character);

            // Saved strip without the required card (a free card only); the starter strip is 1 slot, so build it in code.
            var freeAction = TestDataBuilders.CreateMockAction("FREE CUT");
            freeAction.IsComboAction = true;
            character.AddAction(freeAction, 1.0);
            var withoutRequired = new System.Collections.Generic.List<string> { "FREE CUT" };

            TestBase.AssertTrue(
                character.RestoreComboFromActionNames(withoutRequired),
                "RestoreComboFromActionNames should succeed",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(
                character.GetComboActions().Any(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase)),
                $"{SwordRequired} should be re-added after restore omitted it",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestCanRemoveRequiredBasicAfterClassTier()
        {
            Console.WriteLine("\n--- TestCanRemoveRequiredBasicAfterClassTier ---");
            ActionLoader.LoadActions();
            if (ActionLoader.GetAction(SwordRequired ?? "") == null)
            {
                TestBase.AssertTrue(false, "TestCanRemoveRequiredBasicAfterClassTier: no Sword required card", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            WithFirstClassTierAtTwo(() =>
            {
                var character = TestDataBuilders.Character().WithName("WeaponReqClassTierRemove").Build();
                character.Progression.WarriorPoints = 2;
                var sword = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Sword).Build();
                character.EquipItem(sword, "weapon");
                CharacterSerializer.RebuildCharacterActions(character);

                var requiredInCombo = character.GetComboActions()
                    .FirstOrDefault(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase));
                if (requiredInCombo == null)
                {
                    TestBase.AssertTrue(false, "TestCanRemoveRequiredBasicAfterClassTier: Sword required card not in combo after rebuild", ref _testsRun, ref _testsPassed, ref _testsFailed);
                    return;
                }

                bool removed = character.RemoveFromCombo(requiredInCombo);
                TestBase.AssertTrue(removed, "RemoveFromCombo should allow the weapon basic after first Warrior tier", ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertFalse(
                    character.GetComboActions().Any(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase)),
                    $"{SwordRequired} should not be compelled after first Warrior tier",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            });
        }

        private static void TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier()
        {
            Console.WriteLine("\n--- TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier ---");
            ActionLoader.LoadActions();
            if (ActionLoader.GetAction(SwordRequired ?? "") == null)
            {
                TestBase.AssertTrue(false, "TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier: no Sword required card", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            WithFirstClassTierAtTwo(() =>
            {
                var character = TestDataBuilders.Character().WithName("WeaponReqClassTierRestore").Build();
                character.Progression.WarriorPoints = 2;
                var sword = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Sword).Build();
                character.EquipItem(sword, "weapon");
                CharacterSerializer.RebuildCharacterActions(character);

                var freeAction = TestDataBuilders.CreateMockAction("FREE CUT");
                freeAction.IsComboAction = true;
                freeAction.ComboOrder = 2;
                character.AddAction(freeAction, 1.0);

                bool restored = character.RestoreComboFromActionNames(new[] { "FREE CUT" });
                TestBase.AssertTrue(restored, "RestoreComboFromActionNames should restore the non-basic action", ref _testsRun, ref _testsPassed, ref _testsFailed);
                TestBase.AssertFalse(
                    character.GetComboActions().Any(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase)),
                    $"{SwordRequired} should not be re-added after the Warrior class tier is reached",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            });
        }

        private static void WithFirstClassTierAtTwo(System.Action test)
        {
            var cfg = GameConfiguration.Instance;
            var backupClassPresentation = cfg.ClassPresentation;
            try
            {
                cfg.ClassPresentation = new ClassPresentationConfig
                {
                    TierThresholds = new[] { 2, 4, 6, 8 }
                };
                test();
            }
            finally
            {
                cfg.ClassPresentation = backupClassPresentation;
            }
        }
    }
}
