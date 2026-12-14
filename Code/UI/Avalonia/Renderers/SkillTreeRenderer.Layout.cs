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
        // Box layout (content rows, lane units) — shared with SkillTreeMenuHandler navigation
        // ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Where every display node's box sits. Rows are content rows (row 0 is the top of the canopy); columns are
        /// lane units, fractional when a box is centered (the trunk, the Confluence). The rail column is <see cref="LaneCount"/>.
        /// </summary>
        public sealed class BoxLayout
        {
            public IReadOnlyList<string> Branches { get; init; } = Array.Empty<string>();
            public int LaneCount => Math.Max(1, IsGrid ? GridLanes : Branches.Count);
            /// <summary>Row layout (every node has a <see cref="SkillTreeNodeDefinition.Column"/>): one row per tier,
            /// fixed columns, divider lines between rows, no wires.</summary>
            public bool IsGrid { get; init; }
            public int GridLanes { get; init; }
            /// <summary>Content rows (fractional) of the divider lines drawn above each grid row.</summary>
            public IReadOnlyList<double> RowDividers { get; init; } = Array.Empty<double>();
            public bool HasRail { get; init; }
            /// <summary>Per <see cref="SkillTreeDisplayModel.AllNodes"/> index.</summary>
            public double[] ColPos { get; init; } = Array.Empty<double>();
            /// <summary>Per <see cref="SkillTreeDisplayModel.AllNodes"/> index: content row of the box's top.</summary>
            public int[] Top { get; init; } = Array.Empty<int>();
            public List<int> Trunk { get; init; } = new();
            /// <summary>One root-to-tip sequence per entry of <see cref="Branches"/>.</summary>
            public List<List<int>> BranchSeqs { get; init; } = new();
            public List<int> Confluence { get; init; } = new();
            /// <summary>Row with the branch names, just above the fork, or -1 when the trunk doesn't fork.</summary>
            public int TitleRow { get; init; } = -1;
            /// <summary>Row the trunk tip's wire fans out along into the branches, or -1.</summary>
            public int ForkRow { get; init; } = -1;
            /// <summary>Tier → content row of the lowest box in that tier's band (where the tier label sits).</summary>
            public IReadOnlyDictionary<int, int> TierRows { get; init; } = new Dictionary<int, int>();
            public int RailBaseTop { get; init; }
            public int RailTitleRow { get; init; }
            public int ContentHeight { get; init; }
        }

        private static readonly ConditionalWeakTable<SkillTreeDisplayModel, BoxLayout> LayoutCache = new();

        public static BoxLayout GetLayout(SkillTreeDisplayModel model) => LayoutCache.GetValue(model, ComputeBoxLayout);

        /// <summary>
        /// Grows the tree bottom-up: the Core trunk is a centered stack with tier 0 at the bottom, it forks into one
        /// column per branch, and the Confluence crowns the top. Every tier is one band of rows across all columns,
        /// so a skill sits at its tier's height and gaps in a branch show as a longer stem.
        /// Built in rows counted from the bottom, then flipped into content rows.
        /// </summary>
        private static BoxLayout ComputeBoxLayout(SkillTreeDisplayModel model)
        {
            var primary = model.PrimaryNodes;
            if (primary.Count > 0 && primary.All(n => n.Column.HasValue))
                return ComputeGridLayout(model);
            var order = ComputeContentLayout(primary);
            // Same order SkillTreePrerequisites unlocks a branch in: tier, then on-screen stack order, then name.
            List<int> Seq(string branch) => Enumerable.Range(0, primary.Count)
                .Where(i => string.Equals(primary[i].Branch ?? "", branch, StringComparison.OrdinalIgnoreCase))
                .OrderBy(i => primary[i].Tier)
                .ThenByDescending(i => order.Tops.TryGetValue(primary[i].Id, out int t) ? t : 0)
                .ThenBy(i => primary[i].Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var branches = BuildBranchOrder(primary).Where(b => !IsCenterBranch(b)).ToList();
            int lanes = Math.Max(1, branches.Count);
            double center = (lanes - 1) / 2.0;
            var colPos = new double[model.AllNodes.Count];
            var bottom = new int[model.AllNodes.Count]; // rows from the content bottom to the box's lower edge

            var trunk = Seq("Core");
            var seqs = branches.Select(Seq).ToList();
            var confluence = Seq("Confluence");
            var seqIndex = new Dictionary<int, int>();
            foreach (var seq in seqs.Append(trunk).Append(confluence))
            {
                for (int k = 0; k < seq.Count; k++)
                    seqIndex[seq[k]] = k;
            }
            foreach (int i in trunk.Concat(confluence))
                colPos[i] = center;
            for (int lane = 0; lane < seqs.Count; lane++)
            {
                foreach (int i in seqs[lane])
                    colPos[i] = lane;
            }

            // Each box owns a slot: the box, then the connector row above it.
            int f = 1;
            int forkF = -1, titleF = -1;
            var tierF = new Dictionary<int, int>();
            foreach (var band in Enumerable.Range(0, primary.Count).GroupBy(i => primary[i].Tier).OrderBy(g => g.Key))
            {
                if (forkF < 0 && trunk.Count > 0 && band.Any(i => !IsCenterBranch(primary[i].Branch)))
                {
                    // Fork: the fan-out wire row, then the branch names above it, then a spacer.
                    forkF = f;
                    titleF = f + 1;
                    f += 3;
                }
                int stack = 1;
                foreach (var cell in band.GroupBy(i => colPos[i]).ToList())
                {
                    var list = cell.OrderBy(i => seqIndex.TryGetValue(i, out int k) ? k : 0).ToList();
                    if (list.Count > 1 && cell.Key == center && list.Count <= lanes)
                    {
                        // A Core fork: same-tier choices side by side, centered on the trunk.
                        for (int k = 0; k < list.Count; k++)
                        {
                            colPos[list[k]] = center + k - (list.Count - 1) / 2.0;
                            bottom[list[k]] = f;
                        }
                        continue;
                    }
                    for (int k = 0; k < list.Count; k++)
                        bottom[list[k]] = f + k * SlotStride;
                    stack = Math.Max(stack, list.Count);
                }
                tierF[band.Key] = f;
                f += stack * SlotStride;
            }

            // Rail: the base box (what opens the hybrid tree) level with the roots, its skills stacked above.
            int railTitleF = 0;
            for (int i = 0; i < model.RailNodes.Count; i++)
            {
                int all = model.PrimaryCount + i;
                colPos[all] = lanes;
                bottom[all] = 1 + (i + 1) * SlotStride;
            }
            if (model.HasRail)
            {
                railTitleF = 1 + model.RailNodes.Count * SlotStride + NodeHeight;
                f = Math.Max(f, railTitleF + 1);
            }

            int height = f;
            int Row(int fromBottom) => fromBottom < 0 ? -1 : height - 1 - fromBottom;
            var top = bottom.Select(b => height - b - NodeHeight).ToArray();

            return new BoxLayout
            {
                Branches = branches,
                HasRail = model.HasRail,
                ColPos = colPos,
                Top = top,
                Trunk = trunk,
                BranchSeqs = seqs,
                Confluence = confluence,
                TitleRow = Row(titleF),
                ForkRow = Row(forkF),
                TierRows = tierF.ToDictionary(kv => kv.Key, kv => height - kv.Value - NodeHeight),
                RailBaseTop = height - 1 - NodeHeight,
                RailTitleRow = Row(railTitleF),
                ContentHeight = height
            };
        }

        /// <summary>
        /// Row layout (2026-12-14): each tier is one row, bottom row = tier 0, and every node sits in its own
        /// <see cref="SkillTreeNodeDefinition.Column"/> so a row can leave empty slots. A divider line sits in the gap
        /// above each row. Two nodes sharing a row and column stack upward.
        /// </summary>
        private static BoxLayout ComputeGridLayout(SkillTreeDisplayModel model)
        {
            var primary = model.PrimaryNodes;
            int lanes = Math.Max(1, primary.Max(n => n.Column!.Value) + 1);
            var colPos = new double[model.AllNodes.Count];
            var bottom = new int[model.AllNodes.Count];
            const int gap = 2; // rows between rows of boxes; the divider runs through the middle
            var tierF = new Dictionary<int, int>();
            var dividerF = new List<int>(); // rows from the bottom of each row's top edge
            int f = 1;
            foreach (var band in Enumerable.Range(0, primary.Count).GroupBy(i => primary[i].Tier).OrderBy(g => g.Key))
            {
                int stack = 1;
                foreach (var cell in band.GroupBy(i => primary[i].Column!.Value))
                {
                    var list = cell.OrderBy(i => primary[i].Name, StringComparer.OrdinalIgnoreCase).ToList();
                    for (int k = 0; k < list.Count; k++)
                    {
                        colPos[list[k]] = Math.Clamp(cell.Key, 0, lanes - 1);
                        bottom[list[k]] = f + k * SlotStride;
                    }
                    stack = Math.Max(stack, list.Count);
                }
                tierF[band.Key] = f;
                f += (stack - 1) * SlotStride + NodeHeight;
                dividerF.Add(f);
                f += gap;
            }

            int railTitleF = 0;
            for (int i = 0; i < model.RailNodes.Count; i++)
            {
                int all = model.PrimaryCount + i;
                colPos[all] = lanes;
                bottom[all] = 1 + (i + 1) * SlotStride;
            }
            if (model.HasRail)
            {
                railTitleF = 1 + model.RailNodes.Count * SlotStride + NodeHeight;
                f = Math.Max(f, railTitleF + 1);
            }

            int height = f;
            int Row(int fromBottom) => fromBottom < 0 ? -1 : height - 1 - fromBottom;
            return new BoxLayout
            {
                Branches = new[] { "Core" },
                IsGrid = true,
                GridLanes = lanes,
                RowDividers = dividerF.Select(d => height - d - gap / 2.0).ToList(),
                HasRail = model.HasRail,
                ColPos = colPos,
                Top = bottom.Select(b => height - b - NodeHeight).ToArray(),
                TierRows = tierF.ToDictionary(kv => kv.Key, kv => height - kv.Value - NodeHeight),
                RailBaseTop = height - 1 - NodeHeight,
                RailTitleRow = Row(railTitleF),
                ContentHeight = height
            };
        }

        public static int GetDisplayContentHeight(SkillTreeDisplayModel model) => GetLayout(model).ContentHeight;

        public static int GetNodeTopForDisplay(SkillTreeDisplayModel model, int allIndex) => GetLayout(model).Top[allIndex];

        public static int GetNodeBottomForDisplay(SkillTreeDisplayModel model, int allIndex) =>
            GetNodeTopForDisplay(model, allIndex) + NodeHeight;

        /// <summary>Column in lane units; the trunk and Confluence sit between lanes (e.g. 1.5).</summary>
        public static double GetColumnForDisplay(SkillTreeDisplayModel model, int allIndex) =>
            GetLayout(model).ColPos[allIndex];

        // ─────────────────────────────────────────────────────────────
        // Content order (tier bands) — SkillTreePrerequisites sequences branches from this
        // ─────────────────────────────────────────────────────────────

        public static int GetMaxTier(IReadOnlyList<SkillTreeNodeDefinition> nodes) =>
            nodes == null || nodes.Count == 0 ? 0 : nodes.Max(n => n.Tier);

        /// <summary>
        /// Tier bands, highest tiers toward y=0, roots toward larger Y. Same branch+tier siblings stack downward
        /// within the band (alphabetical by name). <see cref="SkillTreePrerequisites"/> reads this order to sequence
        /// each branch, so keep it stable; the box layout follows the same order.
        /// </summary>
        public static ContentLayout ComputeContentLayout(IReadOnlyList<SkillTreeNodeDefinition> nodes)
        {
            var empty = new ContentLayout(0, new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
                new Dictionary<int, (int top, int height)>());
            if (nodes == null || nodes.Count == 0)
                return empty;

            var branchOrder = BuildBranchOrder(nodes);
            int centerCol = Math.Max(0, branchOrder.Count / 2);
            int maxTier = GetMaxTier(nodes);
            var groups = GroupByCell(nodes, branchOrder, centerCol);

            int[] stackDepth = new int[maxTier + 1];
            foreach (var kv in groups)
                stackDepth[kv.Key.tier] = Math.Max(stackDepth[kv.Key.tier], kv.Value.Count);

            var bands = new Dictionary<int, (int top, int height)>();
            int y = 0;
            for (int t = maxTier; t >= 0; t--)
            {
                int h = Math.Max(1, stackDepth[t]) * NodeHeight;
                bands[t] = (y, h);
                y += h;
            }

            var tops = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in groups)
            {
                int bandTop = bands[kv.Key.tier].top;
                for (int i = 0; i < kv.Value.Count; i++)
                    tops[kv.Value[i].Id] = bandTop + i * NodeHeight;
            }

            return new ContentLayout(y, tops, bands);
        }

        private static Dictionary<(int col, int tier), List<SkillTreeNodeDefinition>> GroupByCell(
            IReadOnlyList<SkillTreeNodeDefinition> nodes,
            IReadOnlyList<string> branchOrder,
            int centerCol)
        {
            var groups = new Dictionary<(int col, int tier), List<SkillTreeNodeDefinition>>();
            foreach (var node in nodes)
            {
                int col = ResolveColumn(node, branchOrder, centerCol);
                var key = (col, node.Tier);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<SkillTreeNodeDefinition>();
                    groups[key] = list;
                }
                list.Add(node);
            }
            foreach (var list in groups.Values)
                list.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return groups;
        }

        // ─────────────────────────────────────────────────────────────
        // Scrolling
        // ─────────────────────────────────────────────────────────────

        /// <summary>Row-precise so wheel and drag move the tree smoothly; 0 is the canopy, max is the roots.</summary>
        public static int NormalizeScrollOffset(int scrollOffset, int contentHeight, int viewportHeight)
        {
            int max = Math.Max(0, contentHeight - viewportHeight);
            return Math.Clamp(scrollOffset, 0, max);
        }

        /// <summary>Scroll just far enough to show the box, keeping its connector row in view too.</summary>
        public static int EnsureNodeVisible(int scrollOffset, int nodeTop, int nodeBottom, int viewportHeight)
        {
            if (nodeTop - 1 < scrollOffset)
                return Math.Max(0, nodeTop - 1);
            if (nodeBottom + 1 > scrollOffset + viewportHeight)
                return Math.Max(0, nodeBottom + 1 - viewportHeight);
            return scrollOffset;
        }

        // ─────────────────────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────────────────────

        public static IReadOnlyList<SkillTreeNodeDefinition> OrderNodes(IEnumerable<SkillTreeNodeDefinition> source) =>
            SkillTreeService.OrderNodes(source);

        public static List<string> BuildBranchOrder(IReadOnlyList<SkillTreeNodeDefinition> nodes)
        {
            var order = new List<string>();
            foreach (var n in nodes.OrderBy(n => n.Tier))
            {
                if (IsCenterBranch(n.Branch))
                    continue;
                if (!order.Any(b => string.Equals(b, n.Branch, StringComparison.OrdinalIgnoreCase)))
                    order.Add(n.Branch);
            }
            if (order.Count == 0)
                order.Add("Core");
            return order;
        }

        private static bool IsCenterBranch(string? branch) =>
            string.Equals(branch, "Core", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(branch, "Confluence", StringComparison.OrdinalIgnoreCase);

        public static int ResolveColumn(SkillTreeNodeDefinition node, IReadOnlyList<string> branchOrder, int centerCol)
        {
            if (IsCenterBranch(node.Branch))
                return centerCol;
            for (int i = 0; i < branchOrder.Count; i++)
            {
                if (string.Equals(branchOrder[i], node.Branch, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return centerCol;
        }

        /// <summary>Screen columns for the box layout.</summary>
        private sealed class Geometry
        {
            public BoxLayout Layout { get; }
            public int TreeLeft { get; }
            public int RailX { get; }
            public int BoxW { get; }

            public double PadX { get; }
            public double PadY { get; }

            public Geometry(BoxLayout layout, int treeLeft, int railX, int boxW, double padX, double padY)
            {
                PadX = padX;
                PadY = padY;
                Layout = layout;
                TreeLeft = treeLeft;
                RailX = railX;
                BoxW = boxW;
            }

            public int LaneX(double colPos) => TreeLeft + (int)Math.Round(colPos * (BoxW + LaneGap));
            public int X(int allIndex) => LaneX(Layout.ColPos[allIndex]);
            public double CenterX(int allIndex) => X(allIndex) + BoxW / 2.0;
            public double Left(int allIndex) => X(allIndex) - PadX;
            public double Right(int allIndex) => X(allIndex) + BoxW + PadX;
            public double TopEdge(int allIndex) => Layout.Top[allIndex] - PadY;
            public double BottomEdge(int allIndex) => Layout.Top[allIndex] + NodeHeight + PadY;
        }

        private readonly struct Viewport
        {
            public int Top { get; }
            public int Bottom { get; }
            public int Scroll { get; }

            public Viewport(int top, int bottom, int scroll)
            {
                Top = top;
                Bottom = bottom;
                Scroll = scroll;
            }

            public int ToScreen(int contentRow) => Top + contentRow - Scroll;
            public bool Contains(int screenRow) => screenRow >= Top && screenRow < Bottom;
        }

        /// <summary>Tier point gates for the viewed tree and how many points the player has toward them.</summary>
        private sealed class DepthInfo
        {
            private readonly bool hybrid;
            public int Points { get; }
            public int? NextTier { get; }

            private DepthInfo(bool hybrid, int points, int maxTier)
            {
                this.hybrid = hybrid;
                Points = points;
                for (int t = 1; t <= maxTier; t++)
                {
                    if (Gate(t) > points)
                    {
                        NextTier = t;
                        break;
                    }
                }
            }

            public int Gate(int tier) => hybrid ? HybridTrees.TierGate(tier) : SkillTreesConfig.TierPointGate(tier);
            public bool IsOpen(int tier) => tier <= 0 || Points >= Gate(tier);

            public static DepthInfo For(CharacterProgression progression, SkillTreeDefinition tree, WeaponType path)
            {
                int maxTier = tree.Nodes?.Count > 0 ? tree.Nodes.Max(n => n.Tier) : 0;
                if (HybridTrees.ForTree(tree) is HybridInfo h)
                    return new DepthInfo(true, HybridTrees.LowerParentPoints(progression, h), maxTier);
                return new DepthInfo(false, progression.GetClassPoints(path), maxTier);
            }
        }

        /// <summary>Precomputed content-space tops for each node id, plus each tier's band.</summary>
        public sealed class ContentLayout
        {
            public int ContentHeight { get; }
            public IReadOnlyDictionary<string, int> Tops { get; }
            public IReadOnlyDictionary<int, (int top, int height)> Bands { get; }

            public ContentLayout(int contentHeight, IReadOnlyDictionary<string, int> tops, IReadOnlyDictionary<int, (int top, int height)> bands)
            {
                ContentHeight = contentHeight;
                Tops = tops;
                Bands = bands;
            }
        }
    }
}
