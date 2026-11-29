using System.Collections.Generic;
using System.Linq;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Who an APPLY lands on (2026-11-28): the target by default; <c>ALL</c> = every living enemy in the room (the one you
    /// fight and those waiting), <c>RANDOM</c> = one of them at random, <c>LOWEST</c> = the one with the lowest HP %.
    /// An enemy's lines have one foe (the hero), so the word changes nothing for them.
    /// </summary>
    public static class RuleTargets
    {
        public static List<Actor> Resolve(Character source, Actor target, string? mode)
        {
            if (mode == null || source is Enemy)
                return new List<Actor> { target };
            var living = new List<Actor>();
            if (target is Enemy current && current.IsAlive)
                living.Add(current);
            foreach (var e in CombatEnvironmentContext.CurrentRoom?.GetEnemies() ?? new List<Enemy>())
                if (e.IsAlive && !living.Contains(e))
                    living.Add(e);
            if (living.Count == 0)
                return new List<Actor> { target };
            return mode switch
            {
                "all" => living,
                "random" => new List<Actor> { living[RandomUtility.Next(living.Count)] },
                "lowest" => new List<Actor>
                {
                    living.OrderBy(a => a is Character c ? c.GetHealthPercentage() : 1.0).First()
                },
                _ => new List<Actor> { target }
            };
        }
    }
}
