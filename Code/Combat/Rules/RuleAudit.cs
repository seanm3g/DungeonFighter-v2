using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Rule design audit (2026-12-08, Solana reference prep): walks every rule line the active data carries (the RULELINT
    /// sources plus affix-template rules and coded skill rules) and sorts the features they use by what a fixed-record rule
    /// format would need: effects that are code rather than data, rules that change the rule set mid-fight, per-rule state
    /// that must live in the fight, names that need an ID table, draws, and amounts that do not fit whole basis points.
    /// Run with <c>DF.exe RULEAUDIT</c>; see Documentation/Codex/11-onchain/rule-audit.md.
    /// </summary>
    public static class RuleAudit
    {
        public sealed record Hit(string Feature, string Category, string OwnerKind, string Owner, string Line);

        public const string Code = "code, not data";
        public const string Mutation = "changes the rule set";
        public const string State = "per-rule state";
        public const string Names = "name lookups";
        public const string Draws = "draws";
        public const string Precision = "precision";

        private static readonly string[] Categories = { Code, Mutation, State, Draws, Precision, Names };

        public static List<Hit> Run(out int lines)
        {
            RuleLint.Run();
            var hits = new List<Hit>();
            var parsed = RuleLint.LastParsed;
            lines = parsed.Count;
            foreach (var (kind, owner, line, rule) in parsed)
                if (rule != null)
                    Classify(rule, kind.ToString(), owner, line, hits);

            // Affix-template rules are built in code from the mod row: their shapes are fixed, so they are data once listed.
            var probe = new HeadItem("audit", 1, 1) { Material = "Iron" };
            foreach (var mod in LootDataCache.Load().Modifications ?? new List<Modification>())
                foreach (var rule in AffixTemplates.Rules(probe, mod))
                {
                    lines++;
                    hits.Add(new Hit("generated from a mod row (AffixTemplates)", Code, "Item", $"template {mod.Name}", rule.Text ?? rule.When));
                    Classify(rule, "Item", $"template {mod.Name}", rule.Text ?? rule.When, hits);
                }

            // Coded skill rules (SkillRules): node effects that run C#, not a rule line.
            foreach (var node in GameConfiguration.Instance.SkillTrees?.Trees?.SelectMany(t => t.Nodes) ?? Enumerable.Empty<SkillTreeNodeDefinition>())
            {
                string id = node.CustomEffectId ?? node.Id;
                foreach (var row in ConversionTable.Rows.Where(r => string.Equals(r.Owner, id, StringComparison.OrdinalIgnoreCase)))
                    hits.Add(new Hit("conversion row (CODE)", Code, "Skill", $"node {node.Id}", $"CONVERT {row.Label}"));
                foreach (var h in HybridTrees.All)
                {
                    if (string.Equals(id, h.AccumulateAttributeEffect, StringComparison.OrdinalIgnoreCase)
                        || string.Equals(id, h.AccumulateTagEffect, StringComparison.OrdinalIgnoreCase))
                        hits.Add(new Hit("hybrid accumulation (CODE)", Code, "Skill", $"node {node.Id}", id));
                    if (string.Equals(id, SkillRules.HybridActionEffect(h, false), StringComparison.OrdinalIgnoreCase)
                        || string.Equals(id, SkillRules.HybridActionEffect(h, true), StringComparison.OrdinalIgnoreCase))
                        hits.Add(new Hit("hybrid unique action (CODE)", Code, "Skill", $"node {node.Id}", id));
                }
                if (node.DamageModPerRank > 0 || node.HealOnHitPerRank > 0)
                    hits.Add(new Hit("per-rank pack mod (CODE)", Code, "Skill", $"node {node.Id}",
                        $"damageModPerRank {node.DamageModPerRank}, healOnHitPerRank {node.HealOnHitPerRank}"));
            }
            return hits;
        }

        private static void Classify(CrossWireRule r, string kind, string owner, string line, List<Hit> hits)
        {
            void Add(string feature, string category) => hits.Add(new Hit(feature, category, kind, owner, line));

            for (var x = r; x != null; x = x.Then)
            {
                switch (x.Verb)
                {
                    case "REWRITE": Add("REWRITE", Mutation); break;
                    case "SHUFFLE": Add("SHUFFLE (rules)", Mutation); Add("SHUFFLE (rules)", Draws); break;
                    case "RANK": Add("RANK (temporary rank rebuilds the rule book)", Mutation); break;
                    case "MUTE": Add("MUTE", Mutation); break;
                    case "CHARGE": Add("CHARGE", State); break;
                    case "AMPLIFY": Add("AMPLIFY", State); break;
                }
                if (x.Verb == "RETRIGGER" && x.Store.StartsWith("retrigger_play:", StringComparison.OrdinalIgnoreCase))
                    Add("PLAY <card name>", Names);
                if (x.Verb == "RETRIGGER" && x.Store.StartsWith("retrigger_tag:", StringComparison.OrdinalIgnoreCase))
                    Add("RETRIGGER tag", Names);
                if (x.Verb == "STRIP" && (x.Store.Contains("random", StringComparison.OrdinalIgnoreCase) || x.Store.Contains("shuffle", StringComparison.OrdinalIgnoreCase)))
                    Add("random strip op", Draws);
                if (x.TargetMode == "RANDOM")
                    Add("RANDOM target", Draws);
                if (x.After > 0) Add("AFTER (delayed effect queue)", State);
                if (!string.IsNullOrEmpty(x.IfTag)) Add("IFTAG", Names);
                if (x.Then != null && x == r) Add("THEN", State);

                // Amounts: a percent must be whole basis points (2 decimals), a flat amount whole units (rules add flat
                // amounts as integers after the floor) unless it is a % of something.
                double amt = Math.Abs(x.Amount);
                if (amt > 0 && amt < CrossWireRule.SpendAllAmount)
                {
                    double bp = amt * 100;
                    if (Math.Abs(bp - Math.Round(bp)) > 1e-9)
                        Add("amount finer than 0.01 (not whole bp)", Precision);
                    else if (!x.Percent && Math.Abs(amt - Math.Round(amt)) > 1e-9)
                        Add("fractional flat amount", Precision);
                }
                if (x.Chance > 0 && Math.Abs(x.Chance * 100 - Math.Round(x.Chance * 100)) > 1e-9)
                    Add("CHANCE finer than 0.01%", Precision);
            }

            if (r.Every > 0) Add("EVERY", State);
            if (r.Once) Add(r.OncePer == "dungeon" ? "ONCE PER dungeon" : "ONCE", State);
            if (r.Cooldown > 0) Add("COOLDOWN", State);
            if (r.Limit > 0) Add("LIMIT", State);
            if (r.Chance > 0) Add("CHANCE", Draws);
            if (r.Per is { } per && per.Kind is not ("self" or "stat" or "target"))
                Add($"PER {per.Kind.ToUpperInvariant()} (counts gear / strip by name)", Names);
            foreach (var c in r.Conditions.Concat(r.Conditions.SelectMany(c => c.Or ?? new List<RuleCondition>())))
            {
                if (c.Subject is "action" or "tag" or "class" or "prefix" or "weapon" or "prev" or "next")
                    Add($"IF {c.Subject.ToUpperInvariant()} <name>", Names);
                if (c.Key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal))
                    Add("IF RANK:<node>", Names);
                if (c.Key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal))
                    Add("IF COUNT:<event> (event tally)", State);
                if (Math.Abs(c.Value * 100 - Math.Round(c.Value * 100)) > 1e-9)
                    Add("condition value finer than 0.01", Precision);
            }
        }

        public static string Report(IReadOnlyList<Hit> hits, int lines)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# Rule audit ({lines} lines; card set {RPGGame.Data.CardSet.ActiveId ?? "default"})");
            sb.AppendLine();
            sb.AppendLine($"Engine bounds: a rule fires at most once per chain; events past generation {RuleEngine.MaxGeneration} are dropped.");
            foreach (string cat in Categories)
            {
                var inCat = hits.Where(h => h.Category == cat).ToList();
                sb.AppendLine();
                sb.AppendLine($"## {cat}: {inCat.Select(h => (h.Owner, h.Line)).Distinct().Count()} lines");
                foreach (var g in inCat.GroupBy(h => h.Feature).OrderByDescending(g => g.Count()))
                {
                    var owners = g.Select(h => h.Owner).Distinct().ToList();
                    sb.AppendLine($"- {g.Key}: {g.Count()} ({string.Join(", ", g.GroupBy(h => h.OwnerKind).Select(k => $"{k.Key} {k.Count()}"))})");
                    foreach (var h in g.DistinctBy(h => h.Line).Take(4))
                        sb.AppendLine($"    {h.Owner}: {h.Line}");
                }
            }
            return sb.ToString();
        }
    }
}
