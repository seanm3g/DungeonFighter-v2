using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Events;
using RPGGame.Data;
using RPGGame.Data.ItemGeneration;

namespace RPGGame.Tests.Unit
{
    /// <summary>AffixMods.json (user 2026-12-30): the new affix format and the Bone armor affixes, on the draft card set.</summary>
    public static class AffixModsTests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "Arik-balance-test-2-draft";

        public static void RunAllTests()
        {
            Console.WriteLine("=== AffixMods Tests ===\n");
            _run = _passed = _failed = 0;
            TestRarityGate();
            string? savedSet = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            System.Environment.SetEnvironmentVariable("DF_CARD_SET", SetId);
            CardSet.ReloadCatalogs();
            try
            {
                var cache = LootDataCache.Load();
                TestEntries(cache);
                TestDrops(cache);
                TestBaseStatMath();
                TestBaseStatDrops(cache);
                TestMaxLife(cache);
                TestLifePercent(cache);
                TestFlatAttributes(cache);
                TestBaseAttributesOff(cache);
                TestArmorRequirements();
                TestBoneBlock(cache);
                TestArmorGain(cache);
                TestArmorGainLive(cache);
                TestTreeActions(cache);
                TestActionsByWeaponType(cache);
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", savedSet);
                CardSet.ReloadCatalogs();
            }
            TestBase.PrintSummary("AffixMods Tests", _run, _passed, _failed);
        }

        private static void Check(bool ok, string msg) => TestBase.AssertTrue(ok, msg, ref _run, ref _passed, ref _failed);

        private static void TestRarityGate()
        {
            var tier = new ItemModTier { MinRarity = "Rare", MaxRarity = "Epic" };
            Check(string.Join("", Enumerable.Range(0, 6).Select(i => tier.AllowsRarity(i) ? "1" : "0")) == "001100", "min and max rarity both gate");
            Check(new ItemModTier { MinRarity = "Common", MaxRarity = "" }.AllowsRarity(5), "empty max rarity = no limit");
        }

        private static void TestEntries(LootDataCache cache)
        {
            var mods = AffixMods.Read();
            Check(mods.Count > 0 && mods.Select(m => m.Name).Distinct().Count() == mods.Count, $"every affix has its own name ({mods.Count})");
            foreach (var m in mods)
            {
                var family = cache.ItemMods.Find(m.Name);
                var template = cache.Modifications.FirstOrDefault(t => t.Name == m.Name);
                Check(family != null && AffixMods.IsLifePercent(m.Modifier) ? family.StatType == "Health" : family != null && AffixMods.FlatAttribute(m.Modifier) is { } attribute ? family.StatType == attribute && family.Flat : family != null && template != null && (BaseStatAffix.Is(template) || CrossWires.RulesOf(template, m.Name).Count() == m.Modifier.Split(';').Length), $"{m.Name}: rolls and its rule parses");
                Check(family != null && AffixSlots.GroupOf(family) == m.Pool, $"{m.Name}: in the {m.Pool} group");
            }
        }

        private static void TestDrops(LootDataCache cache)
        {
            var armor = AffixMods.Read().Where(m => m.Family == "Bone Armor").ToList();
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>>
            {
                ["Common"] = new() { ["material"] = new[] { 1 } },
                ["Mythic"] = new() { ["material"] = new[] { 2 } }
            });
            Item Roll(string material, string rarity, int level, int seed) => new ItemRoller(cache).Roll(
                new ItemRollRequest { ItemLevel = level, Rarity = rarity, ForcedMaterial = material, AllowRollUps = false, Seed = seed }, new Random(seed))!;
            List<string> Armor(Item i) => i.Modifications.Select(m => m.Name).Where(n => armor.Any(a => a.Name == n)).ToList();

