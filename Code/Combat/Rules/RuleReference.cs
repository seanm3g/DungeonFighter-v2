using System;
using System.IO;
using System.Linq;
using System.Text;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Writes Documentation/RULES_REFERENCE.md from the code (events, verbs, keys, conditions, PER, who hears what), so the
    /// reference cannot drift (wiring audit 2026-11-27). <c>DF.exe RULEREF</c> rewrites it; <c>RuleWiringTests</c> fails
    /// when the committed file is stale.
    /// </summary>
    public static class RuleReference
    {
        public const string FileName = "RULES_REFERENCE.md";

        public static string? DefaultPath()
        {
            var gameData = new DirectoryInfo(GameConstants.ResolveGameDataPath());
            return gameData.Parent == null ? null : Path.Combine(gameData.Parent.FullName, "Documentation", FileName);
        }

        public static string Generate()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# Rules reference");
            sb.AppendLine();
            sb.AppendLine("Generated from the code by `DF.exe RULEREF` (`Code/Combat/Rules/RuleReference.cs`); do not edit by hand.");
            sb.AppendLine("Check the data with `DF.exe RULELINT`.");
            sb.AppendLine();
            sb.AppendLine("## Shape");
            sb.AppendLine();
            sb.AppendLine("`EVENT[:arg] [EVERY n] [ONCE] [CHANCE n%] [IF cond [AND cond]...] -> VERB ... [PER source [div]]`, or");
            sb.AppendLine("`WHILE [IF ...] -> passive`. Lines are separated by `;`. A card line with no event (`-> ...`, `IF ...`,");
            sb.AppendLine("`ONCE ...`) is `ONCONNECT`. Owners: cards (fire on their own swing, and their ONMISS / ONCRITICALMISS");
            sb.AppendLine("lines when you miss while the card is up), worn items, learned skill nodes, material sets, enemies and");
            sb.AppendLine("rooms. The rule engine resolves gains first, then owner order; events raised while one resolves queue in");
            sb.AppendLine("the same chain, which runs until a rule would fire a second time in it.");
            sb.AppendLine();
            sb.AppendLine("## Events");
            sb.AppendLine();
            sb.AppendLine("| Event | Family | Fires | Cards hear it |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var e in TriggerEvents.All)
                sb.AppendLine($"| {e.Token} | {e.Family} | {e.Description} | {(RuleCapabilities.EventReachable(RuleOwnerKind.Action, e.Token) ? "yes" : "no")} |");
            sb.AppendLine();
            sb.AppendLine("## Verbs");
            sb.AppendLine();
            sb.AppendLine("| Verb | Kind | Does | Owners |");
            sb.AppendLine("|---|---|---|---|");
            foreach (var v in RuleCapabilities.Verbs)
                sb.AppendLine($"| {v.Verb} | {v.Kind} | {v.Does} | {v.Owners} |");
            sb.AppendLine();
            sb.AppendLine("## Self keys");
            sb.AppendLine();
            sb.AppendLine("| Key | Reads |");
            sb.AppendLine("|---|---|");
            foreach (var k in RuleCapabilities.SelfKeys)
                sb.AppendLine($"| {k.Key} | {k.Reads} |");
            sb.AppendLine();
            sb.AppendLine("## Conditions");
            sb.AppendLine();
            sb.AppendLine("| Form | Reads |");
            sb.AppendLine("|---|---|");
            foreach (var c in RuleCapabilities.Conditions)
                sb.AppendLine($"| {c.Form} | {c.Reads} |");
            sb.AppendLine();
            sb.AppendLine("## PER");
            sb.AppendLine();
            sb.AppendLine("| Form | Reads |");
            sb.AppendLine("|---|---|");
            foreach (var p in RuleCapabilities.Per)
                sb.AppendLine($"| {p.Form} | {p.Reads} |");
            sb.AppendLine();
            sb.AppendLine("## Timing notes");
            sb.AppendLine();
            sb.AppendLine("- ONCRITICAL fires once per swing, not once per hit of a multi-hit card.");
            sb.AppendLine("- RETRIGGER / PLAY replays wait for your next hit, queue in order (3 at most), and a replayed swing cannot queue another.");
            sb.AppendLine("- A status a rule applies outside a hit raises ONSTATUSAPPLY itself; inside a hit the hit's snapshot raises it once.");
            sb.AppendLine("- Item and skill SWING lines land on the swing whose event they hear, before damage, after the card's own.");
            sb.AppendLine("- Item and skill CASH / DETONATE spend at once; their damage payout lands on your next hit. RELEASE lands on your next swing.");
            sb.AppendLine($"- Stores: {string.Join(", ", Stores.All.Select(s => $"{s.Id} ({s.Kind.ToString().ToLowerInvariant()})").OrderBy(s => s, StringComparer.OrdinalIgnoreCase))}.");
            return sb.ToString().Replace("\r\n", "\n");
        }

        public static string Write(string? path = null)
        {
            path ??= DefaultPath() ?? FileName;
            File.WriteAllText(path, Generate());
            return path;
        }
    }
}
