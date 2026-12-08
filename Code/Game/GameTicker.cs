using System;
using System.Threading;

namespace RPGGame
{
    /// <summary>
    /// The combat clock: a whole number of ticks (100 per second, <see cref="Combat.FixedMath.TicksPerSecond"/>).
    /// It moves only when combat advances it (swing durations and the documented jumps), never with wall time, so a fight
    /// replays the same in the UI, in headless sims and on chain (Codex 11-onchain/determinism-contract.md; 2026-12-08:
    /// the background real-time ticker was removed). Seconds are a display view: ticks ÷ 100.
    /// </summary>
    public class GameTicker
    {
        private static GameTicker? _instance;
        private static readonly object _lock = new object();

        /// <summary>
        /// When non-null, combat time for this logical async flow is isolated from the global clock
        /// (used for Action Lab encounter Monte Carlo so parallel workers do not share <see cref="_ticks"/>).
        /// </summary>
        private static readonly AsyncLocal<long?> AsyncIsolatedEncounterTicks = new();

        /// <summary>Begin isolated encounter clock for the current async context; dispose to restore global clock reads.</summary>
        public static IDisposable BeginIsolatedEncounterGameTime()
        {
            AsyncIsolatedEncounterTicks.Value = 0;
            return new AsyncIsolatedEncounterGameTimeScope();
        }

        private sealed class AsyncIsolatedEncounterGameTimeScope : IDisposable
        {
            public void Dispose() => AsyncIsolatedEncounterTicks.Value = null;
        }

        private readonly object _timeLock = new object();
        private long _ticks;
        private bool _isRunning;

        public static GameTicker Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        _instance ??= new GameTicker();
                    }
                }
                return _instance;
            }
        }

        private GameTicker()
        {
        }

        /// <summary>Current combat time in whole ticks.</summary>
        public long CurrentTicks
        {
            get
            {
                if (AsyncIsolatedEncounterTicks.Value is long isolated)
                    return isolated;
                lock (_timeLock)
                    return _ticks;
            }
        }

        /// <summary>Current combat time in seconds (ticks ÷ 100).</summary>
        public double GameTime => Combat.FixedMath.TicksToSeconds(CurrentTicks);

        /// <summary>Kept for callers that start the game loop; the clock no longer runs on wall time.</summary>
        public bool IsRunning => _isRunning;

        /// <summary>Marks the game as running. Does not move the clock.</summary>
        public void Start() => _isRunning = true;

        /// <summary>Marks the game as stopped.</summary>
        public void Stop(bool waitForExit = true) => _isRunning = false;

        public void Reset()
        {
            if (AsyncIsolatedEncounterTicks.Value.HasValue)
            {
                AsyncIsolatedEncounterTicks.Value = 0;
                return;
            }

            lock (_timeLock)
                _ticks = 0;
        }

        /// <summary>Current combat time in seconds.</summary>
        public double GetCurrentGameTime() => GameTime;

        /// <summary>Advances the clock by whole ticks.</summary>
        public void AdvanceTicks(long ticks)
        {
            if (ticks <= 0)
                return;
            if (AsyncIsolatedEncounterTicks.Value is long isolated)
            {
                AsyncIsolatedEncounterTicks.Value = isolated + ticks;
                return;
            }

            lock (_timeLock)
                _ticks += ticks;
        }

        /// <summary>Advances the clock by seconds, floored to whole ticks.</summary>
        public void AdvanceGameTime(double timeAmount) => AdvanceTicks(Combat.FixedMath.ToTicks(timeAmount));
    }
}
