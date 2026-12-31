using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>Clause parsers shared by the verbs: GRANT timing, PER, IF conditions, keys and numbers.</summary>
    public static partial class RuleParser
    {
        // ------------------------------------------------------------------ GRANT

        /// <summary>
        /// GRANT stat n[%] [FOR swing | rolls [k] | slots [k] | fight | dungeon] [timing] [PER ...] (2026-11-23, card rules
        /// plan phase 1): one verb for every timed bonus. It parses onto the existing engines, so the older spellings behave
        /// exactly as before: FOR swing = SWING (this swing, card rules), FOR rolls k = NEXT (TURN grant on your next k rolls,
        /// the default span), FOR fight / dungeon = BUFF, FOR slots k = an ACTION grant on each of the next k strip slots
        /// (the card cadence deposit). Timing words for rolls / slots: RAMP | DECAY | CHARGE, IFTAG t, PERTAG t, SLOT x,
        /// DELAY n, EVERY n, PERSLOT, SLOTIF x, UNTILMISS.
        /// </summary>
        private static CrossWireRule? ParseGrant(RuleHead h, string[] right)
        {
            if (right.Length < 3)
                return null;
            string stat = right[1].ToUpperInvariant();
            // Negative grants are allowed (a card's -20% speed, -1 HIT); zero is not.
            if (!TryAmount(right[2], out double amount, out bool pct) || amount == 0)
                return null;
            string span = "rolls";
            int count = 1;
            string? shape = null, ifTag = null, perTag = null, slot = null, slotIf = null;
            int delay = 0, everyN = 0;
            bool perSlot = false, untilMiss = false;
            RulePer? per = null;
            int k = 3;
            while (k < right.Length)
            {
                string word = right[k].ToUpperInvariant();
                string? next = k + 1 < right.Length ? right[k + 1] : null;
                bool nextIsCount = next != null && int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out _);
                switch (word)
                {
                    case "FOR" when next != null:
                        if (int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rolls))
                        {
                            span = "rolls"; count = rolls; k += 2; // FOR k = rolls k (the NEXT spelling)
                            break;
                        }
                        span = next.ToLowerInvariant();
                        if (span is not ("swing" or "rolls" or "slots" or "fight" or "dungeon" or "turns"))
                            return null;
                        k += 2;
                        if (span is "rolls" or "slots" or "turns" && k < right.Length
                            && int.TryParse(right[k], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                        {
                            count = n;
                            k++;
                        }
                        break;
                    case "RAMP" or "DECAY" or "CHARGE":
                        shape = word.ToLowerInvariant(); k++; break;
                    case "IFTAG" when next != null:
                        ifTag = next.ToLowerInvariant(); k += 2; break;
                    case "PERTAG" when next != null:
                        perTag = next.ToLowerInvariant(); k += 2; break;
                    case "SLOT" when next != null:
                        slot = next.ToLowerInvariant(); k += 2; break;
                    case "SLOTIF" when next != null:
                        slotIf = next.ToLowerInvariant(); k += 2; break;
                    case "DELAY" when nextIsCount:
                        delay = int.Parse(next!, CultureInfo.InvariantCulture); k += 2; break;
                    case "EVERY" when nextIsCount:
                        everyN = int.Parse(next!, CultureInfo.InvariantCulture); k += 2; break;
                    case "PERSLOT":
                        perSlot = true; k++; break;
                    case "UNTILMISS":
                        untilMiss = true; k++; break;
                    case "PER" when per == null:
                        per = ParsePer(right, ref k);
                        if (per == null)
                            return null;
                        break;
                    default:
                        return null;
                }
            }
            if (count < 1)
                return null;
            bool timed = span is "rolls" or "slots";
            bool anyTiming = slot != null || slotIf != null || perTag != null || delay > 0 || everyN > 0 || perSlot || untilMiss
                             || shape == "charge" || (span == "slots" && (shape != null || ifTag != null));
            if (!timed && (anyTiming || shape != null || ifTag != null))
                return null;
            // GRANT MAXHP n[%] FOR fight|dungeon (2026-11-29): more max HP for the span (you gain the HP too).
            if (stat == "MAXHP" ? span is not ("fight" or "dungeon") || amount <= 0 || per != null
                : span == "swing" ? !CrossWireRule.SwingStats.Contains(stat) : !CrossWireRule.NextStats.Contains(stat))
                return null;

            if (span == "turns" && stat == "MAXHP")
                return null;
            // FOR turns n (2026-11-29): a fight-long bonus taken back after n of the holder's turns.
            string verb = span switch { "swing" => "SWING", "fight" or "dungeon" or "turns" => "BUFF", _ => "NEXT" };
            CadenceTiming? timing = anyTiming
                ? new CadenceTiming
                {
                    Shape = shape, IfTag = ifTag, PerTag = perTag, Slot = slot, SlotIf = slotIf, Delay = delay, Every = everyN,
                    PerSlot = perSlot, UntilMiss = untilMiss
                }
                : null;
            var (firstStore, firstTarget) = LegacyConditionMirrors(h.Conds);
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                IfStore = firstStore?.Key, IfAtLeast = firstStore == null ? 0 : (int)firstStore.Value,
                IfTargetStatus = firstTarget?.Key,
                Verb = verb, Store = stat, Amount = amount, Percent = pct,
                Scope = span switch { "dungeon" => "dungeon", "slots" => "slots", "turns" => "turns", _ => "fight" },
                PerTargetStatus = per?.Kind == "target" ? per.Arg : null, Per = per,
                Turns = timed || span == "turns" ? count : 1, Shape = shape is "ramp" or "decay" ? shape : null, IfTag = ifTag, Timing = timing,
                Source = h.Source, Text = h.Text
            };
        }

        // ------------------------------------------------------------------ PER

        private static RulePer? ParsePer(string[] t, ref int k)
        {
            // PER <source> [n]
            k++;
            if (k >= t.Length)
                return null;
            string head = t[k].ToUpperInvariant();
            string kind, arg;
            if (head is "TARGET" or "SELF" or "STAT" or "WORN" or "TAGS" or "QUALITY" or "FOE")
            {
                if (k + 1 >= t.Length)
                    return null;
                kind = head.ToLowerInvariant();
                arg = t[k + 1];
                if (kind == "stat")
                {
                    // PER STAT attr (retired 2026-11-23) is the self key: PER STAT INT 5 = PER INT 5.
                    arg = arg.ToUpperInvariant() == "TECH" ? "TEC" : arg.ToUpperInvariant();
                    if (!CrossWireRule.AttributeStats.Contains(arg))
                        return null;
                    kind = "self";
                }
                else if (kind is "self" or "foe")
                    arg = KeyOf(arg);
                else if (kind != "quality")
                    arg = arg.ToLowerInvariant();
                k += 2;
            }
            else
            {
                // Bare self key or hero store: PER SLOTS, PER SPENT, PER RAGE.
                kind = "self";
                arg = KeyOf(t[k]);
                k++;
            }
            int div = 1;
            if (k < t.Length && int.TryParse(t[k], NumberStyles.Integer, CultureInfo.InvariantCulture, out int d) && d >= 1)
            {
                div = d;
                k++;
            }
            return new RulePer { Kind = kind, Arg = arg, Div = div };
        }

        // ------------------------------------------------------------------ IF conditions

        private static readonly Regex Compare = new(@"^([A-Za-z_][A-Za-z0-9_:\-]*?)(>=|<=|>|<|=)(-?[0-9]+(?:\.[0-9]+)?)$", RegexOptions.Compiled);
        private static readonly Regex RefCompare = new(@"^([A-Za-z_][A-Za-z0-9_:\-]*?)(>=|<=|>|<|=)([A-Za-z_][A-Za-z0-9_:\-]*)$", RegexOptions.Compiled);

        /// <summary>One AND clause: <c>[NOT] cond [OR [NOT] cond]...</c> (2026-11-28).</summary>
        private static RuleCondition? ParseClause(string[] t, ref int i)
        {
            var first = ParseMaybeNot(t, ref i);
            if (first == null)
                return null;
            while (i < t.Length && t[i].Equals("OR", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                var alt = ParseMaybeNot(t, ref i);
                if (alt == null)
                    return null;
                (first.Or ??= new List<RuleCondition>()).Add(alt);
            }
            return first;
        }

        private static RuleCondition? ParseMaybeNot(string[] t, ref int i)
        {
            bool not = false;
            if (i < t.Length && t[i].Equals("NOT", StringComparison.OrdinalIgnoreCase))
            {
                not = true;
                i++;
            }
            if (i >= t.Length)
                return null;
            var c = ParseCondition(t, ref i);
            if (c != null)
                c.Not = not;
            return c;
        }

        private static RuleCondition? ParseCondition(string[] t, ref int i)
        {
            string head = t[i].ToUpperInvariant();
            if (head is "ACTION" or "TAG" or "CLASS" or "WEAPON" or "PREV" or "NEXT" && i + 1 < t.Length)
            {
                string subject = head.ToLowerInvariant();
                string body = t[i + 1];
                i += 2;
                // Action names are written with underscores for spaces (one token).
                return new RuleCondition { Subject = subject, Key = subject == "action" ? body.Replace('_', ' ') : body.ToLowerInvariant() };
            }
            if (head is "ROOM" or "DUNGEON" or "REGION" && i + 1 < t.Length)
            {
                // The room / dungeon / region you are in (2026-11-29).
                string body = t[i + 1];
                i += 2;
                return new RuleCondition { Subject = head.ToLowerInvariant(), Key = body.ToLowerInvariant() };
            }
            if (head == "WORN" && i + 1 < t.Length)
            {
                // WORN tag [op n] (2026-12-30): worn pieces of a material or tag.
                string body = t[i + 1];
                i += 2;
                var wm = Compare.Match(body);
                return wm.Success
                    ? new RuleCondition { Subject = "worn", Key = wm.Groups[1].Value.ToLowerInvariant(), Op = wm.Groups[2].Value, Value = Num(wm.Groups[3].Value) }
                    : new RuleCondition { Subject = "worn", Key = body.ToLowerInvariant() };
            }
            if (head == "FOE" && i + 1 < t.Length)
                return ParseFoeCondition(t, ref i);
            if (head is "TARGET" or "PREFIX" && i + 1 < t.Length)
                return ParseTargetOrPrefixCondition(t, ref i, head.ToLowerInvariant());
            var c = Compare.Match(t[i]);
            if (!c.Success)
            {
                // Value-to-value (2026-11-29): IF STR>AGI, IF HP<TARGET HP, IF harden>TARGET bleed.
                var r = RefCompare.Match(t[i]);
                if (!r.Success)
                    return null;
                i++;
                return RefCondition(t, ref i, "self", r);
            }
            i++;
            return new RuleCondition { Subject = "self", Key = KeyOf(c.Groups[1].Value), Op = c.Groups[2].Value, Value = Num(c.Groups[3].Value) };
        }

        /// <summary>FOE key op n / FOE key op key / FOE key: the other side's own values (2026-11-29).</summary>
        private static RuleCondition? ParseFoeCondition(string[] t, ref int i)
        {
            string body = t[i + 1];
            i += 2;
            var fm = Compare.Match(body);
            if (fm.Success)
                return new RuleCondition { Subject = "foe", Key = KeyOf(fm.Groups[1].Value), Op = fm.Groups[2].Value, Value = Num(fm.Groups[3].Value) };
            var fr = RefCompare.Match(body);
            if (fr.Success)
                return RefCondition(t, ref i, "foe", fr);
            return new RuleCondition { Subject = "foe", Key = KeyOf(body) };
        }

        /// <summary>PREFIX tag / TARGET status / TARGET key op n / TARGET key op key.</summary>
        private static RuleCondition? ParseTargetOrPrefixCondition(string[] t, ref int i, string subject)
        {
            string body = t[i + 1];
            i += 2;
            if (subject == "prefix")
                return new RuleCondition { Subject = "prefix", Key = body.ToLowerInvariant() };
            var m = Compare.Match(body);
            if (m.Success)
                return new RuleCondition { Subject = "target", Key = KeyOf(m.Groups[1].Value), Op = m.Groups[2].Value, Value = Num(m.Groups[3].Value) };
            var tr = RefCompare.Match(body);
            if (tr.Success)
                return RefCondition(t, ref i, "target", tr);
            return new RuleCondition { Subject = "target", Key = body.ToLowerInvariant() };
        }

        /// <summary>The right side of a value-to-value comparison: a self key or store, or <c>TARGET x</c> (the next token).</summary>
        private static RuleCondition? RefCondition(string[] t, ref int i, string subject, Match m)
        {
            string left = m.Groups[1].Value, refWord = m.Groups[3].Value;
            string key = subject == "target" && !left.Equals("HP", StringComparison.OrdinalIgnoreCase) ? left.ToLowerInvariant() : KeyOf(left);
            if (subject == "target" && left.Equals("HP", StringComparison.OrdinalIgnoreCase))
                key = "HP";
            if (refWord.Equals("FOE", StringComparison.OrdinalIgnoreCase))
            {
                if (i >= t.Length)
                    return null;
                string fk = t[i];
                i++;
                return new RuleCondition { Subject = subject, Key = key, Op = m.Groups[2].Value, RefSubject = "foe", RefKey = KeyOf(fk) };
            }
            if (refWord.Equals("TARGET", StringComparison.OrdinalIgnoreCase))
            {
                if (i >= t.Length)
                    return null;
                string tk = t[i];
                i++;
                return new RuleCondition
                {
                    Subject = subject, Key = key, Op = m.Groups[2].Value,
                    RefSubject = "target", RefKey = tk.Equals("HP", StringComparison.OrdinalIgnoreCase) ? "HP" : tk.ToLowerInvariant()
                };
            }
            return new RuleCondition { Subject = subject, Key = key, Op = m.Groups[2].Value, RefSubject = "self", RefKey = KeyOf(refWord) };
        }

        // ------------------------------------------------------------------ words and numbers

        /// <summary>
        /// Self keys upper-case (TECH = TEC); status ids lower-case; mints keep their spelling (RAGE). A <c>COUNT:event</c> key
        /// names its event canonically; the rule lists that hold it register the event (<see cref="RuleBook.RegisterCounts"/>).
        /// </summary>
        private static string KeyOf(string raw)
        {
            string up = raw.ToUpperInvariant();
            if (up == "TECH")
                return "TEC";
            // RANK:node_id keeps the node id's spelling.
            if (up.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal) && raw.Length > CrossWireRule.RankKeyPrefix.Length)
                return CrossWireRule.RankKeyPrefix + raw[CrossWireRule.RankKeyPrefix.Length..];
            // COUNT:event names its event canonically (COUNT:ON_TAKE_HIT = COUNT:ONTAKEHIT).
            if (up.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal) && raw.Length > CrossWireRule.CountKeyPrefix.Length)
            {
                string counted = TriggerEvents.TryGet(raw[CrossWireRule.CountKeyPrefix.Length..], out var cdef) ? cdef.Token : up[CrossWireRule.CountKeyPrefix.Length..];
                return CrossWireRule.CountKeyPrefix + counted;
            }
            return CrossWireRule.SelfKeys.Contains(up) ? up : raw;
        }

        /// <summary>An owner word (MUTE / AMPLIFY / REWRITE): <c>TAG:x</c> with the tag lower-case, else upper-case.</summary>
        private static string OwnerWord(string raw) =>
            raw.StartsWith("TAG:", StringComparison.OrdinalIgnoreCase) ? "TAG:" + raw[4..].ToLowerInvariant() : raw.ToUpperInvariant();

        private static bool IsStatus(string s) => Stores.TryGet(s, out var d) && d.Kind == StoreKind.Status;

        /// <summary>A combat-pipeline event (not a hub event): what COUNTAS can link.</summary>
        private static bool IsCombatEvent(string token) => TriggerEvents.TryGet(token, out var def) && def.Emitted;

        /// <summary><c>ONBEAT</c> / <c>ONBEAT:n</c>, the retired every-n-th-turn event (n defaults to 4).</summary>
        private static bool IsLegacyBeat(string token, out int period)
        {
            period = 0;
            string t = TriggerEvents.Strip(token);
            if (t != "ONBEAT" && !t.StartsWith("ONBEAT:", StringComparison.Ordinal))
                return false;
            period = t.Length > 7 && int.TryParse(t[7..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0
                ? n
                : 4;
            return true;
        }

        /// <summary><c>n</c>, <c>+n</c> or <c>n%</c> (invariant culture).</summary>
        private static bool TryAmount(string raw, out double amount, out bool pct)
        {
            pct = raw.EndsWith('%');
            return double.TryParse(raw.TrimEnd('%').TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out amount);
        }

        private static double Num(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
