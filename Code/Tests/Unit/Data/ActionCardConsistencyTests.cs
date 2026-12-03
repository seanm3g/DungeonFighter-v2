using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Data
{
    /// <summary>
    /// The active card set's retired-name aliases: an old save or item naming a retired card loads the set's card.
    /// </summary>
    public static class ActionCardConsistencyTests
    {
        public static void RunAllTests()
        {
            Console.WriteLine("=== ActionCardConsistency Tests ===\n");
            int run = 0, passed = 0, failed = 0;

            ActionLoader.EnsureLoaded();
            TestRenamedActionsResolveFromOldNames(ref run, ref passed, ref failed);

            TestBase.PrintSummary("ActionCardConsistency Tests", run, passed, failed);
        }

        /// <summary>Retired card names (old saves, old item rolls) load as the active set's card named in its ActionAliases.json.</summary>
        private static void TestRenamedActionsResolveFromOldNames(ref int run, ref int passed, ref int failed)
        {
            var aliases = CardSet.Aliases();
            TestBase.AssertTrue(aliases.Count > 0, "the active card set ships retired-name aliases", ref run, ref passed, ref failed);
            int wrong = 0;
            var bad = new List<string>();
            foreach (var (oldName, newName) in aliases)
            {
                string got = ActionLoader.GetAction(oldName)?.Name ?? "";
                if (string.Equals(got, newName, StringComparison.OrdinalIgnoreCase))
                    continue;
                wrong++;
                if (bad.Count < 8)
                    bad.Add($"{oldName} -> '{got}' (want {newName})");
            }
            TestBase.AssertEqual(0, wrong, $"every retired name loads as its alias target ({string.Join("; ", bad)})",
                ref run, ref passed, ref failed);
        }
    }
}
