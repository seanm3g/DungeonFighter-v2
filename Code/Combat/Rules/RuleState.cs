using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Per-hero rule state (2026-12-03, CrossWires breakup step 2): the gate counters (EVERY / ONCE / COOLDOWN / LIMIT),
    /// temporary ranks, amplifies and charges from events, and the latest natural roll, split into what ends with the fight
    /// (<see cref="ResetFight"/>) and what ends with the dungeon (<see cref="ResetDungeon"/>). One object per character.
    /// The other per-hero rule subsystems (Mutes, MaxHpBonus, Rewrites, Tallies, DelayedRules, ...) keep their own tables;
    /// <see cref="CrossWires.ResetFight"/> / <see cref="CrossWires.ClearDungeonRuleState"/> reset them all in order.
    /// </summary>
    public sealed class RuleState
    {
        private static readonly ConditionalWeakTable<Character, RuleState> _states = new();

        /// <summary>The hero's rule state (created on first use).</summary>
        public static RuleState For(Character hero) => _states.GetValue(hero, h => new RuleState(h));

        private readonly Character _hero;

        private RuleState(Character hero) => _hero = hero;

        /// <summary>State that ends with the fight.</summary>
        public sealed class FightState
        {
            /// <summary>Gate counters keyed by rule (EVERY counts, ONCE / ONCE PER turn|swing marks, COOLDOWN, LIMIT).</summary>
            public Dictionary<string, int> Gates = new();
            public Dictionary<string, int> Ranks = NewTable<int>();
            public Dictionary<string, double> Amp = NewTable<double>();
            public Dictionary<string, int> Charges = NewTable<int>();
            /// <summary>Natural roll of the hero's latest own swing this fight (0 before the first).</summary>
            public int LastRoll;
        }

        /// <summary>State that ends with the dungeon.</summary>
        public sealed class DungeonState
        {
            /// <summary>ONCE PER dungeon marks.</summary>
            public Dictionary<string, int> Once = new();
            public Dictionary<string, int> Ranks = NewTable<int>();
            public Dictionary<string, double> Amp = NewTable<double>();
            public Dictionary<string, int> Charges = NewTable<int>();
        }

        public FightState Fight { get; private set; } = new();
        public DungeonState Dungeon { get; private set; } = new();

        private static Dictionary<string, T> NewTable<T>() => new(StringComparer.OrdinalIgnoreCase);

        /// <summary>New fight: fight amplifies, charges, ranks (rebuilding the rule book when there were any), gate counters
        /// and the last roll end.</summary>
        public void ResetFight()
        {
            bool hadRanks = Fight.Ranks.Count > 0;
            Fight = new FightState();
            if (hadRanks)
                RuleBook.Invalidate(_hero);
        }

        /// <summary>Dungeon end: dungeon-long ranks, amplifies, charges and ONCE PER dungeon marks end.</summary>
        public void ResetDungeon() => Dungeon = new DungeonState();

        /// <summary>AMPLIFY ... FOR fight|dungeon from an event.</summary>
        public void AddTempAmplify(string key, double pct, string? scope)
        {
            var t = scope == "dungeon" ? Dungeon.Amp : Fight.Amp;
            t[key] = t.GetValueOrDefault(key) + pct;
        }

        /// <summary>CHARGE n from an event: charges on <paramref name="key"/> (an owner).</summary>
        public void AddCharges(string key, int n, string? scope)
        {
            var t = scope == "dungeon" ? Dungeon.Charges : Fight.Charges;
            t[key] = Math.Max(0, t.GetValueOrDefault(key) + n);
        }

        /// <summary>Charges on an owner (fight + dungeon).</summary>
        public int ChargesOf(string? key) =>
            key == null ? 0 : Fight.Charges.GetValueOrDefault(key) + Dungeon.Charges.GetValueOrDefault(key);

        /// <summary>RANK node n FOR fight|dungeon from an event: a temporary rank (rebuilds the rule book).</summary>
        public void AddTempRank(string node, int n, string? scope)
        {
            if (n == 0 || string.IsNullOrWhiteSpace(node))
                return;
            var t = scope == "dungeon" ? Dungeon.Ranks : Fight.Ranks;
            t[node] = t.GetValueOrDefault(node) + n;
            RuleBook.Invalidate(_hero);
        }

        /// <summary>Temporary ranks on <paramref name="node"/> (fight + dungeon).</summary>
        public int TempRank(string node) => Fight.Ranks.GetValueOrDefault(node) + Dungeon.Ranks.GetValueOrDefault(node);

        /// <summary>Temporary rank tables, fight first (rank bonuses, the modifier signature).</summary>
        public IEnumerable<Dictionary<string, int>> RankTables()
        {
            yield return Fight.Ranks;
            yield return Dungeon.Ranks;
        }

        /// <summary>Temporary amplify tables, fight first.</summary>
        public IEnumerable<Dictionary<string, double>> AmpTables()
        {
            yield return Fight.Amp;
            yield return Dungeon.Amp;
        }
    }
}
