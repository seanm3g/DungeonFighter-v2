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
        private readonly record struct BoardRect(int X, int Y, int W, int H)
        {
            public double CenterX => X + W / 2.0;
            public double CenterY => Y + H / 2.0;
            public double Right => X + W;
            public double Bottom => Y + H;

            public static BoardRect Lerp(BoardRect a, BoardRect b, double t) =>
                new(CombatBoardAnimation.Lerp(a.X, b.X, t), CombatBoardAnimation.Lerp(a.Y, b.Y, t),
                    Math.Max(4, CombatBoardAnimation.Lerp(a.W, b.W, t)), Math.Max(3, CombatBoardAnimation.Lerp(a.H, b.H, t)));
        }

        /// <summary>Board boxes sit above the room backdrop so cards read as solid panels, not floating text.</summary>
        private void AddBoardBox(int x, int y, int w, int h, Color border, Color background, int borderThicknessPixels = 1) =>
            canvas.AddBox(x, y, w, h, border, background, borderThicknessPixels: borderThicknessPixels, aboveBackdrop: true);

        /// <summary>OUTCOME splits in two: the result word stamps over the first half, the path to the branch taken grows over the second.</summary>
        private static double OutcomeHalf(int stage, double raw, bool second)
        {
            if (stage > 2)
                return 1.0;
            if (stage < 2)
                return 0.0;
            double t = second ? (raw - 0.5) * 2.0 : raw * 2.0;
            return CombatBoardAnimation.EaseOut(Math.Clamp(t, 0.0, 1.0));
        }

        private static readonly Color BoardFadedBorder = Color.FromRgb(38, 38, 38);
        private static readonly Color BoardIdleLine = Color.FromRgb(120, 52, 20);
        private static readonly Color BoardHealLine = Color.FromRgb(80, 220, 120);

        /// <summary>Board stage per sequence column: 0 attacker, 1 roll, 2 outcome, 3 action, 4 defense, 5 target/effects, 6 damage/heal.</summary>
        private static int BoardStageOf(CombatSequenceStepKind kind) => kind switch
        {
            CombatSequenceStepKind.Attacker => 0,
            CombatSequenceStepKind.Roll => 1,
            CombatSequenceStepKind.Outcome => 2,
            CombatSequenceStepKind.Action => 3,
            CombatSequenceStepKind.Defense => 4,
            CombatSequenceStepKind.Target => 5,
            CombatSequenceStepKind.Effect => 5,
            CombatSequenceStepKind.Damage => 6,
            CombatSequenceStepKind.Heal => 6,
            _ => 7
        };

        /// <summary>Swing in progress for <paramref name="actor"/> (not yet finished), or null.</summary>
        private static CombatSequenceSwingInfo? LiveSwingFor(Actor actor)
        {
            var swing = CombatSequenceHudState.ActiveSwing;
            return swing != null && !CombatSequenceHudState.IsFinished && ReferenceEquals(swing.Source, actor) ? swing : null;
        }

        /// <summary>Stage, eased progress and raw progress of the live column (stage 0 at rest before an F7 reveal).</summary>
        private static (int Stage, double P, double Raw) LiveStage()
        {
            var kind = CombatSequenceHudState.ActiveKind;
            if (kind == null)
                return (0, 0.0, 0.0);
            // ATTACKER holds its title for several beats (odds + blank die) and ROLL for part of one (die tumble); fit their motion to match.
            double beats = CombatSequenceHudState.ResultRevealed ? 1 : CombatSequencePresenter.TitleBeats(kind.Value);
            double raw = CombatBoardAnimation.PhaseProgress((int)Math.Ceiling(CombatBoardAnimation.BeatMs * beats));
            if (raw < 1.0)
                CombatBoardAnimation.RequestFrame();
            return (BoardStageOf(kind.Value), CombatBoardAnimation.EaseOut(raw), raw);
        }

        private static int FindSlot(List<Action> actions, Action? action)
        {
            if (action == null)
                return -1;
            int slot = actions.FindIndex(a => ReferenceEquals(a, action));
            if (slot < 0)
                slot = actions.FindIndex(a => string.Equals(a.Name, action.Name, StringComparison.Ordinal));
            return slot;
        }

        private static Color OutcomeColor(CombatSequenceSwingOutcome outcome) => outcome switch
        {
            CombatSequenceSwingOutcome.Combo => BoardComboBorder,
            CombatSequenceSwingOutcome.Hit => AsciiArtAssets.Colors.White,
            _ => AsciiArtAssets.Colors.Red
        };

        /// <summary>Outcome color of a swing; a room's strike roll wears the hazard color, or gray when it rolls quiet.</summary>
        private static Color SwingColor(CombatSequenceSwingInfo swing) => swing.Source is Environment
            ? swing.Outcome == CombatSequenceSwingOutcome.Miss ? AsciiArtAssets.Colors.Gray : BoardHazardColor
            : OutcomeColor(swing.Outcome);

        /// <summary>Border of a settled act still on NOW: its outcome, the room's color for a hazard, dim when empty.</summary>
        private static Color BoardRestBorder(BoardAct? act) => act switch
        {
            { Quiet: true } => BoardDimBorder,
            { Stunned: true } => BoardStunColor,
            { Swing: { } s } => SwingColor(s),
            { Actor: Environment } => BoardHazardColor,
            _ => BoardDimBorder
        };

        private static Color LerpColor(Color a, Color b, double t)
        {
            t = Math.Clamp(t, 0.0, 1.0);
            return Color.FromRgb(
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static string Flatten(IReadOnlyList<ColoredText> segments)
        {
            var sb = new StringBuilder();
            foreach (var s in segments)
                sb.Append(s.Text);
            return sb.ToString().Trim();
        }

        /// <summary>Line from <paramref name="a"/> toward <paramref name="b"/>, drawn <paramref name="t"/> of the way.</summary>
        private void AddGrowingLine((double X, double Y) a, (double X, double Y) b, double t, Color color, double thickness = 1.5)
        {
            if (t <= 0.0)
                return;
            canvas.AddLine(a.X, a.Y, CombatBoardAnimation.Lerp(a.X, b.X, t), CombatBoardAnimation.Lerp(a.Y, b.Y, t), color, thickness);
        }

        /// <summary>
        /// Short dim stubs from the junction toward the gaps between branch targets, plus one above the first and one
        /// below the last, each tapering into the background so they read as roads not taken rather than real branches.
        /// </summary>
        private void DrawGhostBranches((double X, double Y) junction, IReadOnlyList<BoardRect> targets, int slots)
        {
            if (slots <= 0)
                return;
            var aims = new List<(double X, double Y)>();
            double spread = slots > 1 ? (targets[slots - 1].CenterY - targets[0].CenterY) / (slots - 1) : targets[0].H;
            aims.Add((targets[0].X, targets[0].CenterY - spread * 0.6));
            for (int i = 0; i + 1 < slots; i++)
                aims.Add((Math.Min(targets[i].X, targets[i + 1].X), (targets[i].CenterY + targets[i + 1].CenterY) / 2));
            aims.Add((targets[slots - 1].X, targets[slots - 1].CenterY + spread * 0.6));

            const int Steps = 4;
            const double Reach = 0.55;
            foreach (var aim in aims)
            {
                double dx = (aim.X - junction.X) * Reach / Steps, dy = (aim.Y - junction.Y) * Reach / Steps;
                for (int s = 0; s < Steps; s++)
                {
                    double fadeTo = 0.45 + 0.5 * (s + 1) / Steps;
                    canvas.AddLine(junction.X + dx * s, junction.Y + dy * s, junction.X + dx * (s + 1), junction.Y + dy * (s + 1),
                        LerpColor(BoardIdleLine, BoardCardBackground, fadeTo), 2.0 - 1.2 * s / Steps);
                }
            }
        }

        /// <summary>Where the segment from <paramref name="a"/> to the center of <paramref name="r"/> crosses its border
        /// (<paramref name="a"/> itself when it is already inside).</summary>
        private static (double X, double Y) EntryPoint((double X, double Y) a, BoardRect r)
        {
            double cx = r.CenterX, cy = r.CenterY, t = 0.0;
            if (a.X < r.X) t = Math.Max(t, (r.X - a.X) / (cx - a.X));
            else if (a.X > r.Right) t = Math.Max(t, (a.X - r.Right) / (a.X - cx));
            if (a.Y < r.Y) t = Math.Max(t, (r.Y - a.Y) / (cy - a.Y));
            else if (a.Y > r.Bottom) t = Math.Max(t, (a.Y - r.Bottom) / (a.Y - cy));
            return (CombatBoardAnimation.Lerp(a.X, cx, t), CombatBoardAnimation.Lerp(a.Y, cy, t));
        }
    }
}
