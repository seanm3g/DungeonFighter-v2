using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RPGGame.Combat.Rules;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// <see cref="RuleParser"/> on its own: representative lines to their fields (left gates, outer gates, THEN, target
    /// words, conditions, PER, the retired spellings), rejects, the memo cache, and purity (the same text parses to equal
    /// rules every time, and the <see cref="CrossWireRule.Parse"/> forwarder agrees).
    /// </summary>
    public static class RuleParserTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== Rule Parser Tests ===\n");
            _run = _passed = _failed = 0;

            TestTriggeredLine();
            TestPassiveLine();
            TestOuterGatesAndTargetWord();
            TestThen();
            TestRetiredSpellings();
            TestConditions();
            TestRewriteAndRoomVerbs();
            TestRejects();
            TestCache();
            TestPure();

            TestBase.PrintSummary("Rule Parser Tests", _run, _passed, _failed);
        }

        private static void Check(bool ok, string label) => TestBase.AssertTrue(ok, label, ref _run, ref _passed, ref _failed);

        private static CrossWireRule? P(string text) => RuleParser.Parse(text, "test");

        private static void TestTriggeredLine()
        {
            var r = P("ONKILL EVERY 2 CHANCE 50% IF focus>=3 AND TARGET bleed -> APPLY bleed 2");
            Check(r is { When: "ONKILL", Every: 2, Chance: 0.5, Verb: "APPLY", Store: "bleed", Amount: 2, Percent: false, Scope: "fight" },
                "triggered line: event, EVERY, CHANCE, verb, store, amount");
            Check(r != null && r.Conditions.Count == 2 && r.IfStore == "focus" && r.IfAtLeast == 3 && r.IfTargetStatus == "bleed",
                "triggered line: conditions and their legacy mirrors");
            Check(r is { Source: "test", Text: "ONKILL EVERY 2 CHANCE 50% IF focus>=3 AND TARGET bleed -> APPLY bleed 2" },
                "triggered line: source and text");
            Check(P("ONKILL ONCE -> HEAL 10 HP") is { Once: true, Verb: "HEAL", Amount: 10, Flat: true }, "HEAL n HP is flat");
            Check(P("ONCONNECT -> NEXT DAMAGE 20% FOR 3 DECAY IFTAG blade") is { Verb: "NEXT", Store: "DAMAGE", Turns: 3, Shape: "decay", IfTag: "blade" },
                "NEXT with FOR / shape / IFTAG");
            Check(P("ONKILL -> SPEND focus all") is { Verb: "SPEND", Store: "focus", Amount: CrossWireRule.SpendAllAmount }, "SPEND store all");
            Check(P("ONKILL -> STRIP jump:3") is { Verb: "STRIP", Store: "strip_jump:3", Amount: 1 }, "STRIP op keeps its arg, gains its prefix");
        }

        private static void TestPassiveLine()
        {
            var r = P("WHILE IF HP<50 -> DAMAGE 20% PER TARGET bleed 2");
            Check(r is { IsPassive: true, When: "WHILE", Verb: "DAMAGE", Store: "DAMAGE", Amount: 20, Percent: true, PerTargetStatus: "bleed" }
                  && r.Per is { Kind: "target", Arg: "bleed", Div: 2 },
                "passive stat with PER TARGET status n");
            Check(P("WHILEEQUIPPED -> ARMOR 5") is { IsPassive: true, Verb: "ARMOR", Amount: 5, Percent: false }, "WHILEEQUIPPED reads as WHILE");
            Check(P("WHILE -> TAGAS blade") is { Verb: "TAGAS", Store: "blade", Amount: 1 }, "TAGAS modifier");
            Check(P("WHILE -> AMPLIFY TAG:Fire 20%") is { Verb: "AMPLIFY", Store: "TAG:fire", Percent: true, Scope: "" }, "passive AMPLIFY TAG:x");
        }

        private static void TestOuterGatesAndTargetWord()
        {
            var r = P("ONCONNECT ONCE PER turn COOLDOWN 2 LIMIT 3 AFTER 1 -> APPLY bleed 1 ALL");
            Check(r is { Once: true, OncePer: "turn", Cooldown: 2, Limit: 3, After: 1, TargetMode: "all", Verb: "APPLY", Store: "bleed" },
                "ONCE PER / COOLDOWN / LIMIT / AFTER and a target word");
            Check(r?.Text == "ONCONNECT ONCE PER turn COOLDOWN 2 LIMIT 3 AFTER 1 -> APPLY bleed 1 ALL", "gated rule keeps the written text");
            Check(P("ONKILL -> PURGE harden all") is { Verb: "PURGE", Amount: CrossWireRule.SpendAllAmount, TargetMode: null },
                "PURGE store all keeps all as its amount");
            Check(P("WHILE COOLDOWN 2 -> DAMAGE 5%") == null, "gates on a passive line do not parse");
        }

        private static void TestThen()
        {
            var r = P("ONKILL -> PAY 5 THEN APPLY bleed 2");
            Check(r is { Verb: "PAY", Amount: 5 } && r.Then is { When: "ONKILL", Verb: "APPLY", Store: "bleed", Amount: 2 },
                "A THEN B chains the second effect");
            Check(r?.Text == "ONKILL -> PAY 5 THEN APPLY bleed 2" && r.Then?.Text == "ONKILL -> PAY 5 THEN APPLY bleed 2 #then",
                "THEN texts");
            Check(P("ONKILL -> THEN APPLY bleed 2") == null && P("ONKILL -> PAY 5 THEN") == null, "THEN needs both halves");
        }

        private static void TestRetiredSpellings()
        {
            Check(P("ONBEAT:3 -> ADD harden 1") is { When: "ONTURN", Every: 3 }, "ONBEAT:n = ONTURN EVERY n");
            Check(P("ONBEAT -> ADD harden 1") is { When: "ONTURN", Every: 4 }, "ONBEAT = ONTURN EVERY 4");
            Check(P("ONKILL -> MINT harden 1") is { Verb: "ADD", Store: "harden" }, "MINT reads as ADD");
            Check(P("WHILE -> DAMAGE 5% PER STAT TECH 4") is { Per: { Kind: "self", Arg: "TEC", Div: 4 } }, "PER STAT TECH = PER TEC");
        }

        private static void TestConditions()
        {
            var r = P("WHILE IF NOT STR>AGI OR TARGET HP<30 AND ACTION Quick_Jab -> CRIT 1");
            Check(r != null && r.Conditions.Count == 2, "OR binds tighter than AND");
            var c = r?.Conditions[0];
            Check(c is { Not: true, Subject: "self", Key: "STR", Op: ">", RefSubject: "self", RefKey: "AGI" }, "NOT value-to-value");
            Check(c?.Or is { Count: 1 } && c.Or[0] is { Subject: "target", Key: "HP", Op: "<", Value: 30 }, "OR alternative");
            Check(r?.Conditions[1] is { Subject: "action", Key: "Quick Jab" }, "ACTION name with underscores");
            Check(P("ONKILL IF HP<TARGET HP -> ADD harden 1")?.Conditions[0] is { Key: "HP", RefSubject: "target", RefKey: "HP" },
                "HP<TARGET HP");
            Check(P("ONKILL IF FOE HP<50 -> ADD harden 1")?.Conditions[0] is { Subject: "foe", Key: "HP", Op: "<", Value: 50 }, "FOE condition");
        }

        private static void TestRewriteAndRoomVerbs()
        {
            Check(P("ONKILL -> REWRITE FOE ITEMS SPAN INTO dungeon FOR dungeon") is { Verb: "REWRITE", Store: "FOE:ITEMS", Into: "SPAN|*|dungeon", Scope: "dungeon" },
                "REWRITE FOE who PART INTO x FOR span");
            Check(P("ONKILL -> SHUFFLE SKILLS AMOUNT") is { Verb: "SHUFFLE", Store: "SKILLS", Into: "AMOUNT" }, "SHUFFLE");
            Check(P("ONKILL -> SKIPROOM") is { Verb: "SKIPROOM", Amount: 1 }, "SKIPROOM stands alone");
            Check(P("ONKILL -> NEXTROOM ENEMIES -2") is { Verb: "NEXTROOM", Store: "enemies", Amount: 2 }, "NEXTROOM ENEMIES -n");
            Check(P("ONKILL -> RANK some_node 2 FOR dungeon") is { Verb: "RANK", Store: "some_node", Amount: 2, Scope: "dungeon" }, "RANK from an event");
        }

        private static void TestRejects()
        {
            Check(P("") == null && P("ONKILL APPLY bleed 2") == null, "blank / no arrow");
            Check(P("ONNOTANEVENT -> APPLY bleed 2") == null, "unknown event");
            Check(P("ONKILL -> FROB bleed 2") == null, "unknown verb");
            Check(P("WHILE EVERY 2 -> DAMAGE 5%") == null, "EVERY on a passive line");
            Check(P("ONKILL -> DAMAGE") == null, "verb without amount");
            Check(P("ONKILL -> APPLY bleed 0") == null, "triggered amount must be positive");
            Check(P("WHILE -> APPLY bleed 2") == null, "triggered verb on a passive line");
            Check(P("ONKILL -> ARMOR 5") == null, "passive stat on a triggered line");
            Check(P("ONKILL ONCE PER week -> ADD harden 1") == null, "ONCE PER needs a known span");
        }

        private static void TestCache()
        {
            const string line = "ONKILL -> ADD harden 2";
            var a = RuleParser.Cached(line, "cache-test");
            Check(a != null && ReferenceEquals(a, RuleParser.Cached(line, "cache-test")), "Cached returns the memoized rule");
            Check(!ReferenceEquals(a, RuleParser.Cached(line, "cache-test-2")), "the cache keys on source");
            Check(RuleParser.Cached("ONKILL -> FROB x 1", "cache-test") == null, "a reject is cached as null");
            var s = RuleParser.Scaled(line, "cache-test", 3);
            Check(s is { Amount: 6, Scale: 3 } && ReferenceEquals(s, RuleParser.Scaled(line, "cache-test", 3)), "Scaled multiplies and memoizes");
            Check(ReferenceEquals(RuleParser.Scaled(line, "cache-test", 1.0), a), "scale 1 is the plain cache");
        }

        private static readonly string[] PureLines =
        {
            "ONKILL EVERY 2 CHANCE 50% IF focus>=3 AND TARGET bleed -> APPLY bleed 2",
            "WHILE IF HP<50 -> DAMAGE 20% PER TARGET bleed 2",
            "ONCONNECT ONCE PER turn COOLDOWN 2 -> APPLY bleed 1 ALL",
            "ONKILL -> PAY 5 THEN APPLY bleed 2",
            "ONCONNECT -> GRANT SPEED 10% FOR slots 3 PERSLOT SLOTIF >=2",
            "WHILE IF NOT STR>AGI OR TARGET HP<30 -> CRIT 1",
            "ONKILL -> REWRITE ITEMS SPAN INTO dungeon",
            "ONCONNECT -> CASH FULLEST 100 INTO HEAL",
            "ONKILL -> FROB bleed 2"
        };

        private static void TestPure()
        {
            foreach (string line in PureLines)
            {
                var a = RuleParser.Parse(line, "pure");
                var b = RuleParser.Parse(line, "pure");
                Check(Fingerprint(a) == Fingerprint(b) && (a == null || !ReferenceEquals(a, b)), $"parses equal twice: {line}");
                Check(Fingerprint(CrossWireRule.Parse(line, "pure")) == Fingerprint(a), $"forwarder agrees: {line}");
            }
        }

        /// <summary>Every parsed field of a rule, as text.</summary>
        private static string Fingerprint(CrossWireRule? r)
        {
            if (r == null)
                return "null";
            static string F(double d) => d.ToString("R", CultureInfo.InvariantCulture);
            static string Cond(RuleCondition c) =>
                $"{c.Subject}|{c.Key}|{c.Op}|{F(c.Value)}|{c.Not}|{c.RefSubject}|{c.RefKey}|[{string.Join(",", (c.Or ?? new List<RuleCondition>()).Select(Cond))}]";
            string per = r.Per == null ? "-" : $"{r.Per.Kind}/{r.Per.Arg}/{r.Per.Div}";
            string timing = r.Timing == null ? "-"
                : $"{r.Timing.Shape}/{r.Timing.IfTag}/{r.Timing.PerTag}/{r.Timing.Slot}/{r.Timing.SlotIf}/{r.Timing.Delay}/{r.Timing.Every}/{r.Timing.PerSlot}/{r.Timing.UntilMiss}";
            return string.Join(";", new[]
            {
                r.When, r.Every.ToString(), r.Once.ToString(), F(r.Chance), string.Join("&", r.Conditions.Select(Cond)),
                r.IfStore ?? "-", r.IfAtLeast.ToString(), r.IfTargetStatus ?? "-", r.Verb, r.Store, F(r.Amount), r.Percent.ToString(),
                r.Scope, r.PerTargetStatus ?? "-", per, r.OncePer, r.Cooldown.ToString(), r.Limit.ToString(), r.TargetMode ?? "-",
                r.After.ToString(), r.Turns.ToString(), r.Into, timing, r.Shape ?? "-", r.IfTag ?? "-", F(r.Scale), r.Source, r.Text,
                r.Flat.ToString(), "then:" + (r.Then == null ? "-" : Fingerprint(r.Then))
            });
        }
    }
}
