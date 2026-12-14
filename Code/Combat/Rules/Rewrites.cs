using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Rules that rewrite rules (2026-11-29, Documentation/RULE_WIRING.md). A rule line is a sentence of parts; these
    /// verbs change one part of other lines for the fight (or <c>FOR dungeon</c>):
    /// <list type="bullet">
    /// <item><c>REWRITE [FOE] who PART [FROM x] INTO y</c>: every matching line of that owner gets the new part.
    /// PART: EVENT (<c>FROM ONCRITICAL INTO ONCONNECT</c>), STORE (<c>FROM bleed INTO burn</c>), VERB (among ADD, APPLY,
    /// SPEND, PURGE, STEAL, PASS), TARGET (<c>INTO ALL|RANDOM|LOWEST|NONE</c>), SPAN (<c>INTO fight|dungeon</c>), AMOUNT
    /// (<c>INTO 150%</c> multiplies), IF (<c>INTO NONE</c> drops the conditions), GATE (<c>INTO NONE</c> drops EVERY, ONCE,
    /// CHANCE, COOLDOWN, LIMIT, AFTER).</item>
    /// <item><c>SHUFFLE [FOE] who PART</c>: that part is dealt out again at random among the owner's lines that have one
    /// (PART: EVENT, STORE, AMOUNT).</item>
    /// </list>
    /// <c>who</c> is a MUTE target (ITEMS, SKILLS, SETS, CARDS, a slot, ENEMY, ROOM, DUNGEON, ALL, TAG:x). Without FOE the
    /// rewrite is on your own lines; with FOE, on the other side's. Rewritten lines keep their rule identity (owner key + line index), so gate counters carry.
    /// Coded rules and set earn rules are never rewritten. Applied where rule books and card rules are read
    /// (<see cref="RuleBook.For"/>, <see cref="ActionRules"/>).
    /// </summary>
    public static class Rewrites
    {
        public static readonly string[] Parts = { "EVENT", "STORE", "VERB", "TARGET", "SPAN", "AMOUNT", "IF", "GATE" };
        public static readonly string[] ShuffleParts = { "EVENT", "STORE", "AMOUNT" };
        public static readonly string[] StoreVerbs = { "ADD", "APPLY", "SPEND", "PURGE", "STEAL", "PASS" };

        public sealed record Op(string Who, string Part, string? From, string To, string? RuleId);

        private sealed class Table
        {
            public readonly List<Op> Fight = new(), Dungeon = new();
            public int Version;
        }

        private sealed class Cache
        {
            public object? Input;
            public int Version = -1;
            public IReadOnlyList<RuleEntry> Output = Array.Empty<RuleEntry>();
        }

        private static readonly ConditionalWeakTable<Character, Table> _tables = new();
        private static readonly ConditionalWeakTable<Character, Cache> _caches = new();

        private static IEnumerable<Op> OpsOf(Character c) =>
            _tables.TryGetValue(c, out var t) ? t.Fight.Concat(t.Dungeon) : Enumerable.Empty<Op>();

        public static bool Any(Character c) => _tables.TryGetValue(c, out var t) && (t.Fight.Count > 0 || t.Dungeon.Count > 0);

        public static void Add(Character victim, Op op, string? scope)
        {
            var t = _tables.GetOrCreateValue(victim);
            (scope == "dungeon" ? t.Dungeon : t.Fight).Add(op);
            t.Version++;
        }

        public static void ResetFight(Character? c)
        {
            if (c != null && _tables.TryGetValue(c, out var t) && t.Fight.Count > 0)
            {
                t.Fight.Clear();
                t.Version++;
            }
        }

        public static void ResetDungeon(Character? c)
        {
            if (c != null && _tables.TryGetValue(c, out var t) && t.Dungeon.Count > 0)
            {
                t.Dungeon.Clear();
                t.Version++;
            }
        }

        /// <summary>A card line's identity: the card's owner key and the line's index (as <see cref="ActionRules"/> builds it).</summary>
        private static string CardRuleId(Action card, int index) =>
            CrossWires.RuleId(new RuleOwner(RuleOwnerKind.Action, card.Name ?? "action", RuleBook.ActionOrder), index);

        /// <summary>The book with every active rewrite applied (cached per input list and rewrite version).</summary>
        public static IReadOnlyList<RuleEntry> Apply(Character c, IReadOnlyList<RuleEntry> entries)
        {
            if (entries.Count == 0 || !_tables.TryGetValue(c, out var t) || (t.Fight.Count == 0 && t.Dungeon.Count == 0))
                return entries;
            var cache = _caches.GetOrCreateValue(c);
            if (ReferenceEquals(cache.Input, entries) && cache.Version == t.Version)
                return cache.Output;
            var ops = OpsOf(c).ToList();
            var output = new List<RuleEntry>(entries.Count);
            foreach (var e in entries)
            {
                var targets = CrossWires.TargetsOf(c, e.Owner);
                var rule = e.Rule;
                foreach (var op in ops)
                    if (targets.Contains(op.Who) && Transform(rule, op, CrossWires.RuleId(e)) is { } changed)
                        rule = changed;
                output.Add(ReferenceEquals(rule, e.Rule) ? e : new RuleEntry(rule, e.Owner, e.Index));
            }
            cache.Input = entries;
            cache.Version = t.Version;
            cache.Output = output;
            return output;
        }

        /// <summary>A card's rules with the swinger's rewrites applied.</summary>
        public static IReadOnlyList<CrossWireRule> ApplyCard(Actor? source, Action card, IReadOnlyList<CrossWireRule> rules)
        {
            if (rules.Count == 0 || source is not Character c || !Any(c))
                return rules;
            var targets = CrossWires.TargetsOfCard(card);
            var ops = OpsOf(c).Where(o => targets.Contains(o.Who)).ToList();
            if (ops.Count == 0)
                return rules;
            var output = new List<CrossWireRule>(rules.Count);
            for (int i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                string id = CardRuleId(card, i);
                foreach (var op in ops)
                    if (Transform(rule, op, id) is { } changed)
                        rule = changed;
                output.Add(rule);
            }
            return output;
        }

        /// <summary>SHUFFLE: deals <paramref name="part"/> out again at random among <paramref name="who"/>'s lines on
        /// <paramref name="victim"/> that have one. Returns true when anything moved.</summary>
        public static bool Shuffle(Character victim, string who, string part, string? scope)
        {
            // Each line with its identity (a SHUFFLE op targets one rule instance).
            var lines = RuleBook.For(victim)
                .Where(e => e.Rule.Coded == null && !e.Rule.IsPassive
                            && CrossWires.TargetsOf(victim, e.Owner).Contains(who) && ValueOf(e.Rule, part) != null)
                .Select(e => (Rule: e.Rule, Id: CrossWires.RuleId(e))).ToList();
            // Cards are not in the rule book: the strip's cards (and the one swinging) deal in too.
            var cards = new List<Action>(ActionUtilities.GetComboActions(victim));
            if (ActionRules.Swinging(victim) is { } swinging && !cards.Contains(swinging))
                cards.Add(swinging);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var card in cards)
                if (CrossWires.TargetsOfCard(card).Contains(who))
                {
                    var cardRules = ActionRules.For(card);
                    for (int k = 0; k < cardRules.Count; k++)
                    {
                        var r = cardRules[k];
                        string id = CardRuleId(card, k);
                        // A card is its definition: two copies on the strip are one line.
                        if (!r.IsPassive && ValueOf(r, part) != null && seen.Add(id))
                            lines.Add((r, id));
                    }
                }
            if (lines.Count < 2)
                return false;
            var values = lines.Select(l => ValueOf(l.Rule, part)!).ToList();
            var dealt = RandomUtility.Shuffled(values); // SHUFFLE: Fisher-Yates on the gameplay stream
            bool moved = false;
            for (int i = 0; i < lines.Count; i++)
            {
                if (string.Equals(values[i], dealt[i], StringComparison.OrdinalIgnoreCase))
                    continue;
                Add(victim, new Op(who, part, null, dealt[i], lines[i].Id), scope);
                moved = true;
            }
            return moved;
        }

        /// <summary>The current value of <paramref name="part"/> on a line (null = it has none).</summary>
        private static string? ValueOf(CrossWireRule r, string part) => part switch
        {
            "EVENT" => r.IsPassive ? null : r.When,
            "STORE" => StoreVerbs.Contains(r.Verb) && r.Store.Length > 0 ? r.Store : null,
            "AMOUNT" => r.Amount > 0 && r.Amount < CrossWireRule.SpendAllAmount
                ? r.Amount.ToString("R", System.Globalization.CultureInfo.InvariantCulture) : null,
            _ => null
        };

        /// <summary>The line with <paramref name="op"/>'s part changed, or null when it does not apply.</summary>
        public static CrossWireRule? Transform(CrossWireRule r, Op op, string? ruleId)
        {
            if (r.Coded != null)
                return null;
            if (op.RuleId != null && op.RuleId != ruleId)
                return null;
            bool from(string? value) => op.From == null || string.Equals(op.From, value, StringComparison.OrdinalIgnoreCase);
            switch (op.Part)
            {
                case "EVENT":
                    if (r.IsPassive || !from(r.When))
                        return null;
                    return Copy(r, when: op.To);
                case "STORE":
                    if (!StoreVerbs.Contains(r.Verb) || !from(r.Store))
                        return null;
                    return Copy(r, store: op.To);
                case "VERB":
                    if (!StoreVerbs.Contains(r.Verb) || !from(r.Verb) || !StoreVerbs.Contains(op.To))
                        return null;
                    return Copy(r, verb: op.To);
                case "TARGET":
                    if (r.Verb != "APPLY")
                        return null;
                    var c = Copy(r);
                    c.TargetMode = op.To == "none" ? null : op.To;
                    return c;
                case "SPAN":
                    if (r.IsPassive || r.Scope is not ("fight" or "dungeon") || !from(r.Scope))
                        return null;
                    return Copy(r, scope: op.To);
                case "AMOUNT":
                    if (op.To.EndsWith('%'))
                    {
                        if (!double.TryParse(op.To.TrimEnd('%'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double pct)
                            || r.Amount >= CrossWireRule.SpendAllAmount)
                            return null;
                        return Copy(r, amount: r.Amount * pct / 100.0);
                    }
                    return double.TryParse(op.To, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v)
                        ? Copy(r, amount: v * (r.Scale > 0 ? r.Scale : 1)) : null;
                case "IF":
                    return r.Conditions.Count == 0 ? null : Copy(r, dropConditions: true);
                case "GATE":
                    if (r.IsPassive)
                        return null;
                    var g = Copy(r, dropGates: true);
                    g.OncePer = "fight";
                    g.Cooldown = g.Limit = g.After = 0;
                    return g;
            }
            return null;
        }

        /// <summary>A copy of <paramref name="r"/> on another event (ONMATERIAL binding).</summary>
        public static CrossWireRule WithWhen(CrossWireRule r, string when) => Copy(r, when: when);

        /// <summary>A copy of <paramref name="r"/> with its IF clauses replaced (display only: e.g. dropping met rank gates).</summary>
        public static CrossWireRule WithConditions(CrossWireRule r, List<RuleCondition> conditions) => Copy(r, conditions: conditions);

        private static CrossWireRule Copy(CrossWireRule r, string? when = null, string? store = null, string? verb = null,
            string? scope = null, double? amount = null, bool dropConditions = false, bool dropGates = false,
            List<RuleCondition>? conditions = null)
        {
            var c = new CrossWireRule
            {
                When = when ?? r.When, Every = dropGates ? 0 : r.Every, Once = !dropGates && r.Once, Chance = dropGates ? 0 : r.Chance,
                Conditions = dropConditions ? new List<RuleCondition>() : conditions ?? r.Conditions,
                IfStore = dropConditions ? null : r.IfStore, IfAtLeast = dropConditions ? 0 : r.IfAtLeast,
                IfTargetStatus = dropConditions ? null : r.IfTargetStatus,
                Verb = verb ?? r.Verb, Store = store ?? r.Store, Amount = amount ?? r.Amount, Percent = r.Percent, Scope = scope ?? r.Scope,
                PerTargetStatus = r.PerTargetStatus, Per = r.Per, Turns = r.Turns, Shape = r.Shape, IfTag = r.IfTag, Flat = r.Flat,
                Timing = r.Timing, Into = r.Into, Source = r.Source, Text = r.Text, Scale = r.Scale,
                CardStatus = r.CardStatus, OncePer = r.OncePer, Cooldown = r.Cooldown, Limit = r.Limit, TargetMode = r.TargetMode,
                After = r.After, Bare = r.Bare, Then = r.Then
            };
            return c;
        }
    }
}
