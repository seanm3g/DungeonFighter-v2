using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>Right side of a rule line: one parser per verb family (see <see cref="RuleParser.ParseCore"/>).</summary>
    public static partial class RuleParser
    {
        /// <summary>
        /// AMPLIFY who n% [FOR fight|dungeon]: rules of that owner are n% stronger (passive, or from an event for the
        /// fight / dungeon). CHARGE n [FOR ...]: +n charges on the rule's own owner (read as CHARGES). 2026-11-28.
        /// </summary>
        private static CrossWireRule? ParseAmplifyOrCharge(RuleHead h, string verb, string[] right)
        {
            int ai = verb == "AMPLIFY" ? 2 : 1;
            if (right.Length != ai + 1 && right.Length != ai + 3)
                return null;
            if (!TryAmount(right[ai], out double av, out _) || av == 0)
                return null;
            string aspan = "fight";
            if (right.Length == ai + 3)
            {
                if (h.Passive || !right[ai + 1].Equals("FOR", StringComparison.OrdinalIgnoreCase))
                    return null;
                aspan = right[ai + 2].ToLowerInvariant();
            }
            if (aspan is not ("fight" or "dungeon") || (verb == "CHARGE" && h.Passive))
                return null;
            string who = "";
            if (verb == "AMPLIFY")
            {
                who = OwnerWord(right[1]);
                if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !CrossWireRule.AmplifyTargets.Contains(who))
                    return null;
                if (who == "SELF" && h.Passive)
                    return null;
            }
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = who, Amount = av, Percent = verb == "AMPLIFY", Scope = h.Passive ? "" : aspan,
                Source = h.Source, Text = h.Text
            };
        }

        /// <summary>COUNTAS &lt;event&gt; (triggered) / EXEMPT &lt;rule&gt; (passive): no amount.</summary>
        private static CrossWireRule? ParseAliasOrExemption(RuleHead h, string verb, string[] right)
        {
            if (right.Length != 2 || (verb == "COUNTAS") == h.Passive)
                return null;
            string what = right[1].ToUpperInvariant();
            if (verb == "COUNTAS" ? !TriggerEvents.IsEvent(what) : !CrossWireRule.Exemptions.Contains(what))
                return null;
            // COUNTAS folds one combat event into another; hub events (ONCASH, ONSTATUSAPPLY, ...) have no combat event
            // to re-read, so the alias would never fire. Say so instead of loading a dead rule.
            if (verb == "COUNTAS" && (!IsCombatEvent(h.When) || !IsCombatEvent(what)))
            {
                RPGGame.DebugLogger.WriteCombatDebug("CrossWires",
                    $"{h.Source}: '{h.Text}' ignored: COUNTAS only links combat events, not hub events");
                return null;
            }
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = what, Amount = 1, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// MUTE who [FOR fight|dungeon | FOR turns n] (passive, or from an event for the fight / dungeon / n of the holder's
        /// turns): the other side's rules of that owner do nothing (2026-11-28).
        /// </summary>
        private static CrossWireRule? ParseMute(RuleHead h, string[] right)
        {
            if (right.Length is not (2 or 4 or 5))
                return null;
            string who = OwnerWord(right[1]);
            if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !CrossWireRule.MuteTargets.Contains(who))
                return null;
            string mspan = "fight";
            int mturns = 1;
            if (right.Length >= 4)
            {
                if (h.Passive || !right[2].Equals("FOR", StringComparison.OrdinalIgnoreCase))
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
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = "MUTE", Store = who, Amount = 1, Scope = h.Passive ? "" : mspan, Turns = mturns, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>IMMUNE status|all (passive): that status cannot land on you; from an event: <c>FOR turns n</c> (2026-11-29).</summary>
        private static CrossWireRule? ParseImmune(RuleHead h, string[] right)
        {
            string s = right.Length >= 2 ? right[1].ToLowerInvariant() : "";
            if (s != "all" && !IsStatus(s))
                return null;
            if (h.Passive)
                return right.Length != 2 ? null
                    : new CrossWireRule { When = "WHILE", Conditions = h.Conds, Verb = "IMMUNE", Store = s, Amount = 1, Source = h.Source, Text = h.Text };
            // IMMUNE status FOR turns n (2026-11-29): from an event, for n of your turns.
            if (right.Length != 5 || !right[2].Equals("FOR", StringComparison.OrdinalIgnoreCase) || !right[3].Equals("turns", StringComparison.OrdinalIgnoreCase)
                || !int.TryParse(right[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int iturns) || iturns < 1)
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = "IMMUNE", Store = s, Amount = 1, Scope = "turns", Turns = iturns, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>CONVERT from [INTO] to (passive): statuses of that kind you put on someone land as the other.</summary>
        private static CrossWireRule? ParseConvert(RuleHead h, string[] right)
        {
            if (!h.Passive)
                return null;
            if (right.Length is not (3 or 4) || (right.Length == 4 && !right[2].Equals("INTO", StringComparison.OrdinalIgnoreCase)))
                return null;
            string from = right[1].ToLowerInvariant(), to = right[^1].ToLowerInvariant();
            if (from == to || !IsStatus(from) || !IsStatus(to))
                return null;
            return new CrossWireRule { When = "WHILE", Conditions = h.Conds, Verb = "CONVERT", Store = from, Into = to, Amount = 1, Source = h.Source, Text = h.Text };
        }

        /// <summary>REWRITE [FOE] who PART [FROM x] INTO y [FOR fight|dungeon] / SHUFFLE [FOE] who PART [FOR ...] (2026-11-29).</summary>
        private static CrossWireRule? ParseRewrite(RuleHead h, string verb, string[] right)
        {
            if (h.Passive)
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
            string who = OwnerWord(w[0]);
            if (!who.StartsWith("TAG:", StringComparison.Ordinal) && !CrossWireRule.MuteTargets.Contains(who))
                return null;
            string part = w[1].ToUpperInvariant();
            string? spec2 = verb == "SHUFFLE" ? ShuffleSpec(w, part) : RewriteSpec(w, part);
            if (spec2 == null)
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = (foe ? "FOE:" : "") + who, Into = spec2, Amount = 1, Scope = rspan, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>SHUFFLE's part (no FROM / INTO).</summary>
        private static string? ShuffleSpec(List<string> w, string part) =>
            w.Count != 2 || !Rewrites.ShuffleParts.Contains(part) ? null : part;

        /// <summary>REWRITE's <c>PART|from|to</c> (from = <c>*</c> when not written), each side normalized for its part.</summary>
        private static string? RewriteSpec(List<string> w, string part)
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
                "TARGET" => CrossWireRule.TargetModes.Contains(to.ToUpperInvariant()) || to.Equals("NONE", StringComparison.OrdinalIgnoreCase),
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
            return part + "|" + (fromWord == null ? "*" : norm(fromWord)) + "|" + norm(to);
        }

        /// <summary>NEXTROOM AFFIX name | NEXTROOM ENEMIES -n | SKIPROOM [n] (2026-11-29).</summary>
        private static CrossWireRule? ParseRoomVerb(RuleHead h, string verb, string[] right)
        {
            if (h.Passive)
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
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = store2, Amount = n2, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// Modifier verbs (2026-11-17), passive: TAGAS tag (the swing's action also counts as that tag), RANK node_id n
        /// (+n effective rank on a learned skill node), SETCOUNT n (this piece counts n more toward its material set; item
        /// modifiers only). From an event only RANK node n [FOR fight|dungeon] (2026-11-28): a temporary rank.
        /// </summary>
        private static CrossWireRule? ParseModifierVerb(RuleHead h, string verb, string[] right)
        {
            if (!h.Passive)
            {
                if (verb != "RANK" || right.Length is not (3 or 5)
                    || !TryAmount(right[2], out double rn, out bool rpct) || rpct || rn < 1)
                    return null;
                string rspan = right.Length == 5 && right[3].Equals("FOR", StringComparison.OrdinalIgnoreCase)
                    ? right[4].ToLowerInvariant() : right.Length == 3 ? "fight" : "";
                if (rspan is not ("fight" or "dungeon"))
                    return null;
                return new CrossWireRule
                {
                    When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                    Verb = "RANK", Store = right[1].ToLowerInvariant(), Amount = rn, Scope = rspan, Source = h.Source, Text = h.Text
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
                When = "WHILE", Conditions = h.Conds, Verb = verb, Store = what, Amount = n, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// Triggered DAMAGE / PAY / CLEANSE (2026-11-29). DAMAGE n | n% [PER ...]: damage to the target (n% = of the event's
        /// amount; ignores armor, like REFLECT). PAY n | n%: lose n HP (n% of max HP), never the last. CLEANSE status|all
        /// [n|all]: off yourself.
        /// </summary>
        private static CrossWireRule? ParseTriggeredDamage(RuleHead h, string verb, string[] right)
        {
            if (verb == "CLEANSE")
            {
                string what = right[1].ToLowerInvariant();
                if (what != "all" && !IsStatus(what))
                    return null;
                double cn = CrossWireRule.SpendAllAmount;
                if (right.Length > 3 || (right.Length == 3 && !right[2].Equals("all", StringComparison.OrdinalIgnoreCase)
                    && (!TryAmount(right[2], out cn, out bool cp) || cp || cn < 1)))
                    return null;
                return new CrossWireRule
                {
                    When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                    Verb = verb, Store = what, Amount = cn, Source = h.Source, Text = h.Text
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
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Amount = dv, Percent = dpct, Per = dper, PerTargetStatus = dper?.Kind == "target" ? dper.Arg : null,
                Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// Every other verb: the triggered verb list (SPEND / PURGE / STEAL / PASS, PLAY, STRIP / RETRIGGER, GRANT, CASH /
        /// DETONATE / RELEASE, CRITFACE, NEXTROLL, and the store-and-amount verbs) or a passive stat.
        /// </summary>
        private static CrossWireRule? ParseStandardVerb(RuleHead h, string verb, string[] right)
        {
            if (h.Passive != CrossWireRule.PassiveStats.Contains(verb) || (!h.Passive && !CrossWireRule.TriggeredVerbs.Contains(verb)))
                return null;
            return verb switch
            {
                "SPEND" or "PURGE" or "STEAL" or "PASS" => ParseStoreMove(h, verb, right),
                "PLAY" => ParsePlay(h, right),
                "STRIP" or "RETRIGGER" => ParseStripOp(h, verb, right),
                "GRANT" => ParseGrant(h, right),
                "CASH" or "DETONATE" or "RELEASE" => ParseCardVerb(h, verb, right),
                "CRITFACE" => ParseFace(h, verb, right, min: 2),
                "NEXTROLL" => ParseFace(h, verb, right, min: 1),
                _ => ParseAmountVerb(h, verb, right)
            };
        }

        /// <summary>SPEND store n|all: no PER, no FOR. PURGE / STEAL / PASS take the same shape (2026-11-29).</summary>
        private static CrossWireRule? ParseStoreMove(RuleHead h, string verb, string[] right)
        {
            if (right.Length != 3)
                return null;
            double n = CrossWireRule.SpendAllAmount;
            if (!right[2].Equals("all", StringComparison.OrdinalIgnoreCase)
                && (!TryAmount(right[2], out n, out bool spendPct) || spendPct || n < 1))
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = KeyOf(right[1]), Amount = n, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>PLAY &lt;card name&gt;: swing that card after your next hit, on the strip or not (a RETRIGGER of a named card).</summary>
        private static CrossWireRule? ParsePlay(RuleHead h, string[] right)
        {
            string card = string.Join(" ", right.Skip(1)).Trim();
            if (card.Length == 0)
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = "RETRIGGER", Store = "retrigger_play:" + card.ToUpperInvariant(), Amount = 1, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>STRIP op[:arg] [n] / RETRIGGER next|opener|finisher|slot:n [n]; op words may drop their prefix (STRIP jump:3).</summary>
        private static CrossWireRule? ParseStripOp(RuleHead h, string verb, string[] right)
        {
            if (right.Length is < 2 or > 3)
                return null;
            string op = right[1];
            string prefix = verb == "STRIP" ? "strip_" : "retrigger_";
            int colon = op.IndexOf(':');
            string head = (colon > 0 ? op[..colon] : op).ToLowerInvariant();
            if (!head.StartsWith(prefix, StringComparison.Ordinal))
                head = prefix + head;
            if (!(verb == "STRIP" ? CrossWireRule.StripOps : CrossWireRule.RetriggerOps).Contains(head))
                return null;
            double n = 1;
            if (right.Length == 3 && (!TryAmount(right[2], out n, out bool opPct) || opPct || n < 1))
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = colon > 0 ? head + op[colon..] : head, Amount = n, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// Card verbs CASH / DETONATE / RELEASE (2026-11-24): on a card, its ONCONNECT line is read by VerbPresets like the
        /// verb column. A rule line takes at most one store word and one number (plus INTO x): extra words such as PER were
        /// read as the store before 2026-11-29. The written event, gates and conditions are kept (items and skills fire these
        /// on any event; a card's verb line is its bare ONCONNECT one).
        /// </summary>
        private static CrossWireRule? ParseCardVerb(RuleHead h, string verb, string[] right)
        {
            var tail = right.Skip(1).ToList();
            int into = tail.FindIndex(t => t.Equals("INTO", StringComparison.OrdinalIgnoreCase));
            if (into >= 0)
                tail.RemoveRange(into, Math.Min(2, tail.Count - into));
            if (tail.Count(t => !TryAmount(t, out _, out _)) > 1 || tail.Count(t => TryAmount(t, out _, out _)) > 1)
                return null;
            if (VerbSpec.Parse(string.Join(" ", right)) is not { } verbSpec)
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Store = verbSpec.Store, Amount = verbSpec.Rate, Into = verbSpec.Into,
                Source = h.Source, Text = h.Text
            };
        }

        /// <summary>CRITFACE n (2..20, for the fight) / NEXTROLL n (1..20): a die face.</summary>
        private static CrossWireRule? ParseFace(RuleHead h, string verb, string[] right, int min)
        {
            if (right.Length != 2 || !TryAmount(right[1], out double face, out bool facePct) || facePct || face < min || face > 20)
                return null;
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                Verb = verb, Amount = face, Source = h.Source, Text = h.Text
            };
        }

        /// <summary>
        /// Store-and-amount verbs and passive stats: <c>VERB store n</c> (ADD, APPLY, BUFF, POTENCY, NEXT, DROP, MINTBONUS,
        /// SWING) | <c>HEAL n [HP]</c> | <c>REFLECT n% | n</c> | <c>BUFF stat n [FOR scope]</c> |
        /// <c>NEXT stat n [FOR k] [RAMP|DECAY] [IFTAG tag]</c> | <c>STAT n</c>, each optionally followed by PER &lt;source&gt; [n].
        /// </summary>
        private static CrossWireRule? ParseAmountVerb(RuleHead h, string verb, string[] right)
        {
            string store = "";
            int amountAt = 1;
            if (verb is "ADD" or "APPLY" or "BUFF" or "POTENCY" or "NEXT" or "DROP" or "MINTBONUS" or "SWING")
            {
                if (right.Length < 3)
                    return null;
                if (NormalizeVerbStore(verb, right[1]) is not { } named)
                    return null;
                store = named;
                amountAt = 2;
            }
            else if (h.Passive)
                store = verb;
            if (!TryAmount(right[amountAt], out double amount, out bool pct))
                return null;
            if (!h.Passive && (amount <= 0 || (verb == "BLOCK" && pct)))
                return null;
            var tail = ParseAmountTail(verb, right, amountAt + 1, pct);
            if (tail == null)
                return null;
            var (scope, flat, per, turns, shape, ifTag) = tail.Value;

            var (firstStore, firstTarget) = LegacyConditionMirrors(h.Conds);
            return new CrossWireRule
            {
                When = h.When, Every = h.Every, Once = h.Once, Chance = h.Chance, Conditions = h.Conds,
                IfStore = firstStore?.Key, IfAtLeast = firstStore == null ? 0 : (int)firstStore.Value,
                IfTargetStatus = firstTarget?.Key,
                Verb = verb, Store = store, Amount = amount, Percent = pct, Scope = scope,
                PerTargetStatus = per?.Kind == "target" ? per.Arg : null, Per = per,
                Turns = turns, Shape = shape, IfTag = ifTag, Flat = flat,
                Source = h.Source, Text = h.Text
            };
        }

        /// <summary>The store word of a store-and-amount verb, case-normalized for its verb; null when the verb does not allow it.</summary>
        private static string? NormalizeVerbStore(string verb, string store)
        {
            if (verb == "BUFF" && !CrossWireRule.BuffStats.Contains(store.ToUpperInvariant()))
                return null;
            if (verb == "SWING")
            {
                store = store.ToUpperInvariant();
                if (!CrossWireRule.SwingStats.Contains(store))
                    return null;
            }
            if (verb == "NEXT")
            {
                store = store.ToUpperInvariant();
                if (!CrossWireRule.NextStats.Contains(store))
                    return null;
            }
            if (verb == "POTENCY")
            {
                store = store.ToLowerInvariant();
                if (!CrossWireRule.PotencyStatuses.Contains(store))
                    return null;
            }
            return store;
        }

        /// <summary>Words after the amount: FOR (BUFF scope / NEXT count), RAMP | DECAY and IFTAG (NEXT), HP (flat HEAL), one
        /// PER clause. Null = an unknown or misplaced word.</summary>
        private static (string Scope, bool Flat, RulePer? Per, int Turns, string? Shape, string? IfTag)? ParseAmountTail(
            string verb, string[] right, int k, bool pct)
        {
            string scope = "fight";
            // REFLECT n% = share of the damage taken; REFLECT n = flat damage back per trigger.
            bool flat = verb == "REFLECT" && !pct;
            RulePer? per = null;
            int turns = 1;
            string? shape = null, ifTag = null;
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
            return (scope, flat, per, turns, shape, ifTag);
        }
    }
}
