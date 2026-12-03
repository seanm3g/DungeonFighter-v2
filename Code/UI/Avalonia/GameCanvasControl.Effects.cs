using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;
using RPGGame.UI.ColorSystem;
using RPGGame.UI.Avalonia.Canvas;
using RPGGame.UI.Avalonia.Effects;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.UI.Avalonia.Layout;

namespace RPGGame.UI.Avalonia
{

    public partial class GameCanvasControl
    {
        /// <summary>Mouse-driven wind field used for side-panel per-glyph sway.</summary>
        public WindSwayField WindSway => windSwayField;

        /// <summary>
        /// Clears residual wake and starts a short distortion amp ramp after a new screen/menu opens
        /// so text under a still cursor does not jitter. See <see cref="WindSwayField.BeginOpenDamper"/>.
        /// State-only (caller refreshes / paints).
        /// </summary>
        public void NotifyScreenOpened()
        {
            windSwayField.BeginOpenDamper();
        }

        /// <summary>Click-charge explode/reform field for any non-overlay text.</summary>
        public TextClickBurstField ClickBurst => clickBurstField;

        /// <summary>F7 DistortionPulse neighbor-push field.</summary>
        public TextEmphasisPulseField EmphasisPulse => emphasisPulseField;

        /// <summary>F7 DistortionPulse explosion GIF under the action word.</summary>
        public TextEmphasisExplosionPlayer EmphasisExplosion => emphasisExplosionPlayer;

        /// <summary>
        /// Supplies clickable hit regions so interactive text can brighten when the mouse wake is near.
        /// Set by <see cref="Handlers.MouseInteractionHandler"/> from the live interaction manager.
        /// </summary>
        public Func<IReadOnlyList<ClickableElement>?>? InteractiveHitRegionsProvider { get; set; }

        /// <summary>
        /// Reloads wind-sway settings from <see cref="UIConfiguration"/> (call after settings save).
        /// </summary>
        public void ReloadWindSwayConfig()
        {
            try
            {
                var cfg = UIConfiguration.LoadFromFile().DungeonSelectionAnimation?.WindSway
                    ?? new WindSwayConfig();
                windSwayField.ApplyConfig(cfg);
                clickBurstField.ApplyConfig(cfg.ClickBurst ?? new TextClickBurstConfig());
                var pulseCfg = cfg.EmphasisPulse ?? new TextEmphasisPulseConfig();
                emphasisPulseField.ApplyConfig(pulseCfg);
                emphasisExplosionPlayer.ApplyConfig(pulseCfg);
                if (windSwaySettleTimer != null)
                {
                    int ms = WindSwayField.EffectiveSettleIntervalMs(cfg.SettleIntervalMs);
                    windSwaySettleTimer.Interval = TimeSpan.FromMilliseconds(ms);
                }
            }
            catch
            {
                windSwayField.ApplyConfig(new WindSwayConfig());
                clickBurstField.ApplyConfig(new TextClickBurstConfig());
                var pulseCfg = new TextEmphasisPulseConfig();
                emphasisPulseField.ApplyConfig(pulseCfg);
                emphasisExplosionPlayer.ApplyConfig(pulseCfg);
            }
        }

        /// <summary>
        /// Locates <paramref name="word"/> in center-panel text and fires a DistortionPulse.
        /// Returns false when the word is not found or the effect is disabled.
        /// </summary>
        public bool TryTriggerEmphasisPulseForWord(string word)
        {
            if (string.IsNullOrWhiteSpace(word))
                return false;

            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            if (charWidth <= 0 || charHeight <= 0)
                return false;

            if (!emphasisPulseField.Config.Enabled || !DeveloperModeState.AreDistortionEffectsEnabled)
                return false;

            if (!ActionTextEmphasisWordLocator.TryLocate(
                    elementManager.TextElements,
                    word,
                    charWidth,
                    charHeight,
                    out double originX,
                    out double originY,
                    out double excludeMinX,
                    out double excludeMaxX,
                    out double excludeMinY,
                    out double excludeMaxY))
            {
                return false;
            }

            emphasisPulseField.Trigger(
                originX,
                originY,
                excludeMinX,
                excludeMaxX,
                excludeMinY,
                excludeMaxY,
                charWidth,
                charHeight);
            emphasisExplosionPlayer.Trigger(originX, originY, charWidth, charHeight);
            EnsureWindSwaySettleTimer();
            Refresh();
            return true;
        }

