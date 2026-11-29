using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// AFTER n (2026-11-29, Documentation/RULE_WIRING.md): a triggered line whose effect lands n of its holder's turns after
    /// it fires: <c>ONCONNECT AFTER 2 -> APPLY burn 3</c>, <c>ONTAKEHIT AFTER 1 -> HEAL 5</c>. Conditions and gates are read
    /// when the line fires; the effect lands at the start of the holder's turn, as its own chain. The end of the fight drops
    /// what has not landed. Works on every owner (items, skills, sets, cards, enemies).
    /// </summary>
    public static class DelayedRules
    {
        private sealed class Pending
        {
            public int DueTurn;
            public CrossWireRule? Rule;
            public Func<bool> Land = null!;
        }

        private static readonly ConditionalWeakTable<Character, List<Pending>> _pending = new();
        [ThreadStatic] private static CrossWireRule? _replay;

        /// <summary>Set when a line was just queued instead of landing (THEN waits for the landing).</summary>
        [ThreadStatic] public static bool JustQueued;

        /// <summary>Runs <paramref name="act"/> at the start of the holder's turn <paramref name="turns"/> from now (FOR turns n
        /// endings: a grant taken back, a mute or immunity lifted). Dropped with the fight.</summary>
        public static void QueueAction(Character holder, int turns, System.Action act)
        {
            var list = _pending.GetOrCreateValue(holder);
            list.Add(new Pending { DueTurn = HeroEventHub.FightTurns(holder) + Math.Max(1, turns), Rule = null, Land = () => { act(); return true; } });
        }

        /// <summary>Queues <paramref name="land"/> for <paramref name="rule"/>.After turns from now.</summary>
        public static void Queue(Character holder, CrossWireRule rule, Func<bool> land)
        {
            JustQueued = true;
            var list = _pending.GetOrCreateValue(holder);
            list.Add(new Pending { DueTurn = HeroEventHub.FightTurns(holder) + Math.Max(1, rule.After), Rule = rule, Land = land });
        }

        /// <summary>True (once) when <paramref name="rule"/> is landing from the queue: its fire path skips conditions, gates and
        /// the delay. Rules its effect chains into read theirs as usual.</summary>
        public static bool TakeReplay(CrossWireRule rule)
        {
            if (!ReferenceEquals(_replay, rule))
                return false;
            _replay = null;
            return true;
        }

        /// <summary>Lines due by the holder's turn count land (called at the start of the holder's turn).</summary>
        public static void OnTurnStart(Character holder)
        {
            if (!_pending.TryGetValue(holder, out var list) || list.Count == 0)
                return;
            int turn = HeroEventHub.FightTurns(holder);
            var due = list.FindAll(p => p.DueTurn <= turn);
            if (due.Count == 0)
                return;
            list.RemoveAll(p => p.DueTurn <= turn);
            foreach (var p in due)
            {
                if (holder.CurrentHealth <= 0)
                    return;
                if (p.Rule == null)
                {
                    p.Land();
                    continue;
                }
                RuleEngine.RaiseIsolated(holder, "AFTER", () =>
                {
                    var saved = _replay;
                    _replay = p.Rule;
                    try
                    {
                        p.Land();
                    }
                    finally
                    {
                        _replay = saved;
                    }
                });
            }
        }

        /// <summary>Lines waiting to land (tests, the combat log).</summary>
        public static int PendingCount(Character holder) => _pending.TryGetValue(holder, out var list) ? list.Count : 0;

        public static void ResetFight(Character? holder)
        {
            if (holder != null)
                _pending.Remove(holder);
        }
    }
}
