using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Combat;
using RPGGame.Combat.Events;

namespace RPGGame
{
    /// <summary>
    /// The hero's <c>block</c> store (user 2026-12-30): damage taken comes off it before armor
    /// (<see cref="Combat.Events.HitEvents.SwingBlock"/>). Each gain lasts one turn: through the hero's next turn and at least
    /// one more enemy action. Dice rolled by the same event keep only the highest. It ends at the hero turn start after both. Oldest block is spent first; the fight's end clears it.
    /// </summary>
    public static class BlockPool
    {
        public const string Id = "block";

        private sealed class Gain
        {
            public int Amount;
            public bool HadTurn;
            public bool FoeActed;
        }

        private static readonly ConditionalWeakTable<Actor, List<Gain>> _pools = new();
        [ThreadStatic] private static List<RollGroup>? _rolls;

        /// <summary>Dice rolled together: every BLOCK line one event fires for one hero.</summary>
        private sealed class RollGroup
        {
            public required Character Hero;
            public CombatEvent? Event;
            public int Best;
            public readonly List<(int Sides, int Roll)> Dice = new();
        }

        internal static StoreDef Store() =>
            new(Id, "Block", StoreKind.Resource, StoreScope.Turn,
                read: a => _pools.TryGetValue(a, out var pool) ? pool.Sum(g => g.Amount) : 0,
                add: (a, n) =>
                {
                    _pools.GetOrCreateValue(a).Add(new Gain { Amount = n });
                    return n;
                },
                spend: (a, max) =>
                {
                    if (!_pools.TryGetValue(a, out var pool))
                        return 0;
                    int spent = 0;
                    foreach (var g in pool)
                    {
                        int n = Math.Min(g.Amount, max - spent);
                        g.Amount -= n;
                        spent += n;
                    }
                    pool.RemoveAll(g => g.Amount <= 0);
                    return spent;
                });

        /// <summary>Start of the hero's real turn (not a free action): block that has had its turn ends.</summary>
        public static void OnHeroTurnStart(Character hero)
        {
            if (!_pools.TryGetValue(hero, out var pool))
                return;
            pool.RemoveAll(g => g.HadTurn && g.FoeActed);
            foreach (var g in pool)
                g.HadTurn = true;
        }

        /// <summary>An enemy is about to act against the hero (hit or miss).</summary>
        public static void OnEnemyAct(Character hero)
        {
            if (_pools.TryGetValue(hero, out var pool))
                foreach (var g in pool)
                    g.FoeActed = true;
        }

        public static void Reset(Actor actor) => _pools.Remove(actor);

        /// <summary>
        /// The BLOCK verb: rolls 1d<paramref name="sides"/> (never a forced d20 test roll). Lines fired by the same event roll
        /// together and only the highest stays (user 2026-12-30), so more pieces mean better odds of a high roll, not a sum.
        /// </summary>
        internal static bool Roll(Character hero, int sides, CombatEvent? evt)
        {
            int roll = sides < 2 ? 1 : Dice.RollUnforced(sides);
            var groups = _rolls ??= new List<RollGroup>();
            var group = evt == null ? null : groups.Find(g => ReferenceEquals(g.Hero, hero) && ReferenceEquals(g.Event, evt));
            if (group == null)
                groups.Add(group = new RollGroup { Hero = hero, Event = evt });
            group.Dice.Add((sides, roll));
            if (roll > group.Best)
            {
                Stores.Add(hero, Id, roll - group.Best);
                group.Best = roll;
            }
            return true;
        }

        /// <summary>Combat log lines for block rolled since the last call.</summary>
        internal static List<string> TakeRollLines()
        {
            var lines = (_rolls ?? new List<RollGroup>()).Select(g => $"{g.Hero.Name} gains {g.Best} block ("
                + (g.Dice.Count > 1 ? "highest of " : "") + string.Join(", ", g.Dice.Select(d => $"1d{d.Sides}: {d.Roll}")) + ")").ToList();
            _rolls = null;
            return lines;
        }
    }
}
