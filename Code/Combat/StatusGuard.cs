using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Rules;

namespace RPGGame.Combat
{
    /// <summary>
    /// Prevent / replace for statuses (2026-11-28, Documentation/RULE_WIRING.md). A status put on someone by the other side
    /// is checked before anything hears it land:
    /// <list type="bullet">
    /// <item>CONVERT (the source's passive <c>WHILE -> CONVERT from [INTO] to</c>): it lands as the other status instead.</item>
    /// <item>IMMUNE (the target's passive <c>WHILE -> IMMUNE status|all</c>): it does not land.</item>
    /// <item>resist (a store on the target): one charge cancels one status landing.</item>
    /// </list>
    /// A cancelled status raises no ONSTATUSAPPLY / ONSUFFER; a converted one raises them for what it became.
    /// </summary>
    public static class StatusGuard
    {
        public const string ResistStore = "resist";

        private static bool OtherSide(Actor source, Actor target) =>
            !ReferenceEquals(source, target) && (source is Enemy) != (target is Enemy);

        /// <summary>Cheap check: could anything here cancel or convert a status from <paramref name="source"/>?</summary>
        public static bool MayGuard(Actor? source, Actor? target)
        {
            if (source == null || target == null || !OtherSide(source, target))
                return false;
            if (Stores.Get(target, ResistStore) > 0)
                return true;
            if (target is Character t && RuleBook.For(t).Any(e => e.Rule.IsPassive && e.Rule.Verb == "IMMUNE"))
                return true;
            return source is Character s && RuleBook.For(s).Any(e => e.Rule.IsPassive && e.Rule.Verb == "CONVERT");
        }

        /// <summary>The status <paramref name="status"/> becomes (itself when no CONVERT line holds).</summary>
        public static string ConvertTo(Actor source, Actor target, string status)
        {
            if (source is not Character s)
                return status;
            foreach (var e in RuleBook.For(s))
                if (e.Rule.IsPassive && e.Rule.Verb == "CONVERT" && e.Rule.Store == status
                    && CrossWires.ConditionsHold(s, target, e.Rule))
                    return e.Rule.Into;
            return status;
        }

        /// <summary>True when <paramref name="target"/> cancels <paramref name="status"/> (IMMUNE, or spends a resist charge).</summary>
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Character, Dictionary<string, int>> _timed = new();

        /// <summary>IMMUNE status FOR turns n from an event (2026-11-29): lifted after n of the holder's turns.</summary>
        public static void GrantImmune(Character holder, string status, int turns)
        {
            var t = _timed.GetOrCreateValue(holder);
            t[status] = t.GetValueOrDefault(status) + 1;
            DelayedRules.QueueAction(holder, turns, () =>
            {
                if (_timed.TryGetValue(holder, out var left) && left.TryGetValue(status, out int n))
                {
                    if (n <= 1) left.Remove(status); else left[status] = n - 1;
                }
            });
        }

        public static void ResetFight(Character? holder)
        {
            if (holder != null)
                _timed.Remove(holder);
        }

        public static bool Blocks(Actor source, Actor target, string status)
        {
            if (target is Character timed && _timed.TryGetValue(timed, out var immune) && (immune.ContainsKey(status) || immune.ContainsKey("all")))
                return true;
            if (target is Character t)
                foreach (var e in RuleBook.For(t))
                    if (e.Rule.IsPassive && e.Rule.Verb == "IMMUNE" && (e.Rule.Store == "all" || e.Rule.Store == status)
                        && CrossWires.ConditionsHold(t, source, e.Rule))
                        return true;
            if (Stores.Get(target, ResistStore) > 0)
            {
                Stores.Spend(target, ResistStore, 1);
                RPGGame.DebugLogger.WriteCombatDebug("Rules", $"{target.Name} resists {status}");
                return true;
            }
            return false;
        }

        /// <summary>
        /// The statuses a hit's snapshot saw land, after conversions and cancellations: cancelled ones are taken back to
        /// their level before the hit, converted ones are taken back and added as the other status.
        /// </summary>
        public static List<string> Filter(Actor source, Actor target, List<string> gained, in StatusApplySnapshot before)
        {
            if (gained.Count == 0 || !MayGuard(source, target))
                return gained;
            var kept = new List<string>();
            foreach (string status in gained)
            {
                string to = ConvertTo(source, target, status);
                if (to != status)
                {
                    int now = Stores.Get(target, status);
                    before.Revert(target, status);
                    int units = Math.Max(1, now - Stores.Get(target, status));
                    if (Blocks(source, target, to))
                        continue;
                    if (Stores.Add(target, to, units) > 0 && !kept.Contains(to))
                        kept.Add(to);
                    continue;
                }
                if (Blocks(source, target, status))
                {
                    before.Revert(target, status);
                    continue;
                }
                kept.Add(status);
            }
            return kept;
        }

        /// <summary>
        /// A rule put <paramref name="added"/> of <paramref name="status"/> on <paramref name="target"/> outside a hit: the
        /// same checks, undoing by units. Returns the status that stands (null when cancelled).
        /// </summary>
        public static string? AfterRuleApply(Actor source, Actor target, string status, int added)
        {
            if (!MayGuard(source, target))
                return status;
            string to = ConvertTo(source, target, status);
            if (to != status)
            {
                Stores.Spend(target, status, added);
                if (Blocks(source, target, to))
                    return null;
                return Stores.Add(target, to, added) > 0 ? to : null;
            }
            if (Blocks(source, target, status))
            {
                Stores.Spend(target, status, added);
                return null;
            }
            return status;
        }
    }
}
