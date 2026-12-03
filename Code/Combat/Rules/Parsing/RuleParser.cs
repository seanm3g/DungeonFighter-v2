using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Text to <see cref="CrossWireRule"/>: the rule language's one parser (items, skills, cards, enemies, rooms). Pure apart
    /// from its memo cache: it reads no hero, combat or fight state. It does read the static vocabularies
    /// (<see cref="TriggerEvents"/>, <see cref="Stores"/> ids, <see cref="Rewrites"/> parts, <see cref="VerbSpec"/>) and logs a
    /// COUNTAS line it rejects. It has no side effects on game state: the events a <c>COUNT:event</c> key names are
    /// registered where rule lists are built (<see cref="RuleBook.RegisterCounts"/>: rule books and card rules).
    /// <code>WHEN [EVERY n] [ONCE] [CHANCE n%] [ONCE PER span] [COOLDOWN n] [LIMIT n] [AFTER n] [IF cond [AND cond]...]
    ///   -> VERB ... [ALL|RANDOM|LOWEST] [THEN VERB ...]</code>
    /// </summary>
    public static partial class RuleParser
    {
        // ------------------------------------------------------------------ cache

        private static readonly Dictionary<string, CrossWireRule?> _parsed = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, CrossWireRule?> _scaled = new(StringComparer.Ordinal);
        private static readonly object _lock = new();

        /// <summary>A parsed rule line, memoized by source and text (null results are cached too).</summary>
        public static CrossWireRule? Cached(string spec, string source)
        {
            lock (_lock)
            {
                string key = source + "|" + spec;
                if (!_parsed.TryGetValue(key, out var rule))
                {
                    rule = Parse(spec, source);
                    _parsed[key] = rule;
                }
                return rule;
            }
        }

        /// <summary>A parsed rule line with its amounts scaled (skill rank x node power), memoized; scale 1 = <see cref="Cached"/>.</summary>
        public static CrossWireRule? Scaled(string spec, string source, double scale)
        {
            if (Math.Abs(scale - 1.0) < 1e-9)
                return Cached(spec, source);
            lock (_lock)
            {
                string key = source + "|" + spec + "|" + scale.ToString("R", CultureInfo.InvariantCulture);
                if (!_scaled.TryGetValue(key, out var rule))
                {
                    rule = Parse(spec, source)?.WithScale(scale);
                    _scaled[key] = rule;
                }
                return rule;
            }
        }

        // ------------------------------------------------------------------ outer line: THEN, gates, target word

        /// <summary>
        /// Parses one rule line. 2026-11-28 gates on the left (<c>ONCE PER turn|swing|fight|dungeon</c>, <c>COOLDOWN n</c>,
        /// <c>LIMIT n</c>) and the APPLY target word on the right (<c>ALL</c>, <c>RANDOM</c>, <c>LOWEST</c>) are read here;
        /// the rest goes to the core parser.
        /// </summary>
        public static CrossWireRule? Parse(string? spec, string source = "")
        {
            if (string.IsNullOrWhiteSpace(spec))
                return null;
            int arrow = spec.IndexOf("->", StringComparison.Ordinal);
            if (arrow < 0)
                return null;
            var left = spec[..arrow].Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
            var right = spec[(arrow + 2)..].Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
            // THEN (2026-11-29): `-> A THEN B`; B lands only when A took effect (same event, no gates or conditions of its own).
            int thenAt = right.FindIndex(w => w.Equals("THEN", StringComparison.OrdinalIgnoreCase));
            if (thenAt >= 0)
                return ParseThen(spec, arrow, left, right, thenAt, source);
            if (!TryTakeGates(left, out var gates))
                return null;
            string? targetMode = TakeTargetMode(right);
            bool extra = gates.Written || targetMode != null;
            var rule = ParseCore(extra ? string.Join(" ", left) + " -> " + string.Join(" ", right) : spec, source);
            if (rule == null || !extra)
                return rule;
            if (rule.IsPassive)
                return null;
            rule.OncePer = gates.OncePer;
            rule.Cooldown = gates.Cooldown;
            rule.Limit = gates.Limit;
            rule.After = gates.After;
            rule.TargetMode = targetMode;
            rule.Text = spec.Trim();
            return rule;
        }

        /// <summary><c>-> A THEN B</c>: both halves parse on their own (B with the bare event), neither may be passive.</summary>
        private static CrossWireRule? ParseThen(string spec, int arrow, List<string> left, List<string> right, int thenAt, string source)
        {
            if (left.Count == 0 || thenAt == 0 || thenAt == right.Count - 1)
                return null;
            var first = Parse(spec[..arrow].Trim() + " -> " + string.Join(" ", right.Take(thenAt)), source);
            var second = Parse(left[0] + " -> " + string.Join(" ", right.Skip(thenAt + 1)), source);
            if (first == null || second == null || first.IsPassive || second.IsPassive)
                return null;
            first.Text = spec.Trim();
            second.Text = spec.Trim() + " #then";
            first.Then = second;
            return first;
        }

        /// <summary>Left-side gates read by the outer parser (removed from the words before the core parse).</summary>
        private struct OuterGates
        {
            public string OncePer;
            public int Cooldown, Limit, After;
            /// <summary>Any gate was written (the line is rebuilt and the rule gets its gate fields).</summary>
            public bool Written;
        }

        /// <summary>Takes <c>ONCE PER span</c> (leaving ONCE), <c>COOLDOWN n</c>, <c>LIMIT n</c> and <c>AFTER n</c> out of the
        /// words before IF. False = a malformed gate (the line does not parse).</summary>
        private static bool TryTakeGates(List<string> left, out OuterGates gates)
        {
            gates = new OuterGates { OncePer = "fight" };
            for (int i = 1; i < left.Count && !left[i].Equals("IF", StringComparison.OrdinalIgnoreCase); i++)
            {
                string w = left[i].ToUpperInvariant();
                if (w == "ONCE" && i + 2 < left.Count && left[i + 1].Equals("PER", StringComparison.OrdinalIgnoreCase))
                {
                    gates.OncePer = left[i + 2].ToLowerInvariant();
                    if (gates.OncePer is not ("turn" or "swing" or "fight" or "dungeon"))
                        return false;
                    left.RemoveRange(i + 1, 2);
                    gates.Written = true;
                }
                else if (w is "COOLDOWN" or "LIMIT" or "AFTER")
                {
                    if (i + 1 >= left.Count || !int.TryParse(left[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 1)
                        return false;
                    if (w == "COOLDOWN") gates.Cooldown = n; else if (w == "LIMIT") gates.Limit = n; else gates.After = n;
                    left.RemoveRange(i, 2);
                    i--;
                    gates.Written = true;
                }
            }
            return true;
        }

        /// <summary>Takes a trailing target word (ALL / RANDOM / LOWEST) after a target verb; null when none.</summary>
        private static string? TakeTargetMode(List<string> right)
        {
            // PURGE / STEAL / PASS store n|all: the amount comes first, so `PURGE harden all` keeps `all` as its amount and
            // a target word needs the amount written before it (`PURGE harden all ALL`).
            bool moveVerb = right.Count > 0 && right[0].ToUpperInvariant() is "PURGE" or "STEAL" or "PASS";
            if (right.Count >= (moveVerb ? 4 : 3) && CrossWireRule.TargetVerbs.Contains(right[0].ToUpperInvariant())
                && CrossWireRule.TargetModes.Contains(right[^1].ToUpperInvariant()))
            {
                string mode = right[^1].ToLowerInvariant();
                right.RemoveAt(right.Count - 1);
                return mode;
            }
            return null;
        }

        // ------------------------------------------------------------------ core: left side, then the verb

        /// <summary>What the left side of a line gave: the event, its gates and conditions, and the text the rule keeps.</summary>
        private sealed class RuleHead
        {
            /// <summary>The written event (ONBEAT read as ONTURN), or WHILE for a passive line.</summary>
            public string When = "";
            public bool Passive;
            public int Every;
            public bool Once;
            public double Chance;
            public List<RuleCondition> Conds = new();
            public string Source = "";
            /// <summary>The core line, trimmed (the rule's Text).</summary>
            public string Text = "";
        }

        private static CrossWireRule? ParseCore(string? spec, string source)
        {
            if (string.IsNullOrWhiteSpace(spec))
                return null;
            int arrow = spec.IndexOf("->", StringComparison.Ordinal);
            if (arrow < 0)
                return null;
            var left = spec[..arrow].Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var right = spec[(arrow + 2)..].Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            // SKIPROOM is the one verb that stands alone (2026-11-29).
            if (left.Length == 0 || (right.Length < 2 && !(right.Length == 1 && right[0].Equals("SKIPROOM", StringComparison.OrdinalIgnoreCase))))
                return null;
            var h = ParseHead(left, spec, source);
            if (h == null)
                return null;

            string verb = right[0].ToUpperInvariant();
            // MINT (retired 2026-11-23) is ADD: adding to a material store mints it (MINTBONUS, fight tally, source line).
            if (verb == "MINT")
                verb = "ADD";
            return verb switch
            {
                "AMPLIFY" or "CHARGE" => ParseAmplifyOrCharge(h, verb, right),
                "COUNTAS" or "EXEMPT" => ParseAliasOrExemption(h, verb, right),
                "MUTE" => ParseMute(h, right),
                "IMMUNE" => ParseImmune(h, right),
                "CONVERT" => ParseConvert(h, right),
                "REWRITE" or "SHUFFLE" => ParseRewrite(h, verb, right),
                "NEXTROOM" or "SKIPROOM" => ParseRoomVerb(h, verb, right),
                "TAGAS" or "RANK" or "SETCOUNT" => ParseModifierVerb(h, verb, right),
                "DAMAGE" or "PAY" or "CLEANSE" when !h.Passive => ParseTriggeredDamage(h, verb, right),
                _ => ParseStandardVerb(h, verb, right)
            };
        }

        /// <summary>Left side: <c>WHEN [EVERY n] [ONCE] [CHANCE n%] [IF cond [AND cond]...]</c> (passive WHILE takes only IF).</summary>
        private static RuleHead? ParseHead(string[] left, string spec, string source)
        {
            // WHILEEQUIPPED / ONEQUIP (retired 2026-11-23) read as WHILE: every rule lives on something you hold.
            if (left[0].ToUpperInvariant() is "WHILEEQUIPPED" or "ONEQUIP")
                left[0] = "WHILE";
            bool passive = left[0].Equals("WHILE", StringComparison.OrdinalIgnoreCase);
            if (!passive && !TriggerEvents.IsEvent(left[0]) && !IsLegacyBeat(left[0], out _))
                return null;

            int i = 1;
            if (!TryParseLeftGates(left, passive, ref i, out int every, out bool once, out double chance))
                return null;
            // ONBEAT[:n] (retired 2026-11-23) is ONTURN EVERY n: both count the hero's turns this fight.
            if (!passive && IsLegacyBeat(left[0], out int beat))
            {
                left[0] = "ONTURN";
                if (every <= 1)
                    every = beat;
            }
            var conds = ParseConditions(left, i);
            if (conds == null)
                return null;
            return new RuleHead
            {
                When = passive ? "WHILE" : left[0], Passive = passive, Every = every, Once = once, Chance = chance,
                Conds = conds, Source = source, Text = spec.Trim()
            };
        }

        /// <summary>EVERY n / ONCE / CHANCE n% before IF (triggered lines only). False = a malformed or unknown word.</summary>
        private static bool TryParseLeftGates(string[] left, bool passive, ref int i, out int every, out bool once, out double chance)
        {
            every = 0;
            once = false;
            chance = 0;
            while (i < left.Length && !left[i].Equals("IF", StringComparison.OrdinalIgnoreCase))
            {
                string word = left[i].ToUpperInvariant();
                if (passive)
                    return false;
                if (word == "EVERY" && i + 1 < left.Length)
                {
                    if (!int.TryParse(left[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out every) || every < 1)
                        return false;
                    i += 2;
                }
                else if (word == "ONCE")
                {
                    once = true;
                    i++;
                }
                else if (word == "CHANCE" && i + 1 < left.Length)
                {
                    if (!TryAmount(left[i + 1], out chance, out _) || chance <= 0)
                        return false;
                    chance = Math.Min(1.0, chance / 100.0);
                    i += 2;
                }
                else
                    return false;
            }
            return true;
        }

        /// <summary><c>IF clause [AND clause]...</c> from <paramref name="i"/> (at IF, or past the end for none); null = malformed.</summary>
        private static List<RuleCondition>? ParseConditions(string[] left, int i)
        {
            var conds = new List<RuleCondition>();
            if (i < left.Length)
            {
                i++; // IF
                while (i < left.Length)
                {
                    var cond = ParseClause(left, ref i);
                    if (cond == null)
                        return null;
                    conds.Add(cond);
                    if (i < left.Length)
                    {
                        if (!left[i].Equals("AND", StringComparison.OrdinalIgnoreCase))
                            return null;
                        i++;
                    }
                }
            }
            return conds;
        }

        /// <summary>The first hero-store <c>&gt;=</c> and first target-status conditions (mirrored on the rule for old readers).</summary>
        private static (RuleCondition? Store, RuleCondition? Target) LegacyConditionMirrors(List<RuleCondition> conds) =>
            (conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "self" && c.Op == ">=" && !CrossWireRule.SelfKeys.Contains(c.Key.ToUpperInvariant())),
             conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "target" && !c.Key.Equals("HP", StringComparison.OrdinalIgnoreCase)));
    }
}
