using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace RPGGame.Combat.Rules
{
    /// <summary>Who a rule belongs to (D6.12 owner order: action card, its item, other items, sets, skills; D6.15 enemy, room).</summary>
    public enum RuleOwnerKind
    {
        Action,
        Item,
        Set,
        Skill,
        Enemy,
        Room,
        /// <summary>A dungeon identity's hero lines (2026-11-29).</summary>
        Dungeon
    }

    /// <summary>A rule's owner: kind, display name and its place in the D6.12 owner order (lower resolves first).</summary>
    public sealed class RuleOwner
    {
        public RuleOwner(RuleOwnerKind kind, string name, int order, Item? item = null, SkillTreeNodeDefinition? node = null)
        {
            Kind = kind;
            Name = name;
            Order = order;
            Item = item;
            Node = node;
        }

        public RuleOwnerKind Kind { get; }
        public string Name { get; }
        public int Order { get; }
        /// <summary>The worn piece, for item-owned rules.</summary>
        public Item? Item { get; }
        /// <summary>The skill node, for skill-owned rules.</summary>
        public SkillTreeNodeDefinition? Node { get; }
    }

    /// <summary>One active rule with its owner and its position on the owner's card (written order).</summary>
    public sealed class RuleEntry
    {
        public RuleEntry(CrossWireRule rule, RuleOwner owner, int index)
        {
            Rule = rule;
            Owner = owner;
            Index = index;
        }

        public CrossWireRule Rule { get; }
        public RuleOwner Owner { get; }
        /// <summary>Position among the owner's rules, as written.</summary>
        public int Index { get; }

        /// <summary>D6.12 phase: 0 = gains (MINT, ADD, APPLY) resolve first; 1 = everything else.</summary>
        public int Phase => Rule.Coded != null ? Rule.CodedPhase : Rule.Verb is "ADD" or "APPLY" ? 0 : 1;
    }

    /// <summary>
    /// The hero's active rules in owner order (Documentation/CORE_DESIGN_PASS_2026-11-17.md D6.12), cached per hero and
    /// rebuilt only when worn items, learned ranks or the skill trees change. Every rule reader (triggered dispatch,
    /// passives, aliases, exemptions, tag aliases) goes through it.
    /// <list type="number">
    /// <item>worn items: Weapon, Head, Body, Legs, Feet (the item that granted the swing's card moves to the front at
    /// dispatch time, <see cref="RuleEngine"/>)</item>
    /// <item>skill nodes in tree order: Core, then the material branches, then Rite; by tier, then position in the tree;
    /// never learn order (a node's coded rules, <see cref="SkillRules"/>, after its written ones)</item>
    /// </list>
    /// Material sets own no rules since material currencies were removed (2026-12-03); <see cref="SetOrder"/> is kept
    /// so owner orders stay stable.
    /// </summary>
    public static class RuleBook
    {
        /// <summary>Owner order bases: action card &lt; items &lt; sets &lt; skills &lt; enemy &lt; room.</summary>
        public const int ActionOrder = 0, ItemOrder = 100, SetOrder = 500, SkillOrder = 1000, EnemyOrder = 100_000, RoomOrder = 200_000, DungeonOrder = 300_000;

        private sealed class Book
        {
            public long Signature = long.MinValue;
            public bool Building;
            public IReadOnlyList<RuleEntry> Entries = Array.Empty<RuleEntry>();
            /// <summary>Some entry is a passive MUTE line (the foe's book is filtered while it holds).</summary>
            public bool HasMute;
            /// <summary>Some entry is a passive MAXHP line (2026-11-29).</summary>
            public bool HasMaxHp;
            /// <summary>Some entry reads a COUNT:event tally (2026-11-29): combat events are counted only then.</summary>
            public bool HasCount;
        }

        private static readonly ConditionalWeakTable<Character, Book> _books = new();

        /// <summary>Equipped slots in owner order (Weapon first, D6.12).</summary>
        public static IEnumerable<(Item? Item, int Slot)> SlotsInOrder(Character hero)
        {
            var eq = hero.Equipment;
            if (eq == null)
                yield break;
            yield return (eq.Weapon, 0);
            yield return (eq.Head, 1);
            yield return (eq.Body, 2);
            yield return (eq.Legs, 3);
            yield return (eq.Feet, 4);
        }

        /// <summary>The hero's active rules, sorted by owner order then written order.</summary>
        public static IReadOnlyList<RuleEntry> For(Character hero) => Rewrites.Apply(hero, Mutes.Filter(hero, Raw(hero)));

        /// <summary>True when <paramref name="hero"/>'s book has a passive MUTE line (cached; built on first ask).</summary>
        public static bool HasPassiveMute(Character hero)
        {
            if (!_books.TryGetValue(hero, out var book) || book.Signature == long.MinValue)
                Raw(hero);
            return _books.TryGetValue(hero, out book) && book.HasMute;
        }

        private static bool IsCount(string? key) => key != null && key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.OrdinalIgnoreCase);

        private static bool ReadsCount(CrossWireRule r) =>
            IsCount(r.Per?.Arg) || r.Conditions.Any(c => IsCount(c.Key) || IsCount(c.RefKey) || c.Or?.Any(o => IsCount(o.Key) || IsCount(o.RefKey)) == true);

        /// <summary>
        /// Marks the events <paramref name="rule"/>'s COUNT:event keys name (its conditions, OR alternatives, PER, store and
        /// THEN, recursively) as counted (<see cref="CrossWireRule.CountedEvents"/>), so combat events are tallied for them.
        /// Called where rule lists are built: each rule book build and each card's written rules (the parser has no side
        /// effects).
        /// </summary>
        internal static void RegisterCounts(CrossWireRule? rule)
        {
            for (var r = rule; r != null; r = r.Then)
            {
                RegisterCount(r.Per?.Arg);
                RegisterCount(r.Store);
                foreach (var c in r.Conditions)
                    RegisterCount(c);
            }
        }

        private static void RegisterCount(RuleCondition c)
        {
            RegisterCount(c.Key);
            RegisterCount(c.RefKey);
            if (c.Or != null)
                foreach (var o in c.Or)
                    RegisterCount(o);
        }

        private static void RegisterCount(string? key)
        {
            if (key != null && key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal) && key.Length > CrossWireRule.CountKeyPrefix.Length)
                CrossWireRule.CountedEvents.TryAdd(key[CrossWireRule.CountKeyPrefix.Length..], 0);
        }

        /// <summary>True when <paramref name="hero"/>'s book reads a COUNT:event tally.</summary>
        public static bool HasCount(Character hero)
        {
            Raw(hero);
            return _books.TryGetValue(hero, out var book) && book.HasCount;
        }

        /// <summary>True when <paramref name="hero"/>'s book has a passive MAXHP line (the book is current).</summary>
        public static bool HasMaxHp(Character hero)
        {
            Raw(hero);
            return _books.TryGetValue(hero, out var book) && book.HasMaxHp;
        }

        /// <summary>The book with nothing muted.</summary>
        public static IReadOnlyList<RuleEntry> Raw(Character hero)
        {
            var book = _books.GetValue(hero, _ => new Book());
            long sig = Signature(hero);
            if (sig == book.Signature || book.Building)
                return book.Entries;
            book.Building = true;
            try
            {
                book.Entries = Build(hero);
                book.HasMute = book.Entries.Any(e => e.Rule.IsPassive && e.Rule.Verb == "MUTE");
                book.HasMaxHp = book.Entries.Any(e => e.Rule.IsPassive && e.Rule.Verb == "MAXHP");
                book.HasCount = book.Entries.Any(e => ReadsCount(e.Rule));
                foreach (var e in book.Entries)
                    RegisterCounts(e.Rule);
                book.Signature = sig;
            }
            finally
            {
                book.Building = false;
            }
            return book.Entries;
        }

        /// <summary>Drops every cached book (tests, data reloads).</summary>
        public static void Invalidate(Character? hero = null)
        {
            if (hero != null)
                _books.Remove(hero);
            else
                _books.Clear();
            _treeOrder = null;
        }

        /// <summary>Written lines (<c>;</c>-separated) as entries of one owner; lines that do not parse are logged and left out.</summary>
        private static void AddWritten(List<RuleEntry> list, string text, RuleOwner owner)
        {
            int k = 0;
            foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var rule = CrossWireRule.Parse(part, owner.Name);
                if (rule == null)
                {
                    RPGGame.DebugLogger.WriteCombatDebug("RuleBook", $"{owner.Name}: rule '{part}' does not parse and is ignored");
                    continue;
                }
                list.Add(new RuleEntry(rule, owner, k++));
            }
        }

        private static long Signature(Character hero)
        {
            unchecked
            {
                long h = CrossWires.ModifierSignatureOf(hero);
                // The room's and dungeon's hero lines join the book (2026-11-29).
                if (hero is not Enemy)
                {
                    h = h * 31 + RuntimeHelpers.GetHashCode(DungeonContext.RoomOf(hero)?.RoomAffix ?? (object)"");
                    h = h * 31 + RuntimeHelpers.GetHashCode(DungeonContext.Current(hero) ?? (object)"");
                }
                h = h * 31 + RuntimeHelpers.GetHashCode(SkillTreeService.Trees);
                h = h * 31 + RuntimeHelpers.GetHashCode(RPGGame.Data.MaterialBuildsLoader.GetAll());
                return h;
            }
        }

        private static List<RuleEntry> Build(Character hero)
        {
            // Enemies: their written lines only (2026-11-28); the fixed on-hit / start shapes keep their own path.
            if (hero is Enemy enemy)
                return EnemyRules.Written(enemy, CombatEnvironmentContext.CurrentRoom);
            var list = new List<RuleEntry>();
            foreach (var (item, slot) in SlotsInOrder(hero))
            {
                if (item == null)
                    continue;
                var owner = new RuleOwner(RuleOwnerKind.Item, item.Name ?? "item", ItemOrder + slot, item: item);
                int i = 0;
                // ONMATERIAL lines fire on the piece's material event (2026-11-29).
                foreach (var rule in CrossWires.ItemRules(item))
                    list.Add(new RuleEntry(MaterialTrigger.Bind(rule, item.Material), owner, i++));
            }
            foreach (var (node, rules) in CrossWires.LearnedNodeRuleGroups(hero))
            {
                var owner = new RuleOwner(RuleOwnerKind.Skill, node.Name ?? node.Id, SkillOrder + TreePosition(node), node: node);
                int i = 0;
                foreach (var rule0 in rules)
                    list.Add(new RuleEntry(MaterialTrigger.Bind(rule0, node.Branch), owner, i++));
            }
            // Coded skill rules (conversion rows, hybrid trees, per-rank pack mods) after the node's written rules.
            var codedIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var (node, rule) in SkillRules.Coded(hero))
            {
                var owner = new RuleOwner(RuleOwnerKind.Skill, node.Name ?? node.Id, SkillOrder + TreePosition(node), node: node);
                // Line index 100 + n: after the node's written lines, one index per coded rule.
                int n = codedIndex.GetValueOrDefault(node.Id);
                codedIndex[node.Id] = n + 1;
                list.Add(new RuleEntry(rule, owner, 100 + n));
            }
            // The room's and the dungeon's hero lines while the hero is there (2026-11-29).
            if (DungeonContext.RoomOf(hero)?.RoomAffix is { } roomAffix && !string.IsNullOrWhiteSpace(roomAffix.HeroRules))
                AddWritten(list, roomAffix.HeroRules, new RuleOwner(RuleOwnerKind.Room, roomAffix.Name ?? "room", RoomOrder));
            if (DungeonContext.Identity(hero) is { } identity && !string.IsNullOrWhiteSpace(identity.HeroRules))
                AddWritten(list, identity.HeroRules, new RuleOwner(RuleOwnerKind.Dungeon, identity.Theme ?? "dungeon", DungeonOrder));
            // Stable: owner order, then written order.
            return list.OrderBy(e => e.Owner.Order).ThenBy(e => e.Index).ToList();
        }

        // ------------------------------------------------------------------ tree order

        private static Dictionary<string, int>? _treeOrder;
        private static object? _treeOrderFor;

        /// <summary>A node's place in tree order: tree, then Core / material branches / Rite, then tier, then position.</summary>
        public static int TreePosition(SkillTreeNodeDefinition node)
        {
            var trees = SkillTreeService.Trees;
            if (_treeOrder == null || !ReferenceEquals(_treeOrderFor, trees))
            {
                var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                int p = 0;
                foreach (var tree in trees?.Trees ?? new List<SkillTreeDefinition>())
                {
                    var ordered = tree.Nodes.Select((n, i) => (n, i))
                        .OrderBy(x => BranchRank(x.n.Branch)).ThenBy(x => x.n.Tier).ThenBy(x => x.i);
                    foreach (var (n, _) in ordered)
                        map.TryAdd(n.Id, p++);
                }
                _treeOrder = map;
                _treeOrderFor = trees;
            }
            return _treeOrder.TryGetValue(node.Id, out int pos) ? pos : _treeOrder.Count;
        }

        private static int BranchRank(string? branch) => branch?.Trim().ToLowerInvariant() switch
        {
            "core" => 0,
            "rite" => 2,
            "confluence" => 3,
            _ => 1
        };
    }
}
