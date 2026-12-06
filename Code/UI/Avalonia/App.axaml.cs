using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RPGGame;
using RPGGame.Combat.Narrative;
using RPGGame.UI.Avalonia;
using RPGGame.UI.TitleScreen;
using RPGGame.Utils;
using System;

namespace RPGGame.UI.Avalonia
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
            StartupTimeline.Mark("App XAML loaded");
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Closing the main window must exit the process even if auxiliary windows
                // (settings, Action Lab, tuning workbench) are still open.
                desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

                // Load title colors/config/first frame before the window exists so Show()
                // does not hitch on the first idle paint.
                try
                {
                    TitleScreenHelper.Preload();
                }
                catch (Exception ex)
                {
                    DebugLogger.Log("App", $"TitleScreenHelper.Preload failed: {ex.Message}");
                }

                StartupTimeline.Mark("Title preload done");

                desktop.MainWindow = new MainWindow();
                StartupTimeline.Mark("MainWindow constructed");

                // Localhost combat-scene JSON for ComfyUI (http://127.0.0.1:7877/). Dev builds only: a player build
                // should not open a local port.
                try
                {
                    if (DevBuild.IsEnabled)
                        CombatSceneLiveFeedServer.TryStart();
                }
                catch (Exception ex)
                {
                    DebugLogger.Log("App", $"CombatSceneLiveFeedServer.TryStart failed: {ex.Message}");
                }

                // Title-bar X (and any other main-window close) must fully exit the process.
                // Avalonia shutdown alone can leave SoundFlow/native threads alive, which
                // keeps DF.exe locked and breaks the next build (MSB3026).
                desktop.MainWindow.Closing += (_, _) =>
                {
                    BuildExecutionMetrics.StopExecutionTracking("GUI");
                    ApplicationShutdownHelper.PerformShutdown(forceProcessExit: true);
                };

                desktop.Exit += (_, _) =>
                    ApplicationShutdownHelper.PerformShutdown(forceProcessExit: true);
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
