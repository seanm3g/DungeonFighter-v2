using System;
using System.Runtime.CompilerServices;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Max HP from rules (2026-11-29, Documentation/RULE_WIRING.md): passive <c>WHILE [IF ...] -> MAXHP n | n%</c> and
    /// <c>GRANT MAXHP n[%] FOR fight|dungeon</c>. Flat points add; percents are of your max HP before rules. A grant also
    /// heals the HP it adds; a passive line that switches on or off changes the cap only (HP above a lower cap stays until
    /// you take damage). Heroes only: enemy HP is spawn data. Reads the hero's cached rule book flag
    /// (<see cref="RuleBook.HasMaxHp"/>).
    /// </summary>
    public static class MaxHpBonus
    {
        private sealed class Grants
        {
            public double Flat, Pct;
        }

        private static readonly ConditionalWeakTable<Character, Grants> _fight = new(), _dungeon = new();
        [ThreadStatic] private static int _depth;

        /// <summary>Rule max HP on top of <paramref name="baseMax"/> (max HP before rules).</summary>
        public static int For(Character hero, int baseMax)
        {
            if (hero is Enemy || baseMax <= 0 || _depth > 0)
                return 0;
            double flat = 0, pct = 0;
            _depth++;
            try
            {
                if (RuleBook.HasMaxHp(hero))
                    (flat, pct) = CrossWires.MaxHpPassive(hero);
            }
            finally
            {
                _depth--;
            }
            foreach (var table in new[] { _fight, _dungeon })
                if (table.TryGetValue(hero, out var g))
                {
                    flat += g.Flat;
                    pct += g.Pct;
                }
            if (flat == 0 && pct == 0)
                return 0;
            // Never below 1 max HP.
            return Math.Max(1 - baseMax, RPGGame.Combat.FixedMath.Units(flat) + RPGGame.Combat.FixedMath.PctOf(baseMax, pct));
        }

        /// <summary>GRANT MAXHP n[%] FOR fight|dungeon: raises the cap and heals the HP it added.</summary>
        public static bool Grant(Character hero, double amount, bool percent, string? scope)
        {
            if (hero is Enemy || amount <= 0)
                return false;
            int before = hero.GetEffectiveMaxHealth();
            var g = (scope == "dungeon" ? _dungeon : _fight).GetOrCreateValue(hero);
            if (percent) g.Pct += amount; else g.Flat += amount;
            int gained = hero.GetEffectiveMaxHealth() - before;
            if (gained > 0 && hero.CurrentHealth > 0)
                hero.Heal(gained);
            return gained > 0;
        }

        public static void ResetFight(Character? hero)
        {
            if (hero != null)
                _fight.Remove(hero);
        }

        public static void ResetDungeon(Character? hero)
        {
            if (hero != null)
                _dungeon.Remove(hero);
        }
    }
}
