using System;
using System.Threading;

namespace RPGGame
{
    /// <summary>
    /// Centralized random number generation utility
    /// Eliminates duplication of Random instances across the codebase
    /// </summary>
    public static class RandomUtility
    {
        private static readonly AsyncLocal<Random?> _scoped = new();

        /// <summary>Interactive play's gameplay stream: the game's own generator (<see cref="DfRng"/>), seeded from entropy.</summary>
        private static readonly DfRng _entropy = DfRng.FromEntropy();

        /// <summary>
        /// Generator for the current async flow: a seeded scope (simulation) when active, otherwise the process gameplay
        /// stream. Both are <see cref="DfRng"/>, the portable generator the on-chain port reproduces.
        /// Combat code should draw from this so seeded sims replay identically.
        /// </summary>
        public static Random Current => _scoped.Value ?? _entropy;

        /// <summary>
        /// The cosmetic stream: flavor text, names, narrative picks. It is never the gameplay stream, so changing a
        /// flavor line never changes a fight (Codex 11-onchain/randomness.md).
        /// </summary>
        public static Random Cosmetic { get; } = DfRng.FromEntropy();

        /// <summary>
        /// Opens a sub-stream for <paramref name="scope"/> ("fight", "dungeon", …) until disposed. It takes exactly one
        /// draw d from the current stream and seeds the scope with mix(d XOR FNV-1a-64(scope)), so however many draws the
        /// scope makes, the parent stream moves by one: a draw added inside a fight never shifts the next fight.
        /// </summary>
        public static IDisposable BeginSubStream(string scope)
        {
            ulong d = Current is DfRng parent ? parent.NextU64() : unchecked((ulong)Current.NextInt64());
            return BeginSeededScope(new DfRng(DfRng.Mix(d ^ DfRng.Fnv1a64(scope))));
        }

        /// <summary>A seeded gameplay generator (the portable <see cref="DfRng"/>).</summary>
        public static Random Seeded(int seed) => new DfRng(seed);

        /// <summary>True with probability <paramref name="bp"/> / 10,000, drawn as one integer in [0, 10,000).</summary>
        public static bool ChanceBp(long bp)
        {
            if (bp <= 0)
                return false;
            if (bp >= 10_000)
                return true;
            return Current.Next(10_000) < bp;
        }

        /// <summary>True with probability <paramref name="percent"/> / 100 (converted to basis points, nearest).</summary>
        public static bool ChancePercent(double percent) => ChanceBp(RPGGame.Combat.FixedMath.PctToBp(percent));

        /// <summary>
        /// Weighted pick over integer weights in list order: one draw in [0, total), then walk the list. Weights &lt;= 0
        /// never win. Returns -1 when no weight is positive.
        /// </summary>
        public static int WeightedIndex(System.Collections.Generic.IReadOnlyList<long> weights, Random? rng = null)
        {
            long total = 0;
            foreach (long w in weights)
                if (w > 0) total += w;
            if (total <= 0)
                return -1;
            long r = (rng ?? Current).NextInt64(total);
            for (int i = 0; i < weights.Count; i++)
            {
                if (weights[i] <= 0) continue;
                if (r < weights[i]) return i;
                r -= weights[i];
            }
            return weights.Count - 1;
        }

        /// <summary>True while a seeded scope (e.g. a simulation) is active on this async flow.</summary>
        public static bool InSeededScope => _scoped.Value != null;

        /// <summary>Routes <see cref="Current"/> to <paramref name="rng"/> for this async flow until disposed.</summary>
        public static IDisposable BeginSeededScope(Random rng)
        {
            var previous = _scoped.Value;
            _scoped.Value = rng;
            return new ScopeRestore(previous);
        }

        private sealed class ScopeRestore : IDisposable
        {
            private readonly Random? _previous;
            public ScopeRestore(Random? previous) => _previous = previous;
            public void Dispose() => _scoped.Value = _previous;
        }

        /// <summary>
        /// A <see cref="Random"/> that forwards every draw to <see cref="Current"/>. Hand it to code that keeps a Random
        /// in a field (loot selectors, dungeon generation) so cached instances still follow a seeded sim scope.
        /// </summary>
        public static Random Ambient { get; } = new AmbientRandom();

        private sealed class AmbientRandom : Random
        {
            public override int Next() => Current.Next();
            public override int Next(int maxValue) => Current.Next(maxValue);
            public override int Next(int minValue, int maxValue) => Current.Next(minValue, maxValue);
            public override long NextInt64() => Current.NextInt64();
            public override long NextInt64(long maxValue) => Current.NextInt64(maxValue);
            public override long NextInt64(long minValue, long maxValue) => Current.NextInt64(minValue, maxValue);
            public override double NextDouble() => Current.NextDouble();
            public override float NextSingle() => Current.NextSingle();
            public override void NextBytes(byte[] buffer) => Current.NextBytes(buffer);
            public override void NextBytes(Span<byte> buffer) => Current.NextBytes(buffer);
            protected override double Sample() => Current.NextDouble();
        }

