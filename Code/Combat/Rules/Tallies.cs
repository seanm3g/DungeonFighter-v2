using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Counts and leftovers for rule keys (2026-11-29, Documentation/RULE_WIRING.md):
    /// <list type="bullet">
    /// <item>Fight tallies: <c>HITS</c> (hits you landed), <c>CRITS</c>, <c>MISSES</c>, <c>HITSTAKEN</c>, <c>DEALTSUM</c> (damage
    /// your hits dealt), <c>TAKENSUM</c> (damage hits dealt you). Dungeon tally: <c>KILLS</c>.</item>
    /// <item>Leftovers of the event resolving now: <c>OVERKILL</c> (damage past the HP a killing blow needed),
    /// <c>OVERHEAL</c> (heal past max HP), <c>OVERFLOW</c> (units past a store's cap).</item>
    /// </list>
    /// </summary>
    public static class Tallies
    {
        private sealed class Counts
        {
            public readonly Dictionary<string, int> Fight = new(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, int> Dungeon = new(StringComparer.OrdinalIgnoreCase);
        }

        public static readonly string[] FightKeys = { "HITS", "CRITS", "MISSES", "HITSTAKEN", "DEALTSUM", "TAKENSUM" };
        public static readonly string[] DungeonKeys = { "KILLS" };
        public static readonly string[] LeftoverKeys = { "OVERKILL", "OVERHEAL", "OVERFLOW" };

        private static readonly ConditionalWeakTable<Actor, Counts> _counts = new();

        /// <summary>The latest killing blow's overkill, heal's overheal and add's overflow (read by the rules they set off).</summary>
        public static int LastOverkill, LastOverheal, LastOverflow;

        public static void Count(Actor? who, string key, int n = 1)
        {
            if (who == null || n == 0)
                return;
            var c = _counts.GetOrCreateValue(who);
            var table = Array.IndexOf(DungeonKeys, key) >= 0 ? c.Dungeon : c.Fight;
            table[key] = table.GetValueOrDefault(key) + n;
        }

        public static int Get(Actor who, string key)
        {
            switch (key)
            {
                case "OVERKILL": return LastOverkill;
                case "OVERHEAL": return LastOverheal;
                case "OVERFLOW": return LastOverflow;
            }
            if (!_counts.TryGetValue(who, out var c))
                return 0;
            return (Array.IndexOf(DungeonKeys, key) >= 0 ? c.Dungeon : c.Fight).GetValueOrDefault(key);
        }

        public static bool IsKey(string key) =>
            Array.IndexOf(FightKeys, key) >= 0 || Array.IndexOf(DungeonKeys, key) >= 0 || Array.IndexOf(LeftoverKeys, key) >= 0;

        /// <summary>A hit landed (any hit, before rule listeners are checked).</summary>
        public static void Hit(Actor source, Actor target, int damage)
        {
            Count(source, "HITS");
            Count(source, "DEALTSUM", damage);
            Count(target, "HITSTAKEN");
            Count(target, "TAKENSUM", damage);
        }

        public static void ResetFight(Actor? who)
        {
            if (who != null && _counts.TryGetValue(who, out var c))
                c.Fight.Clear();
            LastOverkill = LastOverheal = LastOverflow = 0;
        }

        public static void ResetDungeon(Actor? who)
        {
            if (who != null && _counts.TryGetValue(who, out var c))
                c.Dungeon.Clear();
        }
    }
}
