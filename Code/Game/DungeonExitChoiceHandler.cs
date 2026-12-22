namespace RPGGame
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using RPGGame.UI;
    using RPGGame.UI.Avalonia;
    using RPGGame.UI.Avalonia.Managers;
    using RPGGame.UI.ColorSystem;

    /// <summary>
    /// Handles player choice to leave dungeon safely.
    /// This allows players to exit without rewards between rooms.
    /// </summary>
    public class DungeonExitChoiceHandler
    {
        private GameStateManager stateManager;
        private IUIManager? customUIManager;
        private DungeonDisplayManager displayManager;
        
        // Delegates
        public delegate void OnShowMessage(string message);
        
        public event OnShowMessage? ShowMessageEvent;
        
        // Task completion source to wait for player choice
        private TaskCompletionSource<bool>? exitChoiceTaskSource;
        
        public DungeonExitChoiceHandler(
            GameStateManager stateManager, 
            IUIManager? customUIManager,
            DungeonDisplayManager displayManager)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
            this.customUIManager = customUIManager;
            this.displayManager = displayManager ?? throw new ArgumentNullException(nameof(displayManager));
        }
        
        /// <summary>
        /// Display the exit choice menu and wait for player input
        /// </summary>
        /// <returns>True if player chose to exit, false if they chose to continue</returns>
        /// <summary>
        /// Headless (MCP-mode) answer to the exit prompt: true = leave the dungeon. Null always stays.
        /// Set by headless playthroughs (PLAYTODEATHBATCH --retreat-below).
        /// </summary>
        public static Func<Character?, bool>? HeadlessExitPolicy { get; set; }

        private static readonly System.Threading.AsyncLocal<Func<Character?, int, int, Task<bool>>?> ScopedExitDecider = new();

        /// <summary>
        /// For the current async flow only, the exit prompt is answered by <paramref name="decider"/>
        /// (hero, room just cleared, total rooms; true = leave). Stable fighters use it to wait for the player's call
        /// from the Stable screen while the dungeon run stays suspended. Dispose to restore.
        /// </summary>
        public static IDisposable BeginScopedExitDecider(Func<Character?, int, int, Task<bool>> decider)
        {
            var previous = ScopedExitDecider.Value;
            ScopedExitDecider.Value = decider;
            return new ScopedExitDeciderRestore(previous);
        }

        private sealed class ScopedExitDeciderRestore : IDisposable
        {
            private readonly Func<Character?, int, int, Task<bool>>? _previous;
            public ScopedExitDeciderRestore(Func<Character?, int, int, Task<bool>>? previous) => _previous = previous;
            public void Dispose() => ScopedExitDecider.Value = _previous;
        }

        public async Task<bool> ShowExitChoiceMenu(int currentRoom, int totalRooms, IReadOnlyList<List<ColoredText>>? scoutingReport = null)
        {
            if (ScopedExitDecider.Value is { } scopedDecider)
                return await scopedDecider(stateManager.CurrentPlayer, currentRoom, totalRooms);

            // MCP/agent mode: no nested input channel while RunDungeon blocks HandleInput
            if (RPGGame.MCP.MCPMode.IsActive)
                return HeadlessExitPolicy?.Invoke(stateManager.CurrentPlayer) ?? false;

            // Display the menu
            if (customUIManager is CanvasUICoordinator canvasUI)
            {
                // The fight's blow-by-blow is done: the choice screen opens on the last "{Enemy} has been defeated!".
                if (canvasUI.GetTextManager() is CanvasTextManager ctm)
                    ctm.DisplayManager.Buffer.TrimBeforeLastLineContaining(" has been defeated!");

                // Scouting report for the next room (the roll itself is never shown), under its own heading.
                if (scoutingReport != null)
                {
                    canvasUI.WriteLineColoredSegments(new List<ColoredText>(), UIMessageType.Environmental);
                    canvasUI.WriteLineColoredSegments(new List<ColoredText>(), UIMessageType.Environmental);
                    canvasUI.WriteLineColoredSegments(new ColoredTextBuilder().Add(WayAheadHeading, ColorPalette.Gold).Build(), UIMessageType.Title);
                    canvasUI.WriteLineColoredSegments(new List<ColoredText>(), UIMessageType.Environmental);
                    foreach (var line in scoutingReport)
                        canvasUI.WriteLineColoredSegments(line, UIMessageType.Environmental);
                }

                // The search / scouting text types in first; the choice only appears once it has finished.
                if (stateManager.CurrentPlayer != null && stateManager.CurrentRoom != null)
                    canvasUI.RenderRoomEntry(stateManager.CurrentRoom, stateManager.CurrentPlayer, stateManager.CurrentDungeon?.Name);
                if (await SimulationPacing.WaitForLogRevealAsync(canvasUI, stateManager.CurrentPlayer))
                    await SimulationPacing.DelayForCombatSpeedAsync(400);

                // The choice is two big buttons (CONTINUE / LEAVE) drawn along the bottom of the log box; blank rows keep
                // the log's last lines clear of them. Keys 1 / 2 still work.
                exitChoiceTaskSource = new TaskCompletionSource<bool>();
                DungeonExitChoicePrompt.Open();
                for (int i = 0; i < ExitChoiceButtonRows; i++)
                    canvasUI.WriteLineColoredSegments(new List<ColoredText>(), UIMessageType.Environmental);
                
                // Render the menu
                if (stateManager.CurrentPlayer != null && stateManager.CurrentRoom != null)
                {
                    canvasUI.RenderRoomEntry(
                        stateManager.CurrentRoom, 
                        stateManager.CurrentPlayer, 
                        stateManager.CurrentDungeon?.Name);
                }
            }
            
            // Headless with no canvas: still wait on HandleMenuInput (tests drive it directly).
            exitChoiceTaskSource ??= new TaskCompletionSource<bool>();

            // Wait for player choice (or for the run to be abandoned)
            bool shouldExit;
            try
            {
                var choice = exitChoiceTaskSource;
                using (DungeonRunScope.Token.Register(() => choice.TrySetCanceled()))
                    shouldExit = await choice.Task;
            }
            finally
            {
                DungeonExitChoicePrompt.Close();
                exitChoiceTaskSource = null;
            }
            
            return shouldExit;
        }

        private const string WayAheadHeading = "~ THE WAY AHEAD ~";

        /// <summary>Blank log rows under the scouting report, the height of the CONTINUE / LEAVE buttons plus a margin.</summary>
        private const int ExitChoiceButtonRows = 7;

        public static IReadOnlyList<List<ColoredText>> BuildExitChoiceMenuLines()
        {
            var separatorBuilder = new ColoredTextBuilder()
                .Add(AsciiArtAssets.UIText.Divider, ColorPalette.Info);

            var option1Builder = new ColoredTextBuilder()
                .Add("1", ColorPalette.Success)
                .Add(" - Stay and continue through the dungeon", ColorPalette.White);
            
            var option2Builder = new ColoredTextBuilder()
                .Add("2", ColorPalette.Warning)
                .Add(" - Leave the dungeon", ColorPalette.White);

            // Leading blank before the top divider; options sit flush against the bottom divider.
            return new List<List<ColoredText>>
            {
                new ColoredTextBuilder().Build(),
                separatorBuilder.Build(),
                option1Builder.Build(),
                option2Builder.Build(),
                separatorBuilder.Build()
            };
        }
        
        /// <summary>
        /// Handle menu input for exit choice
        /// </summary>
        public void HandleMenuInput(string input)
        {
            if (exitChoiceTaskSource == null || exitChoiceTaskSource.Task.IsCompleted)
            {
                // Not waiting for exit choice, ignore input
                return;
            }
            
            string trimmedInput = input?.Trim() ?? "";
            
            switch (trimmedInput)
            {
                case "1":
                    // Continue exploring
                    exitChoiceTaskSource.SetResult(false);
                    break;
                case "2":
                    // Leave dungeon safely
                    exitChoiceTaskSource.SetResult(true);
                    break;
                default:
                    ShowMessageEvent?.Invoke("Invalid choice. Please select 1 (Continue) or 2 (Leave safely).");
                    break;
            }
        }
        
        /// <summary>
        /// Check if we're currently waiting for exit choice input
        /// </summary>
        public bool IsWaitingForChoice => exitChoiceTaskSource != null && !exitChoiceTaskSource.Task.IsCompleted;
    }
}

