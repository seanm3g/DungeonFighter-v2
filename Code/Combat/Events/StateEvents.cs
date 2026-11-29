using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Combat.Rules;

namespace RPGGame.Combat.Events
{
    /// <summary>
    /// State-change hub events (2026-11-28, Documentation/RULE_WIRING.md): things going down or ending, not only rising.
    /// <list type="bullet">
    /// <item>ONHPBELOW[:pct]: your HP drops from at/above pct% to below it (50 when no pct is written).</item>
    /// <item>ONHEAL: you heal (amount = HP healed).</item>
    /// <item>ONDODGE: the other side's attack misses you.</item>
    /// <item>ONLOSE[:store]: a status, resource or mint of yours runs out (expires, is spent to 0, wears off).</item>
    /// <item>ONWEAROFF[:status]: a status on the foe runs out.</item>
    /// </list>
    /// Heroes and enemies both hear them (an enemy's written lines, the card being swung). Nothing is raised when no rule
    /// owner listens, so sims and fights without such lines run exactly as before.
    /// </summary>
    public static class StateEvents
    {
        public const string HpBelow = "ONHPBELOW";
        public const string Heal = "ONHEAL";
        public const string Dodge = "ONDODGE";
        public const string Lose = "ONLOSE";
        public const string WearOff = "ONWEAROFF";

        /// <summary>Default ONHPBELOW threshold when the line names none.</summary>
        public const int DefaultHpPercent = 50;

        private static readonly ConditionalWeakTable<Actor, Dictionary<string, int>> _levels = new();

        /// <summary>Written WHEN tokens of this actor's rule owners for <paramref name="token"/> (book + swinging card).</summary>
        private static IEnumerable<string> Whens(Character c, string token)
        {
            foreach (var e in RuleBook.For(c))
                if (!e.Rule.IsPassive && IsToken(e.Rule.When, token))
                    yield return e.Rule.When;
            if (ActionRules.Swinging(c) is { } card)
                foreach (var r in ActionRules.For(card))
                    if (IsToken(r.When, token))
                        yield return r.When;
        }

        private static bool IsToken(string? when, string token) => TriggerEvents.TryGet(when, out var def) && def.Token == token;

        /// <summary>True while <paramref name="c"/> faces a living foe (heals and HP changes between fights raise nothing).</summary>
        private static bool InFight(Character c) => HeroEventHub.CurrentTarget(c) is Character foe && foe.IsAlive;

        public static bool Listens(Actor? actor, string token) => actor is Character c && Whens(c, token).Any();

        /// <summary>HP moved from <paramref name="before"/> to <paramref name="after"/>: ONHEAL on a rise, ONHPBELOW per crossed line.</summary>
        public static void OnHealthChanged(Character c, int before, int after)
        {
            if (before == after || !InFight(c))
                return;
            if (after > before)
            {
                if (before > 0 && Listens(c, Heal))
                    HeroEventHub.Raise(c, Heal, null, after - before);
                return;
            }
            int max = c.GetEffectiveMaxHealth();
            if (max <= 0)
                return;
            var crossed = new HashSet<int>();
            foreach (string when in Whens(c, HpBelow))
            {
                TriggerEvents.TryGet(when, out _, out string? arg);
                int pct = int.TryParse(arg, out int p) ? p : DefaultHpPercent;
                double line = max * pct / 100.0;
                if (before >= line && after < line && crossed.Add(pct))
                    HeroEventHub.Raise(c, HpBelow, arg, before - after);
            }
        }

        /// <summary>An attack by <paramref name="source"/> missed <paramref name="target"/>: ONDODGE for the target.</summary>
        public static void OnMissed(Actor source, Actor target)
        {
            if (ReferenceEquals(source, target) || (source is Enemy) == (target is Enemy) || target is not Character c)
                return;
            if (Listens(c, Dodge))
                HeroEventHub.Raise(c, Dodge);
        }

        /// <summary>
        /// Compares <paramref name="actor"/>'s stores with the last check: each that fell to 0 raises ONLOSE for the actor
        /// and, for a status, ONWEAROFF for <paramref name="foe"/>. Called after each action and after DoT ticks.
        /// </summary>
        public static void Check(Actor? actor, Actor? foe)
        {
            if (actor is not Character c || !InFight(c))
                return;
            bool lose = Listens(c, Lose);
            bool wear = foe is Character f && Listens(f, WearOff);
            if (!lose && !wear)
            {
                _levels.Remove(actor);
                return;
            }
            var now = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var def in Stores.All)
            {
                if (def.Kind == StoreKind.Mint && c is Enemy)
                    continue;
                int v = Stores.Get(actor, def.Id);
                if (v > 0)
                    now[def.Id] = v;
            }
            if (_levels.TryGetValue(actor, out var last))
            {
                foreach (var (id, _) in last)
                {
                    if (now.ContainsKey(id))
                        continue;
                    if (lose)
                        HeroEventHub.Raise(c, Lose, id);
                    if (wear && Stores.TryGet(id, out var def) && def.Kind == StoreKind.Status)
                        HeroEventHub.Raise((Character)foe!, WearOff, id);
                }
            }
            _levels.AddOrUpdate(actor, now);
        }

        /// <summary>Both sides after an action or a DoT tick.</summary>
        public static void CheckBoth(Actor? a, Actor? b)
        {
            Check(a, b);
            Check(b, a);
        }

        /// <summary>New fight: forget the last levels (a fight's leftovers do not "run out" at the next one).</summary>
        public static void ResetFight(Actor? actor)
        {
            if (actor != null)
                _levels.Remove(actor);
        }
    }
}
