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
        /// <summary>One possible result of the next roll: its odds (faces or percent), what it does, and any detail lines.</summary>
        internal sealed record BoardBranch(string Odds, string Text, Color Color, CombatSequenceSwingOutcome? Outcome, List<string> Detail,
            bool Critical = false, bool OwnColor = false, bool RoomTrigger = false, bool Stunned = false);

        /// <summary>
        /// One outcome box of the next roll. While that roll plays, OUTCOME lights the branch taken and fades the rest.
        /// Until the actor's turn starts the box stays empty. A <paramref name="stacked"/> box overlaps its neighbours by a
        /// row, so its border runs through the middle of those shared rows (a cell-edge border would sit off-center).
        /// </summary>
        private void DrawBoardBranch(BoardBranch b, BoardRect r, bool resolved, bool chosen, double fade, double oddsEmphasis, Color actorColor,
            bool filled, bool stacked = false)
        {
            Color border = BoardDimBorder;
            int thickness = 1;
            Color color = b.Color;
            if (oddsEmphasis > 0.0)
            {
                border = LerpColor(BoardDimBorder, actorColor, oddsEmphasis);
                thickness = 2;
            }
            if (resolved)
            {
                border = chosen ? (b.Critical || b.OwnColor ? b.Color : OutcomeColor(b.Outcome!.Value)) : LerpColor(BoardDimBorder, BoardFadedBorder, fade);
                thickness = chosen ? 3 : 1;
                if (!chosen)
                    color = LerpColor(color, BoardFadedBorder, fade * 0.85);
            }
            if (stacked)
            {
                // Lines draw above every box, so the taken box (drawn last) keeps its border over a neighbour's.
                AddBoardBox(r.X, r.Y, r.W, r.H, BoardCardBackground, BoardCardBackground);
                double top = r.Y + 0.5, bot = r.Bottom - 0.5;
                canvas.AddLine(r.X, top, r.Right, top, border, thickness);
                canvas.AddLine(r.X, bot, r.Right, bot, border, thickness);
                canvas.AddLine(r.X, top, r.X, bot, border, thickness);
                canvas.AddLine(r.Right, top, r.Right, bot, border, thickness);
            }
            else
                AddBoardBox(r.X, r.Y, r.W, r.H, border, BoardCardBackground, borderThicknessPixels: thickness);
            if (!filled)
                return;

            int tx = r.X + 1, ty = r.Y + 1, tw = r.W - 2;
            int bottom = (int)r.Bottom - 1;
            string line = b.Odds.Length > 0 ? $"{b.Odds,-6}{b.Text}" : b.Text;
            canvas.AddText(tx, ty++, Truncate(line, tw), color);
            foreach (var d in b.Detail)
            {
                if (ty >= bottom)
                    break;
                canvas.AddText(tx, ty++, Truncate("  " + d, tw), color);
            }
        }

        /// <summary>
        /// What the next roll could become: COMBO (the strip action the actor is lined up on), HIT (a normal attack) or
        /// MISS, with the faces each needs - or, for the room, quiet vs. strikes (with the hazards it may throw). A room
        /// <paramref name="triggered"/> by a swing's trigger face doesn't roll: one box lists the hazards it picks from.
        /// A <paramref name="freeAction"/> rolls for the slot the swing that earned it moved the strip to.
        /// </summary>
        internal static List<BoardBranch> BoardBranches(Actor actor, CombatSequenceSwingInfo? rolling, bool triggered = false, bool freeAction = false)
        {
            var list = new List<BoardBranch>();
            if (actor is Environment triggeredRoom && triggered)
            {
                var pool = new List<string>();
                foreach (var (hazard, _) in triggeredRoom.ActionPool)
                    pool.Add(hazard.Name ?? "?");
                list.Add(new BoardBranch("", "triggered:", BoardHazardColor, CombatSequenceSwingOutcome.Hit, pool, OwnColor: true));
                return list;
            }
            if (actor is Environment room)
            {
                // The room rolls a d20 to act (strikes on a high face), then picks a hazard from its pool. While that
                // roll plays, keep the threshold it rolled against (a quiet roll lowers the next one).
                int strikeAt = rolling?.Thresholds?.MinHit ?? room.StrikeThreshold;
                if (strikeAt > 20)
                {
                    list.Add(new BoardBranch("", "won't act", AsciiArtAssets.Colors.Gray, null, new()));
                    return list;
                }
                var hazards = new List<string>();
                foreach (var (hazard, _) in room.ActionPool)
                    hazards.Add(hazard.Name ?? "?");
                string strikeFaces = strikeAt == 20 ? "20" : $"{strikeAt}-20";
                string quietFaces = strikeAt - 1 == 1 ? "1" : $"1-{strikeAt - 1}";
                list.Add(new BoardBranch(strikeFaces, "strikes:", BoardHazardColor, CombatSequenceSwingOutcome.Hit, hazards, OwnColor: true));
                list.Add(new BoardBranch(quietFaces, "quiet", AsciiArtAssets.Colors.Gray, CombatSequenceSwingOutcome.Miss, new(), OwnColor: true));
                return list;
            }

            // A stunned turn doesn't roll (the turn handler skips it): one box says so, and how long the stun lasts.
            // A stunned turn playing now is already on NOW (spent), so this column only ever shows turns still to come.
            if (rolling == null && !freeAction && actor is Character)
            {
                int ahead = CombatTurnQueue.StunnedTurnsAhead(actor);
                if (ahead > 0)
                {
                    var detail = new List<string> { ahead == 1 ? "skips this turn" : $"skips {ahead} turns" };
                    list.Add(new BoardBranch("", "STUNNED", BoardStunColor, null, detail, OwnColor: true, Stunned: true));
                    return list;
                }
            }

            var t = rolling?.Thresholds ?? D20ThresholdBarRenderer.CurrentThresholds(actor);
            string combo;
            if (rolling != null)
            {
                // ComboStep has already moved on mid-swing; keep the name it was lined up on.
                combo = rolling.Outcome == CombatSequenceSwingOutcome.Combo ? rolling.Action.Name
                    : _boardRestComboName.TryGetValue(actor, out var held) ? held : "-";
            }
            else
            {
                combo = "-";
                if (actor is Character ch)
                {
                    var actions = ch.GetComboActions();
                    if (actions.Count > 0)
                        combo = actions[(freeAction ? ch.ComboStep : LinedUpComboStep(ch)) % actions.Count].Name ?? "-";
                }
                _boardRestComboName[actor] = combo;
            }

            // Same exclusive bands as the d20 bar: crit, combo, hit, miss, crit miss. A band no face can land in (e.g. no
            // hit band when combo starts right where the miss band ends) is left off; the rest tile 1-20.
            static string Faces(int lo, int hi) => lo == hi ? $"{lo}" : $"{lo}-{hi}";
            int critAt = Math.Clamp(t.Crit, 1, 21);
            int comboAt = Math.Clamp(t.Combo, 1, critAt);
            int hitAt = Math.Clamp(t.MinHit, 1, comboAt);
            int critMissTop = Math.Clamp(t.CritMiss, 0, hitAt - 1);
            void AddBand(int lo, int hi, string text, Color color, CombatSequenceSwingOutcome outcome, bool critical = false)
            {
                if (lo > hi)
                    return;
                list.Add(new BoardBranch(Faces(lo, hi), text, color, outcome, new(), Critical: critical));
            }
            AddBand(critAt, 20, $"CRIT {combo}", ThresholdDisplayFormatting.D20ThresholdBarColors.Crit, CombatSequenceSwingOutcome.Combo, critical: true);
            AddBand(comboAt, critAt - 1, combo, BoardComboBorder, CombatSequenceSwingOutcome.Combo);
            AddBand(hitAt, comboAt - 1, "hit", AsciiArtAssets.Colors.White, CombatSequenceSwingOutcome.Hit);
            AddBand(critMissTop + 1, hitAt - 1, "miss", AsciiArtAssets.Colors.Red, CombatSequenceSwingOutcome.Miss);
            AddBand(1, critMissTop, "CRIT MISS", ThresholdDisplayFormatting.D20ThresholdBarColors.CritMiss, CombatSequenceSwingOutcome.Miss, critical: true);
            // The room's trigger face (any fighter's die sets it off) overlaps the bands, so it gets its own box below them.
            if (CombatTurnQueue.Room is { TriggerRoll: > 0 } triggerRoom)
                list.Add(new BoardBranch($"{triggerRoom.TriggerRoll}", $"ROOM: {triggerRoom.Name}", BoardHazardColor, null, new(), OwnColor: true, RoomTrigger: true));
            return list;
        }

        /// <summary>
        /// The branch a swing took: a crit lights the crit box and a crit miss the crit-miss box; falls back to the plain
        /// outcome when that box isn't shown (e.g. a crit from a natural-face trigger outside the crit band).
        /// </summary>
        private static int TakenBranch(List<BoardBranch> branches, CombatSequenceSwingInfo swing)
        {
            bool miss = swing.Outcome == CombatSequenceSwingOutcome.Miss;
            bool critical = miss ? swing.IsCriticalMiss : swing.IsCritical;
            int exact = branches.FindIndex(b => b.Outcome != null && b.Critical == critical
                && (b.Outcome == swing.Outcome || (critical && !miss && b.Outcome != CombatSequenceSwingOutcome.Miss)));
            return exact >= 0 ? exact : branches.FindIndex(b => b.Outcome == swing.Outcome);
        }
    }
}
