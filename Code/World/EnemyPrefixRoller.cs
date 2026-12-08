using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// Rolls <c>EnemyPrefixes.json</c> prefixes onto freshly spawned room enemies, and gives each dungeon's final boss the
    /// boss prefix (Demon). Prefixes rename the enemy ("Giant Wolf"), add <see cref="Enemy.PrefixTags"/> (read by
    /// <see cref="RPGGame.Combat.StatusAffinity"/>) and add their effects as enemy affixes (<see cref="EnemyAffixRuntime.ApplyPrefixEffects"/>).
    /// </summary>
    public static class EnemyPrefixRoller
    {
        /// <summary>Prefixes this enemy could take: not boss-only, weight above 0, level and tag rules met.</summary>
        public static List<EnemyPrefixData> Eligible(Enemy enemy, IEnumerable<EnemyPrefixData> prefixes)
        {
            var tags = new HashSet<string>(enemy.Tags, StringComparer.OrdinalIgnoreCase);
            return prefixes
                .Where(p => !p.BossOnly && p.Weight > 0 && enemy.Level >= p.MinLevel)
                .Where(p => p.RequiresTags.All(tags.Contains))
                .Where(p => !p.ExcludesTags.Any(tags.Contains))
                .ToList();
        }

        /// <summary>
        /// Room spawn roll: with the file's level-scaled chance, picks one eligible prefix by weight. Returns the prefix
        /// applied, or null. Never re-prefixes an enemy.
        /// </summary>
        public static EnemyPrefixData? TryApplyRoomPrefix(Enemy? enemy, Random random, double chanceMultiplier = 1.0)
        {
            if (enemy == null || enemy.Prefix != null)
                return null;
            var file = EnemyPrefixLoader.Get();
            double chance = Math.Min(1.0, file.RoomRoll.ChanceAt(enemy.Level) * Math.Max(0.0, chanceMultiplier));
            if (file.Prefixes.Count == 0 || !random.Chance(chance))
                return null;
            var eligible = Eligible(enemy, file.Prefixes);
            if (eligible.Sum(p => Math.Max(0, p.Weight)) <= 0)
                return null;
            var p = random.Pick(eligible, x => x.Weight);
            enemy.ApplyPrefix(p.Name, p.Tags);
            EnemyAffixRuntime.ApplyPrefixEffects(enemy, p);
            return p;
        }

        /// <summary>The final boss always carries the boss prefix; it replaces any room prefix it rolled.</summary>
        public static void ApplyBossPrefix(Enemy? enemy)
        {
            if (enemy == null)
                return;
            var prefix = EnemyPrefixLoader.Find(EnemyPrefixLoader.Get().BossPrefix);
            if (prefix != null)
                enemy.ApplyPrefix(prefix.Name, prefix.Tags);
        }
    }
}
