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

    public partial class DungeonRenderer
    {
        private void DrawBoardAct(BoardAct? act, BoardRect r, Color border, int thickness, ActionStripDamageLineMode mode)
        {
            AddBoardBox(r.X, r.Y, r.W, r.H, border, BoardCardBackground, borderThicknessPixels: thickness);
            if (act != null)
                DrawBoardActContent(act, r, mode);
            else
                canvas.AddText(r.X + 1, r.Y + 1, "-", AsciiArtAssets.Colors.Gray);
        }

        /// <summary>A strip action gets its full card; a normal hit, a miss, a room hazard or a quiet room roll gets a short title card.</summary>
        private void DrawBoardActContent(BoardAct act, BoardRect r, ActionStripDamageLineMode mode)
        {
            bool miss = act.Swing?.Outcome == CombatSequenceSwingOutcome.Miss;
            if (!miss && act.Actor is Character ch && act.Action.IsComboAction)
            {
                var actions = ch.GetComboActions();
                int slot = FindSlot(actions, act.Action);
                var panelData = slot >= 0 ? CombatActionStripBuilder.BuildPanelData(ch) : null;
                if (panelData != null && slot < panelData.Count)
                {
                    DrawActionCardContent(ch, panelData[slot], actions[slot], slot, r.X, r.Y, r.W, r.H, mode,
                        defender: ch is Enemy ? _boardHero : null);
                    return;
                }
            }

            string title, sub;
            Color color;
            if (act.Quiet)
            {
                title = "QUIET";
                sub = $"rolled {act.QuietRoll}, needed {act.QuietNeed}+";
                color = AsciiArtAssets.Colors.Gray;
            }
            else if (act.Stunned)
            {
                title = "STUNNED";
                int more = CombatTurnQueue.StunnedTurnsAhead(act.Actor);
                sub = more > 0 ? $"skips turn ({more} more)" : "skips turn";
                color = BoardStunColor;
            }
            else if (act.Actor is Environment)
            {
                title = act.Action.Name ?? "?";
                sub = "room hazard";
                color = BoardHazardColor;
            }
            else if (miss)
            {
                title = act.Swing!.IsCriticalMiss ? "CRIT MISS" : act.Swing.IsChainBreak ? "CHAIN ENDS" : "MISS";
                sub = "combo resets to 1";
                color = act.Swing.IsCriticalMiss ? ThresholdDisplayFormatting.D20ThresholdBarColors.CritMiss : AsciiArtAssets.Colors.Red;
            }
            else if (act.Swing?.Outcome == CombatSequenceSwingOutcome.Hit)
            {
                title = act.Swing.IsCritical ? "CRIT HIT" : "HIT";
                sub = "combo resets to 1";
                color = AsciiArtAssets.Colors.White;
            }
            else
            {
                title = string.IsNullOrEmpty(act.Action.Name) ? "NORMAL ATTACK" : act.Action.Name;
                sub = "";
                color = AsciiArtAssets.Colors.White;
            }
            int tw = r.W - 2;
            int bottom = (int)r.Bottom - 1;
            int ty = r.Y + 1;
            canvas.AddText(r.X + 1, ty++, Truncate(title, tw), color);
            if (act.Actor is Environment)
            {
                int artRows = ActionArt.ArtRows(act.Action.Name, r.H);
                ActionArt.DrawCardArt(canvas, act.Action.Name, r.X, r.Y, r.W, r.H, ty, artRows, plainFill: BoardCardBackground);
                ty += artRows;
            }
            if (sub.Length > 0 && ty < bottom)
                canvas.AddText(r.X + 1, ty++, Truncate(sub, tw), AsciiArtAssets.Colors.Gray);
            foreach (var line in CombatActionStripBuilder.BuildActionStripDescriptionLines(act.Action, tw, Math.Max(0, bottom - ty)))
                canvas.AddText(r.X + 1, ty++, line, AsciiArtAssets.Colors.Gray);
        }

        /// <summary>
        /// d20 at <paramref name="center"/>: flickers through faces in place until the ROLL column reveals, lands on the rolled
        /// value with a pop, then wears the outcome color. Math beats (luck dice, roll bonus) caption it underneath.
        /// </summary>
        private BoardRect DrawBoardDie((double X, double Y) center, CombatSequenceSwingInfo swing, int stage, double raw, int clampX, int clampW)
        {
            const int dieW = 6, dieH = BoardDieH;
            bool tumbling = stage == 1 && !CombatSequenceHudState.ResultRevealed;
            long tick = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 55;
            int dx = Math.Clamp((int)Math.Round(center.X - dieW / 2.0), clampX, clampX + clampW - dieW);
            int dy = (int)Math.Round(center.Y - dieH / 2.0);
            var r = new BoardRect(dx, dy, dieW, dieH);

            string face;
            Color border;
            int thickness;
            if (stage == 0)
            {
                // Waiting to roll: a blank die in the attacker's color.
                face = "?";
                border = BoardActorColor(swing.Source);
                thickness = 2;
            }
            else if (tumbling)
            {
                face = (1 + (int)((tick * 7919 + 13) % 20)).ToString();
                border = tick % 2 == 0 ? AsciiArtAssets.Colors.White : AsciiArtAssets.Colors.Gray;
                thickness = 2;
                CombatBoardAnimation.RequestFrame();
            }
            else if (stage == 1)
            {
                // Revealed math beat: show the number this beat lands on (the kept die, then the total).
                string text = Flatten(CombatSequenceHudState.VisibleResult);
                face = PickNumber(text, first: text.Contains('/')) ?? swing.Roll.ToString();
                border = AsciiArtAssets.Colors.White;
                thickness = raw < 0.35 ? 4 : 2;
                if (text.Length > 0 && !string.Equals(text, face, StringComparison.Ordinal))
                    canvas.AddText(Math.Max(clampX, (int)Math.Round(center.X - text.Length / 2.0)), dy + dieH, text, AsciiArtAssets.Colors.Gray);
            }
            else
            {
                face = swing.Roll.ToString();
                border = SwingColor(swing);
                thickness = stage == 2 && raw < 0.5 ? 4 : 2;
                if (stage == 2)
                {
                    // Outcome word stamps above the die.
                    string word = swing.Outcome switch
                    {
                        _ when swing.Source is Environment => swing.Outcome == CombatSequenceSwingOutcome.Miss ? "QUIET" : "STRIKES!",
                        CombatSequenceSwingOutcome.Combo => "ACTION!",
                        CombatSequenceSwingOutcome.Hit => "HIT",
                        _ => swing.IsChainBreak ? "CHAIN ENDS" : "MISS"
                    };
                    if (swing.IsCritical)
                        word = "CRIT " + word;
                    // The result stamps with a glow that settles over the first half of OUTCOME; ACTION! glows hardest.
                    int wx = Math.Max(clampX, (int)Math.Round(center.X - word.Length / 2.0));
                    Color wc = swing.IsCritical ? AsciiArtAssets.Colors.Gold : border;
                    double pop = 1.0 - Math.Clamp(raw * 2.0, 0.0, 1.0);
                    bool big = swing.Outcome == CombatSequenceSwingOutcome.Combo || swing.IsCritical;
                    canvas.AddText(wx, dy - 1, word, wc, wc, (big ? 0.6 : 0.3) + 0.4 * pop, big ? 6 : 3);
                }
                if (swing.Thresholds is { } bands && swing.Source is not Environment)
                    DrawRollRuler(bands, swing, center.X, dy + dieH + 1, clampX, clampW);
            }

            AddBoardBox(r.X, r.Y, r.W, r.H, border, BoardCardBackground, borderThicknessPixels: thickness);
            // Odd-length faces can't sit on the cell grid's center of an even-width die: shift them half a cell.
            int slack = Math.Max(2, dieW - face.Length);
            canvas.AddTextNudged(r.X + slack / 2, r.Y + 1, face, tumbling ? AsciiArtAssets.Colors.Gray : AsciiArtAssets.Colors.White, slack % 2 * 0.5);
            return r;
        }

        private const int BoardDieH = 3;

        /// <summary>
        /// Rebuild 1.1 (D2.2): the roll ruler, one row under the die once the roll lands. The five bands left to right
        /// (crit miss, miss, hit, action, crit), the landed band lit in its color with the roll; "2d20" when an extra die
        /// was rolled. Mid-chain the HIT band is gone (D2.8), so the ruler shows it.
        /// </summary>
        private void DrawRollRuler(CombatSequenceThresholds bands, CombatSequenceSwingInfo swing, double centerX, int row, int clampX, int clampW)
        {
            // The roll ladder beside the die already lights the band the roll landed in, so the board keeps only the
            // extra-die tag here. A full ruler row ran under the NOW card and the ladder (it was clamped to the whole
            // board) and read as "2020". ComboBoardModel.RulerText still serves the text log.
            if (!RPGGame.UI.ComboBoardModel.HasExtraDie(swing.Source))
                return;
            const string tag = "2d20";
            int rx = Math.Clamp((int)Math.Round(centerX - tag.Length / 2.0), clampX, clampX + clampW - tag.Length);
            canvas.AddText(rx, row, tag, AsciiArtAssets.Colors.Cyan);
        }

        private static string? PickNumber(string text, bool first)
        {
            var matches = Regex.Matches(text, @"\d+");
            if (matches.Count == 0)
                return null;
            return first ? matches[0].Value : matches[matches.Count - 1].Value;
        }

        /// <summary>
        /// Border / fill accent for the card that is acting: ACTION flashes it bright, a landed DAMAGE beat flashes it red
        /// (gold on a crit, green for heals), a miss dulls it. Decays over the beat; nothing moves.
        /// </summary>
        private static (Color Border, Color Fill, int Thickness) AccentForBeat(CombatSequenceSwingInfo swing, int stage, double raw, Color border, int thickness)
        {
            bool miss = swing.Outcome == CombatSequenceSwingOutcome.Miss;
            if (miss && swing.Source is Environment)
                return (border, BoardCardBackground, thickness); // a quiet room roll is nothing happening, not a failed swing
            if (miss && stage >= 3)
                return (AsciiArtAssets.Colors.DarkRed, BoardCardBackground, thickness);

            Color flash;
            if (stage == 3)
                flash = AsciiArtAssets.Colors.White;
            else if (stage == 6)
                flash = swing.Action.Type == ActionType.Heal ? BoardHealLine
                    : swing.IsCritical ? AsciiArtAssets.Colors.Gold : AsciiArtAssets.Colors.Red;
            else
                return (border, BoardCardBackground, thickness);

            double pulse = 1.0 - Math.Clamp(raw, 0.0, 1.0);
            var tint = Color.FromRgb((byte)(flash.R / 5), (byte)(flash.G / 5), (byte)(flash.B / 5));
            return (LerpColor(border, flash, pulse), LerpColor(BoardCardBackground, tint, pulse), pulse > 0.4 ? 4 : thickness);
        }

        private static string Truncate(string text, int max) =>
            max <= 3 || text.Length <= max ? text : text.Substring(0, max - 3) + "...";
    }
}
