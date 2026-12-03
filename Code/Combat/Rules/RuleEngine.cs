using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;
using System.Linq;

namespace RPGGame.Combat.Rules
{
    /// <summary>One resolved rule, for the trigger trace (D6.16).</summary>
    public readonly record struct RuleFire(string Owner, RuleOwnerKind Kind, string Rule, string Event, int Generation);

    /// <summary>
    /// The resolution order for triggered rules (Documentation/CORE_DESIGN_PASS_2026-11-17.md D6.11–D6.16):
    /// <list type="bullet">
    /// <item>D6.12: within one event, gains (MINT / ADD / APPLY) resolve before everything else; ties go by owner order
    /// (<see cref="RuleBook"/>), with the item that granted the swing's card first, then by written order.</item>
    /// <item>D6.13: an event raised while another is resolving (a spend, a store filling up) waits in a first-in,
    /// first-out queue and resolves after every rule on the current event; the queue drains before the swing moves on.</item>
    /// <item>D6.14 (revised 2026-11-28, user): a chain runs until a rule would fire a second time in it. Generation 0 is the
    /// root event; every rule-raised event joins the same chain; a rule that already fired in the chain is skipped (with
    /// a log line), so loops end and long chains of different rules run. <see cref="MaxGeneration"/> is only a backstop.</item>
    /// <item>D6.16: every fire is recorded with its owner and generation (<see cref="Trace"/>).</item>
    /// </list>
    /// Dispatch lives here (2026-12-03): <see cref="DispatchHub"/> (hub events), <see cref="DispatchCombat"/> (combat-pipeline
    /// events, heroes and enemies) and <see cref="DispatchOwnedSwing"/> (owned SWING lines before damage) match a rule book's
    /// triggered rules, order them, fire each through <see cref="RuleVerbs"/> and record it. Card lines are matched by
    /// <see cref="ActionRules"/> (the card's own gate) and fire through <see cref="RuleVerbs.FireCard"/>.
    /// </summary>
    public static class RuleEngine
    {
        /// <summary>Backstop: deepest generation of rule-raised events that still resolves. Chains end when a rule repeats;
        /// this only stops a chain of very many different rules.</summary>
        public const int MaxGeneration = 32;

        /// <summary>How many recent fires <see cref="Trace"/> keeps.</summary>
        public const int TraceSize = 64;

        private sealed class Pending
        {
            public required Character Hero;
            public required string Name;
            public required System.Action Resolve;
            public int Generation;
        }

        [ThreadStatic] private static int _scopeDepth;
        [ThreadStatic] private static int _generation;
        [ThreadStatic] private static Queue<Pending>? _queue;
        [ThreadStatic] private static List<RuleFire>? _trace;
        [ThreadStatic] private static List<string>? _stopped;
        /// <summary>Rules that fired in the chain resolving now (cleared when the root scope opens).</summary>
        [ThreadStatic] private static HashSet<string>? _firedInChain;

        /// <summary>Chain stops since start: a rule skipped because it already fired in its chain, or an event past the
        /// backstop (tests and sims read it).</summary>
        public static long ChainsStopped { get; private set; }

        /// <summary>Raised for each dropped event: hero, event name.</summary>
        public static event Action<Character, string>? ChainStopped;

        /// <summary>Raised for each resolved rule (narrative, sims).</summary>
        public static event Action<Character, RuleFire>? Fired;

        /// <summary>The most recent fires on this thread, oldest first.</summary>
        public static IReadOnlyList<RuleFire> Trace => _trace ?? (IReadOnlyList<RuleFire>)Array.Empty<RuleFire>();

        /// <summary>Generation of the event resolving now (0 outside any).</summary>
        public static int CurrentGeneration => _generation;

        /// <summary>True while an event is resolving: newly raised events queue instead of resolving at once.</summary>
        public static bool Resolving => _scopeDepth > 0;

        public static void ClearTrace() => _trace?.Clear();

        /// <summary>
        /// Combat log lines for events dropped past <see cref="MaxGeneration"/> since the last call (then cleared), so the
        /// player sees where a chain stopped instead of a rule silently not firing.
        /// </summary>
        public static IReadOnlyList<string> TakeStoppedLines()
        {
            if (_stopped == null || _stopped.Count == 0)
                return Array.Empty<string>();
            var lines = _stopped
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(n => $"    Chain stops: {n}")
                .ToList();
            _stopped.Clear();
            return lines;
        }

        /// <summary>
        /// Resolves <paramref name="resolve"/> as an event: at once when nothing is resolving (generation 0, then the queue
        /// drains), else queued one generation deeper (dropped past <see cref="MaxGeneration"/>).
        /// </summary>
        public static void Raise(Character hero, string name, System.Action resolve)
        {
            if (_scopeDepth > 0)
            {
                int generation = _generation + 1;
                if (generation > MaxGeneration)
                {
                    ChainsStopped++;
                    RPGGame.DebugLogger.WriteCombatDebug("Rules", $"{name}: the trigger chain stops here (generation {generation})");
                    (_stopped ??= new List<string>()).Add($"{RPGGame.Combat.Events.TriggerEvents.Label(name) ?? name} is {generation} triggers deep");
                    ChainStopped?.Invoke(hero, name);
                    return;
                }
                (_queue ??= new Queue<Pending>()).Enqueue(new Pending { Hero = hero, Name = name, Resolve = resolve, Generation = generation });
                return;
            }
            using (Scope())
                resolve();
        }

