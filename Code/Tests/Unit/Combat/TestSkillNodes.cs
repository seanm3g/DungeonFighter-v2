using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Rules;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// Test fixture: skill nodes built in code. <see cref="With"/> swaps in the shipped trees plus the given nodes
    /// (appended to the named class tree, or a test tree) and restores the previous trees on dispose, so rule tests
    /// do not depend on which nodes the shipped trees happen to have.
    /// </summary>
    internal static class TestSkillNodes
    {
        public static SkillTreeNodeDefinition Rule(string id, string rules, int maxRank = 5, double power = 1.0,
            string branch = "Core", int tier = 0) => new()
        {
            Id = id,
            Name = id,
            Branch = branch,
            Tier = tier,
            Type = "Rule",
            Cost = 1,
            MaxRank = maxRank,
            CustomEffectId = "rule",
            Power = power,
            CrossWire = rules,
        };

        /// <summary>Adds <paramref name="nodes"/> to the tree whose ClassKey is <paramref name="classKey"/> (null: a new test tree).</summary>
        public static IDisposable With(string? classKey, params SkillTreeNodeDefinition[] nodes)
        {
            var previous = GameConfiguration.Instance.SkillTrees;
            var trees = SkillTreesConfig.TryLoadFromGameDataFile() ?? SkillTreesConfig.CreateEmpty();
            var tree = classKey == null
                ? null
                : trees.Trees.FirstOrDefault(t => string.Equals(t.ClassKey, classKey, StringComparison.OrdinalIgnoreCase));
            if (tree == null)
            {
                tree = new SkillTreeDefinition { ClassKey = classKey ?? "TestTree", Title = "Test Tree" };
                trees.Trees.Add(tree);
            }
            tree.Nodes.AddRange(nodes);
            GameConfiguration.Instance.SkillTrees = trees;
            RuleBook.Invalidate();
            return new Restore(previous);
        }

        private sealed class Restore : IDisposable
        {
            private readonly SkillTreesConfig? _previous;
            public Restore(SkillTreesConfig? previous) => _previous = previous;

            public void Dispose()
            {
                GameConfiguration.Instance.SkillTrees = _previous!;
                RuleBook.Invalidate();
            }
        }
    }
}
