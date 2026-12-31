using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// What each rule owner can hear and do (wiring audit 2026-11-27, Documentation/RULE_WIRING.md). One table
    /// read by the linter (<see cref="RuleLint"/>) and the generated reference (<see cref="RuleReference"/>), so what the
    /// docs say, what the linter flags and what the engine runs stay the same.
    /// </summary>
    public static class RuleCapabilities
    {
        /// <summary>
        /// Events a card never hears: its rules fire on its own swing (and on a miss while it is up), and these happen on
        /// someone else's swing or outside any swing.
        /// </summary>
        public static readonly string[] CardUnreachableEvents =
            { "ONTAKEHIT", "ONENEMYACT", "ONFIGHTSTART", "ONTURN", "ONSUFFER", "ONDODGE", "ONEACHHITTAKEN", "ONLETHAL", "ONFIGHTEND", "ONROOMENTER", "ONTICK", "ONTICKTAKEN", "ONDUNGEONSTART", "ONDUNGEONCLEAR", "ONLEVELUP", "ONDEATH" };

        /// <summary>Passive verbs only worn items and learned skills use (they change gear, tags, ranks or other rules).</summary>
        public static readonly string[] OwnerOnlyPassiveVerbs = { "TAGAS", "RANK", "SETCOUNT", "EXEMPT", "DROP", "MINTBONUS", "POTENCY", "COUNTAS", "IMMUNE", "CONVERT", "MUTE", "TAKEN", "MAXHP", "FIND", "LOOTLEVEL", "STRIPSLOT" };

        /// <summary>One line per verb: what it does, and who can use it.</summary>
        public static readonly IReadOnlyList<(string Verb, string Kind, string Does, string Owners)> Verbs = new[]
        {
            ("ADD", "triggered", "adds n to one of your stores (a resource, a currency, a fight counter)", "all"),
            ("APPLY", "triggered", "puts n of a status on the target; `APPLY status n ALL|RANDOM|LOWEST` = every living enemy in the room / a random one / the lowest HP %", "all"),
            ("HEAL", "triggered", "heals n% max HP, n% of the damage, or n HP (`HEAL n HP`)", "all"),
            ("REFLECT", "triggered", "deals n% of the hit (or n flat) back", "all"),
            ("SPEND", "triggered", "spends n (or all) of a store, raising ONCASH", "all"),
            ("GRANT", "triggered", "a bonus on coming rolls, slots, the swing, the fight or the dungeon (`GRANT stat n[%] FOR rolls|slots|swing|fight|dungeon [k]`, timing words); ADVANTAGE / DISADVANTAGE roll 2d20. `NEXT stat n [FOR k]` (= FOR rolls k) and `BUFF stat n FOR fight|dungeon` are older spellings", "all"),
            ("NEXTROLL", "triggered", "your next natural roll is n", "all"),
            ("CRITFACE", "triggered", "crit on natural n+ this fight", "all"),
            ("STRIP", "triggered", "changes the strip (repeat, stop, jump, loop, skip, shuffle, random, disable, replace_next); `STRIP anchor[:n]` puts Anchor on you: your next turn starts the sequence from that slot (n, or the card's own slot)", "all"),
            ("RETRIGGER", "triggered", "replays a strip card after your next hit (next, opener, finisher, slot:n, tag:x); queued in order, 3 at most", "all"),
            ("PLAY", "triggered", "swings a named card after your next hit, on the strip or not", "all"),
            ("SWING", "triggered", "this swing's damage / speed / AMP n% (lands before damage); `SWING CARD n%` adds n points to the card's own damage %", "all"),
            ("CASH", "triggered", "spends a store for a payout; on a card it is % of the hit, on items and skills the damage lands on your next hit", "all"),
            ("DETONATE", "triggered", "spends the target's largest status (as CASH)", "all"),
            ("RELEASE", "triggered", "pulls every queued buff onto the swing at +n% (items and skills: your next swing)", "all"),
            ("DAMAGE / ARMOR / SPEED / HIT / COMBO / CRIT / AMP / MULTIHIT / STR..INT", "passive", "WHILE: a standing bonus while the conditions hold", "all"),
            ("TAGAS", "passive", "the swing counts as having a tag", "items, skills"),
            ("RANK", "passive or triggered", "+n effective rank on a learned skill node: while worn (`WHILE -> RANK node n`), or from an event for the fight / dungeon (`ONKILL -> RANK node n [FOR dungeon]`)", "passive: items, skills; triggered: all"),
            ("AMPLIFY", "passive or triggered", "the named owner's rule amounts are n% stronger: ITEMS, SKILLS, SETS, CARDS, a slot (WEAPON, HEAD, BODY, LEGS, FEET), TAG:x (cards with the tag), or SELF (from an event: the rule's own owner). From an event it lasts the fight (or `FOR dungeon`)", "all (SELF: triggered)"),
            ("CHARGE", "triggered", "+n (or -n) charges on the rule's own owner for the fight (or `FOR dungeon`); its lines read them as CHARGES", "all"),
            ("MUTE", "passive or triggered", "the other side's rules of that owner do nothing: ITEMS, SKILLS, SETS, CARDS, a slot (WEAPON, HEAD, BODY, LEGS, FEET), ENEMY, ROOM, ALL, TAG:x. Passive while its conditions hold; from an event for the fight (or `FOR dungeon`)", "items, skills, enemies, rooms (cards: triggered)"),
            ("IMMUNE", "passive", "a status (or `all`) the other side puts on you does not land", "items, skills, enemies, rooms"),
            ("CONVERT", "passive", "`CONVERT bleed [INTO] poison`: statuses of that kind you put on someone land as the other", "items, skills, enemies, rooms"),
            ("SETCOUNT", "passive", "the piece counts n more toward its material set", "items, skills"),
            ("EXEMPT", "passive", "a miss does not end STREAK / COMBO", "items, skills"),
            ("COUNTAS", "triggered", "a combat event also counts as another (one hop)", "items, skills"),
            ("DROP / MINTBONUS / POTENCY", "passive", "loot material share / +n per mint / DoT strength", "items, skills"),
            ("BLOCK", "triggered", "`BLOCK n [PER ...]`: rolls 1d(n x PER) and gains that much block (the `block` store; lines fired by the same combat event roll together and only the highest stays): damage taken comes off block before armor. Lasts one turn (your next turn and at least one more enemy action)", "items, skills, sets (heroes)"),
            ("DAMAGE", "triggered", "`DAMAGE n | n% [PER ...] [ALL|RANDOM|LOWEST]`: damage to the target (n% = of the event's amount), past armor", "all"),
            ("PAY", "triggered", "`PAY n | n%`: lose n HP (n% of max HP), never the last; raises ONSELFCOST. `-> PAY 5 THEN ...` pays first", "all"),
            ("CLEANSE", "triggered", "`CLEANSE status|all [n|all]`: takes statuses off yourself (no ONCASH)", "all"),
            ("IMMUNE (triggered)", "triggered", "`IMMUNE status|all FOR turns n`: immune for n of your turns", "all"),
            ("THEN", "clause", "`-> A THEN B`: B lands only when A took effect (pay-then-do); B has no gates or conditions of its own", "all"),
            ("REWRITE", "triggered", "`REWRITE [FOE] who PART [FROM x] INTO y [FOR dungeon]`: one part of every matching line of that owner changes for the fight. PART: EVENT, STORE, VERB (ADD / APPLY / SPEND / PURGE / STEAL / PASS), TARGET, SPAN, AMOUNT (n% multiplies), IF / GATE (INTO NONE drops them). FOE = the other side's lines", "all"),
            ("SHUFFLE", "triggered", "`SHUFFLE [FOE] who EVENT|STORE|AMOUNT [FOR dungeon]`: that part is dealt out again at random among the owner's lines", "all"),
            ("NEXTROOM", "triggered", "`NEXTROOM AFFIX name` (the next room takes that room affix) / `NEXTROOM ENEMIES -n` (it loses up to n enemies, one stays)", "all"),
            ("SKIPROOM", "triggered", "`SKIPROOM [n]`: pass by the next n rooms (never the last); no fight, no loot from them", "all"),
            ("STATDMG", "passive", "`STATDMG n%`: the damage STR + primary gives is n% higher (adds to Brute Force and every other STATDMG line); `GRANT STATDMG n% FOR rolls|slots|turns|fight|dungeon` adds it for a span", "all"),
            ("STRIPSLOT", "passive", "`STRIPSLOT n`: n more strip slots on top of the weapon's slots, like item slots (no ceiling)", "items, skills"),
            ("FIND / LOOTLEVEL", "passive", "magic find +n / loot level of drops +n", "items, skills"),
            ("PURGE", "triggered", "`PURGE store n|all`: takes up to n of a status or resource off the target", "all"),
            ("STEAL", "triggered", "`STEAL store n|all`: takes it off the target and adds what it took to you", "all"),
            ("PASS", "triggered", "`PASS store n|all`: moves yours onto the target (IMMUNE / resist / CONVERT apply; raises ONSTATUSAPPLY)", "all"),
            ("TAKEN", "passive", "`TAKEN -n%`: damage you take from hits and damage-over-time ticks is n% lower (+n% = more)", "items, skills, enemies, rooms"),
            ("MAXHP", "passive", "`MAXHP n | n%`: more max HP (flat, or % of your max HP); `GRANT MAXHP n[%] FOR fight|dungeon` raises it for the span and heals what it adds", "items, skills (heroes)"),
        };

        /// <summary>Self keys (IF key op n, PER key): what each reads.</summary>
        public static readonly IReadOnlyList<(string Key, string Reads)> SelfKeys = new[]
        {
            ("HP / MISSINGHP", "your HP % / missing HP %"),
            ("STR / AGI / TEC / INT", "your effective attribute"),
            ("PRIMARY", "your highest attribute"),
            ("BARBARIAN / WARRIOR / ROGUE / WIZARD", "class points you have put into that class"),
            ("RANK:node_id", "your effective rank on a skill node (worn RANK lines included)"),
            ("ROLL / TOTAL / LASTROLL", "this natural roll / this roll with bonuses / your latest natural roll"),
            ("HITAT / COMBOAT / CRITAT", "the roll you need right now to hit / to combo / to crit"),
            ("MARGIN", "this roll's total minus the combo threshold (negative = short)"),
            ("STEP / SLOT / SLOTS / SLOTSLEFT / EXTRASLOTS", "combo step, this card's 1-based strip slot, strip length, slots after this card, extra slots"),
            ("LENGTH / EXTRAHITS", "the swing's action length / its extra hits"),
            ("HITSTREAK / TURN", "connects in a row / your turns this fight"),
            ("SPENT", "the event's amount (units spent on ONCASH, units gained on ONGAIN)"),
            ("AMOUNT / AMOUNTPCT", "the event's amount (damage dealt or taken, HP healed, units) / as % of your max HP"),
            ("DEALT / TAKEN", "damage you dealt / took in this event (0 when it is the other kind)"),
            ("HIT", "the hit's number in its swing (1..n) on ONEACHHIT / ONEACHHITTAKEN"),
            ("COUNT:event", "times that event fired for you this fight (`IF COUNT:ONTAKEHIT>=3`, `PER COUNT:ONCOMBO`)"),
            ("LEVEL", "your level"),
            ("HITS / CRITS / MISSES / HITSTAKEN / DEALTSUM / TAKENSUM", "this fight's tallies: hits you landed, crits, misses, hits taken, damage dealt and taken by hits"),
            ("KILLS", "kills this dungeon"),
            ("OVERKILL / OVERHEAL / OVERFLOW", "the resolving event's leftover: damage past a kill, heal past max HP, units past a store's cap"),
            ("MUTED", "how many of your owners are muted"),
            ("MAXHP / ARMOR / FIND", "your max HP / your armor / your gear's magic find"),
            ("DEPTH / ROOMS / ROOMSLEFT / CLEARED / DLEVEL", "this room's number in the dungeon / rooms in it / rooms after this one / rooms cleared this dungeon / the dungeon's level (0 outside a dungeon)"),
            ("CHARGES", "charges on this rule's own owner (an item, node, set or card), from CHARGE"),
            ("FULLEST / DISTINCT", "units in your fullest material store / distinct worn materials"),
            ("<store>", "units of any of your stores (harden, focus, RAGE, loaded, ...)"),
        };

        /// <summary>Condition subjects (IF ...).</summary>
        public static readonly IReadOnlyList<(string Form, string Reads)> Conditions = new[]
        {
            ("key op n", "a self key or store (`IF HP<50`, `IF RANK:b-lvl2>=2`, `IF MARGIN>=0`)"),
            ("NOT cond / cond OR cond", "negation / alternatives; OR binds tighter than AND (`IF TARGET bleed OR TARGET burn AND HP<50`)"),
            ("TARGET status [op n] / TARGET HP op n", "the target's status units / HP %"),
            ("TARGET DISTINCT / UNITS / MISSINGHP / MAXHP / MUTED", "statuses the target has / its status units summed / its missing HP % / max HP / muted owners (also in PER TARGET x)"),
            ("ACTION name / TAG tag / CLASS class / WEAPON type", "this swing's card (name with _ for spaces), a tag it has or counts as, its class, your weapon"),
            ("PREV tag / NEXT tag", "the swing before this one has the tag / the strip card after this one has it"),
            ("PREFIX tag", "the enemy's spawn prefix"),
            ("WORN tag [op n]", "worn pieces of a material or with a tag (`IF WORN bone>=2`)"),
            ("FOE key op n / FOE key op key", "the other side's own values (`IF FOE STEP>=3`, `IF HITSTREAK>FOE HITSTREAK`); `PER FOE key`"),
            ("ROOM x / DUNGEON x / REGION x", "the room you are in (its affix, theme, type or a terrain tag), the dungeon (theme or name), its region"),
            ("key op key / key op TARGET x", "value against value: `IF STR>AGI`, `IF harden>=FULLEST`, `IF HP<TARGET HP`, `IF harden>TARGET bleed`, `IF TARGET bleed>=harden`"),
        };

        /// <summary>PER sources.</summary>
        public static readonly IReadOnlyList<(string Form, string Reads)> Per = new[]
        {
            ("PER key [div] / PER SELF key [div]", "a self key or store, divided by div"),
            ("PER TARGET status", "the target's units of a status"),
            ("PER WORN tag / PER TAGS tag", "worn pieces with the tag / gear, strip and hybrid partners with it"),
            ("PER QUALITY a|b", "item quality"),
        };

        /// <summary>Events an enemy's written lines never hear (hero turn and room flow).</summary>
        /// <remarks>Room flow happens while no enemy is alive to hear it.</remarks>
        public static readonly string[] EnemyUnreachableEvents = { "ONROOMSCLEARED", "ONFIGHTEND", "ONROOMENTER", "ONDUNGEONSTART", "ONDUNGEONCLEAR", "ONLEVELUP" };

        public static bool EventReachable(RuleOwnerKind owner, string when)
        {
            string token = TriggerEvents.TryGet(when, out var def) ? def.Token : (when ?? "").Split(':')[0].ToUpperInvariant();
            // ONMATERIAL needs a material: worn pieces and skill nodes in a material branch (2026-11-29).
            if (token == MaterialTrigger.Token)
                return owner is RuleOwnerKind.Item or RuleOwnerKind.Skill;
            return owner switch
            {
                RuleOwnerKind.Action => !CardUnreachableEvents.Contains(token, StringComparer.OrdinalIgnoreCase),
                RuleOwnerKind.Enemy or RuleOwnerKind.Room => !EnemyUnreachableEvents.Contains(token, StringComparer.OrdinalIgnoreCase),
                _ => true
            };
        }

        public static bool VerbAllowed(RuleOwnerKind owner, string verb, bool passive = true)
        {
            if (owner is RuleOwnerKind.Enemy or RuleOwnerKind.Room)
                return passive
                    ? EnemyRules.EnemyPassiveVerbs.Contains(verb, StringComparer.OrdinalIgnoreCase)
                    : EnemyRules.EnemyVerbs.Contains(verb, StringComparer.OrdinalIgnoreCase);
            if (owner != RuleOwnerKind.Action)
                return true;
            if (verb.Equals("BLOCK", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!passive && verb is "RANK" or "MUTE" or "IMMUNE")
                return true;
            return !OwnerOnlyPassiveVerbs.Contains(verb, StringComparer.OrdinalIgnoreCase);
        }
    }
}
