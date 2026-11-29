using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// The effect corpus (2026-11-29, Documentation/rule-corpus.json): effects the genre expects, in plain words, each with
    /// the rule line that writes it (or none) and a verdict: <c>ok</c> (exact), <c>approx</c> (close, the note says how it
    /// differs) or <c>gap</c> (the note says what the language lacks). <c>RuleWiringTests</c> checks that every line parses
    /// and that its owner may use its events and verbs, so a language change that breaks an effect fails a test; turning a
    /// gap into ok is how the language grows. <c>DF.exe RULEREF</c> writes the report Documentation/RULE_CORPUS.md.
    /// </summary>
    public static class RuleCorpus
    {
        public const string FileName = "rule-corpus.json", ReportName = "RULE_CORPUS.md";

        public sealed class Entry
        {
            [JsonPropertyName("id")] public string Id { get; set; } = "";
            [JsonPropertyName("category")] public string Category { get; set; } = "";
            [JsonPropertyName("effect")] public string Effect { get; set; } = "";
            [JsonPropertyName("owner")] public string Owner { get; set; } = "item";
            [JsonPropertyName("line")] public string? Line { get; set; }
            [JsonPropertyName("verdict")] public string Verdict { get; set; } = "gap";
            [JsonPropertyName("note")] public string? Note { get; set; }
            /// <summary>For gaps: the missing grammar piece, shared by entries that need the same thing.</summary>
            [JsonPropertyName("needs")] public string? Needs { get; set; }
        }

        public static string? DefaultPath(string name = FileName)
        {
            string? reference = RuleReference.DefaultPath();
            return reference == null ? null : Path.Combine(Path.GetDirectoryName(reference)!, name);
        }

        public static List<Entry> Load(string? path = null)
        {
            path ??= DefaultPath();
            if (path == null || !File.Exists(path))
                return new List<Entry>();
            return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? new List<Entry>();
        }

        public static RuleOwnerKind OwnerOf(string owner) => owner.ToLowerInvariant() switch
        {
            "card" => RuleOwnerKind.Action,
            "skill" => RuleOwnerKind.Skill,
            "enemy" => RuleOwnerKind.Enemy,
            "room" => RuleOwnerKind.Room,
            "dungeon" => RuleOwnerKind.Dungeon,
            _ => RuleOwnerKind.Item
        };

        /// <summary>Problems with one entry: a line that does not parse, an event or verb its owner cannot use, a verdict
        /// without a line, or a gap without a note.</summary>
        public static IEnumerable<string> Problems(Entry e)
        {
            if (e.Verdict is not ("ok" or "approx" or "gap"))
                yield return $"{e.Id}: verdict '{e.Verdict}'";
            if (e.Verdict is "ok" or "approx" && string.IsNullOrWhiteSpace(e.Line))
                yield return $"{e.Id}: {e.Verdict} without a line";
            if (e.Verdict is "approx" or "gap" && string.IsNullOrWhiteSpace(e.Note))
                yield return $"{e.Id}: {e.Verdict} without a note";
            if (string.IsNullOrWhiteSpace(e.Line))
                yield break;
            var owner = OwnerOf(e.Owner);
            foreach (string raw in e.Line.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                // A card line with no event is ONCONNECT.
                string part = owner == RuleOwnerKind.Action && (raw.StartsWith("->") || raw.StartsWith("IF ", StringComparison.OrdinalIgnoreCase)
                    || raw.StartsWith("ONCE", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("CHANCE", StringComparison.OrdinalIgnoreCase)
                    || raw.StartsWith("EVERY", StringComparison.OrdinalIgnoreCase))
                    ? "ONCONNECT " + raw
                    : raw;
                var rule = CrossWireRule.Parse(part, e.Id);
                if (rule == null)
                {
                    yield return $"{e.Id}: does not parse: {raw}";
                    continue;
                }
                if (!rule.IsPassive && !RuleCapabilities.EventReachable(owner, rule.When))
                    yield return $"{e.Id}: a {e.Owner} never hears {rule.When}: {raw}";
                string verb = rule.Verb switch { "NEXT" or "BUFF" => "GRANT", "RETRIGGER" when rule.Store.StartsWith("retrigger_play:", StringComparison.OrdinalIgnoreCase) => "PLAY", var v => v };
                if (!RuleCapabilities.VerbAllowed(owner, verb, rule.IsPassive) && !RuleCapabilities.VerbAllowed(owner, rule.Verb, rule.IsPassive))
                    yield return $"{e.Id}: a {e.Owner} cannot use {verb}{(rule.IsPassive ? " (passive)" : "")}: {raw}";
            }
        }

        public static string Report(List<Entry> entries)
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Rule corpus");
            sb.AppendLine();
            sb.AppendLine("Generated by `DF.exe RULEREF` from `Documentation/rule-corpus.json` (`Code/Combat/Rules/RuleCorpus.cs`); edit the JSON.");
            sb.AppendLine("Each entry is an effect the genre expects, the rule line that writes it, and a verdict. `RuleWiringTests` checks");
            sb.AppendLine("every line parses and its owner can use it.");
            sb.AppendLine();
            sb.AppendLine($"{entries.Count} effects: {entries.Count(e => e.Verdict == "ok")} ok, {entries.Count(e => e.Verdict == "approx")} approx, {entries.Count(e => e.Verdict == "gap")} gap.");
            sb.AppendLine();
            var needs = entries.Where(e => e.Verdict != "ok" && !string.IsNullOrWhiteSpace(e.Needs))
                .GroupBy(e => e.Needs!.Trim()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
            sb.AppendLine("## What the gaps need");
            sb.AppendLine();
            sb.AppendLine("| Missing piece | Effects |");
            sb.AppendLine("|---|---|");
            foreach (var g in needs)
                sb.AppendLine($"| {g.Key} | {string.Join(", ", g.Select(e => e.Id))} |");
            sb.AppendLine();
            foreach (var cat in entries.GroupBy(e => e.Category))
            {
                sb.AppendLine($"## {cat.Key}");
                sb.AppendLine();
                sb.AppendLine("| Id | Effect | Owner | Line | Verdict | Note |");
                sb.AppendLine("|---|---|---|---|---|---|");
                foreach (var e in cat)
                    sb.AppendLine($"| {e.Id} | {Cell(e.Effect)} | {e.Owner} | {(string.IsNullOrWhiteSpace(e.Line) ? "" : "`" + Cell(e.Line!) + "`")} | {e.Verdict} | {Cell(e.Note ?? "")} |");
                sb.AppendLine();
            }
            return sb.ToString().Replace("\r\n", "\n");
        }

        private static string Cell(string s) => s.Replace("|", "\\|").Replace("\n", " ");

        public static string? WriteReport()
        {
            string? path = DefaultPath(ReportName);
            if (path == null || !File.Exists(DefaultPath()))
                return null;
            File.WriteAllText(path, Report(Load()));
            return path;
        }
    }
}
