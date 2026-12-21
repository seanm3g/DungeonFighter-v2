using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Skill Point spend / learn API for class skill trees.
    /// </summary>
    public static class SkillTreeProgressionTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== SkillTreeProgression Tests ===\n");
            _testsRun = _testsPassed = _testsFailed = 0;

            EnsureTreesLoaded();
            TestRootAutoGrantOnAward();
            TestSpendDoesNotDropLifetimeRank();
            TestPrerequisitesAndCostGate();
            TestBranchesWaitForTrunk();
            TestMultiRankSink();
            TestPrimaryPathGate();
            TestSharedRailSpend();
            TestTreeLayoutGrowsBottomUp();
            TestCoreForksAreEitherOr();
            TestSharedRailRequiresSecondaryAndTag();
            TestActionUnlockOnLearn();
            TestSkillTreeMenuHandlerBack();

            TestBase.PrintSummary("SkillTreeProgression Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static void EnsureTreesLoaded()
        {
            var trees = SkillTreesConfig.TryLoadFromGameDataFile();
            TestBase.AssertTrue(trees != null && trees.Trees.Count(t => t.Parents.Count == 0) == 4
                    && trees.Trees.Count(t => t.Parents.Count == 2) == 6,
                "SkillTrees.json should load four class trees and six hybrid trees",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (trees != null)
                GameConfiguration.Instance.SkillTrees = trees;
        }

        // The trunk / branch / band tests below use the Warrior (Sword) tree: its layout (stat root, one-file trunk,
        // branches off the trunk tip, either-or bands) is the class-tree shape, while the shipped Barbarian tree may
        // be a test tree with another layout (test-barbarian-v1: four Core tiers, no branches).

        private static void TestRootAutoGrantOnAward()
        {
            Console.WriteLine("--- Class root is the first paid unlock ---");
            var p = new CharacterProgression();
            TestBase.AssertEqual(0, p.LearnedSkillRanks.Count, "no learned nodes before award",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            p.AwardClassPoint(WeaponType.Sword);
            TestBase.AssertEqual("w-agi", SkillTreeService.Trees.GetRootNodeId(WeaponType.Sword) ?? "",
                "Agility is the sword tree root", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!p.HasLearnedSkill("w-agi") && !p.HasLearnedSkill("w-act-guardup"),
                "nothing is granted for free", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1, p.GetAvailableSkillPoints(WeaponType.Sword), "first point is unspent",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing,
                p.TryLearnSkillNode("w-act-guardup", requirePrimaryPath: false), "Guard Up waits on Agility",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success,
                p.TryLearnSkillNode("w-agi", requirePrimaryPath: false), "first point buys Agility",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(0, p.GetAvailableSkillPoints(WeaponType.Sword), "Agility costs the point",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var trees = SkillTreeService.Trees;
            var free = trees.Trees.Where(t => t.Parents.Count == 0).SelectMany(t => t.Nodes)
                .Where(n => n.Cost <= 0).Select(n => n.Id).ToList();
            TestBase.AssertTrue(free.Count == 0, "no class-tree unlock is free: " + string.Join(",", free),
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            foreach (var path in new[] { WeaponType.Mace, WeaponType.Sword, WeaponType.Dagger, WeaponType.Wand })
            {
                var root = trees.GetNode(trees.GetRootNodeId(path) ?? "");
                TestBase.AssertTrue(root != null && root.Tier == 0 && root.Branch == "Core",
                    $"{path} tree opens with a tier 0 Core node ({root?.Id ?? "none"})",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            foreach (var (path, id) in new[] { (WeaponType.Sword, "w-agi"), (WeaponType.Dagger, "r-tec"), (WeaponType.Wand, "z-int") })
                TestBase.AssertEqual(id, trees.GetRootNodeId(path) ?? "", $"{path} tree opens with its stat node",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSpendDoesNotDropLifetimeRank()
        {
            Console.WriteLine("--- Spend does not drop lifetime rank ---");
            var p = new CharacterProgression { WarriorPoints = 20 };
            p.EnsureSkillTreeRootsGranted();
            int lifetimeBefore = p.WarriorPoints;
            int rootCost = GameConfiguration.Instance.SkillTrees?.GetNode("w-agi")?.Cost ?? 1;

            var result = p.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, result,
                "root node learns with enough points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(lifetimeBefore, p.WarriorPoints,
                "lifetime WarriorPoints unchanged after learn",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(lifetimeBefore - rootCost, p.GetAvailableSkillPoints(WeaponType.Sword),
                "available reduced by node cost",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(rootCost, p.GetSpentSkillPoints(WeaponType.Sword),
                "spent equals learned costs",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestPrerequisitesAndCostGate()
        {
            Console.WriteLine("--- Prerequisites and cost gates ---");
            var p = new CharacterProgression { WarriorPoints = 1 };
            p.EnsureSkillTreeRootsGranted();

            var missing = p.TryLearnSkillNode("w-sentinel", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, missing,
                "trunk tip without prereq is blocked",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var root = p.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, root,
                "first trunk node learns",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Spent the only available point on Agility: the next trunk node is unaffordable.
            var unaffordable = p.TryLearnSkillNode("w-act-guardup", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.InsufficientPoints, unaffordable,
                "not enough remaining points for another skill",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestBranchesWaitForTrunk()
        {
            Console.WriteLine("--- Branches grow from the trunk tip ---");
            var tree = GameConfiguration.Instance.SkillTrees?.GetTreeForWeapon(WeaponType.Sword);
            var trunk = tree?.Nodes.Where(n => n.Tier > 0 && n.Branch == "Core").OrderBy(n => n.Tier).ToList()
                ?? new List<SkillTreeNodeDefinition>();
            TestBase.AssertEqual(10, trunk.Count, "sword tree opens with a 10-node trunk",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("w-act-guardup", trunk.FirstOrDefault()?.Id ?? "", "Guard Up follows the stat root",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var p = new CharacterProgression { WarriorPoints = 30 };
            p.EnsureSkillTreeRootsGranted();
            p.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
            foreach (var node in trunk.Take(trunk.Count - 1))
                p.TryLearnSkillNode(node.Id, requirePrimaryPath: false);

            var early = p.TryLearnSkillNode("w-c1", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, early,
                "branch locked until the trunk tip is learned",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Every trunk step costs a point: a hero with three points buys Agility, Guard Up and Bladework, not Quickstep.
            var lean = new CharacterProgression { WarriorPoints = 3 };
            lean.EnsureSkillTreeRootsGranted();
            lean.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
            lean.TryLearnSkillNode("w-act-guardup", requirePrimaryPath: false);
            lean.TryLearnSkillNode("w-blade", requirePrimaryPath: false);
            var paid = lean.TryLearnSkillNode("w-act-quickstep", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.InsufficientPoints, paid,
                "Quickstep needs a point like every other step",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(3, lean.GetSpentSkillPoints(WeaponType.Sword), "Agility, Guard Up and Bladework are paid for",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            p.TryLearnSkillNode(trunk[^1].Id, requirePrimaryPath: false);
            var open = p.TryLearnSkillNode("w-c1", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, open,
                "branch opens once the trunk is complete",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestMultiRankSink()
        {
            Console.WriteLine("--- Multi-rank sink up to maxRank ---");
            var root = GameConfiguration.Instance.SkillTrees?.GetNode("w-agi");
            int maxRank = root?.MaxRank ?? 1;
            TestBase.AssertTrue(maxRank >= 2, "Agility (the stat root) allows a multi-rank sink",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var p = new CharacterProgression { WarriorPoints = maxRank * Math.Max(1, root?.Cost ?? 1) };
            p.EnsureSkillTreeRootsGranted();
            for (int i = 1; i <= maxRank; i++)
            {
                var r = p.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
                TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, r,
                    $"Agility rank {i} learns",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            TestBase.AssertEqual(maxRank, p.GetSkillRank("w-agi"), "Agility reached maxRank",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(0, p.GetAvailableSkillPoints(WeaponType.Sword), "all points sunk into Agility ranks",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var capped = p.TryLearnSkillNode("w-agi", requirePrimaryPath: false);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.MaxRankReached, capped,
                "cannot exceed maxRank",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var guardUp = GameConfiguration.Instance.SkillTrees?.GetNode("w-act-guardup");
            TestBase.AssertEqual(1, guardUp?.Cost ?? -1, "action node cost is 1",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1, guardUp?.MaxRank ?? -1, "action node maxRank is 1",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // An action node keeps the ranks its data gives it.
            var ranked = new SkillTreeNodeDefinition { Id = "t-ranked", Name = "Ranked", Type = "Action", Cost = 2, MaxRank = 3, UnlockActionName = "RANKED FIXTURE" };
            var fixture = new SkillTreesConfig { Trees = { new SkillTreeDefinition { Nodes = { ranked } } } }.Normalize();
            TestBase.AssertEqual(3, fixture.GetNode("t-ranked")?.MaxRank ?? -1, "ranked action node keeps maxRank 3",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1, fixture.GetNode("t-ranked")?.Cost ?? -1, "ranked action node costs 1 per rank",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestPrimaryPathGate()
        {
            Console.WriteLine("--- Primary path gate ---");
            var p = new CharacterProgression { BarbarianPoints = 10, WarriorPoints = 1 };
            p.EnsureSkillTreeRootsGranted();
            // A path with no earned points stays closed.
            var denied = p.TryLearnSkillNode("z-int", requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.NotPrimaryPath, denied,
                "cannot spend into a wand tree with 0 wizard points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Secondary class tree spends its own points (switch tree on the skill screen).
            var secondaryNode = p.TryLearnSkillNode("w-agi", requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, secondaryNode,
                "secondary-class node spends warrior points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Viewed tree cycles between paths with points.
            TestBase.AssertTrue(SkillTreeService.CycleViewedPath(p) && SkillTreeService.GetViewedPath(p) == WeaponType.Sword,
                "T cycles skill screen to the sword tree",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(SkillTreeService.BuildDisplayModel(p).PrimaryPath == WeaponType.Sword,
                "display model shows the viewed tree",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            p.SkillTreeViewPath = null;

            string maceRoot = SkillTreeService.Trees.GetRootNodeId(WeaponType.Mace) ?? "";
            var ok = p.TryLearnSkillNode(maceRoot, requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, ok,
                $"can spend into primary mace tree ({maceRoot})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSharedRailSpend()
        {
            Console.WriteLine("--- Hybrid rail: Spellblade tree for Sword primary + Wand secondary ---");
            var p = new CharacterProgression { WarriorPoints = 14, WizardPoints = 12 };
            p.EnsureSkillTreeRootsGranted();
            TestBase.AssertEqualEnum(WeaponType.Sword, p.GetPrimaryClassWeaponType()!.Value,
                "primary is Sword", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var spellblade = SkillTreeService.Trees.Trees.First(t => t.ClassKey == "Spellblade");
            var rail = SkillTreeService.GetSharedRailNodes(p);
            TestBase.AssertTrue(rail.Count > 0 && rail.All(n => spellblade.Nodes.Any(s => s.Id == n.Id)),
                "rail shows the Spellblade hybrid tree",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(p.GetSkillRank("sb-root") >= 1, "hybrid root granted at 10 + 10 points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            int swordBefore = p.GetAvailableSkillPoints(WeaponType.Sword);
            int wandBefore = p.GetAvailableSkillPoints(WeaponType.Wand);
            var learn = p.TryLearnSkillNode("h-sb0", requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, learn,
                "learn Runeguard, the first hybrid skill", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(swordBefore + wandBefore - 1,
                p.GetAvailableSkillPoints(WeaponType.Sword) + p.GetAvailableSkillPoints(WeaponType.Wand),
                "a hybrid rank costs one point split across the parents",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Tier 2 needs 15 points in the lower parent (Wizard has 12).
            var gated = p.TryLearnSkillNode("h-sb3", requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, gated,
                "deep hybrid tier gated on the lower parent's points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var model = SkillTreeService.BuildDisplayModel(p);
            TestBase.AssertTrue(model.HasRail && (model.RailTitle ?? "").Contains("Spellblade", StringComparison.OrdinalIgnoreCase),
                "rail title names the hybrid", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestTreeLayoutGrowsBottomUp()
        {
            Console.WriteLine("--- Skill tree screen grows bottom-up ---");
            var p = new CharacterProgression { WizardPoints = 14, WarriorPoints = 12 };
            p.EnsureSkillTreeRootsGranted();
            var model = SkillTreeService.BuildDisplayModel(p);
            var layout = RPGGame.UI.Avalonia.Renderers.SkillTreeRenderer.GetLayout(model);
            var primary = model.PrimaryNodes;
            int TopOf(string branch, Func<IEnumerable<int>, int> pick) => pick(Enumerable.Range(0, primary.Count)
                .Where(i => string.Equals(primary[i].Branch, branch, StringComparison.OrdinalIgnoreCase))
                .Select(i => layout.Top[i]));

            var trunk = layout.Trunk;
            TestBase.AssertTrue(trunk.Count > 1 && Enumerable.Range(1, trunk.Count - 1).All(k =>
                    primary[trunk[k]].Tier == primary[trunk[k - 1]].Tier
                        ? layout.Top[trunk[k]] == layout.Top[trunk[k - 1]] && layout.ColPos[trunk[k]] > layout.ColPos[trunk[k - 1]]
                        : layout.Top[trunk[k]] < layout.Top[trunk[k - 1]]),
                "trunk climbs from tier 0, same-tier Core choices side by side", ref _testsRun, ref _testsPassed, ref _testsFailed);
            int tipTop = layout.Top[trunk[^1]];
            TestBase.AssertTrue(layout.BranchSeqs.SelectMany(s => s).All(i => layout.Top[i] < tipTop)
                    && layout.ForkRow > layout.TitleRow && layout.ForkRow < tipTop,
                "branches fork above the trunk tip", ref _testsRun, ref _testsPassed, ref _testsFailed);
            // The Confluence nodes (Living Alloy, Grand Equation) were cut 2026-11-18; a tree may have none.
            TestBase.AssertTrue(layout.Confluence.All(c => layout.BranchSeqs.SelectMany(s => s).All(i => layout.Top[c] < layout.Top[i])),
                "Confluence (when a tree has one) crowns the top", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(model.HasRail && layout.RailBaseTop == layout.Top[trunk[0]]
                    && Enumerable.Range(model.PrimaryCount, model.RailNodes.Count).All(i => layout.Top[i] < layout.RailBaseTop),
                "rail base sits level with the roots, its skills above", ref _testsRun, ref _testsPassed, ref _testsFailed);

            bool overlap = false;
            for (int a = 0; a < model.AllNodes.Count; a++)
                for (int b = a + 1; b < model.AllNodes.Count; b++)
                    if (Math.Abs(layout.ColPos[a] - layout.ColPos[b]) < 1
                        && Math.Abs(layout.Top[a] - layout.Top[b]) < RPGGame.UI.Avalonia.Renderers.SkillTreeRenderer.NodeHeight)
                        overlap = true;
            TestBase.AssertTrue(!overlap && layout.Top.All(t => t >= 0 && t + 2 <= layout.ContentHeight),
                "boxes don't overlap and fit the content", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(TopOf("Core", Enumerable.Max) == layout.Top[trunk[0]],
                "lowest box is the tier 0 root", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestCoreForksAreEitherOr()
        {
            Console.WriteLine("--- Trunk is single file; branch tiers are bands with either-or forks ---");
            var tree = SkillTreePrerequisites.FindOwnerTree(SkillTreeService.Trees.GetNode("w-agi")!)!;
            var afterGuard = SkillTreePrerequisites.GetCorePredecessorOptions(tree, SkillTreeService.Trees.GetNode("w-blade")!);
            TestBase.AssertTrue(afterGuard.Count == 1 && afterGuard[0].Id == "w-act-guardup",
                "Bladework needs Guard Up (the trunk does not fork)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            var band = SkillTreePrerequisites.GetBandPredecessorOptions(tree, SkillTreeService.Trees.GetNode("w-c3")!);
            TestBase.AssertTrue(band.Select(n => n.Id).OrderBy(x => x).SequenceEqual(new[] { "w-c1", "w-c2" }),
                "either tier-11 Bronze skill opens Crescendo", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(2, SkillTreePrerequisites.GetBandPredecessorOptions(tree, SkillTreeService.Trees.GetNode("w-c5")!).Count,
                "Tempo Master follows the Crescendo / Second Wind fork", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var p = new CharacterProgression { WarriorPoints = 40 };
            p.EnsureSkillTreeRootsGranted();
            p.TryLearnSkillNode("w-agi", requirePrimaryPath: true);
            foreach (var node in tree.Nodes.Where(n => n.Tier > 0 && n.Branch == "Core").OrderBy(n => n.Tier))
                p.TryLearnSkillNode(node.Id, requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, p.TryLearnSkillNode("w-c3", requirePrimaryPath: true),
                "a band can't be skipped entirely", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, p.TryLearnSkillNode("w-c2", requirePrimaryPath: true),
                "either band skill opens off the trunk tip", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, p.TryLearnSkillNode("w-c3", requirePrimaryPath: true),
                "one skill of the band below is enough to move on", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, p.TryLearnSkillNode("w-c4", requirePrimaryPath: true),
                "Second Wind is shut out once Crescendo is learned", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, p.TryLearnSkillNode("w-c1", requirePrimaryPath: true),
                "the other side of a plain band stays learnable later", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSharedRailRequiresSecondaryAndTag()
        {
            Console.WriteLine("--- Hybrid tree locked below 10 points in a parent ---");
            var p = new CharacterProgression { BarbarianPoints = 20, WarriorPoints = 6 };
            p.EnsureSkillTreeRootsGranted();
            var locked = p.TryLearnSkillNode("wb-attr", requirePrimaryPath: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.PrerequisitesMissing, locked,
                "Warbrute stays locked with 6 Warrior points",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            var solo = new CharacterProgression { WarriorPoints = 5 };
            solo.EnsureSkillTreeRootsGranted();
            TestBase.AssertEqual(0, SkillTreeService.GetSharedRailNodes(solo).Count,
                "no rail without secondary path",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestActionUnlockOnLearn()
        {
            Console.WriteLine("--- Action unlock on learn ---");
            var character = TestDataBuilders.Character().WithName("SkillHero").Build();
            character.Progression.WarriorPoints = 30;
            character.Progression.EnsureSkillTreeRootsGranted();

            SkillTreeService.TryLearn(character, "w-agi", rebuildActions: true);
            var result = SkillTreeService.TryLearn(character, "w-act-guardup", rebuildActions: true);
            TestBase.AssertEqualEnum(CharacterProgression.LearnSkillResult.Success, result,
                "learn the Guard Up action node",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            bool has = character.ActionPool.Any(a =>
                string.Equals(a.action.Name, "GUARD UP", StringComparison.OrdinalIgnoreCase));
            TestBase.AssertTrue(has, "GUARD UP added to action pool after learn",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSkillTreeMenuHandlerBack()
        {
            Console.WriteLine("--- SkillTreeMenuHandler back to GameLoop ---");
            var stateManager = new GameStateManager();
            var character = TestDataBuilders.Character().WithName("TreeHero").Build();
            character.Progression.BarbarianPoints = 5;
            character.Progression.EnsureSkillTreeRootsGranted();
            stateManager.SetCurrentPlayer(character);

            bool back = false;
            var handler = new SkillTreeMenuHandler(stateManager, null);
            handler.ShowGameLoopEvent += () => back = true;
            handler.ShowSkillTree();
            TestBase.AssertEqualEnum(GameState.SkillTree, stateManager.CurrentState,
                "ShowSkillTree transitions to SkillTree",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            handler.HandleMenuInput("0");
            TestBase.AssertEqualEnum(GameState.GameLoop, stateManager.CurrentState,
                "0 returns to GameLoop",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(back, "ShowGameLoopEvent raised",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