            foreach (int level in new[] { 1, 24, 25, 50, 75 })
            {
                var drops = Enumerable.Range(0, 1500).Select(s => Roll("Bone", "Common", level, s)).ToList();
                var counts = drops.SelectMany(i => i.Modifications).Where(m => m.ModLine != null).GroupBy(m => m.ModLine!.Family).ToDictionary(g => g.Key, g => g.Count());
                Console.WriteLine($"  level {level}: " + string.Join(", ", counts.OrderByDescending(c => c.Value).Select(c => $"{c.Key} {c.Value / 15.0:0}%")));
                Check(armor.All(a => counts.ContainsKey(a.Name) == (a.MinLootLevel <= level)), $"level {level}: exactly the armor affixes at or below it drop");
            }
            Check(Enumerable.Range(0, 400).All(s => Armor(Roll("Iron", "Mythic", 80, s)).Count == 0), "never on another material");
            var mythic = Enumerable.Range(0, 400).Select(s => Armor(Roll("Bone", "Mythic", 80, s))).ToList();
            Check(mythic.All(a => a.Count <= 1) && mythic.Any(a => a.Count == 1), "an item holds at most one of them");
        }

        private static Modification Base(string effect, double value) => new() { Name = "Test", PrefixCategory = "ADJECTIVE", Effect = effect, RolledValue = value };

        /// <summary>User 2026-12-30: percent and flat both work from the original base, and each gives at least 1.</summary>
        private static void TestBaseStatMath()
        {
            int Damage(int damage, params Modification[] mods)
            {
                var w = new WeaponItem("Club", 1, damage, 1.0, WeaponType.Mace);
                w.Modifications.AddRange(mods);
                return w.GetTotalDamage();
            }
            var quality = new Modification { Name = "Worn", PrefixCategory = "Quality", Effect = "gearPrimaryStatMultiplier", RolledValue = 1.5 };
            Check(Damage(115, Base(BaseStatAffix.PercentEffect, 125)) == 258, "115 damage +125% = 258");
            Check(Damage(115, Base(BaseStatAffix.PercentEffect, 125), Base(BaseStatAffix.FlatEffect, 125)) == 383, "percent and flat add, never multiply");
            Check(Damage(3, Base(BaseStatAffix.PercentEffect, 10)) == 4, "a tiny percent still gives +1");
            Check(Damage(100, quality, Base(BaseStatAffix.PercentEffect, 20)) == 170, "old Quality still counts");
            foreach (Item piece in new Item[] { new HeadItem("H", 1, 20), new ChestItem("C", 1, 20), new LegsItem("L", 1, 20), new FeetItem("F", 1, 20) })
            {
                piece.DefenseRolled = true;
                piece.Modifications.Add(Base(BaseStatAffix.PercentEffect, 50));
                piece.Modifications.Add(Base(BaseStatAffix.FlatEffect, 5));
                int armor = piece switch { HeadItem h => h.GetTotalArmor(), ChestItem c => c.GetTotalArmor(), LegsItem l => l.GetTotalArmor(), FeetItem f => f.GetTotalArmor(), _ => 0 };
                Check(armor == 35, $"{piece.Type}: 20 armor +50% +5 = 35, got {armor}");
                Check(BaseStatAffix.Describe(piece.Modifications[0], piece) == "+50% base armor", "armor text");
            }
            var club = new WeaponItem("Club", 1, 17, 1.0, WeaponType.Mace) { Modifications = { quality } };
            var line = RPGGame.UI.Avalonia.Renderers.Helpers.ItemAffixBreakdown.Of(club).Single();
            Check(line.Group == AffixSlots.Prefix && line.Text.Equals("+50% base damage", StringComparison.OrdinalIgnoreCase), $"old Quality shows its effect under Prefix, got {line.Group}: {line.Text}");
        }

        private static void TestBaseStatDrops(LootDataCache cache)
        {
            var mods = AffixMods.Read().Where(m => BaseStatAffix.EffectOf(m.Modifier) != null).ToDictionary(m => m.Name);
            Check(mods.Count == 30, $"30 base-stat affixes ({mods.Count})");
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>>
            {
                ["Rare"] = new() { ["prefix"] = new[] { 1 }, ["suffix"] = new[] { 1 } }, ["Mythic"] = new() { ["prefix"] = new[] { 3 }, ["suffix"] = new[] { 3 } }
            });
            foreach (string rarity in new[] { "Rare", "Mythic" })
            foreach (int level in new[] { 1, 50, 100 })
            {
                var items = Enumerable.Range(0, rarity == "Mythic" ? 5000 : 1500).Select(s => new ItemRoller(cache).Roll(
                    new ItemRollRequest { ItemLevel = level, Rarity = rarity, AllowRollUps = false, Seed = s }, new Random(s))!).ToList();
                bool ok = true, quality = false;
                var seen = new HashSet<string>();
                foreach (var item in items)
                {
                    quality |= item.Modifications.Any(m => m.GetPrefixCategory() == ModificationPrefixCategory.Quality);
                    var mine = item.Modifications.Where(BaseStatAffix.Is).ToList();
                    ok &= mine.GroupBy(m => m.Effect).All(g => g.Count() == 1);
                    foreach (var m in mine)
                    {
                        var entry = mods[m.Name];
                        seen.Add(m.Name);
                        ok &= entry.MinLootLevel <= level && m.RolledValue >= entry.Range[0] && m.RolledValue <= entry.Range[1]
                            && entry.Slots.Contains(item is WeaponItem ? "weapon" : item.Type.ToString().ToLowerInvariant());
                    }
                }
                double Share(string e) => 100.0 * items.Count(i => i.Modifications.Any(m => AffixTemplates.Is(m, e))) / items.Count;
                Console.WriteLine($"  {rarity} level {level}: percent on {Share(BaseStatAffix.PercentEffect):0.0}% of items, flat on {Share(BaseStatAffix.FlatEffect):0.0}%");
                foreach (var ex in items.Where(i => i.Modifications.Any(BaseStatAffix.Is)).Take(3))
                    Console.WriteLine($"    {ex.Name}: {(ex is WeaponItem w ? w.FormatDamageBreakdownForDisplay() : "armor")} | " + string.Join("; ", ex.Modifications.Where(BaseStatAffix.Is).Select(m => $"{m.Name} {BaseStatAffix.Describe(m, ex)}")));
                Check(ok, $"{rarity} level {level}: right slot, range and level, one of each at most");
                Check(!quality, $"{rarity} level {level}: Quality no longer drops");
                if (rarity == "Mythic")
                    Check(mods.Values.Where(m => m.MinLootLevel <= level && (level < 100 || m.Weight > 10)).All(m => seen.Contains(m.Name)), $"level {level}: unlocked rungs drop");
            }
        }

        /// <summary>User 2026-12-30: neutral flat max life prefix, armor pieces only.</summary>
        private static void TestMaxLife(LootDataCache cache)
        {
            var mods = AffixMods.Read().Where(m => m.Family == "Max Life").ToDictionary(m => m.Name);
            Check(mods.Count == 10, $"10 max life rungs ({mods.Count})");
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>> { ["Mythic"] = new() { ["prefix"] = new[] { 3 } } });
            foreach (int level in new[] { 1, 50, 100 })
            {
                var items = Enumerable.Range(0, 4000).Select(s => new ItemRoller(cache).Roll(
                    new ItemRollRequest { ItemLevel = level, Rarity = "Mythic", AllowRollUps = false, Seed = s }, new Random(s))!).ToList();
                List<Modification> Mine(Item i) => i.Modifications.Where(m => mods.ContainsKey(m.Name)).ToList();
                var armor = items.Where(i => i is not WeaponItem).ToList();
                Console.WriteLine($"  max life, level {level}: {100.0 * armor.Count(i => Mine(i).Count > 0) / armor.Count:0.0}% of Mythic armor");
                Check(items.OfType<WeaponItem>().All(w => Mine(w).Count == 0), $"level {level}: never on a weapon");
                Check(armor.Any(i => Mine(i).Count == 1) && armor.All(i => Mine(i).Count <= 1), $"level {level}: at most one rung per piece");
                Check(armor.SelectMany(Mine).All(m => mods[m.Name].MinLootLevel <= level && m.RolledValue >= mods[m.Name].Range[0] && m.RolledValue <= mods[m.Name].Range[1]), $"level {level}: rung and range fit");
            }

            var template = cache.Modifications.First(m => m.Name == "Immortal");
            Item Piece(Item item)
            {
                item.Modifications.Add(new Modification { Name = template.Name, PrefixCategory = template.PrefixCategory, Effect = template.Effect, CrossWire = template.CrossWire, MinValue = 450, MaxValue = 600, RolledValue = 525 });
                return item;
            }
            var hero = new Character("LifeHero", 1);
            int before = hero.GetEffectiveMaxHealth();
            var head = Piece(new HeadItem("Cap", 1, 0));
            hero.EquipItem(head, "head");
            Check(hero.GetEffectiveMaxHealth() - before == 525, $"one piece: +525 max HP ({before} -> {hero.GetEffectiveMaxHealth()})");
            hero.EquipItem(Piece(new FeetItem("Boots", 1, 0)), "feet");
            Check(hero.GetEffectiveMaxHealth() - before == 1050, "two pieces add up");
            hero.UnequipItem("head");
            Check(hero.GetEffectiveMaxHealth() - before == 525 && hero.CurrentHealth <= hero.GetEffectiveMaxHealth(), "taking a piece off takes its max HP away");
            string text = RPGGame.UI.RuleText.AffixLine(head.Modifications[0], head);
            Check(text.Contains("525") && text.Contains("max HP", StringComparison.OrdinalIgnoreCase), $"item text ({text})");
            foreach (int level in new[] { 1, 10, 30, 50, 70, 90 })
                Console.WriteLine($"  hero level {level}: {new Character("L", level).GetEffectiveMaxHealth()} max HP before gear");
        }

        /// <summary>User 2026-12-30: base armor is just armor in the draft; attributes come only from affixes.</summary>
        private static void TestBaseAttributesOff(LootDataCache cache)
        {
            var labels = new[] { "Strength", "Agility", "Technique", "Intelligence" };
            string draft = JsonLoader.FindGameDataFile(System.IO.Path.Combine("Patches", "Balance", SetId + ".json"))!;
            using (var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(draft)))
                Check(!doc.RootElement.GetProperty("lootSystem").GetProperty("itemGeneration").GetProperty("baseAttributes").GetBoolean(), "off in the draft patch");
            var armor = Enumerable.Range(0, 1500).Select(s => new ItemRoller(cache).Roll(new ItemRollRequest { ItemLevel = 80, Rarity = "Common", AllowRollUps = false, Seed = s }, new Random(s))!)
                .Where(i => i is not WeaponItem && i.StatBonuses.Count == 0 && i.BaseStrength + i.BaseAgility + i.BaseTechnique + i.BaseIntelligence > 0).ToList();
            Check(armor.Count > 200, $"base armor with catalog attributes to test on ({armor.Count})");
            int Worn(Item item)
            {
                var hero = new Character("BaseHero", 1);
                int Sum() => hero.GetEffectiveStrength() + hero.GetEffectiveAgility() + hero.GetEffectiveTechnique() + hero.GetEffectiveIntelligence();
                int bare = Sum();
                switch (item)
                {
                    case HeadItem h: hero.Equipment.Head = h; break;
                    case ChestItem c: hero.Equipment.Body = c; break;
                    case LegsItem l: hero.Equipment.Legs = l; break;
                    case FeetItem f: hero.Equipment.Feet = f; break;
                }
                return Sum() - bare;
            }
            bool Shows(Item item) => RPGGame.UI.Avalonia.Renderers.Helpers.ItemStatContributionCollector.Collect(item).Any(s => labels.Contains(s.Label));
            using (new MaterialStatsSwitch(false))
            {
                using (new BaseAttributesSwitch(false))
                {
                    Check(armor.All(i => Worn(i) == 0), "off: worn base armor adds no attribute");
                    Check(armor.All(i => !Shows(i)), "off: item text lists none");
                    var piece = armor[0];
                    piece.StatBonuses.Add(new StatBonus { Name = "of Might", StatType = "STR", Value = 7, Flat = true });
                    Check(Worn(piece) == 7 && Shows(piece), "off: an attribute affix still counts and shows");
                    piece.StatBonuses.Clear();
                }
                using (new BaseAttributesSwitch(true))
                    Check(armor.All(i => Worn(i) >= i.BaseStrength && Shows(i)), "on (other patches): unchanged");
            }
        }

        /// <summary>User 2026-12-30: the draft's base armor asks for 60% of the shared catalog's attribute requirements.</summary>
        private static void TestArmorRequirements()
        {
            List<(string Name, Dictionary<string, int> Needs)> Read(string path) // by position: a few pieces share a name
            {
                using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path));
                return doc.RootElement.EnumerateArray().Where(r => r.TryGetProperty("attributeRequirements", out var q) && q.ValueKind == System.Text.Json.JsonValueKind.Object)
                    .Select(r => (r.GetProperty("slot").GetString() + "|" + r.GetProperty("name").GetString(),
                        r.GetProperty("attributeRequirements").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32()))).ToList();
            }
            string own = CardSet.FilePath("Armor.json")!;
            var draft = Read(own);
            var shared = Read(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(own)!, "..", "..", "Armor.json"));
            Check(draft.Count == shared.Count && draft.Count > 200 && shared.Zip(draft).All(p => p.First.Name == p.Second.Name && p.First.Needs.Count == p.Second.Needs.Count
                && p.First.Needs.All(r => p.Second.Needs[r.Key] == Math.Max(1, r.Value * 6 / 10))), $"base armor asks for 60% ({draft.Count} pieces)");
        }

        /// <summary>User 2026-12-30: neutral flat attribute suffixes on every slot, in place of the percent ones.</summary>
        private static void TestFlatAttributes(LootDataCache cache)
        {
            var codes = new[] { "STR", "AGI", "TEC", "INT" };
            var mods = AffixMods.Read().Where(m => AffixMods.FlatAttribute(m.Modifier) != null).ToDictionary(m => m.Name);
            Check(mods.Count == 40 && codes.All(c => mods.Values.Count(m => AffixMods.FlatAttribute(m.Modifier) == c) == 10), $"10 rungs for each attribute ({mods.Count})");
            Check(mods.Values.Where(m => AffixMods.FlatAttribute(m.Modifier) == "TEC").Max(m => m.Range[1]) == 25 && mods.Values.Where(m => AffixMods.FlatAttribute(m.Modifier) == "STR").Max(m => m.Range[1]) == 55, "TECH tops out at 25, the others at 55");
            using (new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>> { ["Mythic"] = new() { ["suffix"] = new[] { 3 } } }))
                foreach (int level in new[] { 1, 50, 100 })
                {
                    var items = Enumerable.Range(0, 5000).Select(s => new ItemRoller(cache).Roll(
                        new ItemRollRequest { ItemLevel = level, Rarity = "Mythic", AllowRollUps = false, Seed = s }, new Random(s))!).ToList();
                    List<StatBonus> Mine(Item i) => i.StatBonuses.Where(b => codes.Contains(b.StatType)).ToList();
                    var lines = items.SelectMany(Mine).ToList();
                    double Share(IEnumerable<Item> of) => 100.0 * of.Count(i => Mine(i).Count > 0) / of.Count();
                    Console.WriteLine($"  attributes, level {level}: {Share(items.Where(i => i is WeaponItem)):0}% of Mythic weapons, {Share(items.Where(i => i is not WeaponItem)):0}% of armor; "
                        + string.Join(", ", codes.Select(c => $"{c} {lines.Count(b => b.StatType == c)}")));
                    Check(lines.All(b => b.Flat && mods.TryGetValue(b.Name, out var m) && m.MinLootLevel <= level && b.Value >= m.Range[0] && b.Value <= m.Range[1]), $"level {level}: only the flat rungs, in range (no old percent suffix)");
                    Check(items.All(i => Mine(i).GroupBy(b => b.StatType).All(g => g.Count() == 1)) && items.Any(i => Mine(i).Count > 1), $"level {level}: one rung per attribute, different ones can share an item");
                    Check(items.Where(i => Mine(i).Count > 0).Select(i => i.Type).Distinct().Count() == 5, $"level {level}: weapons and all armor");
                    var seen = lines.Select(b => b.Name).ToHashSet();
                    Check(mods.Values.Where(m => m.MinLootLevel <= level && (level < 100 || m.Weight > 5)).All(m => seen.Contains(m.Name)), $"level {level}: unlocked rungs drop");
                }

            foreach (string code in codes)
            {
                var hero = new Character("StatHero", 20);
                int Now() => code switch { "STR" => hero.GetEffectiveStrength(), "AGI" => hero.GetEffectiveAgility(), "TEC" => hero.GetEffectiveTechnique(), _ => hero.GetEffectiveIntelligence() };
                int own = Now();
                StatBonus Line(double value, bool flat) => new() { Name = flat ? "of Test" : "of Old", StatType = code, Value = value, Flat = flat };
                var head = new HeadItem("Cap", 1, 0) { StatBonuses = { Line(20, true) } };
                hero.Equipment.Head = head;
                Check(Now() == own + 20, $"{code}: +20 is 20 points ({own} -> {Now()})");
                hero.Equipment.Feet = new FeetItem("Boots", 1, 0) { StatBonuses = { Line(100, false) } };
                Check(Now() == own * 2 + 20, $"{code}: an old percent line still works and does not multiply it ({Now()})");
                var animal = AnimalAffixes.Eligible(head).First(a => !a.IsDouble);
                head.Animal = animal.Name;
                Check(Now() == own * 2 + 24, $"{code}: {animal.Name} makes it +24 ({Now()})");
                string text = RPGGame.UI.Avalonia.Renderers.Helpers.ItemAffixBreakdown.Of(head).First(a => a.Name == "of Test").Text;
                Check(text.StartsWith("+20 ") && !text.Contains('%'), $"{code}: item text ({text})");
                string json = System.Text.Json.JsonSerializer.Serialize(head.StatBonuses[0]);
                Check(System.Text.Json.JsonSerializer.Deserialize<StatBonus>(json)!.Flat && head.StatBonuses[0].CloneForItemInstance().Flat
                    && !System.Text.Json.JsonSerializer.Deserialize<StatBonus>("{\"StatType\":\"STR\",\"Value\":5}")!.Flat, $"{code}: saves keep it flat, old saves stay percent");
            }
        }

        /// <summary>User 2026-12-30: with 2+ Bone worn, a hit that hurts gives 1d(n x Bone worn) block: taken before armor, lasts one turn.</summary>
        private static void TestBoneBlock(LootDataCache cache)
        {
            Modification Mod(string name)
            {
                var t = cache.Modifications.First(m => m.Name == name);
                return new Modification { Name = t.Name, Effect = t.Effect, CrossWire = t.CrossWire, MinValue = t.MinValue, MaxValue = t.MaxValue, RolledValue = t.MinValue };
            }
            Item Bone(Item i, params string[] mods)
            {
                i.Material = "Bone";
                i.Modifications.AddRange(mods.Select(Mod));
                return i;
            }
            var rungs = AffixMods.Read().Where(m => m.Family == "Bone Block").ToList();
            Check(rungs.Count == 4 && rungs.Select(m => (int)m.Range[0]).SequenceEqual(new[] { 1, 2, 3, 4 }), $"4 block rungs ({rungs.Count})");

            var bite = new RPGGame.Action { Name = "BITE", Type = ActionType.Attack, Target = TargetType.SingleTarget, DamageMultiplier = 1.0, Length = 1, Advanced = new AdvancedMechanicsProperties() };
            (Character Hero, Enemy Foe) Pair(int strength, int gear, params string[][] pieces)
            {
                var h = new Character("BoneHero", 1);
                h.Equipment.Head = (HeadItem)Bone(new HeadItem("Cap", 1, gear) { DefenseRolled = true }, pieces[0]);
                if (pieces.Length > 1)
                    h.Equipment.Body = (ChestItem)Bone(new ChestItem("Coat", 1, 0), pieces[1]);
                if (pieces.Length > 2)
                    h.Equipment.Legs = (LegsItem)Bone(new LegsItem("Greaves", 1, 0), pieces[2]);
                RPGGame.Combat.Rules.RuleBook.Invalidate();
                CrossWires.ResetFight(h);
                var f = TestDataBuilders.Enemy().WithName("Foe").WithLevel(1).Build();
                f.Strength = strength;
                return (h, f);
            }
            int Block(Character h) => Stores.Get(h, BlockPool.Id);

            // Real enemy swings: a swing that hurts gives each affix's die as block; later swings take from it first.
            double Fight(string name, int hits, int[] dice, params string[][] pieces)
            {
                var (hero, foe) = Pair(1, 0, pieces);
                bite.Advanced.MultiHitCount = hits;
                var faces = new HashSet<int>();
                int hurt = 0, full = 0, kept = 0;
                bool steady = true;
                for (int i = 0; i < 2000 && hurt < 250; i++)
                {
                    int hp = hero.CurrentHealth = hero.GetEffectiveMaxHealth(), had = Block(hero);
                    string log = string.Join("\n", ActionExecutor.ExecuteActionWithStatusEffectsColored(foe, hero, null, null, bite).Item2.Select(l => string.Concat(l.Select(p => p.Text))));
                    int lost = hp - hero.CurrentHealth;
                    var took = System.Text.RegularExpressions.Regex.Match(log, @"BoneHero's block takes (\d+) damage");
                    int taken = took.Success ? int.Parse(took.Groups[1].Value) : 0;
                    var gains = System.Text.RegularExpressions.Regex.Matches(log, @"1d(\d+): (\d+)").Select(m => (Roll: int.Parse(m.Groups[2].Value), Die: int.Parse(m.Groups[1].Value))).ToList();
                    var gained = System.Text.RegularExpressions.Regex.Match(log, @"BoneHero gains (\d+) block");
                    int best = gains.Count == 0 ? 0 : gains.Max(g => g.Roll);
                    kept += best;
                    steady &= gained.Success == (gains.Count > 0) && (!gained.Success || int.Parse(gained.Groups[1].Value) == best);
                    steady &= Block(hero) == had - taken + best;
                    if (lost > 0)
                    {
                        hurt++;
                        steady &= taken == had && gains.Select(g => g.Die).SequenceEqual(dice);
                        if (gains.Count > 0)
                            faces.Add(gains[0].Roll);
                    }
                    else
                    {
                        steady &= gains.Count == 0;
                        if (taken > 0)
                            full++;
                    }
                }
                Check(hurt == 250 && steady, $"{name}: block is spent first, and only a swing that hurts gives more ({hurt} hurt, {full} fully blocked)");
                Check(dice.Length == 0 ? faces.Count == 0 : faces.Count == dice[0] && faces.Min() == 1 && faces.Max() == dice[0], $"{name}: gains 1d{(dice.Length == 0 ? 0 : dice[0])} ({string.Join(",", faces.OrderBy(f => f))})");
                if (dice.Length > 0 && dice[0] >= 12)
                    Check(full > 0, $"{name}: block can take a whole swing ({full})");
                return (double)kept / Math.Max(1, hurt);
            }
            var none = Array.Empty<string>();
            Fight("1 Bone piece", 1, Array.Empty<int>(), new[] { "Unbroken Bone" });
            foreach (int hits in new[] { 1, 3 })
            {
                Fight($"rung 1, 2 Bone, {hits}-hit", hits, new[] { 2 }, new[] { "Buffered Bone" }, none);
                Fight($"rungs 2 and 1, 3 Bone, {hits}-hit", hits, new[] { 6, 3 }, new[] { "Shielded Bone" }, new[] { "Buffered Bone" }, none);
                Fight($"rung 4, 3 Bone, {hits}-hit", hits, new[] { 12 }, new[] { "Unbroken Bone" }, none, none);
            }
            // More pieces with the affix: the same ceiling, a better chance to reach it (1d12: 6.5 on average, best of 3: 9.5).
            double one = Fight("1 of 3 with rung 4", 1, new[] { 12 }, new[] { "Unbroken Bone" }, none, none);
            double three = Fight("3 of 3 with rung 4", 1, new[] { 12, 12, 12 }, new[] { "Unbroken Bone" }, new[] { "Unbroken Bone" }, new[] { "Unbroken Bone" });
            Check(one is > 5 and < 8 && three is > 8.5 and < 10.5, $"three dice keep the highest: {three:0.0} block a trigger against {one:0.0} with one");
            bite.Advanced.MultiHitCount = 1;

            // Order: block, then armor on the rest, then health.
            {
                var (hero, foe) = Pair(60, 100, none);
                int Hit(HitEvents.SwingBlock? b) => RPGGame.Combat.Calculators.DamageCalculator.CalculateDamage(foe, hero, bite, 1.0, 0, 10, block: b);
                int plain = Hit(null), raw = plain + RPGGame.Combat.Calculators.DamageCalculator.LastArmorReduced;
                bool order = true;
                for (int have = 0; have <= raw + 3; have++)
                {
                    BlockPool.Reset(hero);
                    Stores.Add(hero, BlockPool.Id, have);
                    int dealt = Hit(new HitEvents.SwingBlock(foe, hero)), left = Math.Max(0, raw - have);
                    int after = RPGGame.Combat.Calculators.ClassDefenseCalculator.ApplyIncoming(hero, left, false).Remaining;
                    int expected = after > 0 ? Math.Max(after, Math.Min(left, have > 0 ? GameConfiguration.Instance.Combat.MinimumDamage : left)) : 0;
                    if (have == 0)
                        expected = plain;
                    order &= dealt == expected && Block(hero) == Math.Max(0, have - raw) && RPGGame.Combat.Calculators.DamageCalculator.LastArmorReduced == left - after;
                }
                Check(raw > plain && order, $"block, then armor, then health (raw {raw}, armor alone leaves {plain})");
                BlockPool.Reset(hero);
                Stores.Add(hero, BlockPool.Id, 5);
                Hit(null);
                Check(Block(hero) == 5, "a preview does not spend block");
                Stores.Add(hero, HitEvents.WardStore, 1);
                Check(new HitEvents.SwingBlock(foe, hero).Take(10) == 10 && Block(hero) == 5, "a warded hit leaves block alone");
            }

            // One turn: through the hero's next turn and at least one more enemy action.
            {
                var (hero, foe) = Pair(1, 0, none);
                void HeroTurn() => BlockPool.OnHeroTurnStart(hero);
                void FoeActs() => HeroEventHub.OnEnemyAct(foe, hero);
                Stores.Add(hero, BlockPool.Id, 4);
                HeroTurn();
                Check(Block(hero) == 4, "block lasts through the hero's next turn");
                Check(RPGGame.UI.Avalonia.Layout.StatusEffectDisplayLines.Build(hero, hero).Contains("Block x4"), "the status list shows it");
                FoeActs();
                Check(Block(hero) == 4, "and is up for the enemy's next action");
                Stores.Add(hero, BlockPool.Id, 3);
                HeroTurn();
                Check(Block(hero) == 3, "then it ends; newer block stays");
                HeroTurn();
                HeroTurn();
                Check(Block(hero) == 3, "extra hero turns before the enemy acts do not end it");
                FoeActs();
                HeroTurn();
                Check(Block(hero) == 0, "it ends once the enemy has acted");
                Stores.Add(hero, BlockPool.Id, 4);
                CrossWires.ResetFight(hero);
                Check(Block(hero) == 0, "a new fight starts without block");
            }
            var text = RPGGame.UI.RuleText.AffixLines(Bone(new HeadItem("Cap", 1, 0), "Shielded Bone"));
            Check(text.Count == 1 && text[0] == "Bone with 2+ bone pieces worn: roll 1d(2 x bone pieces worn) and gain that much block for 1 turn (only your highest roll counts)", $"block card text ({string.Join(" / ", text)})");
        }

        /// <summary>User 2026-12-30: neutral % max life suffix, armor pieces only, in place of Vigor.</summary>
        private static void TestLifePercent(LootDataCache cache)
        {
            var mods = AffixMods.Read().Where(m => m.Family == "Life Percent").ToDictionary(m => m.Name);
            Check(mods.Count == 10, $"10 life percent rungs ({mods.Count})");
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>> { ["Mythic"] = new() { ["suffix"] = new[] { 3 } } });
            foreach (int level in new[] { 1, 100 })
            {
                var items = Enumerable.Range(0, 4000).Select(s => new ItemRoller(cache).Roll(
                    new ItemRollRequest { ItemLevel = level, Rarity = "Mythic", AllowRollUps = false, Seed = s }, new Random(s))!).ToList();
                List<StatBonus> Health(Item i) => i.StatBonuses.Where(b => b.StatType == "Health").ToList();
                var armor = items.Where(i => i is not WeaponItem).ToList();
                Console.WriteLine($"  life percent, level {level}: {100.0 * armor.Count(i => Health(i).Count > 0) / armor.Count:0.0}% of Mythic armor");
                Check(items.OfType<WeaponItem>().All(w => Health(w).Count == 0), $"level {level}: no health suffix on a weapon");
                Check(armor.Any(i => Health(i).Count == 1) && armor.All(i => Health(i).Count <= 1), $"level {level}: at most one rung per piece");
                Check(armor.SelectMany(Health).All(b => mods.TryGetValue(b.Name, out var m) && m.MinLootLevel <= level && b.Value >= m.Range[0] && b.Value <= m.Range[1]), $"level {level}: only the new rungs, in range (Vigor is gone)");
            }

            Item Piece(Item item, double pct)
            {
                item.StatBonuses.Add(new StatBonus { Name = "of Life", StatType = "Health", Value = pct });
                return item;
            }
            var hero = new Character("LifeHero", 1);
            int own = hero.GetEffectiveMaxHealth();
            var head = Piece(new HeadItem("Cap", 1, 0), 100);
            hero.EquipItem(head, "head");
            Check(hero.GetEffectiveMaxHealth() == own * 2, $"+100% doubles the hero's own max HP ({own} -> {hero.GetEffectiveMaxHealth()})");
            hero.EquipItem(Piece(new FeetItem("Boots", 1, 0), 50), "feet");
            Check(hero.GetEffectiveMaxHealth() == own * 5 / 2, "+100% and +50% add up");
            head.Modifications.Add(new Modification { Name = "Immortal", PrefixCategory = "ADJECTIVE", Effect = CrossWires.RuleEffect, CrossWire = "WHILE -> MAXHP {n}", MinValue = 500, MaxValue = 500, RolledValue = 500 });
            hero.EquipItem(head, "head");
            RPGGame.Combat.Rules.RuleBook.Invalidate();
            Check(hero.GetEffectiveMaxHealth() == own * 5 / 2 + 500, $"the flat prefix is not multiplied ({hero.GetEffectiveMaxHealth()})");
            Check(AnimalAffixes.Eligible(head).Any(a => a.Name == "Ox"), "the Ox still finds a health line");
            string text = RPGGame.UI.Avalonia.Renderers.Helpers.ItemAffixBreakdown.Of(head).First(a => a.Name == "of Life").Text;
            Check(text.Contains("+100%") && text.Contains("health", StringComparison.OrdinalIgnoreCase), $"item text ({text})");
        }

        /// <summary>User 2026-12-30: actions from the class skill trees don't roll on items.</summary>
        private static void TestTreeActions(LootDataCache cache)
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            bool old = cfg.SkillTreeActionsOnItems;
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>> { ["Common"] = new() { ["action"] = new[] { 1 } } });
            HashSet<string> Actions() => Enumerable.Range(0, 3000).SelectMany(s => new ItemRoller(cache).Roll(
                new ItemRollRequest { ItemLevel = 20, Rarity = "Common", AllowRollUps = false, Seed = s }, new Random(s))!.ActionBonuses).Select(a => a.Name).ToHashSet();
            try
            {
                cfg.SkillTreeActionsOnItems = true;
                Check(Actions().Contains("WAR CRY"), "on: tree actions roll on items");
                cfg.SkillTreeActionsOnItems = false;
                var rolled = Actions();
                var tree = rolled.Where(SkillTreeService.IsTreeActionName).ToList();
                Check(tree.Count == 0, $"off: no tree action rolls ({string.Join(", ", tree)})");
                Check(rolled.Contains("CRUSH") && rolled.Contains("HEAVY BLOW"), $"other actions still roll ({rolled.Count} different)");
            }
            finally
            {
                cfg.SkillTreeActionsOnItems = old;
            }
        }

        /// <summary>User 2026-12-30: weapons roll own class, hybrid or neutral actions; armor neutral only.</summary>
        private static void TestActionsByWeaponType(LootDataCache cache)
        {
            var cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
            bool old = cfg.ActionsByWeaponType;
            using var slots = new AffixSlotSwitch(new Dictionary<string, Dictionary<string, int[]>> { ["Mythic"] = new() { ["action"] = new[] { 3 } } });
            List<Item> Roll() => Enumerable.Range(0, 3000).Select(s => new ItemRoller(cache).Roll(
                new ItemRollRequest { ItemLevel = 40, Rarity = "Mythic", AllowRollUps = false, Seed = s }, new Random(s))!).ToList();
            bool Fits(Item item, string action)
            {
                var tags = ActionLoader.GetActionData(action)?.Tags;
                return GearActionPools.IsNeutral(tags) || item is WeaponItem w && GearActionPools.IsClassAction(tags, w.WeaponType);
            }
            try
            {
                cfg.ActionsByWeaponType = false;
                Check(Roll().Any(i => i.ActionBonuses.Any(a => !Fits(i, a.Name))), "off: any item rolls any class's action");
                cfg.ActionsByWeaponType = true;
                var items = Roll();
                var wrong = items.SelectMany(i => i.ActionBonuses.Where(a => !Fits(i, a.Name)).Select(a => $"{a.Name} on {i.Name}")).ToList();
                Check(wrong.Count == 0, $"on: no action from another class ({string.Join(", ", wrong.Take(3))})");
                Check(items.All(i => i.ActionBonuses.Count == 3), "every Mythic still fills its three action slots");
                foreach (var type in new[] { WeaponType.Mace, WeaponType.Sword, WeaponType.Dagger, WeaponType.Wand })
                {
                    var rolled = items.OfType<WeaponItem>().Where(w => w.WeaponType == type).SelectMany(w => w.ActionBonuses).Select(a => ActionLoader.GetActionData(a.Name)?.Tags).ToList();
                    Check(rolled.Any(t => t != null && t.Contains("hybrid")) && rolled.Any(GearActionPools.IsNeutral)
                        && rolled.Any(t => t != null && t.Contains("class")), $"{type}: rolls class, hybrid and neutral actions");
                }

                var hero = new Character("FirstCardHero", 1);
                hero.Equipment.Weapon = new WeaponItem("Club", 1, 5, 1.0, WeaponType.Mace);
                var first = new ItemRoller(cache).Roll(new ItemRollRequest { ItemLevel = 1, Rarity = "Mythic", Slot = "head", Hero = hero, Seed = 1 }, new Random(1))!;
                Check(first.ActionBonuses.Any(a => a.Name == "CRUSH"), "the hero's first card still lands on armor");
            }
            finally
            {
                cfg.ActionsByWeaponType = old;
            }
        }

        /// <summary>Real enemy swings (user 2026-12-30): each swing that lands gives armor, hits wear it before gear armor, and a multi-hit triggers it once.</summary>
        private static void TestArmorGainLive(LootDataCache cache)
        {
            var knit = cache.Modifications.First(m => m.Name == "Plated Bone");
            foreach (int gear in new[] { 0, 6 })
            foreach (int hits in new[] { 1, 3 })
            {
                string name = $"gear {gear}, {hits}-hit swings";
                var hero = new Character("BoneHero", 1);
                hero.Equipment.Head = new HeadItem("Cap", 1, gear) { DefenseRolled = true, Material = "Bone", Modifications = { new Modification { Name = knit.Name, Effect = knit.Effect, CrossWire = knit.CrossWire, MinValue = 3, MaxValue = 3, RolledValue = 3 } } };
                RPGGame.Combat.Rules.RuleBook.Invalidate();
                var foe = TestDataBuilders.Enemy().WithName("Foe").WithLevel(1).Build();
                foe.Strength = 30;
                var bite = new Action { Name = "BITE", Type = ActionType.Attack, Target = TargetType.SingleTarget, DamageMultiplier = 1.0, Length = 1, Advanced = new AdvancedMechanicsProperties { MultiHitCount = hits } };
                CrossWires.ResetFight(hero);
                int worn = hero.GetMaxArmor(), landed = 0, wornOff = 0;
                bool steady = true;
                for (int i = 0; i < 300 && landed < 10; i++)
                {
                    int hp = hero.CurrentHealth = hero.GetEffectiveMaxHealth(), before = hero.GetMaxArmor();
                    hero.LastHitArmorLost = 0;
                    ActionExecutor.ExecuteAction(foe, hero, null, null, bite);
                    bool hit = hero.CurrentHealth < hp;
                    if (hit)
                        landed++;
                    wornOff += hero.LastHitArmorLost;
                    steady &= hero.GetMaxArmor() == before + (hit ? 3 : 0) - hero.LastHitArmorLost;
                }
                Check(landed == 10 && steady && wornOff >= 9, $"{name}: +3 armor per swing that lands, less the wear ({landed} landed, {wornOff} worn off, armor {worn} -> {hero.GetMaxArmor()})");
                Check(hero.ArmorWear <= Math.Min(worn, 1), $"{name}: after the first hit fight armor takes the wear ({hero.ArmorWear} gear armor worn)");
                CrossWires.ResetFight(hero);
                int start = hero.GetMaxArmor();
                Check(start == worn - hero.ArmorWear, $"{name}: the next fight starts without it ({start})");
            }
        }

        private static void TestArmorGain(LootDataCache cache)
        {
            var hero = new Character("BoneHero", 1);
            var plated = cache.Modifications.First(m => m.Name == "Plated Bone");
            hero.Equipment.Head = new HeadItem("Cap", 1, 0) { Material = "Bone", Modifications = { new Modification { Name = plated.Name, Effect = plated.Effect, CrossWire = plated.CrossWire, MinValue = 3, MaxValue = 3, RolledValue = 3 } } };
            hero.Equipment.Body = new ChestItem("Coat", 1, 0) { Material = "Bone" };
            hero.Equipment.Legs = new LegsItem("Greaves", 1, 0) { Material = "Iron" };
            RPGGame.Combat.Rules.RuleBook.Invalidate();
            var foe = new Character("Foe", 1);
            var action = new Action { Name = "BITE", Type = ActionType.Attack };
            void Hit() => MaterialSetController.DispatchCombatEvent(hero, new CombatEvent(CombatEventType.ActionHit, foe) { Target = hero, Damage = 5, Action = action }, action, takeHitOnly: true);

            int Full() => hero.Health.GetEffectiveArmor();
            int before = Full();
            Hit();
            Check(Full() == before + 6, $"3 armor x 2 Bone pieces when hit ({before} -> {Full()})");
            Hit();
            Check(Full() == before + 12, $"each hit adds more ({Full()})");
            Stores.ResetFightCounters(hero);
            Check(Full() == before, "gone after the fight");
            var text = RPGGame.UI.RuleText.AffixLines(hero.Equipment.Head);
            Check(text.Count == 1 && text[0] == "Bone: +3 armor per bone piece worn for the fight", $"card text ({string.Join(" / ", text)})");
        }
    }
}