        /// <summary>
        /// Feeds pointer motion into the wind field and keeps the canvas settling until wind dies out.
        /// Always tracks mouse for the wake-radius debug overlay and interactive proximity highlight.
        /// Full-canvas Refresh is throttled to <see cref="WindSwayConfig.SettleIntervalMs"/> so highlight
        /// mouse moves do not paint every OS event; settle timer + click still refresh immediately.
        /// </summary>
        public void NotifyPointerWind(Point position)
        {
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            if (charWidth <= 0 || charHeight <= 0)
                return;

            // Wind/highlight sample in content pixel space (matches translated draw origin).
            Point content = ScreenToContentPixels(position);

            // Always track for debug circle / proximity highlight, even when sway is disabled / F6 off.
            windSwayField.TrackMousePosition(content.X, content.Y);

            // Hovering a dimmed combat-board half lights it up; repaint as the pointer crosses between areas.
            if (!IsAuxiliaryLayoutCanvas && CombatTurnSpotlight.TrackPointer(content.X / charWidth, content.Y / charHeight))
                Refresh();

            bool highlight = windSwayField.Config.InteractiveHighlightEnabled;
            bool windOn = windSwayField.Config.Enabled && DeveloperModeState.AreDistortionEffectsEnabled;

            if (windOn)
            {
                windSwayField.PushFromMouseDelta(content.X, content.Y, charWidth, charHeight);
                EnsureWindSwaySettleTimer();
            }

            if (windOn || highlight || windSwayField.ShowWakeRadiusDebug)
                RefreshPointerThrottled();
        }

        /// <summary>
        /// Throttles pointer-move Refresh to the settle interval while still tracking field state every move.
        /// Skipped paints schedule a catch-up via the settle timer so highlight does not stick stale.
        /// </summary>
        private void RefreshPointerThrottled()
        {
            int settleMs = WindSwayField.EffectiveSettleIntervalMs(windSwayField.Config.SettleIntervalMs);
            long now = System.Environment.TickCount64;
            if (_lastPointerRefreshTickMs >= 0 && (now - _lastPointerRefreshTickMs) < settleMs)
            {
                _pointerRefreshCatchupPending = true;
                EnsureWindSwaySettleTimer();
                return;
            }

            _lastPointerRefreshTickMs = now;
            _pointerRefreshCatchupPending = false;
            Refresh();
        }

        /// <summary>
        /// Feeds a left-click into the click-burst field (visual only; does not consume the click).
        /// </summary>
        public void NotifyPointerClick(Point position)
        {
            double charWidth = coordinateConverter.GetCharWidth();
            double charHeight = coordinateConverter.GetCharHeight();
            if (charWidth <= 0 || charHeight <= 0)
                return;

            if (!clickBurstField.Config.Enabled || !DeveloperModeState.AreDistortionEffectsEnabled)
                return;

            Point content = ScreenToContentPixels(position);
            clickBurstField.NotifyClick(content.X, content.Y, charWidth, charHeight);
            EnsureWindSwaySettleTimer();
            Refresh();
        }

        /// <summary>
        /// Keeps click-burst explosions attached to scrolled text in a viewport.
        /// <paramref name="scrollRows"/> is content rows skipped from the top (center log / left panel).
        /// </summary>
        public void SyncClickBurstViewportScroll(
            string viewportId,
            int scrollRows,
            int contentY,
            int contentHeight)
        {
            double charHeight = coordinateConverter.GetCharHeight();
            if (charHeight <= 0 || contentHeight <= 0)
                return;

            double minY = contentY * charHeight;
            double maxY = (contentY + contentHeight) * charHeight;
            clickBurstField.SyncViewportScroll(viewportId, scrollRows, minY, maxY, charHeight);
        }

        /// <summary>Viewport id for the framed center combat-log / display buffer.</summary>
        public const string ClickBurstCenterViewportId = "center-log";

        /// <summary>Viewport id for the left character panel body.</summary>
        public const string ClickBurstLeftViewportId = "left-panel";
        
        /// <summary>
        /// Initializes the timer for damage delta fade animations
        /// </summary>
        private void InitializeDamageDeltaTimer()
        {
            damageDeltaAnimationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(16) // ~60fps for smooth animation
            };
            damageDeltaAnimationTimer.Tick += (s, e) =>
            {
                // Check if health tracker has any active damage deltas
                if (healthTracker.HasActiveDamageDeltas())
                {
                    Refresh();
                }
                else
                {
                    // Stop timer when no active deltas
                    damageDeltaAnimationTimer.Stop();
                }
            };
        }

        private void InitializeWindSwaySettleTimer()
        {
            int ms = WindSwayField.EffectiveSettleIntervalMs(windSwayField.Config.SettleIntervalMs);
            windSwaySettleTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(ms)
            };
            windSwaySettleTimer.Tick += (_, _) =>
            {
                bool catchup = _pointerRefreshCatchupPending;
                _pointerRefreshCatchupPending = false;
                if (windSwayField.IsActive
                    || clickBurstField.IsActive
                    || emphasisPulseField.IsActive
                    || emphasisExplosionPlayer.IsActive
                    || catchup)
                {
                    _lastPointerRefreshTickMs = System.Environment.TickCount64;
                    Refresh();
                }
                else
                {
                    // One final paint at true rest so the last active frame cannot leave residual CA/offset.
                    windSwaySettleTimer.Stop();
                    Refresh();
                }
            };
        }

        private void EnsureWindSwaySettleTimer()
        {
            if (windSwaySettleTimer != null
                && !windSwaySettleTimer.IsEnabled
                && (windSwayField.IsActive
                    || clickBurstField.IsActive
                    || emphasisPulseField.IsActive
                    || emphasisExplosionPlayer.IsActive
                    || _pointerRefreshCatchupPending))
            {
                windSwaySettleTimer.Start();
            }
        }
    }
}
