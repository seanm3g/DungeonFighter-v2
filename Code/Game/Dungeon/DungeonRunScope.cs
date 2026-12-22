using System;
using System.Threading;
using System.Threading.Tasks;

namespace RPGGame
{
    /// <summary>
    /// The dungeon run the current async flow belongs to. Going to the main menu abandons the run: its waits end, its
    /// combat UI goes mute (<see cref="Combat.CombatUiMuteScope.IsMuted"/>) and it unwinds with an
    /// <see cref="OperationCanceledException"/> at its next checkpoint, so nothing of it reaches later screens or heroes.
    /// Flows outside a run (simulations, Stable fighters, the Action Lab) are never affected.
    /// </summary>
    public static class DungeonRunScope
    {
        public sealed class Run
        {
            private readonly CancellationTokenSource _cts = new();
            private readonly TaskCompletionSource<bool> _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public CancellationToken Token => _cts.Token;
            public bool IsAbandoned => _cts.IsCancellationRequested;

            /// <summary>Completes once the run has fully unwound.</summary>
            public Task Finished => _finished.Task;

            public void Abandon() => _cts.Cancel();
            public void Finish() => _finished.TrySetResult(true);
        }

        private static readonly AsyncLocal<Run?> Current = new();

        /// <summary>Makes <paramref name="run"/> the current flow's run. Call from an async method, whose return restores the caller's.</summary>
        internal static void Enter(Run run) => Current.Value = run;

        /// <summary>
        /// True while this flow's run is abandoned and still unwinding. False again once it has finished: timers created
        /// during the run keep its flow for good and must not stay muted.
        /// </summary>
        public static bool IsAbandoned => Current.Value is { IsAbandoned: true, Finished.IsCompleted: false };

        /// <summary>Cancelled when this flow's run is abandoned; never cancelled outside a run.</summary>
        public static CancellationToken Token => Current.Value?.Token ?? CancellationToken.None;

        public static void ThrowIfAbandoned() => Token.ThrowIfCancellationRequested();
    }
}
