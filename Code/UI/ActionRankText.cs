using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using RPGGame.Combat.Rules;


namespace RPGGame.UI
{
    /// <summary>
    /// In-game action text for a ranked action (a skill-tree Action node with <c>maxRank</c> &gt; 1) shows only the
    /// hero's current rank: "+20% / 30% / 40% damage (by War Cry rank)" reads "+30% damage" at rank 2, and rule lines
    /// gated by <c>IF RANK:node...</c> show only the line that holds. The skill tree keeps every rank.
    /// </summary>
    public static class ActionRankText
    {
        private static readonly Regex Ladder = new(
            @"(?<!\d)([+\-]?\d+(?:\.\d+)?%?)((?:\s*/\s*[+\-]?\d+(?:\.\d+)?%?)+)(?![\d.])",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex ByRank = new(
            @"\s*\(by [^()]*\brank\)", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>The skill node that unlocks <paramref name="action"/> and has more than one rank, or null.</summary>
        public static SkillTreeNodeDefinition? RankedNodeFor(Action? action)
        {
            if (action == null || string.IsNullOrWhiteSpace(action.Name))
                return null;
            var trees = SkillTreeService.Trees;
            if (trees?.Trees == null)
                return null;
            return trees.Trees
                .SelectMany(t => t.Nodes)
                .FirstOrDefault(n => n.MaxRank > 1
                    && string.Equals(n.UnlockActionName, action.Name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// The description with every "a / b / c" ladder (as many steps as the node has ranks) cut to the hero's rank
        /// (at least 1) and the "(by X rank)" note removed. Unchanged without a hero or a ranked node.
        /// </summary>
        public static string CurrentRankDescription(Character? hero, Action? action, string text)
        {
            if (hero == null || string.IsNullOrEmpty(text))
                return text;
            var node = RankedNodeFor(action);
            if (node == null)
                return text;
            int rank = Math.Max(1, CrossWires.EffectiveSkillRank(hero, node.Id));
            bool changed = false;
            string result = Ladder.Replace(text, m =>
            {
                var steps = new List<string> { m.Groups[1].Value.Trim() };
                steps.AddRange(m.Groups[2].Value.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                if (steps.Count != node.MaxRank)
                    return m.Value;
                changed = true;
                string pick = steps[Math.Min(rank, steps.Count) - 1];
                // "+20% / 30% / 40%": the later steps carry the first one's sign and unit.
                char sign = steps[0][0];
                if ((sign == '+' || sign == '-') && pick[0] != '+' && pick[0] != '-')
                    pick = sign + pick;
                if (steps[0].EndsWith('%') && !pick.EndsWith('%'))
                    pick += "%";
                return pick;
            });
            return changed ? ByRank.Replace(result, "") : result;
        }

        private static bool IsRankCondition(RuleCondition c) =>
            c.Subject == "self" && c.Or == null && c.RefSubject == null
            && c.Key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal);

        /// <summary>
        /// For display: null when one of <paramref name="rule"/>'s rank gates fails for <paramref name="hero"/> (another
        /// rank's line); otherwise the rule with its met rank gates dropped. Rules without rank gates come back as they are.
        /// </summary>
        public static CrossWireRule? ForCurrentRank(Character? hero, CrossWireRule rule)
        {
            if (hero == null || rule.Conditions.Count == 0 || !rule.Conditions.Any(IsRankCondition))
                return rule;
            foreach (var c in rule.Conditions.Where(IsRankCondition))
            {
                double value = CrossWires.EffectiveSkillRank(hero, c.Key[CrossWireRule.RankKeyPrefix.Length..]);
                bool holds = c.Op switch
                {
                    ">=" => value >= c.Value,
                    "<=" => value <= c.Value,
                    ">" => value > c.Value,
                    "<" => value < c.Value,
                    "=" => Math.Abs(value - c.Value) < 1e-9,
                    _ => value > 0
                };
                if (c.Not)
                    holds = !holds;
                if (!holds)
                    return null;
            }
            return Rewrites.WithConditions(rule, rule.Conditions.Where(c => !IsRankCondition(c)).ToList());
        }
    }
}
