namespace RPGGame
{
    using System;
    using System.IO;
    using System.Text.Json;
    using System.Threading.Tasks;
    using Avalonia.Media;
    using Avalonia.Threading;
    using RPGGame.Audio;
    using RPGGame.Combat;
    using RPGGame.Combat.Narrative;
    using RPGGame.GameCore.Helpers;
    using RPGGame.UI.Avalonia;
    using RPGGame.UI.ColorSystem;
    using RPGGame.UI.ColorSystem.Applications;
    using RPGGame.Utils;

    /// <summary>
    /// Handles individual enemy encounters during dungeon runs
    /// Extracted from DungeonRunnerManager to separate enemy encounter logic
    /// </summary>
    public class EnemyEncounterHandler
    {
        private readonly GameStateManager stateManager;
        private readonly CombatManager? combatManager;
        private readonly IUIManager? customUIManager;
        private readonly DungeonDisplayManager displayManager;
        private readonly Action<Character>? onPlayerDeath;

        public EnemyEncounterHandler(
            GameStateManager stateManager,
            CombatManager? combatManager,
            IUIManager? customUIManager,
            DungeonDisplayManager displayManager,
            Action<Character>? onPlayerDeath = null)
        {
            this.stateManager = stateManager ?? throw new ArgumentNullException(nameof(stateManager));
            this.combatManager = combatManager;
            this.customUIManager = customUIManager;
            this.displayManager = displayManager ?? throw new ArgumentNullException(nameof(displayManager));
            this.onPlayerDeath = onPlayerDeath;
        }

