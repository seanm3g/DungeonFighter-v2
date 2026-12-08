using System;
using System.Text;
using System.Threading;

namespace RPGGame
{
    /// <summary>
    /// The game's one random generator (on-chain port contract, 2026-12-08; Codex 11-onchain/randomness.md). It replaces
    /// .NET's <see cref="Random"/> algorithm everywhere gameplay draws, so a Solana program can reproduce every draw.
    /// <para><b>Counter-based SplitMix64.</b> Draw n (n = 1, 2, …) of a stream with seed s is
    /// <c>mix(s + n × 0x9E3779B97F4A7C15)</c>, all arithmetic wrapping u64, where mix is the SplitMix64 finalizer.
    /// No state but the counter, so a port needs only (seed, counter).</para>
    /// <para><b>Mappings</b> (a port implements exactly these):
    /// <list type="bullet">
    /// <item>integer in [0, n): rejection sampling. Accept x when x ≤ u64::MAX − ((u64::MAX % n) + 1) % n, return x % n;
    /// otherwise draw again. Never biased, never a float.</item>
    /// <item>fraction in [0, 1): (x &gt;&gt; 11) × 2^−53, exact. A chance check "u &lt; p" equals
    /// "(x &gt;&gt; 11) &lt; ceil(p × 2^53)", which a port precomputes from data.</item>
    /// <item>chance in basis points: <see cref="ChanceBp"/> draws an integer in [0, 10,000) and succeeds below bp.</item>
    /// </list></para>
    /// <para><b>Streams.</b> <see cref="Stream(ulong, string)"/> derives an independent stream for a named scope:
    /// seed' = mix(seed XOR FNV-1a-64(scope)). A draw added in one scope never shifts another.</para>
    /// </summary>
    public sealed class DfRng : Random
    {
        public const ulong Gamma = 0x9E3779B97F4A7C15UL;

        /// <summary>The stream's seed.</summary>
        public ulong Seed { get; }

        private long _counter;

        /// <summary>Draws made so far (the next draw is number Counter + 1).</summary>
        public long Counter => Interlocked.Read(ref _counter);

        public DfRng(ulong seed) => Seed = seed;

        /// <summary>Seeds from a 32-bit seed (sims and tools pass ints): the seed is sign-extended to 64 bits.</summary>
        public DfRng(int seed) : this(unchecked((ulong)(long)seed)) { }

        /// <summary>A stream seeded from fresh entropy (interactive play, cosmetic text).</summary>
        public static DfRng FromEntropy() => new DfRng(unchecked((ulong)Random.Shared.NextInt64() ^ ((ulong)Random.Shared.NextInt64() << 1)));

        /// <summary>The SplitMix64 finalizer.</summary>
        public static ulong Mix(ulong z)
        {
            unchecked
            {
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>FNV-1a 64-bit over the UTF-8 bytes of <paramref name="text"/>.</summary>
        public static ulong Fnv1a64(string text)
        {
            unchecked
            {
                ulong h = 0xCBF29CE484222325UL;
                foreach (byte b in Encoding.UTF8.GetBytes(text))
                {
                    h ^= b;
                    h *= 0x100000001B3UL;
                }
                return h;
            }
        }

        /// <summary>Seed of the named sub-stream of <paramref name="seed"/>.</summary>
        public static ulong StreamSeed(ulong seed, string scope) => Mix(seed ^ Fnv1a64(scope));

        /// <summary>An independent stream for <paramref name="scope"/> under <paramref name="seed"/>.</summary>
        public static DfRng Stream(ulong seed, string scope) => new DfRng(StreamSeed(seed, scope));

        /// <summary>An independent stream for <paramref name="scope"/> under this stream's seed.</summary>
        public DfRng Stream(string scope) => Stream(Seed, scope);

        /// <summary>Draw n of a stream, without a generator: mix(seed + n × gamma).</summary>
        public static ulong Draw(ulong seed, long n) => Mix(unchecked(seed + (ulong)n * Gamma));

        /// <summary>The next raw 64-bit draw.</summary>
        public ulong NextU64() => Draw(Seed, Interlocked.Increment(ref _counter));

        /// <summary>An unbiased integer in [0, n), by rejection sampling.</summary>
        public ulong NextBelow(ulong n)
        {
            if (n <= 1)
                return 0;
            ulong limit = ulong.MaxValue - ((ulong.MaxValue % n) + 1) % n;
            while (true)
            {
                ulong x = NextU64();
                if (x <= limit)
                    return x % n;
            }
        }

        /// <summary>True with probability bp / 10,000 (one draw in [0, 10,000)).</summary>
        public bool ChanceBp(long bp)
        {
            if (bp <= 0)
                return false;
            if (bp >= 10_000)
                return true;
            return (long)NextBelow(10_000) < bp;
        }

        public override int Next() => (int)NextBelow(int.MaxValue);

        public override int Next(int maxValue)
        {
            if (maxValue < 0)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            return (int)NextBelow((ulong)maxValue);
        }

        public override int Next(int minValue, int maxValue)
        {
            if (minValue > maxValue)
                throw new ArgumentOutOfRangeException(nameof(minValue));
            return (int)((long)minValue + (long)NextBelow((ulong)((long)maxValue - minValue)));
        }

        public override long NextInt64() => (long)NextBelow(long.MaxValue);

        public override long NextInt64(long maxValue)
        {
            if (maxValue < 0)
                throw new ArgumentOutOfRangeException(nameof(maxValue));
            return (long)NextBelow((ulong)maxValue);
        }

        public override long NextInt64(long minValue, long maxValue)
        {
            if (minValue > maxValue)
                throw new ArgumentOutOfRangeException(nameof(minValue));
            return unchecked(minValue + (long)NextBelow((ulong)(maxValue - minValue)));
        }

        /// <summary>(x &gt;&gt; 11) × 2^−53: exact, in [0, 1).</summary>
        public override double NextDouble() => (NextU64() >> 11) * (1.0 / (1UL << 53));

        public override float NextSingle() => (NextU64() >> 40) * (1.0f / (1 << 24));

        protected override double Sample() => NextDouble();

        public override void NextBytes(byte[] buffer) => NextBytes(buffer.AsSpan());

        public override void NextBytes(Span<byte> buffer)
        {
            int i = 0;
            while (i < buffer.Length)
            {
                ulong x = NextU64();
                for (int b = 0; b < 8 && i < buffer.Length; b++, i++)
                    buffer[i] = (byte)(x >> (8 * b));
            }
        }
    }
}
