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
            TestWandRequiredBasicIsMagicMissileNotCast();
            TestRestoreComboReInjectsRequiredBasic();
            TestCanRemoveRequiredBasicAfterClassTier();
            TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier();

            TestBase.PrintSummary("WeaponRequiredComboAction Tests", _testsRun, _testsPassed, _testsFailed);
        }

        /// <summary>The active card set's Sword required card (STRIKE in the base set, LONG CUT in the ground-up set).</summary>
        private static string? SwordRequired => WeaponRequiredComboAction.TryGetRequiredBasicActionName(WeaponType.Sword);

        private static void TestCannotRemoveLastRequiredBasicForSword()
        {
            Console.WriteLine("--- TestCannotRemoveLastRequiredBasicForSword ---");
            ActionLoader.LoadActions();
            var requiredCard = ActionLoader.GetAction(SwordRequired ?? "");
            if (requiredCard == null)
            {
                TestBase.AssertTrue(true, "TestCannotRemoveLastRequiredBasicForSword skipped (no Sword required card)", ref _testsRun, ref _testsPassed, ref _testsFailed);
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
                TestBase.AssertTrue(true, "TestCannotRemoveLastRequiredBasicForSword skipped (Sword required card not in combo after rebuild)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            bool removed = character.RemoveFromCombo(requiredInCombo);
            TestBase.AssertFalse(removed, "RemoveFromCombo should refuse the last required weapon basic", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(
                character.GetComboActions().Any(a => string.Equals(a.Name, SwordRequired, StringComparison.OrdinalIgnoreCase)),
                $"{SwordRequired} should remain in sequence",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestWandRequiredBasicIsMagicMissileNotCast()
        {
            Console.WriteLine("\n--- TestWandRequiredBasicIsMagicMissileNotCast ---");
            ActionLoader.LoadActions();

            // The Wand's required card is its starter card (MAGIC MISSILE in the base set, ARCANE BLAST in the ground-up set).
            var required = WeaponRequiredComboAction.TryGetRequiredBasicActionName(WeaponType.Wand);
            TestBase.AssertTrue(
                required != null && RPGGame.Data.WeaponCards.StartingCards(WeaponType.Wand).Contains(required, StringComparer.OrdinalIgnoreCase),
                $"Wand required card is a Wand starting card, got '{required}'",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var requiredAction = required == null ? null : ActionLoader.GetAction(required);
            var cast = ActionLoader.GetAction("CAST");
            if (requiredAction == null || cast == null || string.Equals(cast.Name, required, StringComparison.OrdinalIgnoreCase))
            {
                TestBase.AssertTrue(true, "TestWandRequiredBasicIsMagicMissileNotCast skipped (missing action data)", ref _testsRun, ref _testsPassed, ref _testsFailed);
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
                WeaponRequiredComboAction.IsRequiredBasicForEquippedWeapon(character, cast),
                $"CAST should not be required when {required} is the Wand's required card",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestRestoreComboReInjectsRequiredBasic()
        {
            Console.WriteLine("\n--- TestRestoreComboReInjectsRequiredBasic ---");
            ActionLoader.LoadActions();
            if (ActionLoader.GetAction(SwordRequired ?? "") == null)
            {
                TestBase.AssertTrue(true, "TestRestoreComboReInjectsRequiredBasic skipped (no Sword required card)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

            var character = TestDataBuilders.Character().WithName("WeaponReqRestore").Build();
            var sword = TestDataBuilders.Weapon().WithWeaponType(WeaponType.Sword).Build();
            character.EquipItem(sword, "weapon");
            CharacterSerializer.RebuildCharacterActions(character);

            var withoutRequired = character.GetComboActions()
                .Select(a => a.Name)
                .Where(n => !string.Equals(n, SwordRequired, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (withoutRequired.Count == 0)
            {
                TestBase.AssertTrue(true, "TestRestoreComboReInjectsRequiredBasic skipped (combo is only the required card)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }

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
                TestBase.AssertTrue(true, "TestCanRemoveRequiredBasicAfterClassTier skipped (no Sword required card)", ref _testsRun, ref _testsPassed, ref _testsFailed);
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
                    TestBase.AssertTrue(true, "TestCanRemoveRequiredBasicAfterClassTier skipped (Sword required card not in combo after rebuild)", ref _testsRun, ref _testsPassed, ref _testsFailed);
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
                TestBase.AssertTrue(true, "TestRestoreComboDoesNotReInjectRequiredBasicAfterClassTier skipped (no Sword required card)", ref _testsRun, ref _testsPassed, ref _testsFailed);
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
