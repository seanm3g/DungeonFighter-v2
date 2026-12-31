using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Rule text: turns a parsed <see cref="CrossWireRule"/> (or a RULE / CROSSWIRE item prefix) into its card line.
    /// Reads only the rule's fields and catalogs (event labels, skill node names, material keywords, class tags);
    /// never live combat state.
    /// </summary>
    public static class RuleDescriber
    {
        /// <summary>Card text for a RULE / CROSSWIRE prefix with its rolled value: its rules, described.</summary>
        public static string? DescribeMod(Modification mod)
        {
            var rules = CrossWires.RulesOf(mod, mod.Name ?? "").ToList();
            return rules.Count == 0 ? null : string.Join("; ", rules.Select(RPGGame.UI.RuleText.Line));
        }

        /// <summary>Card line, e.g. <c>On RAGE spent: +50% of it as CRISIS</c>.</summary>
        public static string Describe(CrossWireRule rule)
        {
            string cond = rule.Conditions.Count == 0 ? "" : " " + string.Join(" and ", rule.Conditions.Select(DescribeCondition));
            string sign = rule.Amount >= 0 ? "+" : "";
            string per = rule.Per == null ? "" : " " + DescribePer(rule.Per);
            if (rule.Verb == "EXEMPT")
            {
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                return lead + (rule.Store == "STREAK" ? "misses don't reset your hit streak" : "misses don't end your combo");
            }
            if (rule.Verb == "COUNTAS")
                return $"{TriggerEvents.Label(rule.When) ?? rule.When}{cond} also counts as {(TriggerEvents.Label(rule.Store) ?? rule.Store).ToLowerInvariant()}";
            if (rule.Verb == "TAGAS")
            {
                // "Wizard actions also count as focus actions" / "CLEAVE also counts as a bludgeon action"
                var named = rule.Conditions.FirstOrDefault(c => c.Subject == "action");
                string who = named != null ? named.Key.ToUpperInvariant()
                    : rule.Conditions.Count > 0
                        ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(string.Join(" ", rule.Conditions.Select(c => c.Key))) + " actions"
                        : "Your actions";
                bool one = named != null;
                return $"{who} also count{(one ? "s" : "")} as {(one ? "a " : "")}{rule.Store} action{(one ? "" : "s")}";
            }
            if (rule.IsPassive && rule.Verb == "AMPLIFY")
            {
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                return $"{lead}{AmplifyWho(rule.Store)} {(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0.##}% stronger{per}";
            }
            if (rule.Verb == "RANK" && rule.IsPassive)
            {
                var node = SkillTreeService.Trees?.GetNode(rule.Store);
                string name = string.IsNullOrWhiteSpace(node?.Name) ? rule.Store : node!.Name;
                return $"+{rule.Amount:0} rank to {name} (once learned)";
            }
            if (rule.Verb == "SETCOUNT")
                return rule.Amount <= 1 ? "Counts twice toward its material set" : $"Counts {rule.Amount + 1:0} times toward its material set";
            if (rule.IsPassive && rule.Verb == "DROP")
            {
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                string who = ClassTags.All.Contains(rule.Store, StringComparer.OrdinalIgnoreCase)
                    ? CultureInfo.InvariantCulture.TextInfo.ToTitleCase(rule.Store) + " materials ("
                        + string.Join(" / ", ClassTags.MaterialsOf(rule.Store)) + ")"
                    : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(rule.Store);
                return $"{lead}{rule.Amount:0.##}% of armor drops are {who}{per}";
            }
            if (rule.IsPassive && rule.Verb == "MINTBONUS")
            {
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                string who = ClassTags.All.Contains(rule.Store, StringComparer.OrdinalIgnoreCase)
                    ? string.Join(" / ", ClassTags.MaterialsOf(rule.Store)
                        .Select(m => MaterialBuildsLoader.FindByMaterial(m)?.Keyword ?? m).Select(k => k.ToUpperInvariant()))
                    : rule.Store.ToUpperInvariant();
                return $"{lead}{sign}{rule.Amount:0.##} to each {who} earned{per}";
            }
            if (rule.IsPassive && rule.Verb == "POTENCY")
            {
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                return $"{lead}{sign}{rule.Amount:0.##}% {rule.Store} damage{per}";
            }
            if (rule.IsPassive)
            {
                string unit = rule.Percent ? "%" : "";
                string stat = StatName(rule.Verb);
                // Conditions about the swing itself (its action, tag, strip slot) trail: "+15% damage on strip slot 2".
                if (rule.Conditions.Count > 0 && rule.Conditions.All(c => c.ReadsAction || IsSlotCondition(c)))
                    return $"{sign}{rule.Amount:0.##}{unit} {stat}{per} {string.Join(" and ", rule.Conditions.Select(DescribeCondition))}";
                string lead = cond.Length > 0 ? $"While{cond}: " : "";
                return $"{lead}{sign}{rule.Amount:0.##}{unit} {stat}{per}";
            }
            string when = TriggerEvents.Label(rule.When) ?? rule.When;
            var gates = new List<string>();
            if (rule.Every > 1) gates.Add($"every {rule.Every}");
            if (rule.Once) gates.Add(rule.OncePer == "fight" ? "first each fight" : $"once per {rule.OncePer}");
            if (rule.Cooldown > 0) gates.Add($"then waits {rule.Cooldown} turn{(rule.Cooldown == 1 ? "" : "s")}");
            if (rule.Limit > 0) gates.Add($"{rule.Limit} times a fight");
            if (rule.After > 0) gates.Add($"lands {rule.After} turn{(rule.After == 1 ? "" : "s")} later");
            if (rule.Chance > 0 && rule.Chance < 1) gates.Add($"{rule.Chance * 100:0.#}% chance");
            string gate = gates.Count > 0 ? $" ({string.Join(", ", gates)})" : "";
            string amount = rule.Percent ? $"{rule.Amount:0.##}% of it" : $"{rule.Amount:0.##}";
            string what = rule.Verb switch
            {
                "ADD" when rule.Store.Equals(BarbarianKit.Guard, StringComparison.OrdinalIgnoreCase) => $"+{amount} armor{per} for the fight",
                "ADD" => MaterialBuildsLoader.FindByKeyword(rule.Store.ToUpperInvariant()) != null
                    ? $"+{amount} {rule.Store.ToUpperInvariant()}{per}"
                    : $"+{amount} {rule.Store}{per}",
                "HEAL" => (rule.Flat ? $"heal {rule.Amount:0.##} HP" : rule.Percent ? $"heal {rule.Amount:0.##}% of the damage" : $"heal {rule.Amount:0.##}% max HP") + per,
                "STRIP" => DescribeStrip(rule.Store, rule.Amount),
                "RETRIGGER" when rule.Store.StartsWith("retrigger_play:", StringComparison.OrdinalIgnoreCase)
                    => $"your next hit also plays {rule.Store["retrigger_play:".Length..]}",
                "RETRIGGER" when rule.Store.StartsWith("retrigger_tag:", StringComparison.OrdinalIgnoreCase)
                    => $"your next hit also plays your {rule.Store["retrigger_tag:".Length..].ToLowerInvariant()} card",
                "RETRIGGER" => rule.Store.Replace("retrigger_", "repeat your ").Replace("slot:", "slot ") + " action",
                "CRITFACE" => $"crit on natural {rule.Amount:0}+ this fight",
                "RANK" => $"+{rule.Amount:0} rank to {(SkillTreeService.Trees?.GetNode(rule.Store)?.Name is { Length: > 0 } rn ? rn : rule.Store)} {SpanText(rule.Scope)}",
                "AMPLIFY" => $"{AmplifyWho(rule.Store)} {(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0.##}% stronger {SpanText(rule.Scope)}",
                "CHARGE" => $"{(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0} charge{(Math.Abs(rule.Amount) == 1 ? "" : "s")} on this {SpanText(rule.Scope)}",
                "SWING" when rule.Store == "CARD" => $"{(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0.##}% card damage this swing{per}",
                "SWING" => $"{(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0.##}% {rule.Store.ToLowerInvariant()} this swing{per}",
                "CASH" => $"cashes {(FullestStore.IsToken(rule.Store) ? "your fullest store" : rule.Store)} at {rule.Amount:0.#}%"
                          + (rule.Into == CashPayout.Damage ? "" : $" into {rule.Into}"),
                "DETONATE" => $"detonates the target's largest status at {rule.Amount:0.#}%",
                "RELEASE" => $"every queued buff lands on this action at +{rule.Amount:0.#}%",
                "REFLECT" => (rule.Flat ? $"deal {rule.Amount:0.##} damage back" : $"deal {rule.Amount:0.##}% of it back") + per,
                "REWRITE" => DescribeRewrite(rule),
                "BLOCK" => $"roll 1d{(rule.Per == null ? $"{rule.Amount:0.##}" : rule.Per.Kind == "worn" && rule.Per.Div <= 1 ? $"({rule.Amount:0.##} x {rule.Per.Arg} pieces worn)" : $"({rule.Amount:0.##} {per.Trim()})")} and gain that much block for 1 turn (only your highest roll counts)",
                "DAMAGE" => (rule.Percent ? $"deal {rule.Amount:0.##}% of it as damage" : $"deal {rule.Amount:0.##} damage") + per
                    + (rule.TargetMode == null ? "" : $" ({rule.TargetMode})"),
                "PAY" => $"pay {rule.Amount / (rule.Scale > 0 ? rule.Scale : 1):0.##}{(rule.Percent ? "% max" : "")} HP",
                "CLEANSE" => rule.Amount >= CrossWireRule.SpendAllAmount ? $"cleanse {(rule.Store == "all" ? "every status" : rule.Store)} from yourself"
                    : $"cleanse {rule.Amount:0} {rule.Store} from yourself",
                "IMMUNE" => $"immune to {(rule.Store == "all" ? "statuses" : rule.Store)} for {rule.Turns} turn{(rule.Turns == 1 ? "" : "s")}",
                "MUTE" when rule.Scope == "turns" => $"mutes the foe's {rule.Store.ToLowerInvariant()} lines for {rule.Turns} turn{(rule.Turns == 1 ? "" : "s")}",
                "SHUFFLE" => $"shuffles the {rule.Into.ToLowerInvariant()} of {RewriteWho(rule.Store)} {SpanText(rule.Scope)}",
                "NEXTROOM" => rule.Store == "enemies" ? $"the next room has {rule.Amount:0} fewer enem{(rule.Amount == 1 ? "y" : "ies")}"
                    : $"the next room becomes {rule.Store["affix:".Length..].Replace('_', ' ')}",
                "SKIPROOM" => rule.Amount <= 1 ? "skip the next room" : $"skip the next {rule.Amount:0} rooms",
                "BUFF" when rule.Store == "MAXHP" => $"+{rule.Amount:0.##}{(rule.Percent ? "%" : "")} max HP for the {rule.Scope}",
                "BUFF" when rule.Scope == "turns" => $"+{rule.Amount:0.##} {rule.Store.ToUpperInvariant()}{per} for {rule.Turns} turn{(rule.Turns == 1 ? "" : "s")}",
                "BUFF" => $"+{rule.Amount:0.##} {rule.Store.ToUpperInvariant()}{per} for the {rule.Scope}",
                "NEXT" => DescribeNext(rule, per),
                "NEXTROLL" => $"your next roll is a {rule.Amount / (rule.Scale > 0 ? rule.Scale : 1):0}",
                "SPEND" => rule.Amount / (rule.Scale > 0 ? rule.Scale : 1) >= CrossWireRule.SpendAllAmount
                    ? $"spend all {rule.Store}"
                    : $"spend {rule.Amount / (rule.Scale > 0 ? rule.Scale : 1):0} {rule.Store}",
                "PURGE" or "STEAL" or "PASS" => (rule.Verb, rule.Amount >= CrossWireRule.SpendAllAmount ? "all" : $"{rule.Amount:0}") switch
                {
                    ("PURGE", var n) => $"remove {n} {rule.Store} from the target",
                    ("STEAL", var n) => $"take {n} {rule.Store} from the target for yourself",
                    (_, var n) => $"move {n} {rule.Store} from you onto the target"
                },
                _ => $"{amount} {rule.Store}{per} on the target"
            };
            if (rule.Bare && rule.When == "ONCONNECT")
            {
                // Card lines with no event: "+1 stagger on the target", "First each fight: your next roll is a 20".
                string head = (gate.Trim().Trim('(', ')') + cond).Trim();
                string line = head.Length == 0 ? what : $"{head}: {what}";
                return line.Length == 0 ? line : char.ToUpperInvariant(line[0]) + line[1..];
            }
            string then = rule.Then == null ? "" : ", then " + DescribeEffect(rule.Then);
            return $"{when}{gate}{cond}: {what}{then}";
        }

        /// <summary>The effect part of a rule's description (after the colon).</summary>
        private static string DescribeEffect(CrossWireRule rule)
        {
            string full = Describe(rule);
            int colon = full.IndexOf(": ", StringComparison.Ordinal);
            return colon >= 0 ? full[(colon + 2)..] : full;
        }

        private static string RewriteWho(string store)
        {
            bool foe = store.StartsWith("FOE:", StringComparison.Ordinal);
            string who = (foe ? store[4..] : store) switch
            {
                "ALL" => "lines",
                var t when t.StartsWith("TAG:", StringComparison.Ordinal) => $"{t[4..]} card lines",
                var w => w.ToLowerInvariant() + " lines"
            };
            return (foe ? "the foe's " : "your ") + who;
        }

        private static string DescribeRewrite(CrossWireRule rule)
        {
            var p = rule.Into.Split('|');
            string part = p[0].ToLowerInvariant(), from = p[1], to = p[2];
            string whoText = RewriteWho(rule.Store);
            string span = SpanText(rule.Scope);
            return p[0] switch
            {
                "IF" => $"{whoText} drop their conditions {span}",
                "GATE" => $"{whoText} drop their gates {span}",
                "AMOUNT" => $"{whoText} amounts become {to} {span}",
                _ => from == "*" ? $"{whoText} {part} becomes {to} {span}" : $"{whoText} {part} {from} becomes {to} {span}"
            };
        }

        private static bool IsSlotCondition(RuleCondition c) =>
            c.Subject is not ("target" or "prefix" or "weapon") && c.Key is "SLOT" or "SLOTSLEFT";

        private static string StatName(string verb) => verb switch
        {
            "DAMAGE" => "damage",
            "ARMOR" => "armor",
            "SPEED" => "speed",
            "HIT" => "to hit",
            "COMBO" => "to combo",
            "AMP" => "AMP",
            "MULTIHIT" => "hits",
            "STR" or "AGI" or "TEC" or "INT" => verb,
            "TAKEN" => "damage taken",
            "MAXHP" => "max HP",
            _ => "to crit"
        };

        private static string DescribeNext(CrossWireRule rule, string per)
        {
            string unit = rule.Percent ? "%" : "";
            string stat = rule.Store switch
            {
                "DAMAGE" => "damage",
                "SPEED" => "speed",
                "AMP" => "AMP",
                "MULTIHIT" => "hits",
                "HIT" => "to hit",
                "COMBO" => "to combo",
                "CRIT" => "to crit",
                "ACCURACY" => "accuracy",
                "TECH" => "TEC",
                var s => s
            };
            string target = rule.IfTag != null ? $"your next {rule.IfTag} action" : "your next action";
            if (rule.Turns > 1)
                target = rule.IfTag != null ? $"your next {rule.Turns} {rule.IfTag} actions" : $"your next {rule.Turns} actions";
            if (rule.Scope == "slots")
                target = rule.Turns > 1 ? $"each of the next {rule.Turns} strip slots" : "the next strip slot";
            string shape = rule.Shape == "ramp" ? " (ramping)" : rule.Shape == "decay" ? " (fading)" : "";
            return $"+{rule.Amount:0.##}{unit} {stat}{per} on {target}{shape}";
        }

        private static string DescribePer(RulePer p)
        {
            string step = p.Div > 1 ? $"{p.Div} " : "";
            return p.Kind switch
            {
                "target" => $"per {step}{p.Arg} on the target",
                "foe" => $"per {step}of the foe's {p.Arg}",
                "worn" => $"per {(p.Div > 1 ? step : "")}{p.Arg} piece worn",
                "tags" => $"per {(p.Div > 1 ? step : "")}{p.Arg} action in your strip",
                "quality" => $"per {p.Arg.Replace('|', '/').Replace('_', ' ')} piece worn",
                _ => p.Arg switch
                {
                    "SLOTS" => $"per {step}strip slot",
                    "EXTRASLOTS" => $"per {step}strip slot beyond the first",
                    "SLOT" => "x strip slot",
                    "SPENT" => $"per {step}spent",
                    "ROLL" => "x the roll",
                    "LASTROLL" => "x your last natural roll",
                    "EXTRAHITS" => $"per {step}extra hit",
                    "HITSTREAK" => $"per {step}hit in your streak",
                    "DISTINCT" => $"per {step}distinct material",
                    "FULLEST" => $"per {step}unit in your fullest store",
                    "PRIMARY" => $"per {step}point of your highest attribute",
                    "BARBARIAN" or "WARRIOR" or "ROGUE" or "WIZARD" => $"per {step}{ClassName(p.Arg)} point",
                    "MARGIN" => $"per {step}point your roll clears the combo roll by",
                    "HITAT" or "COMBOAT" or "CRITAT" => $"per {step}point of the roll you need to {ThresholdVerb(p.Arg)}",
                    "TURN" => $"per {step}turn this fight",
                    "CHARGES" => $"per {step}charge on this",
                    "MISSINGHP" => $"per {step}% HP missing",
                    "STR" or "AGI" or "TEC" or "INT" => $"per {step}{p.Arg}",
                    var a when a.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal) => $"per {step}rank in {NodeName(a)}",
                    _ => $"per {step}{p.Arg}"
                }
            };
        }

        private static string SpanText(string? scope) => scope == "dungeon" ? "this dungeon" : "this fight";

        private static string AmplifyWho(string who) => who switch
        {
            "ITEMS" => "your item lines are",
            "SKILLS" => "your skill lines are",
            "SETS" => "your material sets earn",
            "CARDS" => "your card lines are",
            "WEAPON" or "HEAD" or "BODY" or "LEGS" or "FEET" => $"your {who.ToLowerInvariant()} piece's lines are",
            "SELF" => "this one's lines are",
            var t when t.StartsWith("TAG:", StringComparison.Ordinal) => $"your {t[4..]} cards' lines are",
            _ => $"{who} is"
        };

        private static string ClassName(string key) => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(key.ToLowerInvariant());

        private static string ThresholdVerb(string key) => key switch { "HITAT" => "hit", "COMBOAT" => "combo", _ => "crit" };

        private static string NodeName(string rankKey)
        {
            string id = rankKey[CrossWireRule.RankKeyPrefix.Length..];
            var node = SkillTreeService.Trees?.GetNode(id);
            return string.IsNullOrWhiteSpace(node?.Name) ? id : node!.Name;
        }

        private static string DescribeCondition(RuleCondition c)
        {
            string one = (c.Not ? "not " : "") + DescribeOne(c);
            return c.Or == null ? one : one + " or " + string.Join(" or ", c.Or.Select(a => (a.Not ? "not " : "") + DescribeOne(a)));
        }

        private static string DescribeOne(RuleCondition c)
        {
            string cmp = c.Op.Length == 0 ? "" : $" {c.Op.Replace(">=", "≥").Replace("<=", "≤")} {c.Value:0.##}";
            if (c.RefKey != null && c.Op.Length > 0)
            {
                // Value-to-value (2026-11-29): "your HP < the target's HP", "harden > the target's bleed".
                string side(string subject, string key) => subject == "foe" ? $"the foe's {key}" : subject == "target"
                    ? key == "HP" ? "the target's HP %" : $"the target's {key}"
                    : key == "HP" ? "your HP %" : $"your {key}";
                return $"{side(c.Subject, c.Key)} {c.Op.Replace(">=", "≥").Replace("<=", "≤")} {side(c.RefSubject ?? "self", c.RefKey)}";
            }
            return c.Subject switch
            {
                "prefix" => $"vs {c.Key}",
                "worn" => c.Op == ">=" ? $"with {c.Value:0}+ {c.Key} pieces worn" : $"{c.Key} pieces worn{cmp}",
                "room" => $"in a {c.Key} room",
                "dungeon" => $"in {c.Key}",
                "region" => $"in the {c.Key} region",
                "foe" => c.Op.Length == 0 ? $"the foe has {c.Key}" : $"the foe's {c.Key}{cmp}",
                "action" => $"with {c.Key}",
                "tag" => $"with {c.Key} actions",
                "class" => $"with {CultureInfo.InvariantCulture.TextInfo.ToTitleCase(c.Key)} actions",
                "weapon" => $"with a {c.Key}",
                "prev" => $"right after a {c.Key} action",
                "next" => $"with a {c.Key} action next on your strip",
                "target" => c.Key == "HP" ? $"target HP{cmp}%" : c.Op.Length == 0 ? $"vs a target with {c.Key}" : $"target {c.Key}{cmp}",
                _ => c.Key switch
                {
                    "HP" => $"your HP{cmp}%",
                    "STEP" => $"combo step{cmp}",
                    "SLOT" => c.Op switch
                    {
                        "=" => $"on strip slot {c.Value:0}",
                        ">=" => $"on strip slot {c.Value:0} and later",
                        "<=" => $"on strip slot {c.Value:0} and earlier",
                        _ => $"in strip slot{cmp}"
                    },
                    "SLOTS" => $"strip length{cmp}",
                    "SLOTSLEFT" => c.Op == "=" && Math.Abs(c.Value) < 1e-9 ? "on your strip's finisher" : $"strip slots after this{cmp}",
                    "EXTRASLOTS" => $"extra strip slots{cmp}",
                    "SPENT" => $"spending{cmp}",
                    "LENGTH" => $"action length{cmp}",
                    "ROLL" => c.Op == "=" ? $"on a natural {c.Value:0}" : $"roll{cmp}",
                    "LASTROLL" => $"last roll{cmp}",
                    "EXTRAHITS" => $"extra hits{cmp}",
                    "DISTINCT" => $"materials worn{cmp}",
                    "TURN" => $"turn{cmp}",
                    "HITSTREAK" => $"hit streak{cmp}",
                    "TOTAL" => $"roll total{cmp}",
                    "STR" or "AGI" or "TEC" or "INT" => $"{c.Key}{cmp}",
                    "PRIMARY" => $"highest attribute{cmp}",
                    "BARBARIAN" or "WARRIOR" or "ROGUE" or "WIZARD" => $"{ClassName(c.Key)} points{cmp}",
                    "HITAT" or "COMBOAT" or "CRITAT" => $"roll needed to {ThresholdVerb(c.Key)}{cmp}",
                    "CHARGES" => $"charges on this{cmp}",
                    "AMOUNT" => $"amount{cmp}",
                    "DEALT" => $"damage dealt{cmp}",
                    "TAKEN" => $"damage taken{cmp}",
                    "AMOUNTPCT" => $"amount{cmp}% of max HP",
                    "HIT" => c.Op == "=" ? $"on hit {c.Value:0}" : $"hit number{cmp}",
                    "MARGIN" => c.Op switch
                    {
                        ">=" when Math.Abs(c.Value) < 1e-9 => "when the roll makes the combo",
                        "<" when Math.Abs(c.Value) < 1e-9 => "when the roll falls short of the combo",
                        _ => $"combo margin{cmp}"
                    },
                    var k when k.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal) => $"{NodeName(k)} rank{cmp}",
                    _ => c.Op.Length == 0 ? $"with {c.Key} up" : c.Op == ">=" ? $"with {c.Key} {c.Value:0.##}+" : $"{c.Key}{cmp}"
                }
            };
        }

        private static string DescribeStrip(string op, double n)
        {
            int colon = op.IndexOf(':');
            string head = colon > 0 ? op[..colon] : op;
            string arg = colon > 0 ? op[(colon + 1)..] : "";
            return head switch
            {
                "strip_jump" => $"jump to strip slot {(arg.Length > 0 ? arg : n.ToString("0", CultureInfo.InvariantCulture))}",
                "strip_skip" => "skip the next strip slot",
                "strip_repeat" => "repeat this strip slot",
                "strip_loop" => "loop the strip",
                "strip_stop" => "end the strip",
                "strip_random" => "jump to a random strip slot",
                "strip_shuffle" => "shuffle the strip",
                "strip_replace_next" => $"the next strip action becomes {arg}",
                "strip_disable" => "disable the next strip slot",
                "strip_anchor" => arg.Length > 0
                    ? $"anchor to strip slot {arg} (your next turn starts there)"
                    : "anchor to this card's slot (your next turn starts there)",
                _ => op
            };
        }
    }
}
