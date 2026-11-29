using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Timed bonuses an enemy's written lines grant itself (2026-11-28): <c>SWING stat n%</c>, <c>GRANT stat n FOR
    /// swing|rolls</c> and a CASH / DETONATE damage payout land on its next swing; <c>GRANT stat n FOR fight|dungeon</c> lasts
    /// the fight (an enemy lives one fight). Stats: DAMAGE (%), SPEED (%), HIT, CRIT. Read through
    /// <see cref="CrossWires.Passive"/> with the enemy's WHILE lines.
    /// </summary>
    public static class EnemyBonuses
    {
        public static readonly string[] Stats = { "DAMAGE", "SPEED", "HIT", "CRIT" };

        private sealed class State
        {
            public readonly Dictionary<string, double> Fight = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Bonuses for the swing in progress (or the next one when none is).</summary>
            public Dictionary<string, double> Next = new(StringComparer.OrdinalIgnoreCase);
            /// <summary>Granted during a swing: they wait for the following one.</summary>
            public Dictionary<string, double> Queued = new(StringComparer.OrdinalIgnoreCase);
            public bool InSwing;
        }

        private static readonly ConditionalWeakTable<Enemy, State> _state = new();

        private static string? Norm(string stat) => stat.ToUpperInvariant() switch
        {
            "DAMAGE" or "DAMAGE_MOD" => "DAMAGE",
            "SPEED" or "SPEED_MOD" => "SPEED",
            "HIT" or "ACCURACY" => "HIT",
            "CRIT" => "CRIT",
            _ => null
        };

        /// <summary>Adds a bonus; false for a stat enemies cannot take (AMP, attributes, COMBO, ...).</summary>
        public static bool Grant(Enemy enemy, string stat, double amount, bool nextSwing, bool dungeon = false)
        {
            string? s = Norm(stat);
            if (s == null || amount == 0)
                return false;
            var st = _state.GetOrCreateValue(enemy);
            var table = !nextSwing ? st.Fight : st.InSwing ? st.Queued : st.Next;
            table[s] = table.GetValueOrDefault(s) + amount;
            return true;
        }

        /// <summary>Fight-long plus next-swing bonus for <paramref name="stat"/>.</summary>
        public static double Get(Enemy enemy, string stat)
        {
            if (!_state.TryGetValue(enemy, out var st))
                return 0;
            string? s = Norm(stat);
            return s == null ? 0 : st.Fight.GetValueOrDefault(s) + st.Next.GetValueOrDefault(s);
        }

        /// <summary>The enemy starts a swing: its next-swing bonuses apply to it.</summary>
        public static void BeginSwing(Enemy enemy)
        {
            if (_state.TryGetValue(enemy, out var st))
                st.InSwing = true;
        }

        /// <summary>The swing ended: its bonuses are used up; those granted during it wait for the next.</summary>
        public static void EndSwing(Enemy enemy)
        {
            if (!_state.TryGetValue(enemy, out var st) || !st.InSwing)
                return;
            st.InSwing = false;
            st.Next = st.Queued;
            st.Queued = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
