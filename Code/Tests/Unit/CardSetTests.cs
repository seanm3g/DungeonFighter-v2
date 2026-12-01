using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using RPGGame;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using System.Collections.Generic;
using RPGGame.Data;
using RPGGame.Data.ItemGeneration;
using RPGGame.Tests;

namespace RPGGame.Tests.Unit
{
    /// <summary>Card sets and bare card lines (2026-11-27, Documentation/CARD_REDESIGN_2026-11-27.md).</summary>
    public static class CardSetTests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "redesign-2026-11-27";

        public static void RunAllTests()
        {
            Console.WriteLine("=== Card Set Tests ===\n");
            _run = _passed = _failed = 0;
            MaterialBuildsLoader.Reload();

            TestBareLines();
            TestBareDescribe();
            TestRedesignLinesParse();
            TestRedesignAliasesResolve();
            TestSelfCostFiresCard();
            TestStatusApplyFeedsCard();
            TestEnemyCardHearsStatusApply();
            TestFullestKey();
            TestStoreFullFiresCard();
            TestCardConditionsAndGates();
            TestGroundUpPlainStarterIsRequired();
            TestFirstDropCarriesFirstCard();
            TestBaseModifiersFireOnMaterial();

            TestBase.PrintSummary("Card Set Tests", _run, _passed, _failed);
        }