        /// <summary>
        /// Gets a random integer between min (inclusive) and max (exclusive)
        /// </summary>
        /// <param name="min">Minimum value (inclusive)</param>
        /// <param name="max">Maximum value (exclusive)</param>
        /// <returns>A random integer</returns>
        public static int Next(int min, int max)
        {
            return Current.Next(min, max);
        }

        /// <summary>
        /// Gets a random integer between 0 (inclusive) and max (exclusive)
        /// </summary>
        /// <param name="max">Maximum value (exclusive)</param>
        /// <returns>A random integer</returns>
        public static int Next(int max)
        {
            return Current.Next(max);
        }

        /// <summary>
        /// Gets a random double between 0.0 and 1.0
        /// </summary>
        /// <returns>A random double</returns>
        public static double NextDouble()
        {
            return Current.NextDouble();
        }

        /// <summary>
        /// Gets a random double between min and max
        /// </summary>
        /// <param name="min">Minimum value</param>
        /// <param name="max">Maximum value</param>
        /// <returns>A random double</returns>
        public static double NextDouble(double min, double max)
        {
            return min + (Current.NextDouble() * (max - min));
        }

        /// <summary>
        /// Selects a random element from an array
        /// </summary>
        /// <typeparam name="T">The type of elements</typeparam>
        /// <param name="array">The array to select from</param>
        /// <returns>A random element from the array</returns>
        public static T NextElement<T>(T[] array)
        {
            if (array == null || array.Length == 0)
                throw new ArgumentException("Array cannot be null or empty");
            
            return array[Current.Next(array.Length)];
        }

        /// <summary>
        /// Selects a random element from a list
        /// </summary>
        /// <typeparam name="T">The type of elements</typeparam>
        /// <param name="list">The list to select from</param>
        /// <returns>A random element from the list</returns>
        public static T NextElement<T>(System.Collections.Generic.List<T> list)
        {
            if (list == null || list.Count == 0)
                throw new ArgumentException("List cannot be null or empty");
            
            return list[Current.Next(list.Count)];
        }

        /// <summary>
        /// Selects a random element from a collection
        /// </summary>
        /// <typeparam name="T">The type of elements</typeparam>
        /// <param name="collection">The collection to select from</param>
        /// <returns>A random element from the collection</returns>
        public static T NextElement<T>(System.Collections.Generic.IEnumerable<T> collection)
        {
            if (collection == null)
                throw new ArgumentException("Collection cannot be null");
            
            var list = collection.ToList();
            if (list.Count == 0)
                throw new ArgumentException("Collection cannot be empty");
            
            return list[Current.Next(list.Count)];
        }

        /// <summary>
        /// Generates a random boolean value
        /// </summary>
        /// <returns>A random boolean</returns>
        public static bool NextBool()
        {
            return Current.Next(2) == 1;
        }

        /// <summary>
        /// Generates a random boolean with a specified probability
        /// </summary>
        /// <param name="probability">Probability of returning true (0.0 to 1.0)</param>
        /// <returns>A random boolean</returns>
        public static bool NextBool(double probability)
        {
            return ChanceBp(RPGGame.Combat.FixedMath.ToBp(probability));
        }

        /// <summary>
        /// A shuffled copy (Fisher-Yates from the last index down, j = Next(i + 1)), the one shuffle a port implements.
        /// </summary>
        public static System.Collections.Generic.List<T> Shuffled<T>(System.Collections.Generic.IEnumerable<T> items, Random? rng = null)
        {
            var list = new System.Collections.Generic.List<T>(items);
            var r = rng ?? Current;
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = r.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
            return list;
        }

        /// <summary>
        /// Shuffles an array in place using Fisher-Yates algorithm
        /// </summary>
        /// <typeparam name="T">The type of elements</typeparam>
        /// <param name="array">The array to shuffle</param>
        public static void Shuffle<T>(T[] array)
        {
            if (array == null || array.Length <= 1)
                return;
            
            for (int i = array.Length - 1; i > 0; i--)
            {
                int j = Current.Next(i + 1);
                (array[i], array[j]) = (array[j], array[i]);
            }
        }

        /// <summary>
        /// Shuffles a list in place using Fisher-Yates algorithm
        /// </summary>
        /// <typeparam name="T">The type of elements</typeparam>
        /// <param name="list">The list to shuffle</param>
        public static void Shuffle<T>(System.Collections.Generic.List<T> list)
        {
            if (list == null || list.Count <= 1)
                return;
            
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Current.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

    }
}
