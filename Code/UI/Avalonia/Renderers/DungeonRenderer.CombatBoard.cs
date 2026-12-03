using Avalonia.Media;
using RPGGame;
using RPGGame.Actions;
using RPGGame.Combat.Sequence;
using RPGGame.Data;
using RPGGame.UI.ColorSystem;
using RPGGame.UI.Avalonia.Display;
using RPGGame.UI.Avalonia.Feedback;
using RPGGame.UI.Avalonia.Layout;
using RPGGame.UI.Avalonia.Managers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace RPGGame.UI.Avalonia.Renderers
{
    /// <summary>
    /// Board-style combat center column (<see cref="CombatBoardLayout"/>): enemy combo strip on top, enemy health,
    /// PREV → NOW cards with the turn queue (hero, enemy, room in speed order) beside them, hero health, and (drawn separately by
    /// <see cref="RenderActionInfoStrip"/>) the hero strip along the bottom.
    /// </summary>
    public partial class DungeonRenderer
    {
        private static readonly Color BoardConnectorColor = Color.FromRgb(255, 96, 32);
        private static readonly Color BoardCardBackground = Color.FromRgb(10, 10, 10);
        private static readonly Color BoardDimBorder = Color.FromRgb(90, 90, 90);
        private static readonly Color BoardComboBorder = Color.FromRgb(255, 200, 40);

        private const int EnemyStripMinSlots = 4;

        /// <summary>Paints the whole board above the hero strip. Call only while <see cref="CombatBoardLayout.IsActive"/>.</summary>
        public void RenderCombatBoard(Character player, Enemy enemy, DisplayBuffer? log = null, IReadOnlyList<string>? enemyNamesForLogAlignment = null)
        {
            const ActionStripDamageLineMode mode = ActionStripDamageLineMode.EffectiveWithComboAmp;
            _boardHero = player;
            int colX = LayoutConstants.CENTER_PANEL_X;
            int colW = LayoutConstants.CENTER_PANEL_WIDTH;
            int boardH = LayoutConstants.ACTION_INFO_Y;
            if (colW < 20 || boardH < 16)
                return;

            canvas.ClearTextInArea(colX, 0, colW, boardH);
            canvas.ClearBoxesInArea(colX, 0, colW, boardH);
            canvas.ClearProgressBarsInArea(colX, 0, colW, boardH);
            canvas.ClearSegmentedBarsInArea(colX, 0, colW, boardH);
            canvas.ClearLinesInArea(colX, 0, colW, boardH);

            // --- Enemy strip (top) ---
            int enemyStripH = Math.Clamp(boardH / 4, 5, 10);
            var enemyCards = new List<(int X, int Y, int W, int H)>();
            var turn = BuildBoardTurnView(player, enemy);
            var enemyCard = RenderBoardEnemyStrip(enemy, player, colX, 0, colW, enemyStripH, mode, enemyCards);
            // The enemy's lined-up card reads NEXT when it acts after the turn now playing (or at rest).
            if (enemyCard is { } nextCard && nextCard.W > 9 && turn.Queue.Count > 0
                && ReferenceEquals(turn.Queue[0].Actor, enemy) && !turn.Queue[0].IsActing)
                canvas.AddText(nextCard.X + 1, nextCard.Y, " NEXT ", AsciiArtAssets.Colors.Gold);

            var heroCard = HeroCardRect(player, LiveSwingFor(player));
            UpdateTurnSpotlight(player, enemy, turn, enemyCard, heroCard, (colX, 0, colW, enemyStripH), enemyCards);

            // Health and thresholds live in the side panels. The rest of the column, from under the enemy strip to the
            // hero strip, is the sequence panel and the combo flow, with one band row on each side for what lands there.
            int barW = CombatBoardLayout.BarWidth(colW);
            int barX = colX + (colW - barW) / 2;
            int top = enemyStripH + 1;
            int heroBandY = boardH - 1;

            // The turn timeline takes the full column under the enemy strip; it paints after the combo flow so its
            // current card can line up with NOW and cards can fly between the two.
            int timelineH = TimelineBandHeight(heroBandY - top);
            int enemyBandY = top + timelineH;
            TutorialCoachTargets.Set(TutorialCoachFocus.EnemyStrip, (colX, 0, colW, enemyStripH));
            TutorialCoachTargets.Set(TutorialCoachFocus.Timeline, timelineH > 0 ? (colX, top, colW, timelineH) : null);
            TutorialCoachTargets.Set(TutorialCoachFocus.Sequence, null);
            TutorialCoachTargets.Set(TutorialCoachFocus.TurnOrb, null);
            TutorialCoachTargets.Set(TutorialCoachFocus.Die, null);
            TutorialCoachTargets.Set(TutorialCoachFocus.Branches, null);
            TutorialCoachTargets.Set(TutorialCoachFocus.ChosenBranch, null);

            // --- Sequence (left edge, between the timeline and the hero strip) ---
            int seqW = RenderBoardSequencePanel(colX, enemyBandY, colW, barW, boardH - enemyBandY);
            int flowX = colX + seqW;
            int flowW = colW - seqW;

            // --- Combo flow (middle) ---
            int midTop = enemyBandY + 2; // the cards' labels sit one row above them
            int midBottom = heroBandY;   // exclusive
            CombatBoardLayout.MiddleRect = (flowX, midTop, flowW, midBottom - midTop);
            CombatBoardLayout.NowRect = null;
            CombatBoardLayout.FlowCardsRect = null;
            _boardDieCenter = null;
            if (CombatBoardLayout.ShowLog && log != null)
                RenderBoardLog(player, log, barX, midTop, barW, midBottom - midTop, enemyNamesForLogAlignment);
            else
                RenderBoardComboFlow(player, enemy, turn, flowX, midTop, flowW, midBottom - midTop, enemyBandY, heroBandY, mode);
            if (timelineH > 0)
                RenderBoardTimeline(player, turn, colX, top, colW, heroBandY - top, mode);
            else
                _timelineSlides.Clear();

            // --- Turn orbs: enemy above the die, hero below it (log view: enemy top-right, hero bottom-left) ---
            var side = CombatTurnSpotlight.ActiveSide;
            int orbW = BoardOrbArt[0].Length, orbH = BoardOrbArt.Length;
            int enemyOrbX = colX + colW - 1 - orbW, enemyOrbY = enemyBandY;
            int heroOrbX = colX + 1, heroOrbY = heroBandY - 2;
            if (_boardDieCenter is { } die)
            {
                // Clear of the outcome word (row above the die) and the math caption (row below it).
                int dieTop = (int)Math.Round(die.Y - BoardDieH / 2.0);
                enemyOrbX = heroOrbX = Math.Clamp((int)Math.Round(die.X - orbW / 2.0), colX + 1, colX + colW - 1 - orbW);
                enemyOrbY = Math.Max(midTop - 1, dieTop - 2 - orbH);
                heroOrbY = Math.Min(midBottom - orbH, dieTop + BoardDieH + 2);
            }
            RenderBoardTurnOrb(heroOrbX, heroOrbY, AsciiArtAssets.Colors.Green, side == CombatTurnSpotlight.Side.Hero);
            RenderBoardTurnOrb(enemyOrbX, enemyOrbY, AsciiArtAssets.Colors.Red, side == CombatTurnSpotlight.Side.Enemy);
            if (side == CombatTurnSpotlight.Side.Hero)
                TutorialCoachTargets.Set(TutorialCoachFocus.TurnOrb, (heroOrbX - 1, heroOrbY - 1, orbW + 2, orbH + 2));
            else if (side == CombatTurnSpotlight.Side.Enemy)
                TutorialCoachTargets.Set(TutorialCoachFocus.TurnOrb, (enemyOrbX - 1, enemyOrbY - 1, orbW + 2, orbH + 2));
        }

        /// <summary>Where the die sits between NOW and the queue in the last combo-flow paint (null in log view).</summary>
        private static (double X, double Y)? _boardDieCenter;

        private static readonly string[] BoardOrbArt = { " .-. ", "(   )", " '-' " };
        private static readonly string[] BoardOrbLitArt = { " .-. ", "(@@@)", " '-' " };
        private static readonly Color BoardOrbDark = Color.FromRgb(70, 70, 70);

        /// <summary>A small ASCII orb at grid (<paramref name="x"/>, <paramref name="y"/>): filled and bright on its side's turn, a dark outline otherwise.</summary>
        private void RenderBoardTurnOrb(int x, int y, Color color, bool lit)
        {
            var art = lit ? BoardOrbLitArt : BoardOrbArt;
            for (int i = 0; i < art.Length; i++)
                canvas.AddText(x, y + i, art[i], lit ? color : BoardOrbDark);
        }

        /// <summary>Hero strip card each actor was lined up on at rest; a swing keeps spotlighting it once ComboStep moves on.</summary>
        private static readonly Dictionary<Actor, int> _boardRestSlot = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// The hero's lined-up card in the bottom strip: the card that fired while the hero swings (the card it was lined up
        /// on when the roll misses; none on a plain HIT, which fires no strip card), the next combo step at rest.
        /// </summary>
        private static BoardRect? HeroCardRect(Character player, CombatSequenceSwingInfo? swing)
        {
            var actions = player.GetComboActions();
            int filled = actions.Count;
            if (filled == 0)
                return null;
            int slot = swing != null ? FindSlot(actions, swing.Action) : -1;
            if (swing == null)
                _boardRestSlot[player] = slot = LinedUpComboStep(player) % filled;
            else if (slot < 0 || slot >= filled)
            {
                if (swing.Outcome != CombatSequenceSwingOutcome.Miss)
                    return null;
                slot = _boardRestSlot.TryGetValue(player, out int held) && held < filled ? held : player.ComboStep % filled;
            }
            ActionInfoStripLayout.GetPanelRect(slot, ActionInfoStripLayout.GetDisplayPanelCount(filled), out int px, out int py, out int pw, out int ph);
            return new BoardRect(px, py, pw, ph);
        }

        /// <summary>
        /// Lights the half of the screen whose turn it is: the swing's attacker, the room on a hazard turn, otherwise whoever
        /// acts next. The attacker's lined-up card glows faintly at rest and flares on the swing's ATTACKER result beat.
        /// </summary>
        private static void UpdateTurnSpotlight(Character player, Enemy enemy, BoardTurnView turn, BoardRect? enemyCard, BoardRect? heroCard,
            (int X, int Y, int W, int H) enemyStrip, IReadOnlyList<(int X, int Y, int W, int H)> enemyCards)
        {
            Actor? actor = TurnActor(turn);
            var side = actor switch
            {
                null => CombatTurnSpotlight.Side.None,
                Environment => CombatTurnSpotlight.Side.Room,
                Enemy => CombatTurnSpotlight.Side.Enemy,
                _ => CombatTurnSpotlight.Side.Hero
            };
            // Only the cards dim, so the room plate between them stays as bright as the rest of the board.
            // Empty / locked slots aren't drawn on the board (RenderActionInfoStrip), so don't scrim their rects either.
            int heroFilled = player.GetComboActions().Count;
            int heroCount = ActionInfoStripLayout.GetDisplayPanelCount(heroFilled);
            int heroDrawn = Math.Min(heroFilled, ComboSequenceMaxHelper.GetEffectiveMax(player));
            var heroCards = new List<(int X, int Y, int W, int H)>(heroDrawn);
            for (int i = 0; i < heroDrawn; i++)
            {
                ActionInfoStripLayout.GetPanelRect(i, heroCount, out int px, out int py, out int pw, out int ph);
                heroCards.Add((px, py, pw, ph));
            }
            CombatTurnSpotlight.Set(side, enemyStrip, enemyCards, heroCards);

            BoardRect? card = side == CombatTurnSpotlight.Side.Hero ? heroCard : side == CombatTurnSpotlight.Side.Enemy ? enemyCard : null;
            double strength = 0.35;
            if (turn.LiveSwing != null)
                strength = turn.Stage >= 3 ? 0.0 : CardFocused(turn.Stage) ? 1.0 : 0.35;
            CombatTurnSpotlight.SetFocus(card is { } c ? (c.X, c.Y, c.W, c.H) : null, actor != null ? BoardActorColor(actor) : default, strength);
        }

        /// <summary>Whose turn it is: the swing's attacker, the room on a hazard turn, otherwise whoever acts next.</summary>
        private static Actor? TurnActor(BoardTurnView turn) =>
            turn.LiveSwing?.Source ?? turn.HazardAct?.Actor ?? (turn.Queue.Count > 0 ? turn.Queue[0].Actor : null);

        // ATTACKER plays in three parts across its beats: the turn lights up and the odds stand out, the blank die
        // appears, then (on its result beat) the attacker's lined-up card flares. ROLL then tumbles the die.

        /// <summary>Share of ATTACKER's title beats spent on the odds before the die appears.</summary>
        private const double DieAppearsAt = 0.5;

        private static bool DieShown(int stage, double raw) => stage > 0 || CombatSequenceHudState.ResultRevealed || raw >= DieAppearsAt;

        /// <summary>The attacker's card flares on ATTACKER's result beat, and holds through the roll and outcome.</summary>
        private static bool CardFocused(int stage) => stage is 1 or 2 || (stage == 0 && CombatSequenceHudState.ResultRevealed);

        /// <summary>
        /// The sequence HUD's columns (ATTACKER .. EFFECTS) stacked in a framed panel down the left of the board, in the
        /// margin beside the health bars. Returns the columns it takes from the middle (0 when the column is too narrow).
        /// </summary>
        private int RenderBoardSequencePanel(int colX, int top, int colW, int barW, int availH)
        {
            int margin = (colW - barW) / 2;
            int w = Math.Min(Math.Clamp(colW * 17 / 100, 14, 24), margin - 1);
            if (w < 12 || availH < 9)
                return 0;
            int innerH = Math.Min(availH - 2, CombatSequenceHudRenderer.VerticalContentHeight(CombatSequenceHudRenderer.VerticalRowsPerEntry(availH - 2)));
            int h = innerH + 2;
            int y = top + (availH - h) / 2;
            AddBoardBox(colX, y, w, h, BoardDimBorder, BoardCardBackground);
            TutorialCoachTargets.Set(TutorialCoachFocus.Sequence, (colX, y, w, h));
            canvas.AddText(colX + 1, y, " SEQUENCE ", AsciiArtAssets.Colors.Cyan);
            CombatSequenceHudRenderer.RenderVertical(canvas, colX + 1, y + 1, w - 2, innerH);
            return w + 1;
        }

        /// <summary>Framed combat log between the health bars (click the middle to swap back to the combo cards).</summary>
        private void RenderBoardLog(Character player, DisplayBuffer log, int x, int y, int w, int h, IReadOnlyList<string>? enemyNamesForLogAlignment)
        {
            if (h < 4 || w < 10)
                return;
            CombatBoardLayout.IsPaintingBoardLog = true;
            try
            {
                new DisplayRenderer(textWriter).Render(log, x + 1, y + 1, w - 2, h - 2, clearContent: true,
                    combatEnemyNamesForPrimaryLineRightAlign: enemyNamesForLogAlignment,
                    combatHeroNameForLineAlignment: player.Name);
            }
            finally
            {
                CombatBoardLayout.IsPaintingBoardLog = false;
            }
            AddBoardBox(x, y, w, h, AsciiArtAssets.Colors.Cyan, BoardCardBackground);
            canvas.AddText(x + 2, y, " LOG ", AsciiArtAssets.Colors.Cyan);
        }

        private BoardRect? RenderBoardEnemyStrip(Enemy enemy, Character player, int x, int y, int w, int h, ActionStripDamageLineMode mode,
            List<(int X, int Y, int W, int H)> cardRects)
        {
            var actions = enemy.GetComboActions();
            var panelData = CombatActionStripBuilder.BuildPanelData(enemy);
            int filled = Math.Min(actions.Count, panelData.Count);
            int count = Math.Max(filled, EnemyStripMinSlots);
            int selected = filled > 0 ? LinedUpComboStep(enemy) % filled : -1;

            // While the enemy swings, its firing card stays selected (ComboStep has already moved on).
            var swing = LiveSwingFor(enemy);
            int stage = -1;
            double p = 1.0;
            // A plain HIT fires a basic attack, not a strip card: nothing flashes. A miss still dulls the card it was lined up on.
            bool cardFires = false;
            if (swing != null)
            {
                int slot = FindSlot(actions, swing.Action);
                if (slot >= 0 && slot < filled)
                {
                    selected = slot;
                    cardFires = true;
                }
                else
                    cardFires = swing.Outcome == CombatSequenceSwingOutcome.Miss;
                (stage, p, _) = LiveStage();
            }

            const int inset = 1;
            int gap = 1;
            int avail = Math.Max(count, w - inset * 2 - gap * (count - 1));
            int cardW = avail / count;
            int cardH = Math.Max(3, h - 1);
            // Enemy sequences are short (most enemies carry one or two actions): cards keep the min-slot width and
            // sit centered, with no empty placeholder slots.
            int rowW = filled * cardW + Math.Max(0, filled - 1) * gap;
            int cx = x + Math.Max(inset, (w - rowW) / 2);
            BoardRect? selectedRect = null;
            for (int i = 0; i < filled; i++)
            {
                int cw = cardW;
                bool isSel = i == selected;
                // Rebuild 1.1 (D0.11, D9.6): cards the enemy's chain already fired stay lit, escalating a bit quieter than yours.
                bool lit = !isSel && selected > 0 && i < selected
                    && !(RPGGame.Actions.Conditional.CombatTriggerContext.GetStripState(enemy)?.WasSkippedThisRun(i) ?? false);
                Color border = isSel ? AsciiArtAssets.Colors.White
                    : lit ? LerpColor(AsciiArtAssets.Colors.Red, ComboTension.FinisherGold, RPGGame.UI.ComboBoardModel.LitGoldShare(i, filled, enemy: true))
                    : BoardDimBorder;
                int thickness = isSel ? 2 : lit ? RPGGame.UI.ComboBoardModel.LitBorderThickness(i, filled, enemy: true) : 1;
                if (isSel && cardFires && swing != null)
                {
                    // The firing card flares red on ATTACKER's result beat, holds through the roll, then wears its outcome.
                    border = stage >= 2 ? OutcomeColor(swing.Outcome)
                        : CardFocused(stage) ? AsciiArtAssets.Colors.Red : AsciiArtAssets.Colors.White;
                    thickness = CardFocused(stage) ? 4 : 3;
                }
                if (isSel && swing == null && enemy.StunTurnsRemaining > 0)
                    (border, thickness) = (BoardStunColor, 2); // its next turn is skipped
                Color fill = BoardCardBackground;
                if (isSel && cardFires && swing != null)
                    (border, fill, thickness) = AccentForBeat(swing, stage, CombatBoardAnimation.PhaseProgress(CombatBoardAnimation.BeatMs), border, thickness);
                AddBoardBox(cx, y, cw, cardH, border, fill, borderThicknessPixels: thickness);
                DrawActionCardContent(enemy, panelData[i], actions[i], i, cx, y, cw, cardH, mode, defender: player);
                cardRects.Add((cx, y, cw, cardH));
                if (isSel && (swing == null || cardFires))
                    selectedRect = new BoardRect(cx, y, cw, cardH);
                cx += cw + gap;
            }
            // The enemy's chain count, top right (Mock 1: "its chain: 2").
            if (selected > 0 && filled > 1)
            {
                string chain = $"its chain: {selected}";
                canvas.AddText(Math.Max(x, x + w - chain.Length - 1), y + cardH, chain, AsciiArtAssets.Colors.Red);
            }
            return selectedRect;
        }
    }
}
