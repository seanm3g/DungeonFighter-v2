using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using Avalonia.Media;
using RPGGame.UI;
using RPGGame.UI.Avalonia.Help;
using RPGGame.UI.Avalonia.Managers;

namespace RPGGame.UI.Avalonia.Renderers
{

    public partial class SkillTreeRenderer
    {
        // ─────────────────────────────────────────────────────────────
        // Details panel
        // ─────────────────────────────────────────────────────────────

        private void DrawDetailPanel(
            Character player,
            SkillTreeDisplayModel model,
            DepthInfo depth,
            int selectedIndex,
            int x,
            int y,
            int width,
            int height,
            string? statusMessage)
        {
            if (width < 16 || height < 4)
                return;

            var node = model.AllNodes[Math.Clamp(selectedIndex, 0, model.AllNodes.Count - 1)];
            if (!IsRevealedForBox(player, node))
            {
                DrawCard(x, y, width, ClosedLook.Border, DetailFill, 1, height);
                canvas.AddText(x + 2, y, "NOT YET REVEALED", AsciiArtAssets.Colors.Gray);
                int hy = y + 2;
                foreach (var line in TextWrapper.WrapText("Learn skills closer to the root to reveal this part of the tree.", Math.Max(8, width - 4)))
                    if (hy < y + height - 1)
                        canvas.AddText(x + 2, hy++, line, AsciiArtAssets.Colors.Gray);
                return;
            }
            bool onRail = model.IsRailIndex(selectedIndex);
            var state = SkillTreeService.GetNodeState(player.Progression, node);
            var ownerPath = SkillTreeService.FindOwnerPath(node);
            int rank = player.Progression.GetSkillRank(node.Id);
            int maxRank = Math.Max(1, node.MaxRank);
            Color border = onRail ? AsciiArtAssets.Colors.Magenta : AsciiArtAssets.Colors.Gold;
            int inner = width - 4;
            int bottom = y + height - 1;

            DrawCard(x, y, width, border, DetailFill, 1, height);
            canvas.AddText(x + 2, y, Truncate(node.Name.ToUpperInvariant(), inner), AsciiArtAssets.Colors.White);
            canvas.AddLine(x + 1, y + 1, x + width - 1, y + 1, Color.FromArgb(120, border.R, border.G, border.B), 1.0);

            // Action: a big button card across the bottom when the panel is tall enough, else the last row under a divider.
            bool bigButton = height >= BigButtonMinPanelHeight;
            int actionRow = bigButton ? bottom - BigButtonHeight : bottom;
            if (!bigButton)
                canvas.AddLine(x + 1, actionRow, x + width - 1, actionRow, Color.FromArgb(120, border.R, border.G, border.B), 1.0);
            var statusLines = string.IsNullOrWhiteSpace(statusMessage)
                ? new List<string>()
                : TextWrapper.WrapText(statusMessage, inner).Take(2).ToList();
            int maxRow = actionRow - (bigButton ? 1 : 0) - statusLines.Count;

            int ty = y + 1;
            void Line(string text, Color color)
            {
                if (ty >= maxRow) return;
                canvas.AddText(x + 2, ty++, Truncate(text, inner), color);
            }
            void Wrapped(string text, Color color, int maxLines = 99)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                foreach (var line in TextWrapper.WrapText(text, inner).Take(maxLines))
                    Line(line, color);
            }

            string branch = onRail ? (model.DuoName ?? "Shared") : node.Branch;
            Line($"{branch} · Tier {node.Tier} · {node.Type}", AsciiArtAssets.Colors.Cyan);

