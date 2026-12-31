using System;

namespace RPGGame.Combat.Events
{
    /// <summary>
    /// The per-hit layer (2026-11-28, Documentation/RULE_WIRING.md). Rule events are per swing (ONCONNECT, ONCRITICAL,
    /// ONTAKEHIT fire once for a multi-hit card); these fire once per damaging hit:
    /// <list type="bullet">
    /// <item>ONEACHHIT: each hit of your swing that deals damage (a 3-hit card fires it 3 times); the swinging card hears it.</item>
    /// <item>ONEACHHITTAKEN: each hit you take.</item>
    /// </list>
    /// The key <c>HIT</c> is the hit's number in its swing (1..n), <c>AMOUNT</c> / <c>DEALT</c> / <c>TAKEN</c> its damage.
    /// Each hit is its own chain (a rule can fire on every hit). Also the ward store: one charge blocks one incoming hit.
    /// Nothing is raised when no rule owner listens.
    /// </summary>
    public static class HitEvents
    {
        public const string EachHit = "ONEACHHIT";
        public const string EachHitTaken = "ONEACHHITTAKEN";
        public const string WardStore = "ward";

        [ThreadStatic] private static int _hit;

        /// <summary>1-based number of the hit resolving now (0 outside a hit).</summary>
        public static int CurrentHit => _hit;

        private static bool OtherSide(Actor source, Actor target) =>
            !ReferenceEquals(source, target) && (source is Enemy) != (target is Enemy);

        /// <summary>
        /// Damage a hit by <paramref name="source"/> lands on <paramref name="target"/>: 0 when the target spends a ward charge
        /// to block it, else <paramref name="damage"/>.
        /// </summary>
        public static int Ward(Actor source, Actor target, int damage)
        {
            if (damage <= 0 || !OtherSide(source, target) || Stores.Get(target, WardStore) <= 0)
                return damage;
            Stores.Spend(target, WardStore, 1);
            RPGGame.DebugLogger.WriteCombatDebug("Rules", $"{target.Name}'s ward blocks a hit from {source.Name} ({damage} damage)");
            return 0;
        }

        /// <summary>
        /// The hero's block (<see cref="BlockPool"/>) against one live swing: each hit takes from it before armor reduces the rest.
        /// Passed only by swings that land, so previews never spend it.
        /// </summary>
        public sealed class SwingBlock
        {
            private readonly Actor _source, _target;

            /// <summary>Damage the block took this swing.</summary>
            public int Blocked { get; private set; }

            public SwingBlock(Actor source, Actor target)
            {
                _source = source;
                _target = target;
                BlockPool.TakeRollLines(); // rolls from outside a swing do not belong in this one's log
            }

            /// <summary>What is left of a hit after the block. A ward blocks the whole hit, so block is kept.</summary>
            public int Take(int damage)
            {
                if (damage <= 0 || _target is not Character hero || hero is Enemy || ReferenceEquals(_source, _target)
                    || Stores.Get(hero, WardStore) > 0)
                    return damage;
                int blocked = Stores.Spend(hero, BlockPool.Id, damage);
                Blocked += blocked;
                return damage - blocked;
            }

            /// <summary>Combat log line, or null when nothing was blocked.</summary>
            public string? Message => Blocked <= 0 ? null : $"{_target.Name}'s block takes {Blocked} damage";
        }

        /// <summary>Hit <paramref name="hitIndex"/> (0-based) of a swing landed <paramref name="damage"/>.</summary>
        public static void Landed(Actor source, Actor target, int hitIndex, int damage)
        {
            if (damage <= 0 || !OtherSide(source, target))
                return;
            RPGGame.Combat.Rules.Tallies.Hit(source, target, damage);
            bool deal = source is Character s && StateEvents.Listens(s, EachHit);
            bool take = target is Character t && StateEvents.Listens(t, EachHitTaken);
            if (!deal && !take)
                return;
            int saved = _hit;
            _hit = hitIndex + 1;
            try
            {
                if (deal)
                    HeroEventHub.Raise((Character)source, EachHit, null, damage, isolated: true);
                if (take)
                    HeroEventHub.Raise((Character)target, EachHitTaken, null, damage, isolated: true);
            }
            finally
            {
                _hit = saved;
            }
        }
    }
}
