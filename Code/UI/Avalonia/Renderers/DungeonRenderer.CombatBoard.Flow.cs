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
        /// <summary>NOW and the gap to the branch column, centered in the combo flow's area.</summary>
        /// <summary>Extra cells (~75px) between the die and the next roll's branch column.</summary>
        private const int BoardBranchColumnShift = 9;

        private static (BoardRect Now, int LineGap, int NextW) BoardFlowLayout(int x, int y, int w, int h)
        {
            int curW = Math.Clamp(w * 26 / 100, 22, 40);
            int nextW = Math.Clamp(w * 24 / 100, 20, 34);
            int lineGap = Math.Clamp(w * 9 / 100, 10, 16);
            int total = curW + lineGap + nextW;
            if (total > w - 2)
            {
                double s = (double)(w - 2) / total;
                curW = Math.Max(14, (int)(curW * s));
                nextW = Math.Max(12, (int)(nextW * s));
                lineGap = Math.Max(8, (int)(lineGap * s));
                total = curW + lineGap + nextW;
            }
            int left = x + Math.Max(1, (w - total) / 2);
            int curH = Math.Clamp(h * 6 / 10, 8, Math.Max(8, h));
            return (new BoardRect(left, y + (h - curH) / 2, curW, curH), lineGap, nextW);
        }

        /// <summary>
        /// Middle of the board, read right to left: the next roll's outcome branches (one box each), the d20, NOW.
        /// A turn plays as: the turn callout; the actor's lined-up card flies down from the timeline into NOW; the
        /// branches fill in with their odds; ROLL tumbles the die; OUTCOME stamps the result and lights the branch taken;
        /// ACTION flies that branch's card into NOW (NOW keeps its card when the roll landed the action it was lined up on);
        /// EFFECTS and DAMAGE land on the target's band (under the timeline, or over the hero strip); once the swing
        /// finishes, its card flies up into the timeline's current slot and what it set up for the attacker's next action
        /// shows on their band. Room turns with no swing land on NOW directly - a hazard, or a QUIET card.
        /// </summary>
        private void RenderBoardComboFlow(Character player, Enemy enemy, BoardTurnView turn,
            int x, int y, int w, int h, int enemyBandY, int heroBandY, ActionStripDamageLineMode mode)
        {
            if (h < 9)
                return;

            // --- Layout (rest positions) ---
            var (curR, lineGap, nextW) = BoardFlowLayout(x, y, w, h);
            // The branch column sits a little further right so NOW's log block line doesn't run over it.
            int nextX = curR.X + curR.W + lineGap;
            nextX += Math.Clamp(x + w - 1 - (nextX + nextW), 0, BoardBranchColumnShift);

            // The next actor's roll branches stack down the right column, one box per possible outcome.
            bool hasNext = turn.Queue.Count > 0;
            var nextEntry = hasNext ? turn.Queue[0] : default;
            bool nextRolling = hasNext && turn.LiveSwing != null && nextEntry.IsActing
                && ReferenceEquals(turn.LiveSwing.Source, nextEntry.Actor);
            var branches = hasNext
                ? BoardBranches(nextEntry.Actor, nextRolling ? turn.LiveSwing : null, nextEntry.IsRoomTrigger, nextEntry.IsFreeAction)
                : new List<BoardBranch>();
            int branchGap = 1;
            int slots = branches.Count;
            var branchH = new int[slots];
            for (int i = 0; i < slots; i++)
                branchH[i] = 2 + Math.Max(1, branches[i].Detail.Count + 1);
            // The room-trigger box sits a row clear of the d20 ladder: it's a side effect of a face, not an outcome band.
            int GapBefore(int i) => i == 0 ? 0 : branchGap + (branches[i].RoomTrigger ? 1 : 0);
            int stackH() { int s = 0; for (int i = 0; i < slots; i++) s += branchH[i] + GapBefore(i); return s; }
            for (int i = slots - 1; i >= 0 && stackH() > h - 1; i--)
                branchH[i] = 3; // squeeze detail lines (hazard lists) before dropping boxes
            bool stacked = stackH() > h - 1;
            if (stacked)
                branchGap = -1; // then stack the boxes on shared borders, so every outcome still shows
            while (slots > 1 && stackH() > h - 1)
                slots--;
            int queueTop = y + 1 + Math.Max(0, (h - 1 - stackH()) / 2);
            var queueR = new BoardRect[slots];
            for (int i = 0, by = queueTop; i < slots; i++)
            {
                by += GapBefore(i);
                queueR[i] = new BoardRect(nextX, by, nextW, branchH[i]);
                by += branchH[i];
            }
            (double X, double Y) junction = (curR.Right + lineGap / 2.0, curR.CenterY);
            _boardDieCenter = junction;

            var swing = turn.LiveSwing;
            int stage = turn.Stage;
            double p = turn.P, rawP = turn.Raw;
            Color strikeColor = swing?.Source switch
            {
                Enemy => AsciiArtAssets.Colors.Red,
                Environment => BoardHazardColor,
                _ => BoardConnectorColor
            };

            // The branch the roll picked waits on OUTCOME, then on ACTION its card leaves the column and flies into NOW -
            // unless the roll landed the action NOW was already lined up on, which stays put.
            if (nextRolling && stage == 2)
            {
                int pick = TakenBranch(branches, swing!);
                if (pick >= 0 && pick < slots)
                {
                    _boardLandSwing = swing;
                    _boardLandFrom = queueR[pick];
                    _boardLandKeep = swing!.Outcome == CombatSequenceSwingOutcome.Combo && turn.NowProjected != null
                        && string.Equals(turn.NowProjected.Name, swing.Action.Name, StringComparison.Ordinal);
                }
            }
            bool picked = swing != null && ReferenceEquals(_boardLandSwing, swing);
            bool flies = picked && !_boardLandKeep;

            // The act reaches NOW on ACTION (OUTCOME if it has no branch to come from); until then NOW shows the card
            // the actor is lined up on.
            bool landed = swing == null || stage >= (picked ? 3 : 2);
            double shift = 1.0;
            if (flies && landed)
            {
                if (!ReferenceEquals(_boardLandStartedFor, swing))
                {
                    _boardLandStartedFor = swing;
                    _boardLandStartUtc = DateTimeOffset.UtcNow;
                }
                double raw = CombatBoardAnimation.Progress(_boardLandStartUtc, CombatBoardAnimation.SlideMs);
                if (raw < 1.0)
                {
                    shift = CombatBoardAnimation.EaseOut(raw);
                    CombatBoardAnimation.RequestFrame();
                }
            }
            bool cardInFlight = flies && landed && shift < 1.0;

            // What NOW holds: the lined-up card once it has flown down from the timeline, the act once it lands, nothing
            // once the act has flown back up to the timeline.
            BoardAct? nowAct = null;
            bool nowProjected = false;
            if (turn.TurnInNow)
            {
                if (turn.DownT >= 1.0)
                {
                    var act = turn.NowTurnAct;
                    if (act == null || (act.Act.Swing != null && ReferenceEquals(act.Act.Swing, swing) && !landed))
                        nowProjected = true;
                    else if (act.CompletedUtc == null)
                        nowAct = act.Act;
                }
            }
            else
                nowAct = turn.LingeringAct;

            // --- NOW ---
            var nowR = curR;
            CombatBoardLayout.NowRect = (nowR.X, nowR.Y, nowR.W, nowR.H);
            int flowTop = curR.Y, flowBottom = (int)curR.Bottom;
            if (slots > 0)
            {
                flowTop = Math.Min(flowTop, queueR[0].Y);
                flowBottom = Math.Max(flowBottom, (int)queueR[slots - 1].Bottom);
            }
            flowTop = Math.Max(y, flowTop - 1); // the cards' labels sit one row above them
            int flowRight = Math.Max((int)curR.Right, nextX + nextW);
            CombatBoardLayout.FlowCardsRect = (curR.X, flowTop, flowRight - curR.X, flowBottom - flowTop);
            Color nowBorder = BoardRestBorder(nowAct);
            Color nowFill = BoardCardBackground;
            int nowThickness = 1;
            if (swing != null && landed && nowAct != null && ReferenceEquals(nowAct.Swing, swing))
            {
                nowBorder = LerpColor(AsciiArtAssets.Colors.White, SwingColor(swing), stage > 2 ? 1.0 : CombatBoardAnimation.EaseOut(rawP));
                nowThickness = 3;
                (nowBorder, nowFill, nowThickness) = AccentForBeat(swing, stage, rawP, nowBorder, nowThickness);
            }
            else if (turn.HazardAct != null && nowAct != null)
            {
                nowBorder = turn.HazardAct.Quiet ? AsciiArtAssets.Colors.Gray
                    : turn.HazardAct.Stunned ? BoardStunColor : BoardHazardColor;
                nowThickness = 3;
            }
            else if (nowProjected)
            {
                nowBorder = BoardActorColor(turn.NowActor!);
                nowThickness = 2;
            }
            if (cardInFlight)
                (nowBorder, nowThickness) = (BoardDimBorder, 1);
            AddBoardBox(nowR.X, nowR.Y, nowR.W, nowR.H, nowBorder, nowFill, borderThicknessPixels: nowThickness);
            if (nowAct != null && !cardInFlight)
            {
                canvas.AddText(nowR.X + 1, nowR.Y - 1, Truncate($"NOW  {nowAct.Actor.Name}", nowR.W), BoardActorColor(nowAct.Actor));
                DrawBoardActContent(nowAct, nowR, mode);
            }
            else if (nowProjected)
            {
                canvas.AddText(nowR.X + 1, nowR.Y - 1, Truncate($"NOW  {turn.NowActor!.Name}", nowR.W), BoardActorColor(turn.NowActor));
                DrawBoardProjectedContent(turn.NowActor, turn.NowProjected, nowR, mode);
            }
            else
                canvas.AddText(nowR.X + 1, nowR.Y - 1, "NOW", AsciiArtAssets.Colors.White);

            // Once the turn's card settles on NOW the branches wait a beat, then the die another; ROLL holds for the die.
            var now = DateTimeOffset.UtcNow;
            bool settled = turn.TurnInNow && turn.DownT >= 1.0;
            var branchesAt = turn.DownLandedUtc.AddMilliseconds(CombatBoardAnimation.BranchRevealDelayMs);
            var dieAt = branchesAt.AddMilliseconds(CombatBoardAnimation.DieRevealDelayMs);
            bool pastAttacker = swing != null && (stage > 0 || CombatSequenceHudState.ResultRevealed);
            bool branchesDue = pastAttacker || (settled && now >= branchesAt);
            bool dieDue = pastAttacker || (settled && now >= dieAt);
            if (swing != null && !pastAttacker)
            {
                bool ownsNow = settled && ReferenceEquals(turn.NowActor, swing.Source);
                // The swing's own turn still on its way into NOW (callout, last act flying up, the row ahead reshuffling
                // after an ACTION) holds the roll until it lands.
                bool bringingIn = !ownsNow && ReferenceEquals(CombatTurnQueue.ActingEntity, swing.Source);
                CombatSequencePresenter.ReportRollGate(swing, ownsNow ? dieAt : null, bringingIn);
                CombatBoardAnimation.RequestFrame();
            }
            else if (turn.TurnInNow && !dieDue)
                CombatBoardAnimation.RequestFrame();

            // --- Die between NOW and the queue ---
            // The die belongs to the roll: it leaves as ACTION sends the card to NOW, so it never reads as the next roll.
            bool dieVisible = swing != null && stage <= 2 && dieDue && (pastAttacker || DieShown(stage, rawP));
            BoardRect dieR = default;
            if (dieVisible)
            {
                dieR = DrawBoardDie(junction, swing!, stage, rawP, x, w);
                // The outcome word sits on the row above the die and the math caption on the row below.
                TutorialCoachTargets.Set(TutorialCoachFocus.Die, (dieR.X - 2, dieR.Y - 2, dieR.W + 4, dieR.H + 4));
            }

            (double X, double Y) junctionIn = dieVisible ? (dieR.X, junction.Y) : junction;
            (double X, double Y) junctionOut = dieVisible ? (dieR.Right, junction.Y) : junction;
            canvas.AddLine(nowR.Right, nowR.CenterY, junctionIn.X, junctionIn.Y,
                dieVisible ? strikeColor : BoardIdleLine, dieVisible ? 4.0 : 3.0);

            // --- Next roll: one branch per outcome ---
            // The next actor's branches wait until the flying card has cleared the column (text draws above every box),
            // and stay hidden until that actor's turn has started and its callout has played.
            // A free combo action is the same turn rolling again, so its branches show as soon as it is next.
            // A stunned next turn has nothing to roll: its one STUNNED box shows from the start.
            bool nextStunned = hasNext && branches.Count > 0 && branches[0].Stunned;
            bool branchesRevealed = nextStunned || ((nextEntry.IsActing || nextEntry.IsFreeAction) && settled && branchesDue
                && !(CombatTurnAnnouncement.Current is { } callout && ReferenceEquals(callout.Actor, nextEntry.Actor)));
            if (hasNext && slots > 0 && !(cardInFlight && shift < 0.5))
            {
                var actor = nextEntry.Actor;
                string label = nextStunned ? "STUNNED" : nextRolling ? "ROLLING" : nextEntry.IsActing ? "ACTING" : nextEntry.IsFreeAction ? "FREE ACTION" : "NEXT";
                canvas.AddText(nextX + 1, queueR[0].Y - 1, Truncate($"{label}  {actor.Name}", nextW), BoardActorColor(actor));
                double fade = stage > 2 ? 1.0 : CombatBoardAnimation.EaseOut(rawP);
                int taken = nextRolling ? TakenBranch(branches, swing!) : -1;
                // The odds light up in the attacker's color as the turn starts and stay lit while the die rolls.
                double oddsEmphasis = !nextRolling || stage > 1 ? 0.0
                    : stage == 1 || CombatSequenceHudState.ResultRevealed ? 1.0
                    : CombatBoardAnimation.EaseOut(Math.Clamp(rawP / (DieAppearsAt * 0.6), 0.0, 1.0));
                // Until the roll lands, faint stubs fan out between and around the real branches: other ways it could go.
                if (!(nextRolling && stage >= 2))
                    DrawGhostBranches(junctionOut, queueR, slots);
                // The taken box draws last so its border sits over any neighbour it shares a border with.
                var order = Enumerable.Range(0, slots).OrderBy(i => i == taken ? 1 : 0);
                foreach (int i in order)
                {
                    var b = branches[i];
                    // The room-trigger box resolves alongside the outcome: lit when this roll landed the face, faded otherwise.
                    bool resolved = nextRolling && stage >= 2 && (b.Outcome != null || b.RoomTrigger);
                    bool chosen = resolved && (b.RoomTrigger ? CombatTurnQueue.Room?.HasPendingRollTrigger == true : i == taken);
                    canvas.AddLine(junctionOut.X, junctionOut.Y, queueR[i].X, queueR[i].CenterY,
                        resolved && !chosen ? BoardFadedBorder : BoardIdleLine, 2.5);
                    if (chosen)
                        AddGrowingLine(junctionOut, (queueR[i].X, queueR[i].CenterY), OutcomeHalf(stage, rawP, second: true), strikeColor, 4.0);
                    DrawBoardBranch(b, queueR[i], resolved, chosen, fade, oddsEmphasis, BoardActorColor(actor), branchesRevealed, stacked);
                    if (chosen)
                        TutorialCoachTargets.Set(TutorialCoachFocus.ChosenBranch, (queueR[i].X, queueR[i].Y, queueR[i].W, queueR[i].H));
                }
                // The label row above the boxes ("ROLLING  name") belongs to the column too.
                TutorialCoachTargets.Set(TutorialCoachFocus.Branches,
                    (nextX, queueR[0].Y - 1, nextW, (int)queueR[slots - 1].Bottom - queueR[0].Y + 1));
            }

            if (cardInFlight)
                DrawBoardAct(turn.NowTurnAct?.Act ?? _boardNowAct, BoardRect.Lerp(_boardLandFrom, nowR, shift), SwingColor(swing!), 3, mode);

            // The act on NOW reads as its combat-log action block in a small box above it. A swing still playing shows
            // its setup ("Hero attacks the Goblin ...") as the branches reveal, then the whole block as the picked
            // action moves into NOW.
            bool blockShown = false;
            // When the branch column reaches above NOW's label, the block must stay left of it (its label and boxes).
            int logRight = slots > 0 && queueR[0].Y - 1 < nowR.Y - 1 ? nextX - 1 : x + w - 1;
            if (swing is { LogBlock: { Count: > 0 } liveBlock } && branchesDue)
            {
                var shown = landed ? liveBlock : SetupOnlyBlock(liveBlock);
                if (shown != null)
                    blockShown = DrawBoardLogBlock(shown, swing.Source, nowR, x, logRight, enemyBandY, critical: landed && swing.IsCritical)
                        && ImpactLanded(swing, stage);
            }
            else if (!cardInFlight && nowAct?.Swing is { LogBlock: { Count: > 0 } block } nowSwing
                && !ReferenceEquals(nowSwing, swing))
                blockShown = DrawBoardLogBlock(block, nowAct.Actor, nowR, x, logRight, enemyBandY, critical: nowSwing.IsCritical);

            // What the swing is doing to its target while it plays.
            if (swing != null && !cardInFlight && !blockShown)
                DrawBoardImpact(swing, player, enemy, nowR, x, w, enemyBandY, heroBandY);
        }

        /// <summary>
        /// The target's band (under the enemy strip, or over the hero strip): the target's name, then its status effects
        /// once EFFECTS plays and the damage (or heal) once DAMAGE does, each popping in with a glow. A line ties it to NOW.
        /// Only while the swing plays.
        /// </summary>
        private void DrawBoardImpact(CombatSequenceSwingInfo swing, Character player, Enemy enemy, BoardRect nowR, int x, int w,
            int enemyBandY, int heroBandY)
        {
            var steps = CombatSequenceHudState.Steps;
            int cur = CombatSequenceHudState.CurrentIndex;
            var (effectAt, amountAt) = ImpactSteps(swing);
            bool showEffect = ImpactStepShown(effectAt), showAmount = ImpactStepShown(amountAt);
            if (!showEffect && !showAmount)
                return;

            bool heal = amountAt >= 0 && steps[amountAt].Kind == CombatSequenceStepKind.Heal;
            Actor target = heal ? swing.Source : swing.Source is Enemy or Environment ? player : enemy;
            bool onEnemy = target is Enemy;
            int bandY = onEnemy ? enemyBandY : heroBandY;

            string amount = "";
            if (showAmount)
            {
                // While DAMAGE counts through its math, follow the number it is on; then the final figure.
                string? n = cur == amountAt ? PickNumber(Flatten(CombatSequenceHudState.VisibleResult), first: false) : null;
                amount = heal ? $"+{n ?? PickNumber(Flatten(steps[amountAt].Result), first: false) ?? "?"}" : $"-{n ?? swing.Damage.ToString()}";
            }
            string effect = showEffect ? Flatten(steps[effectAt].Result) : "";
            string name = target.Name ?? "";
            int len = name.Length + (amount.Length > 0 ? amount.Length + 2 : 0) + (effect.Length > 0 ? effect.Length + 2 : 0);
            int tx = Math.Clamp((int)Math.Round(nowR.CenterX - len / 2.0), x + 1, Math.Max(x + 1, x + w - len - 1));

            // A short tie from NOW's edge to the band.
            double edgeY = onEnemy ? nowR.Y - 1 : nowR.Bottom;
            double bandEdge = onEnemy ? bandY + 1 : bandY;
            if (Math.Abs(edgeY - bandEdge) > 0.5)
                canvas.AddLine(nowR.CenterX, bandEdge, nowR.CenterX, edgeY, LerpColor(BoardActorColor(target), BoardCardBackground, 0.5), 1.0);

            canvas.AddText(tx, bandY, name, BoardActorColor(target));
            tx += name.Length + 2;
            if (amount.Length > 0)
            {
                Color c = heal ? BoardHealLine : swing.IsCritical ? AsciiArtAssets.Colors.Gold : AsciiArtAssets.Colors.Red;
                double pop = cur == amountAt ? 1.0 - CombatBoardAnimation.PhaseProgress(CombatBoardAnimation.BeatMs) : 0.0;
                if (pop > 0.0)
                    CombatBoardAnimation.RequestFrame();
                canvas.AddText(tx, bandY, amount, c, c, 0.35 + 0.65 * pop, pop > 0.3 ? 5 : 3);
                tx += amount.Length + 2;
            }
            if (effect.Length > 0)
            {
                double pop = cur == effectAt ? 1.0 - CombatBoardAnimation.PhaseProgress(CombatBoardAnimation.BeatMs) : 0.0;
                if (pop > 0.0)
                    CombatBoardAnimation.RequestFrame();
                Color c = AsciiArtAssets.Colors.Cyan;
                canvas.AddText(tx, bandY, Truncate(effect, Math.Max(4, x + w - tx - 1)), c, c, 0.2 + 0.6 * pop, 3);
            }
        }

        /// <summary>Indexes of the swing's EFFECTS and DAMAGE/HEAL steps in the playing sequence (-1 when absent).</summary>
        private static (int EffectAt, int AmountAt) ImpactSteps(CombatSequenceSwingInfo swing)
        {
            var steps = CombatSequenceHudState.Steps;
            int effectAt = -1, amountAt = -1;
            for (int i = 0; i < steps.Count; i++)
            {
                if (!ReferenceEquals(steps[i].Swing, swing))
                    continue;
                if (steps[i].Kind == CombatSequenceStepKind.Effect && effectAt < 0)
                    effectAt = i;
                else if (steps[i].Kind is CombatSequenceStepKind.Damage or CombatSequenceStepKind.Heal && amountAt < 0)
                    amountAt = i;
            }
            return (effectAt, amountAt);
        }

        private static bool ImpactStepShown(int at)
        {
            int cur = CombatSequenceHudState.CurrentIndex;
            return at >= 0 && (cur > at || (cur == at && CombatSequenceHudState.ResultRevealed));
        }

        /// <summary>The live swing's effects or damage have landed (once ACTION fires when it has neither).</summary>
        private static bool ImpactLanded(CombatSequenceSwingInfo swing, int stage)
        {
            var (effectAt, amountAt) = ImpactSteps(swing);
            return effectAt < 0 && amountAt < 0 ? stage >= 3 : ImpactStepShown(effectAt) || ImpactStepShown(amountAt);
        }

        /// <summary>The headline's setup (up to its <c>...</c>) alone; null when the headline has no setup split.</summary>
        private static List<List<ColoredText>>? SetupOnlyBlock(List<List<ColoredText>> block) =>
            RPGGame.Combat.Formatting.ActionHeadlineFormatter.TrySplit(block[0], out var setup, out _) && setup.Count > 0
                ? new List<List<ColoredText>> { setup }
                : null;

        /// <summary>
        /// The headline of the act's combat-log action block in a small black box centered above NOW, a few rows clear of NOW's label
        /// and no higher than <paramref name="topY"/>, with a red line dropping from it to NOW. Lines wrap; rows that
        /// don't fit are dropped from the bottom. A <paramref name="critical"/> act leads with a gold CRITICAL HIT! row.
        /// Returns false when there is no room for it.
        /// </summary>
        private bool DrawBoardLogBlock(List<List<ColoredText>> block, Actor actor, BoardRect nowR, int x, int right, int topY,
            bool critical = false)
        {
            const int idealGap = 2; // rows between the box and NOW's label, for the line
            // Centered on NOW when it fits; otherwise as wide as x+1..right allows, shifted to stay inside it.
            int maxInner = right - (x + 1) - 4;
            int maxRows = nowR.Y - 3 - topY;
            if (maxInner < 12 || maxRows < 1)
                return false;

            // Only the headline; the block's indented sub-lines stay in the combat log.
            var rows = new List<List<(char C, Color Color)>>();
            var headline = block.FirstOrDefault(l => l.Any(s => !string.IsNullOrWhiteSpace(s.Text)));
            if (headline != null)
                WrapLogLine(headline, maxInner, 0, rows);
            if (rows.Count == 0)
                return false;
            int keep = maxRows > 1 ? maxRows - 1 : maxRows; // leave the line at least one row
            if (critical && keep > 1)
                keep--;
            else
                critical = false;
            if (rows.Count > keep)
                rows.RemoveRange(keep, rows.Count - keep);
            if (critical)
                rows.Insert(0, "CRITICAL HIT!".Select(c => (c, AsciiArtAssets.Colors.Gold)).ToList());

            int inner = rows.Max(r => r.Count);
            int bw = inner + 4, bh = rows.Count + 2;
            int gap = Math.Min(idealGap, maxRows - rows.Count);
            int bx = Math.Clamp((int)Math.Round(nowR.CenterX - bw / 2.0), x + 1, Math.Max(x + 1, right - bw));
            int by = nowR.Y - 1 - gap - bh;
            AddBoardBox(bx, by, bw, bh, LerpColor(BoardActorColor(actor), BoardCardBackground, 0.5), BoardCardBackground);
            if (gap > 0)
                canvas.AddLine(nowR.CenterX, by + bh, nowR.CenterX, nowR.Y - 1, AsciiArtAssets.Colors.Red, 1.5);
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                for (int k = 0; k < row.Count;)
                {
                    int j = k;
                    while (j < row.Count && row[j].Color == row[k].Color)
                        j++;
                    string run = new string(row.GetRange(k, j - k).Select(c => c.C).ToArray());
                    if (run.Trim().Length > 0)
                        canvas.AddText(bx + 2 + k, by + 1 + r, run, row[k].Color);
                    k = j;
                }
            }
            return true;
        }

        /// <summary>
        /// Word-wraps one log line into rows of at most <paramref name="width"/> characters (each row led by
        /// <paramref name="indent"/> spaces), keeping each character's color. Leading and trailing blanks are dropped.
        /// </summary>
        private static void WrapLogLine(List<ColoredText> line, int width, int indent, List<List<(char C, Color Color)>> rows)
        {
            var chars = new List<(char C, Color Color)>();
            foreach (var seg in line)
                foreach (char c in seg.Text ?? "")
                    chars.Add((c, seg.Color));
            int i = 0, end = chars.Count;
            while (i < end && char.IsWhiteSpace(chars[i].C))
                i++;
            while (end > i && char.IsWhiteSpace(chars[end - 1].C))
                end--;
            int room = Math.Max(4, width - indent);
            while (i < end)
            {
                int take = Math.Min(room, end - i);
                if (i + take < end)
                {
                    int space = chars.FindLastIndex(i + take, take + 1, c => c.C == ' ');
                    if (space > i + room / 2)
                        take = space - i;
                }
                var row = new List<(char C, Color Color)>(indent + take);
                for (int k = 0; k < indent; k++)
                    row.Add((' ', default));
                row.AddRange(chars.GetRange(i, take));
                rows.Add(row);
                i += take;
                while (i < end && chars[i].C == ' ')
                    i++;
            }
        }
    }
}