        /// <summary>
        /// Resolves <paramref name="resolve"/> now as the root of its own chain, even while another event resolves (2026-11-28:
        /// per-hit events, so a rule can fire on every hit; would-die events, which must resolve before the blow lands). The
        /// outer chain's queue and fired set are kept aside and restored after.
        /// </summary>
        public static void RaiseIsolated(Character hero, string name, System.Action resolve)
        {
            int depth = _scopeDepth, generation = _generation;
            var queue = _queue;
            var fired = _firedInChain;
            _scopeDepth = 0;
            _generation = 0;
            _queue = null;
            _firedInChain = null;
            try
            {
                using (Scope())
                    resolve();
            }
            finally
            {
                _scopeDepth = depth;
                _generation = generation;
                _queue = queue;
                _firedInChain = fired;
            }
        }

        /// <summary>Rules resolved since start (a would-die event checks whether any fired).</summary>
        public static long FireCount { get; private set; }

        /// <summary>
        /// Opens a resolution scope for a beat step's event (generation 0): events raised inside it queue, and they drain
        /// when the outermost scope closes.
        /// </summary>
        public static IDisposable Scope() => new ScopeHandle();

        private sealed class ScopeHandle : IDisposable
        {
            private bool _done;

            public ScopeHandle()
            {
                if (_scopeDepth == 0)
                {
                    _generation = 0;
                    _firedInChain?.Clear(); // a new root event: a new chain
                }
                _scopeDepth++;
            }

            public void Dispose()
            {
                if (_done)
                    return;
                _done = true;
                if (_scopeDepth == 1)
                    Drain();
                _scopeDepth--;
                if (_scopeDepth == 0)
                    _generation = 0;
            }
        }

        private static void Drain()
        {
            while (_queue != null && _queue.Count > 0)
            {
                var next = _queue.Dequeue();
                int saved = _generation;
                _generation = next.Generation;
                try
                {
                    next.Resolve();
                }
                finally
                {
                    _generation = saved;
                }
            }
        }

        /// <summary>
        /// The triggered entries in resolution order: phase (gains first), then the item that granted
        /// <paramref name="swing"/>'s card, then owner order and written order.
        /// </summary>
        public static IEnumerable<RuleEntry> InOrder(IEnumerable<RuleEntry> entries, Action? swing = null, Character? hero = null)
        {
            Item? granting = swing != null && hero != null ? GrantingItem(hero, swing) : null;
            return entries
                .Where(e => NotYetInChain(e, hero))
                .OrderBy(e => e.Phase)
                .ThenBy(e => granting != null && ReferenceEquals(e.Owner.Item, granting) ? 0 : 1)
                .ThenBy(e => e.Owner.Order)
                .ThenBy(e => e.Index);
        }

        private static string ChainKey(RuleEntry e) => $"{e.Owner.Kind}|{e.Owner.Name}|{e.Index}|{e.Rule.Text}";

        /// <summary>False for a rule that already fired in the chain resolving now (the chain stops there, logged).</summary>
        private static bool NotYetInChain(RuleEntry e, Character? hero)
        {
            if (_scopeDepth == 0 || _firedInChain == null || !_firedInChain.Contains(ChainKey(e)))
                return true;
            ChainsStopped++;
            string line = $"{e.Owner.Name}'s {(string.IsNullOrWhiteSpace(e.Rule.Text) ? e.Rule.Verb : e.Rule.Text)} already fired in this chain";
            RPGGame.DebugLogger.WriteCombatDebug("Rules", "Chain stops: " + line);
            (_stopped ??= new List<string>()).Add(line);
            if (hero != null)
                ChainStopped?.Invoke(hero, line);
            return false;
        }

        /// <summary>The worn piece whose gear action is <paramref name="swing"/>, if any.</summary>
        public static Item? GrantingItem(Character hero, Action swing)
        {
            if (string.IsNullOrWhiteSpace(swing.Name))
                return null;
            foreach (var (item, _) in RuleBook.SlotsInOrder(hero))
                if (item != null && string.Equals(item.GearAction?.Trim(), swing.Name.Trim(), StringComparison.OrdinalIgnoreCase))
                    return item;
            return null;
        }

        // ------------------------------------------------------------------ dispatch (2026-12-03, CrossWires breakup step 3)