        /// <summary>
        /// Process a single enemy encounter
        /// </summary>
        /// <param name="isDungeonFinaleRoom">When true, the final room's kill may prefetch a victory limerick for dungeon completion.</param>
        public async Task<bool> ProcessEnemyEncounter(
            Enemy enemy,
            bool playerGetsFirstAttack = false,
            bool enemyGetsFirstAttack = false,
            bool isDungeonFinaleRoom = false,
            bool heroOpeningAdvantage = false)
        {
            if (stateManager.CurrentPlayer == null || combatManager == null) return false;

            VictoryLimerickService.Instance.SetFinaleRoomPrefetchAllowed(isDungeonFinaleRoom);

            stateManager.PushComboStripEncounterLock();
            try
            {
                return await RunEncounterAsync();
            }
            finally
            {
                stateManager.PopComboStripEncounterLock();
            }

            async Task<bool> RunEncounterAsync()
            {
            var player = stateManager.CurrentPlayer;
            var room = stateManager.CurrentRoom;

            // Check if this character is currently active (for background combat support)
            bool isCharacterActive = IsCharacterActive(player);

            // Start enemy encounter using unified display manager
            displayManager.StartEnemyEncounter(enemy);

            // Opening edge: an ambusher rolls its first attack with advantage; a scouting critical gives the hero the same.
            enemy.EncounterAdvantageRolls = enemyGetsFirstAttack ? 1 : 0;
            player.EncounterAdvantageRolls = heroOpeningAdvantage && !enemyGetsFirstAttack ? 1 : 0;

            // Initiative lines come after the enemy appears so the encounter info is read first.
            if (enemyGetsFirstAttack)
                AddEnemySurpriseCombatEvent(displayManager, player, enemy);
            else if (playerGetsFirstAttack)
                AddPlayerSurpriseCombatEvent(displayManager, player, enemy, heroOpeningAdvantage);

            // Only render UI if this character is currently active
            // This allows combat to run in the background without interrupting menus or other character views
            if (isCharacterActive)
            {
                // Reset for new battle
                if (customUIManager is CanvasUICoordinator canvasUISetup)
                {
                    canvasUISetup.ResetForNewBattle();
                }

                // Render enemy encounter screen to show enemy information after room info
                // This ensures the enemy encounter information is visible before combat starts
                if (customUIManager is CanvasUICoordinator canvasUIEnemy)
                {
                    canvasUIEnemy.RenderEnemyEncounter(enemy, player, displayManager.DungeonContext,
                        stateManager.CurrentDungeon?.Name, stateManager.CurrentRoom?.Name);
                    // Let the enemy's entrance (and any ambush / first-strike line) finish typing, then a beat to read it,
                    // before the fight starts.
                    await SimulationPacing.DelayAfterLogRevealAsync(customUIManager, 2000, player);
                }

                // Initial render of combat screen with structured content
                // This sets up the layout and enables structured combat mode
                if (customUIManager is CanvasUICoordinator canvasUIInitial)
                {
                    canvasUIInitial.RenderCombat(player, enemy, displayManager.CombatLog);
                }
            }

            // Create debouncer for UI updates (only if character is active)
            CombatEventDebouncer? debouncer = null;
            if (isCharacterActive && customUIManager is CanvasUICoordinator canvasUI)
            {
                debouncer = new CombatEventDebouncer(200, () =>
                {
                    // Double-check character is still active before rendering
                    bool stillActive = IsCharacterActive(player);
                    if (stillActive)
                    {
                        canvasUI.RenderCombat(player, enemy, displayManager.CombatLog);
                    }
                });
                displayManager.CombatEventAdded += debouncer.TriggerRefresh;
            }

            // While fighting, use GameState.Combat so UI policy can lock combo reorder (state often stayed Dungeon with CombatDisplayMode out of sync).
            bool transitionedToCombatForReorder = false;
            if (isCharacterActive && stateManager.CurrentState == GameState.Dungeon)
            {
                stateManager.TransitionToState(GameState.Combat);
                transitionedToCombatForReorder = true;
            }

            bool playerWon = false;
            try
            {
                var tutorialScript = PreWeaponTrainingFlow.IsPreWeaponTrainingDungeon(stateManager, stateManager.CurrentDungeon?.Name)
                    ? PreWeaponTrainingFlow.CreateTrainingGroundTutorialScript()
                    : null;
                playerWon = await Task.Run(async () => await combatManager.RunCombat(
                    player,
                    enemy,
                    room!,
                    playerGetsFirstAttack,
                    enemyGetsFirstAttack,
                    tutorialScript,
                    DungeonRunScope.Token));
            }
            finally
            {
                if (debouncer != null)
                {
                    displayManager.CombatEventAdded -= debouncer.TriggerRefresh;
                    debouncer.Dispose();
                }
            }

            // Before any result is applied: CurrentPlayer may already be another hero.
            DungeonRunScope.ThrowIfAbandoned();

            WriteCombatSceneLog(player, enemy, room);

            if (!playerWon)
            {
                // Player died - tombstone the active per-character save immediately so a force-quit
                // on the death screen cannot reload a healthy live save. Clone recreates live.
                if (stateManager.CurrentPlayer != null)
                {
                    FighterHistory.RecordDeath(stateManager.CurrentPlayer, enemy, stateManager.CurrentDungeon?.Name, room?.Name);

                    try
                    {
                        var characterId = stateManager.GetCharacterId(stateManager.CurrentPlayer);
                        await CharacterSaveManager.SaveCharacterAsync(
                            stateManager.CurrentPlayer,
                            characterId,
                            filename: null,
                            markDead: true).ConfigureAwait(true);
                    }
                    catch (Exception ex)
                    {
                        ScrollDebugLogger.LogAlways(
                            $"EnemyEncounterHandler: failed to tombstone save on death: {ex.Message}");
                    }

                    DungeonRunScope.ThrowIfAbandoned();
                    stateManager.TransitionToState(GameState.Death);
                    onPlayerDeath?.Invoke(stateManager.CurrentPlayer);
                }
                return false;
            }

            // Record enemy defeat in session statistics
            if (player != null)
            {
                player.RecordEnemyDefeat();

                // Award XP for enemy kill
                if (enemy != null)
                {
                    Progression.XPRewardSystem.AwardEnemyKillXP(player, enemy);
                }
            }

            // Each dungeon room currently contains a single enemy, so a confirmed win is also a
            // room-clear event for audio purposes. CombatEventBus already fires Combat_EnemyDied
            // for the per-enemy death sting; this is the longer "room complete" stinger.
            AudioCues.Trigger(AudioCue.Dungeon_RoomClear);

            // Check for one-shot kill and scale dungeon level if needed
            if (playerWon && combatManager != null && combatManager.HadOneShotKill() && stateManager.CurrentDungeon != null)
            {
                stateManager.CurrentDungeon.ScaleLevelUp(1);

                // Notify player about dungeon scaling
                if (displayManager != null)
                {
                    var scalingBuilder = new ColoredTextBuilder();
                    scalingBuilder.Add("The dungeon difficulty has increased! ", ColorPalette.Warning);
                    scalingBuilder.Add($"(Level {stateManager.CurrentDungeon.MinLevel})", ColorPalette.Info);
                    displayManager.AddCombatEvent(ColoredTextRenderer.RenderAsMarkup(scalingBuilder.Build()));
                }
            }

            // Enemy defeated - add victory message with proper spacing BEFORE final render
            // This ensures the victory message is included in the final render and prevents overlapping text
            if (enemy != null && displayManager != null)
            {
                // Add blank line for spacing after informational summary
                displayManager.AddCombatEvent("");
                displayManager.AddCombatEvent("");
                var victoryBuilder = new ColoredTextBuilder();
                EntityColorHelper.AppendEnemyNameColored(victoryBuilder, enemy);
                victoryBuilder.Add(" has been defeated!", ColorPalette.Success);
                // Use structured routing so creature-name RGB survives; markup round-trip maps colors to nearest palette.
                displayManager.AddCombatEvent(victoryBuilder, player);

                // Optional post-fight recovery (dungeonScaling.postFightHealPercent).
                double postFightHeal = GameConfiguration.Instance.DungeonScaling?.PostFightHealPercent ?? 0;
                if (player != null && postFightHeal > 0 && player.CurrentHealth > 0)
                {
                    int maxHp = player.GetEffectiveMaxHealth();
                    int heal = Math.Min(maxHp - player.CurrentHealth, RPGGame.Combat.FixedMath.PctOf(maxHp, postFightHeal));
                    if (heal > 0)
                        player.Heal(heal);
                }

                // Remaining health after defeat — victory verse is deferred to dungeon completion.
                if (player != null)
                {
                    string healthMsg = string.Format(AsciiArtAssets.UIText.RemainingHealth,
                        player.CurrentHealth, player.GetEffectiveMaxHealth());
                    var healthBuilder = new ColoredTextBuilder();
                    healthBuilder.Add(healthMsg, ColorPalette.Gold);
                    displayManager.AddCombatEvent(ColoredTextRenderer.RenderAsMarkup(healthBuilder.Build()));
                }

                // Record defeat block so the next enemy's "appears" line gets a separating blank line
                TextSpacingSystem.RecordBlockDisplayed(TextSpacingSystem.BlockType.EnemyDefeated);
            }

            // Wait for any reactive renders triggered by AddCombatEvent to complete before final render
            // This prevents text from overlapping when multiple renders happen in quick succession
            await SimulationPacing.DelayForCombatSpeedAsync(250);

            // Final refresh to show complete combat log including victory message (use Post to avoid blocking)
            // This single render will replace any previous renders and show the complete state
            // Only render if character is still active
            if (isCharacterActive && customUIManager is CanvasUICoordinator canvasUI4 && enemy != null && player != null)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    // Double-check character is still active before rendering
                    if (IsCharacterActive(player) && displayManager != null)
                    {
                        canvasUI4.RenderCombat(player, enemy, displayManager.CombatLog);
                    }
                });
                // Small delay to ensure the final render completes before continuing
                await SimulationPacing.DelayForCombatSpeedAsync(100);
            }