            if (ty < maxRow)
            {
                var look = LookFor(state, false);
                canvas.AddBox(x + 2, ty, 2, 1, look.Border, look.Fill, 0, look.Thickness);
                string rankText = maxRank > 1 ? $"Rank {rank}/{maxRank}" : rank > 0 ? "Learned" : "Not learned";
                canvas.AddText(x + 5, ty, rankText, AsciiArtAssets.Colors.White);
                int px = x + 5 + rankText.Length + 1;
                if (maxRank > 1 && px + maxRank <= x + width - 2)
                {
                    for (int i = 0; i < maxRank; i++)
                        canvas.AddBox(px + i, ty, 1, 1, DetailFill, i < rank ? PipFull : PipEmpty, 0, 2);
                }
                ty++;
            }
            var ownerTree = SkillTreePrerequisites.FindOwnerTree(node);
            var hybrid = HybridTrees.ForTree(ownerTree);
            string spName = hybrid != null ? $"{hybrid.ClassA} + {hybrid.ClassB}" : ownerPath?.ToString() ?? "";
            Line($"{node.Cost} {spName} SP per rank", AsciiArtAssets.Colors.Gray);
            if (hybrid == null && ownerPath.HasValue)
            {
                var prog = player.Progression;
                int pts = prog.GetClassPoints(ownerPath.Value);
                Wrapped($"Free SP {prog.GetAvailableSkillPoints(ownerPath.Value)} = {pts} class pts − {prog.GetSpentSkillPoints(ownerPath.Value)} spent. +1 per level-up with a {ownerPath.Value} equipped.", Dim, 2);
            }
            ty++;

            Wrapped(node.DisplayEffect, AsciiArtAssets.Colors.White, 5);
            if (!string.IsNullOrWhiteSpace(node.Payoff))
                Wrapped($"» {node.Payoff}", AsciiArtAssets.Colors.Gray, 2);
            ty++;

            if (hybrid != null)
            {
                // Hybrid rules as a checklist: each line is something the player can go and fix.
                var prog = player.Progression;
                int need = HybridTrees.UnlockPointsPerParent;
                int a = prog.GetClassPoints(hybrid.ParentA);
                int b = prog.GetClassPoints(hybrid.ParentB);
                int gate = HybridTrees.TierGate(node.Tier);
                int lower = Math.Min(a, b);
                void Check(bool ok, string text)
                {
                    if (ty >= maxRow) return;
                    canvas.AddText(x + 2, ty, ok ? LearnedGlyph : "x", ok ? AsciiArtAssets.Colors.Green : AsciiArtAssets.Colors.Yellow);
                    foreach (var line in TextWrapper.WrapText(text, inner - 2).Take(2))
                    {
                        if (ty >= maxRow) return;
                        canvas.AddText(x + 4, ty++, line, ok ? AsciiArtAssets.Colors.Gray : AsciiArtAssets.Colors.White);
                    }
                }
                Line($"HYBRID · {hybrid.Key.ToUpperInvariant()}", AsciiArtAssets.Colors.Magenta);
                Check(a >= need && b >= need,
                    $"Opens at {need} points in both {hybrid.ClassA} ({hybrid.ParentA}) and {hybrid.ClassB} ({hybrid.ParentB}) · you have {a} and {b}");
                if (node.Tier > 0)
                    Check(lower >= gate, $"Tier {node.Tier} needs {gate} in both · your lower is {lower}");
                Check(prog.GetAvailableSkillPoints(hybrid.ParentA) + prog.GetAvailableSkillPoints(hybrid.ParentB) >= node.Cost,
                    $"Each rank spends half from each class's free SP · free: {prog.GetAvailableSkillPoints(hybrid.ParentA)} + {prog.GetAvailableSkillPoints(hybrid.ParentB)}");
                var pred = ownerTree != null ? SkillTreePrerequisites.GetImmediatePredecessor(ownerTree, node) : null;
                if (node.Tier > 0)
                    Check(pred == null || prog.GetSkillRank(pred.Id) > 0,
                        pred != null ? $"Learn {pred.Name} first" : "First skill on its branch");
                ty++;
            }
            else
            {
                // Why it's locked, in order of what to fix first.
                if (!onRail && !depth.IsOpen(node.Tier))
                    Wrapped($"Opens at {depth.Gate(node.Tier)} {model.PrimaryPath} pts (have {depth.Points})", AsciiArtAssets.Colors.Yellow, 2);
                string req = SkillTreePrerequisites.FormatRequirementSummary(node);
                if (!string.IsNullOrEmpty(req))
                    Wrapped(req, state == SkillTreeService.NodeViewState.Locked ? AsciiArtAssets.Colors.Yellow : Dim, 2);
            }

