using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>What kind of thing accumulates in a store.</summary>
    public enum StoreKind
    {
        /// <summary>Material currency minted by a worn set (RAGE, GRAZE, BEAT, …). Hero only.</summary>
        Mint,
        /// <summary>A status on whoever holds it (Expose, Poison, Bleed, …).</summary>
        Status,
        /// <summary>A hero-side defensive or offensive resource (Harden, Focus, Temp HP, …).</summary>
        Resource
    }

    /// <summary>How long a store's contents last by default (what survives).</summary>
    public enum StoreScope
    {
        Turn,
        Fight,
        Dungeon
    }

    /// <summary>
    /// One store: a named quantity on an actor with a common read / add / spend interface
    /// (Documentation/BUILD_SYSTEM_CONDENSED.md §3). Add / Spend are null where the store is read-only through this
    /// registry (e.g. DoTs are applied through their effect handlers, which own tick timing).
    /// </summary>
    public sealed class StoreDef
    {
        internal StoreDef(string id, string label, StoreKind kind, StoreScope scope, Func<Actor, int> read,
            Func<Actor, int, int>? add = null, Func<Actor, int, int>? spend = null)
        {
            Id = id;
            Label = label;
            Kind = kind;
            Scope = scope;
            Read = read;
            AddFn = add;
            SpendFn = spend;
        }

        /// <summary>Lowercase id (<c>expose</c>, <c>poison</c>) or the mint keyword (<c>RAGE</c>).</summary>
        public string Id { get; }
        public string Label { get; }
        public StoreKind Kind { get; }
        public StoreScope Scope { get; }
        public Func<Actor, int> Read { get; }
        internal Func<Actor, int, int>? AddFn { get; }
        internal Func<Actor, int, int>? SpendFn { get; }
        public bool CanAdd => AddFn != null;
        public bool CanSpend => SpendFn != null;
    }

    /// <summary>
    /// Registry of every store: the material mints from MaterialBuilds.json, enemy-facing statuses and hero resources.
    /// A thin adapter over the existing fields (no new combat state); the condensed build system's verbs (CASH,
    /// CONVERT, SCALE) and rules read and write through it.
    /// </summary>
    public static class Stores
    {
        /// <summary>Turns a stack status lasts when added through the registry (matches the effect handlers).</summary>
        public const int DefaultStatusTurns = 3;

        /// <summary>Poison store unit: 0.25% of max HP (one ordinary poison proc).</summary>
        public const double PoisonPercentPerUnit = 0.25;

        private static IReadOnlyList<StoreDef>? _all;
        private static Dictionary<string, StoreDef>? _byId;

        public static IReadOnlyList<StoreDef> All
        {
            get
            {
                EnsureBuilt();
                return _all!;
            }
        }

        /// <summary>Rebuild after material builds reload.</summary>
        public static void Reload()
        {
            _all = null;
            _byId = null;
        }

        public static bool TryGet(string? id, out StoreDef def)
        {
            EnsureBuilt();
            def = null!;
            if (string.IsNullOrWhiteSpace(id))
                return false;
            return _byId!.TryGetValue(id.Trim(), out def!);
        }

        /// <summary>Current amount in the store (0 for unknown stores or a null actor).</summary>
        public static int Get(Actor? actor, string? id) =>
            actor != null && TryGet(id, out var def) ? Math.Max(0, def.Read(actor)) : 0;

        /// <summary>Adds up to <paramref name="amount"/>; returns how much was added (0 when the store is read-only here).</summary>
        public static int Add(Actor? actor, string? id, int amount)
        {
            if (actor == null || amount <= 0 || !TryGet(id, out var def) || def.AddFn == null)
                return 0;
            int added = Math.Max(0, def.AddFn(actor, amount));
            // ONGAIN for resources (statuses raise ONSTATUSAPPLY / ONSUFFER).
            if (added > 0 && def.Kind == StoreKind.Resource)
                RPGGame.Combat.Events.HeroEventHub.OnGain(actor, def.Id, added);
            return added;
        }

        /// <summary>Spends up to <paramref name="max"/>; returns how much was spent.</summary>
        public static int Spend(Actor? actor, string? id, int max)
        {
            if (actor == null || max <= 0 || !TryGet(id, out var def) || def.SpendFn == null)
                return 0;
            return Math.Max(0, def.SpendFn(actor, max));
        }

        /// <summary>Spends everything in the store; returns how much was spent.</summary>
        public static int SpendAll(Actor? actor, string? id) => Spend(actor, id, int.MaxValue);

        private static void EnsureBuilt()
        {
            if (_all != null && _byId != null)
                return;
            var list = new List<StoreDef>();
            list.AddRange(BuildMints());
            list.AddRange(BuildStatuses());
            list.AddRange(BuildResources());
            var map = new Dictionary<string, StoreDef>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in list)
                map.TryAdd(def.Id, def);
            _all = list;
            _byId = map;
        }

        // ------------------------------------------------------------------ mints

        private static IEnumerable<StoreDef> BuildMints()
        {
            foreach (var build in MaterialBuildsLoader.GetAll())
            {
                string keyword = build.Keyword;
                if (string.IsNullOrWhiteSpace(keyword))
                    continue;
                yield return new StoreDef(keyword, $"{keyword} ({build.Material})", StoreKind.Mint, StoreScope.Dungeon,
                    read: a => Hero(a)?.Effects.GetMaterialKeyword(keyword) ?? 0,
                    // Material currencies were removed 2026-12-03 (off since 2026-11-29): the store names still parse and
                    // read (always 0, RuleLint warns), but nothing adds to them.
                    add: (a, n) => 0,
                    spend: (a, max) =>
                    {
                        var hero = Hero(a);
                        if (hero == null) return 0;
                        int n = Math.Min(max, hero.Effects.GetMaterialKeyword(keyword));
                        if (n > 0) hero.Effects.AddMaterialKeyword(keyword, -n);
                        return n;
                    });
            }
        }

        private static Character? Hero(Actor a) => a is Character c && c is not Enemy ? c : null;

        // ------------------------------------------------------------------ statuses

        private static IEnumerable<StoreDef> BuildStatuses()
        {
            yield return new StoreDef("expose", "Expose", StoreKind.Status, StoreScope.Turn,
                read: a => ExposeStatus.IsExposed(a) ? a.ExposeStacks ?? 0 : 0,
                add: (a, n) =>
                {
                    ExposeStatus.Apply(a, n, DefaultStatusTurns);
                    return n;
                },
                spend: (a, max) =>
                {
                    int have = ExposeStatus.IsExposed(a) ? a.ExposeStacks ?? 0 : 0;
                    int n = Math.Min(max, have);
                    if (n <= 0) return 0;
                    if (n >= have) ExposeStatus.Clear(a);
                    else a.ExposeStacks = have - n;
                    return n;
                });

            yield return new StoreDef("poison", "Poison", StoreKind.Status, StoreScope.Fight,
                read: a => RPGGame.Combat.FixedMath.Units(a.PoisonPercentOfMaxHealth / PoisonPercentPerUnit),
                add: (a, n) =>
                {
                    a.ApplyPoisonPercent(n * PoisonPercentPerUnit);
                    return n;
                },
                spend: (a, max) =>
                {
                    int have = RPGGame.Combat.FixedMath.Units(a.PoisonPercentOfMaxHealth / PoisonPercentPerUnit);
                    int n = Math.Min(max, have);
                    if (n <= 0) return 0;
                    a.PoisonPercentOfMaxHealth = n >= have ? 0 : Math.Max(0, a.PoisonPercentOfMaxHealth - n * PoisonPercentPerUnit);
                    return n;
                });

            yield return new StoreDef("bleed", "Bleed", StoreKind.Status, StoreScope.Fight,
                read: a => a.BleedIntensity + a.PendingBleedFromHits,
                add: (a, n) =>
                {
                    a.QueueBleedFromHit(n);
                    return n;
                },
                spend: (a, max) =>
                {
                    int fromNow = Math.Min(max, a.BleedIntensity);
                    a.BleedIntensity -= fromNow;
                    int fromPending = Math.Min(max - fromNow, a.PendingBleedFromHits);
                    a.PendingBleedFromHits -= fromPending;
                    return fromNow + fromPending;
                });

            yield return new StoreDef("burn", "Burn", StoreKind.Status, StoreScope.Fight,
                read: a => a.BurnIntensity + a.PendingBurnFromHits,
                add: (a, n) =>
                {
                    a.QueueBurnFromHit(n);
                    return n;
                },
                spend: (a, max) =>
                {
                    int fromNow = Math.Min(max, a.BurnIntensity);
                    a.BurnIntensity -= fromNow;
                    int fromPending = Math.Min(max - fromNow, a.PendingBurnFromHits);
                    a.PendingBurnFromHits -= fromPending;
                    return fromNow + fromPending;
                });

            yield return new StoreDef("acid", "Acid", StoreKind.Status, StoreScope.Fight,
                read: a => a.AcidIntensity + a.PendingAcidFromHits,
                add: (a, n) =>
                {
                    a.QueueAcidFromHit(n);
                    return n;
                },
                // Spend paths for acid, weaken, slow, stun and mark (2026-11-29): PURGE / STEAL / PASS / CLEANSE / CASH reach them.
                spend: (a, max) =>
                {
                    int fromNow = Math.Min(max, a.AcidIntensity);
                    a.AcidIntensity -= fromNow;
                    int fromPending = Math.Min(max - fromNow, a.PendingAcidFromHits);
                    a.PendingAcidFromHits -= fromPending;
                    return fromNow + fromPending;
                });

            yield return new StoreDef("weaken", "Weaken", StoreKind.Status, StoreScope.Turn,
                read: a => a.IsWeakened ? a.WeakenTurns : 0,
                add: (a, n) =>
                {
                    a.ApplyWeaken(Math.Max(a.IsWeakened ? a.WeakenTurns : 0, Math.Max(n, DefaultStatusTurns)));
                    return n;
                },
                spend: (a, max) => SpendTurns(a.IsWeakened ? a.WeakenTurns : 0, max, left =>
                {
                    a.WeakenTurns = left;
                    a.IsWeakened = left > 0;
                }));

            yield return new StoreDef("slow", "Slow", StoreKind.Status, StoreScope.Turn,
                read: a => a is Character c ? c.Effects.SlowTurns : 0,
                add: (a, n) =>
                {
                    if (a is not Character c)
                        return 0;
                    // Same values as the Slow effect handler (Freeze config, fallback 0.5 / 3).
                    var freeze = GameConfiguration.Instance.StatusEffects.Freeze;
                    double reduction = freeze.SpeedReduction > 0 ? freeze.SpeedReduction : 0.5;
                    int turns = freeze.Duration > 0 ? (int)freeze.Duration : DefaultStatusTurns;
                    c.ApplySlow(reduction, Math.Max(turns, n));
                    return n;
                },
                spend: (a, max) => a is not Character c ? 0 : SpendTurns(c.Effects.SlowTurns, max, left =>
                {
                    c.Effects.SlowTurns = left;
                    if (left <= 0)
                        c.Effects.SlowMultiplier = 1.0;
                }));

            yield return new StoreDef("stun", "Stun", StoreKind.Status, StoreScope.Turn,
                read: a => a.IsStunned ? a.StunTurnsRemaining : 0,
                add: (a, n) =>
                {
                    a.IsStunned = true;
                    a.StunTurnsRemaining = Math.Max(a.StunTurnsRemaining, n);
                    return n;
                },
                spend: (a, max) => SpendTurns(a.IsStunned ? a.StunTurnsRemaining : 0, max, left =>
                {
                    a.StunTurnsRemaining = left;
                    a.IsStunned = left > 0;
                }));

            yield return new StoreDef("brittle", "Brittle", StoreKind.Status, StoreScope.Turn,
                read: TempoStatuses.Brittle,
                add: TempoStatuses.AddBrittle,
                spend: (a, max) => TempoStatuses.Spend(a, "brittle", max));

            yield return new StoreDef("stagger", "Stagger", StoreKind.Status, StoreScope.Turn,
                read: TempoStatuses.Stagger,
                add: TempoStatuses.AddStagger,
                spend: (a, max) => TempoStatuses.Spend(a, "stagger", max));

            yield return new StoreDef("rattle", "Rattle", StoreKind.Status, StoreScope.Turn,
                read: TempoStatuses.Rattle,
                add: TempoStatuses.AddRattle,
                spend: (a, max) => TempoStatuses.Spend(a, "rattle", max));

            yield return new StoreDef("mark", "Mark", StoreKind.Status, StoreScope.Turn,
                read: a => a.IsMarked ? Math.Max(1, a.MarkTurns) : 0,
                add: (a, n) =>
                {
                    a.IsMarked = true;
                    a.MarkTurns = Math.Max(a.MarkTurns, n);
                    return n;
                },
                spend: (a, max) => SpendTurns(a.IsMarked ? Math.Max(1, a.MarkTurns) : 0, max, left =>
                {
                    a.MarkTurns = left;
                    a.IsMarked = left > 0;
                }));
        }

        /// <summary>Spends up to <paramref name="max"/> of a turn-counted status; <paramref name="set"/> gets the turns left.</summary>
        private static int SpendTurns(int have, int max, System.Action<int> set)
        {
            int n = Math.Min(max, have);
            if (n <= 0)
                return 0;
            set(have - n);
            return n;
        }

        // ------------------------------------------------------------------ hero resources

        private static IEnumerable<StoreDef> BuildResources()
        {
            yield return StackResource("harden", "Guard", a => a.HardenStacks, (a, v) => a.HardenStacks = v,
                a => a.HardenTurns, (a, v) => a.HardenTurns = v);
            yield return StackResource("fortify", "Fortify", a => a.FortifyStacks, (a, v) => a.FortifyStacks = v,
                a => a.FortifyTurns, (a, v) => a.FortifyTurns = v);
            yield return StackResource("focus", "Focus", a => a.FocusStacks, (a, v) => a.FocusStacks = v,
                a => a.FocusTurns, (a, v) => a.FocusTurns = v);

            yield return new StoreDef("haste", "Haste", StoreKind.Resource, StoreScope.Turn,
                read: TempoStatuses.Haste,
                add: TempoStatuses.AddHaste,
                spend: (a, max) => TempoStatuses.Spend(a, "haste", max));

            yield return new StoreDef("temphp", "Temporary HP", StoreKind.Resource, StoreScope.Turn,
                read: a => a.TemporaryHP ?? 0,
                add: (a, n) =>
                {
                    a.TemporaryHP = (a.TemporaryHP ?? 0) + n;
                    a.TemporaryHPTurns = Math.Max(a.TemporaryHPTurns, DefaultStatusTurns);
                    return n;
                },
                spend: (a, max) =>
                {
                    int have = a.TemporaryHP ?? 0;
                    int n = Math.Min(max, have);
                    if (n <= 0) return 0;
                    a.TemporaryHP = have - n > 0 ? have - n : null;
                    if (a.TemporaryHP == null) a.TemporaryHPTurns = 0;
                    return n;
                });

            // Miss salvage: each charge turns one later miss into a hit (Second Chance, SALVAGE MISS).
            yield return new StoreDef("salvage", "Miss salvage", StoreKind.Resource, StoreScope.Fight,
                read: RPGGame.Actions.Conditional.CombatTriggerContext.GetMissSalvageCharges,
                add: (a, n) =>
                {
                    RPGGame.Actions.Conditional.CombatTriggerContext.AddMissSalvageCharges(a, n);
                    return n;
                },
                spend: (a, max) =>
                {
                    int n = 0;
                    while (n < max && RPGGame.Actions.Conditional.CombatTriggerContext.TryConsumeMissSalvage(a))
                        n++;
                    return n;
                });

            foreach (var (id, label) in FightCounterIds)
                yield return FightCounter(id, label);
            foreach (var (id, label) in ArmedSwings.Kinds)
                yield return FightCounter(id, label, topUp: true);
            // TEST_Barbarian_v1 rows 2-5 (BarbarianKit, 2026-12-21).
            foreach (var (id, label) in BarbarianKit.FightCounters)
                yield return FightCounter(id, label);
            yield return BarbarianKit.WearStore();
            yield return BlockPool.Store();
        }

        // ------------------------------------------------------------------ fight counters

        /// <summary>Plain fight-scoped tallies a skill's rules keep (Snake Eyes' Loaded). Cleared at fight start.</summary>
        private static readonly (string Id, string Label)[] FightCounterIds =
        {
            ("loaded", "Loaded"),
            // 2026-11-28: prevention charges. Ward: each blocks one incoming hit (HitEvents); resist: each cancels one
            // status the other side puts on you (StatusGuard).
            ("ward", "Ward"), ("resist", "Resist")
        };

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Actor, Dictionary<string, int>> _counters = new();

        /// <param name="topUp">ADD n raises the counter to n instead of adding (charges for "your next n actions":
        /// using the card again refreshes them, it does not stack).</param>
        private static StoreDef FightCounter(string id, string label, bool topUp = false) =>
            new(id, label, StoreKind.Resource, StoreScope.Fight,
                read: a => _counters.TryGetValue(a, out var map) ? map.GetValueOrDefault(id) : 0,
                add: (a, n) =>
                {
                    var map = _counters.GetOrCreateValue(a);
                    int before = map.GetValueOrDefault(id);
                    map[id] = topUp ? Math.Max(before, n) : before + n;
                    return map[id] - before;
                },
                spend: (a, max) =>
                {
                    if (!_counters.TryGetValue(a, out var map))
                        return 0;
                    int n = Math.Min(max, map.GetValueOrDefault(id));
                    if (n > 0)
                        map[id] -= n;
                    return n;
                });

        /// <summary>New fight: clears the actor's fight counters.</summary>
        public static void ResetFightCounters(Actor? actor)
        {
            if (actor == null)
                return;
            _counters.Remove(actor);
            BlockPool.Reset(actor);
        }

        private static StoreDef StackResource(string id, string label,
            Func<Actor, int?> getStacks, Action<Actor, int?> setStacks,
            Func<Actor, int> getTurns, Action<Actor, int> setTurns) =>
            new(id, label, StoreKind.Resource, StoreScope.Turn,
                read: a => getTurns(a) > 0 ? getStacks(a) ?? 0 : 0,
                add: (a, n) =>
                {
                    setStacks(a, (getStacks(a) ?? 0) + n);
                    setTurns(a, Math.Max(getTurns(a), DefaultStatusTurns));
                    return n;
                },
                spend: (a, max) =>
                {
                    int have = getTurns(a) > 0 ? getStacks(a) ?? 0 : 0;
                    int n = Math.Min(max, have);
                    if (n <= 0) return 0;
                    if (n >= have)
                    {
                        setStacks(a, null);
                        setTurns(a, 0);
                    }
                    else
                    {
                        setStacks(a, have - n);
                    }
                    return n;
                });
    }
}
