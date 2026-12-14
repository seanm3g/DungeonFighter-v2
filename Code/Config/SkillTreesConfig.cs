using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using RPGGame.Data;

namespace RPGGame
{
    public enum SkillNodeType
    {
        Action,
        Passive,
        Mastery,
        Rule
    }

    public sealed class SkillTreeNodeDefinition
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("branch")]
        public string Branch { get; set; } = "";

        [JsonPropertyName("tier")]
        public int Tier { get; set; }

        /// <summary>
        /// Grid slot on its row (0 = leftmost; 2026-12-14). When every node of a tree has one, the skill tree screen
        /// draws the tree as rows (one per tier, bottom row first) with fixed columns, so a row can leave gaps.
        /// Display only: unlock order still comes from tiers.
        /// </summary>
        [JsonPropertyName("column")]
        public int? Column { get; set; }

        [JsonPropertyName("type")]
        public string Type { get; set; } = "Passive";

        [JsonPropertyName("cost")]
        public int Cost { get; set; }

        /// <summary>Maximum purchasable ranks (each rank costs <see cref="Cost"/> again). Defaults to 1.</summary>
        [JsonPropertyName("maxRank")]
        public int MaxRank { get; set; } = 1;

        [JsonPropertyName("requires")]
        public List<string> Requires { get; set; } = new();

        /// <summary>
        /// Either-or choices (2026-11-16): node ids this node shuts out. Learning either side of a pair locks the other
        /// (checked both ways), so a branch walk is a series of picks instead of one fixed chain.
        /// </summary>
        [JsonPropertyName("excludes")]
        public List<string> Excludes { get; set; } = new();

        [JsonPropertyName("effect")]
        public string Effect { get; set; } = "";

        [JsonPropertyName("payoff")]
        public string Payoff { get; set; } = "";

        [JsonPropertyName("unlockActionName")]
        public string? UnlockActionName { get; set; }

        /// <summary>Custom runtime handler id for SkillEffectRouter.</summary>
        [JsonPropertyName("customEffectId")]
        public string? CustomEffectId { get; set; }

        /// <summary>Magnitude scale for the custom effect: its per-rank amount x this (1 = as written in <see cref="Effect"/>).</summary>
        [JsonPropertyName("power")]
        public double Power { get; set; } = 1.0;

        /// <summary>
        /// <see cref="Effect"/> for display: each <c>{n}</c> token is the base amount, shown as n × <see cref="Power"/>
        /// (e.g. "+{8}% damage" at power 0.0625 → "+0.5% damage"), so text stays correct when power is tuned.
        /// </summary>
        [JsonIgnore]
        public string DisplayEffect => RPGGame.UI.RuleText.Plain(Effect, Power);

        public static string FormatEffect(string? effect, double power) =>
            System.Text.RegularExpressions.Regex.Replace(effect ?? "", @"\{(-?\d+(?:\.\d+)?)\}", m =>
            {
                double value = double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * power;
                return Math.Round(value, Math.Abs(value) >= 10 ? 0 : Math.Abs(value) >= 1 ? 1 : 2)
                    .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            });

        /// <summary>Flat DAMAGE_MOD applied per learned rank on hit (pack/sink nodes).</summary>
        [JsonPropertyName("damageModPerRank")]
        public int DamageModPerRank { get; set; }

        /// <summary>Cross-wire rule (<c>ONCASH:RAGE -> ADD CRISIS 50%</c>) active while learned; see <see cref="CrossWires"/>.</summary>
        [JsonPropertyName("crossWire")]
        public string CrossWire { get; set; } = "";

        /// <summary>
        /// false = <see cref="CrossWire"/> amounts stay as written at every rank (2026-12-11, TEST_Barbarian_v1): the
        /// node writes one line per rank gated by <c>IF RANK:id...</c>, for ranks that do not scale evenly (5 / 4 / 3).
        /// </summary>
        [JsonPropertyName("scaleByRank")]
        public bool ScaleByRank { get; set; } = true;

        /// <summary>A coded effect's amount at rank 1, 2, 3, ... (deeper ranks use the last value); read by <see cref="SkillRanks.RankValue"/>.</summary>
        [JsonPropertyName("rankValues")]
        public List<double> RankValues { get; set; } = new();

        /// <summary>Persistence capstone: stores carried into the next fight (<c>hero:streak,focus</c>; see <see cref="Persistence"/>).</summary>
        [JsonPropertyName("persist")]
        public string Persist { get; set; } = "";

        /// <summary>HP healed on hit per learned rank (pack/sink nodes).</summary>
        [JsonPropertyName("healOnHitPerRank")]
        public int HealOnHitPerRank { get; set; }

        /// <summary>Costs no skill point. Overrides <see cref="Cost"/>. Class trees no longer use it: every unlock is paid.</summary>
        [JsonPropertyName("free")]
        public bool Free { get; set; }

        /// <summary>
        /// Weapon or class keys (e.g. Sword, Warrior) that may see this node on the hybrid side rail
        /// when this node's tree is the secondary path. Empty = primary-tree only.
        /// </summary>
        [JsonPropertyName("sharedWith")]
        public List<string> SharedWith { get; set; } = new();

        [JsonIgnore]
        public SkillNodeType ParsedType =>
            Enum.TryParse<SkillNodeType>(Type, ignoreCase: true, out var t) ? t : SkillNodeType.Passive;

        [JsonIgnore]
        public IReadOnlyList<WeaponType> SharedWithWeapons { get; internal set; } = Array.Empty<WeaponType>();

        public bool IsSharedWith(WeaponType path) =>
            SharedWithWeapons.Count > 0 && SharedWithWeapons.Any(w => w == path);
    }

    public sealed class SkillTreeDefinition
    {
        [JsonPropertyName("classKey")]
        public string ClassKey { get; set; } = "";

        [JsonPropertyName("title")]
        public string Title { get; set; } = "";

        [JsonPropertyName("weapon")]
        public string Weapon { get; set; } = "";

        [JsonPropertyName("stat")]
        public string Stat { get; set; } = "";

        [JsonPropertyName("identity")]
        public string Identity { get; set; } = "";

        [JsonPropertyName("nodes")]
        public List<SkillTreeNodeDefinition> Nodes { get; set; } = new();

        /// <summary>Hybrid trees only: the two parent class keys (see <see cref="HybridTrees"/>).</summary>
        [JsonPropertyName("parents")]
        public List<string> Parents { get; set; } = new();

        public WeaponType? ResolveWeaponType(ClassPresentationConfig? presentation = null)
        {
            presentation ??= GameConfiguration.Instance.ClassPresentation.EnsureNormalized();
            if (ClassActionsUnlockConfig.TryResolveClassKeyToWeaponType(ClassKey, presentation, out var wt))
                return wt;
            if (ClassActionsUnlockConfig.TryResolveClassKeyToWeaponType(Weapon, presentation, out wt))
                return wt;
            return null;
        }
    }

    public sealed class SkillTreesConfig
    {
        private static readonly JsonSerializerOptions JsonRead = new()
        {
            PropertyNameCaseInsensitive = true
        };

        /// <summary>Tier index → default Skill Point cost when a node omits/zeros cost (roots stay 0; deeper tiers use the last value).</summary>
        public static readonly int[] TierCosts = { 0, 1, 1, 1, 1, 1, 1, 1, 1, 1 };

        /// <summary>
        /// Class points earned (in the owning class) needed before a tier opens. Index = tier; deeper tiers use the last value.
        /// Class trees open with a single-file trunk on the Core lane (tiers 1..10), gated only by its own order;
        /// the branches above it keep their old gates, floored at the trunk's 10 points.
        /// </summary>
        public static readonly int[] TierPointGates =
        {
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            10, 10, 10, 10, 18, 28, 40, 55, 70
        };

        /// <summary>Deepest tier a node may sit on (last entry of <see cref="TierPointGates"/>).</summary>
        public static int MaxTier => TierPointGates.Length - 1;

        public static int TierPointGate(int tier)
        {
            if (tier <= 0)
                return 0;
            // A tree file may set its own gates (minimal mode 2026-12-07: tiers 1 / 2 / 3 at 1 / 5 / 10 class points).
            int[] gates = GameConfiguration.Instance?.SkillTrees?.TierPointGatesOverride is { Count: > 0 } custom
                ? custom.ToArray()
                : TierPointGates;
            return gates[Math.Min(tier, gates.Length - 1)];
        }

        /// <summary>Optional <c>tierPointGates</c> in SkillTrees.json: class points needed per tier (index = tier).</summary>
        [JsonPropertyName("tierPointGates")]
        public List<int>? TierPointGatesOverride { get; set; }

        [JsonPropertyName("trees")]
        public List<SkillTreeDefinition> Trees { get; set; } = new();

        private Dictionary<string, SkillTreeNodeDefinition>? _nodesById;
        private Dictionary<WeaponType, SkillTreeDefinition>? _treesByWeapon;

        public static SkillTreesConfig CreateEmpty() => new();

        public static SkillTreesConfig? TryLoadFromGameDataFile(string? fileName = null)
        {
            // An active card set may bring its own trees (CardSets/<id>/SkillTrees.json, the ground-up set 2026-11-29).
            string? path = fileName == null ? RPGGame.Data.CardSet.FilePath(GameConstants.SkillTreesJson) : null;
            fileName ??= GameConstants.SkillTreesJson;
            path ??= JsonLoader.FindGameDataFile(fileName);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            try
            {
                string json = File.ReadAllText(path);
                var cfg = JsonSerializer.Deserialize<SkillTreesConfig>(json, JsonRead);
                return cfg?.Normalize();
            }
            catch
            {
                return null;
            }
        }

        public SkillTreesConfig Normalize()
        {
            Trees ??= new List<SkillTreeDefinition>();
            foreach (var tree in Trees)
            {
                tree.ClassKey = (tree.ClassKey ?? "").Trim();
                tree.Title = (tree.Title ?? "").Trim();
                tree.Weapon = (tree.Weapon ?? "").Trim();
                tree.Stat = (tree.Stat ?? "").Trim();
                tree.Identity = (tree.Identity ?? "").Trim();
                tree.Nodes ??= new List<SkillTreeNodeDefinition>();
                foreach (var node in tree.Nodes)
                {
                    node.Id = (node.Id ?? "").Trim();
                    node.Name = (node.Name ?? "").Trim();
                    node.Branch = (node.Branch ?? "").Trim();
                    node.Type = string.IsNullOrWhiteSpace(node.Type) ? "Passive" : node.Type.Trim();
                    node.Effect = node.Effect ?? "";
                    node.Payoff = node.Payoff ?? "";
                    node.Requires ??= new List<string>();
                    node.Requires = node.Requires
                        .Where(r => !string.IsNullOrWhiteSpace(r))
                        .Select(r => r.Trim())
                        .ToList();
                    node.SharedWith ??= new List<string>();
                    node.SharedWith = node.SharedWith
                        .Where(s => !string.IsNullOrWhiteSpace(s))
                        .Select(s => s.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                    node.SharedWithWeapons = ResolveSharedWithWeapons(node.SharedWith);
                    node.Tier = Math.Clamp(node.Tier, 0, MaxTier);
                    if (node.MaxRank <= 0)
                        node.MaxRank = 1;
                    if (node.DamageModPerRank < 0)
                        node.DamageModPerRank = 0;
                    if (node.HealOnHitPerRank < 0)
                        node.HealOnHitPerRank = 0;
                    if (!string.IsNullOrWhiteSpace(node.UnlockActionName))
                        node.UnlockActionName = node.UnlockActionName.Trim();
                    if (!string.IsNullOrWhiteSpace(node.CustomEffectId))
                        node.CustomEffectId = node.CustomEffectId.Trim();
                    else
                        node.CustomEffectId = node.Id;
                }

                PromoteLevelOneAsRoot(tree);

                foreach (var node in tree.Nodes)
                {
                    if (node.Cost <= 0 && node.Tier >= 0 && node.Tier < TierCosts.Length)
                        node.Cost = TierCosts[node.Tier];

                    // Action unlocks are always a single 1-SP purchase.
                    if (node.ParsedType == SkillNodeType.Action && node.Cost > 0)
                    {
                        node.Cost = 1;
                        node.MaxRank = 1;
                    }

                    if (node.Free)
                        node.Cost = 0;
                }
            }

            _nodesById = null;
            _treesByWeapon = null;
            return this;
        }

        /// <summary>
        /// Class Upgrades sheet often lists "Level 1 - {Class}" as a T1 node under the identity root.
        /// In-game that node is the free Core root so material tags are the first most basic skill.
        /// </summary>
        internal static void PromoteLevelOneAsRoot(SkillTreeDefinition tree)
        {
            if (tree?.Nodes == null || tree.Nodes.Count == 0)
                return;

            SkillTreeNodeDefinition? level1 = null;
            if (!string.IsNullOrWhiteSpace(tree.ClassKey))
            {
                string want = "Level 1 - " + tree.ClassKey.Trim();
                level1 = tree.Nodes.FirstOrDefault(n =>
                    n.Name.Equals(want, StringComparison.OrdinalIgnoreCase));
            }
            level1 ??= tree.Nodes.FirstOrDefault(n =>
                n.Name.StartsWith("Level 1 -", StringComparison.OrdinalIgnoreCase));
            if (level1 == null || string.IsNullOrWhiteSpace(level1.Id))
                return;

            // A paid Core root (the class stat action, e.g. Might) is the designed first unlock — keep it.
            if (tree.Nodes.Any(n => n.Tier == 0 && n.Cost > 0 && n.Requires.Count == 0
                    && !ReferenceEquals(n, level1)
                    && string.Equals(n.Branch, "Core", StringComparison.OrdinalIgnoreCase)))
                return;

            // Already the free Core root — leave graph alone (avoids re-promoting after save/load).
            if (level1.Tier == 0
                && level1.Requires.Count == 0
                && string.Equals(level1.Branch, "Core", StringComparison.OrdinalIgnoreCase))
                return;

            string level1Id = level1.Id;
            var formerRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string req in level1.Requires)
                formerRoots.Add(req);
            foreach (var n in tree.Nodes)
            {
                if (n.Tier == 0
                    && string.Equals(n.Branch, "Core", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(n.Id, level1Id, StringComparison.OrdinalIgnoreCase))
                    formerRoots.Add(n.Id);
            }

            level1.Tier = 0;
            level1.Cost = 0;
            level1.Requires = new List<string>();
            level1.Branch = "Core";

            foreach (var node in tree.Nodes)
            {
                if (string.Equals(node.Id, level1Id, StringComparison.OrdinalIgnoreCase))
                    continue;

                bool isFormerRoot = formerRoots.Contains(node.Id);
                bool isRite = string.Equals(node.Branch, "Rite", StringComparison.OrdinalIgnoreCase);

                if (isFormerRoot)
                {
                    if (node.Tier <= 0)
                        node.Tier = 1;
                    node.Requires = new List<string> { level1Id };
                    if (node.Cost <= 0)
                        node.Cost = TierCosts[Math.Clamp(node.Tier, 0, TierCosts.Length - 1)];
                    continue;
                }

                if (isRite && node.Tier == 0 && node.Requires.Count == 0)
                {
                    node.Requires = new List<string> { level1Id };
                    continue;
                }

                if (node.Requires.Count == 0)
                    continue;

                var remapped = new List<string>();
                foreach (string req in node.Requires)
                {
                    string next = formerRoots.Contains(req) ? level1Id : req;
                    if (!remapped.Any(r => string.Equals(r, next, StringComparison.OrdinalIgnoreCase))
                        && !string.Equals(next, node.Id, StringComparison.OrdinalIgnoreCase))
                        remapped.Add(next);
                }
                node.Requires = remapped;
            }
        }

        [JsonIgnore]
        public IReadOnlyDictionary<string, SkillTreeNodeDefinition> NodesById
        {
            get
            {
                if (_nodesById != null) return _nodesById;
                var map = new Dictionary<string, SkillTreeNodeDefinition>(StringComparer.OrdinalIgnoreCase);
                foreach (var tree in Trees)
                {
                    foreach (var node in tree.Nodes)
                    {
                        if (!string.IsNullOrWhiteSpace(node.Id))
                            map[node.Id] = node;
                    }
                }
                _nodesById = map;
                return map;
            }
        }

        public SkillTreeDefinition? GetTreeForWeapon(WeaponType weaponType)
        {
            if (_treesByWeapon == null)
            {
                var map = new Dictionary<WeaponType, SkillTreeDefinition>();
                var pres = GameConfiguration.Instance.ClassPresentation.EnsureNormalized();
                foreach (var tree in Trees)
                {
                    var wt = tree.ResolveWeaponType(pres);
                    if (wt != null)
                        map[wt.Value] = tree;
                }
                _treesByWeapon = map;
            }
            return _treesByWeapon.TryGetValue(weaponType, out var t) ? t : null;
        }

        public SkillTreeNodeDefinition? GetNode(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId)) return null;
            return NodesById.TryGetValue(nodeId, out var n) ? n : null;
        }

        public string? GetRootNodeId(WeaponType weaponType)
        {
            var tree = GetTreeForWeapon(weaponType);
            if (tree == null) return null;

            var level1 = tree.Nodes.FirstOrDefault(n =>
                n.Tier == 0
                && n.Name.StartsWith("Level 1 -", StringComparison.OrdinalIgnoreCase));
            if (level1 != null)
                return level1.Id;

            var core = tree.Nodes.FirstOrDefault(n =>
                n.Tier == 0
                && string.Equals(n.Branch, "Core", StringComparison.OrdinalIgnoreCase));
            if (core != null)
                return core.Id;

            return tree.Nodes.FirstOrDefault(n => n.Tier == 0)?.Id;
        }

        public IEnumerable<string> AllUnlockActionNames()
        {
            return Trees
                .SelectMany(t => t.Nodes)
                .Select(n => n.UnlockActionName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)!;
        }

        /// <summary>Spent Skill Points for ranks on <paramref name="path"/> (cost × rank per node).</summary>
        public int GetSpentSkillPoints(IReadOnlyDictionary<string, int>? learnedRanks, WeaponType path)
        {
            if (learnedRanks == null || learnedRanks.Count == 0) return 0;
            int spent = 0;
            var tree = GetTreeForWeapon(path);
            if (tree != null)
            {
                foreach (var node in tree.Nodes)
                {
                    if (!learnedRanks.TryGetValue(node.Id, out int rank) || rank <= 0)
                        continue;
                    spent += Math.Max(0, node.Cost) * rank;
                }
            }
            // Hybrid trees: each parent pays half of the hybrid tree's spend.
            foreach (var hybridTree in Trees)
            {
                var h = HybridTrees.ForTree(hybridTree);
                if (h != null && h.Has(path))
                    spent += HybridTrees.SpentFromParent(learnedRanks, hybridTree, path);
            }
            return spent;
        }

        /// <summary>Resolve sheet/JSON sharedWith tokens to weapon paths (Sword, Warrior, etc.).</summary>
        internal static IReadOnlyList<WeaponType> ResolveSharedWithWeapons(IEnumerable<string>? tokens)
        {
            if (tokens == null)
                return Array.Empty<WeaponType>();

            var presentation = GameConfiguration.Instance.ClassPresentation.EnsureNormalized();
            var list = new List<WeaponType>();
            foreach (string raw in tokens)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                string token = raw.Trim();
                if (ClassActionsUnlockConfig.TryResolveClassKeyToWeaponType(token, presentation, out var wt)
                    && !list.Contains(wt))
                {
                    list.Add(wt);
                    continue;
                }
                if (Enum.TryParse<WeaponType>(token, ignoreCase: true, out var parsed)
                    && !list.Contains(parsed))
                {
                    list.Add(parsed);
                }
            }
            return list;
        }
    }
}