            // Remove the dead enemy from the room's enemy list
            // This prevents dead enemies from persisting and showing up during room transitions
            if (enemy != null && !enemy.IsAlive && room != null)
            {
                room.RemoveDeadEnemies();
            }

            // Small delay before next
            await SimulationPacing.DelayForCombatSpeedAsync(1000);

            // Clear enemy context after combat ends to prevent old enemies from showing during transitions.
            // Not before the pause: renders during it (board animation frames) still run in Combat, and with no enemy
            // the board skips the center column, leaving a half-updated frame on screen until the state changes.
            if (isCharacterActive && customUIManager is CanvasUICoordinator canvasUIClear)
            {
                canvasUIClear.ClearCurrentEnemy();
                // Also drop the combat repaint callback (it still holds the dead enemy); otherwise reveal ticks repaint
                // the enemy panel while board frames repaint the room panel, and the right panel flickers between them.
                Dispatcher.UIThread.Post(canvasUIClear.EndCombatRenderPath);
            }

            // Restore exploration state only after combat UI / victory messaging is finished — early restore made
            // GameState.Dungeon while the screen still looked like combat, allowing combo reorder in that window.
            if (transitionedToCombatForReorder && stateManager.CurrentState == GameState.Combat)
                stateManager.TransitionToState(GameState.Dungeon);

