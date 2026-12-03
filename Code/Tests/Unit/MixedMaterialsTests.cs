using System;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Any class can wear any material (weapons roll all twelve); class-less material pieces pay the top attribute;
    /// PER WORN (Kinship) counts only the class's own three materials.
    /// </summary>
    public static class MixedMaterialsTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== MixedMaterials Tests ===\n");
            _run = _passed = _failed = 0;
            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            if (trees != null)
                GameConfiguration.Instance.SkillTrees = trees;

            TestWeaponsRollAnyMaterial();
            TestKinshipCountsOnlyOwnMaterials();
            TestClasslessMaterialPaysTopAttribute();

            TestBase.PrintSummary("MixedMaterials Tests", _run, _passed, _failed);
        }

        private static Character MakeHero(string name, WeaponType weaponType, int points)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            switch (weaponType)
            {
                case WeaponType.Mace: hero.Progression.BarbarianPoints = points; break;
                case WeaponType.Sword: hero.Progression.WarriorPoints = points; break;
                case WeaponType.Dagger: hero.Progression.RoguePoints = points; break;
                case WeaponType.Wand: hero.Progression.WizardPoints = points; break;
            }
            hero.Progression.EnsureSkillTreeRootsGranted();
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(weaponType).Build();
            return hero;
        }

        private static void TestWeaponsRollAnyMaterial()
        {
            TestBase.SetCurrentTestName(nameof(TestWeaponsRollAnyMaterial));
            var random = new Random(5);
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < 2000; i++)
                seen.Add(ItemMaterialRules.PickClassMaterial(WeaponType.Wand, random, 0.9));
            TestBase.AssertEqual(ItemMaterialRules.ClassMaterials.Length, seen.Count, "a Wand can roll every set material (10% off-family)",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestClasslessMaterialPaysTopAttribute()
        {
            TestBase.SetCurrentTestName(nameof(TestClasslessMaterialPaysTopAttribute));
            var hero = TestDataBuilders.Character().WithName("MixStone").WithStats(8, 14, 10, 6).Build();
            int agi = hero.GetEffectiveAgility();
            int str = hero.GetEffectiveStrength();
            var stone = new Modification { Name = "Stone", PrefixCategory = "MATERIAL", Effect = "PRIMARY", MinValue = 2, MaxValue = 2, RolledValue = 2 };
            var celestial = new Modification { Name = "Celestial", PrefixCategory = "MATERIAL", Effect = "PRIMARY", MinValue = 4, MaxValue = 4, RolledValue = 4 };
            hero.EquipItem(TestDataBuilders.Armor().WithType(ItemType.Head).WithName("StoneHelm").WithModification(stone).Build(), "head");
            hero.EquipItem(TestDataBuilders.Armor().WithType(ItemType.Feet).WithName("CelestialBoots").WithModification(celestial).Build(), "feet");
            TestBase.AssertEqual(agi + 6, hero.GetEffectiveAgility(), "class-less pieces add their value to the top attribute (AGI)",
                ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual(str, hero.GetEffectiveStrength(), "and nothing to the other attributes",
                ref _run, ref _passed, ref _failed);
        }

        private static void TestKinshipCountsOnlyOwnMaterials()
        {
            TestBase.SetCurrentTestName(nameof(TestKinshipCountsOnlyOwnMaterials));
            var hero = MakeHero("MixKin", WeaponType.Mace, 50);
            // PER WORN barbarian (Tribal Kinship) counts class-material pieces.
            hero.Weapon!.Material = "Glass";
            int glass = CrossWires.WornCount(hero, "barbarian");
            hero.Weapon!.Material = "Bone";
            int bone = CrossWires.WornCount(hero, "barbarian");
            TestBase.AssertEqual(1, bone - glass,
                "Tribal Kinship counts a Bone piece, not a Glass one", ref _run, ref _passed, ref _failed);
        }
    }
}
