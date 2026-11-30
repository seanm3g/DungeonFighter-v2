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
    /// <summary>One <c>IF</c> clause of a rule (see <see cref="CrossWireRule"/>).</summary>
    public sealed class RuleCondition
    {
        /// <summary><c>self</c> (hero value or store), <c>target</c> (target status or HP), <c>prefix</c> (enemy prefix tag),
        /// <c>weapon</c> (equipped weapon type), or the swing's action: <c>action</c> (name), <c>tag</c> (action tag),
        /// <c>class</c> (class-tagged action).</summary>
        public string Subject { get; init; } = "self";
        /// <summary>HP, STEP, SLOT, SLOTS, EXTRASLOTS, SPENT, LENGTH, ROLL, DISTINCT, TURN, HITSTREAK, STR, AGI, TEC, INT,
        /// or a store id (RAGE, focus, bleed…).</summary>
        public string Key { get; init; } = "";
        /// <summary>&gt;=, &lt;=, &gt;, &lt;, =; empty = "is up" (value &gt; 0) / prefix present.</summary>
        public string Op { get; init; } = "";
        public double Value { get; init; }
        /// <summary>NOT: the clause holds when its test fails (2026-11-28).</summary>
        public bool Not { get; set; }
        /// <summary>OR alternatives (2026-11-28): the clause holds when it or any alternative holds. OR binds tighter than
        /// AND: <c>IF A OR B AND C</c> = (A or B) and C.</summary>
        public List<RuleCondition>? Or { get; set; }
        /// <summary>Value-to-value comparison (2026-11-29): the right side is another value instead of a number:
        /// <c>self</c> (a self key or store, <c>IF STR&gt;AGI</c>, <c>IF harden&gt;=FULLEST</c>) or <c>target</c>
        /// (<c>IF HP&lt;TARGET HP</c>, <c>IF harden&gt;TARGET bleed</c>). Null = compare with <see cref="Value"/>.</summary>
        public string? RefSubject { get; init; }
        public string? RefKey { get; init; }

        /// <summary>True for ACTION / TAG / CLASS: the condition reads the hero's swing, so it only holds when one is known.</summary>
        public bool ReadsAction => Subject is "action" or "tag" or "class" || Or?.Any(o => o.ReadsAction) == true;
    }

    /// <summary>
    /// <c>PER</c> clause of a rule: the amount is multiplied by a count (divided by <see cref="Div"/>, whole steps when
    /// Div &gt; 1). Sources: <c>TARGET status</c> (stacks on the target), <c>SELF key</c> or a bare self key (<c>PER SLOTS</c>,
    /// <c>PER SPENT</c>, <c>PER RAGE</c>), <c>STAT STR</c> (effective attribute), <c>WORN tag</c> (equipped pieces of a class's
    /// materials / a material / an item tag), <c>TAGS tag</c> (strip actions with the tag), <c>QUALITY a|b</c> (equipped pieces
    /// with one of those quality prefixes).
    /// </summary>
    public sealed class RulePer
    {
        public string Kind { get; init; } = "self";
        public string Arg { get; init; } = "";
        public int Div { get; init; } = 1;
    }

    /// <summary>
    /// Rules: the item / skill effect language (Documentation/BUILD_SYSTEM_CONDENSED.md §5-6; cross-wires are its first
    /// family). Written as data on skill nodes (<c>crossWire</c>) and item prefixes (Effect <c>CROSSWIRE</c> or
    /// <c>RULE</c>, field <c>crossWire</c>; several rules separated by <c>;</c>; <c>{n}</c> = the prefix's rolled value).
    /// <code>WHEN[:arg] [EVERY n] [IF cond [AND cond]…] -> VERB what n[%] [FOR fight|dungeon]
    /// WHILE [IF cond [AND cond]…] -> STAT ±n[%] [PER TARGET status]
    /// WHILE [IF cond …] -> POTENCY status ±n%</code>
    /// Swing conditions (base item modifiers): <c>IF ACTION Name_With_Underscores</c>, <c>IF TAG tag</c>,
    /// <c>IF CLASS warrior</c>. POTENCY scales the damage of the hero's bleed / burn / poison / acid ticks on foes.
    /// <list type="bullet">
    /// <item>WHEN: any event token, hub (ONCASH:RAGE, ONBEAT, ONSTATUSAPPLY:bleed…) or combat (ONKILL, ONCONNECT,
    /// ONTAKEHIT…). EVERY n fires on every n-th match this fight.</item>
    /// <item>IF: <c>RAGE&gt;=3</c> (hero store), <c>HP&lt;50</c> (hero HP %), <c>STEP&gt;=2</c> (combo step),
    /// <c>SPENT&gt;=10</c> (event amount), <c>LENGTH&lt;0.7</c> (action length), <c>ROLL&gt;=15</c> (natural roll),
    /// <c>DISTINCT&gt;=4</c> (worn materials), <c>TURN&gt;=3</c>, <c>SLOT&gt;=3</c> (the swing's 1-based strip slot),
    /// <c>SLOTS&gt;=5</c> (strip length); <c>TARGET bleed</c> / <c>TARGET bleed&gt;=3</c> /
    /// <c>TARGET HP&lt;30</c>; <c>PREFIX undead</c> (enemy prefix tag).</item>
    /// <item>Triggered verbs: <c>MINT</c> (hero mint), <c>ADD</c> (hero resource: harden, fortify, focus, temphp % max
    /// HP), <c>APPLY</c> (target status), <c>HEAL n%</c> (of the event's damage; plain n = % max HP), <c>REFLECT n% | n</c>
    /// (% of damage taken, or flat damage, to the attacker),<c>BUFF stat n FOR fight|dungeon</c> (STR, AGI, TECH, INT, HIT, COMBO,
    /// CRIT, ACCURACY).</item>
    /// <item>Passive (WHILE) stats: <c>DAMAGE ±n%</c> (outgoing), <c>ARMOR ±n%</c>, <c>SPEED ±n%</c> (+ = faster),
    /// <c>HIT</c> / <c>COMBO</c> / <c>CRIT</c> ±n (roll bonuses). <c>PER TARGET status</c> multiplies by its stacks.</item>
    /// <item>Alias (skill family): <c>ONMISS -> COUNTAS ONTAKEHIT</c>: a combat event also counts as another for
    /// material mints, Listeners and rules (combat events only, one hop).</item>
    /// <item>Exemption (skill family): <c>WHILE [IF …] -> EXEMPT STREAK|COMBO</c>: misses don't reset the hit streak /
    /// don't end the combo.</item>
    /// <item>Threshold (skill family) needs no verb: <c>ONSTOREFULL:RAGE -> …</c>.</item>
    /// </list>
    /// </summary>
    public sealed class CrossWireRule
    {
        public string When { get; init; } = "";
        public int Every { get; init; }
        public List<RuleCondition> Conditions { get; init; } = new();
        /// <summary>First hero-store <c>&gt;=</c> condition (kept for callers that read it directly).</summary>
        public string? IfStore { get; init; }
        public int IfAtLeast { get; init; }
        /// <summary>First <c>TARGET status</c> condition.</summary>
        public string? IfTargetStatus { get; init; }
        public string Verb { get; init; } = "";
        /// <summary>Store, status or stat the verb acts on (empty for HEAL / REFLECT).</summary>
        public string Store { get; init; } = "";
        public double Amount { get; init; }
        public bool Percent { get; init; }
        /// <summary>BUFF scope: fight (default) or dungeon.</summary>
        public string Scope { get; init; } = "fight";
        /// <summary>Passive PER TARGET status: the value is multiplied by the target's stacks.</summary>
        public string? PerTargetStatus { get; init; }
        /// <summary>Any PER clause (TARGET status is mirrored in <see cref="PerTargetStatus"/>).</summary>
        public RulePer? Per { get; init; }
        /// <summary>CHANCE n%: the rule fires on that share of matches (0 = always).</summary>
        public double Chance { get; init; }
        /// <summary>ONCE: only the first match each fight fires.</summary>
        public bool Once { get; init; }
        /// <summary>ONCE PER turn | swing | fight | dungeon (2026-11-28): the span ONCE counts over (fight when not written).</summary>
        public string OncePer { get; set; } = "fight";
        /// <summary>COOLDOWN n (2026-11-28): after it fires, the rule waits n of its holder's turns.</summary>
        public int Cooldown { get; set; }
        /// <summary>LIMIT n (2026-11-28): the rule fires at most n times each fight.</summary>
        public int Limit { get; set; }
        /// <summary>APPLY ... ALL | RANDOM | LOWEST (2026-11-28): every living enemy in the room, a random one, or the one
        /// with the lowest HP %, instead of the current target.</summary>
        public string? TargetMode { get; set; }
        /// <summary>AFTER n (2026-11-29): the effect lands n of its holder's turns after the rule fires (conditions and gates
        /// are read when it fires; the fight's end drops what has not landed).</summary>
        public int After { get; set; }
        /// <summary>THEN (2026-11-29): a second effect that lands only when this one took effect (pay-then-do:
        /// <c>-> PAY 5 THEN APPLY bleed 2</c>, <c>IF RAGE>=3 -> SPEND RAGE 3 THEN GRANT DAMAGE 30% FOR rolls 1</c>).</summary>
        public CrossWireRule? Then { get; set; }
        /// <summary>NEXT: how many of your next rolls get the bonus (FOR n).</summary>
        public int Turns { get; init; } = 1;
        /// <summary>CASH payout (<c>DAMAGE</c>, <c>HEAL</c>, an attribute or a store id), from <c>INTO x</c>.</summary>
        public string Into { get; init; } = "DAMAGE";
        /// <summary>GRANT timing options (slot, delay, shape, every, perSlot, slotIf, untilMiss, ifTag, perTag) for roll / slot grants.</summary>
        public CadenceTiming? Timing { get; init; }
        /// <summary>NEXT: RAMP / DECAY shape over <see cref="Turns"/>.</summary>
        public string? Shape { get; init; }
        /// <summary>NEXT: the bonus waits for (and only counts down on) an action with this tag (IFTAG tag).</summary>
        public string? IfTag { get; init; }
        /// <summary>Skill rank × node power the amount was scaled by (1 for items).</summary>
        public double Scale { get; init; } = 1;
        public string Source { get; init; } = "";
        /// <summary>The rule text it was parsed from (EVERY counters key on it).</summary>
        public string Text { get; set; } = "";

        /// <summary>A card line written with no event (2026-11-27): reads as ONCONNECT, described as the card's plain effect.</summary>
        public bool Bare { get; set; }
        /// <summary>A material set's earn rule (owner kind Set): mints the set's currency by the set's own amount
        /// (pieces, feed material, charm, MINTBONUS) while 2+ pieces are worn. Built by <see cref="Combat.Rules.RuleBook"/>.</summary>
        public MaterialBuildData? SetBuild { get; init; }
        /// <summary>With <see cref="SetBuild"/>: a Listening prefix's mint (owned by the piece): <see cref="Amount"/> × the
        /// listener share of the set's mint, only while the set is formed.</summary>
        public bool Listener { get; init; }
        /// <summary>HEAL n HP: a flat heal (HEAL n alone is % of max HP).</summary>
        public bool Flat { get; init; }
        /// <summary>APPLY from an action card's trigger bundle: uses the card's status settings (<see cref="Combat.Rules.ActionRules"/>).</summary>
        public bool CardStatus { get; init; }

        /// <summary>A plain ONCONNECT line (no gates, conditions or PER): on a card, its CASH / DETONATE / RELEASE line of
        /// this shape is the card's verb (VerbPresets); other such lines fire like item rules.</summary>
        public bool IsPlainOnConnect =>
            When.Equals("ONCONNECT", StringComparison.OrdinalIgnoreCase) && Every == 0 && !Once && Chance == 0 && Conditions.Count == 0 && Per == null;
        /// <summary>A coded rule (verb CODE): its effect needs real code (conversion rows, hybrid accumulators and unique
        /// actions, per-rank pack mods; <see cref="Combat.Rules.SkillRules"/>). Resolves in owner order like any rule;
        /// returns true when it took effect.</summary>
        public Func<Character, CombatEvent?, bool>? Coded { get; init; }
        /// <summary>With <see cref="Coded"/>: its D6.12 phase (0 = gain, 1 = other).</summary>
        public int CodedPhase { get; init; } = 1;

        public bool IsPassive => When.Equals("WHILE", StringComparison.OrdinalIgnoreCase);

        /// <summary>Triggered verbs. SPEND store n|all takes from a store (raising ONCASH); NEXTROLL n makes your next natural
        /// roll that face (2026-11-18).</summary>
        public static readonly string[] TriggeredVerbs =
            { "ADD", "APPLY", "HEAL", "REFLECT", "BUFF", "NEXT", "SPEND", "NEXTROLL", "STRIP", "RETRIGGER", "PLAY", "CRITFACE", "SWING", "GRANT", "CASH", "DETONATE", "RELEASE", "AMPLIFY", "CHARGE", "RANK", "MUTE",
              // 2026-11-29: take a status or resource off the target (PURGE), take it for yourself (STEAL), move yours onto them (PASS).
              "PURGE", "STEAL", "PASS",
              // 2026-11-29: pay HP; take statuses off yourself (no ONCASH).
              "PAY", "CLEANSE",
              // 2026-11-29: what comes next in the dungeon; rewriting rules.
              "NEXTROOM", "SKIPROOM", "REWRITE", "SHUFFLE" };
        /// <summary>PURGE / STEAL / PASS: the store-moving verbs (2026-11-29).</summary>
        public static readonly string[] MoveVerbs = { "PURGE", "STEAL", "PASS" };
        /// <summary>STRIP / RETRIGGER operations (the strip vocabulary, 2026-11-19).</summary>
        public static readonly string[] StripOps =
            { "strip_jump", "strip_skip", "strip_repeat", "strip_loop", "strip_stop", "strip_random", "strip_shuffle", "strip_replace_next", "strip_disable" };
        public static readonly string[] RetriggerOps = { "retrigger_next", "retrigger_opener", "retrigger_finisher", "retrigger_slot", "retrigger_tag", "retrigger_play" };
        /// <summary>SWING: what this swing gains.</summary>
        public static readonly string[] SwingStats = { "DAMAGE", "SPEED", "AMP" };
        /// <summary>Passive verbs. ARMOR n% scales armor, ARMOR n (no %) adds flat armor. DROP who n% (a class tag or a
        /// material): that share of armor drops take that material. MINTBONUS who n: +n to each mint of that currency
        /// (a keyword, a material, or a class tag for its three materials).</summary>
        public static readonly string[] PassiveStats =
            { "DAMAGE", "ARMOR", "SPEED", "HIT", "COMBO", "CRIT", "POTENCY", "AMP", "MULTIHIT", "STR", "AGI", "TEC", "INT", "DROP", "MINTBONUS",
              // 2026-11-29: damage you take (TAKEN -20% = 20% less), max HP (MAXHP n = flat, n% = of your max HP).
              "TAKEN", "MAXHP",
              // 2026-11-29: loot (magic find, item level of drops).
              "FIND", "LOOTLEVEL",
              // 2026-11-29: strip slots past the level cap (longer chains).
              "STRIPSLOT" };
        /// <summary>Passive attribute stats (folded into the effective attribute getters).</summary>
        public static readonly string[] AttributeStats = { "STR", "AGI", "TEC", "INT" };
        /// <summary>What NEXT can grant on your next roll(s).</summary>
        public static readonly string[] NextStats =
            { "DAMAGE", "SPEED", "AMP", "MULTIHIT", "HIT", "COMBO", "CRIT", "ACCURACY", "STR", "AGI", "TEC", "TECH", "INT",
              "WEAPONDAMAGE", "WEAPONSPEED", "ADVANTAGE", "DISADVANTAGE" };
        /// <summary>Statuses POTENCY can scale (the hero's damage-over-time on foes).</summary>
        public static readonly string[] PotencyStatuses = { "bleed", "burn", "poison", "acid" };
        public static readonly string[] BuffStats = { "STR", "AGI", "TECH", "TEC", "INT", "HIT", "COMBO", "CRIT", "ACCURACY" };
        public static readonly string[] Exemptions = { "STREAK", "COMBO" };
        internal static readonly string[] SelfKeys =
            { "HP", "STEP", "SLOT", "SLOTS", "EXTRASLOTS", "SPENT", "LENGTH", "ROLL", "TOTAL", "SLOTSLEFT", "LASTROLL", "EXTRAHITS", "MISSINGHP", "DISTINCT", "TURN", "HITSTREAK", "FULLEST", "STR", "AGI", "TEC", "INT",
              // Wiring audit 2026-11-27: attributes, class investment and roll thresholds as values.
              "PRIMARY", "BARBARIAN", "WARRIOR", "ROGUE", "WIZARD", "HITAT", "COMBOAT", "CRITAT", "MARGIN",
              // 2026-11-28: charges on the rule's own owner (an item, node, set or card), from CHARGE.
              "CHARGES",
              // 2026-11-28: the event's amount (damage dealt / taken, HP healed, units), its share of max HP, and the hit number.
              "AMOUNT", "DEALT", "TAKEN", "AMOUNTPCT", "HIT",
              // 2026-11-29: your level; the dungeon (this room's number, rooms in it, rooms left, rooms cleared, its level).
              "LEVEL", "DEPTH", "ROOMS", "ROOMSLEFT", "CLEARED", "DLEVEL",
              // 2026-11-29: your max HP, your armor, your gear's magic find.
              "MAXHP", "ARMOR", "FIND",
              // 2026-11-29: fight tallies, the dungeon's kills, the event's leftovers, your muted owners.
              "HITS", "CRITS", "MISSES", "HITSTAKEN", "DEALTSUM", "TAKENSUM", "KILLS", "OVERKILL", "OVERHEAL", "OVERFLOW", "MUTED" };
        /// <summary>Verbs a target word (ALL / RANDOM / LOWEST) may follow (2026-11-29).</summary>
        public static readonly string[] TargetVerbs = { "APPLY", "DAMAGE", "PURGE", "STEAL", "PASS" };
        /// <summary>MUTE targets (2026-11-28): owner kinds, worn slots, the enemy's own lines (ENEMY), the room's (ROOM), ALL,
        /// or TAG:x (cards with the tag).</summary>
        public static readonly string[] MuteTargets = { "ITEMS", "SKILLS", "SETS", "CARDS", "WEAPON", "HEAD", "BODY", "LEGS", "FEET", "ENEMY", "ROOM", "DUNGEON", "ALL" };
        /// <summary>APPLY target words (2026-11-28).</summary>
        public static readonly string[] TargetModes = { "ALL", "RANDOM", "LOWEST" };
        /// <summary>AMPLIFY targets: an owner kind, a worn slot, SELF (the rule's own owner, from an event), or TAG:x (cards).</summary>
        public static readonly string[] AmplifyTargets = { "ITEMS", "SKILLS", "SETS", "CARDS", "WEAPON", "HEAD", "BODY", "LEGS", "FEET", "SELF" };

        /// <summary>True for a built-in self key (HP, SLOT, STR, MARGIN, ...).</summary>
        public static bool IsSelfKey(string? key) => key != null && SelfKeys.Contains(key.ToUpperInvariant());

        /// <summary>Self key prefix for a skill node's effective rank: <c>RANK:node_id</c> (worn RANK modifiers included).</summary>
        public const string RankKeyPrefix = "RANK:";
        /// <summary>Self key prefix for an event tally: <c>COUNT:ONTAKEHIT</c> = times that event fired for you this fight (2026-11-29).</summary>
        public const string CountKeyPrefix = "COUNT:";
        /// <summary>Events some parsed line reads a COUNT of (cards included): combat events are tallied for these.</summary>
        internal static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte> CountedEvents = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>SPEND's amount for "all".</summary>
        public const double SpendAllAmount = 1_000_000;
        private static readonly Regex Compare = new(@"^([A-Za-z_][A-Za-z0-9_:\-]*?)(>=|<=|>|<|=)(-?[0-9]+(?:\.[0-9]+)?)$", RegexOptions.Compiled);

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

        /// <summary>A copy with the amount multiplied by <paramref name="scale"/> (skill rank x node power).</summary>
        public CrossWireRule WithScale(double scale) => new()
        {
            When = When, Every = Every, Once = Once, Chance = Chance, Conditions = Conditions,
            IfStore = IfStore, IfAtLeast = IfAtLeast, IfTargetStatus = IfTargetStatus,
            Verb = Verb, Store = Store, Amount = Amount * scale, Percent = Percent, Scope = Scope,
            PerTargetStatus = PerTargetStatus, Per = Per, Turns = Turns, Shape = Shape, IfTag = IfTag, Flat = Flat, Timing = Timing, Into = Into,
            Source = Source, Text = Text, Scale = scale,
            OncePer = OncePer, Cooldown = Cooldown, Limit = Limit, TargetMode = TargetMode, After = After, Then = Then?.WithScale(scale)
        };

        /// <summary>
        /// GRANT stat n[%] [FOR swing | rolls [k] | slots [k] | fight | dungeon] [timing] [PER ...] (2026-11-23, card rules
        /// plan phase 1): one verb for every timed bonus. It parses onto the existing engines, so the older spellings behave
        /// exactly as before: FOR swing = SWING (this swing, card rules), FOR rolls k = NEXT (TURN grant on your next k rolls,
        /// the default span), FOR fight / dungeon = BUFF, FOR slots k = an ACTION grant on each of the next k strip slots
        /// (the card cadence deposit). Timing words for rolls / slots: RAMP | DECAY | CHARGE, IFTAG t, PERTAG t, SLOT x,
        /// DELAY n, EVERY n, PERSLOT, SLOTIF x, UNTILMISS.
        /// </summary>
        private static CrossWireRule? ParseGrant(string when, int every, bool once, double chance, List<RuleCondition> conds,
            string[] right, string source, string spec)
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
                : span == "swing" ? !SwingStats.Contains(stat) : !NextStats.Contains(stat))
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
            var firstStore = conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "self" && c.Op == ">=" && !SelfKeys.Contains(c.Key.ToUpperInvariant()));
            var firstTarget = conds.FirstOrDefault(c => !c.Not && c.Or == null && c.RefKey == null && c.Subject == "target" && !c.Key.Equals("HP", StringComparison.OrdinalIgnoreCase));
            return new CrossWireRule
            {
                When = when, Every = every, Once = once, Chance = chance, Conditions = conds,
                IfStore = firstStore?.Key, IfAtLeast = firstStore == null ? 0 : (int)firstStore.Value,
                IfTargetStatus = firstTarget?.Key,
                Verb = verb, Store = stat, Amount = amount, Percent = pct,
                Scope = span switch { "dungeon" => "dungeon", "slots" => "slots", "turns" => "turns", _ => "fight" },
                PerTargetStatus = per?.Kind == "target" ? per.Arg : null, Per = per,
                Turns = timed || span == "turns" ? count : 1, Shape = shape is "ramp" or "decay" ? shape : null, IfTag = ifTag, Timing = timing,
                Source = source, Text = spec.Trim()
            };
        }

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
                    if (!AttributeStats.Contains(arg))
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

        private static bool TryAmount(string raw, out double amount, out bool pct)
        {
            pct = raw.EndsWith('%');
            return double.TryParse(raw.TrimEnd('%').TrimStart('+'), NumberStyles.Float, CultureInfo.InvariantCulture, out amount);
        }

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
            if (head == "FOE" && i + 1 < t.Length)
            {
                // FOE key op n / FOE key op key: the other side's own values (2026-11-29).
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
            if (head is "TARGET" or "PREFIX" && i + 1 < t.Length)
            {
                string subject = head.ToLowerInvariant();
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

        private static readonly Regex RefCompare = new(@"^([A-Za-z_][A-Za-z0-9_:\-]*?)(>=|<=|>|<|=)([A-Za-z_][A-Za-z0-9_:\-]*)$", RegexOptions.Compiled);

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

        /// <summary>Self keys upper-case (TECH = TEC); status ids lower-case; mints keep their spelling (RAGE).</summary>
        private static string KeyOf(string raw)
        {
            string up = raw.ToUpperInvariant();
            if (up == "TECH")
                return "TEC";
            // RANK:node_id keeps the node id's spelling.
            if (up.StartsWith(RankKeyPrefix, StringComparison.Ordinal) && raw.Length > RankKeyPrefix.Length)
                return RankKeyPrefix + raw[RankKeyPrefix.Length..];
            // COUNT:event names its event canonically (COUNT:ON_TAKE_HIT = COUNT:ONTAKEHIT), and marks it counted.
            if (up.StartsWith(CountKeyPrefix, StringComparison.Ordinal) && raw.Length > CountKeyPrefix.Length)
            {
                string counted = TriggerEvents.TryGet(raw[CountKeyPrefix.Length..], out var cdef) ? cdef.Token : up[CountKeyPrefix.Length..];
                CountedEvents.TryAdd(counted, 0);
                return CountKeyPrefix + counted;
            }
            return SelfKeys.Contains(up) ? up : raw;
        }

        private static double Num(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public static class CrossWires
    {
        /// <summary>Cross-class cross-wire prefixes (rare).</summary>
        /// <summary>Saved items only: cross-wire prefixes were Effect CROSSWIRE until 2026-11-23; they are RULE rows now
        /// (<c>"Pool": "material"</c> in Modifications.json puts them in the material loot pool).</summary>
        public const string AffixEffect = "CROSSWIRE";
        /// <summary>General item rule prefixes (lifesteal, reflect, conditional damage, tilt…).</summary>
        public const string RuleEffect = "RULE";

        private static readonly Dictionary<string, CrossWireRule?> _parsed = new(StringComparer.Ordinal);
        private static readonly object _lock = new();
        private static readonly ConditionalWeakTable<Character, Dictionary<string, int>> _everyCounters = new();
        private static bool? _treesHavePassive;

        private static CrossWireRule? Cached(string spec, string source)
        {
            lock (_lock)
            {
                string key = source + "|" + spec;
                if (!_parsed.TryGetValue(key, out var rule))
                {
                    rule = CrossWireRule.Parse(spec, source);
                    _parsed[key] = rule;
                }
                return rule;
            }
        }

        private static readonly Dictionary<string, CrossWireRule?> _scaled = new(StringComparer.Ordinal);

        private static CrossWireRule? Scaled(string spec, string source, double scale)
        {
            if (Math.Abs(scale - 1.0) < 1e-9)
                return Cached(spec, source);
            lock (_lock)
            {
                string key = source + "|" + spec + "|" + scale.ToString("R", CultureInfo.InvariantCulture);
                if (!_scaled.TryGetValue(key, out var rule))
                {
                    rule = CrossWireRule.Parse(spec, source)?.WithScale(scale);
                    _scaled[key] = rule;
                }
                return rule;
            }
        }

        /// <summary>Rules carried by an item prefix (<c>;</c>-separated, <c>{n}</c> = rolled value).</summary>
        public static IEnumerable<CrossWireRule> RulesOf(Modification mod, string source)
        {
            if (string.IsNullOrWhiteSpace(mod.CrossWire)
                || !(AffixTemplates.Is(mod, AffixEffect) || AffixTemplates.Is(mod, RuleEffect)))
                yield break;
            string text = mod.CrossWire.Replace("{n}", RolledText(mod), StringComparison.Ordinal);
            foreach (string part in text.Split(';'))
            {
                var rule = Cached(part.Trim(), source);
                if (rule != null)
                    yield return rule;
            }
        }

        private static string RolledText(Modification mod)
        {
            double v = mod.RolledValue > 0 ? mod.RolledValue : mod.MinValue;
            return ((int)Math.Round(v, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Card text for a RULE / CROSSWIRE prefix with its rolled value: its rules, described.</summary>
        public static string? DescribeMod(Modification mod)
        {
            var rules = RulesOf(mod, mod.Name ?? "").ToList();
            return rules.Count == 0 ? null : string.Join("; ", rules.Select(RPGGame.UI.RuleText.Line));
        }

        /// <summary>Attribute points ONSTATUSAPPLY BUFF rules have granted (never reset; sim fight logs diff it).</summary>
        public static long StatusBuffPointsGranted { get; private set; }

        /// <summary>Learned skill nodes' rules (scaled by rank x power), with their node.</summary>
        public static IEnumerable<(SkillTreeNodeDefinition Node, CrossWireRule Rule)> LearnedNodeRules(Character hero)
        {
            foreach (var (node, rules) in LearnedNodeRuleGroups(hero))
                foreach (var rule in rules)
                    yield return (node, rule);
        }

        /// <summary>
        /// Each learned rule node with its rules in written order, amounts scaled by rank x power (worn RANK modifiers add to
        /// the rank; pass <paramref name="rankBonus"/> to use a bonus map being built).
        /// </summary>
        public static IEnumerable<(SkillTreeNodeDefinition Node, List<CrossWireRule> Rules)> LearnedNodeRuleGroups(Character hero,
            IReadOnlyDictionary<string, int>? rankBonus = null)
        {
            var trees = SkillTreeService.Trees;
            if (hero?.Progression == null || trees == null)
                yield break;
            var bonus = rankBonus ?? (hero is Enemy ? null : View(hero).RankBonus);
            foreach (var kv in hero.Progression.LearnedSkillRanks)
            {
                if (kv.Value <= 0)
                    continue;
                var node = trees.GetNode(kv.Key);
                if (node == null || string.IsNullOrWhiteSpace(node.CrossWire))
                    continue;
                // Ranked rule nodes: amounts scale by rank x node power (rank-1 nodes at power 1 stay as written).
                int rank = kv.Value + (bonus?.GetValueOrDefault(kv.Key) ?? 0);
                double scale = Math.Max(1, rank) * (node.Power > 0 ? node.Power : 1.0);
                var rules = new List<CrossWireRule>();
                foreach (string part in node.CrossWire.Split(';'))
                {
                    var rule = Scaled(part.Trim(), node.Name, scale);
                    if (rule != null)
                        rules.Add(rule);
                }
                if (rules.Count > 0)
                    yield return (node, rules);
            }
        }

        /// <summary>
        /// Action-card preview: learned nodes' passive DAMAGE (dmg) / SPEED (spd) / AMP (amp) / MULTIHIT (multihit) rules that
        /// hold for <paramref name="action"/> right now, one entry per node and stat.
        /// </summary>
        public static List<(string Source, string Stat, double Value)> NodeCardBonuses(Character hero, Action action)
        {
            var list = new List<(string, string, double)>();
            var target = HeroEventHub.CurrentTarget(hero);
            foreach (var (node, rule) in LearnedNodeRules(hero))
            {
                if (!rule.IsPassive)
                    continue;
                string? stat = rule.Verb switch
                {
                    "DAMAGE" => "dmg", "SPEED" => "spd", "AMP" => "amp", "MULTIHIT" => "multihit", _ => null
                };
                if (stat == null || !ConditionsHold(hero, target, rule, action: action))
                    continue;
                double v = rule.Amount * (rule.Per == null ? 1 : PerValue(hero, target, rule.Per, action: action));
                if (v > 0)
                    list.Add((node.Name, stat, v));
            }
            return list;
        }

        /// <summary>Active rules in owner order (D6.12): worn items Weapon to Feet, then learned skill nodes in tree order.</summary>
        public static List<CrossWireRule> Active(Character hero) => Collect(hero, includeNodes: true);

        /// <summary>Active rules from the hero's cached <see cref="Combat.Rules.RuleBook"/> (skill nodes left out when
        /// <paramref name="includeNodes"/> is false).</summary>
        private static List<CrossWireRule> Collect(Character hero, bool includeNodes) =>
            Combat.Rules.RuleBook.For(hero)
                .Where(e => e.Owner.Kind != Combat.Rules.RuleOwnerKind.Set && e.Rule.Coded == null
                    && (includeNodes || e.Owner.Kind != Combat.Rules.RuleOwnerKind.Skill))
                .Select(e => e.Rule)
                .ToList();

        // ------------------------------------------------------------------ triggered rules

        // ------------------------------------------------------------------ owners in flight (2026-11-28)

        /// <summary>The owner of the rule being fired / evaluated (AMPLIFY SELF, CHARGE, CHARGES).</summary>
        [ThreadStatic] private static RuleOwner? _firingOwner;
        /// <summary>A card's rules set this while they fire (cards are not in the rule book).</summary>
        [ThreadStatic] internal static string? CardOwnerKey;
        [ThreadStatic] private static int _ampDepth;

        private static readonly ConditionalWeakTable<Character, Dictionary<string, int>> _fightRanks = new(), _dungeonRanks = new();
        private static readonly ConditionalWeakTable<Character, Dictionary<string, double>> _fightAmp = new(), _dungeonAmp = new();
        private static readonly ConditionalWeakTable<Character, Dictionary<string, int>> _fightCharges = new(), _dungeonCharges = new();

        private static Dictionary<string, T> Table<T>(ConditionalWeakTable<Character, Dictionary<string, T>> t, Character hero) =>
            t.GetValue(hero, _ => new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase));

        /// <summary>Stable key of a rule owner: ITEM#n (the worn piece), NODE:id, SET:name, CARD:name.</summary>
        public static string? OwnerKey(RuleOwner? owner) => owner == null ? null : owner.Kind switch
        {
            RuleOwnerKind.Item => owner.Item != null ? "ITEM#" + RuntimeHelpers.GetHashCode(owner.Item) : "ITEM:" + owner.Name,
            RuleOwnerKind.Skill => "NODE:" + (owner.Node?.Id ?? owner.Name),
            RuleOwnerKind.Set => "SET:" + owner.Name,
            RuleOwnerKind.Action => "CARD:" + owner.Name,
            _ => owner.Kind + ":" + owner.Name
        };

        private static string? CurrentOwnerKey() => CardOwnerKey ?? OwnerKey(_firingOwner);

        /// <summary>What an AMPLIFY can name to reach this owner.</summary>
        internal static HashSet<string> TargetsOf(Character hero, RuleOwner owner)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ALL" };
            if (OwnerKey(owner) is { } key)
                set.Add(key);
            switch (owner.Kind)
            {
                case RuleOwnerKind.Item:
                    set.Add("ITEMS");
                    var eq = hero.Equipment;
                    if (owner.Item != null)
                    {
                        if (ReferenceEquals(owner.Item, eq.Weapon)) set.Add("WEAPON");
                        if (ReferenceEquals(owner.Item, eq.Head)) set.Add("HEAD");
                        if (ReferenceEquals(owner.Item, eq.Body)) set.Add("BODY");
                        if (ReferenceEquals(owner.Item, eq.Legs)) set.Add("LEGS");
                        if (ReferenceEquals(owner.Item, eq.Feet)) set.Add("FEET");
                    }
                    break;
                case RuleOwnerKind.Skill: set.Add("SKILLS"); break;
                case RuleOwnerKind.Set: set.Add("SETS"); break;
                case RuleOwnerKind.Action: set.Add("CARDS"); break;
                case RuleOwnerKind.Enemy: set.Add("ENEMY"); break;
                case RuleOwnerKind.Room: set.Add("ROOM"); break;
                case RuleOwnerKind.Dungeon: set.Add("DUNGEON"); break;
            }
            return set;
        }

        internal static HashSet<string> TargetsOfCard(Action card)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ALL", "CARDS", "CARD:" + card.Name };
            foreach (string tag in card.Tags ?? new List<string>())
                set.Add("TAG:" + tag.ToLowerInvariant());
            return set;
        }

        /// <summary>Multiplier AMPLIFY lines give the rules of <paramref name="owner"/> (1 = none).</summary>
        public static double AmplifyFor(Character hero, RuleOwner? owner) =>
            owner == null ? 1.0 : Amplify(hero, TargetsOf(hero, owner));

        /// <summary>Multiplier AMPLIFY lines give a card's own rules.</summary>
        public static double AmplifyForCard(Character hero, Action card) => Amplify(hero, TargetsOfCard(card));

        private static double Amplify(Character hero, HashSet<string> targets)
        {
            if (hero is Enemy || _ampDepth > 0)
                return 1.0;
            _ampDepth++;
            try
            {
                double pct = 0;
                Actor? target = null;
                foreach (var e in RuleBook.For(hero))
                {
                    var r = e.Rule;
                    if (r.Verb != "AMPLIFY" || !r.IsPassive || !targets.Contains(r.Store))
                        continue;
                    target ??= HeroEventHub.CurrentTarget(hero);
                    if (!ConditionsHold(hero, target, r))
                        continue;
                    pct += r.Amount * (r.Per == null ? 1.0 : PerValue(hero, target, r.Per));
                }
                foreach (var table in new[] { _fightAmp, _dungeonAmp })
                    if (table.TryGetValue(hero, out var temp))
                        foreach (var kv in temp)
                            if (targets.Contains(kv.Key))
                                pct += kv.Value;
                return Math.Max(0, 1 + pct / 100.0);
            }
            finally
            {
                _ampDepth--;
            }
        }

        /// <summary>AMPLIFY ... FOR fight|dungeon from an event.</summary>
        public static void AddTempAmplify(Character hero, string key, double pct, string? scope)
        {
            var t = Table(scope == "dungeon" ? _dungeonAmp : _fightAmp, hero);
            t[key] = t.GetValueOrDefault(key) + pct;
        }

        /// <summary>CHARGE n from an event: charges on <paramref name="key"/> (an owner).</summary>
        public static void AddCharges(Character hero, string key, int n, string? scope)
        {
            var t = Table(scope == "dungeon" ? _dungeonCharges : _fightCharges, hero);
            t[key] = Math.Max(0, t.GetValueOrDefault(key) + n);
        }

        /// <summary>Charges on an owner (fight + dungeon).</summary>
        public static int ChargesOf(Character hero, string? key)
        {
            if (key == null)
                return 0;
            int n = 0;
            foreach (var table in new[] { _fightCharges, _dungeonCharges })
                if (table.TryGetValue(hero, out var t))
                    n += t.GetValueOrDefault(key);
            return n;
        }

        /// <summary>RANK node n FOR fight|dungeon from an event: a temporary rank (rebuilds the rule book).</summary>
        public static void AddTempRank(Character hero, string node, int n, string? scope)
        {
            if (n == 0 || string.IsNullOrWhiteSpace(node))
                return;
            var t = Table(scope == "dungeon" ? _dungeonRanks : _fightRanks, hero);
            t[node] = t.GetValueOrDefault(node) + n;
            RuleBook.Invalidate(hero);
        }

        private static int TempRank(Character hero, string node)
        {
            int n = 0;
            foreach (var table in new[] { _fightRanks, _dungeonRanks })
                if (table.TryGetValue(hero, out var t))
                    n += t.GetValueOrDefault(node);
            return n;
        }

        /// <summary>Dungeon end: dungeon-long ranks, amplifies and charges end.</summary>
        public static void ClearDungeonRuleState(Character? hero)
        {
            if (hero == null)
                return;
            _dungeonRanks.Remove(hero);
            _dungeonAmp.Remove(hero);
            _dungeonCharges.Remove(hero);
            _dungeonOnce.Remove(hero);
            Mutes.ResetDungeon(hero);
            MaxHpBonus.ResetDungeon(hero);
            Rewrites.ResetDungeon(hero);
            Tallies.ResetDungeon(hero);
            RuleBook.Invalidate(hero);
        }

        private static bool FireOwned(Character hero, RuleEntry entry, int amount, CombatEvent? evt, bool takeHit = false)
        {
            var previous = _firingOwner;
            _firingOwner = entry.Owner;
            try
            {
                return Fire(hero, entry.Rule, amount, evt, takeHit);
            }
            finally
            {
                _firingOwner = previous;
            }
        }

        /// <summary>Hub events (ONCASH, ONBEAT, ONSTATUSAPPLY, ONSTOREFULL, ONSELFCOST, ONENEMYACT).</summary>
        public static void OnHub(Character hero, string token, string? arg, int amount)
        {
            Tallies.Count(hero, CrossWireRule.CountKeyPrefix + token);
            string name = arg == null ? token : token + ":" + arg;
            var matched = RuleBook.For(hero).Where(e => !e.Rule.IsPassive && HeroEventHub.Matches(e.Rule.When, token, arg)).ToList();
            foreach (var entry in RuleEngine.InOrder(matched))
                if (FireOwned(hero, entry, amount, null))
                    RuleEngine.Record(hero, entry, name);
        }

        /// <summary>Combat-pipeline events, matched with the minting path's WHEN check.</summary>
        /// <param name="whenMatches">Already gated for take-hit vs own events, aliases included (MaterialSetController).</param>
        /// <returns>True when a material set or a Listening piece minted.</returns>
        internal static bool OnCombatEvent(Character hero, Func<string, bool> whenMatches, bool takeHitOnly, CombatEvent? evt = null)
        {
            // LASTROLL: the natural roll of the hero's latest own swing (hit or miss), read until the next one.
            if (!takeHitOnly && evt != null && ReferenceEquals(evt.Source, hero)
                && evt.Type is CombatEventType.ActionHit or CombatEventType.ActionMiss or CombatEventType.ActionCritical)
                _lastRolls.GetOrCreateValue(hero).Value = Math.Max(0, evt.NaturalRollValue);
            // COUNT:event tallies (2026-11-29): the events some parsed line counts (gear, skills or cards).
            if (!CrossWireRule.CountedEvents.IsEmpty)
                foreach (string token in CrossWireRule.CountedEvents.Keys)
                    if (TriggerEvents.TryGet(token, out var cdef) && cdef.Emitted && whenMatches(token))
                        Tallies.Count(hero, CrossWireRule.CountKeyPrefix + token);
            // Fight tallies (2026-11-29).
            if (!takeHitOnly && evt != null && ReferenceEquals(evt.Source, hero))
            {
                // A crit is published as an ActionHit with IsCritical (nothing raises ActionCritical).
                if (evt.Type == CombatEventType.ActionCritical
                    || (evt.Type == CombatEventType.ActionHit && evt.IsCritical && !evt.IsMiss))
                    Tallies.Count(hero, "CRITS");
                else if (evt.Type == CombatEventType.ActionMiss)
                    Tallies.Count(hero, "MISSES");
            }
            var matched = new List<RuleEntry>();
            foreach (var entry in RuleBook.For(hero))
            {
                var rule = entry.Rule;
                if (rule.IsPassive || rule.Verb == "COUNTAS" || !TriggerEvents.TryGet(rule.When, out var def) || !def.Emitted)
                    continue;
                if (whenMatches(rule.When))
                    matched.Add(entry);
            }
            string name = evt?.Type.ToString() ?? "event";
            bool setMinted = false;
            using var context = WithEvent(evt?.Damage ?? 0, takeHitOnly ? "taken" : evt != null && ReferenceEquals(evt.Source, hero) ? "dealt" : null);
            foreach (var entry in RuleEngine.InOrder(matched, takeHitOnly ? null : evt?.Action, hero))
                if (FireOwned(hero, entry, evt?.Damage ?? 0, evt, takeHitOnly))
                {
                    RuleEngine.Record(hero, entry, name);
                    setMinted |= entry.Rule.SetBuild != null;
                }
            return setMinted;
        }

        /// <summary>New fight: EVERY counters restart.</summary>
        public static void ResetFight(Character? hero)
        {
            ActionRules.ResetHistory(hero);
            if (hero == null)
                return;
            // The strip's card rules parse now, so the events they COUNT are tallied from the first beat.
            foreach (var card in ActionUtilities.GetComboActions(hero))
                _ = ActionRules.For(card);
            _fightAmp.Remove(hero);
            _fightCharges.Remove(hero);
            if (_fightRanks.TryGetValue(hero, out var fr) && fr.Count > 0)
            {
                _fightRanks.Remove(hero);
                RuleBook.Invalidate(hero);
            }
            _everyCounters.Remove(hero);
            _lastRolls.Remove(hero);
            Stores.ResetFightCounters(hero);
            Mutes.ResetFight(hero);
            DelayedRules.ResetFight(hero);
            MaxHpBonus.ResetFight(hero);
            Rewrites.ResetFight(hero);
            Tallies.ResetFight(hero);
            RPGGame.Combat.StatusGuard.ResetFight(hero);
        }

        private static readonly ConditionalWeakTable<Character, StrongBox<int>> _lastRolls = new();
        /// <summary>ONCE PER dungeon marks (cleared at dungeon end).</summary>
        private static readonly ConditionalWeakTable<Character, Dictionary<string, int>> _dungeonOnce = new();

        /// <summary>Natural roll of the hero's latest own swing this fight (0 before the first).</summary>
        public static int LastRoll(Character hero) => _lastRolls.TryGetValue(hero, out var box) ? box.Value : 0;

        /// <summary>Hits past the first on <paramref name="action"/> (its multi-hit count, banked and gear multi-hit).</summary>
        public static int ExtraHits(Character hero, Action? action) =>
            action == null
                ? 0
                : Math.Max(0, action.Advanced.MultiHitCount - 1) + (int)hero.Effects.ConsumedMultiHitMod
                    + ActionUtilities.GetGearMultiHitBonus(hero, action);

        /// <summary>
        /// A triggered rule's gates: EVERY n (counts this rule's matches this fight), ONCE (first each fight), CHANCE n%.
        /// Shared by item / skill rules and card rules (2026-11-27). Counting happens here, so call it once per match.
        /// </summary>
        internal static bool PassesGates(Character hero, CrossWireRule rule)
        {
            if (rule.Every > 1)
            {
                var counters = _everyCounters.GetOrCreateValue(hero);
                int seen = counters.GetValueOrDefault(rule.Source + "|" + rule.Text) + 1;
                counters[rule.Source + "|" + rule.Text] = seen;
                if (seen % rule.Every != 0)
                    return false;
            }
            // 2026-11-28: ONCE PER turn | swing | dungeon, COOLDOWN n (own turns), LIMIT n (per fight). Checked here,
            // recorded once the rule passes its chance.
            bool spanOnce = rule.Once && rule.OncePer != "fight";
            if (spanOnce || rule.Cooldown > 0 || rule.Limit > 0)
            {
                var counters = _everyCounters.GetOrCreateValue(hero);
                string gk = rule.Source + "|" + rule.Text;
                int turn = HeroEventHub.FightTurns(hero);
                int swing = ActionRules.SwingNumber(hero);
                var dungeon = spanOnce && rule.OncePer == "dungeon" ? _dungeonOnce.GetOrCreateValue(hero) : null;
                int spanMark = rule.OncePer switch { "turn" => turn + 1, "swing" => swing + 1, _ => 1 };
                if (spanOnce && (dungeon ?? counters).GetValueOrDefault("once" + rule.OncePer + "|" + gk) == spanMark)
                    return false;
                int lastFire = counters.GetValueOrDefault("cd|" + gk);
                if (rule.Cooldown > 0 && lastFire > 0 && turn - (lastFire - 1) < rule.Cooldown)
                    return false;
                if (rule.Limit > 0 && counters.GetValueOrDefault("lim|" + gk) >= rule.Limit)
                    return false;
                if (rule.Chance > 0 && rule.Chance < 1 && RandomUtility.NextDouble() >= rule.Chance)
                    return false;
                if (spanOnce)
                    (dungeon ?? counters)["once" + rule.OncePer + "|" + gk] = spanMark;
                if (rule.Cooldown > 0)
                    counters["cd|" + gk] = turn + 1;
                if (rule.Limit > 0)
                    counters["lim|" + gk] = counters.GetValueOrDefault("lim|" + gk) + 1;
                return true;
            }
            if (rule.Once)
            {
                var counters = _everyCounters.GetOrCreateValue(hero);
                string key = "once|" + rule.Source + "|" + rule.Text;
                if (counters.GetValueOrDefault(key) > 0)
                    return false;
                counters[key] = 1;
            }
            return !(rule.Chance > 0 && rule.Chance < 1 && RandomUtility.NextDouble() >= rule.Chance);
        }

        /// <returns>True when the rule resolved (its gates passed and it took effect).</returns>
        private static bool Fire(Character hero, CrossWireRule rule, int eventAmount, CombatEvent? evt, bool takeHit = false)
        {
            bool saved = DelayedRules.JustQueued;
            DelayedRules.JustQueued = false;
            bool ok = FireCore(hero, rule, eventAmount, evt, takeHit);
            bool queued = DelayedRules.JustQueued;
            DelayedRules.JustQueued = saved;
            // THEN (2026-11-29): the second effect lands when the first took effect (a delayed first one carries it along).
            if (ok && !queued && rule.Then != null)
                Fire(hero, rule.Then, eventAmount, evt, takeHit);
            return ok;
        }

        private static bool FireCore(Character hero, CrossWireRule rule, int eventAmount, CombatEvent? evt, bool takeHit = false)
        {
            if (rule.Verb == "COUNTAS")
                return false;
            if (rule.Coded != null)
                return rule.Coded(hero, evt);
            if (rule.SetBuild != null)
                return FireSetEarn(hero, rule, rule.SetBuild, evt);
            var target = takeHit ? evt?.Source ?? HeroEventHub.CurrentTarget(hero) : evt?.Target ?? HeroEventHub.CurrentTarget(hero);
            if (ReferenceEquals(target, hero))
                target = HeroEventHub.CurrentTarget(hero);
            if (!DelayedRules.TakeReplay(rule))
            {
                if (!ConditionsHold(hero, target, rule, eventAmount, evt))
                    return false;
                if (!PassesGates(hero, rule))
                    return false;
                // AFTER n (2026-11-29): the effect lands n of the holder's turns from now.
                if (rule.After > 0)
                {
                    var owner = _firingOwner;
                    DelayedRules.Queue(hero, rule, () =>
                    {
                        var previous = _firingOwner;
                        _firingOwner = owner;
                        try
                        {
                            using var context = WithEvent(eventAmount, null);
                            return Fire(hero, rule, eventAmount, evt, takeHit);
                        }
                        finally
                        {
                            _firingOwner = previous;
                        }
                    });
                    return true;
                }
            }

            // SPEND and NEXTROLL read their written number (no rank scaling, PER or crit amplification).
            double written = rule.Scale > 0 ? rule.Amount / rule.Scale : rule.Amount;
            if (rule.Verb == "NEXTROLL")
            {
                CombatTriggerContext.SetPendingReplaceRollFace(hero, (int)Math.Round(written));
                return true;
            }
            // 2026-11-28: ranks, amplifies and charges from events.
            if (rule.Verb == "RANK")
            {
                AddTempRank(hero, rule.Store, (int)Math.Round(written), rule.Scope);
                return true;
            }
            if (rule.Verb == "AMPLIFY")
            {
                string? key = rule.Store == "SELF" ? CurrentOwnerKey() : rule.Store;
                if (key == null)
                    return false;
                AddTempAmplify(hero, key, written, rule.Scope);
                return true;
            }
            if (rule.Verb == "CHARGE")
            {
                string? key = CurrentOwnerKey();
                if (key == null)
                    return false;
                AddCharges(hero, key, (int)Math.Round(written), rule.Scope);
                return true;
            }
            if (rule.Verb is "STRIP" or "RETRIGGER" or "CRITFACE")
            {
                var log = new List<string>();
                return rule.Verb switch
                {
                    "STRIP" => ActionRules.Strip(hero, evt?.Action, rule, log),
                    "RETRIGGER" => ActionRules.Retrigger(hero, evt?.Action, rule, log),
                    _ => ActionRules.CritFace(hero, (int)Math.Round(written), true, log)
                };
            }
            if (rule.Verb == "MUTE")
            {
                // The other side's rules of that owner stop for the fight (or the dungeon).
                if (target is not Character muted || ReferenceEquals(muted, hero))
                    return false;
                ApplyMute(hero, muted, rule);
                return true;
            }
            if (rule.Verb is "IMMUNE" or "PAY" or "CLEANSE")
                return FireSelfVerb(hero, rule);
            // Enemies (2026-11-28): SWING / GRANT land on their own next swing or the fight (EnemyBonuses).
            if (hero is Enemy granting && rule.Verb is "SWING" or "NEXT" or "BUFF")
            {
                double per = rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per, eventAmount, evt, evt?.Action);
                double grant = rule.Amount * per;
                bool granted = EnemyBonuses.Grant(granting, rule.Store, grant, nextSwing: rule.Verb != "BUFF", dungeon: rule.Scope == "dungeon");
                if (granted && rule.Scope == "turns")
                    DelayedRules.QueueAction(granting, rule.Turns, () => EnemyBonuses.Grant(granting, rule.Store, -grant, nextSwing: false));
                return granted;
            }
            // Wiring audit 2026-11-27: every owner can use the card verbs.
            if (rule.Verb == "SWING")
                return false; // item / skill SWING lines run before damage with the card's (ActionRules.DispatchOwnedSwing)
            if (rule.Verb is "CASH" or "DETONATE")
                return VerbPresets.CashFromRule(hero, target, rule) > 0;
            if (rule.Verb == "RELEASE")
            {
                VerbPresets.QueueRelease(hero, rule.Amount);
                return true;
            }
            if (rule.Verb == "SPEND")
            {
                int max = written >= CrossWireRule.SpendAllAmount ? int.MaxValue : (int)Math.Round(written);
                int spent = Stores.Spend(hero, rule.Store, max);
                if (spent > 0)
                    HeroEventHub.OnCash(hero, rule.Store, spent);
                return spent > 0;
            }
            if (rule.Verb is "PURGE" or "STEAL" or "PASS")
                return MoveStore(hero, target, rule, AmplifyFor(hero, _firingOwner));
            if (rule.Verb is "REWRITE" or "SHUFFLE" or "NEXTROOM" or "SKIPROOM")
                return FireMeta(hero, target, rule);

            double perFactor = rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per, eventAmount, evt, evt?.Action);
            if (perFactor <= 0)
                return false;
            double amount = rule.Amount * perFactor;
            // Q7 (D2.5): inside the hero's crit, rule amounts are amplified, except those already read off the crit's
            // damage (HEAL n% of the hit, REFLECT).
            if (!((rule.Verb is "REFLECT" or "DAMAGE" && rule.Percent) || (rule.Verb == "HEAL" && rule.Percent)))
                amount *= CritAmplifier.For(hero);
            // AMPLIFY lines on this rule's owner (2026-11-28).
            amount *= AmplifyFor(hero, _firingOwner);

            switch (rule.Verb)
            {
                case "HEAL" when rule.Flat:
                {
                    int hp = RoundUnits(amount); // already crit-amplified above
                    if (hp <= 0 || hero.CurrentHealth <= 0)
                        return false;
                    hero.Heal(hp);
                    return true;
                }
                case "HEAL":
                {
                    int hp = rule.Percent
                        ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9)
                        : Math.Max(1, (int)Math.Round(hero.GetEffectiveMaxHealth() * amount / 100.0));
                    if (hp <= 0 || hero.CurrentHealth <= 0)
                        return false;
                    hero.Heal(hp);
                    return true;
                }
                case "REFLECT":
                {
                    int dmg = rule.Flat
                        ? RoundUnits(amount) // already crit-amplified above
                        : (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9);
                    if (dmg <= 0 || target == null || ReferenceEquals(target, hero))
                        return false;
                    ActionUtilities.ApplyDamage(target, dmg);
                    return true;
                }
                case "DAMAGE":
                {
                    int dmg = rule.Percent ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9) : RoundUnits(amount);
                    return DealDamage(hero, target, rule, dmg);
                }
                case "BUFF" when rule.Store == "MAXHP":
                    return MaxHpBonus.Grant(hero, amount, rule.Percent, rule.Scope);
                case "NEXT" when rule.Scope == "slots":
                    return DepositSlots(hero, rule, amount, evt);
                case "NEXT":
                    QueueNext(hero, rule, amount);
                    return amount != 0;
                case "BUFF":
                {
                    string stat = NextBonusType(rule.Store); // TEC -> TECH; GRANT ... FOR fight also takes DAMAGE, SPEED, ...
                    // Attributes and roll bands are whole points; percent grants (DAMAGE_MOD, SPEED_MOD, ...) keep fractions.
                    double n = stat.EndsWith("_MOD", StringComparison.Ordinal) ? amount : Math.Round(amount);
                    if (n == 0)
                        return false;
                    if (rule.When.StartsWith("ONSTATUSAPPLY", StringComparison.OrdinalIgnoreCase)
                        && stat is "STR" or "AGI" or "TECH" or "INT")
                        StatusBuffPointsGranted += (int)n;
                    var bonus = new[] { new ActionAttackBonusItem { Type = stat, Value = n } };
                    if (rule.Scope == "dungeon")
                        hero.DungeonCadenceBuffs.MergeAdditively(bonus);
                    else
                        hero.FightCadenceBuffs.MergeAdditively(bonus);
                    // GRANT ... FOR turns n (2026-11-29): taken back after n of your turns.
                    if (rule.Scope == "turns")
                        DelayedRules.QueueAction(hero, rule.Turns,
                            () => hero.FightCadenceBuffs.MergeAdditively(new[] { new ActionAttackBonusItem { Type = stat, Value = -n } }));
                    // An attribute rising raises ONGAIN:<attribute> (2026-11-28).
                    if (stat is "STR" or "AGI" or "TECH" or "INT" && n > 0)
                        HeroEventHub.OnGain(hero, stat == "TECH" ? "TEC" : stat, (int)n);
                    return true;
                }
            }

            int units = rule.Percent
                ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9)
                : RoundUnits(amount);
            if (units <= 0)
                return false;
            switch (rule.Verb)
            {
                case "ADD" when MaterialBuildsLoader.FindByKeyword(rule.Store.ToUpperInvariant()) != null:
                    MaterialSetController.MintKeyword(hero, rule.Store.ToUpperInvariant(), units, $"{rule.Source} · rule");
                    return true;
                case "ADD":
                    if (rule.Store.Equals("temphp", StringComparison.OrdinalIgnoreCase))
                        units = Math.Max(1, (int)Math.Round(hero.GetEffectiveMaxHealth() * units / 100.0)); // temp HP is % max HP
                    return Stores.Add(hero, rule.Store, units) > 0;
                case "APPLY":
                {
                    if (target == null)
                        return false;
                    bool any = false;
                    foreach (var t in RuleTargets.Resolve(hero, target, rule.TargetMode))
                    {
                        ApplyToTarget(t, rule.Store.ToLowerInvariant(), units);
                        HeroEventHub.OnRuleApplied(hero, t, rule.Store.ToLowerInvariant(), units);
                        any = true;
                    }
                    return any;
                }
            }
            return false;
        }

        /// <summary>A set's earn rule: the set's mint amount while 2+ pieces are worn (no crit amplification, as before).</summary>
        private static bool FireSetEarn(Character hero, CrossWireRule rule, MaterialBuildData build, CombatEvent? evt)
        {
            if (MaterialSetController.CountEquipped(hero, build.Material) < MaterialBuildData.StackUnlockCount)
                return false;
            int amount = MaterialSetController.ComputeMintPerTrigger(hero, build, includeMintBonus: false);
            if (amount <= 0)
                return false;
            double setAmp = AmplifyFor(hero, _firingOwner);
            if (Math.Abs(setAmp - 1) > 1e-9)
                amount = Math.Max(1, (int)Math.Round(amount * setAmp));
            if (rule.Listener)
            {
                double share = GameConfiguration.Instance.Combat.ListenerMintShare;
                int listened = Math.Max(1, (int)Math.Round(amount * share * Math.Max(1.0, rule.Amount)));
                string label = TriggerEvents.Label(rule.When) ?? rule.When;
                MaterialSetController.MintKeyword(hero, build.Keyword, listened, $"{rule.Source} · Listening: {label}");
                return true;
            }
            string whenLabel = MaterialBuildData.FormatWhenLabel(build.Synthesis);
            string? actionName = evt?.Action?.Name;
            string cause = string.IsNullOrWhiteSpace(actionName) || actionName == "MaterialSynth"
                ? whenLabel
                : $"{actionName} · {whenLabel}";
            MaterialSetController.MintKeyword(hero, build.Keyword, amount, cause);
            return true;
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
                _ => op
            };
        }

        /// <summary>Whole units from a scaled amount: the fraction is a chance for one more (0.5 = half the time).</summary>
        private static int RoundUnits(double amount)
        {
            if (amount <= 0)
                return 0;
            int whole = (int)Math.Floor(amount + 1e-9);
            double frac = amount - whole;
            if (frac > 1e-6 && RandomUtility.NextDouble() < frac)
                whole++;
            return whole;
        }

        /// <summary>Card / cadence bonus type for a NEXT stat.</summary>
        internal static string NextBonusType(string stat) => stat.ToUpperInvariant() switch
        {
            "DAMAGE" => "DAMAGE_MOD",
            "SPEED" => "SPEED_MOD",
            "AMP" => "AMP_MOD",
            "MULTIHIT" => "MULTIHIT_MOD",
            "WEAPONDAMAGE" => "WEAPON_DAMAGE",
            "WEAPONSPEED" => "WEAPON_SPEED",
            "TEC" or "TECH" => "TECH",
            var s => s
        };

        /// <summary>+<paramref name="percent"/>% damage on the hero's next roll (item / skill CASH damage payout).</summary>
        internal static void QueueNextDamage(Character hero, double percent) =>
            QueueNext(hero, new CrossWireRule { Verb = "NEXT", Store = "DAMAGE", Amount = percent, Percent = true, Turns = 1 }, percent);

        /// <summary>NEXT: a TURN grant on the hero's next roll(s), with optional RAMP / DECAY shape and IFTAG wait.</summary>
        private static void QueueNext(Character hero, CrossWireRule rule, double amount)
        {
            if (amount == 0)
                return;
            int turns = Math.Max(1, rule.Turns);
            CadenceTiming? timing = CadenceTiming.CloneOrNull(rule.Timing);
            if (timing == null && (rule.Shape != null || rule.IfTag != null))
                timing = new CadenceTiming { Shape = rule.Shape, IfTag = rule.IfTag };
            hero.Effects.TurnBonuses.Add(new ActionAttackBonusGroup
            {
                Keyword = CadenceKeywords.Turn,
                CadenceType = CadenceKeywords.Turn,
                Count = turns,
                Total = turns,
                Timing = timing,
                Bonuses = new List<ActionAttackBonusItem> { new() { Type = NextBonusType(rule.Store), Value = amount } }
            });
        }

        /// <summary>
        /// GRANT ... FOR slots k: an ACTION grant placed like a card's cadence bundle (each of the next k strip slots, or as
        /// its timing says), from the slot of the card being swung. No card on the strip = nothing to place.
        /// </summary>
        private static bool DepositSlots(Character hero, CrossWireRule rule, double amount, CombatEvent? evt)
        {
            if (amount == 0)
                return false;
            var card = evt?.Action ?? ActionRules.Swinging(hero);
            var combo = ActionUtilities.GetComboActions(hero);
            if (card == null || combo.Count == 0)
                return false;
            int count = Math.Max(1, rule.Turns);
            var group = new ActionAttackBonusGroup
            {
                Keyword = CadenceKeywords.Action,
                CadenceType = CadenceKeywords.Action,
                Count = count,
                Total = count,
                Timing = CadenceTiming.CloneOrNull(rule.Timing),
                Bonuses = new List<ActionAttackBonusItem> { new() { Type = NextBonusType(rule.Store), Value = amount } }
            };
            int previewSlot = ActionUtilities.GetNextComboSlotForPendingBonuses(hero, card, combo);
            // amount is already crit-amplified by Fire; the layer count is the rule's, not the swinging card's duration.
            RPGGame.Actions.Execution.ActionExecutionFlow.DepositActionCadenceGroup(hero, card, group, combo, previewSlot,
                layerCount: count, amplifyCrit: false);
            return true;
        }

        /// <summary>A card's own GRANT (NEXT / BUFF / FOR slots) rule, fired by <see cref="ActionRules"/> on the card's swing.</summary>
        internal static bool FireCardGrant(Character hero, CrossWireRule rule, CombatEvent? evt) =>
            rule.Verb is "NEXT" or "BUFF" && Fire(hero, rule, evt?.Damage ?? 0, evt);

        // ------------------------------------------------------------------ PER sources

        [ThreadStatic] private static int _attributeDepth;

        /// <summary>The count a PER clause multiplies by (divided by Div, whole steps when Div &gt; 1).</summary>
        internal static double PerValue(Character hero, Actor? target, RulePer per, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null)
        {
            double raw = per.Kind switch
            {
                "target" => target == null ? 0 : TargetValue(target, per.Arg),
                "worn" => WornCount(hero, per.Arg),
                // A class tag counts gear (tagged pieces, and class materials once the Core root is learned), strip
                // actions and hybrid partners; any other tag counts strip actions.
                "tags" => ClassTags.All.Contains(per.Arg, StringComparer.OrdinalIgnoreCase)
                    ? ClassTags.Count(hero, per.Arg)
                    : ActionUtilities.GetComboActions(hero).Count(a => HasTag(hero, a, per.Arg)),
                "quality" => QualityCount(hero, per.Arg.Split('|', StringSplitOptions.RemoveEmptyEntries)),
                "foe" => target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, per.Arg, 0, null, null) : 0,
                _ => SelfValue(hero, per.Arg, eventAmount, evt, action)
            };
            if (raw <= 0)
                return 0;
            return per.Div > 1 ? Math.Floor(raw / per.Div) : raw;
        }

        private static double AttributeValue(Character hero, string stat) => stat switch
        {
            "STR" => hero.GetEffectiveStrength(),
            "AGI" => hero.GetEffectiveAgility(),
            "TEC" => hero.GetEffectiveTechnique(),
            "INT" => hero.GetEffectiveIntelligence(),
            _ => 0
        };

        /// <summary>
        /// Equipped pieces that count for <paramref name="tag"/>: a class tag counts pieces of the class's materials or with
        /// the class tag (hybrid material nodes merge in the partner class); anything else counts pieces of that material or
        /// with that item tag.
        /// </summary>
        public static int WornCount(Character hero, string tag)
        {
            var tags = new List<string> { tag };
            if (ClassTags.All.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                tags.AddRange(ClassTags.MaterialsOf(tag).Select(m => m.ToLowerInvariant()));
                foreach (string partner in HybridTrees.MergedPartners(hero, tag))
                {
                    tags.Add(partner);
                    tags.AddRange(ClassTags.MaterialsOf(partner).Select(m => m.ToLowerInvariant()));
                }
            }
            int count = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item == null)
                    continue;
                if (!string.IsNullOrWhiteSpace(item.Material)
                    && tags.Any(t => string.Equals(ItemMaterialRules.RemapLegacyMaterial(item.Material), t, StringComparison.OrdinalIgnoreCase)))
                {
                    count++;
                    continue;
                }
                if (item.Tags != null && item.Tags.Any(it => tags.Any(t => string.Equals(it, t, StringComparison.OrdinalIgnoreCase))))
                    count++;
            }
            return count;
        }

        private static int QualityCount(Character hero, string[] qualities)
        {
            int count = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item?.Modifications == null)
                    continue;
                if (item.Modifications.Any(m => string.Equals(m.PrefixCategory, "Quality", StringComparison.OrdinalIgnoreCase)
                        && qualities.Any(q => string.Equals(m.Name, q.Replace('_', ' '), StringComparison.OrdinalIgnoreCase))))
                    count++;
            }
            return count;
        }

        private static double SelfValue(Character hero, string key, int eventAmount, CombatEvent? evt, Action? action)
        {
            if (key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal))
                return EffectiveSkillRank(hero, key[CrossWireRule.RankKeyPrefix.Length..]);
            if (key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal))
                return Tallies.Get(hero, key);
            return SelfKeyValue(hero, key, eventAmount, evt, action);
        }

        private static double Threshold(Character hero, string which)
        {
            var tm = RPGGame.Actions.RollModification.RollModificationManager.GetThresholdManager();
            return which switch
            {
                "HITAT" => tm.GetHitThreshold(hero),
                "COMBOAT" => tm.GetComboThreshold(hero),
                _ => tm.GetCriticalHitThreshold(hero)
            };
        }

        private sealed class EventContext
        {
            public int Amount;
            public string? Dir;
            public int Hit;
            public EventContext? Previous;
        }

        [ThreadStatic] private static EventContext? _ctx;

        /// <summary>
        /// The event resolving now (2026-11-28): its amount (damage, HP healed, units), whether it is damage you dealt
        /// (<c>dealt</c>), took (<c>taken</c>) or healed (<c>healed</c>), and the hit number on ONEACHHIT. Rule keys
        /// AMOUNT, DEALT, TAKEN, AMOUNTPCT and HIT read it.
        /// </summary>
        public static IDisposable WithEvent(int amount, string? dir, int hit = 0)
        {
            _ctx = new EventContext { Amount = amount, Dir = dir, Hit = hit, Previous = _ctx };
            return new EventScope();
        }

        private sealed class EventScope : IDisposable
        {
            private bool _done;
            public void Dispose()
            {
                if (_done)
                    return;
                _done = true;
                _ctx = _ctx?.Previous;
            }
        }

        private static double EventAmount(int eventAmount, CombatEvent? evt) =>
            _ctx != null ? _ctx.Amount : eventAmount != 0 ? eventAmount : evt?.Damage ?? 0;

        private static double Dealt(Character hero, int eventAmount, CombatEvent? evt) =>
            _ctx != null
                ? _ctx.Dir == "dealt" ? _ctx.Amount : 0
                : evt != null && ReferenceEquals(evt.Source, hero) && !evt.IsMiss ? evt.Damage : 0;

        private static double Taken(Character hero, int eventAmount, CombatEvent? evt) =>
            _ctx != null
                ? _ctx.Dir == "taken" ? _ctx.Amount : 0
                : evt != null && ReferenceEquals(evt.Target, hero) && !ReferenceEquals(evt.Source, hero) ? evt.Damage : 0;

        private static double SelfKeyValue(Character hero, string key, int eventAmount, CombatEvent? evt, Action? action) => key switch
        {
            "AMOUNT" => EventAmount(eventAmount, evt),
            "DEALT" => Dealt(hero, eventAmount, evt),
            "TAKEN" => Taken(hero, eventAmount, evt),
            "AMOUNTPCT" => hero.GetEffectiveMaxHealth() > 0 ? EventAmount(eventAmount, evt) * 100.0 / hero.GetEffectiveMaxHealth() : 0,
            "HIT" => _ctx?.Hit ?? 0,
            "LEVEL" => hero.Level,
            "HITS" or "CRITS" or "MISSES" or "HITSTAKEN" or "DEALTSUM" or "TAKENSUM" or "KILLS" or "OVERKILL" or "OVERHEAL" or "OVERFLOW"
                => Tallies.Get(hero, key),
            "MUTED" => Mutes.Active(hero)?.Count ?? 0,
            "MAXHP" => hero.GetEffectiveMaxHealth(),
            "ARMOR" => hero.GetTotalArmor(),
            "FIND" => hero.Equipment.GetMagicFind(hero),
            "DEPTH" or "ROOMS" or "ROOMSLEFT" or "CLEARED" or "DLEVEL" => DungeonContext.Key(hero, key),
            "HP" => HealthPercent(hero),
            "MISSINGHP" => ItemTriggerMagnitude.MissingHealthPercent(hero),
            // On ComboEnded the hero's step is already 0: read the step the chain reached.
            "STEP" => evt is { Type: CombatEventType.ComboEnded, ComboStepReached: > 0 } ? evt.ComboStepReached : hero.ComboStep,
            "SLOT" => StripSlot(hero, action),
            "SLOTS" => ActionUtilities.GetComboActions(hero).Count,
            "SLOTSLEFT" => SlotsLeft(hero, action),
            "EXTRASLOTS" => Math.Max(0, ActionUtilities.GetComboActions(hero).Count - 1),
            "SPENT" => eventAmount,
            "LENGTH" => (evt?.Action ?? action)?.Length ?? 0,
            "ROLL" => evt?.NaturalRollValue ?? 0,
            "TOTAL" => evt?.RollValue ?? 0,
            "LASTROLL" => LastRoll(hero),
            "EXTRAHITS" => ExtraHits(hero, evt?.Action ?? action),
            "DISTINCT" => FullestStore.CountDistinctMaterials(hero),
            // Units in your fullest material store (2026-11-27, CONVERT: one card that scales with whichever set you wear).
            "FULLEST" => MaterialTrigger.CurrenciesOn
                ? FullestStore.GetBuild(hero) is { } fb ? hero.Effects.GetMaterialKeyword(fb.Keyword) : 0
                : FullestStore.GetResource(hero) is { } fr ? Stores.Get(hero, fr) : 0,
            "TURN" => HeroEventHub.FightTurns(hero),
            "HITSTREAK" => hero.Effects.MaterialConsecutiveConnects,
            "STR" or "AGI" or "TEC" or "INT" => AttributeValue(hero, key),
            // Your highest attribute (the CASH INTO PRIMARY fallback).
            "PRIMARY" => CrossWireRule.AttributeStats.Max(a => AttributeValue(hero, a)),
            "BARBARIAN" => hero.BarbarianPoints,
            "WARRIOR" => hero.WarriorPoints,
            "ROGUE" => hero.RoguePoints,
            "WIZARD" => hero.WizardPoints,
            "HITAT" or "COMBOAT" or "CRITAT" => Threshold(hero, key),
            // How far this roll's total cleared (or missed) the combo threshold.
            "MARGIN" => (evt != null ? evt.RollValue : LastRoll(hero)) - Threshold(hero, "COMBOAT"),
            "CHARGES" => ChargesOf(hero, CurrentOwnerKey()),
            _ => Stores.Get(hero, key)
        };

        /// <summary>The strip card after <paramref name="action"/>'s slot (wrapping), or null with no strip.</summary>
        private static Action? NextStripCard(Character hero, Action? action)
        {
            var combo = ActionUtilities.GetComboActions(hero);
            if (combo.Count == 0)
                return null;
            int slot = (int)StripSlot(hero, action); // 1-based
            return combo[slot % combo.Count];
        }

        private static bool CardHasTag(Character hero, Action card, string tag) =>
            card.Tags?.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) == true || HasTag(hero, card, tag);

        // ------------------------------------------------------------------ conditions

        public static bool ConditionsHold(Character hero, Actor? target, CrossWireRule rule, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null)
        {
            foreach (var c in rule.Conditions)
                if (!Holds(hero, target, c, eventAmount, evt, action ?? evt?.Action))
                    return false;
            return true;
        }

        private static bool Holds(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action)
        {
            if (HoldsOne(hero, target, c, eventAmount, evt, action) != c.Not)
                return true;
            if (c.Or == null)
                return false;
            foreach (var alt in c.Or)
                if (HoldsOne(hero, target, alt, eventAmount, evt, action) != alt.Not)
                    return true;
            return false;
        }

        private static bool HoldsOne(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action)
        {
            switch (c.Subject)
            {
                case "action":
                    return action != null && string.Equals(action.Name?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase);
                case "tag":
                    return HasTag(hero, action, c.Key);
                case "class":
                    return action != null && (GearActionPools.IsClassActionFor(action.Tags, new[] { c.Key }) || HasTag(hero, action, c.Key));
                // PREV tag: the card you swung before this one; NEXT tag: the strip card after this one (wiring audit 2026-11-27).
                case "prev":
                    return ActionRules.PreviousCard(hero) is { } prev && CardHasTag(hero, prev, c.Key);
                case "next":
                    return NextStripCard(hero, action) is { } next && CardHasTag(hero, next, c.Key);
                case "weapon":
                    return hero.Equipment.Weapon is WeaponItem w
                        && string.Equals(w.WeaponType.ToString(), c.Key, StringComparison.OrdinalIgnoreCase);
                case "prefix":
                    return target is Enemy e && e.PrefixTags.Any(t => string.Equals(t, c.Key, StringComparison.OrdinalIgnoreCase));
                case "room":
                    return DungeonContext.RoomIs(hero, c.Key);
                case "dungeon":
                    return DungeonContext.DungeonIs(hero, c.Key);
                case "region":
                    return DungeonContext.RegionIs(hero, c.Key);
                case "foe":
                {
                    double v = target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, c.Key, 0, null, null) : 0;
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
                case "target":
                {
                    if (target == null)
                        return false;
                    double v = TargetValue(target, c.Key);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
                default:
                {
                    double v = SelfValue(hero, c.Key, eventAmount, evt, action);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
            }
        }

        /// <summary>The number a condition compares with: its written value, or the value it names (2026-11-29). A
        /// <c>TARGET x</c> right side with no target reads 0.</summary>
        private static double RightSide(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action) =>
            c.RefKey == null ? c.Value
            : c.RefSubject == "foe"
                ? target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, c.RefKey, 0, null, null) : 0
            : c.RefSubject == "target"
                ? target == null ? 0 : TargetValue(target, c.RefKey)
                : SelfValue(hero, c.RefKey, eventAmount, evt, action);

        /// <summary>1-based strip slot of <paramref name="action"/> (else the hero's current combo slot); 0 with no strip.</summary>
        /// <summary>Strip slots after this action's (0 = the finisher; -1 with no strip).</summary>
        private static double SlotsLeft(Character hero, Action? action)
        {
            int slots = ActionUtilities.GetComboActions(hero).Count;
            return slots == 0 ? -1 : slots - StripSlot(hero, action);
        }

        private static double StripSlot(Character hero, Action? action)
        {
            var combo = ActionUtilities.GetComboActions(hero);
            if (combo.Count == 0)
                return 0;
            int idx = action != null ? ActionUtilities.TryGetComboActionSlotIndex(action, combo) : -1;
            if (idx < 0)
                idx = ((hero.ComboStep % combo.Count) + combo.Count) % combo.Count;
            return idx + 1;
        }

        /// <summary>
        /// A value on the target (2026-11-29): a status or store, or HP (%), MISSINGHP (%), MAXHP, DISTINCT (statuses it has),
        /// UNITS (its status units, summed), MUTED (its muted owners).
        /// </summary>
        internal static double TargetValue(Actor target, string key) => key.ToUpperInvariant() switch
        {
            "HP" => HealthPercent(target),
            "MISSINGHP" => 100.0 - HealthPercent(target),
            "MAXHP" => target is Character tc ? tc.GetEffectiveMaxHealth() : 0,
            "DISTINCT" => Stores.All.Count(s => s.Kind == StoreKind.Status && Stores.Get(target, s.Id) > 0),
            "UNITS" => Stores.All.Where(s => s.Kind == StoreKind.Status).Sum(s => Stores.Get(target, s.Id)),
            "MUTED" => target is Character mc ? Mutes.Active(mc)?.Count ?? 0 : 0,
            _ => Stores.Get(target, Stores.TryGet(key.ToLowerInvariant(), out _) ? key.ToLowerInvariant() : key)
        };

        private static double HealthPercent(Actor actor) =>
            actor is Character ch ? ch.GetHealthPercentage() * 100.0 : 100.0;

        private static bool Compare(double v, string op, double x) => op switch
        {
            ">=" => v >= x,
            "<=" => v <= x,
            ">" => v > x,
            "<" => v < x,
            "=" => Math.Abs(v - x) < 1e-9,
            _ => false
        };

        // ------------------------------------------------------------------ alias / exemption

        /// <summary>Active COUNTAS rules (From = rule.When, To = rule.Store). Empty for most heroes.</summary>
        public static List<CrossWireRule> Aliases(Character hero) =>
            Active(hero).Where(r => r.Verb == "COUNTAS").ToList();

        /// <summary>True while an active <c>EXEMPT what</c> rule's conditions hold (e.g. misses don't reset STREAK).</summary>
        public static bool Exempt(Character? hero, string what, Actor? target = null)
        {
            if (hero == null || hero is Enemy)
                return false;
            foreach (var rule in Collect(hero, includeNodes: true))
            {
                if (rule.Verb != "EXEMPT" || !rule.Store.Equals(what, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ConditionsHold(hero, target ?? HeroEventHub.CurrentTarget(hero), rule))
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ modifier verbs: TAGAS / RANK / SETCOUNT

        /// <summary>Per-hero view of the modifier verbs, rebuilt when gear or learned ranks change.</summary>
        private sealed class ModifierView
        {
            public long Signature = long.MinValue;
            public bool Building;
            public List<CrossWireRule> TagAliases = new();
            public Dictionary<string, int> RankBonus = new(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly ConditionalWeakTable<Character, ModifierView> _modifierViews = new();

        /// <summary>Hash of worn items, their rules and learned ranks: when it changes, cached rule views rebuild.</summary>
        public static long ModifierSignatureOf(Character hero) => ModifierSignature(hero);

        private static long ModifierSignature(Character hero)
        {
            unchecked
            {
                long h = 23;
                foreach (var item in MaterialSetController.EnumerateEquipped(hero))
                {
                    if (item == null)
                        continue;
                    h = h * 31 + RuntimeHelpers.GetHashCode(item);
                    h = h * 31 + StringComparer.Ordinal.GetHashCode(item.ImplicitRule ?? "");
                    h = h * 31 + (item.Modifications?.Count ?? 0);
                }
                foreach (var table in new[] { _fightRanks, _dungeonRanks })
                    if (table.TryGetValue(hero, out var temp))
                        foreach (var kv in temp)
                            h += StringComparer.OrdinalIgnoreCase.GetHashCode(kv.Key) * 7919L + kv.Value * 13L;
                var ranks = hero.Progression?.LearnedSkillRanks;
                if (ranks != null)
                {
                    h = h * 31 + ranks.Count;
                    foreach (var kv in ranks)
                        h += StringComparer.OrdinalIgnoreCase.GetHashCode(kv.Key) * 397L + kv.Value;
                }
                return h;
            }
        }

        private static ModifierView View(Character hero)
        {
            var view = _modifierViews.GetValue(hero, _ => new ModifierView());
            long sig = ModifierSignature(hero);
            if (sig == view.Signature || view.Building)
                return view;
            view.Building = true;
            try
            {
                // Rank bonuses first (items only), so node rules collected below already scale by them.
                var ranks = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in MaterialSetController.EnumerateEquipped(hero))
                    foreach (var rule in ItemRules(item).Where(r => r.Verb == "RANK" && r.IsPassive))
                        ranks[rule.Store] = ranks.GetValueOrDefault(rule.Store) + (int)Math.Round(rule.Amount);
                // Ranks from events this fight / dungeon (RANK ... FOR fight|dungeon).
                foreach (var table in new[] { _fightRanks, _dungeonRanks })
                    if (table.TryGetValue(hero, out var temp))
                        foreach (var kv in temp)
                            ranks[kv.Key] = ranks.GetValueOrDefault(kv.Key) + kv.Value;
                view.RankBonus = ranks;
                // Read items and nodes directly (not the RuleBook, which is built from this view's rank bonus).
                view.TagAliases = MaterialSetController.EnumerateEquipped(hero).SelectMany(ItemRules)
                    .Concat(LearnedNodeRuleGroups(hero, ranks).SelectMany(g => g.Rules))
                    .Where(r => r.Verb == "TAGAS").ToList();
                view.Signature = sig;
            }
            finally
            {
                view.Building = false;
            }
            return view;
        }

        /// <summary>An item's own rules: its base modifier and its RULE / CROSSWIRE prefixes.</summary>
        public static IEnumerable<CrossWireRule> ItemRules(Item? item)
        {
            if (item == null)
                yield break;
            foreach (string part in BaseModifierParts(item))
            {
                var rule = Cached(part, item.Name);
                if (rule != null)
                    yield return rule;
            }
            foreach (var mod in item.Modifications ?? new List<Modification>())
            {
                if (mod == null)
                    continue;
                foreach (var rule in RulesOf(mod, item.Name))
                    yield return rule;
                foreach (var rule in AffixTemplates.Rules(item, mod))
                    yield return rule;
            }
        }

        /// <summary>A rule from generated text (affix templates), cached like written rules.</summary>
        internal static CrossWireRule? RuleFromText(string text, string source) => Cached(text, source);

        private static IEnumerable<string> BaseModifierParts(Item item) =>
            (item.ImplicitRule ?? "").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0);

        /// <summary>
        /// Effective-rank bonus worn items give a learned skill node (<c>WHILE -> RANK node_id n</c>). Zero while the node is
        /// unlearned: gear deepens a skill you took, it does not grant one. Prerequisites and the skill screen read learned ranks.
        /// </summary>
        public static int SkillRankBonus(Character? hero, string? nodeId)
        {
            if (hero?.Progression == null || hero is Enemy || string.IsNullOrWhiteSpace(nodeId)
                || hero.Progression.GetSkillRank(nodeId) < 1)
                return 0;
            return View(hero).RankBonus.GetValueOrDefault(nodeId);
        }

        /// <summary>Worn RANK bonuses by node id (learned or not; callers check). Empty for most heroes.</summary>
        public static IReadOnlyDictionary<string, int> SkillRankBonuses(Character? hero) =>
            hero == null || hero is Enemy ? new Dictionary<string, int>() : View(hero).RankBonus;

        /// <summary>Learned rank + worn RANK bonus (0 when unlearned).</summary>
        public static int EffectiveSkillRank(Character? hero, string nodeId)
        {
            int learned = hero?.Progression?.GetSkillRank(nodeId) ?? 0;
            return learned < 1 ? 0 : learned + SkillRankBonus(hero, nodeId);
        }

        /// <summary>
        /// True when <paramref name="action"/> has <paramref name="tag"/>, or counts as it through an active
        /// <c>WHILE [IF ACTION|TAG|CLASS …] -> TAGAS tag</c> rule (worn modifiers, skill nodes). Rule conditions, PER TAGS,
        /// cadence ifTag / perTag, strip adjacency and class-tag counts read tags through here. Alias conditions see the
        /// action's own tags only (no chains).
        /// </summary>
        public static bool HasTag(Character? hero, Action? action, string? tag)
        {
            if (action == null || string.IsNullOrWhiteSpace(tag))
                return false;
            string t = tag.Trim();
            if (action.Tags != null && action.Tags.Any(x => string.Equals(x?.Trim(), t, StringComparison.OrdinalIgnoreCase)))
                return true;
            if (hero == null || hero is Enemy)
                return false;
            foreach (var alias in View(hero).TagAliases)
            {
                if (!alias.Store.Equals(t, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (alias.Conditions.All(c => c.Subject switch
                    {
                        "action" => string.Equals(action.Name?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase),
                        "tag" => action.Tags?.Any(x => string.Equals(x?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase)) == true,
                        "class" => GearActionPools.IsClassActionFor(action.Tags, new[] { c.Key }),
                        "weapon" => hero.Equipment.Weapon is WeaponItem w
                            && string.Equals(w.WeaponType.ToString(), c.Key, StringComparison.OrdinalIgnoreCase),
                        _ => false
                    }))
                    return true;
            }
            return false;
        }

        /// <summary>SETCOUNT on worn pieces of <paramref name="material"/>: extra set count (base modifier "counts twice").</summary>
        public static int ExtraSetCount(Character hero, string material)
        {
            int n = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item == null || !string.Equals(ItemMaterialRules.RemapLegacyMaterial(item.Material), material, StringComparison.OrdinalIgnoreCase))
                    continue;
                foreach (var r in ItemRules(item))
                    if (r.Verb == "SETCOUNT")
                        n += (int)Math.Round(r.Amount);
            }
            return n;
        }

        // ------------------------------------------------------------------ passive (WHILE) rules

        private static bool TreesHavePassive()
        {
            if (_treesHavePassive is bool known)
                return known;
            bool any = SkillTreeService.Trees?.Trees.SelectMany(t => t.Nodes)
                .Any(n => n.CrossWire?.TrimStart().StartsWith("WHILE", StringComparison.OrdinalIgnoreCase) == true) ?? false;
            _treesHavePassive = any;
            return any;
        }

        /// <summary>
        /// Sum of the hero's passive rules for <paramref name="stat"/> (DAMAGE / ARMOR / SPEED in %, HIT / COMBO /
        /// CRIT in roll points) whose conditions hold against <paramref name="target"/> (default: current target).
        /// </summary>
        /// <param name="action">The swing, for ACTION / TAG / CLASS conditions; rules with those conditions are skipped
        /// when it is null (attack speed and roll bonuses are computed without a swing).</param>
        /// <param name="actionOnly">Only rules with a swing condition (for callers that already counted the others).</param>
        public static double Passive(Character? hero, string stat, Actor? target = null, Action? action = null, bool actionOnly = false)
        {
            // Enemies: their written WHILE lines (DAMAGE / ARMOR / SPEED / HIT / CRIT; 2026-11-28); their book holds nothing else.
            if (hero == null || (hero is Enemy && !EnemyPassive(stat)))
                return 0;
            // Attribute rules can read attributes (PER INT, IF STR>=…): nested reads leave rule attributes out.
            bool attribute = CrossWireRule.AttributeStats.Contains(stat.ToUpperInvariant());
            if (attribute && _attributeDepth > 0)
                return 0;
            if (attribute)
                _attributeDepth++;
            try
            {
                double sum = 0;
                bool resolved = false;
                bool nodes = TreesHavePassive();
                foreach (var entry in Combat.Rules.RuleBook.For(hero))
                {
                    var rule = entry.Rule;
                    if (entry.Owner.Kind == Combat.Rules.RuleOwnerKind.Set || rule.Coded != null
                        || (!nodes && entry.Owner.Kind == Combat.Rules.RuleOwnerKind.Skill))
                        continue;
                    if (!rule.IsPassive || !rule.Verb.Equals(stat, StringComparison.OrdinalIgnoreCase))
                        continue;
                    var previousOwner = _firingOwner;
                    _firingOwner = entry.Owner;
                    try
                    {
                    // ARMOR n% scales armor here; flat ARMOR n is summed by ArmorFlat.
                    if (rule.Verb == "ARMOR" && !rule.Percent)
                        continue;
                    bool readsAction = rule.Conditions.Any(c => c.ReadsAction);
                    if ((actionOnly && !readsAction) || (action == null && readsAction))
                        continue;
                    if (!resolved)
                    {
                        target ??= HeroEventHub.CurrentTarget(hero);
                        resolved = true;
                    }
                    if (!ConditionsHold(hero, target, rule, action: action))
                        continue;
                    double v = rule.Amount;
                    if (rule.Per != null)
                        v *= PerValue(hero, target, rule.Per, action: action);
                    sum += v * AmplifyFor(hero, entry.Owner);
                    }
                    finally
                    {
                        _firingOwner = previousOwner;
                    }
                }
                if (hero is Enemy granted && !actionOnly)
                    sum += EnemyBonuses.Get(granted, stat);
                return sum;
            }
            finally
            {
                if (attribute)
                    _attributeDepth--;
            }
        }

        /// <summary>Sum of passive <paramref name="verb"/> rules that pass <paramref name="pick"/> and hold now (no swing).</summary>
        private static double SumPassive(Character hero, string verb, Func<CrossWireRule, bool> pick)
        {
            double sum = 0;
            Actor? target = null;
            bool resolved = false;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != verb || !pick(rule) || rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (!resolved)
                {
                    target = HeroEventHub.CurrentTarget(hero);
                    resolved = true;
                }
                if (!ConditionsHold(hero, target, rule))
                    continue;
                sum += rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per));
            }
            return sum;
        }

        /// <summary>Damage <paramref name="defender"/> takes after its passive TAKEN lines (2026-11-29; -n% = n% less). Read
        /// against the attacker (TARGET conditions); never below 0.</summary>
        public static int ScaleTaken(Character defender, Actor? attacker, int damage)
        {
            if (damage <= 0)
                return damage;
            double pct = Passive(defender, "TAKEN", attacker);
            if (pct == 0)
                return damage;
            return Math.Max(0, (int)Math.Round(damage * Math.Max(0, 1 + pct / 100.0)));
        }

        [ThreadStatic] private static int _maxHpDepth;

        /// <summary>
        /// Passive MAXHP lines (2026-11-29): flat points and % of max HP, summed separately. Their conditions can read HP %,
        /// which reads max HP: nested reads leave rule max HP out.
        /// </summary>
        public static (double Flat, double Pct) MaxHpPassive(Character hero)
        {
            if (_maxHpDepth > 0 || hero is Enemy)
                return (0, 0);
            _maxHpDepth++;
            try
            {
                double flat = 0, pct = 0;
                Actor? target = null;
                bool resolved = false;
                foreach (var entry in Combat.Rules.RuleBook.For(hero))
                {
                    var rule = entry.Rule;
                    if (!rule.IsPassive || rule.Verb != "MAXHP" || rule.Conditions.Any(c => c.ReadsAction))
                        continue;
                    if (!resolved)
                    {
                        target = HeroEventHub.CurrentTarget(hero);
                        resolved = true;
                    }
                    if (!ConditionsHold(hero, target, rule))
                        continue;
                    double v = rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per)) * AmplifyFor(hero, entry.Owner);
                    if (rule.Percent) pct += v; else flat += v;
                }
                return (flat, pct);
            }
            finally
            {
                _maxHpDepth--;
            }
        }

        /// <summary>Flat armor from <c>WHILE -> ARMOR n</c> rules (no %), e.g. <c>ARMOR 1 PER LASTROLL</c>.</summary>
        public static int ArmorFlat(Character? hero) =>
            hero == null ? 0 : (int)Math.Round(SumPassive(hero, "ARMOR", r => !r.Percent));

        private static bool EnemyPassive(string stat) =>
            Array.IndexOf(Combat.Rules.EnemyRules.EnemyPassiveVerbs, stat.ToUpperInvariant()) >= 0;

        /// <summary>
        /// DROP rules: chance (0-1) that an armor drop takes a material, keyed by class tag (one of its three materials)
        /// or material name. Chances for the same key add up, capped at 1.
        /// </summary>
        public static Dictionary<string, double> DropChances(Character? hero)
        {
            var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (hero == null || hero is Enemy)
                return map;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "DROP" || rule.Conditions.Any(c => c.ReadsAction)
                    || !ConditionsHold(hero, HeroEventHub.CurrentTarget(hero), rule))
                    continue;
                double share = rule.Amount * (rule.Per == null ? 1.0 : PerValue(hero, null, rule.Per)) / 100.0;
                string key = rule.Store.ToLowerInvariant();
                map[key] = Math.Min(1.0, map.GetValueOrDefault(key) + share);
            }
            return map;
        }

        /// <summary>
        /// MINTBONUS rules: extra units on each mint of <paramref name="keyword"/> (rules name the keyword, its material, or
        /// the class whose materials include it). Whole units.
        /// </summary>
        public static int MintBonus(Character? hero, string? keyword)
        {
            if (hero == null || hero is Enemy || string.IsNullOrWhiteSpace(keyword))
                return 0;
            var build = MaterialBuildsLoader.FindByKeyword(keyword);
            string? material = build?.Material;
            bool Names(CrossWireRule r)
            {
                string who = r.Store;
                if (string.Equals(who, keyword, StringComparison.OrdinalIgnoreCase)
                    || (material != null && string.Equals(who, material, StringComparison.OrdinalIgnoreCase)))
                    return true;
                return material != null && ClassTags.All.Contains(who, StringComparer.OrdinalIgnoreCase)
                    && ClassTags.MaterialsOf(who).Any(m => string.Equals(m, material, StringComparison.OrdinalIgnoreCase));
            }
            return (int)Math.Floor(SumPassive(hero, "MINTBONUS", Names) + 1e-9);
        }

        /// <summary>Swing-scoped SPEED rules (IF ACTION / TAG / CLASS) for <paramref name="action"/>, in % (+ = faster), floored at -50.
        /// The unscoped SPEED rules are already in the hero's attack speed.</summary>
        public static double ActionSpeedPercent(Character? hero, Action? action) =>
            action == null || hero == null || hero is Enemy ? 0 : Math.Max(-50, Passive(hero, "SPEED", null, action, actionOnly: true));

        /// <summary>POTENCY rules for <paramref name="status"/> (bleed / burn / poison / acid), in %: how much harder the hero's
        /// ticks of it hit a foe. <paramref name="action"/> is the swing that applied it (for swing conditions).</summary>
        public static double Potency(Character? hero, string status, Action? action = null, Actor? target = null)
        {
            if (hero == null || hero is Enemy || string.IsNullOrWhiteSpace(status))
                return 0;
            double sum = 0;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "POTENCY" || !rule.Store.Equals(status, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (action == null && rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (ConditionsHold(hero, target ?? HeroEventHub.CurrentTarget(hero), rule, action: action))
                    sum += rule.Amount;
            }
            return sum;
        }

        /// <summary>Every POTENCY status for the hero in one pass (null when none apply).</summary>
        public static Dictionary<string, double>? PotencyAll(Character? hero, Action? action, Actor? target)
        {
            if (hero == null || hero is Enemy)
                return null;
            Dictionary<string, double>? map = null;
            foreach (var rule in Collect(hero, TreesHavePassive()))
            {
                if (!rule.IsPassive || rule.Verb != "POTENCY")
                    continue;
                if (action == null && rule.Conditions.Any(c => c.ReadsAction))
                    continue;
                if (!ConditionsHold(hero, target, rule, action: action))
                    continue;
                map ??= new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
                map[rule.Store] = (map.TryGetValue(rule.Store, out double v) ? v : 0) + rule.Amount;
            }
            return map;
        }

        /// <summary>Statuses rules can put on the target. DoTs add to their intensity (their handlers tick it).</summary>
        /// <summary>
        /// PURGE / STEAL / PASS store n|all (2026-11-29): PURGE takes up to n of a status or resource off the target, STEAL
        /// takes it and adds what it took to you, PASS moves yours onto the target (IMMUNE / resist / CONVERT apply, and it
        /// raises ONSTATUSAPPLY like APPLY). Losing a store raises ONLOSE / ONWEAROFF through the usual checks. Shared with cards.
        /// </summary>
        internal static bool MoveStore(Actor holder, Actor? target, CrossWireRule rule, double amplify = 1)
        {
            if (target == null || ReferenceEquals(target, holder))
                return false;
            // A target word (ALL / RANDOM / LOWEST, 2026-11-29) moves on each target in turn.
            if (rule.TargetMode != null && holder is Character spreader)
            {
                bool any = false;
                foreach (var t in RuleTargets.Resolve(spreader, target, rule.TargetMode))
                    if (!ReferenceEquals(t, holder))
                        any |= MoveOne(holder, t, rule, amplify);
                return any;
            }
            return MoveOne(holder, target, rule, amplify);
        }

        private static bool MoveOne(Actor holder, Actor target, CrossWireRule rule, double amplify)
        {
            string store = rule.Store.ToLowerInvariant() is var low && Stores.TryGet(low, out _) ? low : rule.Store;
            int max = rule.Amount >= CrossWireRule.SpendAllAmount ? int.MaxValue : Math.Max(1, RoundUnits(rule.Amount * amplify));
            switch (rule.Verb)
            {
                case "PURGE":
                    return Stores.Spend(target, store, max) > 0;
                case "STEAL":
                {
                    int took = Stores.Spend(target, store, max);
                    if (took <= 0)
                        return false;
                    Stores.Add(holder, store, took);
                    return true;
                }
                default:
                {
                    int gave = Stores.Spend(holder, store, max);
                    if (gave <= 0)
                        return false;
                    int added = Stores.Add(target, store, gave);
                    HeroEventHub.OnRuleApplied(holder, target, store, added);
                    return true;
                }
            }
        }

        /// <summary>MUTE from an event: for the fight, the dungeon, or n of the holder's turns.</summary>
        internal static void ApplyMute(Actor holder, Character victim, CrossWireRule rule)
        {
            if (rule.Scope == "turns")
            {
                Mutes.Add(victim, rule.Store, "fight");
                if (holder is Character h)
                    DelayedRules.QueueAction(h, rule.Turns, () => Mutes.Remove(victim, rule.Store));
                return;
            }
            Mutes.Add(victim, rule.Store, rule.Scope);
        }

        /// <summary>DAMAGE n: damage to the target (or every target the target word picks), ignoring armor. Shared with cards.</summary>
        internal static bool DealDamage(Actor holder, Actor? target, CrossWireRule rule, int dmg)
        {
            if (dmg <= 0 || target == null || ReferenceEquals(target, holder))
                return false;
            var targets = holder is Character h ? RuleTargets.Resolve(h, target, rule.TargetMode) : new List<Actor> { target };
            bool any = false;
            foreach (var t in targets)
            {
                if (ReferenceEquals(t, holder))
                    continue;
                ActionUtilities.ApplyDamage(t, dmg);
                any = true;
            }
            return any;
        }

        /// <summary>IMMUNE status FOR turns n, PAY n HP, CLEANSE (2026-11-29). Shared with cards.</summary>
        internal static bool FireSelfVerb(Actor holder, CrossWireRule rule, double amplify = 1)
        {
            switch (rule.Verb)
            {
                case "IMMUNE":
                    if (holder is not Character ih)
                        return false;
                    RPGGame.Combat.StatusGuard.GrantImmune(ih, rule.Store, rule.Turns);
                    return true;
                case "PAY":
                {
                    if (holder is not Character payer || payer.CurrentHealth <= 1)
                        return false;
                    double written = rule.Scale > 0 ? rule.Amount / rule.Scale : rule.Amount;
                    int hp = rule.Percent ? (int)Math.Round(payer.GetEffectiveMaxHealth() * written / 100.0) : (int)Math.Round(written);
                    int paid = Math.Min(hp, payer.CurrentHealth - 1);
                    if (paid <= 0)
                        return false;
                    payer.TakeDamage(paid);
                    if (payer is not Enemy)
                        HeroEventHub.OnSelfCost(payer, "hp");
                    return true;
                }
                case "CLEANSE":
                {
                    int max = rule.Amount >= CrossWireRule.SpendAllAmount ? int.MaxValue : Math.Max(1, RoundUnits(rule.Amount * amplify));
                    var ids = rule.Store == "all"
                        ? Stores.All.Where(s => s.Kind == StoreKind.Status).Select(s => s.Id).ToList()
                        : new List<string> { rule.Store };
                    int removed = 0;
                    foreach (string id in ids)
                        removed += Stores.Spend(holder, id, max);
                    return removed > 0;
                }
            }
            return false;
        }

        /// <summary>REWRITE / SHUFFLE (rules on rules) and NEXTROOM / SKIPROOM (the dungeon ahead), 2026-11-29. Shared with cards.</summary>
        internal static bool FireMeta(Actor holder, Actor? target, CrossWireRule rule)
        {
            switch (rule.Verb)
            {
                case "NEXTROOM":
                    return rule.Store == "enemies"
                        ? holder is Character nh && DungeonContext.RemoveNextRoomEnemies(nh, (int)Math.Round(rule.Amount))
                        : holder is Character na && DungeonContext.SetNextRoomAffix(na, rule.Store["affix:".Length..]);
                case "SKIPROOM":
                    return holder is Character ns && DungeonContext.Skip(ns, (int)Math.Round(rule.Amount));
            }
            bool foe = rule.Store.StartsWith("FOE:", StringComparison.Ordinal);
            string who = foe ? rule.Store[4..] : rule.Store;
            var victim = foe ? target as Character : holder as Character;
            if (victim == null || (foe && ReferenceEquals(victim, holder)))
                return false;
            if (rule.Verb == "SHUFFLE")
                return Rewrites.Shuffle(victim, who, rule.Into, rule.Scope);
            var parts = rule.Into.Split('|');
            Rewrites.Add(victim, new Rewrites.Op(who, parts[0], parts[1] == "*" ? null : parts[1], parts[2], null), rule.Scope);
            return true;
        }

        private static void ApplyToTarget(Actor? target, string status, int n)
        {
            if (target == null)
                return;
            switch (status)
            {
                case "bleed":
                    target.BleedIntensity += n;
                    break;
                case "burn":
                    target.BurnIntensity += n;
                    break;
                case "stun":
                    target.IsStunned = true;
                    target.StunTurnsRemaining = Math.Max(target.StunTurnsRemaining, n);
                    break;
                case "slow":
                    if (target is Character c)
                    {
                        // Same values as the Slow effect handler (Freeze config, fallback 0.5 / 3).
                        var freeze = GameConfiguration.Instance.StatusEffects.Freeze;
                        double reduction = freeze.SpeedReduction > 0 ? freeze.SpeedReduction : 0.5;
                        int turns = freeze.Duration > 0 ? (int)freeze.Duration : 3;
                        c.ApplySlow(reduction, turns);
                    }
                    break;
                default:
                    Stores.Add(target, status, n);
                    break;
            }
        }

        // ------------------------------------------------------------------ text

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
                "SWING" => $"{(rule.Amount >= 0 ? "+" : "")}{rule.Amount:0.##}% {rule.Store.ToLowerInvariant()} this swing{per}",
                "CASH" => $"cashes {(FullestStore.IsToken(rule.Store) ? "your fullest store" : rule.Store)} at {rule.Amount:0.#}%"
                          + (rule.Into == CashPayout.Damage ? "" : $" into {rule.Into}"),
                "DETONATE" => $"detonates the target's largest status at {rule.Amount:0.#}%",
                "RELEASE" => $"every queued buff lands on this action at +{rule.Amount:0.#}%",
                "REFLECT" => (rule.Flat ? $"deal {rule.Amount:0.##} damage back" : $"deal {rule.Amount:0.##}% of it back") + per,
                "REWRITE" => DescribeRewrite(rule),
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
    }
}