            if (ownerTree != null && node.Tier > 0 && !IsCenterBranch(node.Branch))
            {
                var chain = SkillTreePrerequisites.GetBranchSequenceRootToTip(ownerTree, node.Branch);
                if (chain.Count > 1)
                {
                    string arrow = $" {AsciiArtAssets.UIElements.ArrowRight} ";
                    string text = "Chain: " + string.Join(arrow, chain.Select(n =>
                        string.Equals(n.Id, node.Id, StringComparison.OrdinalIgnoreCase) ? $"[{n.Name}]" : n.Name));
                    Wrapped(text, Dim, 3);
                }
            }

            // Status (last learn result etc.) always gets the rows just above the divider.
            int sy = Math.Max(y + 1, maxRow);
            foreach (var line in statusLines)
                canvas.AddText(x + 2, sy++, Truncate(line, inner), AsciiArtAssets.Colors.Yellow);

            if (bigButton)
            {
                DrawLearnButton(state, rank, node.Cost, spName, x + 2, actionRow, inner);
                return;
            }

            string action = state switch
            {
                SkillTreeService.NodeViewState.Maxed => "Fully ranked",
                SkillTreeService.NodeViewState.Available => rank > 0
                    ? $"[L] Raise rank  (-{node.Cost} {spName} SP)"
                    : $"[L] Learn  (-{node.Cost} {spName} SP)",
                SkillTreeService.NodeViewState.Unaffordable => $"Need {node.Cost} {spName} SP",
                SkillTreeService.NodeViewState.Locked => "Locked",
                _ => "Earn points on this path first"
            };
            action = Truncate(action, inner);
            Color actionColor = state == SkillTreeService.NodeViewState.Available ? AsciiArtAssets.Colors.Gold
                : state == SkillTreeService.NodeViewState.Maxed ? AsciiArtAssets.Colors.Green
                : Dim;
            canvas.AddText(x + 2, actionRow, action, actionColor);
            if (state == SkillTreeService.NodeViewState.Available)
            {
                clickableElements.Add(new ClickableElement
                {
                    X = x + 2,
                    Y = actionRow,
                    Width = action.Length,
                    Height = 1,
                    Type = ElementType.Button,
                    Value = "l",
                    DisplayText = action
                });
            }
        }

        /// <summary>Full-width learn button at the foot of the details panel; greyed out with the reason when it can't be pressed.</summary>
        private void DrawLearnButton(SkillTreeService.NodeViewState state, int rank, int cost, string spName, int x, int y, int w)
        {
            bool canLearn = state == SkillTreeService.NodeViewState.Available;
            string label = state switch
            {
                SkillTreeService.NodeViewState.Maxed => $"{LearnedGlyph} FULLY RANKED",
                SkillTreeService.NodeViewState.Available => $"{(rank > 0 ? "RAISE RANK" : "LEARN SKILL")}  [L]",
                SkillTreeService.NodeViewState.Unaffordable => "NEED MORE SP",
                SkillTreeService.NodeViewState.Locked => "LOCKED",
                _ => "OTHER PATH"
            };
            string sub = state switch
            {
                SkillTreeService.NodeViewState.Maxed => "",
                SkillTreeService.NodeViewState.Locked => "learn its prerequisites first",
                SkillTreeService.NodeViewState.WrongPath => "earn points on this path first",
                _ => cost <= 0 ? "free" : $"costs {cost} {spName} SP"
            };
            var look = state switch
            {
                SkillTreeService.NodeViewState.Available => LearnButtonLook,
                SkillTreeService.NodeViewState.Maxed => LearnedLook,
                SkillTreeService.NodeViewState.Unaffordable => NeedSpLook,
                _ => ClosedLook
            };

            DrawCard(x, y, w, look.Border, look.Fill, canLearn ? 3 : look.Thickness, BigButtonHeight);
            void Centered(int row, string text, Color color)
            {
                text = Truncate(text, w - 2);
                if (text.Length > 0)
                    canvas.AddText(x + (w - text.Length) / 2, row, text, color);
            }
            Centered(y + 1, label, look.Name);
            Centered(y + 2, sub, look.Status);

            if (canLearn)
            {
                clickableElements.Add(new ClickableElement
                {
                    X = x,
                    Y = y,
                    Width = w,
                    Height = BigButtonHeight,
                    Type = ElementType.Button,
                    Value = "l",
                    DisplayText = label
                });
            }
        }
    }
}
