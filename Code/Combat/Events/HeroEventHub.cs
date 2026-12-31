using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Combat;
using RPGGame.Data;


namespace RPGGame.Combat.Events
{
    /// <summary>
    /// Fires the hub events (Documentation/BUILD_SYSTEM_CONDENSED.md §2): ONSTATUSAPPLY, ONCASH, ONSTOREFULL,
    /// ONSELFCOST, ONENEMYACT. They are not on the CombatEvent pipeline; the hub hands them to every rule owner: the
    /// hero's rule book (items, material sets, Listener affixes, skill nodes) and the card being swung when the event
    /// was raised (<see cref="Rules.ActionRules.OnHub"/>), then <see cref="Raised"/>.
    /// </summary>
    public static class HeroEventHub
    {
        /// <summary>Subscribers (skill cross-wires): hero, canonical token, argument (status / store id / beat count).</summary>
        public static event Action<Character, string, string?>? Raised;

        private static readonly ConditionalWeakTable<Character, StrongBox<int>> _fightTurns = new();
        private static readonly ConditionalWeakTable<Character, WeakReference<Actor>> _targets = new();

        /// <summary>The foe the hero is fighting (last attacked or attacked by); cross-wire APPLY / IF TARGET read it.</summary>
        public static void SetTarget(Character hero, Actor? target)
        {
            if (target == null || ReferenceEquals(hero, target))
                return;
            _targets.AddOrUpdate(hero, new WeakReference<Actor>(target));
        }

        public static Actor? CurrentTarget(Character hero) =>
            _targets.TryGetValue(hero, out var weak) && weak.TryGetTarget(out var actor) ? actor : null;
        /// <summary>
        /// Raises <paramref name="token"/> for <paramref name="hero"/>. <paramref name="arg"/> is the status / store id
        /// (ONSTATUSAPPLY, ONCASH, ONSTOREFULL). Resolution goes through
        /// <see cref="Rules.RuleEngine"/>: raised while another event is resolving (a mint filling a store, a rule's spend),
        /// it queues and resolves after that event in the same chain; a chain stops when a rule would fire twice in it (D6.13–D6.14).
        /// </summary>
        /// <param name="isolated">Resolve now as its own chain even inside another event (per-hit and would-die events,
        /// 2026-11-28: each hit is its own chain, and a cheat-death rule must resolve before the blow lands).</param>
        public static void Raise(Character? hero, string token, string? arg = null, int amount = 0, bool isolated = false)
        {
            if (hero == null)
                return;
            // The event's amount and direction, and the hit number, for AMOUNT / DEALT / TAKEN / HIT (2026-11-28).
            int hit = HitEvents.CurrentHit;
            string? dir = DirectionOf(token);
            if (hero is Enemy)
            {
                // Enemies play the same cards (the mirror, 2026-11-27): the card an enemy is swinging hears its own hub
                // events. Enemies have no hero rule book, so nothing else does.
                var enemyCard = Rules.ActionRules.Swinging(hero);
                bool written = Rules.RuleBook.For(hero).Count > 0;
                if (enemyCard != null || written)
                    RaiseOn(hero, arg == null ? token : token + ":" + arg, isolated, () =>
                    {
                        var info = new Rules.RuleEventInfo(amount, dir, hit);
                        // The enemy's written lines (affixes, prefix, room; 2026-11-28), then the card it is swinging.
                        if (written)
                            Rules.RuleEngine.DispatchHub(hero, token, arg, amount, info);
                        if (enemyCard != null)
                            Rules.ActionRules.OnHub(hero, enemyCard, token, arg, info);
                    });
                return;
            }
            // The card swinging when the event is raised hears it too, even when it resolves later in the queue.
            var card = Rules.ActionRules.Swinging(hero);
            RaiseOn(hero, arg == null ? token : token + ":" + arg, isolated,
                () => Resolve(hero, token, arg, amount, card, new Rules.RuleEventInfo(amount, dir, hit)));
        }

        private static void RaiseOn(Character hero, string name, bool isolated, System.Action resolve)
        {
            if (isolated)
                Rules.RuleEngine.RaiseIsolated(hero, name, resolve);
            else
                Rules.RuleEngine.Raise(hero, name, resolve);
        }

        /// <summary>Whether a hub event's amount is damage you dealt, took, or HP you healed.</summary>
        private static string? DirectionOf(string token) => token switch
        {
            HitEvents.EachHit or TickEvents.Tick => "dealt",
            HitEvents.EachHitTaken or TickEvents.TickTaken or StateEvents.HpBelow or StateEvents.Lethal or StateEvents.Death => "taken",
            StateEvents.Heal => "healed",
            _ => null
        };

        /// <param name="info">The event's amount, direction and hit number, handed to every rule that hears it.</param>
        private static void Resolve(Character hero, string token, string? arg, int amount, RPGGame.Action? card, Rules.RuleEventInfo info)
        {
            Rules.RuleEngine.DispatchHub(hero, token, arg, amount, info);
            if (card != null)
                Rules.ActionRules.OnHub(hero, card, token, arg, info);
            Raised?.Invoke(hero, token, arg);
        }

