using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// The rule language as a grid (2026-11-29, Documentation/RULE_GRID.md): every event against every owner, every verb
    /// against every owner, and every verb against the modifiers (PER, a target word, a FOR span). Cells are read from the
    /// code itself (<see cref="RuleCapabilities"/>, and the parser for modifiers), so the grid cannot drift. Every "no" cell
    /// must carry a decision in <see cref="Decisions"/>: <c>by design: ...</c> or <c>gap: ...</c>. A new event, verb or
    /// modifier leaves undecided cells, and <c>RuleWiringTests</c> fails until each is decided. Written by
    /// <c>DF.exe RULEREF</c> next to RULES_REFERENCE.md.
    /// </summary>
    public static class RuleGrid
    {
        public const string FileName = "RULE_GRID.md";

        public static readonly RuleOwnerKind[] Owners = { RuleOwnerKind.Action, RuleOwnerKind.Item, RuleOwnerKind.Skill, RuleOwnerKind.Enemy, RuleOwnerKind.Room };

        public static string OwnerName(RuleOwnerKind o) => o == RuleOwnerKind.Action ? "Card" : o.ToString();

        /// <summary>One sample right side per triggered verb (the modifier probes append to it). BUFF / NEXT are older
        /// spellings of GRANT and are left out.</summary>
        public static readonly IReadOnlyList<(string Verb, string Sample)> Triggered = new[]
        {
            ("ADD", "ADD focus 1"), ("APPLY", "APPLY bleed 1"), ("HEAL", "HEAL 5"), ("REFLECT", "REFLECT 5"),
            ("SPEND", "SPEND focus 1"), ("PURGE", "PURGE harden 1"), ("STEAL", "STEAL harden 1"), ("PASS", "PASS bleed 1"),
            ("GRANT", "GRANT DAMAGE 10% FOR rolls 1"), ("SWING", "SWING DAMAGE 10%"), ("NEXTROLL", "NEXTROLL 20"),
            ("CRITFACE", "CRITFACE 18"), ("STRIP", "STRIP repeat"), ("RETRIGGER", "RETRIGGER next"), ("PLAY", "PLAY JAB"),
            ("CASH", "CASH FULLEST 50"), ("DETONATE", "DETONATE 100"), ("RELEASE", "RELEASE 10"),
            ("AMPLIFY", "AMPLIFY ITEMS 10%"), ("CHARGE", "CHARGE 1"), ("RANK", "RANK b-lvl2 1"), ("MUTE", "MUTE ITEMS"),
        };

        /// <summary>One sample per passive verb.</summary>
        public static readonly IReadOnlyList<(string Verb, string Sample)> Passive = new[]
        {
            ("DAMAGE", "DAMAGE 5%"), ("ARMOR", "ARMOR 5%"), ("SPEED", "SPEED 5%"), ("HIT", "HIT 1"), ("COMBO", "COMBO 1"),
            ("CRIT", "CRIT 1"), ("AMP", "AMP 5%"), ("MULTIHIT", "MULTIHIT 1"), ("STR", "STR 1"), ("TAKEN", "TAKEN -5%"),
            ("MAXHP", "MAXHP 10"), ("POTENCY", "POTENCY bleed 10%"), ("DROP", "DROP warrior 10%"), ("MINTBONUS", "MINTBONUS RAGE 1"),
            ("AMPLIFY", "AMPLIFY ITEMS 10%"), ("TAGAS", "TAGAS setup"), ("RANK", "RANK b-lvl2 1"), ("SETCOUNT", "SETCOUNT 1"),
            ("EXEMPT", "EXEMPT STREAK"), ("MUTE", "MUTE ITEMS"), ("IMMUNE", "IMMUNE stun"), ("CONVERT", "CONVERT bleed INTO burn"),
        };

        /// <summary>Modifier probes: suffixes added to a sample (triggered; passive lines get the first, PER).</summary>
        public static readonly IReadOnlyList<(string Name, string Suffix)> Modifiers = new[]
        {
            ("PER", " PER RAGE"), ("ALL target", " ALL"), ("FOR dungeon", " FOR dungeon"),
        };

        /// <summary>
        /// Decisions for the "no" cells, keyed <c>event|Owner</c>, <c>verb|Owner|triggered|passive</c> or
        /// <c>verb|modifier|triggered|passive</c>. Each says <c>by design: why</c> or <c>gap: what is missing</c>.
        /// </summary>
        public static readonly Dictionary<string, string> Decisions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["ONTAKEHIT|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONTURN|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONENEMYACT|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONSUFFER|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONDODGE|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONFIGHTSTART|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONEACHHITTAKEN|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONLETHAL|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONFIGHTEND|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONROOMENTER|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONTICK|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONTICKTAKEN|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONROOMSCLEARED|Enemy"] = "by design: no enemy is alive then",
            ["ONROOMSCLEARED|Room"] = "by design: no enemy is alive then",
            ["ONFIGHTEND|Enemy"] = "by design: no enemy is alive then",
            ["ONFIGHTEND|Room"] = "by design: no enemy is alive then",
            ["ONROOMENTER|Enemy"] = "by design: no enemy is alive then",
            ["ONROOMENTER|Room"] = "by design: no enemy is alive then",
            ["STRIP|Enemy|triggered"] = "by design: enemies have no strip to reorder",
            ["STRIP|Room|triggered"] = "by design: enemies have no strip to reorder",
            ["RELEASE|Enemy|triggered"] = "by design: enemies have no queued grants to pull",
            ["RELEASE|Room|triggered"] = "by design: enemies have no queued grants to pull",
            ["AMPLIFY|Enemy|triggered"] = "by design: an enemy has a few lines, write the stronger number instead",
            ["AMPLIFY|Room|triggered"] = "by design: an enemy has a few lines, write the stronger number instead",
            ["AMPLIFY|Enemy|passive"] = "by design: an enemy has a few lines, write the stronger number instead",
            ["AMPLIFY|Room|passive"] = "by design: an enemy has a few lines, write the stronger number instead",
            ["RANK|Enemy|triggered"] = "by design: enemies have no skill tree",
            ["RANK|Room|triggered"] = "by design: enemies have no skill tree",
            ["RANK|Enemy|passive"] = "by design: enemies have no skill tree",
            ["RANK|Room|passive"] = "by design: enemies have no skill tree",
            ["COMBO|Enemy|passive"] = "gap: no rule bonus to an enemy's combo roll (HIT / CRIT only)",
            ["COMBO|Room|passive"] = "gap: no rule bonus to an enemy's combo roll (HIT / CRIT only)",
            ["AMP|Enemy|passive"] = "by design: AMP is the hero's strip amplifier; enemies use DAMAGE n%",
            ["AMP|Room|passive"] = "by design: AMP is the hero's strip amplifier; enemies use DAMAGE n%",
            ["MULTIHIT|Enemy|passive"] = "gap: an enemy's extra hits are spawn data; no rule adds hits",
            ["MULTIHIT|Room|passive"] = "gap: an enemy's extra hits are spawn data; no rule adds hits",
            ["STR|Enemy|passive"] = "by design: enemy damage is spawn data (reference damage); use DAMAGE n%",
            ["STR|Room|passive"] = "by design: enemy damage is spawn data (reference damage); use DAMAGE n%",
            ["MAXHP|Enemy|passive"] = "by design: enemy HP is spawn data",
            ["MAXHP|Room|passive"] = "by design: enemy HP is spawn data",
            ["POTENCY|Enemy|passive"] = "gap: an enemy's damage over time has no strength rule",
            ["POTENCY|Room|passive"] = "gap: an enemy's damage over time has no strength rule",
            ["DROP|Enemy|passive"] = "by design: loot is the hero's",
            ["DROP|Room|passive"] = "by design: loot is the hero's",
            ["MINTBONUS|Enemy|passive"] = "by design: material currencies are the hero's",
            ["MINTBONUS|Room|passive"] = "by design: material currencies are the hero's",
            ["TAGAS|Enemy|passive"] = "by design: enemy cards carry their own tags",
            ["TAGAS|Room|passive"] = "by design: enemy cards carry their own tags",
            ["SETCOUNT|Enemy|passive"] = "by design: enemies wear no material sets",
            ["SETCOUNT|Room|passive"] = "by design: enemies wear no material sets",
            ["EXEMPT|Enemy|passive"] = "by design: enemies keep no hit streak or combo strip",
            ["EXEMPT|Room|passive"] = "by design: enemies keep no hit streak or combo strip",
            ["TAKEN|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["MAXHP|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["POTENCY|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["DROP|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["MINTBONUS|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["TAGAS|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["RANK|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["SETCOUNT|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["EXEMPT|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["MUTE|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["IMMUNE|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["CONVERT|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["ADD|ALL target|triggered"] = "by design: ADD is on yourself; APPLY ... ALL puts things on others",
            ["ADD|FOR dungeon|triggered"] = "by design: each store has its own span (fight counters, dungeon currencies)",
            ["APPLY|FOR dungeon|triggered"] = "gap: a status keeps its own duration; no line sets or extends how long it lasts",
            ["HEAL|ALL target|triggered"] = "by design: the hero has no allies",
            ["GRANT|ALL target|triggered"] = "by design: the hero has no allies",
            ["HEAL|FOR dungeon|triggered"] = "by design: it happens at once",
            ["REFLECT|FOR dungeon|triggered"] = "by design: it happens at once",
            ["SPEND|FOR dungeon|triggered"] = "by design: it happens at once",
            ["PURGE|FOR dungeon|triggered"] = "by design: it happens at once",
            ["STEAL|FOR dungeon|triggered"] = "by design: it happens at once",
            ["PASS|FOR dungeon|triggered"] = "by design: it happens at once",
            ["NEXTROLL|FOR dungeon|triggered"] = "by design: it happens at once",
            ["STRIP|FOR dungeon|triggered"] = "by design: it happens at once",
            ["RETRIGGER|FOR dungeon|triggered"] = "by design: it happens at once",
            ["SWING|ALL target|triggered"] = "by design: SWING is this swing; GRANT covers later spans",
            ["SWING|FOR dungeon|triggered"] = "by design: SWING is this swing; GRANT covers later spans",
            ["CRITFACE|FOR dungeon|triggered"] = "by design: CRITFACE lasts the fight; GRANT CRIT n FOR dungeon covers longer",
            ["REFLECT|ALL target|triggered"] = "gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip",
            ["PURGE|ALL target|triggered"] = "gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip",
            ["STEAL|ALL target|triggered"] = "gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip",
            ["PASS|ALL target|triggered"] = "gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip",
            ["SPEND|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["NEXTROLL|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["CRITFACE|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["STRIP|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["RETRIGGER|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["AMPLIFY|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["CHARGE|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["RANK|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["MUTE|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["SPEND|PER|triggered"] = "by design: moves read their written amount (`all` for everything)",
            ["PURGE|PER|triggered"] = "by design: moves read their written amount (`all` for everything)",
            ["STEAL|PER|triggered"] = "by design: moves read their written amount (`all` for everything)",
            ["PASS|PER|triggered"] = "by design: moves read their written amount (`all` for everything)",
            ["NEXTROLL|PER|triggered"] = "by design: not an amount",
            ["CRITFACE|PER|triggered"] = "by design: not an amount",
            ["STRIP|PER|triggered"] = "by design: not an amount",
            ["RETRIGGER|PER|triggered"] = "by design: not an amount",
            ["RANK|PER|triggered"] = "by design: not an amount",
            ["MUTE|PER|triggered"] = "by design: not an amount",
            ["AMPLIFY|PER|triggered"] = "gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count)",
            ["CHARGE|PER|triggered"] = "gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count)",
            ["AMPLIFY|PER|passive"] = "gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count)",
            ["TAGAS|PER|passive"] = "by design: not an amount",
            ["RANK|PER|passive"] = "by design: not an amount",
            ["SETCOUNT|PER|passive"] = "by design: not an amount",
            ["EXEMPT|PER|passive"] = "by design: not an amount",
            ["MUTE|PER|passive"] = "by design: not an amount",
            ["IMMUNE|PER|passive"] = "by design: not an amount",
            ["CONVERT|PER|passive"] = "by design: not an amount",
        };

        public sealed record Cell(string Key, string Row, string Column, bool Yes)
        {
            public string? Decision => Yes ? null : Decisions.TryGetValue(Key, out var d) ? d : null;
        }

        /// <summary>Every cell of the three grids.</summary>
        public static IEnumerable<Cell> Cells()
        {
            foreach (var e in TriggerEvents.All)
                foreach (var o in Owners)
                    yield return new Cell($"{e.Token}|{OwnerName(o)}", e.Token, OwnerName(o), RuleCapabilities.EventReachable(o, e.Token));
            foreach (var (verb, _) in Triggered)
                foreach (var o in Owners)
                    yield return new Cell($"{verb}|{OwnerName(o)}|triggered", verb + " (triggered)", OwnerName(o), RuleCapabilities.VerbAllowed(o, verb, passive: false));
            foreach (var (verb, _) in Passive)
                foreach (var o in Owners)
                    yield return new Cell($"{verb}|{OwnerName(o)}|passive", verb + " (passive)", OwnerName(o), RuleCapabilities.VerbAllowed(o, verb, passive: true));
            foreach (var (verb, sample) in Triggered)
                foreach (var (name, suffix) in Modifiers)
                    yield return new Cell($"{verb}|{name}|triggered", verb + " (triggered)", name, CrossWireRule.Parse("ONCONNECT -> " + sample + suffix, "grid") != null);
            // Passive lines take PER only (a target word or span means nothing on a standing line).
            foreach (var (verb, sample) in Passive)
                foreach (var (name, suffix) in Modifiers.Take(1))
                    yield return new Cell($"{verb}|{name}|passive", verb + " (passive)", name, CrossWireRule.Parse("WHILE -> " + sample + suffix, "grid") != null);
        }

        /// <summary>The samples themselves must parse (a broken sample would read as a column of "no").</summary>
        public static IEnumerable<string> BrokenSamples() =>
            Triggered.Where(t => CrossWireRule.Parse("ONCONNECT -> " + t.Sample, "grid") == null).Select(t => t.Verb + " (triggered)")
                .Concat(Passive.Where(p => CrossWireRule.Parse("WHILE -> " + p.Sample, "grid") == null).Select(p => p.Verb + " (passive)"));

        public static IEnumerable<Cell> Undecided() => Cells().Where(c => !c.Yes && c.Decision == null);

        public static IEnumerable<Cell> Gaps() => Cells().Where(c => c.Decision?.StartsWith("gap", StringComparison.OrdinalIgnoreCase) == true);

        public static string? DefaultPath()
        {
            string? reference = RuleReference.DefaultPath();
            return reference == null ? null : Path.Combine(Path.GetDirectoryName(reference)!, FileName);
        }

        public static string Generate()
        {
            var cells = Cells().ToList();
            var sb = new StringBuilder();
            sb.AppendLine("# Rule grid");
            sb.AppendLine();
            sb.AppendLine("Generated from the code by `DF.exe RULEREF` (`Code/Combat/Rules/RuleGrid.cs`); do not edit by hand.");
            sb.AppendLine("Every \"no\" cell carries a decision (`RuleGrid.Decisions`): by design, or a gap. `RuleWiringTests` fails on");
            sb.AppendLine("an undecided cell, so a new event, verb or modifier has to be decided for every owner.");
            sb.AppendLine();
            int no = cells.Count(c => !c.Yes);
            sb.AppendLine($"{cells.Count} cells: {cells.Count - no} yes, {no} no ({cells.Count(c => c.Decision?.StartsWith("gap", StringComparison.OrdinalIgnoreCase) == true)} gaps, {cells.Count(c => !c.Yes && c.Decision == null)} undecided).");
            sb.AppendLine();
            Table(sb, "Events by owner", cells.Where(c => c.Key.Split('|').Length == 2).ToList());
            Table(sb, "Verbs by owner", cells.Where(c => c.Key.Split('|').Length == 3 && Owners.Any(o => OwnerName(o) == c.Column)).ToList());
            Table(sb, "Verbs by modifier", cells.Where(c => c.Key.Split('|').Length == 3 && Modifiers.Any(m => m.Name == c.Column)).ToList());
            sb.AppendLine("## Decisions");
            sb.AppendLine();
            sb.AppendLine("| Cell | Decision |");
            sb.AppendLine("|---|---|");
            foreach (var c in cells.Where(c => !c.Yes))
                sb.AppendLine($"| {c.Row} / {c.Column} | {c.Decision ?? "**undecided**"} |");
            return sb.ToString().Replace("\r\n", "\n");
        }

        private static void Table(StringBuilder sb, string title, List<Cell> cells)
        {
            var columns = cells.Select(c => c.Column).Distinct().ToList();
            sb.AppendLine("## " + title);
            sb.AppendLine();
            sb.AppendLine("| | " + string.Join(" | ", columns) + " |");
            sb.AppendLine("|---|" + string.Concat(columns.Select(_ => "---|")));
            foreach (var row in cells.GroupBy(c => c.Row))
                sb.AppendLine($"| {row.Key} | " + string.Join(" | ", columns.Select(col =>
                {
                    var c = row.FirstOrDefault(x => x.Column == col);
                    return c == null ? "" : c.Yes ? "yes" : c.Decision == null ? "**?**" : c.Decision.StartsWith("gap", StringComparison.OrdinalIgnoreCase) ? "gap" : "no";
                })) + " |");
            sb.AppendLine();
        }

        public static string Write(string? path = null)
        {
            path ??= DefaultPath() ?? FileName;
            File.WriteAllText(path, Generate());
            return path;
        }
    }
}