        /// <summary>
        /// A hub event (ONCASH, ONSTATUSAPPLY, ONSTOREFULL, ONSELFCOST, ONENEMYACT, ONFIGHTSTART, state and per-hit events) on
        /// <paramref name="hero"/>'s rule book: counts it for COUNT:event, then fires the matching triggered rules in order
        /// (<see cref="InOrder"/>) through <see cref="RuleVerbs.FireOwned"/>, recording each that resolved.
        /// </summary>
        /// <param name="info">The event's amount, direction and hit number (AMOUNT / DEALT / TAKEN / HIT); null reads
        /// <paramref name="amount"/> as AMOUNT.</param>
        public static void DispatchHub(Character hero, string token, string? arg, int amount, RuleEventInfo? info = null)
        {
            Tallies.Count(hero, CrossWireRule.CountKeyPrefix + token);
            string name = arg == null ? token : token + ":" + arg;
            var matched = RuleBook.For(hero).Where(e => !e.Rule.IsPassive && RPGGame.Combat.Events.HeroEventHub.Matches(e.Rule.When, token, arg)).ToList();
            var c = new RuleContext(hero) { EventAmount = amount, Info = info };
            foreach (var entry in InOrder(matched))
                if (RuleVerbs.FireOwned(c, entry))
                    Record(hero, entry, name);
        }

        /// <summary>
        /// A combat-pipeline event on <paramref name="hero"/>'s rule book (heroes: <see cref="MaterialSetController"/>;
        /// enemies: <see cref="EnemyRules"/>): the LASTROLL / COUNT:event / fight tally bookkeeping, then the matching
        /// triggered rules (emitted events, COUNTAS lines left out) in order, with the item that granted the swing's card
        /// first, each recorded when it resolved.
        /// </summary>
        /// <param name="whenMatches">Already gated for take-hit vs own events, aliases included.</param>
        /// <returns>True when a rule resolved.</returns>
        internal static bool DispatchCombat(Character hero, Func<string, bool> whenMatches, bool takeHitOnly, CombatEvent? evt = null)
        {
            // LASTROLL: the natural roll of the hero's latest own swing (hit or miss), read until the next one.
            if (!takeHitOnly && evt != null && ReferenceEquals(evt.Source, hero)
                && evt.Type is CombatEventType.ActionHit or CombatEventType.ActionMiss or CombatEventType.ActionCritical)
                RuleState.For(hero).Fight.LastRoll = Math.Max(0, evt.NaturalRollValue);
            // COUNT:event tallies (2026-11-29): the events some rule book or card reads a count of (RuleBook.RegisterCounts).
            if (!CrossWireRule.CountedEvents.IsEmpty)
                foreach (string token in CrossWireRule.CountedEvents.Keys)
                    if (RPGGame.Combat.Events.TriggerEvents.TryGet(token, out var cdef) && cdef.Emitted && whenMatches(token))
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
                if (rule.IsPassive || rule.Verb == "COUNTAS" || !RPGGame.Combat.Events.TriggerEvents.TryGet(rule.When, out var def) || !def.Emitted)
                    continue;
                if (whenMatches(rule.When))
                    matched.Add(entry);
            }
            string name = evt?.Type.ToString() ?? "event";
            bool fired = false;
            var c = new RuleContext(hero)
            {
                Event = evt,
                EventAmount = evt?.Damage ?? 0,
                Info = new RuleEventInfo(evt?.Damage ?? 0,
                    takeHitOnly ? "taken" : evt != null && ReferenceEquals(evt.Source, hero) ? "dealt" : null, 0)
            };
            foreach (var entry in InOrder(matched, takeHitOnly ? null : evt?.Action, hero))
                if (RuleVerbs.FireOwned(c, entry, takeHitOnly))
                {
                    Record(hero, entry, name);
                    fired = true;
                }
            return fired;
        }

        /// <summary>
        /// Item, set and skill SWING lines whose event this hit raises (ONCONNECT, ONATTACK, ONCRITICAL, ONCOMBO, ...): they land
        /// on this swing before damage, after the card's own (wiring audit 2026-11-27).
        /// </summary>
        public static bool DispatchOwnedSwing(Character hero, Actor target, Action card, CombatEvent evt, List<string> messages)
        {
            var matched = RuleBook.For(hero)
                .Where(e => e.Rule.Verb == "SWING" && !e.Rule.IsPassive
                    && RPGGame.Actions.Conditional.ActionTriggerGate.MatchesConditionToken(e.Rule.When, card, evt))
                .ToList();
            bool any = false;
            foreach (var entry in InOrder(matched, card, hero))
            {
                var rule = entry.Rule;
                if (!CrossWires.ConditionsHold(hero, target, rule, 0, evt, card) || !RuleVerbs.PassesGates(hero, rule))
                    continue;
                if (!RuleVerbs.SwingThisHit(hero, target, rule, evt, messages))
                    continue;
                any = true;
                Record(hero, entry, evt.Type.ToString());
            }
            return any;
        }

        /// <summary>Records a resolved rule (D6.16).</summary>
        public static void Record(Character hero, RuleEntry entry, string eventName)
        {
            FireCount++;
            var fire = new RuleFire(entry.Owner.Name, entry.Owner.Kind, entry.Rule.Text, eventName, _generation);
            if (_scopeDepth > 0)
                (_firedInChain ??= new HashSet<string>(StringComparer.Ordinal)).Add(ChainKey(entry));
            var trace = _trace ??= new List<RuleFire>(TraceSize);
            if (trace.Count >= TraceSize)
                trace.RemoveAt(0);
            trace.Add(fire);
            Fired?.Invoke(hero, fire);
        }
    }
}
