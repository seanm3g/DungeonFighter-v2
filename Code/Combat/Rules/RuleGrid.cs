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

        /// <summary>Owner columns. Room = a room's lines on its enemies (enemyRules); Dungeon = room and dungeon lines on the hero
        /// (heroRules), which take hero capabilities.</summary>
        public static readonly RuleOwnerKind[] Owners = { RuleOwnerKind.Action, RuleOwnerKind.Item, RuleOwnerKind.Skill, RuleOwnerKind.Enemy, RuleOwnerKind.Room, RuleOwnerKind.Dungeon };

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
            ("REWRITE", "REWRITE ITEMS STORE FROM bleed INTO burn"), ("SHUFFLE", "SHUFFLE ITEMS EVENT"),
            ("NEXTROOM", "NEXTROOM ENEMIES -1"), ("SKIPROOM", "SKIPROOM 1"),
            ("DAMAGE", "DAMAGE 10"), ("PAY", "PAY 5"), ("CLEANSE", "CLEANSE stun"), ("IMMUNE", "IMMUNE stun FOR turns 2"),
            ("BLOCK", "BLOCK 2"),
        };

        /// <summary>One sample per passive verb.</summary>
        public static readonly IReadOnlyList<(string Verb, string Sample)> Passive = new[]
        {
            ("DAMAGE", "DAMAGE 5%"), ("ARMOR", "ARMOR 5%"), ("SPEED", "SPEED 5%"), ("HIT", "HIT 1"), ("COMBO", "COMBO 1"),
            ("CRIT", "CRIT 1"), ("AMP", "AMP 5%"), ("MULTIHIT", "MULTIHIT 1"), ("STR", "STR 1"), ("TAKEN", "TAKEN -5%"),
            ("MAXHP", "MAXHP 10"), ("POTENCY", "POTENCY bleed 10%"), ("DROP", "DROP warrior 10%"), ("MINTBONUS", "MINTBONUS RAGE 1"),
            ("AMPLIFY", "AMPLIFY ITEMS 10%"), ("TAGAS", "TAGAS setup"), ("RANK", "RANK b-lvl2 1"), ("SETCOUNT", "SETCOUNT 1"),
            ("EXEMPT", "EXEMPT STREAK"), ("MUTE", "MUTE ITEMS"), ("IMMUNE", "IMMUNE stun"), ("CONVERT", "CONVERT bleed INTO burn"),
            ("FIND", "FIND 5"), ("LOOTLEVEL", "LOOTLEVEL 1"), ("STRIPSLOT", "STRIPSLOT 1"), ("STATDMG", "STATDMG 10%"),
        };

        /// <summary>Modifier probes: suffixes added to a sample (triggered; passive lines get the first, PER).</summary>
        /// <summary>A probe counts only when the parsed line really carries the modifier (a parser that swallows extra words
        /// must not read as yes). A sample that already carries it (IMMUNE ... FOR turns) counts too.</summary>
        private static bool Carries(CrossWireRule? r, string modifier) => r != null && modifier switch
        {
            "PER" => r.Per != null,
            "ALL target" => r.TargetMode == "all",
            "FOR dungeon" => r.Scope == "dungeon",
            "FOR turns" => r.Scope == "turns",
            "THEN" => r.Then != null,
            _ => true
        };

        private static bool Probe(string head, string sample, string name, string suffix) =>
            Carries(CrossWireRule.Parse(head + sample + suffix, "grid"), name) || Carries(CrossWireRule.Parse(head + sample, "grid"), name);

        public static readonly IReadOnlyList<(string Name, string Suffix)> Modifiers = new[]
        {
            ("PER", " PER RAGE"), ("ALL target", " ALL"), ("FOR dungeon", " FOR dungeon"), ("FOR turns", " FOR turns 2"),
            ("THEN", " THEN ADD focus 1"),
        };

        /// <summary>
        /// Systems against the three ways a rule touches them (2026-11-29): a rule can <c>read</c> it (a key, condition or
        /// PER), <c>change</c> it (a verb), or hear an <c>event</c> from it. A line reads from one system and changes another,
        /// so two systems can affect each other when one is readable (or raises events) and the other changeable. Each cell's
        /// sample line must parse; null = no way, which needs a decision.
        /// </summary>
        public static readonly IReadOnlyList<(string System, string? Read, string? Change, string? Event)> Systems = new (string, string?, string?, string?)[]
        {
            ("Statuses", "ONCONNECT IF TARGET bleed>=1 -> ADD focus 1", "ONCONNECT -> APPLY bleed 1", "ONSTATUSAPPLY:bleed -> ADD focus 1"),
            ("Resources and currencies", "ONCONNECT IF harden>=1 -> ADD focus 1", "ONCONNECT -> ADD harden 1", "ONGAIN:harden -> ADD focus 1"),
            ("HP", "ONCONNECT IF HP<50 -> ADD focus 1", "ONCONNECT -> HEAL 5", "ONHPBELOW:50 -> ADD focus 1"),
            ("Max HP", "ONCONNECT IF MAXHP>=100 -> ADD focus 1", "WHILE -> MAXHP 10", null),
            ("Damage and armor", "ONCONNECT IF ARMOR>=5 -> ADD focus 1", "WHILE -> ARMOR 5%", "ONTAKEHIT -> ADD focus 1"),
            ("Rolls", "ONCONNECT IF ROLL>=15 -> ADD focus 1", "ONCONNECT -> NEXTROLL 20", "ONNATURALROLL:20 -> ADD focus 1"),
            ("Strip and cards", "ONCONNECT IF SLOT=1 -> ADD focus 1", "ONCONNECT -> STRIP repeat", "ONCOMBO -> ADD focus 1"),
            ("Attributes", "ONCONNECT IF STR>=10 -> ADD focus 1", "ONCONNECT -> GRANT STR 1 FOR fight", "ONGAIN:STR -> ADD focus 1"),
            ("Class points", "ONCONNECT IF WARRIOR>=1 -> ADD focus 1", null, null),
            ("Skill tree", "ONCONNECT IF RANK:b-lvl2>=1 -> ADD focus 1", "ONCONNECT -> RANK b-lvl2 1", null),
            ("Gear", "WHILE -> DAMAGE 1% PER WORN iron", "ONCONNECT -> REWRITE ITEMS STORE FROM bleed INTO burn", null),
            ("Material sets", "WHILE -> DAMAGE 1% PER WORN iron", "WHILE -> SETCOUNT 1", "ONSTOREFULL:RAGE -> ADD focus 1"),
            ("Other rules", "ONCONNECT IF CHARGES>=1 -> ADD focus 1", "ONCONNECT -> REWRITE ITEMS EVENT INTO ONCOMBO", null),
            ("Enemy", "ONCONNECT IF FOE STEP>=1 -> ADD focus 1", "ONCONNECT -> REWRITE FOE ENEMY GATE INTO NONE", "ONENEMYACT -> ADD focus 1"),
            ("Room", "ONCONNECT IF ROOM flooded -> ADD focus 1", "ONKILL -> NEXTROOM ENEMIES -1", "ONROOMENTER -> ADD focus 1"),
            ("Dungeon", "ONCONNECT IF DEPTH>=2 -> ADD focus 1", "ONKILL -> SKIPROOM 1", "ONDUNGEONSTART -> ADD focus 1"),
            ("Loot", "ONCONNECT IF FIND>=10 -> ADD focus 1", "WHILE -> FIND 5", null),
            ("Level and XP", "ONCONNECT IF LEVEL>=10 -> ADD focus 1", null, "ONLEVELUP -> ADD focus 1"),
        };

        /// <summary>
        /// Decisions for the "no" cells, keyed <c>event|Owner</c>, <c>verb|Owner|triggered|passive</c> or
        /// <c>verb|modifier|triggered|passive</c>. Each says <c>by design: why</c> or <c>gap: what is missing</c>.
        /// </summary>
        public static readonly Dictionary<string, string> Decisions = new(StringComparer.OrdinalIgnoreCase)
        {
            ["BLOCK|Card|triggered"] = "gap: no card rolls block (`ADD block n` gives a card a fixed amount)",
            ["BLOCK|Enemy|triggered"] = "gap: only the hero rolls blocks",
            ["BLOCK|Room|triggered"] = "gap: only the hero rolls blocks",
            ["BLOCK|ALL target|triggered"] = "by design: it acts on your own side (or names its own target)",
            ["BLOCK|FOR dungeon|triggered"] = "by design: block lasts one turn",
            ["BLOCK|FOR turns|triggered"] = "by design: block lasts one turn",
            ["STRIPSLOT|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["STRIPSLOT|Enemy|passive"] = "by design: an enemy's strip is its spawn kit",
            ["STRIPSLOT|Room|passive"] = "by design: an enemy's strip is its spawn kit",
            ["STATDMG|Enemy|passive"] = "by design: STR + primary scaling is a hero rule; enemy damage comes from its own scaling (DAMAGE lines change it)",
            ["STATDMG|Room|passive"] = "by design: STR + primary scaling is a hero rule; enemy damage comes from its own scaling (DAMAGE lines change it)",
            ["ONMATERIAL|Card"] = "by design: a card has no material; write the material's own event",
            ["ONMATERIAL|Enemy"] = "by design: enemies wear no material pieces",
            ["ONMATERIAL|Room"] = "by design: rooms wear no material pieces",
            ["ONMATERIAL|Dungeon"] = "by design: a dungeon has no material; write the event itself",
            ["ONDEATH|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ADD|FOR turns|triggered"] = "by design: each store has its own span (fight counters, dungeon currencies)",
            ["APPLY|FOR turns|triggered"] = "gap: a status keeps its own duration; no line sets or extends how long it lasts",
            ["HEAL|FOR turns|triggered"] = "by design: it happens at once",
            ["REFLECT|FOR turns|triggered"] = "by design: it happens at once",
            ["SPEND|FOR turns|triggered"] = "by design: it happens at once",
            ["PURGE|FOR turns|triggered"] = "by design: it happens at once",
            ["STEAL|FOR turns|triggered"] = "by design: it happens at once",
            ["PASS|FOR turns|triggered"] = "by design: it happens at once",
            ["NEXTROLL|FOR turns|triggered"] = "by design: it happens at once",
            ["STRIP|FOR turns|triggered"] = "by design: it happens at once",
            ["RETRIGGER|FOR turns|triggered"] = "by design: it happens at once",
            ["NEXTROOM|FOR turns|triggered"] = "by design: it happens at once",
            ["SKIPROOM|FOR turns|triggered"] = "by design: it happens at once",
            ["DAMAGE|FOR turns|triggered"] = "by design: it happens at once",
            ["PAY|FOR turns|triggered"] = "by design: it happens at once",
            ["CLEANSE|FOR turns|triggered"] = "by design: it happens at once",
            ["PLAY|FOR turns|triggered"] = "by design: it happens at once",
            ["CASH|FOR turns|triggered"] = "by design: it happens at once",
            ["DETONATE|FOR turns|triggered"] = "by design: it happens at once",
            ["RELEASE|FOR turns|triggered"] = "by design: it happens at once",
            ["SWING|FOR turns|triggered"] = "by design: SWING is this swing; GRANT ... FOR turns n covers later turns",
            ["CRITFACE|FOR turns|triggered"] = "by design: CRITFACE lasts the fight; GRANT CRIT n FOR turns k covers a short window",
            ["AMPLIFY|FOR turns|triggered"] = "gap: these last the fight or dungeon; no n-turn window",
            ["RANK|FOR turns|triggered"] = "gap: these last the fight or dungeon; no n-turn window",
            ["REWRITE|FOR turns|triggered"] = "gap: these last the fight or dungeon; no n-turn window",
            ["SHUFFLE|FOR turns|triggered"] = "gap: these last the fight or dungeon; no n-turn window",
            ["CHARGE|FOR turns|triggered"] = "by design: charges are a count on the owner, not a timed bonus",
            ["PLAY|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["CASH|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["DETONATE|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["RELEASE|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["PAY|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["CLEANSE|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["IMMUNE|PER|triggered"] = "by design: it reads its written amount (CASH / DETONATE scale with the store they spend)",
            ["PLAY|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["CASH|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["DETONATE|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["RELEASE|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["PAY|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["CLEANSE|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["IMMUNE|ALL target|triggered"] = "by design: it acts on your own side or your next swing",
            ["PLAY|FOR dungeon|triggered"] = "by design: it happens at once",
            ["CASH|FOR dungeon|triggered"] = "by design: it happens at once",
            ["DETONATE|FOR dungeon|triggered"] = "by design: it happens at once",
            ["RELEASE|FOR dungeon|triggered"] = "by design: it happens at once",
            ["DAMAGE|FOR dungeon|triggered"] = "by design: it happens at once",
            ["PAY|FOR dungeon|triggered"] = "by design: it happens at once",
            ["CLEANSE|FOR dungeon|triggered"] = "by design: it happens at once",
            ["IMMUNE|FOR dungeon|triggered"] = "by design: a lasting immunity is a passive line (WHILE -> IMMUNE x)",
            ["sys|Max HP|event"] = "gap: nothing fires when your max HP changes",
            ["sys|Class points|change"] = "by design: level, XP and class points come from fights and level-ups, not rules",
            ["sys|Level and XP|change"] = "by design: level, XP and class points come from fights and level-ups, not rules",
            ["sys|Class points|event"] = "by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments",
            ["sys|Skill tree|event"] = "by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments",
            ["sys|Gear|event"] = "by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments",
            ["sys|Other rules|event"] = "gap: no event when another rule fires (\"each time one of your item lines fires\")",
            ["sys|Loot|event"] = "gap: no event when loot drops (loot rolls after the dungeon)",
            ["ONDUNGEONSTART|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONDUNGEONSTART|Enemy"] = "by design: no enemy is alive then",
            ["ONDUNGEONSTART|Room"] = "by design: no enemy is alive then",
            ["ONDUNGEONCLEAR|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONDUNGEONCLEAR|Enemy"] = "by design: no enemy is alive then",
            ["ONDUNGEONCLEAR|Room"] = "by design: no enemy is alive then",
            ["ONLEVELUP|Card"] = "by design: it happens off the card's swing; write it on an item or skill",
            ["ONLEVELUP|Enemy"] = "by design: no enemy is alive then",
            ["ONLEVELUP|Room"] = "by design: no enemy is alive then",
            ["SKIPROOM|Enemy|triggered"] = "by design: the path through the dungeon is the hero's",
            ["SKIPROOM|Room|triggered"] = "by design: the path through the dungeon is the hero's",
            ["FIND|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["FIND|Enemy|passive"] = "by design: loot is the hero's",
            ["FIND|Room|passive"] = "by design: loot is the hero's",
            ["LOOTLEVEL|Card|passive"] = "by design: a card is only up during its own swing; standing effects belong on items and skills",
            ["LOOTLEVEL|Enemy|passive"] = "by design: loot is the hero's",
            ["LOOTLEVEL|Room|passive"] = "by design: loot is the hero's",
            ["REWRITE|PER|triggered"] = "by design: not an amount",
            ["SHUFFLE|PER|triggered"] = "by design: not an amount",
            ["NEXTROOM|PER|triggered"] = "by design: not an amount",
            ["SKIPROOM|PER|triggered"] = "by design: not an amount",
            ["REWRITE|ALL target|triggered"] = "by design: the owner word picks whose lines (FOE for the other side)",
            ["SHUFFLE|ALL target|triggered"] = "by design: the owner word picks whose lines (FOE for the other side)",
            ["NEXTROOM|ALL target|triggered"] = "by design: it acts on the dungeon, not a target",
            ["SKIPROOM|ALL target|triggered"] = "by design: it acts on the dungeon, not a target",
            ["NEXTROOM|FOR dungeon|triggered"] = "by design: it changes the next room once",
            ["SKIPROOM|FOR dungeon|triggered"] = "by design: it changes the next room once",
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
            ["REFLECT|ALL target|triggered"] = "by design: REFLECT answers the attacker; DAMAGE n ALL is area damage",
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

        /// <summary>Every cell of the four grids.</summary>
        public static IEnumerable<Cell> Cells()
        {
            foreach (var (system, read, change, evt) in Systems)
            {
                yield return new Cell($"sys|{system}|read", system, "read", read != null && CrossWireRule.Parse(read, "grid") != null);
                yield return new Cell($"sys|{system}|change", system, "change", change != null && CrossWireRule.Parse(change, "grid") != null);
                yield return new Cell($"sys|{system}|event", system, "event", evt != null && CrossWireRule.Parse(evt, "grid") != null);
            }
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
                    yield return new Cell($"{verb}|{name}|triggered", verb + " (triggered)", name, Probe("ONCONNECT -> ", sample, name, suffix));
            // Passive lines take PER only (a target word or span means nothing on a standing line).
            foreach (var (verb, sample) in Passive)
                foreach (var (name, suffix) in Modifiers.Take(1))
                    yield return new Cell($"{verb}|{name}|passive", verb + " (passive)", name, Probe("WHILE -> ", sample, name, suffix));
        }

        /// <summary>The samples themselves must parse (a broken sample would read as a column of "no").</summary>
        public static IEnumerable<string> BrokenSamples() =>
            Triggered.Where(t => CrossWireRule.Parse("ONCONNECT -> " + t.Sample, "grid") == null).Select(t => t.Verb + " (triggered)")
                .Concat(Passive.Where(p => CrossWireRule.Parse("WHILE -> " + p.Sample, "grid") == null).Select(p => p.Verb + " (passive)"))
                .Concat(Systems.SelectMany(x => new[] { x.Read, x.Change, x.Event }.Where(l => l != null && CrossWireRule.Parse(l, "grid") == null)
                    .Select(l => x.System + ": " + l)));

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
            sb.AppendLine("A rule reads one system (or hears its event) and changes another, so a system can affect every system that");
            sb.AppendLine("is changeable once it is readable or raises an event.");
            sb.AppendLine();
            Table(sb, "Systems", cells.Where(c => c.Key.StartsWith("sys|", StringComparison.Ordinal)).ToList());
            Table(sb, "Events by owner", cells.Where(c => c.Key.Split('|').Length == 2).ToList());
            Table(sb, "Verbs by owner", cells.Where(c => !c.Key.StartsWith("sys|", StringComparison.Ordinal) && c.Key.Split('|').Length == 3 && Owners.Any(o => OwnerName(o) == c.Column)).ToList());
            Table(sb, "Verbs by modifier", cells.Where(c => !c.Key.StartsWith("sys|", StringComparison.Ordinal) && c.Key.Split('|').Length == 3 && Modifiers.Any(m => m.Name == c.Column)).ToList());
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
