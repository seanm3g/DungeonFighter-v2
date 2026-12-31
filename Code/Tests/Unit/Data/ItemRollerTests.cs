using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data.ItemGeneration;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit.Data
{
    /// <summary>
    /// Item roller (Documentation/ITEM_GENERATION_REDESIGN_2026-11-14.md): item level, rarity line counts, tier gates
    /// (item level, rarity: commons own the highest tiers), re-routing, roll-ups, implicits, defense / damage scaling,
    /// request constraints (trade-up, new-game armor) and determinism.
    /// </summary>
    public static class ItemRollerTests
    {
        private static int _testsRun;
        private static int _testsPassed;
        private static int _testsFailed;

        private static LootDataCache _cache = null!;

        public static void RunAllTests()
        {
            using var lines = new AffixSlotSwitch(null); // the weighted lines; TestAffixSlots turns the table on
            Console.WriteLine("=== ItemRoller Tests ===\n");
            _testsRun = 0;
            _testsPassed = 0;
            _testsFailed = 0;
            _cache = LootDataCache.Load();
            using var modifiersOn = new RPGGame.Tests.Unit.BaseModifierSwitch(true);

            TestBaseModifiersOff();
            TestSameSeedSameItem();
            TestItemLevelIsLootLevel();
            TestLineCountsFollowRarity();
            TestTierGatesItemLevelAndRarity();
            TestCommonsOwnTheHighestTiers();
            TestCommonsRollCommonOnlyTiers();
            TestNoDuplicateFamilies();
            TestPoolWeightsPickLines();
            TestRollUpsCanLiftTiersPastItemLevel();
            TestForcedRarityHolds();
            TestTradeUpConstraints();
            TestNewGameBonusIsArmor();
            TestDefenseIsRolledOnce();
            TestWeaponDamageIsFixedToTheBase();
            TestImplicitScalesWithItemLevel();
            TestCombatImplicitShowsInTooltip();
            TestModifierKeywordNotation();
            TestModifierRulesChangeOtherActions();
            TestCatalogModifiersGrowWithTier();
            TestRarityRollUpKeepsDropRarity();
            TestCommonsHaveOneOrTwoLines();
            TestCommonsRollNoMechanicLines();
            TestLoadedCommonLosesMechanicPrefix();
            TestEveryTierHasItsOwnName();
            TestNameComposition();
            TestWoodAndClothDrop();
            TestMaterialPoolCrossWiresParse();
            TestSuffixesNeverRepeatPrefixes();
            TestHybridsRollBothParts();
            using (new AnimalAffixSwitch(false))
                TestAnimalPackDoubles();
            TestAnimalsBoostStatLines();
            TestAnimalsRollAfterLines();
            TestAffixSlots();
            TestMaterialStatsOff();
            var suffixKinds = GameConfiguration.Instance.LootSystem.ItemGeneration.SuffixKinds;
            using (new AnimalAffixSwitch(false))
            {
                // Default kinds: a patch with animal boosts drops the animal suffix kind.
                GameConfiguration.Instance.LootSystem.ItemGeneration.SuffixKinds = ItemGenerationConfig.DefaultSuffixKinds();
                try { TestSuffixKindsFollowRarity(); }
                finally { GameConfiguration.Instance.LootSystem.ItemGeneration.SuffixKinds = suffixKinds; }
            }
            TestWeaponsLeanToClassMaterials();
            TestActionsComeFromGearPool();
            TestRarerActionsWeighLess();
            TestOffClassArmorMaterialPool();
            TestEveryModFamilyClimbsTheAnimalLadder();
            TestMaterialBoundFamiliesStayOnTheirMaterial();
            TestMaterialLeansItsOwnRules();
            TestTierWindowDropsLowTiers();
            TestWeaponsLeanToTheirClassLines();
            TestDungeonIdentityFeedsAffinity();
            RarityLevelWeightsTests.RunAll(ref _testsRun, ref _testsPassed, ref _testsFailed);

            TestBase.PrintSummary("ItemRoller Tests", _testsRun, _testsPassed, _testsFailed);
        }

        private static ItemRoller Roller() => new ItemRoller(_cache);

        private static IEnumerable<(Item Item, ItemRollSpec Spec)> Roll(ItemRollRequest template, int count, int seed0 = 1000)
        {
            var roller = Roller();
            for (int i = 0; i < count; i++)
            {
                var req = new ItemRollRequest
                {
                    DungeonLevel = template.DungeonLevel,
                    ItemLevel = template.ItemLevel,
                    Weapon = template.Weapon,
                    Slot = template.Slot,
                    Tier = template.Tier,
                    Rarity = template.Rarity,
                    AllowRollUps = template.AllowRollUps,
                    Seed = seed0 + i
                };
                var item = roller.Roll(req, null, out var spec);
                if (item != null)
                    yield return (item, spec);
            }
        }

        private static ItemModTier? TierOf(ItemRollLine line)
        {
            if (line.Pool == ModPools.Action)
                return null;
            var family = _cache.ItemMods.Find(line.Family);
            return family != null && line.Tier >= 1 && line.Tier <= family.Tiers.Count ? family.Tiers[line.Tier - 1] : null;
        }

        private static void TestSameSeedSameItem()
        {
            var a = Roller().Roll(new ItemRollRequest { DungeonLevel = 22, Seed = 77 }, null, out var sa);
            var b = Roller().Roll(new ItemRollRequest { DungeonLevel = 22, Seed = 77 }, null, out var sb);
            TestBase.AssertNotNull(a, "an item rolls", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(a?.Name, b?.Name, "same seed, same name", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(string.Join("|", sa.Lines), string.Join("|", sb.Lines), "same seed, same lines", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestItemLevelIsLootLevel()
        {
            var item = Roller().Roll(new ItemRollRequest { DungeonLevel = 50, AllowRollUps = false, Seed = 1 }, null, out var spec);
            TestBase.AssertEqual(50, spec.LootLevel, "loot level = dungeon level", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(50, item?.Level ?? 0, "item level = loot level (no ±1 roll)", ref _testsRun, ref _testsPassed, ref _testsFailed);

            // The hero's level plays no part (user 2026-12-30), whether under or over the dungeon.
            foreach (int heroLevel in new[] { 1, 90 })
            {
                var hero = new Character("Loot Tester", heroLevel);
                Roller().Roll(new ItemRollRequest { Hero = hero, DungeonLevel = 20, AllowRollUps = false, Seed = 1 }, null, out var s);
                TestBase.AssertEqual(20, s.ItemLevel, $"a level {heroLevel} hero gets level 20 items in a level 20 dungeon", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }

            var levels = Roll(new ItemRollRequest { DungeonLevel = 20 }, 1000).Select(r => r.Spec.ItemLevel).ToList();
            TestBase.AssertTrue(levels.All(l => l >= 20 && l <= 25) && levels.Any(l => l > 20) && levels.Count(l => l == 20) > 800,
                "the lucky roll-up still adds levels to some drops", ref _testsRun, ref _testsPassed, ref _testsFailed);

            Roller().Roll(new ItemRollRequest { DungeonLevel = 0, AllowRollUps = false, Seed = 1 }, null, out var low);
            TestBase.AssertEqual(1, low.ItemLevel, "item level clamps at 1", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestLineCountsFollowRarity()
        {
            foreach (var rarity in _cache.RarityData)
            {
                bool ok = true;
                string detail = "";
                foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = rarity.Name, AllowRollUps = false }, 150))
                {
                    int lines = spec.Lines.Count;
                    int cap = Math.Max(rarity.MaxLines, rarity.MinLines) + Math.Max(0, item.MinGeneratedActionBonuses);
                    bool hasAction = spec.Lines.Any(l => l.Pool == ModPools.Action);
                    // Rebuild 2.1 (D5.6): actions start at Uncommon; a Common has none.
                    bool common = string.Equals(rarity.Name, "Common", StringComparison.OrdinalIgnoreCase);
                    // A bare Common (BareCommonChance, 2026-11-30) has no lines at all.
                    bool bare = common && lines == 0;
                    if ((!bare && lines < rarity.MinLines) || lines > cap || hasAction == common)
                    {
                        ok = false;
                        detail = $"{item.Name}: {lines} lines, min {rarity.MinLines}, cap {cap}, action {hasAction}";
                        break;
                    }
                }
                TestBase.AssertTrue(ok, $"{rarity.Name}: min ≤ lines ≤ max, an action from Uncommon up (none on a Common) {detail}", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        private static void TestTierGatesItemLevelAndRarity()
        {
            bool levelOk = true, rarityOk = true;
            foreach (string rarity in new[] { "Common", "Rare", "Legendary" })
            {
                foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 18, Rarity = rarity, AllowRollUps = false }, 200))
                {
                    foreach (var line in spec.Lines)
                    {
                        var tier = TierOf(line);
                        if (tier == null)
                            continue;
                        if (tier.LevelFor(spec.Slot) > 18)
                            levelOk = false;
                        if (!tier.AllowsRarity(RarityOrder.IndexOf(rarity)))
                            rarityOk = false;
                    }
                }
            }
            TestBase.AssertTrue(levelOk, "no line above the item level (roll-ups off)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(rarityOk, "no line above its tier's rarity requirement", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>Data rule from the 11-14 design: at every item level a common can reach the highest value of any stat.</summary>
        private static void TestCommonsOwnTheHighestTiers()
        {
            var failures = new List<string>();
            foreach (var family in _cache.ItemMods.InPool(ModPools.Stat))
            {
                foreach (int level in new[] { 1, 25, 60, 100 })
                {
                    double Best(int rarityIndex) => family.Tiers
                        .Where(t => t.Level <= level && t.AllowsRarity(rarityIndex))
                        .Select(t => t.Max).DefaultIfEmpty(0).Max();
                    double common = Best(0);
                    for (int r = 1; r < RarityOrder.Names.Length; r++)
                        if (Best(r) > common)
                            failures.Add($"{family.Family} L{level}: {RarityOrder.Names[r]} {Best(r)} > Common {common}");
                }
            }
            TestBase.AssertTrue(failures.Count == 0, "commons have the highest possible stat values " + string.Join("; ", failures.Take(3)),
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestCommonsRollCommonOnlyTiers()
        {
            int commonOnly = 0;
            foreach (var (_, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = "Common", AllowRollUps = false }, 1500))
                commonOnly += spec.Lines.Count(l => TierOf(l)?.MaxRarity == "Common");
            TestBase.AssertTrue(commonOnly > 0, $"commons roll common-only tiers ({commonOnly} lines in 1500 items)", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestNoDuplicateFamilies()
        {
            bool ok = true;
            foreach (var (_, spec) in Roll(new ItemRollRequest { ItemLevel = 80, Rarity = "Mythic" }, 300))
            {
                var fams = spec.Lines.Where(l => l.Pool != ModPools.Action).Select(l => l.Family).ToList();
                if (fams.Count != fams.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                    ok = false;
                var actions = spec.Lines.Where(l => l.Pool == ModPools.Action).Select(l => l.Family).ToList();
                if (actions.Count != actions.Distinct(StringComparer.OrdinalIgnoreCase).Count())
                    ok = false;
            }
            TestBase.AssertTrue(ok, "no family or action twice on one item", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestPoolWeightsPickLines()
        {
            // Item level 1: pools with nothing eligible are skipped, so the item still gets its lines.
            bool mechanicAtL1 = _cache.ItemMods.InPool(ModPools.Mechanic).Any(f => f.Tiers.Any(t => t.Level <= 1));
            int short1 = 0, mechanic1 = 0;
            foreach (var (_, spec) in Roll(new ItemRollRequest { ItemLevel = 1, Rarity = "Epic", AllowRollUps = false }, 200))
            {
                if (spec.Lines.Count < 5)
                    short1++;
                mechanic1 += spec.Lines.Count(l => l.Pool == ModPools.Mechanic);
            }
            TestBase.AssertTrue(short1 == 0 && (mechanicAtL1 || mechanic1 == 0),
                $"empty pools are skipped at L1 (short {short1}, mechanic {mechanic1})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            // The weights are the dial: only material weight → every weighted line is a material line while one is left.
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            var saved = cfg.PoolWeights;
            try
            {
                cfg.PoolWeights = new Dictionary<string, double> { ["material"] = 1, ["stat"] = 0, ["mechanic"] = 0, ["action"] = 0 };
                int material = 0, other = 0;
                foreach (var (_, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = "Rare", AllowRollUps = false }, 200))
                {
                    material += spec.Lines.Count(l => l.Pool == ModPools.Material);
                    // Suffixes roll by kind, not by pool weight; count only the weighted (prefix) lines.
                    other += spec.Lines.Count(l => (l.Pool == ModPools.Stat || l.Pool == ModPools.Mechanic)
                        && string.IsNullOrWhiteSpace(_cache.ItemMods.Find(l.Family)?.SuffixKind));
                }
                TestBase.AssertTrue(material > 0 && other == 0, $"pool weights decide each line's pool (material {material}, stat+mechanic {other})",
                    ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
            finally
            {
                cfg.PoolWeights = saved;
            }
        }

        private static void TestRollUpsCanLiftTiersPastItemLevel()
        {
            int lifted = 0, ilvlUps = 0;
            foreach (var (item, spec) in Roll(new ItemRollRequest { DungeonLevel = 10, Rarity = "Rare" }, 1500))
            {
                lifted += spec.Lines.Count(l => l.RolledUp && TierOf(l) is { } t && t.LevelFor(spec.Slot) > spec.ItemLevel);
                ilvlUps += spec.ItemLevel > spec.LootLevel ? 1 : 0;
            }
            TestBase.AssertTrue(lifted > 0, $"tier roll-ups can pass the item level ({lifted} lines)", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(ilvlUps > 0, $"item level rolls up sometimes ({ilvlUps}/1500)", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestForcedRarityHolds()
        {
            bool ok = Roll(new ItemRollRequest { ItemLevel = 30, Rarity = "Rare" }, 300).All(x => x.Item.Rarity == "Rare");
            TestBase.AssertTrue(ok, "a forced rarity never rolls up", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestTradeUpConstraints()
        {
            var item = LootGenerator.GenerateTradeUp(3, 27, weapon: false, "Epic", null);
            TestBase.AssertNotNull(item, "trade-up rolls", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("Epic", item?.Rarity, "trade-up rarity is exact", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(27, item?.Level ?? 0, "trade-up item level is exact", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(3, item?.Tier ?? 0, "trade-up tier is exact", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(item != null && item is not WeaponItem, "trade-up respects armor", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestNewGameBonusIsArmor()
        {
            var hero = TestDataBuilders.CreateTestCharacter();
            bool ok = true;
            for (int i = 0; i < 30; i++)
            {
                var item = LootGenerator.GenerateNewGameBonusLoot(hero);
                if (item == null || item is WeaponItem || item.IsStarterItem)
                    ok = false;
            }
            TestBase.AssertTrue(ok, "new-game bonus is armor and never a starter base", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestDefenseIsRolledOnce()
        {
            bool ok = true;
            foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = 40, Slot = "chest", AllowRollUps = false }, 50))
            {
                if (item is not ChestItem chest || !chest.DefenseRolled || chest.GetBaseArmor() != chest.Armor)
                    ok = false;
            }
            TestBase.AssertTrue(ok, "armor stores rolled defense and is not rescaled when read", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>User 2026-11-15: damage comes from the base's own range (the tier carries the level), and higher tiers swing faster.</summary>
        private static void TestWeaponDamageIsFixedToTheBase()
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            bool inRange = true, speedOk = true;
            string detail = "";
            foreach (int ilvl in new[] { 1, 80 })
            {
                foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = ilvl, Weapon = true, AllowRollUps = false }, 200))
                {
                    var w = (WeaponItem)item;
                    // A few catalog rows share a name; the item came from one of them.
                    var rows = _cache.WeaponData.Where(r => r.Name == w.BaseName && r.Tier == w.Tier).ToList();
                    if (!rows.Any(r => w.BaseDamage >= r.DamageMin && w.BaseDamage <= r.DamageMax))
                    {
                        inRange = false;
                        detail = $"{w.BaseName} ilvl {ilvl}: {w.BaseDamage} outside [{rows[0].DamageMin}-{rows[0].DamageMax}]";
                    }
                    if (!rows.Any(r => Math.Abs(w.BaseAttackSpeed - Math.Round(r.AttackSpeed * (1.0 - cfg.WeaponSpeedPerTier * (r.Tier - 1)), 3)) < 1e-6))
                        speedOk = false;
                }
            }
            TestBase.AssertTrue(inRange, $"weapon damage stays in its base's range at any item level {detail}", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(speedOk, "weapon swing time is the base's speed cut per tier", ref _testsRun, ref _testsPassed, ref _testsFailed);

            double Avg(int tier) => _cache.WeaponData.Where(r => r.Tier == tier).Average(r => (r.DamageMin + r.DamageMax) / 2.0);
            bool climbs = Enumerable.Range(2, 4).All(t => Avg(t) > Avg(t - 1));
            TestBase.AssertTrue(climbs, $"each weapon tier hits harder than the last ({string.Join(" < ", Enumerable.Range(1, 5).Select(t => Avg(t).ToString("0")))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>A modifier with its numbers blanked, so a rolled rule compares to its catalog template.</summary>
        private static string Shape(string? rule) =>
            System.Text.RegularExpressions.Regex.Replace(rule ?? "", @"\{[^}]*\}|-?[0-9]+(\.[0-9]+)?", "#");

        /// <summary>Modifier card notation (2026-11-17): trigger → effect, tags in brackets, actions / stores in caps.</summary>
        private static void TestModifierKeywordNotation()
        {
            string Text(string spec) =>
                string.Concat(ModifierTooltipFormatter.StyleRule(CrossWireRule.Parse(spec, "test")!).Select(s => s.Text));

            string tagas = Text("WHILE IF ACTION CRIT_HEAL -> TAGAS status");
            TestBase.AssertTrue(tagas.Contains("CRIT HEAL  →  ") && tagas.Contains("[status]") && !tagas.Contains("Knack"),
                $"TAGAS reads as ACTION → counts as [tag] ({tagas})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            string classTag = Text("WHILE IF CLASS barbarian -> TAGAS ragecaller");
            TestBase.AssertTrue(classTag.Contains("[barbarian]") && classTag.Contains("[ragecaller]"),
                $"class and granted tags both use [tag] ({classTag})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            string mint = Text("ONCONNECT EVERY 2 IF TAG warbrute -> ADD harden 1");
            TestBase.AssertTrue(mint.Contains("  →  ") && mint.Contains("[warbrute]") && mint.Contains("harden"),
                $"triggered rules split trigger → effect ({mint})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var segs = ModifierTooltipFormatter.StyleRule(CrossWireRule.Parse("ONCASH:stagger -> APPLY expose 1", "test")!);
            TestBase.AssertTrue(segs.Any(s => s.Text == "expose" && s.Color == ModifierTooltipFormatter.StatusColor)
                    && segs.Any(s => s.Text == "STAGGER" && s.Color == ModifierTooltipFormatter.StoreColor),
                "statuses and stores get their own colors", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var reader = CrossWireRule.Parse("ONCONNECT EVERY 2 IF TAG status -> APPLY brittle 1", "ring")!;
            TestBase.AssertTrue(ModifierTooltipFormatter.ReadsTag(reader, "status") && !ModifierTooltipFormatter.ReadsTag(reader, "focus"),
                "a TAG condition reads that tag only", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestCombatImplicitShowsInTooltip()
        {
            bool oldCard = RPGGame.UI.ItemCard.Enabled;
            RPGGame.UI.ItemCard.Enabled = false; // checks the pre-2.2 layout
            try { TestCombatImplicitShowsInTooltipLegacy(); }
            finally { RPGGame.UI.ItemCard.Enabled = oldCard; }
        }

        private static void TestCombatImplicitShowsInTooltipLegacy()
        {
            var item = Roll(new ItemRollRequest { ItemLevel = 20, AllowRollUps = false }, 200)
                .Select(x => x.Item)
                .FirstOrDefault(i => !string.IsNullOrWhiteSpace(i.ImplicitRule));
            TestBase.AssertNotNull(item, "some items carry a base modifier", ref _testsRun, ref _testsPassed, ref _testsFailed);
            if (item == null)
                return;
            var firstRule = ModifierTooltipFormatter.Rules(item).FirstOrDefault();
            string? expected = firstRule == null ? null : string.Concat(ModifierTooltipFormatter.StyleRule(firstRule, item).Select(s => s.Text));
            var tooltip = ItemTooltipFormatter.BuildItemTooltipLines(null, item, "Weapon", 60, includeExtendedDetails: false)
                .Select(line => string.Concat(line.Select(seg => seg.Text)))
                .ToList();
            int header = tooltip.FindIndex(l => l.Trim() == "Modifier");
            TestBase.AssertTrue(expected != null && header >= 0 && tooltip.Any(l => l.Contains(expected)),
                $"the base modifier shows without Alt ({expected})", ref _testsRun, ref _testsPassed, ref _testsFailed);
            int requires = tooltip.FindIndex(l => l.StartsWith("Requires", StringComparison.Ordinal));
            int stats = tooltip.FindIndex(l => l.Trim() == "Stats");
            TestBase.AssertTrue(header >= 0 && (requires < 0 || header < requires) && (stats < 0 || header < stats),
                "the modifier sits above requirements and stats", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!tooltip.Any(l => l.Trim() == "Triggers"), "no Triggers section from the base or material",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!tooltip.Any(l => l.Trim() == "Material"),
                "material set info waits for Alt", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>Every catalog base has a modifier; tier 1 is one rule, tier 5 has two rules (user 2026-11-15 / 11-17).</summary>
        private static void TestCatalogModifiersGrowWithTier()
        {
            var rows = _cache.WeaponData.Select(w => (w.Name, w.Tier, w.Modifier))
                .Concat(_cache.ArmorData.Select(a => (a.Name, a.Tier, a.Modifier))).ToList();
            var rng = new Random(5);
            var bad = rows.Where(r => BaseModifierRoller.FromCatalog(r.Modifier, rng) == null).ToList();
            TestBase.AssertTrue(bad.Count == 0, $"every base has a modifier that parses ({bad.Count} bad, e.g. {bad.FirstOrDefault().Name})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(rows.Where(r => r.Tier == 1).All(r => !(r.Modifier ?? "").Contains(';')),
                "tier-1 modifiers are a single rule", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(rows.Where(r => r.Tier >= 5).All(r => (r.Modifier ?? "").Contains(';')),
                "tier-5 modifiers carry a second rule", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>A rolled-up item shows the higher rarity and its line count, but its lines roll at the drop rarity.</summary>
        private static void TestRarityRollUpKeepsDropRarity()
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            TestBase.AssertTrue(Math.Abs(cfg.RarityRollUp.Chance - 0.02) < 1e-9 && cfg.RarityRollUp.Decay >= 1.0,
                $"rarity roll-up is 2% per step with no decay ({cfg.RarityRollUp.Chance:P0}, x{cfg.RarityRollUp.Decay})", ref _testsRun, ref _testsPassed, ref _testsFailed);
            int up = 0, total = 4000;
            bool ok = true;
            string detail = "";
            foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 60 }, total))
            {
                if (string.IsNullOrWhiteSpace(spec.DropRarity))
                    continue;
                up++;
                int drop = RarityOrder.IndexOf(spec.DropRarity), shown = RarityOrder.IndexOf(item.Rarity);
                bool linesAtDrop = spec.Lines.All(l => TierOf(l) is not { } t || t.AllowsRarity(drop));
                if (shown <= drop || item.DropRarity != spec.DropRarity || !linesAtDrop)
                {
                    ok = false;
                    detail = $"{item.Name}: {spec.DropRarity} -> {item.Rarity}, {spec.Lines.Count} lines";
                }
            }
            TestBase.AssertTrue(up > 0 && up < total * 0.06, $"about 2% of drops roll up a rarity ({up}/{total})", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(ok, $"rolled-up items keep their drop rarity for line rolls {detail}", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>User 2026-11-15: a Common has 1 line (its action) or 2 (plus one descriptor suffix).</summary>
        private static void TestCommonsHaveOneOrTwoLines()
        {
            var counts = Roll(new ItemRollRequest { ItemLevel = 30, Rarity = "Common", AllowRollUps = false }, 400)
                .Select(x => x.Spec.Lines.Count - Math.Max(0, x.Item.MinGeneratedActionBonuses - 1)).ToList();
            int bare = counts.Count(c => c == 0);
            // User 2026-11-30: a Common has at most one line.
            TestBase.AssertTrue(counts.All(c => c is 0 or 1) && counts.Contains(1),
                $"Commons roll 0 or 1 line ({bare} x0, {counts.Count(c => c == 1)} x1, {counts.Count(c => c >= 2)} x2+)",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            // User 2026-11-30: half of Commons are just a material and base, no prefix or suffix.
            double share = bare / (double)Math.Max(1, counts.Count);
            TestBase.AssertTrue(share > 0.4 && share < 0.6, $"about half of Commons are bare ({share:P0})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            var bareItem = Roll(new ItemRollRequest { ItemLevel = 30, Rarity = "Common", AllowRollUps = false }, 400)
                .FirstOrDefault(x => x.Spec.Lines.Count == 0).Item;
            TestBase.AssertTrue(bareItem != null && !string.IsNullOrEmpty(bareItem.Material) && bareItem.StatBonuses.Count == 0,
                $"a bare Common keeps its material, no suffix ({bareItem?.Name})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>
        /// Playtest 2026-11-21 ("dour Bone Club of Might"): a Common's second line came from the material pool, whose
        /// families are all mechanics (cross-wires, listeners, TUNE…). Commons roll stat lines only (D0.7), at most two.
        /// </summary>
        private static void TestCommonsRollNoMechanicLines()
        {
            if (!CommonItemRules.Enabled)
            {
                TestBase.AssertTrue(true, "commonsArePlain off (skipped)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }
            string? bad = null;
            foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = "Common", AllowRollUps = false }, 600))
            {
                int rolled = spec.Lines.Select(l => (l.Family, l.Keyword)).Distinct().Count();
                if (rolled > 2 || spec.Lines.Any(l => l.Pool != ModPools.Stat) || item.Modifications.Any(CommonItemRules.IsMechanic)
                    || item.ActionBonuses.Count > 0 || !(item.ImplicitRule ?? "").StartsWith("ONMATERIAL", StringComparison.OrdinalIgnoreCase))
                {
                    bad = $"{item.Name}: {string.Join(", ", spec.Lines.Select(l => l.Pool + ":" + l.Keyword))}";
                    break;
                }
            }
            TestBase.AssertTrue(bad == null, $"Commons: at most 2 stat lines, no mechanic or action, their material trigger {bad}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>User 2026-12-30: baseModifiers off = no built-in effect on any rarity; the material still rolls.</summary>
        private static void TestBaseModifiersOff()
        {
            using var off = new RPGGame.Tests.Unit.BaseModifierSwitch(false);
            foreach (string rarity in RarityOrder.Names)
            {
                bool ok = Roll(new ItemRollRequest { ItemLevel = 60, Rarity = rarity, AllowRollUps = false }, 100)
                    .All(x => string.IsNullOrEmpty(x.Item.ImplicitRule) && !string.IsNullOrEmpty(x.Item.Material));
                TestBase.AssertTrue(ok, $"baseModifiers off: {rarity} items have a material and no built-in effect", ref _testsRun, ref _testsPassed, ref _testsFailed);
            }
        }

        /// <summary>A saved Common that rolled a cross-wire prefix loses it on load (and its name drops the word).</summary>
        private static void TestLoadedCommonLosesMechanicPrefix()
        {
            if (!CommonItemRules.Enabled)
            {
                TestBase.AssertTrue(true, "commonsArePlain off (skipped)", ref _testsRun, ref _testsPassed, ref _testsFailed);
                return;
            }
            var club = new WeaponItem("Club", 1, 3, 1.3, WeaponType.Mace) { Rarity = "Common", Material = "Bone" };
            club.Modifications.Add(new Modification { Name = "Bone", PrefixCategory = "MATERIAL", Effect = "STRENGTH", RolledValue = 2 });
            club.Modifications.Add(new Modification
            {
                Name = "Dour", PrefixCategory = "ADJECTIVE", Effect = CrossWires.AffixEffect, CrossWire = "ONCONNECT -> APPLY bleed 1", RolledValue = 1
            });
            club.Name = "Dour Bone Club";
            bool changed = CommonItemRules.MakePlain(club);
            TestBase.AssertTrue(changed && club.Modifications.Count == 1 && club.Modifications[0].Name == "Bone",
                "the cross-wire prefix is stripped, the material stays", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!club.Name.Contains("Dour", StringComparison.OrdinalIgnoreCase),
                $"name drops the stripped word ({club.Name})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>User 2026-11-15: every mod family names each tier differently (level-1 to level-100 versions).</summary>
        private static void TestEveryTierHasItsOwnName()
        {
            var shared = _cache.ItemMods.Families
                .Where(f => f.Tiers.Select(t => t.Keyword).Distinct(StringComparer.OrdinalIgnoreCase).Count() < f.Tiers.Count)
                .Select(f => f.Family).ToList();
            TestBase.AssertTrue(shared.Count == 0, $"every tier of every family has its own name ({string.Join(", ", shared.Take(5))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestModifierRulesChangeOtherActions()
        {
            var hero = TestDataBuilders.Character().WithName("ModHero").Build();
            var head = new HeadItem("ModHelm", 1, 1);
            hero.Equipment.Head = head;
            var cleave = new Action("Cleave", ActionType.Attack, TargetType.SingleTarget, cooldown: 0, description: "") { Tags = new List<string> { "class", "warrior", "duelist" } };
            var jab = new Action("Jab", ActionType.Attack, TargetType.SingleTarget, cooldown: 0, description: "") { Tags = new List<string> { "rogue" } };

            head.ImplicitRule = "WHILE IF ACTION Cleave -> DAMAGE 12%";
            TestBase.AssertTrue(Math.Abs(CrossWires.Passive(hero, "DAMAGE", null, cleave) - 12) < 1e-9, "named action: +12% damage with Cleave",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(CrossWires.Passive(hero, "DAMAGE", null, jab) == 0 && CrossWires.Passive(hero, "DAMAGE") == 0,
                "and nothing for other actions or without a swing", ref _testsRun, ref _testsPassed, ref _testsFailed);

            head.ImplicitRule = "WHILE IF TAG duelist -> SPEED 10%";
            TestBase.AssertTrue(Math.Abs(CrossWires.ActionSpeedPercent(hero, cleave) - 10) < 1e-9 && CrossWires.ActionSpeedPercent(hero, jab) == 0
                && CrossWires.Passive(hero, "SPEED") == 0, "tag: +10% speed with duelist actions only", ref _testsRun, ref _testsPassed, ref _testsFailed);

            head.ImplicitRule = "WHILE IF CLASS warrior -> DAMAGE 6%";
            TestBase.AssertTrue(Math.Abs(CrossWires.Passive(hero, "DAMAGE", null, cleave) - 6) < 1e-9 && CrossWires.Passive(hero, "DAMAGE", null, jab) == 0,
                "class: +6% damage with Warrior actions", ref _testsRun, ref _testsPassed, ref _testsFailed);

            head.ImplicitRule = "WHILE -> POTENCY bleed 20%";
            var foe = TestDataBuilders.Enemy().WithName("PotencyFoe").Build();
            foe.DotPotency = CrossWires.PotencyAll(hero, jab, foe);
            TestBase.AssertTrue(Math.Abs(foe.DotPotencyMultiplier("bleed") - 1.2) < 1e-9 && foe.DotPotencyMultiplier("burn") == 1.0,
                "status: the hero's bleed on a foe ticks +20%", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual("+20% bleed damage", ItemTriggerBundleDisplay.FormatModifier(head), "status modifier card text",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            head.ImplicitRule = "WHILE IF ACTION Shield_Bash -> DAMAGE 12%";
            TestBase.AssertEqual("+12% damage with Shield Bash", ItemTriggerBundleDisplay.FormatModifier(head), "action modifier card text",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestImplicitScalesWithItemLevel()
        {
            var cfg = new ItemGenerationConfig();
            RPGGame.Data.ActionTriggerBundle Amp() => new RPGGame.Data.ActionTriggerBundle
            {
                When = "ONCRITICAL", Count = "1", Scope = "ACTION", Mechanics = "hero_next_action_amp", Value = 10,
                Description = "On crit, your next action gains +10% amp."
            };
            var low = Amp();
            var high = Amp();
            ItemImplicitScaling.Apply(low, 1, cfg);
            ItemImplicitScaling.Apply(high, 60, cfg);
            TestBase.AssertEqual(10.0, low.Value ?? 0, "implicit at item level 1 keeps its catalog value", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue((high.Value ?? 0) > 10, $"percent implicit grows with item level (ilvl 60: {high.Value})", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(high.Description!.Contains($"+{high.Value:0}%"), $"description shows the scaled value ({high.Description})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var face = new RPGGame.Data.ActionTriggerBundle { When = "ONCONNECT", Count = "1", Mechanics = "crit_face_min:19", Value = 19 };
            var perStr = new RPGGame.Data.ActionTriggerBundle { When = "WHILE_EQUIPPED", Count = "1", Mechanics = "hero_action_damage", Value = 1, ScaleFrom = "STR" };
            ItemImplicitScaling.Apply(face, 90, cfg);
            ItemImplicitScaling.Apply(perStr, 90, cfg);
            TestBase.AssertEqual(19.0, face.Value ?? 0, "discrete implicits (crit face) do not scale", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1.0, perStr.Value ?? 0, "implicits that already scale with the hero (scaleFrom) do not scale", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestNameComposition()
        {
            bool ok = true;
            string sample = "";
            foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = 50, Rarity = "Rare" }, 60))
            {
                sample = item.Name;
                int material = item.Name.IndexOf(item.Material, StringComparison.Ordinal);
                int baseAt = item.Name.IndexOf(item.BaseName, StringComparison.Ordinal);
                if (material < 0 || baseAt < material)
                    ok = false;
                // Rebuilding the name must not stack keywords.
                if (ItemGenerator.GenerateItemNameWithBonuses(item) != item.Name)
                    ok = false;
            }
            TestBase.AssertTrue(ok, $"name = prefix + material + base + suffix, stable (e.g. {sample})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            // A common-only ("Uncanny") line puts one "Uncanny" at the front; the keyword itself drops it.
            var lucky = new HeadItem("Cap", 1, 5) { BaseName = "Cap", Material = "Iron" };
            lucky.StatBonuses.Add(new StatBonus { Name = "of the Uncanny Ox", StatType = "STR", ModLine = new ItemModLineInfo { Pool = "stat", Affix = "suffix", Tier = 2, Keyword = "of the Uncanny Ox" } });
            lucky.Modifications.Add(new Modification { Name = "Sharp", ModLine = new ItemModLineInfo { Pool = "stat", Affix = "prefix", Tier = 1, Keyword = "Sharp" } });
            TestBase.AssertEqual("Uncanny Sharp Iron Cap of the Ox", ItemGenerator.ComposeRolledItemName(lucky), "Uncanny moves to the front of the name",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestWoodAndClothDrop()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = 10, Weapon = false }, 800))
                seen.Add(item.Material ?? "");
            TestBase.AssertTrue(seen.Contains("Wood") && seen.Contains("Cloth"), "Wood and Cloth drop on armor", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSuffixesNeverRepeatPrefixes()
        {
            // Suffix stat types and prefix effects that land in the same combat number (AFFIX_PASS 4b).
            var suffixOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ARMOR", "HEALTH BONUS", "MAGIC FIND" };
            var prefixOnly = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Damage", "HIT", "CRIT", "COMBO", "AttackSpeed" };
            var bad = new List<string>();
            IEnumerable<ItemModFamily> Leaves(ItemModFamily f) =>
                string.Equals(f.Kind, "hybrid", StringComparison.OrdinalIgnoreCase)
                    ? (f.Parts ?? new List<string>()).Select(p => _cache.ItemMods.Find(p)).Where(x => x != null).Select(x => x!)
                    : new[] { f };
            foreach (var family in _cache.ItemMods.InPool(ModPools.Stat))
                foreach (var leaf in Leaves(family))
                {
                    if (family.Affix == "suffix" && prefixOnly.Contains(leaf.StatType ?? ""))
                        bad.Add($"{family.Family}:{leaf.StatType}");
                    var template = (_cache.Modifications ?? new List<Modification>())
                        .FirstOrDefault(m => string.Equals(m.Name?.Trim(), leaf.Template, StringComparison.OrdinalIgnoreCase));
                    if (family.Affix == "prefix" && template != null && suffixOnly.Contains(template.Effect ?? ""))
                        bad.Add($"{family.Family}:{template.Effect}");
                    if (family.Affix == "suffix" && leaf.Affix != "suffix" || family.Affix == "prefix" && leaf.Affix != "prefix")
                        bad.Add($"{family.Family} mixes slots ({leaf.Family})");
                }
            TestBase.AssertTrue(bad.Count == 0, $"suffixes never repeat a prefix's combat number ({string.Join(", ", bad)})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestHybridsRollBothParts()
        {
            int hybrids = 0;
            bool ok = true;
            string detail = "";
            foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = 50, Rarity = "Legendary", AllowRollUps = false }, 400))
            {
                var lines = item.StatBonuses.Where(s => s.ModLine != null).Select(s => (s.ModLine!, s.StatType ?? "", s.Value))
                    .Concat(item.Modifications.Where(m => m.ModLine != null).Select(m => (m.ModLine!, m.Effect ?? "", m.RolledValue)));
                foreach (var group in lines.GroupBy(l => l.Item1.Family))
                {
                    var family = _cache.ItemMods.Find(group.Key);
                    if (family == null || !string.Equals(family.Kind, "hybrid", StringComparison.OrdinalIgnoreCase))
                        continue;
                    hybrids++;
                    if (group.Count() != family.Parts!.Count || group.Select(g => g.Item2).Distinct().Count() != family.Parts.Count)
                    {
                        ok = false;
                        detail = $"{item.Name}: {group.Key} has {group.Count()} lines";
                    }
                }
            }
            TestBase.AssertTrue(hybrids > 0 && ok, $"hybrids roll one line per part, each a different stat ({hybrids} hybrids) {detail}",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestSuffixKindsFollowRarity()
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            bool ok = true;
            string detail = "";
            int threeSuffixes = 0;
            foreach (var rarity in _cache.RarityData)
            {
                var must = cfg.SuffixKindsFor(rarity.Name);
                foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = rarity.Name, AllowRollUps = false }, 120))
                {
                    var kinds = item.StatBonuses.Select(s => s.ModLine).Concat(item.Modifications.Select(m => m.ModLine))
                        .Where(l => l != null && !string.IsNullOrWhiteSpace(l.SuffixKind))
                        .GroupBy(l => l!.Family).Select(g => g.First()!.SuffixKind!).ToList();
                    // Suffixes fit in the line budget (a 1-line Common is only its action); no kind joins beyond the rarity's.
                    int budget = Math.Max(0, Math.Min(must.Count, spec.Lines.Count - Math.Max(1, item.MinGeneratedActionBonuses)));
                    if (kinds.Count != kinds.Distinct().Count() || must.Count(k => kinds.Contains(k)) < budget
                        || kinds.Any(k => !must.Contains(k) && k != SuffixKinds.Rare))
                    {
                        ok = false;
                        detail = $"{rarity.Name} {item.Name}: [{string.Join(",", kinds)}]";
                    }
                    if (kinds.Count == 3)
                        threeSuffixes++;
                }
            }
            TestBase.AssertTrue(ok, $"each rarity gets its suffix kinds, at most one per kind {detail}", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(threeSuffixes > 0, $"the rarest items carry all three suffixes ({threeSuffixes})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            int poeticCommons = Roll(new ItemRollRequest { ItemLevel = 60, Rarity = "Common", AllowRollUps = false }, 1500)
                .Count(x => x.Item.Modifications.Concat<object>(x.Item.StatBonuses).Any(o =>
                    (o is Modification m ? m.ModLine : ((StatBonus)o).ModLine)?.SuffixKind == SuffixKinds.Rare));
            double share = poeticCommons / 1500.0;
            TestBase.AssertTrue(cfg.PoeticSuffixChance > 0 ? share > 0 && share < 3 * cfg.PoeticSuffixChance + 0.01 : share == 0,
                $"commons get a poetic phrase only at the configured chance ({share:P1}, chance {cfg.PoeticSuffixChance:P0})", ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Rebuild 2.1 (D5.6): a Common is stats, a material and its base modifier (an ONMATERIAL trigger since 2026-11-30): no action, no mechanic lines.
            bool plain = Roll(new ItemRollRequest { ItemLevel = 60, Rarity = "Common", AllowRollUps = false }, 400).All(x =>
            {
                var mods = x.Item.Modifications.Where(m => m.ModLine != null).Select(m => m.ModLine!)
                    .Concat(x.Item.StatBonuses.Where(s => s.ModLine != null).Select(s => s.ModLine!)).ToList();
                return mods.All(m => m.Pool != ModPools.Mechanic && m.Pool != ModPools.Action)
                    && x.Item.ActionBonuses.Count == 0 && string.IsNullOrEmpty(x.Item.GearAction)
                    && (x.Item.ImplicitRule ?? "").StartsWith("ONMATERIAL", StringComparison.OrdinalIgnoreCase);
            });
            TestBase.AssertTrue(plain, "a Common item is stats, a material and its material trigger (no action or mechanic line)", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var named = new HeadItem("Cap", 1, 5) { BaseName = "Cap", Material = "Iron" };
            named.Modifications.Add(new Modification { Name = "Bathed in Blood", ModLine = new ItemModLineInfo { Pool = "mechanic", Affix = "suffix", Tier = 1, Keyword = "Bathed in Blood", Family = "Vampiric", SuffixKind = "rare" } });
            named.StatBonuses.Add(new StatBonus { Name = "of the Dire Bear", StatType = "STR", ModLine = new ItemModLineInfo { Pool = "stat", Affix = "suffix", Tier = 7, Keyword = "of the Dire Bear", Family = "Strength", SuffixKind = "uncommon" } });
            named.StatBonuses.Add(new StatBonus { Name = "of Wit", StatType = "INT", ModLine = new ItemModLineInfo { Pool = "stat", Affix = "suffix", Tier = 1, Keyword = "of Wit", Family = "Wit", SuffixKind = "common" } });
            TestBase.AssertEqual("Iron Cap of Wit of the Dire Bear Bathed in Blood", ItemGenerator.ComposeRolledItemName(named),
                "suffixes print descriptor, animal, poetic phrase", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestAnimalPackDoubles()
        {
            StatBonus Bear() => new StatBonus { Name = "of the Bear", StatType = "STR", Value = 10, ModLine = new ItemModLineInfo { Pool = "stat", Affix = "suffix", Family = "Strength", Tier = 3, Keyword = "of the Bear", SuffixKind = "uncommon" } };
            var head = new HeadItem("Cap", 1, 5);
            var feet = new FeetItem("Boots", 1, 5);
            head.StatBonuses.Add(Bear());
            var one = AnimalPacks.Count(new Item?[] { head, feet });
            TestBase.AssertEqual(1.0, AnimalPacks.Multiplier(head.StatBonuses[0], one, head), "one Bear piece: no pack", ref _testsRun, ref _testsPassed, ref _testsFailed);
            feet.StatBonuses.Add(Bear());
            var two = AnimalPacks.Count(new Item?[] { head, feet });
            TestBase.AssertEqual(2.0, AnimalPacks.Multiplier(head.StatBonuses[0], two, head), "two Bear pieces: Bear lines x2", ref _testsRun, ref _testsPassed, ref _testsFailed);
            var prefix = new StatBonus { StatType = "STR", Value = 10, ModLine = new ItemModLineInfo { Pool = "stat", Affix = "prefix", Family = "Strength" } };
            TestBase.AssertEqual(1.0, AnimalPacks.Multiplier(prefix, two, head), "only suffix (animal) lines pack", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void Check(bool ok, string label) => TestBase.AssertTrue(ok, label, ref _testsRun, ref _testsPassed, ref _testsFailed);

        /// <summary>User 2026-12-30: single +20%, +10% per other piece; double +40% to both stats, +20% per other piece.</summary>
        private static void TestAnimalsBoostStatLines()
        {
            using var on = new AnimalAffixSwitch(true);
            StatBonus Line(string stat, string family, string kind = "common") => new StatBonus
            {
                Name = "of " + family, StatType = stat, Value = 100,
                ModLine = new ItemModLineInfo { Pool = "stat", Affix = "suffix", Family = family, Tier = 1, Keyword = "of " + family, SuffixKind = kind }
            };
            Item Piece(Item item, string animal, params string[] stats)
            {
                foreach (string s in stats)
                    item.StatBonuses.Add(Line(s, s));
                item.Animal = animal;
                return item;
            }
            double Mult(Item item, int line, params Item?[] worn) => AnimalPacks.Multiplier(item.StatBonuses[line], AnimalPacks.Count(worn), item);

            var head = Piece(new HeadItem("Cap", 1, 5), "Bear", "STR", "INT");
            var feet = Piece(new FeetItem("Boots", 1, 5), "Bear", "STR");
            var legs = Piece(new LegsItem("Pants", 1, 5), "Bear", "STR");
            var plain = Piece(new ChestItem("Vest", 1, 5), "", "STR");
            TestBase.AssertEqual(1.2, Mult(head, 0, head), "one Bear: +20% to its STR", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1.3, Mult(head, 0, head, feet), "two Bears: +30% each", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1.4, Mult(feet, 0, head, feet, legs), "three Bears: +40% each", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1.0, Mult(head, 1, head, feet), "a Bear leaves the item's INT alone", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertEqual(1.0, Mult(plain, 0, head, plain), "STR on a piece without a Bear is not boosted", ref _testsRun, ref _testsPassed, ref _testsFailed);

            var g1 = Piece(new HeadItem("Cap", 1, 5), "Griffin", "STR", "AGI");
            var g2 = Piece(new FeetItem("Boots", 1, 5), "Griffin", "STR", "AGI");
            Check(Mult(g1, 0, g1, legs) == 1.4 && Mult(g1, 1, g1, legs) == 1.4, "one Griffin: +40% to STR and AGI; a Bear does not add to it");
            Check(Mult(g1, 0, g1, g2) == 1.6 && Mult(g2, 1, g1, g2) == 1.6, "two Griffins: +60%");

            Check(AnimalAffixes.Eligible(feet).Select(a => a.Name).SequenceEqual(new[] { "Bear" }), "STR alone can only roll Bear");
            Check(AnimalAffixes.Eligible(g1).Select(a => a.Name).SequenceEqual(new[] { "Bear", "Fox", "Griffin" }), "STR and AGI can roll Bear, Fox or Griffin");

            var old = new HeadItem("Cap", 1, 5);
            old.StatBonuses.Add(Line("STR", "Strength", "uncommon"));
            TestBase.AssertEqual(1.2, Mult(old, 0, old), "a saved 'of the Bear' line counts as a Bear", ref _testsRun, ref _testsPassed, ref _testsFailed);
            Check(ItemTypeConverter.ConvertItemToProperType(g1)!.Animal == "Griffin", "the animal survives a save");

            head.BaseName = "Cap";
            head.Material = "Iron";
            Check(ItemGenerator.ComposeRolledItemName(head).EndsWith(" of the Bear"), $"the name ends with the animal ({ItemGenerator.ComposeRolledItemName(head)})");
            Check(RPGGame.UI.RuleText.ItemModifier(head).Contains("Bear: +20% to this item's Strength; +10% more per other Bear worn"), "the card says what a Bear does");

            // The hero's real stats move by the same amount.
            var hero = TestDataBuilders.Character().WithName("Tamer").Build();
            foreach (string slot in new[] { "weapon", "head", "body", "legs", "feet" })
                hero.UnequipItem(slot);
            hero.Equipment.Head = Piece(new HeadItem("Cap", 1, 5), "", "MagicFind");
            hero.Equipment.Head.StatBonuses[0].Value = 1000; // % of a small base: big enough that the boost is not rounded away
            int before = hero.Equipment.GetMagicFind(hero);
            hero.Equipment.Head.Animal = "Magpie";
            Check(before == 30 && hero.Equipment.GetMagicFind(hero) == 36, $"a worn Magpie: 30 magic find becomes 36 ({before} -> {hero.Equipment.GetMagicFind(hero)})");
        }

        private static void TestAnimalsRollAfterLines()
        {
            var template = new ItemRollRequest { ItemLevel = 30, Rarity = "Uncommon", AllowRollUps = false };
            using (new AnimalAffixSwitch(true, 1.0))
            {
                var rolled = Roll(template, 300).ToList();
                Check(rolled.All(x => (AnimalAffixes.Eligible(x.Item).Count > 0) == (x.Item.Animal.Length > 0)), "at 100% every item with an animal's stat gets one, others none");
                Check(rolled.All(x => x.Item.Animal.Length == 0 || AnimalAffixes.Eligible(x.Item).Any(a => a.Name == x.Item.Animal)), "the animal always matches the item's stats");
                Check(rolled.All(x => !x.Item.StatBonuses.Any(AnimalPacks.IsAnimalLine)), "animals no longer roll as stat suffixes");
            }
            using (new AnimalAffixSwitch(true, 0.0))
                Check(Roll(template, 100).All(x => x.Item.Animal.Length == 0), "at 0% nothing gets an animal");
            using (new AnimalAffixSwitch(false, 1.0))
                Check(Roll(template, 100).All(x => x.Item.Animal.Length == 0), "switched off, nothing gets an animal");
        }

        /// <summary>User 2026-12-30: each rarity rolls its exact number of affixes from each group.</summary>
        private static void TestAffixSlots()
        {
            var table = new Dictionary<string, Dictionary<string, int[]>>
            {
                ["Common"] = new() { ["action"] = new[] { 1 }, ["material"] = new[] { 1 } },
                ["Rare"] = new() { ["action"] = new[] { 1 }, ["material"] = new[] { 1 }, ["prefix"] = new[] { 1, 2 }, ["suffix"] = new[] { 1, 2 } },
                ["Mythic"] = new() { ["action"] = new[] { 3 }, ["prefix"] = new[] { 3 }, ["suffix"] = new[] { 3 }, ["mechanic"] = new[] { 1, 2 } }
            };
            var groups = AffixSlots.ReadGroupsFile();
            var names = groups.SelectMany(g => g.Value).ToList();
            Check(names.Count > 0 && names.Distinct(StringComparer.OrdinalIgnoreCase).Count() == names.Count, "AffixGroups.json lists each affix once");
            Check(groups.Keys.All(k => AffixSlots.FamilyGroups.Contains(k) || k == AffixSlots.Unused), "AffixGroups.json uses only known groups");

            using var on = new AffixSlotSwitch(table);
            foreach (string rarity in table.Keys)
            {
                bool ok = true, low = false, high = false;
                string detail = "";
                foreach (var (item, spec) in Roll(new ItemRollRequest { ItemLevel = 60, Rarity = rarity, AllowRollUps = false }, 150))
                {
                    int Count(string group) => group == AffixSlots.Action
                        ? spec.Lines.Count(l => l.Pool == ModPools.Action)
                        : spec.Lines.Count(l => l.Pool != ModPools.Action && AffixSlots.GroupOf(_cache.ItemMods.Find(l.Family)!) == group);
                    foreach (string group in new[] { AffixSlots.Action, AffixSlots.Prefix, AffixSlots.Suffix, AffixSlots.Mechanic, AffixSlots.Unused })
                    {
                        var (min, max) = AffixSlots.Range(rarity, group);
                        int n = Count(group);
                        if (n >= min && n <= max)
                            continue;
                        ok = false;
                        detail = $"{item.Name}: {n} {group}";
                    }
                    // Not every card set has lines for every material.
                    bool hasMaterialLines = _cache.ItemMods.Families.Any(f => AffixSlots.GroupOf(f) == AffixSlots.Material && f.AllowsMaterial(item.Material));
                    int wanted = AffixSlots.Range(rarity, AffixSlots.Material).Max;
                    if (Count(AffixSlots.Material) != (hasMaterialLines ? wanted : 0))
                    {
                        ok = false;
                        detail = $"{item.Name}: {Count(AffixSlots.Material)} material";
                    }
                    low |= Count(AffixSlots.Prefix) == AffixSlots.Range(rarity, AffixSlots.Prefix).Min;
                    high |= Count(AffixSlots.Prefix) == AffixSlots.Range(rarity, AffixSlots.Prefix).Max;
                }
                Check(ok && low && high, $"{rarity} items match the affix table {detail}");
            }

            var common = new HeadItem("Bone Cap", 1, 5) { Rarity = "Common", BaseName = "Cap", Material = "Bone" };
            common.ActionBonuses.Add(new ActionBonus { Name = "SHOVE" });
            common.Modifications.Add(new Modification
            {
                Name = "Etched Bone", Effect = "RULE", CrossWire = "ONMATERIAL EVERY 2 -> ADD harden 1",
                ModLine = new ItemModLineInfo { Pool = "material", Affix = "prefix", Family = "Etched Bone", Tier = 1, Keyword = "Etched Bone" }
            });
            var loaded = ItemTypeConverter.ConvertItemToProperType(common)!;
            CommonItemRules.MakePlain(loaded);
            Check(loaded.ActionBonuses.Count == 1 && loaded.Modifications.Count == 1, "a Common keeps its action and material affix");
            TestBase.AssertEqual("Etched Bone Cap", ItemGenerator.ComposeRolledItemName(common), "the material is named once", ref _testsRun, ref _testsPassed, ref _testsFailed);
            var text = RPGGame.UI.RuleText.AffixLines(common);
            Check(text.Count == 1 && text[0].StartsWith("Bone") && text[0].Contains("harden"), $"the card says what the affix does ({string.Join(" / ", text)})");
        }

        /// <summary>User 2026-12-30: with <c>materialStats</c> off a material gives no attribute, on new and on saved gear.</summary>
        private static void TestMaterialStatsOff()
        {
            static Modification Mat(Item i) => i.Modifications.Single(m => m.GetPrefixCategory() == ModificationPrefixCategory.Material);
            Item iron;
            using (new MaterialStatsSwitch(true))
            {
                iron = new HeadItem("Cap", 1, 5) { Rarity = "Common", BaseName = "Cap" };
                new LootBonusApplier(_cache, new Random(1)).ApplySpecificMaterial(iron, "Iron");
                Check(Mat(iron).Effect == "STRENGTH" && Mat(iron).RolledValue == 4, "on: Iron gives +4 STR");
            }
            using (new MaterialStatsSwitch(false))
            {
                var rolled = Roll(new ItemRollRequest { ItemLevel = 30 }, 60).Select(r => r.Item).ToList();
                Check(rolled.All(i => Mat(i).Effect == "" && Mat(i).RolledValue == 0 && i.Material.Length > 0), "off: rolled gear keeps its material, no attribute");
                ItemSaveMigration.Migrate(iron);
                Check(Mat(iron).Effect == "" && iron.Material == "Iron" && iron.Name.Contains("Iron"), "off: saved gear loses the attribute, stays Iron");
            }
            using (new MaterialStatsSwitch(true))
            {
                ItemSaveMigration.Migrate(iron);
                Check(Mat(iron).Effect == "STRENGTH" && Mat(iron).RolledValue == 4, "on again: the attribute returns");
            }
        }

        private static void TestMaterialPoolCrossWiresParse()
        {
            var bad = new List<string>();
            int wires = 0;
            foreach (var family in _cache.ItemMods.InPool(ModPools.Material))
            {
                var template = (_cache.Modifications ?? new List<Modification>())
                    .FirstOrDefault(m => string.Equals(m.Name?.Trim(), family.Template, StringComparison.OrdinalIgnoreCase));
                if (string.IsNullOrWhiteSpace(template?.CrossWire))
                    continue;
                wires++;
                // {n} (the slot prefixes' rolled value) reads as the template's minimum; `;` separates rules on one line
                // (card-set Wrought lines carry two).
                string text = template!.CrossWire.Replace("{n}",
                    Math.Max(1, (int)Math.Round(template.MinValue)).ToString(System.Globalization.CultureInfo.InvariantCulture));
                foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var rule = CrossWireRule.Parse(part, family.Family);
                    if (rule == null || (rule.Verb == "ADD" && !Stores.TryGet(rule.Store, out _)))
                    {
                        bad.Add(family.Family);
                        break;
                    }
                }
            }
            TestBase.AssertTrue(wires >= 18 && bad.Count == 0,
                $"material-pool cross-wires parse and mint real stores ({wires} wires; bad: {string.Join(", ", bad)})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestWeaponsLeanToClassMaterials()
        {
            int total = 0, own = 0;
            foreach (var (item, _) in Roll(new ItemRollRequest { ItemLevel = 30, Weapon = true }, 600))
            {
                total++;
                if (ItemMaterialRules.TryGetWeaponClassLadder(item.WeaponType, out var c, out var u, out var r)
                    && new[] { c, u, r }.Contains(item.Material, StringComparer.OrdinalIgnoreCase))
                    own++;
            }
            double share = total == 0 ? 0 : own / (double)total;
            TestBase.AssertTrue(share > 0.85, $"weapons mostly take their class's materials ({share:P0})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestRarerActionsWeighLess()
        {
            int common = LootDataCache.RarityToWeight("Common"), unmarked = LootDataCache.RarityToWeight(null);
            int rare = LootDataCache.RarityToWeight("RARE"), legendary = LootDataCache.RarityToWeight("Legendary");
            TestBase.AssertTrue(common == unmarked && common > rare && rare > legendary && legendary > 0,
                $"rarer actions weigh less on gear (common {common}, rare {rare}, legendary {legendary})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestOffClassArmorMaterialPool()
        {
            var mods = _cache.Modifications.Where(m => m.GetPrefixCategory() == ModificationPrefixCategory.Material).ToList();
            var rng = new Random(5);
            var uncommon = Enumerable.Range(0, 3000).Select(_ => ItemMaterialRules.PickNonWeaponMaterial(mods, "Uncommon", rng)).ToList();
            var common = Enumerable.Range(0, 3000).Select(_ => ItemMaterialRules.PickNonWeaponMaterial(mods, "Common", rng)).ToList();
            double unknownShare = uncommon.Count(m => m == "Unknown") / 3000.0;
            TestBase.AssertTrue(unknownShare < 0.2 && unknownShare > 0,
                $"off-class Uncommon armor is no longer always Unknown ({unknownShare:P0})", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(uncommon.Any(ItemMaterialRules.IsSetMaterial), "off-class Uncommon armor can take a set material", ref _testsRun, ref _testsPassed, ref _testsFailed);
            TestBase.AssertTrue(!common.Any(m => m is "Unknown" or "Strange" or "Celestial") && !uncommon.Any(m => m is "Strange" or "Celestial"),
                "classless materials stay at or below the item's rarity", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestActionsComeFromGearPool()
        {
            var pool = new HashSet<string>(_cache.ActionBonuses.Select(a => a.Name), StringComparer.OrdinalIgnoreCase);
            bool ok = Roll(new ItemRollRequest { ItemLevel = 40, Rarity = "Legendary" }, 200)
                .SelectMany(x => x.Item.ActionBonuses)
                .All(a => pool.Contains(a.Name) && RPGGame.Data.GearActionPools.CanRollOnGear(ActionLoader.GetActionData(a.Name)));
            TestBase.AssertTrue(ok, "gear actions come from the hero gear pool (no enemy, environment or starter actions)", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        // ---------- Mod affinity (Documentation/ITEM_MOD_AFFINITY_2026-11-30.md) ----------

        private static IEnumerable<(Item Item, ItemRollSpec Spec)> RollMany(Func<int, ItemRollRequest> make, int count, int seed0 = 5000)
        {
            var roller = Roller();
            for (int i = 0; i < count; i++)
            {
                var req = make(i);
                req.Seed = seed0 + i;
                var item = roller.Roll(req, null, out var spec);
                if (item != null)
                    yield return (item, spec);
            }
        }

        private static ItemModFamily? FamilyOf(ItemRollLine line) =>
            line.Pool == ModPools.Action ? null : _cache.ItemMods.Find(line.Family);

        /// <summary>User 2026-11-30: every family scales like the animals (7 tiers at the animal item levels).</summary>
        private static void TestEveryModFamilyClimbsTheAnimalLadder()
        {
            int[] animalLevels = { 1, 6, 14, 25, 40, 60, 80 };
            var off = _cache.ItemMods.Families
                // Card-set reaction lines (Etched .. Wrought Bone) are one-tier families that form their own ladder.
                .Where(f => f.Pool is ModPools.Material or ModPools.Mechanic && f.Tiers.Count > 1)
                .Where(f => !f.Tiers.Select(t => t.Level).SequenceEqual(animalLevels))
                .Select(f => f.Family).ToList();
            TestBase.AssertTrue(off.Count == 0, $"material and mechanic families use the 7-step animal ladder ({string.Join(", ", off.Take(5))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            var flat = _cache.ItemMods.Families
                .Where(f => f.Pool is ModPools.Material or ModPools.Mechanic && f.Tiers.Count == 7)
                .Where(f => f.Tiers[6].Max <= f.Tiers[0].Max)
                .Select(f => f.Family).ToList();
            TestBase.AssertTrue(flat.Count == 0, $"every 7-tier family grows from tier 1 to tier 7 ({string.Join(", ", flat.Take(5))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestMaterialBoundFamiliesStayOnTheirMaterial()
        {
            int bound = 0;
            var wrong = new List<string>();
            foreach (var (item, spec) in RollMany(_ => new ItemRollRequest { ItemLevel = 40, Rarity = "Legendary", AllowRollUps = false }, 400))
                foreach (var line in spec.Lines)
                    if (FamilyOf(line) is { Materials.Count: > 0 } f)
                    {
                        bound++;
                        if (!f.AllowsMaterial(item.Material))
                            wrong.Add($"{f.Family} on {item.Material}");
                    }
            TestBase.AssertTrue(bound > 0 && wrong.Count == 0,
                $"material-bound rules roll only on their materials ({bound} lines; wrong: {string.Join(", ", wrong.Take(5))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestMaterialLeansItsOwnRules()
        {
            int Smoulder(string material) => RollMany(_ => new ItemRollRequest
                    { ItemLevel = 40, Rarity = "Legendary", AllowRollUps = false, ForcedMaterial = material }, 300)
                .Sum(x => x.Spec.Lines.Count(l => l.Family == "Smouldering"));
            int wood = Smoulder("Wood"), bone = Smoulder("Bone");
            TestBase.AssertTrue(wood > 0 && bone == 0, $"Wood (ONODD) rolls Smouldering, Bone never does ({wood} vs {bone})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);

            // Bone's trigger is ONTAKEHIT: Bone pieces lean to take-hit lines (Thorned, Frayed, Spiteful...) more than Glass.
            double TakeHitShare(string material)
            {
                var lines = RollMany(_ => new ItemRollRequest
                        { ItemLevel = 40, Rarity = "Legendary", AllowRollUps = false, ForcedMaterial = material, Weapon = false }, 300)
                    .SelectMany(x => x.Spec.Lines).Where(l => l.Pool != ModPools.Action).ToList();
                return lines.Count == 0 ? 0 : lines.Count(l => FamilyOf(l)?.Tags?.Contains("ontakehit") == true) / (double)lines.Count;
            }
            double boneShare = TakeHitShare("Bone"), glassShare = TakeHitShare("Glass");
            TestBase.AssertTrue(boneShare > glassShare * 1.3,
                $"Bone leans to take-hit lines over Glass ({boneShare:P1} vs {glassShare:P1})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestTierWindowDropsLowTiers()
        {
            var low = new List<string>();
            foreach (var (_, spec) in RollMany(_ => new ItemRollRequest { ItemLevel = 60, Rarity = "Legendary", AllowRollUps = false }, 300))
                foreach (var line in spec.Lines)
                    if (TierOf(line) is { } tier && FamilyOf(line) is { Tiers.Count: 7 } f && tier.LevelFor(spec.Slot) < 25)
                        low.Add($"{f.Family} {tier.Keyword}");
            TestBase.AssertTrue(low.Count == 0, $"a level-60 item rolls only its top three tier steps (L25+; low: {string.Join(", ", low.Take(5))})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        /// <summary>User 2026-11-30: class is never weighted directly; it shows up through the material (and the item).</summary>
        private static void TestWeaponsLeanToTheirClassLines()
        {
            double Share(string weaponClass, string? material)
            {
                var lines = RollMany(_ => new ItemRollRequest
                    {
                        ItemLevel = 40, Rarity = "Legendary", AllowRollUps = false, Weapon = true, Class = weaponClass,
                        ForcedMaterial = material
                    }, 300)
                    .SelectMany(x => x.Spec.Lines).Where(l => l.Pool is not ModPools.Action).ToList();
                return lines.Count == 0 ? 0 : lines.Count(l => FamilyOf(l)?.Tags?.Contains("barbarian") == true) / (double)lines.Count;
            }
            double own = Share("barbarian", null), other = Share("wizard", null);
            TestBase.AssertTrue(own > other * 1.2,
                $"barbarian weapons (barbarian materials) roll barbarian lines more than wizard weapons ({own:P1} vs {other:P1})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            double ownStone = Share("barbarian", "Stone"), otherStone = Share("wizard", "Stone");
            TestBase.AssertTrue(Math.Abs(ownStone - otherStone) < 0.06,
                $"same material, no class lean ({ownStone:P1} vs {otherStone:P1})", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }

        private static void TestDungeonIdentityFeedsAffinity()
        {
            Roller().Roll(new ItemRollRequest { ItemLevel = 20, DungeonTheme = "Ashen Land", Seed = 9 }, null, out var ashen);
            var tokens = ashen.Affinity.GetValueOrDefault("dungeon") ?? new List<string>();
            TestBase.AssertTrue(tokens.Contains("obsidian") && tokens.Contains("burn") && tokens.Contains("weaken"),
                $"Ashen Land drops lean to Obsidian, Fire (burn) and its Smolder affix (weaken) ({string.Join(", ", tokens)})",
                ref _testsRun, ref _testsPassed, ref _testsFailed);
            Roller().Roll(new ItemRollRequest { ItemLevel = 20, Seed = 9 }, null, out var none);
            TestBase.AssertTrue((none.Affinity.GetValueOrDefault("dungeon") ?? new List<string>()).Count == 0,
                "no dungeon, no dungeon lean", ref _testsRun, ref _testsPassed, ref _testsFailed);
        }
    }
}
