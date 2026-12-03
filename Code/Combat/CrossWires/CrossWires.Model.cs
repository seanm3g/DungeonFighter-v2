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
    public sealed partial class CrossWireRule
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
    }
}
