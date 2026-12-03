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
    public static partial class CrossWires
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
    }
}