        /// <summary>
        /// True when a WHEN token (with optional <c>:arg</c>) matches the raised event: the arg must equal the raised
        /// argument (case-insensitive); no arg matches any.
        /// </summary>
        public static bool Matches(string? whenToken, string token, string? raisedArg)
        {
            if (!TriggerEvents.TryGet(whenToken, out var def, out string? wantArg) || def.Token != token)
                return false;
            return string.IsNullOrEmpty(wantArg)
                || string.Equals(Norm(wantArg), Norm(raisedArg), StringComparison.OrdinalIgnoreCase);
        }

        private static string Norm(string? s) => (s ?? "").Replace("_", "").Replace(" ", "").Trim();

        // ------------------------------------------------------------------ call-site helpers

        /// <summary>Hero turn start: counts turns this fight (the TURN self key; rules use ONTURN EVERY n).</summary>
        public static void OnHeroTurnStart(Character hero)
        {
            var box = _fightTurns.GetOrCreateValue(hero);
            box.Value++;
            // AFTER n lines due this turn land now (2026-11-29).
            Rules.DelayedRules.OnTurnStart(hero);
        }

        /// <summary>Hero turn count this fight.</summary>
        public static int FightTurns(Character hero) => _fightTurns.TryGetValue(hero, out var box) ? box.Value : 0;

        /// <summary>New fight: restart the beat clock.</summary>
        public static void ResetFight(Character? hero)
        {
            if (hero != null)
                _fightTurns.Remove(hero);
        }

        /// <summary>A hero spent <paramref name="units"/> of <paramref name="store"/> (converts, verb presets).</summary>
        public static void OnCash(Character hero, string store, int units)
        {
            if (units > 0)
                Raise(hero, "ONCASH", store, units);
        }

        /// <summary>
        /// A rule applied <paramref name="status"/> outside a hit's snapshot (a chained event, a turn or fight-start rule): it
        /// raises ONSTATUSAPPLY itself, so status chains link (wiring audit 2026-11-27; a chain stops when a rule would
        /// fire twice, so loops end). Inside a hit the snapshot publishes it once.
        /// </summary>
        public static void OnRuleApplied(Actor source, Actor? target, string status, int added)
        {
            if (added <= 0 || target == null || StatusApplySnapshot.IsOpenFor(target)
                || !Stores.TryGet(status, out var def) || def.Kind != StoreKind.Status)
                return;
            // IMMUNE / resist / CONVERT (2026-11-28).
            string? stands = StatusGuard.AfterRuleApply(source, target, def.Id, added);
            if (stands == null)
                return;
            OnStatusesApplied(source, target, new[] { stands });
        }

        /// <summary>A resource or currency of <paramref name="holder"/> rose by <paramref name="units"/>: ONGAIN:store.</summary>
        public static void OnGain(Actor? holder, string store, int units)
        {
            if (units > 0 && holder is Character hero)
                Raise(hero, "ONGAIN", store, units);
        }

        /// <summary>Statuses the hero applied to an enemy this resolution (and ONSUFFER for a hero an enemy statused).</summary>
        public static void OnStatusesApplied(Actor source, Actor target, IEnumerable<string> statuses)
        {
            if (ReferenceEquals(source, target))
                return;
            // A status put on someone by the other side: ONSUFFER (heroes 2026-11-27, enemies 2026-11-28).
            if (target is Character victim && (victim is Enemy) != (source is Enemy))
                foreach (string status in statuses)
                    Raise(victim, "ONSUFFER", status);
            if (source is not Character hero)
                return;
            foreach (string status in statuses)
            {
                Raise(hero, "ONSTATUSAPPLY", status);
                if (status == "expose" && (target.ExposeStacks ?? 0) >= GameConfiguration.Instance.Combat.StatusMaxStacks)
                    Raise(hero, "ONSTOREFULL", "expose");
            }
        }

        /// <summary>An enemy is about to act against the hero.</summary>
        public static void OnEnemyAct(Actor source, Actor target)
        {
            if (source is Enemy && target is Character hero && hero is not Enemy)
            {
                SetTarget(hero, source);
                BlockPool.OnEnemyAct(hero);
                Raise(hero, "ONENEMYACT");
            }
        }

        /// <summary>The hero paid a cost (HP, condition, a status on themselves).</summary>
        public static void OnSelfCost(Character hero, string kind) => Raise(hero, "ONSELFCOST", kind);

        /// <summary>
        /// A mint went from below to at/above <see cref="CombatConfig.MintStoreFullThreshold"/> (0 = off): raises
        /// ONSTOREFULL with the keyword.
        /// </summary>
        public static void OnMintChanged(Character hero, string keyword, int before, int after)
        {
            int full = GameConfiguration.Instance.Combat.MintStoreFullThreshold;
            // OVERFLOW (2026-11-29): units of this mint past the full line.
            if (full > 0 && after > full)
                Rules.Tallies.LastOverflow = after - Math.Max(before, full);
            if (full > 0 && before < full && after >= full)
                Raise(hero, "ONSTOREFULL", keyword);
        }
    }
}
