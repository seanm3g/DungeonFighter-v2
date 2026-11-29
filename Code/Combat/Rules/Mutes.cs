using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// MUTE (2026-11-28, Documentation/RULE_WIRING.md): one side's rules switching the other side's off.
    /// <list type="bullet">
    /// <item><c>WHILE [IF ...] -> MUTE who</c>: while the line's conditions hold (read on its holder), the holder's foe's rules
    /// of that owner do nothing.</item>
    /// <item><c>EVENT -> MUTE who [FOR dungeon]</c>: the same, from an event, for the rest of the fight (or the dungeon).</item>
    /// </list>
    /// <c>who</c>: ITEMS, SKILLS, SETS, CARDS, a worn slot (WEAPON, HEAD, BODY, LEGS, FEET), ENEMY (an enemy's own lines),
    /// ROOM, ALL, or TAG:x (cards with the tag). A muted owner's rules are left out of its rule book
    /// (<see cref="RuleBook.For"/>), so they neither fire nor give passives; muted cards skip their rules.
    /// </summary>
    public static class Mutes
    {
        private static readonly ConditionalWeakTable<Character, HashSet<string>> _fight = new(), _dungeon = new();
        [ThreadStatic] private static int _depth;

        /// <summary>Mutes <paramref name="who"/> on <paramref name="victim"/> for the fight (or the dungeon).</summary>
        public static void Add(Character victim, string who, string? scope)
        {
            var table = scope == "dungeon" ? _dungeon : _fight;
            table.GetValue(victim, _ => new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(who);
        }

        /// <summary>Lifts a fight mute of <paramref name="who"/> (MUTE ... FOR turns n ending).</summary>
        public static void Remove(Character victim, string who)
        {
            if (_fight.TryGetValue(victim, out var set))
                set.Remove(who);
        }

        public static void ResetFight(Character? c)
        {
            if (c != null)
                _fight.Remove(c);
        }

        public static void ResetDungeon(Character? c)
        {
            if (c != null)
                _dungeon.Remove(c);
        }

        /// <summary>What mutes <paramref name="c"/>'s rules right now (null = nothing).</summary>
        public static HashSet<string>? Active(Character c)
        {
            if (_depth > 0)
                return null;
            HashSet<string>? set = null;
            foreach (var table in new[] { _fight, _dungeon })
                if (table.TryGetValue(c, out var muted) && muted.Count > 0)
                    (set ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).UnionWith(muted);
            if (HeroEventHub.CurrentTarget(c) is Character foe && !ReferenceEquals(foe, c) && RuleBook.HasPassiveMute(foe))
            {
                _depth++;
                try
                {
                    foreach (var e in RuleBook.For(foe))
                        if (e.Rule.IsPassive && e.Rule.Verb == "MUTE" && CrossWires.ConditionsHold(foe, c, e.Rule))
                            (set ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(e.Rule.Store);
                }
                finally
                {
                    _depth--;
                }
            }
            return set;
        }

        /// <summary>True when something mutes an owner reachable as any of <paramref name="targets"/>.</summary>
        public static bool IsMuted(Character? c, HashSet<string> targets)
        {
            if (c == null)
                return false;
            var active = Active(c);
            return active != null && active.Overlaps(targets);
        }

        /// <summary>A card's rules are muted (CARDS, CARD:name, TAG:x, ALL).</summary>
        public static bool IsCardMuted(Actor? source, Action card) =>
            source is Character c && IsMuted(c, CrossWires.TargetsOfCard(card));

        /// <summary>An enemy's own fixed-shape affix rules are muted (ENEMY, ALL).</summary>
        public static bool IsEnemyMuted(Enemy enemy) =>
            IsMuted(enemy, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ENEMY", "ALL" });

        /// <summary>The rule book without muted owners.</summary>
        public static IReadOnlyList<RuleEntry> Filter(Character c, IReadOnlyList<RuleEntry> raw)
        {
            if (raw.Count == 0)
                return raw;
            var active = Active(c);
            if (active == null)
                return raw;
            _depth++;
            try
            {
                return raw.Where(e => !CrossWires.TargetsOf(c, e.Owner).Overlaps(active)).ToList();
            }
            finally
            {
                _depth--;
            }
        }
    }
}
