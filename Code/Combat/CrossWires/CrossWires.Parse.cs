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
    public sealed partial class CrossWireRule
    {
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
            string oncePer = "fight";
            int cooldown = 0, limit = 0, after = 0;
            string? targetMode = null;
            bool extra = false;
            for (int i = 1; i < left.Count && !left[i].Equals("IF", StringComparison.OrdinalIgnoreCase); i++)
            {
                string w = left[i].ToUpperInvariant();
                if (w == "ONCE" && i + 2 < left.Count && left[i + 1].Equals("PER", StringComparison.OrdinalIgnoreCase))
                {
                    oncePer = left[i + 2].ToLowerInvariant();
                    if (oncePer is not ("turn" or "swing" or "fight" or "dungeon"))
                        return null;
                    left.RemoveRange(i + 1, 2);
                    extra = true;
                }
                else if (w is "COOLDOWN" or "LIMIT" or "AFTER")
                {
                    if (i + 1 >= left.Count || !int.TryParse(left[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 1)
                        return null;
                    if (w == "COOLDOWN") cooldown = n; else if (w == "LIMIT") limit = n; else after = n;
                    left.RemoveRange(i, 2);
                    i--;
                    extra = true;
                }
            }
            // PURGE / STEAL / PASS store n|all: the amount comes first, so `PURGE harden all` keeps `all` as its amount and
            // a target word needs the amount written before it (`PURGE harden all ALL`).
            bool moveVerb = right.Count > 0 && right[0].ToUpperInvariant() is "PURGE" or "STEAL" or "PASS";
            if (right.Count >= (moveVerb ? 4 : 3) && TargetVerbs.Contains(right[0].ToUpperInvariant())
                && TargetModes.Contains(right[^1].ToUpperInvariant()))
            {
                targetMode = right[^1].ToLowerInvariant();
                right.RemoveAt(right.Count - 1);
                extra = true;
            }
            var rule = ParseCore(extra ? string.Join(" ", left) + " -> " + string.Join(" ", right) : spec, source);
            if (rule == null || !extra)
                return rule;
            if (rule.IsPassive)
                return null;
            rule.OncePer = oncePer;
            rule.Cooldown = cooldown;
            rule.Limit = limit;
            rule.After = after;
            rule.TargetMode = targetMode;
            rule.Text = spec.Trim();
            return rule;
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
            // WHILEEQUIPPED / ONEQUIP (retired 2026-11-23) read as WHILE: every rule lives on something you hold.
            if (left[0].ToUpperInvariant() is "WHILEEQUIPPED" or "ONEQUIP")
                left[0] = "WHILE";
            bool passive = left[0].Equals("WHILE", StringComparison.OrdinalIgnoreCase);
            if (!passive && !TriggerEvents.IsEvent(left[0]) && !IsLegacyBeat(left[0], out _))
                return null;

            // Left: WHEN [EVERY n] [ONCE] [CHANCE n%] [IF cond [AND cond]...]
            int i = 1, every = 0;
            bool once = false;
            double chance = 0;
            while (i < left.Length && !left[i].Equals("IF", StringComparison.OrdinalIgnoreCase))
            {
                string word = left[i].ToUpperInvariant();
                if (passive)
                    return null;
                if (word == "EVERY" && i + 1 < left.Length)
                {
                    if (!int.TryParse(left[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out every) || every < 1)
                        return null;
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
                        return null;
                    chance = Math.Min(1.0, chance / 100.0);
                    i += 2;
                }
                else
                    return null;
            }
            // ONBEAT[:n] (retired 2026-11-23) is ONTURN EVERY n: both count the hero's turns this fight.
            if (!passive && IsLegacyBeat(left[0], out int beat))
            {
                left[0] = "ONTURN";
                if (every <= 1)
                    every = beat;
            }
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

            string verb = right[0].ToUpperInvariant();
            // MINT (retired 2026-11-23) is ADD: adding to a material store mints it (MINTBONUS, fight tally, source line).
            if (verb == "MINT")
                verb = "ADD";
            if (verb is "AMPLIFY" or "CHARGE")
            {
                // AMPLIFY who n% [FOR fight|dungeon]: rules of that owner are n% stronger (passive, or from an event for the
                // fight / dungeon). CHARGE n [FOR ...]: +n charges on the rule's own owner (read as CHARGES). 2026-11-28.
                int ai = verb == "AMPLIFY" ? 2 : 1;
                if (right.Length != ai + 1 && right.Length != ai + 3)
                    return null;
                if (!TryAmount(right[ai], out double av, out _) || av == 0)
                    return null;
                string aspan = "fight";
                if (right.Length == ai + 3)
                {
                    if (passive || !right[ai + 1].Equals("FOR", StringComparison.OrdinalIgnoreCase))
                        return null;
                    aspan = right[ai + 2].ToLowerInvariant();
                }
                if (aspan is not ("fight" or "dungeon") || (verb == "CHARGE" && passive))
                    return null;
                string who = "";
                if (verb == "AMPLIFY")
                {
                    who = right[1].StartsWith("TAG:", StringComparison.OrdinalIgnoreCase)
                        ? "TAG:" + right[1][4..].ToLowerInvariant()
                        : right[1].ToUpperInvariant();
                    if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !AmplifyTargets.Contains(who))
                        return null;
                    if (who == "SELF" && passive)
                        return null;
                }
                return new CrossWireRule
                {
                    When = passive ? "WHILE" : left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = who, Amount = av, Percent = verb == "AMPLIFY", Scope = passive ? "" : aspan,
                    Source = source, Text = spec.Trim()
                };
            }
            if (verb is "COUNTAS" or "EXEMPT")
            {
                // COUNTAS <event> (triggered) / EXEMPT <rule> (passive): no amount.
                if (right.Length != 2 || (verb == "COUNTAS") == passive)
                    return null;
                string what = right[1].ToUpperInvariant();
                if (verb == "COUNTAS" ? !TriggerEvents.IsEvent(what) : !Exemptions.Contains(what))
                    return null;
                // COUNTAS folds one combat event into another; hub events (ONCASH, ONSTATUSAPPLY, ...) have no combat event
                // to re-read, so the alias would never fire. Say so instead of loading a dead rule.
                if (verb == "COUNTAS" && (!IsCombatEvent(left[0]) || !IsCombatEvent(what)))
                {
                    RPGGame.DebugLogger.WriteCombatDebug("CrossWires",
                        $"{source}: '{spec.Trim()}' ignored: COUNTAS only links combat events, not hub events");
                    return null;
                }
                return new CrossWireRule
                {
                    When = passive ? "WHILE" : left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = what, Amount = 1, Source = source, Text = spec.Trim()
                };
            }
            if (verb is "MUTE" or "IMMUNE" or "CONVERT")
            {
                // 2026-11-28. MUTE who [FOR fight|dungeon] (passive, or from an event for the fight / dungeon): the other
                // side's rules of that owner do nothing. IMMUNE status|all (passive): that status cannot land on you.
                // CONVERT from [INTO] to (passive): statuses of that kind you put on someone land as the other.
                if (verb == "CONVERT" && !passive)
                    return null;
                if (verb == "MUTE")
                {
                    if (right.Length is not (2 or 4 or 5))
                        return null;
                    string who = right[1].StartsWith("TAG:", StringComparison.OrdinalIgnoreCase)
                        ? "TAG:" + right[1][4..].ToLowerInvariant()
                        : right[1].ToUpperInvariant();
                    if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !MuteTargets.Contains(who))
                        return null;
                    string mspan = "fight";
                    int mturns = 1;
                    if (right.Length >= 4)
                    {
                        if (passive || !right[2].Equals("FOR", StringComparison.OrdinalIgnoreCase))
                            return null;
                        mspan = right[3].ToLowerInvariant();
                        // MUTE who FOR turns n (2026-11-29): for n of the holder's turns.
                        if (right.Length == 5 && (mspan != "turns" || !int.TryParse(right[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out mturns) || mturns < 1))
                            return null;
                        if (right.Length == 4 && mspan == "turns")
                            return null;
                    }
                    if (mspan is not ("fight" or "dungeon" or "turns"))
                        return null;
                    return new CrossWireRule
                    {
                        When = passive ? "WHILE" : left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                        Verb = verb, Store = who, Amount = 1, Scope = passive ? "" : mspan, Turns = mturns, Source = source, Text = spec.Trim()
                    };
                }
                static bool IsStatus(string s) => Stores.TryGet(s, out var d) && d.Kind == StoreKind.Status;
                if (verb == "IMMUNE")
                {
                    string s = right.Length >= 2 ? right[1].ToLowerInvariant() : "";
                    if (s != "all" && !IsStatus(s))
                        return null;
                    if (passive)
                        return right.Length != 2 ? null
                            : new CrossWireRule { When = "WHILE", Conditions = conds, Verb = verb, Store = s, Amount = 1, Source = source, Text = spec.Trim() };
                    // IMMUNE status FOR turns n (2026-11-29): from an event, for n of your turns.
                    if (right.Length != 5 || !right[2].Equals("FOR", StringComparison.OrdinalIgnoreCase) || !right[3].Equals("turns", StringComparison.OrdinalIgnoreCase)
                        || !int.TryParse(right[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int iturns) || iturns < 1)
                        return null;
                    return new CrossWireRule
                    {
                        When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                        Verb = verb, Store = s, Amount = 1, Scope = "turns", Turns = iturns, Source = source, Text = spec.Trim()
                    };
                }
                if (right.Length is not (3 or 4) || (right.Length == 4 && !right[2].Equals("INTO", StringComparison.OrdinalIgnoreCase)))
                    return null;
                string from = right[1].ToLowerInvariant(), to = right[^1].ToLowerInvariant();
                if (from == to || !IsStatus(from) || !IsStatus(to))
                    return null;
                return new CrossWireRule { When = "WHILE", Conditions = conds, Verb = verb, Store = from, Into = to, Amount = 1, Source = source, Text = spec.Trim() };
            }
            if (verb is "REWRITE" or "SHUFFLE")
            {
                // 2026-11-29: REWRITE [FOE] who PART [FROM x] INTO y [FOR fight|dungeon] / SHUFFLE [FOE] who PART [FOR ...].
                if (passive)
                    return null;
                var w = right.Skip(1).ToList();
                string rspan = "fight";
                if (w.Count >= 2 && w[^2].Equals("FOR", StringComparison.OrdinalIgnoreCase))
                {
                    rspan = w[^1].ToLowerInvariant();
                    w.RemoveRange(w.Count - 2, 2);
                }
                if (rspan is not ("fight" or "dungeon"))
                    return null;
                bool foe = w.Count > 0 && w[0].Equals("FOE", StringComparison.OrdinalIgnoreCase);
                if (foe)
                    w.RemoveAt(0);
                if (w.Count < 2)
                    return null;
                string who = w[0].StartsWith("TAG:", StringComparison.OrdinalIgnoreCase) ? "TAG:" + w[0][4..].ToLowerInvariant() : w[0].ToUpperInvariant();
                if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !MuteTargets.Contains(who))
                    return null;
                string part = w[1].ToUpperInvariant();
                string spec2;
                if (verb == "SHUFFLE")
                {
                    if (w.Count != 2 || !Rewrites.ShuffleParts.Contains(part))
                        return null;
                    spec2 = part;
                }
                else
                {
                    if (!Rewrites.Parts.Contains(part))
                        return null;
                    string? fromWord = null;
                    int k2 = 2;
                    if (k2 + 1 < w.Count && w[k2].Equals("FROM", StringComparison.OrdinalIgnoreCase))
                    {
                        fromWord = w[k2 + 1];
                        k2 += 2;
                    }
                    if (k2 + 2 != w.Count || !w[k2].Equals("INTO", StringComparison.OrdinalIgnoreCase))
                        return null;
                    string to = w[k2 + 1];
                    bool okTo = part switch
                    {
                        "EVENT" => TriggerEvents.IsEvent(to) && (fromWord == null || TriggerEvents.IsEvent(fromWord)),
                        "STORE" => Stores.TryGet(to.ToLowerInvariant(), out _) || Stores.TryGet(to, out _),
                        "VERB" => Rewrites.StoreVerbs.Contains(to.ToUpperInvariant()),
                        "TARGET" => TargetModes.Contains(to.ToUpperInvariant()) || to.Equals("NONE", StringComparison.OrdinalIgnoreCase),
                        "SPAN" => to.ToLowerInvariant() is "fight" or "dungeon",
                        "AMOUNT" => TryAmount(to, out double av2, out _) && av2 > 0,
                        _ => to.Equals("NONE", StringComparison.OrdinalIgnoreCase)
                    };
                    if (!okTo)
                        return null;
                    string norm(string x) => part switch
                    {
                        "EVENT" or "VERB" => x.ToUpperInvariant(),
                        "TARGET" or "SPAN" or "IF" or "GATE" => x.ToLowerInvariant(),
                        "STORE" => Stores.TryGet(x.ToLowerInvariant(), out _) ? x.ToLowerInvariant() : x,
                        _ => x
                    };
                    spec2 = part + "|" + (fromWord == null ? "*" : norm(fromWord)) + "|" + norm(to);
                }
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = (foe ? "FOE:" : "") + who, Into = spec2, Amount = 1, Scope = rspan, Source = source, Text = spec.Trim()
                };
            }
            if (verb is "NEXTROOM" or "SKIPROOM")
            {
                // 2026-11-29: NEXTROOM AFFIX name | NEXTROOM ENEMIES -n | SKIPROOM [n].
                if (passive)
                    return null;
                string store2 = "";
                double n2 = 1;
                if (verb == "SKIPROOM")
                {
                    if (right.Length > 2 || (right.Length == 2 && (!TryAmount(right[1], out n2, out bool sp) || sp || n2 < 1)))
                        return null;
                }
                else
                {
                    if (right.Length != 3)
                        return null;
                    string what2 = right[1].ToUpperInvariant();
                    if (what2 == "AFFIX")
                        store2 = "affix:" + right[2];
                    else if (what2 == "ENEMIES" && TryAmount(right[2], out double en, out bool ep) && !ep && en < 0)
                    {
                        store2 = "enemies";
                        n2 = -en;
                    }
                    else
                        return null;
                }
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = store2, Amount = n2, Source = source, Text = spec.Trim()
                };
            }
            if (verb is "TAGAS" or "RANK" or "SETCOUNT")
            {
                // Modifier verbs (2026-11-17), passive only: TAGAS tag (the swing's action also counts as that tag),
                // RANK node_id n (+n effective rank on a learned skill node), SETCOUNT n (this piece counts n more toward its
                // material set; item modifiers only).
                if (!passive)
                {
                    // RANK node n [FOR fight|dungeon] on an event (2026-11-28): a temporary rank, the fight by default.
                    if (verb != "RANK" || right.Length is not (3 or 5)
                        || !TryAmount(right[2], out double rn, out bool rpct) || rpct || rn < 1)
                        return null;
                    string rspan = right.Length == 5 && right[3].Equals("FOR", StringComparison.OrdinalIgnoreCase)
                        ? right[4].ToLowerInvariant() : right.Length == 3 ? "fight" : "";
                    if (rspan is not ("fight" or "dungeon"))
                        return null;
                    return new CrossWireRule
                    {
                        When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                        Verb = "RANK", Store = right[1].ToLowerInvariant(), Amount = rn, Scope = rspan, Source = source, Text = spec.Trim()
                    };
                }
                string what = verb == "SETCOUNT" ? "" : right[1].ToLowerInvariant();
                int amountIdx = verb switch { "TAGAS" => -1, "RANK" => 2, _ => 1 };
                if (right.Length != (verb == "TAGAS" ? 2 : amountIdx + 1))
                    return null;
                double n = 1;
                if (amountIdx > 0 && (!TryAmount(right[amountIdx], out n, out bool isPct) || isPct || n < 1))
                    return null;
                return new CrossWireRule
                {
                    When = "WHILE", Conditions = conds, Verb = verb, Store = what, Amount = n, Source = source, Text = spec.Trim()
                };
            }
            if (!passive && verb is "DAMAGE" or "PAY" or "CLEANSE")
            {
                // 2026-11-29. DAMAGE n | n% [PER ...]: damage to the target (n% = of the event's amount; ignores armor, like
                // REFLECT). PAY n | n%: lose n HP (n% of max HP), never the last. CLEANSE status|all [n|all]: off yourself.
                if (verb == "CLEANSE")
                {
                    string what = right[1].ToLowerInvariant();
                    if (what != "all" && !(Stores.TryGet(what, out var cdef) && cdef.Kind == StoreKind.Status))
                        return null;
                    double cn = SpendAllAmount;
                    if (right.Length > 3 || (right.Length == 3 && !right[2].Equals("all", StringComparison.OrdinalIgnoreCase)
                        && (!TryAmount(right[2], out cn, out bool cp) || cp || cn < 1)))
                        return null;
                    return new CrossWireRule
                    {
                        When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                        Verb = verb, Store = what, Amount = cn, Source = source, Text = spec.Trim()
                    };
                }
                if (!TryAmount(right[1], out double dv, out bool dpct) || dv <= 0)
                    return null;
                RulePer? dper = null;
                int dk = 2;
                if (verb == "DAMAGE" && dk < right.Length && right[dk].Equals("PER", StringComparison.OrdinalIgnoreCase))
                {
                    dper = ParsePer(right, ref dk);
                    if (dper == null)
                        return null;
                }
                if (dk != right.Length)
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Amount = dv, Percent = dpct, Per = dper, PerTargetStatus = dper?.Kind == "target" ? dper.Arg : null,
                    Source = source, Text = spec.Trim()
                };
            }
            if (passive != PassiveStats.Contains(verb) || (!passive && !TriggeredVerbs.Contains(verb)))
                return null;

            // Right side shapes: VERB store n | HEAL n | REFLECT n% | BUFF stat n [FOR scope] | NEXT stat n [FOR k] [RAMP|DECAY]
            // [IFTAG tag] | STAT n, each optionally followed by PER <source> [n].
            string store = "";
            int amountAt = 1;
            if (verb is "SPEND" or "PURGE" or "STEAL" or "PASS")
            {
                // SPEND store n|all: no PER, no FOR. PURGE / STEAL / PASS take the same shape (2026-11-29).
                if (right.Length != 3)
                    return null;
                double n = SpendAllAmount;
                if (!right[2].Equals("all", StringComparison.OrdinalIgnoreCase)
                    && (!TryAmount(right[2], out n, out bool spendPct) || spendPct || n < 1))
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = KeyOf(right[1]), Amount = n, Source = source, Text = spec.Trim()
                };
            }
            if (verb == "PLAY")
            {
                // PLAY <card name>: swing that card after your next hit, on the strip or not (a RETRIGGER of a named card).
                string card = string.Join(" ", right.Skip(1)).Trim();
                if (card.Length == 0)
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = "RETRIGGER", Store = "retrigger_play:" + card.ToUpperInvariant(), Amount = 1, Source = source, Text = spec.Trim()
                };
            }
            if (verb is "STRIP" or "RETRIGGER")
            {
                // STRIP op[:arg] [n] / RETRIGGER next|opener|finisher|slot:n [n]; op words may drop their prefix (STRIP jump:3).
                if (right.Length is < 2 or > 3)
                    return null;
                string op = right[1];
                string prefix = verb == "STRIP" ? "strip_" : "retrigger_";
                int colon = op.IndexOf(':');
                string head = (colon > 0 ? op[..colon] : op).ToLowerInvariant();
                if (!head.StartsWith(prefix, StringComparison.Ordinal))
                    head = prefix + head;
                if (!(verb == "STRIP" ? StripOps : RetriggerOps).Contains(head))
                    return null;
                double n = 1;
                if (right.Length == 3 && (!TryAmount(right[2], out n, out bool opPct) || opPct || n < 1))
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = colon > 0 ? head + op[colon..] : head, Amount = n, Source = source, Text = spec.Trim()
                };
            }
            if (verb == "GRANT")
                return ParseGrant(left[0], every, once, chance, conds, right, source, spec);
            if (verb is "CASH" or "DETONATE" or "RELEASE")
            {
                // Card verbs (2026-11-24): on a card, its ONCONNECT line is read by VerbPresets like the verb column.
                // A rule line takes at most one store word and one number (plus INTO x): extra words such as PER were
                // read as the store before 2026-11-29.
                var tail = right.Skip(1).ToList();
                int into = tail.FindIndex(t => t.Equals("INTO", StringComparison.OrdinalIgnoreCase));
                if (into >= 0)
                    tail.RemoveRange(into, Math.Min(2, tail.Count - into));
                if (tail.Count(t => !TryAmount(t, out _, out _)) > 1 || tail.Count(t => TryAmount(t, out _, out _)) > 1)
                    return null;
                if (VerbSpec.Parse(string.Join(" ", right)) is not { } verbSpec)
                    return null;
                // The written event, gates and conditions are kept (items and skills fire these on any event; a card's verb
                // line is its bare ONCONNECT one).
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Store = verbSpec.Store, Amount = verbSpec.Rate, Into = verbSpec.Into,
                    Source = source, Text = spec.Trim()
                };
            }
            if (verb == "CRITFACE")
            {
                if (right.Length != 2 || !TryAmount(right[1], out double face, out bool facePct) || facePct || face < 2 || face > 20)
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Amount = face, Scope = "fight", Source = source, Text = spec.Trim()
                };
            }
            if (verb == "NEXTROLL")
            {
                if (right.Length != 2 || !TryAmount(right[1], out double face, out bool facePct) || facePct || face < 1 || face > 20)
                    return null;
                return new CrossWireRule
                {
                    When = left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                    Verb = verb, Amount = face, Source = source, Text = spec.Trim()
                };
            }
            if (verb is "ADD" or "APPLY" or "BUFF" or "POTENCY" or "NEXT" or "DROP" or "MINTBONUS" or "SWING")
            {
                if (right.Length < 3)
                    return null;
                store = right[1];
                amountAt = 2;
                if (verb == "BUFF" && !BuffStats.Contains(store.ToUpperInvariant()))
                    return null;
                if (verb == "SWING")
                {
                    store = store.ToUpperInvariant();
                    if (!SwingStats.Contains(store))
                        return null;
                }
                if (verb == "NEXT")
                {
                    store = store.ToUpperInvariant();
                    if (!NextStats.Contains(store))
                        return null;
                }
                if (verb == "POTENCY")
                {
                    store = store.ToLowerInvariant();
                    if (!PotencyStatuses.Contains(store))
                        return null;
                }
            }
            else if (passive)
                store = verb;
            if (!TryAmount(right[amountAt], out double amount, out bool pct))
                return null;
            if (!passive && amount <= 0)
                return null;
            string scope = "fight";
            // REFLECT n% = share of the damage taken; REFLECT n = flat damage back per trigger.
            bool flat = verb == "REFLECT" && !pct;
            RulePer? per = null;
            int turns = 1;
            string? shape = null, ifTag = null;
            int k = amountAt + 1;
            while (k < right.Length)
            {
                string word = right[k].ToUpperInvariant();
                if (word == "FOR" && k + 1 < right.Length && verb == "BUFF")
                {
                    scope = right[k + 1].ToLowerInvariant();
                    if (scope is not ("fight" or "dungeon"))
                        return null;
                    k += 2;
                }
                else if (word == "FOR" && k + 1 < right.Length && verb == "NEXT")
                {
                    if (!int.TryParse(right[k + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out turns) || turns < 1)
                        return null;
                    k += 2;
                }
                else if (word is "RAMP" or "DECAY" && verb == "NEXT")
                {
                    shape = word.ToLowerInvariant();
                    k++;
                }
                else if (word == "IFTAG" && k + 1 < right.Length && verb == "NEXT")
                {
                    ifTag = right[k + 1].ToLowerInvariant();
                    k += 2;
                }
                else if (word == "HP" && verb == "HEAL" && !pct && !flat)
                {
                    flat = true;
                    k++;
                }
                else if (word == "PER" && per == null)
                {
                    per = ParsePer(right, ref k);
                    if (per == null)
                        return null;
                }
                else
                    return null;
            }

            var firstStore = conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "self" && c.Op == ">=" && !SelfKeys.Contains(c.Key.ToUpperInvariant()));
            var firstTarget = conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "target" && !c.Key.Equals("HP", StringComparison.OrdinalIgnoreCase));
            return new CrossWireRule
            {
                When = passive ? "WHILE" : left[0], Every = every, Once = once, Chance = chance, Conditions = conds,
                IfStore = firstStore?.Key, IfAtLeast = firstStore == null ? 0 : (int)firstStore.Value,
                IfTargetStatus = firstTarget?.Key,
                Verb = verb, Store = store, Amount = amount, Percent = pct, Scope = scope,
                PerTargetStatus = per?.Kind == "target" ? per.Arg : null, Per = per,
                Turns = turns, Shape = shape, IfTag = ifTag, Flat = flat,
                Source = source, Text = spec.Trim()
            };
        }
    }
}
