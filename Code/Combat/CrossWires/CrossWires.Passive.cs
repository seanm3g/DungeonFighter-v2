using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using RPGGame.Data;

namespace RPGGame
{
    public static partial class CrossWires
    {
        // ------------------------------------------------------------------ modifier verbs: TAGAS / RANK / SETCOUNT

        /// <summary>Per-hero view of the modifier verbs, rebuilt when gear or learned ranks change.</summary>
        private sealed class ModifierView
        {
            public long Signature = long.MinValue;
            public bool Building;
            public List<CrossWireRule> TagAliases = new();
            public Dictionary<string, int> RankBonus = new(StringComparer.OrdinalIgnoreCase);
        }

        // Pure memoization of gear / rank data (rebuilt on signature change), not rule state: it stays here, not in RuleState.
        private static readonly ConditionalWeakTable<Character, ModifierView> _modifierViews = new();

        /// <summary>Hash of worn items, their rules and learned ranks: when it changes, cached rule views rebuild.</summary>
        public static long ModifierSignatureOf(Character hero) => ModifierSignature(hero);

        private static long ModifierSignature(Character hero)
        {
            unchecked
            {
                long h = 23;
                foreach (var item in MaterialSetController.EnumerateEquipped(hero))
                {
                    if (item == null)
                        continue;
                    h = h * 31 + RuntimeHelpers.GetHashCode(item);
                    h = h * 31 + StringComparer.Ordinal.GetHashCode(item.ImplicitRule ?? "");
                    h = h * 31 + (item.Modifications?.Count ?? 0);
                }
                foreach (var temp in RuleState.For(hero).RankTables())
                    foreach (var kv in temp)
                        h += StringComparer.OrdinalIgnoreCase.GetHashCode(kv.Key) * 7919L + kv.Value * 13L;
                var ranks = hero.Progression?.LearnedSkillRanks;
                if (ranks != null)
                {
                    h = h * 31 + ranks.Count;
                    foreach (var kv in ranks)
                        h += StringComparer.OrdinalIgnoreCase.GetHashCode(kv.Key) * 397L + kv.Value;
                }
                return h;
            }
        }

        private static ModifierView View(Character hero)
        {
            var view = _modifierViews.GetValue(hero, _ => new ModifierView());
            long sig = ModifierSignature(hero);
            if (sig == view.Signature || view.Building)
                return view;
            view.Building = true;
            try
            {
                // Rank bonuses first (items only), so node rules collected below already scale by them.
                var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in MaterialSetController.EnumerateEquipped(hero))
                    foreach (var rule in ItemRules(item).Where(r => r.Verb == "RANK" && r.IsPassive))
                        ranks[rule.Store] = ranks.GetValueOrDefault(rule.Store) + RPGGame.Combat.FixedMath.Units(rule.Amount);
                // Ranks from events this fight / dungeon (RANK ... FOR fight|dungeon).
                foreach (var temp in RuleState.For(hero).RankTables())
                    foreach (var kv in temp)
                        ranks[kv.Key] = ranks.GetValueOrDefault(kv.Key) + kv.Value;
                view.RankBonus = ranks;
                // Read items and nodes directly (not the RuleBook, which is built from this view's rank bonus).
                view.TagAliases = MaterialSetController.EnumerateEquipped(hero).SelectMany(ItemRules)
                    .Concat(LearnedNodeRuleGroups(hero, ranks).SelectMany(g => g.Rules))
                    .Where(r => r.Verb == "TAGAS").ToList();
                view.Signature = sig;
            }
            finally
            {
                view.Building = false;
            }
            return view;
        }

        /// <summary>An item's own rules: its base modifier and its RULE / CROSSWIRE prefixes.</summary>
        public static IEnumerable<CrossWireRule> ItemRules(Item? item)
        {
            if (item == null)
                yield break;
            foreach (string part in BaseModifierParts(item))
            {
                var rule = RuleParser.Cached(part, item.Name);
                if (rule != null)
                    yield return rule;
            }
            foreach (var mod in item.Modifications ?? new List<Modification>())
            {
                if (mod == null)
                    continue;
                foreach (var rule in RulesOf(mod, item.Name))
                    yield return rule;
                foreach (var rule in AffixTemplates.Rules(item, mod))
                    yield return rule;
            }
        }

