using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Rule linter (wiring audit 2026-11-27): every written rule of every owner (cards, item RULE lines, base modifiers,
    /// skill nodes), checked for lines that do not parse and lines that parse but cannot fire as written. Run with
    /// <c>DF.exe RULELINT</c>; <c>RuleWiringTests</c> fails on parse errors.
    /// </summary>
    public static class RuleLint
    {
        public const string Error = "error";
        public const string Warning = "warning";
        public const string Info = "info";

        public sealed record Issue(string Severity, string OwnerKind, string Owner, string Line, string Message);

        private static readonly Regex RangeValue = new(@"\{(-?\d+(?:\.\d+)?)-(-?\d+(?:\.\d+)?)\}", RegexOptions.Compiled);

        /// <summary>Lints every owner's rules in the active data (the active card set's cards).</summary>
        public static List<Issue> Run()
        {
            var issues = new List<Issue>();
            var cards = ActionLoader.GetAllActions().Where(a => !string.IsNullOrWhiteSpace(a.Name)).ToList();
            var cardNames = new HashSet<string>(cards.Select(a => a.Name!), StringComparer.OrdinalIgnoreCase);
            var tags = new HashSet<string>(cards.SelectMany(a => a.Tags ?? new List<string>()), StringComparer.OrdinalIgnoreCase);
            foreach (string c in new[] { "barbarian", "warrior", "rogue", "wizard", "sword", "mace", "dagger", "wand" })
                tags.Add(c);
            var sources = new List<(RuleOwnerKind Kind, string Owner, string Text, bool Card)>();

            foreach (var card in cards)
                if (!string.IsNullOrWhiteSpace(card.Rules))
                    sources.Add((RuleOwnerKind.Action, card.Name!, card.Rules!, true));
            foreach (var mod in LootDataCache.Load().Modifications ?? new List<Modification>())
                if (!string.IsNullOrWhiteSpace(mod.CrossWire))
                    sources.Add((RuleOwnerKind.Item, $"mod {mod.Name}", mod.CrossWire.Replace("{n}", "1"), false));
            foreach (var (owner, text) in BaseModifiers())
                sources.Add((RuleOwnerKind.Item, owner, text, false));
            foreach (var tree in GameConfiguration.Instance.SkillTrees?.Trees ?? new List<SkillTreeDefinition>())
                foreach (var node in tree.Nodes)
                    if (!string.IsNullOrWhiteSpace(node.CrossWire))
                        sources.Add((RuleOwnerKind.Skill, $"node {node.Id}", node.CrossWire.Replace("{n}", "1"), false));

            foreach (var (owner, text) in EnemyLines())
                sources.Add((RuleOwnerKind.Enemy, owner, text.Replace("{rank}", "1"), false));
            // The hero's lines from rooms and dungeons (heroRules, 2026-11-29): hero capabilities, owner kind Dungeon.
            foreach (var (owner, text) in EnemyLines("heroRules"))
                sources.Add((RuleOwnerKind.Dungeon, owner, text, false));

            // TAGAS lines give tags too.
            var parsed = new List<(RuleOwnerKind Kind, string Owner, string Line, CrossWireRule? Rule)>();
            foreach (var (kind, owner, text, card) in sources)
                foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    string line = card ? ActionRules.WithDefaultEvent(part, out _) : part;
                    var rule = CrossWireRule.Parse(line, owner);
                    parsed.Add((kind, owner, part, rule));
                    if (rule?.Verb == "TAGAS" && !string.IsNullOrEmpty(rule.Store))
                        tags.Add(rule.Store);
                }
            var nodes = GameConfiguration.Instance.SkillTrees?.NodesById;
            LastParsed = parsed;
            LastScanned = parsed.GroupBy(p => p.Kind.ToString()).ToDictionary(g => g.Key, g => g.Count());

            // Material sets: each set's earn rule is built from MaterialBuilds.json (WHEN token -> ADD keyword).
            int sets = 0;
            foreach (var build in MaterialBuildsLoader.GetAll())
            {
                if (string.IsNullOrWhiteSpace(build.WhenToken))
                    continue;
                sets++;
                if (!Events.TriggerEvents.TryGet(build.WhenToken, out _))
                    issues.Add(new Issue(Error, "Set", build.Material + " set", build.WhenToken, "the set's WHEN is not an event"));
                if (!Stores.TryGet(build.Keyword, out _))
                    issues.Add(new Issue(Warning, "Set", build.Material + " set", build.Keyword, "the set's currency is not a store"));
            }
            LastScanned["Set"] = sets;

            // Affix templates (TUNE, STORECOND, OPENER, ...): rules generated from the item mod row.
            int generated = 0;
            var probe = new HeadItem("lint", 1, 1) { Material = "Iron" };
            foreach (var mod in LootDataCache.Load().Modifications ?? new List<Modification>())
                foreach (var rule in AffixTemplates.Rules(probe, mod))
                {
                    generated++;
                    if (!rule.IsPassive && !Events.TriggerEvents.TryGet(rule.When, out _))
                        issues.Add(new Issue(Error, "Item", $"template {mod.Name}", rule.Text ?? rule.When, "generated rule has no event"));
                }
            LastScanned["Affix template"] = generated;

            foreach (var (kind, owner, line, rule) in parsed)
            {
                void Add(string sev, string msg) => issues.Add(new Issue(sev, kind.ToString(), owner, line, msg));
                if (rule == null)
                {
                    Add(Error, "does not parse");
                    continue;
                }
                if (System.Text.RegularExpressions.Regex.IsMatch(line, @"->\s*(NEXT|BUFF)\s", RegexOptions.IgnoreCase))
                    Add(Info, "older spelling: write GRANT (NEXT = GRANT ... FOR rolls k, BUFF = GRANT ... FOR fight|dungeon)");
                if (!rule.IsPassive && !RuleCapabilities.EventReachable(kind, rule.When))
                    Add(Warning, $"a card never hears {rule.When} (it fires on its own swing)");
                if (!RuleCapabilities.VerbAllowed(kind, rule.Verb, rule.IsPassive))
                    Add(Warning, kind is RuleOwnerKind.Enemy or RuleOwnerKind.Room
                        ? $"enemy lines use {string.Join(", ", EnemyRules.EnemyVerbs)}; WHILE lines {string.Join(", ", EnemyRules.EnemyPassiveVerbs)}"
                        : $"{rule.Verb} works on worn items and skills only");
                if (UsesCurrency(rule))
                    Add(Warning, "uses a material currency; currencies were removed (2026-12-03), so it does nothing");
                if (rule.Verb == "RETRIGGER" && rule.Store.StartsWith("retrigger_play:", StringComparison.OrdinalIgnoreCase)
                    && !cardNames.Contains(rule.Store["retrigger_play:".Length..]))
                    Add(Warning, $"PLAY names a card that is not loaded ({rule.Store["retrigger_play:".Length..]})");
                if (rule.Verb == "RETRIGGER" && rule.Store.StartsWith("retrigger_tag:", StringComparison.OrdinalIgnoreCase)
                    && !tags.Contains(rule.Store["retrigger_tag:".Length..]))
                    Add(Info, $"no card carries tag '{rule.Store["retrigger_tag:".Length..]}'");
                foreach (var c in rule.Conditions)
                {
                    if (c.Subject is "tag" or "prev" or "next" && !tags.Contains(c.Key))
                        Add(Info, $"no card carries tag '{c.Key}'");
                    if (c.Subject == "self" && c.Key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal)
                        && nodes != null && !nodes.ContainsKey(c.Key[CrossWireRule.RankKeyPrefix.Length..]))
                        Add(Warning, $"no skill node '{c.Key[CrossWireRule.RankKeyPrefix.Length..]}'");
                    if (c.Subject == "self" && !IsKnownSelfKey(c.Key) && !c.Key.Equals("CHARGES", StringComparison.OrdinalIgnoreCase))
                        Add(Warning, $"'{c.Key}' is not a self key or store (reads 0)");
                }
                if (rule.Verb is "ADD" or "APPLY" or "SPEND" && !rule.CardStatus && !(kind == RuleOwnerKind.Action && ActionRules.IsCardStatus(rule.Store)) && !string.IsNullOrEmpty(rule.Store)
                    && !Stores.TryGet(rule.Store, out _) && !IsKnownSelfKey(rule.Store))
                    Add(Warning, $"'{rule.Store}' is not a store");
            }
            return issues;
        }

        /// <summary>Every written line the last <see cref="Run"/> parsed (RULEAUDIT reads it).</summary>
        public static List<(RuleOwnerKind Kind, string Owner, string Line, CrossWireRule? Rule)> LastParsed { get; private set; } = new();

        /// <summary>Lines scanned per owner kind by the last <see cref="Run"/>.</summary>
        public static Dictionary<string, int> LastScanned { get; private set; } = new();

        private static bool IsKnownSelfKey(string key) =>
            CrossWireRule.IsSelfKey(key) || key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal)
            || key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal) || Stores.TryGet(key, out _);

        private static bool IsMint(string? id) => !string.IsNullOrWhiteSpace(id) && MaterialBuildsLoader.FindByKeyword(id.Split(':')[^1].ToUpperInvariant()) != null;

        /// <summary>The line reads or writes a material currency (a mint, ONCASH / ONSTOREFULL of one, IF / PER one).</summary>
        private static bool UsesCurrency(CrossWireRule r) =>
            (r.Verb is "ADD" or "SPEND" or "CASH" or "MINTBONUS" && IsMint(r.Store))
            || (r.When.StartsWith("ONCASH:", StringComparison.OrdinalIgnoreCase) || r.When.StartsWith("ONSTOREFULL:", StringComparison.OrdinalIgnoreCase)) && IsMint(r.When)
            || IsMint(r.Per?.Arg) || r.Conditions.Any(c => c.Subject == "self" && (IsMint(c.Key) || IsMint(c.RefKey)));

        /// <summary>Written enemy lines: <c>rules</c> in EnemyAffixes.json / EnemyPrefixes.json, <c>enemyRules</c> in RoomAffixes.json.</summary>
        private static IEnumerable<(string Owner, string Text)> EnemyLines(string? onlyField = null)
        {
            var files = onlyField == null
                ? new[] { ("EnemyAffixes.json", "rules"), ("EnemyAffixes.json", "enemyRules"), ("EnemyPrefixes.json", "rules"), ("RoomAffixes.json", "enemyRules") }
                : new[] { ("EnemyAffixes.json", onlyField), ("RoomAffixes.json", onlyField) };
            // An active card set's copies add rows to the base files (CardSet.Overlay), so lint both.
            var paths = files.SelectMany(f => new[] { (f.Item1, f.Item2, GameConstants.ResolveGameDataPath(f.Item1)),
                                                      (f.Item1, f.Item2, RPGGame.Data.CardSet.Replaces(f.Item1) ? "" : RPGGame.Data.CardSet.FilePath(f.Item1) ?? "") });
            foreach (var (file, field, path) in paths)
            {
                if (path.Length == 0 || !File.Exists(path))
                    continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var found = new List<(string, string)>();
                void Walk(JsonElement e)
                {
                    if (e.ValueKind == JsonValueKind.Object)
                    {
                        string name = e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() ?? "?" : "?";
                        foreach (var p in e.EnumerateObject())
                        {
                            if (p.Name == field && p.Value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(p.Value.GetString()))
                                found.Add(($"{file} {name}", p.Value.GetString()!));
                            else
                                Walk(p.Value);
                        }
                    }
                    else if (e.ValueKind == JsonValueKind.Array)
                        foreach (var x in e.EnumerateArray())
                            Walk(x);
                }
                Walk(doc.RootElement);
                foreach (var f in found)
                    yield return f;
            }
        }

        /// <summary>Base modifier lines of every weapon and armor base ({lo-hi} values read as lo).</summary>
        private static IEnumerable<(string Owner, string Text)> BaseModifiers()
        {
            foreach (string file in new[] { "Weapons.json", "Armor.json" })
            {
                string path = GameConstants.ResolveGameDataPath(file);
                if (!File.Exists(path))
                    continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.ValueKind != JsonValueKind.Array)
                    continue;
                foreach (var row in doc.RootElement.EnumerateArray())
                {
                    if (!row.TryGetProperty("modifier", out var m) || m.ValueKind != JsonValueKind.String)
                        continue;
                    string text = RangeValue.Replace(m.GetString() ?? "", x => x.Groups[1].Value).Replace("{n}", "1");
                    if (text.Length == 0)
                        continue;
                    string name = row.TryGetProperty("name", out var n) ? n.GetString() ?? "?" : "?";
                    yield return ($"base {name}", text);
                }
            }
        }

        /// <summary>Every parsed field of a rule, one line (RULEPARSE; equal dumps = the same rule).</summary>
        public static string Dump(CrossWireRule? r)
        {
            if (r == null)
                return "(does not parse)";
            string conds = string.Join(",", r.Conditions.Select(c => $"{c.Subject}:{c.Key}{c.Op}{c.Value}"));
            string per = r.Per == null ? "" : $"{r.Per.Kind}:{r.Per.Arg}/{r.Per.Div}";
            string timing = r.Timing == null ? "" : System.Text.Json.JsonSerializer.Serialize(r.Timing);
            return $"when={r.When} every={r.Every} once={r.Once} chance={r.Chance} if=[{conds}] verb={r.Verb} store={r.Store} "
                   + $"amount={r.Amount} pct={r.Percent} flat={r.Flat} scope={r.Scope} turns={r.Turns} shape={r.Shape} iftag={r.IfTag} "
                   + $"per={per} timing={timing} into={r.Into} passive={r.IsPassive}";
        }

        /// <summary>Plain-text report, grouped by severity.</summary>
        public static string Report(IReadOnlyList<Issue> issues)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("scanned: " + string.Join(", ", LastScanned.Select(kv => $"{kv.Key} {kv.Value} lines")));
            foreach (var sev in new[] { Error, Warning, Info })
            {
                var list = issues.Where(i => i.Severity == sev).ToList();
                sb.AppendLine($"{sev}s: {list.Count}");
                foreach (var i in list.Take(200))
                    sb.AppendLine($"  [{i.OwnerKind}] {i.Owner}: '{i.Line}': {i.Message}");
            }
            return sb.ToString();
        }
    }
}
