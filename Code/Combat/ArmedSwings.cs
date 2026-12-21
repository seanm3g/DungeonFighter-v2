using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace RPGGame
{
    /// <summary>
    /// "Your next 2 actions ..." charges (TEST_Barbarian_v1, 2026-12-11). A card arms them with <c>ADD frenzy|feast|cull n</c>
    /// (fight counters that top up to n, never stack). Each of the hero's own swings that starts with a charge spends one
    /// and is armed for that swing, hit or miss; the swing that armed them is not one of the n. A replay of an armed swing
    /// keeps its arming but spends nothing, and so does a re-roll (<see cref="BarbarianKit"/>): it is the same action.
    /// <list type="bullet">
    /// <item><c>frenzy</c> (2026-12-21): a swing that rolls a plain HIT lands, keeps the combo and rolls again for the same
    /// card (<see cref="BarbarianKit.AfterRoll"/>; once per action).</item>
    /// <item><c>feast</c>: a kill heals HP equal to your STR.</item>
    /// <item><c>cull</c>: against a foe below 50% HP, +1 base damage per STR (raised by Brute Force like all STR damage).</item>
    /// </list>
    /// </summary>
    public static class ArmedSwings
    {
        public const string Frenzy = "frenzy", Feast = "feast", Cull = "cull";

        /// <summary>The charge stores (<see cref="Stores"/> fight counters).</summary>
        public static readonly (string Id, string Label)[] Kinds =
            { (Frenzy, "Frenzy"), (Feast, "Feast"), (Cull, "Cull") };

        private sealed class Armed
        {
            public readonly HashSet<string> Kinds = new(StringComparer.OrdinalIgnoreCase);
        }

        private static readonly ConditionalWeakTable<Character, Armed> _armed = new();

        /// <summary>Start of the hero's own (outer) swing: spends one of each charge it holds and arms this swing.</summary>
        public static void BeginSwing(Character hero)
        {
            if (hero is Enemy || BarbarianKit.IsRerollSwing(hero))
                return;
            _armed.Remove(hero);
            Armed? armed = null;
            foreach (var (id, _) in Kinds)
                if (Stores.Get(hero, id) > 0 && Stores.Spend(hero, id, 1) > 0)
                    (armed ??= _armed.GetOrCreateValue(hero)).Kinds.Add(id);
        }

        /// <summary>End of the hero's outer swing (its replays done).</summary>
        public static void EndSwing(Character hero)
        {
            if (!BarbarianKit.HasPendingReroll(hero))
                _armed.Remove(hero);
        }

        /// <summary>True when the hero's current swing is armed with <paramref name="kind"/>.</summary>
        public static bool IsArmed(Character? hero, string kind) =>
            hero != null && _armed.TryGetValue(hero, out var a) && a.Kinds.Contains(kind);

        /// <summary>Cull: flat base damage for this swing against <paramref name="target"/> (0 when not armed or the foe is at 50%+ HP).</summary>
        public static int CullFlatDamage(Character hero, Actor? target)
        {
            if (target is not Character foe || foe.MaxHealth <= 0 || !IsArmed(hero, Cull))
                return 0;
            if (foe.CurrentHealth * 2 >= foe.GetEffectiveMaxHealth())
                return 0;
            int str = Math.Max(0, hero.GetEffectiveStrength());
            return (int)Math.Floor(str * CharacterFacade.StatDamageBoost(hero));
        }

        /// <summary>Feast: heals STR when this armed swing killed <paramref name="target"/> (alive before it).</summary>
        public static void AfterOutcome(Character hero, Actor? target, bool targetWasAlive, List<string> messages)
        {
            if (!IsArmed(hero, Feast) || !targetWasAlive || target is not Character foe || foe.IsAlive)
                return;
            int heal = Math.Max(0, hero.GetEffectiveStrength());
            if (heal <= 0 || !hero.IsAlive)
                return;
            int before = hero.CurrentHealth;
            hero.Heal(heal);
            int healed = hero.CurrentHealth - before;
            if (healed > 0)
                messages.Add($"{hero.Name} feasts on the kill and heals {healed} HP.");
        }
    }
}