        private static IEnumerable<string> BaseModifierParts(Item item) =>
            (item.ImplicitRule ?? "").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);

        /// <summary>
        /// Effective-rank bonus worn items give a learned skill node (<c>WHILE -> RANK node_id n</c>). Zero while the node is
        /// unlearned: gear deepens a skill you took, it does not grant one. Prerequisites and the skill screen read learned ranks.
        /// </summary>
        public static int SkillRankBonus(Character? hero, string? nodeId)
        {
            if (hero?.Progression == null || hero is Enemy || string.IsNullOrWhiteSpace(nodeId)
                || hero.Progression.GetSkillRank(nodeId) < 1)
                return 0;
            return View(hero).RankBonus.GetValueOrDefault(nodeId);
        }

        /// <summary>Worn RANK bonuses by node id (learned or not; callers check). Empty for most heroes.</summary>
        public static IReadOnlyDictionary<string, int> SkillRankBonuses(Character? hero) =>
            hero == null || hero is Enemy ? new Dictionary<string, int>() : View(hero).RankBonus;

        /// <summary>Learned rank + worn RANK bonus (0 when unlearned).</summary>
        public static int EffectiveSkillRank(Character? hero, string nodeId)
        {
            int learned = hero?.Progression?.GetSkillRank(nodeId) ?? 0;
            return learned < 1 ? 0 : learned + SkillRankBonus(hero, nodeId);
        }

        /// <summary>
        /// True when <paramref name="action"/> has <paramref name="tag"/>, or counts as it through an active
        /// <c>WHILE [IF ACTION|TAG|CLASS …] -> TAGAS tag</c> rule (worn modifiers, skill nodes). Rule conditions, PER TAGS,
        /// cadence ifTag / perTag, strip adjacency and class-tag counts read tags through here. Alias conditions see the
        /// action's own tags only (no chains).
        /// </summary>
        public static bool HasTag(Character? hero, Action? action, string? tag)
        {
            if (action == null || string.IsNullOrWhiteSpace(tag))
                return false;
            string t = tag.Trim();
            if (action.Tags != null && action.Tags.Any(x => string.Equals(x?.Trim(), t, StringComparison.OrdinalIgnoreCase)))
                return true;
            if (hero == null || hero is Enemy)
                return false;
            foreach (var alias in View(hero).TagAliases)
            {
                if (!alias.Store.Equals(t, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (alias.Conditions.All(c => c.Subject switch
                    {
                        "action" => string.Equals(action.Name?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase),
                        "tag" => action.Tags?.Any(x => string.Equals(x?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase)) == true,
                        "class" => GearActionPools.IsClassActionFor(action.Tags, new[] { c.Key }),
                        "weapon" => hero.Equipment.Weapon is WeaponItem w
                            && string.Equals(w.WeaponType.ToString(), c.Key, StringComparison.OrdinalIgnoreCase),
                        _ => false
                    }))
                    return true;
            }
            return false;
        }

        /// <summary>SETCOUNT on worn pieces of <paramref name="material"/>: extra set count (base modifier "counts twice").</summary>
        public static int ExtraSetCount(Character hero, string material)
        {
            int n = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item == null || !string.Equals(ItemMaterialRules.RemapLegacyMaterial(item.Material), material, StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (var r in ItemRules(item))
                    if (r.Verb == "SETCOUNT")
                        n += RPGGame.Combat.FixedMath.Units(r.Amount);
            }
            return n;
        }

        // ------------------------------------------------------------------ passive (WHILE) rules

        private static bool TreesHavePassive()
        {
            if (_treesHavePassive is bool known)
                return known;
            bool any = SkillTreeService.Trees?.Trees.SelectMany(t => t.Nodes)
                .Any(n => n.CrossWire?.TrimStart().StartsWith("WHILE", StringComparison.OrdinalIgnoreCase) == true) ?? false;
            _treesHavePassive = any;
            return any;
        }

        /// <summary>
        /// Sum of the hero's passive rules for <paramref name="stat"/> (DAMAGE / ARMOR / SPEED in %, HIT / COMBO /
        /// CRIT in roll points) whose conditions hold against <paramref name="target"/> (default: current target).
        /// </summary>
        /// <param name="action">The swing, for ACTION / TAG / CLASS conditions; rules with those conditions are skipped
        /// when it is null (attack speed and roll bonuses are computed without a swing).</param>
        /// <param name="actionOnly">Only rules with a swing condition (for callers that already counted the others).</param>
        /// <param name="parts">When given, receives each line that counted as (owner name, value), for breakdowns.</param>
        public static double Passive(Character? hero, string stat, Actor? target = null, Action? action = null, bool actionOnly = false,
            List<(string Source, double Value)>? parts = null)
        {
            // Enemies: their written WHILE lines (DAMAGE / ARMOR / SPEED / HIT / CRIT; 2026-11-28); their book holds nothing else.
            if (hero == null || (hero is Enemy && !EnemyPassive(stat)))
                return 0;
            // Attribute rules can read attributes (PER INT, IF STR>=…): nested reads leave rule attributes out.
            bool attribute = CrossWireRule.AttributeStats.Contains(stat.ToUpperInvariant());
            if (attribute && _attributeDepth > 0)
                return 0;
            if (attribute)
                _attributeDepth++;
            try
            {
                double sum = 0;
                bool resolved = false;
                bool nodes = TreesHavePassive();
                foreach (var entry in Combat.Rules.RuleBook.For(hero))
                {
                    var rule = entry.Rule;
                    if (entry.Owner.Kind == Combat.Rules.RuleOwnerKind.Set || rule.Coded != null
                        || (!nodes && entry.Owner.Kind == Combat.Rules.RuleOwnerKind.Skill))
                        continue;
                    if (!rule.IsPassive || !rule.Verb.Equals(stat, StringComparison.OrdinalIgnoreCase))
                        continue;
                    // ARMOR n% scales armor here; flat ARMOR n is summed by ArmorFlat.
                    if (rule.Verb == "ARMOR" && !rule.Percent)
                        continue;
                    bool readsAction = rule.Conditions.Any(c => c.ReadsAction);
                    if ((actionOnly && !readsAction) || (action == null && readsAction))
                        continue;
                    if (!resolved)
                    {
                        target ??= HeroEventHub.CurrentTarget(hero);
                        resolved = true;
                    }
                    // The line's own owner (CHARGES, AMPLIFY on its conditions).
                    var c = new RuleContext(hero) { Target = target, Action = action, Owner = entry.Owner };
                    if (!ConditionsHold(c, rule))
                        continue;
                    double v = rule.Amount;
                    if (rule.Per != null)
                        v *= PerValue(c, rule.Per);
                    double line = v * AmplifyFor(c, entry.Owner);
                    sum += line;
                    parts?.Add((entry.Owner.Name, line));
                }
                if (hero is Enemy granted && !actionOnly)
                {
                    double bonus = EnemyBonuses.Get(granted, stat);
                    sum += bonus;
                    if (bonus != 0)
                        parts?.Add(("Granted", bonus));
                }
                return sum;
            }
            finally
            {
                if (attribute)
                    _attributeDepth--;
            }
        }

        /// <summary>Sum of passive <paramref name="verb"/> rules that pass <paramref name="pick"/> and hold now (no swing).</summary>
        private static double SumPassive(Character hero, string verb, Func<CrossWireRule, bool> pick)
        {
            double sum = 0;
            Actor? target = null;
            bool resolved = false;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != verb || !pick(rule) || rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (!resolved)
                {
                    target = HeroEventHub.CurrentTarget(hero);
                    resolved = true;
                }
                if (!ConditionsHold(hero, target, rule))
                    continue;
                sum += rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per));
            }
            return sum;
        }

        /// <summary>Damage <paramref name="defender"/> takes after its passive TAKEN lines (2026-11-29; -n% = n% less). Read
        /// against the attacker (TARGET conditions); never below 0.</summary>
        public static int ScaleTaken(Character defender, Actor? attacker, int damage)
        {
            if (damage <= 0)
                return damage;
            double pct = Passive(defender, "TAKEN", attacker);
            if (pct == 0)
                return damage;
            // Its own reduction step: floor(damage × max(0, 10,000 + TAKEN bp) / 10,000).
            return Math.Max(0, RPGGame.Combat.FixedMath.ApplyBp(damage, Math.Max(0, RPGGame.Combat.FixedMath.One + RPGGame.Combat.FixedMath.PctToBp(pct))));
        }

        /// <summary>Re-entrancy guard only (MAXHP conditions reading max HP), not rule semantics.</summary>
        [ThreadStatic] private static int _maxHpDepth;

        /// <summary>
        /// Passive MAXHP lines (2026-11-29): flat points and % of max HP, summed separately. Their conditions can read HP %,
        /// which reads max HP: nested reads leave rule max HP out.
        /// </summary>
        public static (double Flat, double Pct) MaxHpPassive(Character hero)
        {
            if (_maxHpDepth > 0 || hero is Enemy)
                return (0, 0);
            _maxHpDepth++;
            try
            {
                double flat = 0, pct = 0;
                Actor? target = null;
                bool resolved = false;
                foreach (var entry in Combat.Rules.RuleBook.For(hero))
                {
                    var rule = entry.Rule;
                    if (!rule.IsPassive || rule.Verb != "MAXHP" || rule.Conditions.Any(c => c.ReadsAction))
                        continue;
                    if (!resolved)
                    {
                        target = HeroEventHub.CurrentTarget(hero);
                        resolved = true;
                    }
                    if (!ConditionsHold(hero, target, rule))
                        continue;
                    double v = rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per)) * AmplifyFor(hero, entry.Owner);
                    if (rule.Percent) pct += v; else flat += v;
                }
                return (flat, pct);
            }
            finally
            {
                _maxHpDepth--;
            }
        }

        /// <summary>Flat armor from <c>WHILE -> ARMOR n</c> rules (no %), e.g. <c>ARMOR 1 PER LASTROLL</c>.</summary>
        public static int ArmorFlat(Character? hero) =>
            hero == null ? 0 : RPGGame.Combat.FixedMath.Units(SumPassive(hero, "ARMOR", r => !r.Percent));

        private static bool EnemyPassive(string stat) =>
            Array.IndexOf(Combat.Rules.EnemyRules.EnemyPassiveVerbs, stat.ToUpperInvariant()) >= 0;

        /// <summary>
        /// DROP rules: chance (0-1) that an armor drop takes a material, keyed by class tag (one of its three materials)
        /// or material name. Chances for the same key add up, capped at 1.
        /// </summary>
        public static Dictionary<string, double> DropChances(Character? hero)
        {
            var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (hero == null || hero is Enemy)
                return map;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "DROP" || rule.Conditions.Any(c => c.ReadsAction)
                    || !ConditionsHold(hero, HeroEventHub.CurrentTarget(hero), rule))
                    continue;
                double share = rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, null, rule.Per)) / 100.0;
                string key = rule.Store.ToLowerInvariant();
                map[key] = Math.Min(1.0, map.GetValueOrDefault(key) + share);
            }
            return map;
        }

        /// <summary>
        /// MINTBONUS rules: extra units on each mint of <paramref name="keyword"/> (rules name the keyword, its material, or
        /// the class whose materials include it). Whole units.
        /// </summary>
        public static int MintBonus(Character? hero, string? keyword)
        {
            if (hero == null || hero is Enemy || string.IsNullOrWhiteSpace(keyword))
                return 0;
            var build = MaterialBuildsLoader.FindByKeyword(keyword);
            string? material = build?.Material;
            bool Names(CrossWireRule r)
            {
                string who = r.Store;
                if (string.Equals(who, keyword, StringComparison.OrdinalIgnoreCase)
                    || (material != null && string.Equals(who, material, StringComparison.OrdinalIgnoreCase)))
                    return true;
                return material != null && ClassTags.All.Contains(who, StringComparer.OrdinalIgnoreCase)
                    && ClassTags.MaterialsOf(who).Any(m => string.Equals(m, material, StringComparison.OrdinalIgnoreCase));
            }
            return (int)Math.Floor(SumPassive(hero, "MINTBONUS", Names) + 1e-9);
        }

        /// <summary>Swing-scoped SPEED rules (IF ACTION / TAG / CLASS) for <paramref name="action"/>, in % (+ = faster), floored at -50.
        /// The unscoped SPEED rules are already in the hero's attack speed.</summary>
        public static double ActionSpeedPercent(Character? hero, Action? action) =>
            action == null || hero == null || hero is Enemy ? 0 : Math.Max(-50, Passive(hero, "SPEED", null, action, actionOnly: true));

        /// <summary>POTENCY rules for <paramref name="status"/> (bleed / burn / poison / acid), in %: how much harder the hero's
        /// ticks of it hit a foe. <paramref name="action"/> is the swing that applied it (for swing conditions).</summary>
        public static double Potency(Character? hero, string status, Action? action = null, Actor? target = null)
        {
            if (hero == null || hero is Enemy || string.IsNullOrWhiteSpace(status))
                return 0;
            double sum = 0;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "POTENCY" || !rule.Store.Equals(status, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (action == null && rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (ConditionsHold(hero, target ?? HeroEventHub.CurrentTarget(hero), rule, action: action))
                    sum += rule.Amount;
            }
            return sum;
        }

        /// <summary>Every POTENCY status for the hero in one pass (null when none apply).</summary>
        public static Dictionary<string, double>? PotencyAll(Character? hero, Action? action, Actor? target)
        {
            if (hero == null || hero is Enemy)
                return null;
            Dictionary<string, double>? map = null;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "POTENCY")
                    continue;
                if (action == null && rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (!ConditionsHold(hero, target, rule, action: action))
                    continue;
                map ??= new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                map[rule.Store] = (map.TryGetValue(rule.Store, out double v) ? v : 0) + rule.Amount;
            }
            return map;
        }
    }
}