            return true; // Player survived this encounter
            }
        }

        internal static void AddEnemySurpriseCombatEvent(DungeonDisplayManager displayManager, Character player, Enemy? enemy = null, Random? random = null)
        {
            if (displayManager == null) throw new ArgumentNullException(nameof(displayManager));
            if (player == null) throw new ArgumentNullException(nameof(player));

            string foe = string.IsNullOrWhiteSpace(enemy?.Name) ? "The enemy" : $"The {enemy!.Name}";
            var surpriseMessages = new[]
            {
                $"Ambush! {foe} strikes first, with the advantage!",
                $"{foe} catches you off guard - it attacks first, with the advantage!",
                $"You're caught unaware! {foe} takes the first strike, with the advantage!",
                $"{foe} has the element of surprise - it acts first, with the advantage!"
            };

            random ??= RandomUtility.Cosmetic;
            string surpriseMessage = surpriseMessages[random.Next(surpriseMessages.Length)];
            var surpriseBuilder = new ColoredTextBuilder()
                .AddRange(DungeonNarrativeColoredText.FormatEnemySurpriseMessage(surpriseMessage));

            displayManager.AddCombatEvent("", player);
            displayManager.AddCombatEvent(surpriseBuilder, player, UIMessageType.Environmental);
            displayManager.AddCombatEvent("", player);
        }

        /// <summary>Hero caught the enemy unaware: shown after the enemy's info so the player sees who they surprised.</summary>
        internal static void AddPlayerSurpriseCombatEvent(DungeonDisplayManager displayManager, Character player, Enemy enemy, bool withAdvantage, Random? random = null)
        {
            if (displayManager == null) throw new ArgumentNullException(nameof(displayManager));
            if (player == null) throw new ArgumentNullException(nameof(player));

            string foe = string.IsNullOrWhiteSpace(enemy?.Name) ? "the enemy" : $"the {enemy!.Name}";
            string tail = withAdvantage ? " and with the advantage!" : "!";
            var messages = new[]
            {
                $"You catch {foe} unaware - you strike first{tail}",
                $"{char.ToUpperInvariant(foe[0]) + foe.Substring(1)} hasn't noticed you - you strike first{tail}",
                $"You get the drop on {foe} - you act first{tail}"
            };
            random ??= RandomUtility.Cosmetic;
            displayManager.AddCombatEvent("", player);
            displayManager.AddCombatEvent(
                new ColoredTextBuilder().Add(messages[random.Next(messages.Length)], ColorPalette.Success),
                player,
                UIMessageType.Environmental);
            displayManager.AddCombatEvent("", player);
        }

        /// <summary>
        /// Auto-exports the finished fight as scene JSON under GameData/CombatLogs (same format as the
        /// right-click export) so external tools can pick it up. Skipped for muted/headless fights.
        /// </summary>
        private void WriteCombatSceneLog(Character? player, Enemy? enemy, Environment? room)
        {
            if (CombatManager.DisableCombatUIOutput || combatManager == null)
                return;
            try
            {
                if (CombatSceneLogExport.TryBuild(
                        player,
                        enemy,
                        room,
                        stateManager.CurrentDungeon,
                        combatManager.GetCurrentBattleNarrative(),
                        combatManager.GetLastPlayerAction(),
                        out var scenes,
                        out _))
                {
                    CombatSceneLogWriter.Write(scenes);
                }
            }
            catch (Exception ex)
            {
                ScrollDebugLogger.LogAlways($"EnemyEncounterHandler: combat scene log export failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Checks if the given character is currently active and should display combat.
        /// Returns true if the character is the active character and we're not in a menu state.
        /// </summary>
        private bool IsCharacterActive(Character character)
        {
            if (character == null) return false;

            // Check if we're in a menu state - don't show combat in menus
            var currentState = stateManager.CurrentState;
            bool isMenuState = currentState == GameState.MainMenu ||
                             currentState == GameState.Inventory ||
                             currentState == GameState.CharacterInfo ||
                             currentState == GameState.Settings ||
                             currentState == GameState.DeveloperMenu ||
                             currentState == GameState.Testing ||
                             currentState == GameState.DungeonSelection ||
                             currentState == GameState.GameLoop ||
                             currentState == GameState.CharacterCreation ||
                             currentState == GameState.WeaponSelection ||
                             currentState == GameState.DungeonCompletion ||
                             currentState == GameState.Death ||
                             currentState == GameState.BattleStatistics ||
                             currentState == GameState.VariableEditor ||
                             currentState == GameState.TuningParameters ||
                             currentState == GameState.ActionEditor ||
                             currentState == GameState.CreateAction ||
                             currentState == GameState.ViewAction ||
                             currentState == GameState.CharacterSelection;

            if (isMenuState)
            {
                return false;
            }

            // Check if character matches active character (for multi-character support)
            var activeCharacter = stateManager.GetActiveCharacter();
            bool isActive = activeCharacter == character;

            return isActive;
        }
    }
}

