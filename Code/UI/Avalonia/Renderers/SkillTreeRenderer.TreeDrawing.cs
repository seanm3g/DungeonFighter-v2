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
        // Header / footer
        // ─────────────────────────────────────────────────────────────

        private void DrawHeader(Character player, SkillTreeDisplayModel model, int left, int y, int width, DepthInfo depth)
        {
            var tree = model.PrimaryTree!;
            var primary = model.PrimaryPath!.Value;
            int lifetime = player.Progression.GetClassPoints(primary);
            int spent = player.Progression.GetSpentSkillPoints(primary);
            int available = player.Progression.GetAvailableSkillPoints(primary);

            int cx = left;
            canvas.AddText(cx, y, "SKILL TREE", AsciiArtAssets.Colors.Gold);
            cx += 11;
            canvas.AddText(cx, y, "──", PanelBorder);
            cx += 3;
            canvas.AddText(cx, y, tree.Title, AsciiArtAssets.Colors.White);
            cx += tree.Title.Length + 3;

            string sp = $"{primary} SP: {available} free · {spent} spent · {lifetime} earned";
            var viewable = SkillTreeService.GetViewablePaths(player.Progression);
            string? switchText = null;
            if (viewable.Count > 1)
            {
                string others = string.Join("/", viewable.Where(p => p != primary));
                switchText = $"[T] {others} {AsciiArtAssets.UIElements.ArrowRight}";
            }

            int rightEdge = left + width;
            if (switchText != null && rightEdge - switchText.Length > cx + sp.Length + 2)
            {
                int sx = rightEdge - switchText.Length;
                clickableElements.Add(new ClickableElement
                {
                    X = sx,
                    Y = y,
                    Width = switchText.Length,
                    Height = 1,
                    Type = ElementType.Button,
                    Value = "t",
                    DisplayText = switchText
                });
                canvas.AddText(sx, y, switchText, AsciiArtAssets.Colors.Gold);
                rightEdge = sx - 3;
            }
            if (cx + sp.Length <= rightEdge)
                canvas.AddText(Math.Max(cx, rightEdge - sp.Length), y, sp, AsciiArtAssets.Colors.Cyan);

            // Depth line: what opens next, plus the secondary path's SP when a rail is shown.
            string depthText = depth.NextTier is int nt
                ? $"{AsciiArtAssets.UIElements.ArrowRight} Tier {nt} skills open at {depth.Gate(nt)} {primary} pts · {depth.Gate(nt) - depth.Points} to go"
                : $"{LearnedGlyph} Every tier open ({depth.Points} {primary} pts)";
            int hiddenCount = model.PrimaryNodes.Count(n => !IsRevealedForBox(player, n));
            if (hiddenCount > 0)
                depthText += $" · {hiddenCount} more skills revealed as you go";
            canvas.AddText(left, y + 1, Truncate(depthText, width), depth.NextTier != null ? AsciiArtAssets.Colors.Yellow : AsciiArtAssets.Colors.Green);

            if (model.HasRail && model.SecondaryPath != null)
            {
                var sec = model.SecondaryPath.Value;
                string duo = string.IsNullOrWhiteSpace(model.DuoName) ? "Shared" : model.DuoName!;
                var hybrid = ResolveRailHybrid(player.Progression)?.info;
                string railText = hybrid == null
                    ? $"{duo} rail · {sec} SP: {player.Progression.GetAvailableSkillPoints(sec)} free"
                    : HybridTrees.IsUnlocked(player.Progression, hybrid)
                        ? $"{hybrid.Key} hybrid · spends {hybrid.ClassA} + {hybrid.ClassB} SP"
                        : $"{hybrid.Key} hybrid · opens at {HybridTrees.UnlockPointsPerParent} {hybrid.ClassA} + {HybridTrees.UnlockPointsPerParent} {hybrid.ClassB} pts";
                int rx = left + depthText.Length + 4;
                if (rx + railText.Length <= left + width)
                    canvas.AddText(rx, y + 1, railText, AsciiArtAssets.Colors.Magenta);
            }
        }

        private void DrawFooter(int left, int y, int width)
        {
            int cx = left + 1;
            void Key(BoxLook look, string label)
            {
                canvas.AddBox(cx, y, 2, 1, look.Border, look.Fill, 0, look.Thickness);
                canvas.AddText(cx + 3, y, label, AsciiArtAssets.Colors.Gray);
                cx += 3 + label.Length + 3;
            }
            Key(LearnedLook, "learned");
            Key(AvailableLook, "can learn");
            Key(NeedSpLook, "need SP");
            Key(LockedLook, "learn the one before");
            Key(ClosedLook, "needs more class pts");

            canvas.AddText(left + 1, y + 1,
                Truncate("Arrows move · L / Enter learn · T switch tree · Wheel / drag / PgUp PgDn scroll · Click select", width - 1),
                Dim);
            AddBackOption(left, y + 2, width);
        }

        /// <summary>Small label sitting on the panel border (a fill box masks the border line behind it).</summary>
        private void DrawPanelTag(int x, int y, string text)
        {
            canvas.AddBox(x - 1, y, text.Length + 2, 1, Backdrop, Backdrop);
            canvas.AddText(x, y, text, AsciiArtAssets.Colors.Yellow);
        }

        // ─────────────────────────────────────────────────────────────
        // Titles and wires
        // ─────────────────────────────────────────────────────────────

        private void DrawSectionTitles(SkillTreeDisplayModel model, BoxLayout layout, Geometry geo, Viewport view, bool showRail)
        {
            if (showRail)
            {
                int ry = view.ToScreen(layout.RailTitleRow);
                if (view.Contains(ry))
                    canvas.AddText(geo.RailX, ry, Truncate((model.RailTitle ?? model.DuoName ?? "SHARED").ToUpperInvariant(), geo.BoxW), AsciiArtAssets.Colors.Magenta);
            }
            if (layout.TitleRow < 0)
                return;
            int ty = view.ToScreen(layout.TitleRow);
            if (!view.Contains(ty))
                return;
            // Left-aligned and short so the fork wire rising into the column's center stays clear.
            for (int lane = 0; lane < layout.Branches.Count; lane++)
                canvas.AddText(geo.LaneX(lane), ty, Truncate(layout.Branches[lane].ToUpperInvariant(), geo.BoxW / 2 - 1), TitleColor);
        }

        /// <summary>Tier numbers down the left edge: open tiers gray, the next tier to open yellow, later ones dim.</summary>
        private void DrawTierGutter(BoxLayout layout, Viewport view, int x, DepthInfo depth)
        {
            foreach (var (tier, row) in layout.TierRows)
            {
                int sy = view.ToScreen(row);
                if (!view.Contains(sy))
                    continue;
                Color color = depth.IsOpen(tier) ? AsciiArtAssets.Colors.Gray
                    : tier == depth.NextTier ? AsciiArtAssets.Colors.Yellow
                    : Dim;
                // Rows count from 1 at the bottom; a tier tree labels by tier.
                canvas.AddText(x, sy, layout.IsGrid ? $" {tier + 1}" : $"T{tier}", color);
            }
        }

        /// <summary>Row layout: a red line across the panel above each row of skills.</summary>
        private void DrawRowDividers(BoxLayout layout, Viewport view, double left, double right)
        {
            foreach (double row in layout.RowDividers)
                Wire(view, false, RowDivider, 2.0, (left, row), (right, row));
        }

        /// <summary>
        /// Wires run upward: the trunk links box to box, the trunk tip fans out along the fork row into every branch,
        /// each branch climbs its column, and the Confluence gathers its requirements (or every branch tip) from below.
        /// A wire is lit once the box it leaves from is learned.
        /// </summary>
        private void DrawWires(Character player, SkillTreeDisplayModel model, BoxLayout layout, Geometry geo, Viewport view)
        {
            var primary = model.PrimaryNodes;
            bool Learned(int i) => player.Progression.GetSkillRank(primary[i].Id) > 0;
            double Under(int i) => layout.Top[i] + NodeHeight + 0.5;

            var trunk = layout.Trunk;
            int IndexOf(string id) => Enumerable.Range(0, primary.Count)
                .FirstOrDefault(i => string.Equals(primary[i].Id, id, StringComparison.OrdinalIgnoreCase), -1);
            // Every Core skill is fed by each skill on the Core tier below: forks split out and join back together.
            foreach (int c in trunk)
            {
                if (model.PrimaryTree == null)
                    break;
                foreach (var option in SkillTreePrerequisites.GetCorePredecessorOptions(model.PrimaryTree, primary[c]))
                {
                    int p = IndexOf(option.Id);
                    if (p >= 0)
                        Elbow(view, Learned(p), geo, p, c, Under(c));
                }
            }

            if (trunk.Count > 0)
            {
                int tip = trunk[^1];
                foreach (var seq in layout.BranchSeqs.Where(s => s.Count > 0))
                    Elbow(view, Learned(tip), geo, tip, seq[0], layout.ForkRow >= 0 ? layout.ForkRow + 0.5 : Under(seq[0]));
            }

            foreach (var seq in layout.BranchSeqs)
            {
                for (int k = 1; k < seq.Count; k++)
                    Elbow(view, Learned(seq[k - 1]), geo, seq[k - 1], seq[k], Under(seq[k]));
            }

            var conf = layout.Confluence;
            for (int k = 0; k < conf.Count; k++)
            {
                int c = conf[k];
                double joinY = Under(c);
                if (k > 0)
                {
                    Elbow(view, Learned(conf[k - 1]), geo, conf[k - 1], c, joinY);
                    continue;
                }
                var sources = (primary[c].Requires ?? new List<string>())
                    .Select(id => Enumerable.Range(0, primary.Count).FirstOrDefault(i => string.Equals(primary[i].Id, id, StringComparison.OrdinalIgnoreCase), -1))
                    .Where(i => i >= 0)
                    .ToList();
                if (sources.Count == 0)
                    sources = layout.BranchSeqs.Where(s => s.Count > 0).Select(s => s[^1]).ToList();
                if (sources.Count == 0 && trunk.Count > 0)
                    sources.Add(trunk[^1]);
                foreach (int s in sources)
                {
                    bool lit = Learned(s);
                    var column = layout.BranchSeqs.FirstOrDefault(seq => seq.Contains(s));
                    if (column != null && column[^1] != s)
                    {
                        // Not its column's tip: leave from the side and climb the gutter so the wire skips the boxes above it.
                        double gutter = geo.X(s) + geo.BoxW + LaneGap / 2.0;
                        Wire(view, lit, (geo.Right(s), layout.Top[s] + 1), (gutter, layout.Top[s] + 1), (gutter, joinY), (geo.CenterX(c), joinY), (geo.CenterX(c), geo.BottomEdge(c)));
                    }
                    else
                    {
                        Elbow(view, lit, geo, s, c, joinY);
                    }
                }
            }
        }

        /// <summary>Up from <paramref name="from"/>'s top to <paramref name="midY"/>, across, then up into <paramref name="to"/>'s bottom.</summary>
        private void Elbow(Viewport view, bool lit, Geometry geo, int from, int to, double midY) =>
            Wire(view, lit,
                (geo.CenterX(from), geo.TopEdge(from)),
                (geo.CenterX(from), midY),
                (geo.CenterX(to), midY),
                (geo.CenterX(to), geo.BottomEdge(to)));

        private void Wire(Viewport view, bool lit, params (double x, double y)[] points) =>
            Wire(view, lit, lit ? LitWire : DimWire, lit ? 2.0 : 1.2, points);

        /// <summary>Axis-aligned polyline in content rows, clipped to the viewport.</summary>
        private void Wire(Viewport view, bool lit, Color color, double thickness, params (double x, double y)[] points)
        {
            for (int i = 1; i < points.Length; i++)
            {
                double x1 = points[i - 1].x, x2 = points[i].x;
                double y1 = view.Top + points[i - 1].y - view.Scroll;
                double y2 = view.Top + points[i].y - view.Scroll;
                if (Math.Abs(x1 - x2) < 0.001 && Math.Abs(y1 - y2) < 0.001)
                    continue; // straight elbows collapse their crossbar
                if (Math.Abs(y1 - y2) < 0.001)
                {
                    if (y1 < view.Top || y1 > view.Bottom)
                        continue;
                }
                else
                {
                    double lo = Math.Max(Math.Min(y1, y2), view.Top);
                    double hi = Math.Min(Math.Max(y1, y2), view.Bottom);
                    if (hi <= lo)
                        continue;
                    y1 = lo;
                    y2 = hi;
                }
                canvas.AddLine(x1, y1, x2, y2, color, thickness);
            }
        }

        // ─────────────────────────────────────────────────────────────
        // Boxes
        // ─────────────────────────────────────────────────────────────

        private void DrawRail(Character player, SkillTreeDisplayModel model, BoxLayout layout, Viewport view, int railX, int boxW, int selectedIndex)
        {
            var railNodes = model.RailNodes;
            var hybrid = ResolveRailHybrid(player.Progression);
            DepthInfo? railDepth = hybrid?.tree != null
                ? DepthInfo.For(player.Progression, hybrid.Value.tree, hybrid.Value.info.ParentA)
                : null;

            // Base box at the foot of the column: what opens the hybrid tree.
            int baseY = view.ToScreen(layout.RailBaseTop);
            if (hybrid != null && baseY >= view.Top && baseY + NodeHeight <= view.Bottom)
            {
                var h = hybrid.Value.info;
                int need = HybridTrees.UnlockPointsPerParent;
                int a = player.Progression.GetClassPoints(h.ParentA);
                int b = player.Progression.GetClassPoints(h.ParentB);
                bool open = HybridTrees.IsUnlocked(player.Progression, h);
                var look = open ? LearnedLook with { Name = AsciiArtAssets.Colors.Magenta } : RailBaseLook;
                DrawCard(railX, baseY, boxW, look.Border, look.Fill, look.Thickness);
                canvas.AddText(railX + 1, baseY, Truncate($"{h.Key} base", boxW - 2), look.Name);
                canvas.AddText(railX + 1, baseY + 1, Truncate(open ? "open" : $"{h.ClassA} {a}/{need} · {h.ClassB} {b}/{need}", boxW - 2), look.Status);
                if (railNodes.Count > 0)
                {
                    // Clicking the base selects the first hybrid skill so the details panel explains the rules.
                    clickableElements.Add(new ClickableElement
                    {
                        X = railX,
                        Y = baseY,
                        Width = boxW,
                        Height = NodeHeight,
                        Type = ElementType.Button,
                        Value = (model.PrimaryCount + 1).ToString(),
                        DisplayText = $"{h.Key} base"
                    });
                }
            }

            for (int i = 0; i < railNodes.Count; i++)
            {
                int allIndex = model.PrimaryCount + i;
                int sy = view.ToScreen(layout.Top[allIndex]);
                if (sy < view.Top || sy + NodeHeight > view.Bottom)
                    continue;
                DrawNodeBox(player, railNodes[i], allIndex, railX, sy, boxW, allIndex == selectedIndex, railDepth, isRail: true);
            }
        }

        /// <summary>The hybrid tree shown on the rail (primary + secondary pair), if the rail is a hybrid tree.</summary>
        private static (HybridInfo info, SkillTreeDefinition tree)? ResolveRailHybrid(CharacterProgression progression)
        {
            var pa = progression.GetPrimaryClassWeaponType();
            var pb = progression.GetSecondaryClassWeaponType();
            if (pa == null || pb == null || HybridTrees.ForPair(pa.Value, pb.Value) is not HybridInfo h)
                return null;
            var tree = SkillTreeService.Trees.Trees.FirstOrDefault(t => string.Equals(t.ClassKey, h.Key, StringComparison.OrdinalIgnoreCase));
            return tree == null ? null : (h, tree);
        }

        /// <summary>One skill: a box colored by state with the name on top, and status plus rank pips below.</summary>
        private void DrawNodeBox(
            Character player,
            SkillTreeNodeDefinition node,
            int allIndex,
            int x,
            int y,
            int w,
            bool selected,
            DepthInfo? depth,
            bool isRail)
        {
            var state = SkillTreeService.GetNodeState(player.Progression, node);
            int rank = player.Progression.GetSkillRank(node.Id);
            int maxRank = Math.Max(1, node.MaxRank);
            bool tierClosed = depth != null && !depth.IsOpen(node.Tier) && rank == 0;
            if (!IsRevealedForBox(player, node))
            {
                // Beyond the next tier: an unnamed closed box keeps the tree's shape without showing what's in it.
                DrawCard(x, y, w, selected ? AsciiArtAssets.Colors.Gold : ClosedLook.Border, ClosedLook.Fill, selected ? 3 : 1);
                canvas.AddText(x + 1, y, Truncate("? ? ?", w - 2), ClosedLook.Name);
                canvas.AddText(x + 1, y + 1, Truncate("later", w - 2), ClosedLook.Status);
                return;
            }
            var look = LookFor(state, tierClosed);
            if (isRail && !tierClosed && state != SkillTreeService.NodeViewState.Locked && state != SkillTreeService.NodeViewState.WrongPath)
                look = look with { Name = AsciiArtAssets.Colors.Magenta };

            Color border = selected ? AsciiArtAssets.Colors.Gold : look.Border;
            Color fill = selected ? Lighten(look.Fill, 0.12) : look.Fill;
            DrawCard(x, y, w, border, fill, selected ? 3 : look.Thickness);
            canvas.AddText(x + 1, y, Truncate(node.Name, w - 2), selected ? AsciiArtAssets.Colors.Yellow : look.Name);

            int statusRoom = w - 2;
            if (maxRank > 1 && !tierClosed)
            {
                // Rank pips: one small filled box per rank, right-aligned on the status row.
                int pips = Math.Min(maxRank, Math.Max(1, w / 3));
                int filled = (int)Math.Round(rank * (double)pips / maxRank);
                int px = x + w - 1 - pips;
                for (int i = 0; i < pips; i++)
                    canvas.AddBox(px + i, y + 1, 1, 1, fill, i < filled ? PipFull : PipEmpty, 0, 2);
                statusRoom = px - (x + 1) - 1;
            }
            string status = BoxStatus(node, state, rank, maxRank, depth, tierClosed, isRail);
            if (statusRoom > 0 && status.Length > 0)
                canvas.AddText(x + 1, y + 1, Truncate(status, statusRoom), look.Status);

            clickableElements.Add(new ClickableElement
            {
                X = x,
                Y = y,
                Width = w,
                Height = NodeHeight,
                Type = ElementType.Button,
                Value = (allIndex + 1).ToString(),
                DisplayText = node.Name
            });
        }

        /// <summary>Cached per draw: the highest tier shown by name for the tree being drawn.</summary>
        private int revealedMaxTier = int.MaxValue;

        private bool IsRevealedForBox(Character player, SkillTreeNodeDefinition node) =>
            SkillTreeService.IsRevealed(player.Progression, node, revealedMaxTier);

        /// <summary>
        /// A skill card: fill bleeds <see cref="cardBleed"/> pixels past its text rows and the border is drawn as
        /// lines on that edge, so names and status never sit on the border.
        /// </summary>
        private void DrawCard(int x, int y, int w, Color border, Color fill, int thickness, int h = NodeHeight)
        {
            canvas.AddBox(x, y, w, h, fill, fill, cardBleed);
            double l = x - padX, r = x + w + padX, t = y - padY, b = y + h + padY;
            canvas.AddLine(l, t, r, t, border, thickness);
            canvas.AddLine(r, t, r, b, border, thickness);
            canvas.AddLine(r, b, l, b, border, thickness);
            canvas.AddLine(l, b, l, t, border, thickness);
        }

        private static BoxLook LookFor(SkillTreeService.NodeViewState state, bool tierClosed)
        {
            if (tierClosed)
                return ClosedLook;
            return state switch
            {
                SkillTreeService.NodeViewState.Maxed => LearnedLook,
                SkillTreeService.NodeViewState.Available => AvailableLook,
                SkillTreeService.NodeViewState.Unaffordable => NeedSpLook,
                SkillTreeService.NodeViewState.Locked => LockedLook,
                _ => ClosedLook
            };
        }

        /// <summary>Status row: what the box is waiting on, in as few characters as possible.</summary>
        private static string BoxStatus(SkillTreeNodeDefinition node, SkillTreeService.NodeViewState state, int rank, int maxRank,
            DepthInfo? depth, bool tierClosed, bool isRail)
        {
            if (tierClosed)
                return isRail ? $"needs {depth!.Gate(node.Tier)}+{depth.Gate(node.Tier)} pts" : $"opens at {depth!.Gate(node.Tier)} pts";
            string cost = node.Cost <= 0 ? "free" : $"{node.Cost} SP";
            switch (state)
            {
                case SkillTreeService.NodeViewState.Maxed:
                    return maxRank > 1 ? "maxed" : "learned";
                case SkillTreeService.NodeViewState.Available:
                    return rank > 0 ? $"rank up · {cost}" : $"learn · {cost}";
                case SkillTreeService.NodeViewState.Unaffordable:
                    return $"need {cost}";
                case SkillTreeService.NodeViewState.Locked:
                    var tree = SkillTreePrerequisites.FindOwnerTree(node);
                    var explicitReq = (node.Requires ?? new List<string>()).FirstOrDefault();
                    if (explicitReq != null && SkillTreeService.Trees.Trees.SelectMany(t => t.Nodes)
                            .FirstOrDefault(n => string.Equals(n.Id, explicitReq, StringComparison.OrdinalIgnoreCase)) is SkillTreeNodeDefinition req)
                        return $"after {req.Name}";
                    if (node.Column.HasValue && node.Tier > 0 && tree != null && tree.Nodes.All(n => n.Column.HasValue))
                        return $"needs a row {node.Tier} skill";
                    var preds = tree != null ? SkillTreePrerequisites.GetPredecessorOptions(tree, node) : Array.Empty<SkillTreeNodeDefinition>();
                    return preds.Count > 0 ? $"after {string.Join(" or ", preds.Select(p => p.Name))}" : isRail ? "after base" : "after Core";
                default:
                    return "other path";
            }
        }

        private static Color Lighten(Color c, double amount) => Color.FromRgb(
            (byte)(c.R + (255 - c.R) * amount),
            (byte)(c.G + (255 - c.G) * amount),
            (byte)(c.B + (255 - c.B) * amount));
    }
}
