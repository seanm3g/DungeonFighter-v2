using System;

namespace RPGGame.Tests.Runners
{
    /// <summary>Substring matching for filtered test runs (--run-test-filter).</summary>
    public static class TestRunFilter
    {
        public static bool Matches(string suiteName, string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
                return true;

            if (suiteName.Contains(filter, StringComparison.OrdinalIgnoreCase))
                return true;

            string withoutTests = suiteName.EndsWith("Tests", StringComparison.OrdinalIgnoreCase)
                ? suiteName[..^5]
                : suiteName;

            // (No reverse match: "DungeonEnemyGeneration" used to match the "Dungeon" suite and run that instead.)
            return withoutTests.Contains(filter, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True when <paramref name="filter"/> names the suite exactly (with or without the "Tests"/"Test" suffix).</summary>
        public static bool IsExact(string suiteName, string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
                return false;
            static string Bare(string s) => s.EndsWith("Tests", StringComparison.OrdinalIgnoreCase) ? s[..^5]
                : s.EndsWith("Test", StringComparison.OrdinalIgnoreCase) ? s[..^4] : s;
            return string.Equals(Bare(suiteName.Trim()), Bare(filter.Trim()), StringComparison.OrdinalIgnoreCase);
        }
    }
}
