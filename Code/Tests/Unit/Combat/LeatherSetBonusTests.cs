using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions.Execution;
using RPGGame.Combat.Rules;
using RPGGame;
using RPGGame.Actions;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// Leather 3-piece WHILE_EQUIPPED Lucky status — new heroes start with it; unequipping drops the bonus.
    /// </summary>
    public static class LeatherSetBonusTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Leather Set Bonus Tests ===\n");
            _run = _passed = _failed = 0;

            using (new LeatherLuckSwitch(false))
            {
                TestThreeLeatherGrantsAdvantage();
                TestUnequipLosesAdvantage();
                TestStarterCatalogUnlocksLuck();
                TestLuckyAppearsAsStatusEffect();
                TestLuckyRollsRunOutPerFight();
            }
            using (new LeatherLuckSwitch(true))
            {
                TestStartingGearHasLuckOne();
                TestLuckRerollsFailedRollsUntilSpent();
                TestLuckSavesFollowTheMode();
            }

            TestBase.PrintSummary("Leather Set Bonus Tests", _run, _passed, _failed);
        }

        private static void Check(bool ok, string label) => TestBase.AssertTrue(ok, label, ref _run, ref _passed, ref _failed);

        /// <summary>User 2026-12-30: every starting piece, weapon included, is Leather with Luck 1, for each class.</summary>
        private static void TestStartingGearHasLuckOne()
        {
            for (int choice = 1; choice <= 4; choice++)
            {
                var hero = new Character("Luck Starter", 1);
                new GameInitializer().InitializeNewGame(hero, new List<Dungeon>(), choice);
                var worn = MaterialSetController.EnumerateEquipped(hero).Where(i => i != null).ToList();
                Check(worn.Count == 5 && worn.All(i => i!.Material == "Leather" && LeatherSetBonus.LuckOf(i) == 1),
                    $"weapon {choice}: all 5 starting pieces are Leather Luck 1 ({string.Join(", ", worn.Select(i => $"{i!.Name} {LeatherSetBonus.LuckOf(i)}"))})");
                Check(LeatherSetBonus.RollsPerFight(hero) == 5, "5 re-rolls a fight");
                Check(worn.All(i => RPGGame.UI.RuleText.ItemModifier(i).Any(l => l == "Leather Luck 1: re-rolls a failed roll, once each fight")),
                    "the item card says what Luck does");
            }
            Check(MaterialTrigger.EventOf("Leather") == "ONMISS", "Leather's trigger is a failed roll");
        }

        private static void TestLuckRerollsFailedRollsUntilSpent()
        {
            var hero = TestDataBuilders.Character().WithName("Rerolled").Build();
            var foe = TestDataBuilders.Enemy().WithName("Target").Build();
            var cap = new HeadItem("Cap", 1, 1) { Material = "Leather" };
            LeatherSetBonus.SetLuck(cap, 3);
            hero.Equipment.Head = cap;
            LeatherSetBonus.ResetFight(hero);
            var used = new Dictionary<Actor, Action>();
            var crits = new Dictionary<Actor, bool>();
            ActionExecutionResult Swing(int face, int luckFace)
            {
                foe.CurrentHealth = foe.MaxHealth;
                hero.HasCriticalMissPenalty = false;
                var strike = new Action { Name = "LuckStrike", Type = ActionType.Attack, Target = TargetType.SingleTarget, DamageMultiplier = 1, Length = 1 };
                ActionSelector.SetStoredActionRoll(hero, face);
                Dice.QueueAsyncForcedLuckD20Rolls(luckFace);
                try { return ActionExecutionFlow.Execute(hero, foe, null, null, strike, null, used, crits); }
                finally { Dice.ClearAsyncForcedLuckD20Rolls(); }
            }

            var landed = Swing(12, 20);
            Check(landed.Hit && landed.ModifiedBaseRoll == 12 && LeatherSetBonus.RollsLeft(hero) == 3, "a roll that lands spends no Luck");
            var saved = Swing(1, 13);
            Check(saved.Hit && saved.ModifiedBaseRoll == 13 && !saved.IsCriticalMiss && !hero.HasCriticalMissPenalty,
                $"a natural 1 re-rolled to 13 hits with no fumble left over (hit {saved.Hit}, {saved.ModifiedBaseRoll})");
            Check(LeatherSetBonus.RollsLeft(hero) == 2, "that spends one Luck");
            var failed = Swing(3, 2);
            Check(!failed.Hit && failed.ModifiedBaseRoll == 3 && LeatherSetBonus.RollsLeft(hero) == 1,
                "a failed re-roll keeps the better face, misses and spends only one Luck");
            Swing(3, 13);
            Check(LeatherSetBonus.RollsLeft(hero) == 0, "Luck 3 is three re-rolls");
            Check(!Swing(3, 20).Hit, "with no Luck left a failed roll stays failed");
            LeatherSetBonus.ResetFight(hero);
            Check(LeatherSetBonus.RollsLeft(hero) == 3, "Luck comes back next fight");

            bool adv = false, dis = false;
            LeatherSetBonus.CollectAdvantageFlags(hero, ref adv, ref dis, consume: true);
            Check(!adv && LeatherSetBonus.RollsLeft(hero) == 3, "Luck gives no 2d20 advantage up front");
        }

        private static void TestLuckSavesFollowTheMode()
        {
            var helm = new HeadItem("Leather Helmet", 1, 1) { Rarity = "Common", Material = "Leather", Tags = new List<string> { "starter" } };
            var loaded = ItemTypeConverter.ConvertItemToProperType(helm)!;
            Check(LeatherSetBonus.LuckOf(loaded) == 1, "saved starter Leather gains Luck 1 on load");
            Check(LeatherSetBonus.LuckOf(ItemTypeConverter.ConvertItemToProperType(loaded)!) == 1, "loading again does not stack it");
            using (new LeatherLuckSwitch(false))
                Check(LeatherSetBonus.LuckOf(ItemTypeConverter.ConvertItemToProperType(loaded)!) == 0, "the set-bonus mode drops the affix");
        }

        private static void TestThreeLeatherGrantsAdvantage()
        {
            TestBase.SetCurrentTestName(nameof(TestThreeLeatherGrantsAdvantage));
            var hero = new Character("LeatherLuck", 1);
            hero.Equipment.Head = new HeadItem("Helmet", 1, 1) { Material = "Leather" };
            hero.Equipment.Body = new ChestItem("Armor", 1, 1) { Material = "Leather" };
            hero.Equipment.Feet = new FeetItem("Boots", 1, 1) { Material = "Leather" };

            TestBase.AssertTrue(LeatherSetBonus.HasLuckyStatus(hero),
                "3 leather pieces unlock Lucky status", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(LeatherSetBonus.HasLuckAdvantage(hero),
                "HasLuckAdvantage aliases HasLuckyStatus", ref _run, ref _passed, ref _failed);

            bool advantage = false, disadvantage = false;
            LeatherSetBonus.CollectAdvantageFlags(hero, ref advantage, ref disadvantage);
            TestBase.AssertTrue(advantage, "CollectAdvantageFlags sets advantage", ref _run, ref _passed, ref _failed);
            TestBase.AssertFalse(disadvantage, "Leather set does not set disadvantage", ref _run, ref _passed, ref _failed);

            ActionSelector.PeekPendingMultiDiceFlags(hero, out bool peekAdv, out bool peekDis, null);
            TestBase.AssertTrue(peekAdv, "PeekPendingMultiDiceFlags includes leather Lucky", ref _run, ref _passed, ref _failed);
            TestBase.AssertFalse(peekDis, "Peek does not invent disadvantage", ref _run, ref _passed, ref _failed);
        }

        private static void TestLuckyRollsRunOutPerFight()
        {
            TestBase.SetCurrentTestName(nameof(TestLuckyRollsRunOutPerFight));
            var hero = new Character("LuckyBudget", 1);
            hero.Equipment.Head = new HeadItem("Helmet", 1, 1) { Material = "Leather" };
            hero.Equipment.Body = new ChestItem("Armor", 1, 1) { Material = "Leather" };
            hero.Equipment.Feet = new FeetItem("Boots", 1, 1) { Material = "Leather" };
            LeatherSetBonus.ResetFight(hero);
            TestBase.AssertEqual(3, LeatherSetBonus.RollsPerFight(hero), "3 Leather pieces: 3 Lucky rolls a fight", ref _run, ref _passed, ref _failed);

            bool adv = false, dis = false;
            LeatherSetBonus.CollectAdvantageFlags(hero, ref adv, ref dis);
            TestBase.AssertEqual(3, LeatherSetBonus.RollsLeft(hero), "a preview spends nothing", ref _run, ref _passed, ref _failed);
            for (int i = 0; i < 3; i++)
            {
                adv = false;
                LeatherSetBonus.CollectAdvantageFlags(hero, ref adv, ref dis, consume: true);
                TestBase.AssertTrue(adv, $"roll {i + 1} is Lucky", ref _run, ref _passed, ref _failed);
            }
            adv = false;
            LeatherSetBonus.CollectAdvantageFlags(hero, ref adv, ref dis, consume: true);
            TestBase.AssertFalse(adv, "the fourth roll has no Lucky die", ref _run, ref _passed, ref _failed);
            TestBase.AssertFalse(LeatherSetBonus.HasLuckAdvantage(hero), "Lucky is spent for the fight", ref _run, ref _passed, ref _failed);

            LeatherSetBonus.ResetFight(hero);
            TestBase.AssertTrue(LeatherSetBonus.HasLuckAdvantage(hero), "a new fight brings Lucky back", ref _run, ref _passed, ref _failed);
            hero.Equipment.Legs = new LegsItem("Pants", 1, 1) { Material = "Leather" };
            TestBase.AssertEqual(4, LeatherSetBonus.RollsPerFight(hero), "a fourth piece adds a roll", ref _run, ref _passed, ref _failed);
        }

        private static void TestUnequipLosesAdvantage()
        {
            TestBase.SetCurrentTestName(nameof(TestUnequipLosesAdvantage));
            var hero = new Character("UpgradeOffLeather", 1);
            hero.Equipment.Head = new HeadItem("Helmet", 1, 1) { Material = "Leather" };
            hero.Equipment.Body = new ChestItem("Armor", 1, 1) { Material = "Leather" };
            hero.Equipment.Feet = new FeetItem("Boots", 1, 1) { Material = "Leather" };
            TestBase.AssertTrue(LeatherSetBonus.HasLuckyStatus(hero),
                "starts with Lucky status", ref _run, ref _passed, ref _failed);

            // Swap chest for better non-leather gear — set drops below 3.
            hero.Equipment.Body = new ChestItem("Iron Plate", 2, 5) { Material = "Iron" };
            TestBase.AssertFalse(LeatherSetBonus.HasLuckyStatus(hero),
                "replacing leather chest loses Lucky status", ref _run, ref _passed, ref _failed);

            bool advantage = false, disadvantage = false;
            LeatherSetBonus.CollectAdvantageFlags(hero, ref advantage, ref disadvantage);
            TestBase.AssertFalse(advantage, "no advantage after breaking the set", ref _run, ref _passed, ref _failed);
        }

        private static void TestStarterCatalogUnlocksLuck()
        {
            TestBase.SetCurrentTestName(nameof(TestStarterCatalogUnlocksLuck));
            var items = StarterCatalogItems.LoadStarterArmorItems();
            var hero = new Character("StarterLeather", 1);
            foreach (var item in items)
            {
                string slot = StarterCatalogItems.GetEquipmentSlotKey(item);
                hero.TryEquipItem(item, slot, out _, out _);
            }

            TestBase.AssertEqual(4, LeatherSetBonus.CountEquipped(hero),
                "starter kit equips 4 leather pieces (head, chest, legs, feet)", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(LeatherSetBonus.HasLuckyStatus(hero),
                "starter leather kit grants Lucky status", ref _run, ref _passed, ref _failed);
        }

        private static void TestLuckyAppearsAsStatusEffect()
        {
            TestBase.SetCurrentTestName(nameof(TestLuckyAppearsAsStatusEffect));
            var hero = new Character("LuckyHud", 1);
            hero.Equipment.Head = new HeadItem("Helmet", 1, 1) { Material = "Leather" };
            hero.Equipment.Body = new ChestItem("Armor", 1, 1) { Material = "Leather" };
            hero.Equipment.Feet = new FeetItem("Boots", 1, 1) { Material = "Leather" };

            var lines = RPGGame.UI.Avalonia.Layout.StatusEffectDisplayLines.Build(hero, hero);
            string expected = LeatherSetBonus.FormatLuckyStatusLine(hero);
            TestBase.AssertTrue(lines.Contains(expected),
                "Lucky appears in STATUS EFFECTS when leather set is active", ref _run, ref _passed, ref _failed);
            TestBase.AssertEqual($"{LeatherSetBonus.LuckyStatusName} 3/3", expected,
                "Lucky status shows the rolls left this fight", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(LeatherSetBonus.IsLuckyStatusLine(expected),
                "FormatLuckyStatusLine is recognized as Lucky", ref _run, ref _passed, ref _failed);

            hero.Equipment.Body = new ChestItem("Iron Plate", 2, 5) { Material = "Iron" };
            var after = RPGGame.UI.Avalonia.Layout.StatusEffectDisplayLines.Build(hero, hero);
            TestBase.AssertFalse(after.Any(LeatherSetBonus.IsLuckyStatusLine),
                "Lucky leaves STATUS EFFECTS when set breaks", ref _run, ref _passed, ref _failed);
        }
    }
}