        private static void TestBareLines()
        {
            TestBase.SetCurrentTestName(nameof(TestBareLines));
            var rules = ActionRules.ParseWritten("-> APPLY stagger 1; IF SLOTSLEFT=0 -> APPLY stagger 2; ONCE -> NEXTROLL 20; ONCOMBO -> STRIP strip_stop 1", "BARE TEST");
            TestBase.AssertEqual(4, rules.Count, "all four lines parse", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(rules.Take(3).All(r => r.When == "ONCONNECT" && r.Bare), "event-less lines read as ONCONNECT", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(rules[3].When == "ONCOMBO" && !rules[3].Bare, "a named event stays", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(rules[2].Once, "ONCE gate kept", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(CrossWireRule.Parse("-> APPLY stagger 1") == null, "item / skill rules still need an event", ref _run, ref _passed, ref _failed);
        }

        private static void TestBareDescribe()
        {
            TestBase.SetCurrentTestName(nameof(TestBareDescribe));
            var rules = ActionRules.ParseWritten("-> APPLY stagger 1; ONCONNECT -> APPLY stagger 1", "BARE DESCRIBE");
            string bare = CrossWires.Describe(rules[0]), named = CrossWires.Describe(rules[1]);
            TestBase.AssertTrue(bare.Length > 0 && !bare.Contains(':') && named.Contains(':'), $"bare line reads as the plain effect ('{bare}' vs '{named}')", ref _run, ref _passed, ref _failed);
        }

        private static string? SetFile(string name)
        {
            string path = GameConstants.GetGameDataFilePath(Path.Combine(CardSet.Folder, SetId, name));
            return File.Exists(path) ? path : null;
        }

        private static void TestRedesignLinesParse()
        {
            TestBase.SetCurrentTestName(nameof(TestRedesignLinesParse));
            string? path = SetFile("Actions.json");
            TestBase.AssertTrue(path != null, "redesign card set is present", ref _run, ref _passed, ref _failed);
            if (path == null)
                return;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            int lines = 0;
            foreach (var row in doc.RootElement.EnumerateArray())
            {
                string name = row.GetProperty("action").GetString() ?? "";
                if (!row.TryGetProperty("rules", out var r) || r.ValueKind != JsonValueKind.String)
                    continue;
                string text = r.GetString() ?? "";
                var parts = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                var parsed = ActionRules.ParseWritten(text, name);
                lines += parts.Length;
                foreach (string part in parts)
                {
                    string line = ActionRules.WithDefaultEvent(part, out _);
                    TestBase.AssertTrue(CrossWireRule.Parse(line, name) != null, $"{name}: '{part}' parses", ref _run, ref _passed, ref _failed);
                }
                TestBase.AssertEqual(parts.Length, parsed.Count, $"{name}: every line kept", ref _run, ref _passed, ref _failed);
            }
            TestBase.AssertTrue(lines >= 60, $"set has its rule lines ({lines})", ref _run, ref _passed, ref _failed);
        }

        private static void TestRedesignAliasesResolve()
        {
            TestBase.SetCurrentTestName(nameof(TestRedesignAliasesResolve));
            string? actions = SetFile("Actions.json"), aliases = SetFile("ActionAliases.json");
            if (actions == null || aliases == null)
                return;
            using var doc = JsonDocument.Parse(File.ReadAllText(actions));
            var names = doc.RootElement.EnumerateArray().Select(r => r.GetProperty("action").GetString() ?? "")
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var map = JsonSerializer.Deserialize<System.Collections.Generic.Dictionary<string, string>>(File.ReadAllText(aliases))!;
            var bad = map.Where(kv => !names.Contains(kv.Value)).Select(kv => kv.Key).ToList();
            TestBase.AssertTrue(bad.Count == 0, $"every alias points at a card in the set ({string.Join(", ", bad.Take(5))})", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(map.ContainsKey("SLAM") && map.ContainsKey("MAGIC MISSILE"), "old starters are aliased", ref _run, ref _passed, ref _failed);
        }

        /// <summary>
        /// User 2026-11-30: the weapon's plain hit (BRUTE SWING, LONG CUT, GUT STAB, ARCANE BLAST) is the only starting card;
        /// the class starter with rules (CRUSH, STRIKE, STAB, BOLT) is the first card found (tag firstcard).
        /// </summary>
        private static void TestGroundUpPlainStarterIsRequired()
        {
            TestBase.SetCurrentTestName(nameof(TestGroundUpPlainStarterIsRequired));
            string path = GameConstants.GetGameDataFilePath(Path.Combine(CardSet.Folder, "groundup-2026-11-29", "Actions.json"));
            if (!File.Exists(path))
                return;
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var rows = doc.RootElement.EnumerateArray()
                .Select(r => (Name: r.GetProperty("action").GetString() ?? "",
                              Tags: (r.TryGetProperty("tags", out var t) ? t.GetString() ?? "" : "").Split(',').Select(x => x.Trim().ToLowerInvariant()).ToHashSet(),
                              HasRules: r.TryGetProperty("rules", out var ru) && !string.IsNullOrWhiteSpace(ru.GetString())))
                .ToList();
            var expectedFirst = new Dictionary<string, string> { ["mace"] = "CRUSH", ["sword"] = "STRIKE", ["dagger"] = "STAB", ["wand"] = "BOLT" };
            foreach (var (weapon, firstName) in expectedFirst)
            {
                var mine = rows.Where(s => s.Tags.Contains("startingweapon") && s.Tags.Contains(weapon)).ToList();
                TestBase.AssertTrue(mine.Count == 1 && !mine[0].HasRules,
                    $"{weapon}: one starting card, the plain hit ({string.Join(", ", mine.Select(r => r.Name))})", ref _run, ref _passed, ref _failed);
                var first = rows.Where(s => s.Tags.Contains(WeaponCards.FirstCardTag) && s.Tags.Contains(weapon)).ToList();
                TestBase.AssertTrue(first.Count == 1 && first[0].Name == firstName && !first[0].Tags.Contains("startingweapon") && !first[0].Tags.Contains("weapon_basic"),
                    $"{weapon}: {firstName} is the first card found ({string.Join(", ", first.Select(r => r.Name))})", ref _run, ref _passed, ref _failed);
            }
        }

        /// <summary>
        /// User 2026-11-30: a new hero holds only the plain hit; their first drop with an action carries the class's first
        /// card (CRUSH for a mace), and later drops roll normally. Runs only when the active set has firstcard rows.
        /// </summary>
        private static void TestFirstDropCarriesFirstCard()
        {
            TestBase.SetCurrentTestName(nameof(TestFirstDropCarriesFirstCard));
            _ = GameConfiguration.Instance;
            ActionLoader.LoadActions();
            var menuRows = StarterCatalogItems.ResolveStarterWeaponMenuCatalogRows();
            for (int i = 0; i < menuRows.Count; i++)
            {
                if (!Enum.TryParse(menuRows[i].Type?.Trim(), ignoreCase: true, out WeaponType weaponType))
                    continue;
                string? first = WeaponCards.FirstCard(weaponType);
                if (first == null)
                    continue;
                var hero = new Character($"FirstCard_{weaponType}", 1);
                new GameInitializer().InitializeNewGame(hero, new List<Dungeon>(), weaponChoice: i + 1);
                var start = hero.ActionPool.Select(e => e.action?.Name).Where(n => n != null).Distinct().ToList();
                TestBase.AssertTrue(!start.Contains(first, StringComparer.OrdinalIgnoreCase),
                    $"{weaponType}: {first} is not a starting card ([{string.Join(", ", start)}])", ref _run, ref _passed, ref _failed);
                TestBase.AssertEqual(first, FirstCard.Due(hero), $"{weaponType}: first card is due", ref _run, ref _passed, ref _failed);

                var drop = LootGenerator.GenerateTradeUp(1, 1, weapon: false, "Uncommon", hero);
                var names = drop?.ActionBonuses.Select(a => a.Name).ToList() ?? new List<string>();
                TestBase.AssertTrue(names.Contains(first, StringComparer.OrdinalIgnoreCase),
                    $"{weaponType}: first action drop carries {first} ([{string.Join(", ", names)}])", ref _run, ref _passed, ref _failed);
                if (drop != null)
                    hero.ReceiveLoot(drop);
                TestBase.AssertTrue(FirstCard.Due(hero) == null, $"{weaponType}: later drops roll normally", ref _run, ref _passed, ref _failed);
            }
        }

        /// <summary>User 2026-11-30: every base modifier is a trigger whose WHEN is the piece's material.</summary>
        private static void TestBaseModifiersFireOnMaterial()
        {
            TestBase.SetCurrentTestName(nameof(TestBaseModifiersFireOnMaterial));
            foreach (string file in new[] { "Weapons.json", "Armor.json" })
            {
                string path = GameConstants.GetGameDataFilePath(file);
                if (!File.Exists(path))
                    continue;
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                var bad = new List<string>();
                foreach (var row in doc.RootElement.EnumerateArray())
                {
                    string text = row.TryGetProperty("modifier", out var m) ? m.GetString() ?? "" : "";
                    var lines = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    if (lines.Length == 0 || lines.Any(l => !l.StartsWith(MaterialTrigger.Token + " ", StringComparison.OrdinalIgnoreCase)))
                        bad.Add(row.GetProperty("name").GetString() ?? "?");
                }
                TestBase.AssertTrue(bad.Count == 0, $"{file}: every base modifier fires on ONMATERIAL ({string.Join(", ", bad.Take(5))})", ref _run, ref _passed, ref _failed);
            }
        }

        private static Action Card(string name, string rules) => new() { Name = name, Type = ActionType.Attack, Rules = rules };

        private static CombatEvent Hit(Actor source, Actor target, Action card) =>
            new(CombatEventType.ActionHit, source) { Target = target, Action = card };

        /// <summary>BLOOD PRICE / SCREAM: paying the card's HP cost raises ONSELFCOST, which the card hears.</summary>
        private static void TestSelfCostFiresCard()
        {
            TestBase.SetCurrentTestName(nameof(TestSelfCostFiresCard));
            var hero = new Character("Payer", 10);
            var card = Card("SELFCOST TEST", "ONSELFCOST -> ADD RAGE 2");
            int before = hero.Effects.GetMaterialKeyword("RAGE");
            using (ActionRules.BeginSwing(hero, card))
                HeroEventHub.OnSelfCost(hero, "HP");
            TestBase.AssertTrue(hero.Effects.GetMaterialKeyword("RAGE") >= before + 2, "paying HP during the swing adds RAGE", ref _run, ref _passed, ref _failed);
        }

        /// <summary>HEX: the card's own Bleed raises ONSTATUSAPPLY, its Burn line answers; the Burn it applies does not loop back.</summary>
        private static void TestStatusApplyFeedsCard()
        {
            TestBase.SetCurrentTestName(nameof(TestStatusApplyFeedsCard));
            var hero = new Character("Hexer", 10);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            var card = Card("HEX TEST", "-> APPLY bleed 1; ONSTATUSAPPLY:bleed -> APPLY burn 1; ONSTATUSAPPLY:burn -> APPLY bleed 1");
            // As in the outcome flow: one before/after snapshot per swing, published inside the swing.
            using (ActionRules.BeginSwing(hero, card))
            {
                var snap = RPGGame.Combat.StatusApplySnapshot.Take(foe);
                ActionRules.Dispatch(card, Hit(hero, foe, card), hero, foe, new List<string>());
                snap.PublishGained(hero, foe, card);
            }
            int burn = foe.BurnIntensity + foe.PendingBurnFromHits, bleed = foe.BleedIntensity + foe.PendingBleedFromHits;
            TestBase.AssertTrue(burn >= 1, $"Bleed applied on the swing applies Burn (burn {burn})", ref _run, ref _passed, ref _failed);
            TestBase.AssertTrue(bleed >= 1 && bleed <= 2, $"the ping-pong stops (bleed {bleed})", ref _run, ref _passed, ref _failed);
        }

        /// <summary>The mirror: a card an enemy swings hears its own ONSTATUSAPPLY.</summary>
        private static void TestEnemyCardHearsStatusApply()
        {
            TestBase.SetCurrentTestName(nameof(TestEnemyCardHearsStatusApply));
            var hero = new Character("Target", 10);
            var foe = new Enemy("Hexling", 10, 500, 10, 5, 5, 5);
            HeroEventHub.SetTarget(foe, hero);
            var card = Card("ENEMY HEX TEST", "-> APPLY bleed 1; ONSTATUSAPPLY:bleed -> APPLY burn 1");
            using (ActionRules.BeginSwing(foe, card))
            {
                var snap = RPGGame.Combat.StatusApplySnapshot.Take(hero);
                ActionRules.Dispatch(card, Hit(foe, hero, card), foe, hero, new List<string>());
                snap.PublishGained(foe, hero, card);
            }
            TestBase.AssertTrue(hero.BurnIntensity + hero.PendingBurnFromHits >= 1, "an enemy's card hears its own status apply", ref _run, ref _passed, ref _failed);
        }

        /// <summary>CONVERT: PER SELF FULLEST reads the fullest material store.</summary>
        private static void TestFullestKey()
        {
            TestBase.SetCurrentTestName(nameof(TestFullestKey));
            var hero = new Character("Hoarder", 10);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            hero.Effects.AddMaterialKeyword("GRIT", 6);
            var card = Card("FULLEST TEST", "-> ADD TROPHY 1 PER SELF FULLEST");
            int before = hero.Effects.GetMaterialKeyword("TROPHY");
            ActionRules.Dispatch(card, Hit(hero, foe, card), hero, foe, new List<string>());
            int gained = hero.Effects.GetMaterialKeyword("TROPHY") - before;
            TestBase.AssertTrue(gained >= 6, $"+1 per unit in the fullest store ({gained})", ref _run, ref _passed, ref _failed);
        }

        /// <summary>CONVERT: a store filling during the card's swing raises ONSTOREFULL to the card.</summary>
        private static void TestStoreFullFiresCard()
        {
            TestBase.SetCurrentTestName(nameof(TestStoreFullFiresCard));
            int full = GameConfiguration.Instance.Combat.MintStoreFullThreshold;
            if (full <= 0)
                return;
            var hero = new Character("Filler", 10);
            hero.Effects.AddMaterialKeyword("GRIT", full - 1);
            var card = Card("STOREFULL TEST", "ONSTOREFULL -> ADD TROPHY 3");
            int before = hero.Effects.GetMaterialKeyword("TROPHY");
            using (ActionRules.BeginSwing(hero, card))
                Stores.Add(hero, "GRIT", 1);
            TestBase.AssertTrue(hero.Effects.GetMaterialKeyword("TROPHY") >= before + 3, "filling a store during the swing fires the card", ref _run, ref _passed, ref _failed);
        }

        /// <summary>Card lines honour IF conditions and the ONCE gate (they used to fire unconditionally).</summary>
        private static void TestCardConditionsAndGates()
        {
            TestBase.SetCurrentTestName(nameof(TestCardConditionsAndGates));
            var hero = new Character("Gated", 10);
            var foe = new Enemy("Goblin", 10, 500, 10, 5, 5, 5);
            var low = Card("LOW HP TEST", "IF TARGET HP<30 -> ADD TROPHY 1");
            int before = hero.Effects.GetMaterialKeyword("TROPHY");
            ActionRules.Dispatch(low, Hit(hero, foe, low), hero, foe, new List<string>());
            TestBase.AssertEqual(before, hero.Effects.GetMaterialKeyword("TROPHY"), "IF TARGET HP<30 skips a healthy target", ref _run, ref _passed, ref _failed);
            var once = Card("ONCE TEST", "ONCE -> ADD CHAIN 1");
            int chain = hero.Effects.GetMaterialKeyword("CHAIN");
            ActionRules.Dispatch(once, Hit(hero, foe, once), hero, foe, new List<string>());
            ActionRules.Dispatch(once, Hit(hero, foe, once), hero, foe, new List<string>());
            int gained = hero.Effects.GetMaterialKeyword("CHAIN") - chain;
            TestBase.AssertTrue(gained >= 1 && gained < 2 + 2, $"ONCE fires once a fight (+{gained})", ref _run, ref _passed, ref _failed);
            var twice = Card("TWICE TEST", "-> ADD OMEN 1");
            int omen = hero.Effects.GetMaterialKeyword("OMEN");
            ActionRules.Dispatch(twice, Hit(hero, foe, twice), hero, foe, new List<string>());
            int one = hero.Effects.GetMaterialKeyword("OMEN") - omen;
            ActionRules.Dispatch(twice, Hit(hero, foe, twice), hero, foe, new List<string>());
            int two = hero.Effects.GetMaterialKeyword("OMEN") - omen;
            TestBase.AssertTrue(one >= 1 && two == 2 * one, $"an ungated line fires every time ({one}, {two})", ref _run, ref _passed, ref _failed);
            ActionRules.Dispatch(once, Hit(hero, foe, once), hero, foe, new List<string>());
            TestBase.AssertEqual(chain + gained, hero.Effects.GetMaterialKeyword("CHAIN"), "and stays spent", ref _run, ref _passed, ref _failed);
        }
    }
}
