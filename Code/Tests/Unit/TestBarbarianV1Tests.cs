using System;
using System.Linq;
using RPGGame;
using RPGGame.Combat.Rules;
using RPGGame.Data;
using RPGGame.Tests;
using RPGGame.Utils;
using Live = RPGGame.Tests.Unit.GroundUpCardLiveTests;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// The TEST_Barbarian_v1 tree (card set <c>test-barbarian-v1</c>, 2026-12-11; built by
    /// <c>Scripts/build-test-barbarian-v1.py</c>) through the real swing pipeline: its cards (WAR CRY, REAP, CULL, FRENZY,
    /// armed by <see cref="ArmedSwings"/>; rows 2-5 of the 2026-12-21 sheet through <see cref="BarbarianKit"/>), its passive /
    /// condition nodes, the stance armor %, and the row unlock order.
    /// </summary>
    public static class TestBarbarianV1Tests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "test-barbarian-v1";

        public static void RunAllTests()
        {
            Console.WriteLine("=== TEST_Barbarian_v1 Tests ===\n");
            _run = _passed = _failed = 0;
            string? savedSet = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            System.Environment.SetEnvironmentVariable("DF_CARD_SET", SetId);
            CardSet.ReloadCatalogs();
            try
            {
                if (SkillTreeService.Trees?.GetNode("tb-thickblood") == null)
                {
                    Check(false, "test-barbarian-v1 set not found (run Scripts/build-test-barbarian-v1.py)");
                }
                else
                {
                    UnlockOrder();
                    WarCry();
                    Frenzy();
                    Cull();
                    Reap();
                    BruteForce();
                    ThickBlood();
                    PainFuelsRage();
                    ScarredHide();
                    LastStand();
                    StanceAsWritten();
                    SkullSplitter();
                    IronJaw();
                    RecklessCharge();
                    BulwarkBlow();
                    BoneWrath();
                    BareHide();
                    TrophyHunger();
                    Heartseeker();
                    PainSharpens();
                    Shatterer();
                }
            }
            finally
            {
                Dice.SetTestRoll(null);
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", savedSet);
                CardSet.ReloadCatalogs();
            }
            TestBase.PrintSummary("TEST_Barbarian_v1 Tests", _run, _passed, _failed);
        }

        private static void Check(bool ok, string msg) => TestBase.AssertTrue(ok, msg, ref _run, ref _passed, ref _failed);
        private static void Name(string n) => TestBase.SetCurrentTestName("TestBarbarianV1 " + n);
        private static Live.Rig Make(params string[] strip) => Live.MakeWith("Mace", strip);
        private static bool PctNear(int a, int b, double want, double tol = 5) => b > 0 && Math.Abs(a * 100.0 / b - 100 - want) <= tol;

        private static void Learn(Character hero, string id, int rank)
        {
            hero.Progression.LearnedSkillRanks[id] = rank;
            RuleBook.Invalidate();
        }

        // ------------------------------------------------------------------ prerequisites

        private static void UnlockOrder()
        {
            Name("unlock order");
            var trees = SkillTreeService.Trees!;
            var r = Make("BRUTE SWING");
            var p = r.Hero.Progression;
            foreach (var id in p.LearnedSkillRanks.Keys.Where(k => k.StartsWith("tb-")).ToList())
                p.LearnedSkillRanks.Remove(id);
            var bottom = trees.GetNode("tb-act-warcry")!;
            var middle = trees.GetNode("tb-act-cull")!;
            var top = trees.GetNode("tb-act-frenzy")!;
            Check(SkillTreePrerequisites.AreMet(p, bottom), "bottom row is open");
            Check(!SkillTreePrerequisites.AreMet(p, middle), "middle row needs a bottom node");
            p.LearnedSkillRanks["tb-bruteforce"] = 1;
            Check(SkillTreePrerequisites.AreMet(p, middle), "any bottom node opens the middle row");
            Check(!SkillTreePrerequisites.AreMet(p, top), "top row needs a middle node");
            p.LearnedSkillRanks["tb-painrage"] = 1;
            Check(SkillTreePrerequisites.AreMet(p, top), "any middle node opens the top row");
            var row4 = trees.GetNode("tb-act-bulwark")!;
            var row5 = trees.GetNode("tb-shatterer")!;
            Check(!SkillTreePrerequisites.AreMet(p, row4), "row 4 needs a row 3 node");
            p.LearnedSkillRanks["tb-ironjaw"] = 1;
            Check(SkillTreePrerequisites.AreMet(p, row4) && !SkillTreePrerequisites.AreMet(p, row5), "a row 3 node opens row 4 only");
            p.LearnedSkillRanks["tb-trophy"] = 1;
            Check(SkillTreePrerequisites.AreMet(p, row5), "a row 4 node opens row 5");
        }

        // ------------------------------------------------------------------ cards

        private static void WarCry()
        {
            Name("WAR CRY");
            // Every boosted swing is BRUTE SWING at slot 2 (the same roll band each time).
            var c = Make("GUARDED SWING", "BRUTE SWING");
            Live.At(c, 1); int b = Live.At(c, 2).CardDmg("BRUTE SWING");
            foreach (var (rank, pct) in new[] { (1, 20), (2, 30), (3, 40) })
            {
                var r = Make("WAR CRY", "BRUTE SWING");
                Learn(r.Hero, "tb-act-warcry", rank);
                int hp = r.Hero.CurrentHealth;
                Live.At(r, 1);
                Check(r.Hero.CurrentHealth == hp - 1, $"WAR CRY rank {rank}: takes 1 damage ({hp} -> {r.Hero.CurrentHealth})");
                int w1 = Live.At(r, 2).CardDmg("BRUTE SWING"), w2 = Live.At(r, 2).CardDmg("BRUTE SWING"), w3 = Live.At(r, 2).CardDmg("BRUTE SWING");
                Check(PctNear(w1, b, pct) && PctNear(w2, b, pct), $"WAR CRY rank {rank}: next 2 actions +{pct}% ({b} -> {w1}, {w2})");
                Check(PctNear(w3, b, 0), $"WAR CRY rank {rank}: the 3rd action is plain ({b} -> {w3})");
            }
        }

        /// <summary>A HIT-band roll (above the plain-hit line, under the combo line) on slot 2, mid-chain.</summary>
        private const int HitBand = 10;

        /// <summary>Plays the queued re-roll as the turn loop does (a free swing on the same slot, ComboStep kept).</summary>
        private static Live.Out Reroll(Live.Rig r, int d20)
        {
            bool took = BarbarianKit.TakeReroll(r.Hero);
            Check(took, "a re-roll was queued");
            try { return Live.Go(r, d20); }
            finally { BarbarianKit.EndRerollSwing(r.Hero); }
        }

        private static void Frenzy()
        {
            Name("FRENZY");
            var r = Make("FRENZY", "BRUTE SWING");
            int hp = r.Hero.CurrentHealth;
            Live.At(r, 1);
            Check(r.Hero.CurrentHealth == hp - 5, $"FRENZY: takes 5 damage ({hp} -> {r.Hero.CurrentHealth})");
            Check(!BarbarianKit.HasPendingReroll(r.Hero), "FRENZY: its own swing earns no re-roll");
            // Armed swing 1: a HIT-band roll mid-chain lands, keeps the combo and queues a re-roll.
            var o = Live.At(r, 2, HitBand);
            Check(o.Dealt > 0 && r.Hero.ComboStep == 1 && BarbarianKit.HasPendingReroll(r.Hero),
                $"FRENZY: a HIT lands, keeps the combo and re-rolls (dealt {o.Dealt}, step {r.Hero.ComboStep}) [{o.Log}]");
            // The re-roll is the same action: it spends no charge and cannot re-roll again.
            int left = Stores.Get(r.Hero, ArmedSwings.Frenzy);
            var again = Reroll(r, HitBand);
            Check(Stores.Get(r.Hero, ArmedSwings.Frenzy) == left && !BarbarianKit.HasPendingReroll(r.Hero) && r.Hero.ComboStep == 0,
                $"FRENZY: the re-roll spends nothing and its HIT ends the chain as usual (charges {left} -> {Stores.Get(r.Hero, ArmedSwings.Frenzy)}, step {r.Hero.ComboStep}) [{again.Log}]");
            // Armed swing 2, then the 3rd action is plain again.
            Live.At(r, 2, HitBand);
            Check(BarbarianKit.HasPendingReroll(r.Hero), "FRENZY: the 2nd armed action re-rolls too");
            BarbarianKit.ClearReroll(r.Hero);
            Live.At(r, 2, HitBand);
            Check(!BarbarianKit.HasPendingReroll(r.Hero) && r.Hero.ComboStep == 0, "FRENZY: the 3rd action is plain (chain ends)");
            // A miss spends a charge without a re-roll.
            r = Make("FRENZY", "BRUTE SWING");
            Live.At(r, 1);
            Live.At(r, 2, 2);
            Check(!BarbarianKit.HasPendingReroll(r.Hero) && Stores.Get(r.Hero, ArmedSwings.Frenzy) == 1,
                $"FRENZY: a miss spends a charge without re-rolling (charges {Stores.Get(r.Hero, ArmedSwings.Frenzy)})");
        }

        // ------------------------------------------------------------------ rows 2-5 (2026-12-21 sheet)

        private static void StanceAsWritten()
        {
            Name("stance armor %");
            var combat = GameConfiguration.Instance.Combat;
            Check(StandingBlockIs(0.70, 0.70) && StandingBlockIs(1.10, 1.10) && StandingBlockIs(1.50, 1.50) && StandingBlockIs(0.50, 0.50),
                "70% / 110% / 150% / 50% armor apply as written");
            Check(StandingBlockIs(0, combat.StanceAggressiveBlock) && StandingBlockIs(1.80, combat.StanceDefensiveBlock)
                  && StandingBlockIs(2.00, combat.StanceDefensiveBlock), "0% and 180%+ stay stance markers");
            var r = Make("MAULING FLURRY");
            Live.At(r, 1);
            Check(Math.Abs(r.Hero.StandingBlockPercent - 0.70) < 1e-9, $"MAULING FLURRY sets 70% armor ({r.Hero.StandingBlockPercent})");
        }

        private static bool StandingBlockIs(double authored, double want) =>
            Math.Abs(RPGGame.Combat.Calculators.StandingBlock.ResolveAuthoredMultiplier(authored) - want) < 1e-9;

        private static void SkullSplitter()
        {
            Name("SKULL SPLITTER");
            int[] dmg = new int[4];
            foreach (int rank in new[] { 1, 2, 3 })
            {
                var r = Make("SKULL SPLITTER");
                Learn(r.Hero, "tb-act-skullsplit", rank);
                dmg[rank] = Live.At(r, 1).CardDmg("SKULL SPLITTER");
                if (rank == 1)
                {
                    Check(BarbarianKit.WearMultiplier(r.Hero) == 2, "SKULL SPLITTER: armor wear doubled after it lands");
                    BarbarianKit.OnHeroTurnStart(r.Hero);
                    Check(BarbarianKit.WearMultiplier(r.Hero) == 1, "SKULL SPLITTER: wear is normal again on your next turn");
                }
            }
            double tol = 100.0 / Math.Max(1, dmg[1]) + 1; // one damage point of rounding
            Check(PctNear(dmg[2], dmg[1], 170.0 / 140 * 100 - 100, tol) && PctNear(dmg[3], dmg[1], 200.0 / 140 * 100 - 100, tol),
                $"SKULL SPLITTER: 140% / 170% / 200% card damage by rank ({dmg[1]}, {dmg[2]}, {dmg[3]})");
        }

        private static void IronJaw()
        {
            Name("Iron Jaw");
            var plain = Make("BRUTE SWING", "BRUTE SWING");
            Live.At(plain, 2, 2);
            Check(plain.Hero.ComboStep == 0 && !BarbarianKit.HasPendingReroll(plain.Hero), "Iron Jaw: without it a miss ends the chain");
            var r = Make("BRUTE SWING", "BRUTE SWING");
            Learn(r.Hero, "tb-ironjaw", 3);
            int max = r.Hero.GetEffectiveMaxHealth(), hp = r.Hero.CurrentHealth;
            // The fixed test die is 2 for the save roll too: under max HP x 12%.
            var miss = Live.At(r, 2, 2);
            int cost = Math.Max(1, RPGGame.Combat.FixedMath.PctOf(max, 1));
            Check(r.Hero.ComboStep == 1 && BarbarianKit.HasPendingReroll(r.Hero) && r.Hero.CurrentHealth == hp - cost,
                $"Iron Jaw: a saved miss keeps the combo, re-rolls and costs 1% max HP (step {r.Hero.ComboStep}, hp {hp} -> {r.Hero.CurrentHealth}, cost {cost}) [{miss.Log}]");
            Reroll(r, 2);
            Check(r.Hero.ComboStep == 0 && !BarbarianKit.HasPendingReroll(r.Hero), "Iron Jaw: once per action (the re-roll's miss ends the chain)");
        }

        private static void RecklessCharge()
        {
            Name("RECKLESS CHARGE");
            var r = Make("RECKLESS CHARGE");
            r.Hero.ActionLabArmorBonus = 50;
            int hp = r.Hero.CurrentHealth, wear = r.Hero.ArmorWear;
            Live.At(r, 1);
            Check(r.Hero.CurrentHealth == hp - 2 && r.Hero.ArmorWear == wear + 1,
                $"RECKLESS CHARGE: takes 2 damage and 1 armor wear (hp {hp} -> {r.Hero.CurrentHealth}, wear {wear} -> {r.Hero.ArmorWear})");
            int Grant(string type) => r.Hero.Effects.TurnBonuses
                .Where(g => g.Count == 3).SelectMany(g => g.Bonuses).Where(b => b.Type == type).Sum(b => (int)b.Value);
            Check(Grant("HIT") == 1 && Grant("COMBO") == 1, $"RECKLESS CHARGE: +1 hit and +1 combo on the next 3 rolls (hit {Grant("HIT")}, combo {Grant("COMBO")})");
            Check(Math.Abs(r.Hero.StandingBlockPercent - 0.50) < 1e-9, $"RECKLESS CHARGE: 50% armor ({r.Hero.StandingBlockPercent})");
        }

        private static void BulwarkBlow()
        {
            Name("BULWARK BLOW");
            int[] dmg = new int[4];
            double[] spd = new double[4];
            foreach (int rank in new[] { 1, 2, 3 })
            {
                var r = Make("BULWARK BLOW", "BRUTE SWING");
                Learn(r.Hero, "tb-act-bulwark", rank);
                int armor = r.Hero.GetMaxArmor();
                dmg[rank] = Live.At(r, 1).CardDmg("BULWARK BLOW");
                spd[rank] = r.Hero.Effects.LastSwingSpeedModPercent;
                int str = r.Hero.GetEffectiveStrength();
                if (rank == 1)
                {
                    Check(r.Hero.GetMaxArmor() == armor + str, $"BULWARK BLOW: its own connect gives STR armor ({armor} -> {r.Hero.GetMaxArmor()}, STR {str})");
                    Live.At(r, 2);
                    Check(r.Hero.GetMaxArmor() == armor + 2 * str, $"BULWARK BLOW: a later connect this turn gives STR again ({r.Hero.GetMaxArmor()})");
                    BarbarianKit.OnHeroTurnStart(r.Hero);
                    Live.At(r, 2);
                    Check(r.Hero.GetMaxArmor() == armor + 2 * str, $"BULWARK BLOW: the armor stays for the fight, new connects next turn add none ({r.Hero.GetMaxArmor()})");
                }
            }
            double tol = 100.0 / Math.Max(1, dmg[1]) + 1; // one damage point of rounding
            Check(PctNear(dmg[2], dmg[1], 120.0 / 110 * 100 - 100, tol) && PctNear(dmg[3], dmg[1], 130.0 / 110 * 100 - 100, tol),
                $"BULWARK BLOW: 110% / 120% / 130% damage by rank ({dmg[1]}, {dmg[2]}, {dmg[3]})");
            Check(spd[2] - spd[1] == 20 && spd[3] - spd[1] == 40, $"BULWARK BLOW: +0 / +20 / +40 speed over rank 1 ({spd[1]}, {spd[2]}, {spd[3]})");
        }

        /// <summary>The 2-piece Bone set card: 110% + 1% per 1% HP missing, -10 speed, 80% armor (2026-12-22).</summary>
        private static void BoneWrath()
        {
            Name("BONE WRATH");
            int Dmg(int missingPercent)
            {
                var r = Make("BONE WRATH");
                int max = r.Hero.GetEffectiveMaxHealth();
                r.Hero.CurrentHealth = max - max * missingPercent / 100;
                int dmg = Live.At(r, 1).CardDmg("BONE WRATH");
                Check(Math.Abs(r.Hero.StandingBlockPercent - 0.80) < 1e-9, $"BONE WRATH sets 80% armor ({r.Hero.StandingBlockPercent})");
                return dmg;
            }
            int full = Dmg(0), half = Dmg(50), low = Dmg(90);
            double tol = 100.0 / Math.Max(1, full) + 1; // one damage point of rounding
            Check(PctNear(half, full, 160.0 / 110 * 100 - 100, tol) && PctNear(low, full, 200.0 / 110 * 100 - 100, tol),
                $"BONE WRATH: 110% / 160% / 200% card damage at 0% / 50% / 90% HP missing ({full}, {half}, {low})");
            Check(RPGGame.Combat.Calculators.FlatSpeed.Action(ActionLoader.GetAction("BONE WRATH")!.Length) == -10, "BONE WRATH: -10 speed");

            var geared = Make("BONE WRATH").Hero;
            geared.Equipment.Head = new HeadItem("Cap", 1, 1);
            geared.Equipment.Head.StatBonuses.Add(new StatBonus { StatType = "Health", Value = 50 });
            geared.CurrentHealth = geared.GetEffectiveMaxHealth() / 2;
            Check(geared.GetEffectiveMaxHealth() > geared.MaxHealth && Math.Abs(ItemTriggerMagnitude.MissingHealthPercent(geared) - 50) <= 1,
                $"BONE WRATH: missing HP counts gear HP ({geared.CurrentHealth}/{geared.GetEffectiveMaxHealth()}, base {geared.MaxHealth}: {ItemTriggerMagnitude.MissingHealthPercent(geared)}%)");

            // Two Bone pieces grant it once however often the pool syncs; taking one off removes it.
            var hero = new Character("Hero", 1);
            hero.Equipment.Head = new HeadItem("Cap", 1, 1) { Material = "Bone" };
            hero.Equipment.Body = new ChestItem("Coat", 1, 1) { Material = "Bone" };
            int Count() => hero.ActionPool.Count(e => e.action?.Name == "BONE WRATH");
            using (new MaterialSetSwitch(false))
            {
                MaterialSetController.SyncConvertActionsToPool(hero);
                Check(Count() == 0 && MaterialSetController.GetFormingSets(hero).Count == 0 && !hero.Unlocks.OnEquipmentChanged(new[] { hero.Equipment.Head, hero.Equipment.Body }),
                    "Set rewards off: 2 Bone pieces grant no card and show no set");
                var lines = MaterialSetController.FormatSetStatusLinesForMaterial(hero, "Bone").ToList();
                Check(lines.Count == 1 && lines[0].StartsWith("Trigger: "), $"Set rewards off: the tooltip still names the trigger ({string.Join(" / ", lines)})");
                hero.AddAction(ActionLoader.GetAction("BONE WRATH")!, 1.0);
                MaterialSetController.SyncConvertActionsToPool(hero);
                Check(Count() == 1, "Set rewards off: a card from elsewhere stays");
                hero.RemoveAllActionsByName("BONE WRATH");
            }
            using var setCards = new MaterialSetSwitch(true);
            MaterialSetController.SyncConvertActionsToPool(hero);
            MaterialSetController.SyncConvertActionsToPool(hero);
            Check(Count() == 1, $"BONE WRATH: 2 Bone pieces grant it once ({Count()})");
            hero.Equipment.Body = null;
            MaterialSetController.SyncConvertActionsToPool(hero);
            Check(Count() == 0, $"BONE WRATH: gone below 2 pieces ({Count()})");
        }

        private static void BareHide()
        {
            Name("Bare Hide");
            foreach (bool armored in new[] { false, true })
            {
                var r = Make("BRUTE SWING");
                Learn(r.Hero, "tb-barehide", 3);
                r.Hero.ActionLabArmorBonus = armored ? 50 : 0;
                r.Foe.MaxHealth = 200;
                r.Foe.CurrentHealth = 1;
                int heal = RPGGame.Combat.FixedMath.PctOf(r.Foe.GetEffectiveMaxHealth(), 15);
                r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 2;
                int hp = r.Hero.CurrentHealth;
                Live.At(r, 1);
                Check(!r.Foe.IsAlive, "Bare Hide: the foe dies");
                Check(armored ? r.Hero.CurrentHealth == hp : r.Hero.CurrentHealth == hp + heal,
                    $"Bare Hide ({(armored ? "armored" : "no armor")}): kill heals {(armored ? 0 : heal)} ({hp} -> {r.Hero.CurrentHealth})");
            }
        }

        private static void TrophyHunger()
        {
            Name("Trophy Hunger");
            var r = Make("BRUTE SWING");
            Learn(r.Hero, "tb-trophy", 2);
            double Dmg() => r.Hero.DungeonCadenceBuffs.Bonuses.Where(b => b.Type == "DAMAGE_MOD").Sum(b => b.Value);
            double before = Dmg();
            r.Foe.CurrentHealth = 1;
            Live.At(r, 1);
            Check(Dmg() - before == 30, $"Trophy Hunger rank 2: a kill gives +30% damage for the dungeon ({before} -> {Dmg()})");
        }

        private static void Heartseeker()
        {
            Name("HEARTSEEKER");
            var r = Make("HEARTSEEKER");
            int tenth = r.Hero.GetEffectiveMaxHealth() / 10;
            var plain = Live.At(r, 1, 18);
            var crit = Live.At(r, 1, 20);
            Check(plain.Extra < Math.Max(1, tenth / 2) && Math.Abs(crit.Extra - tenth) <= 1,
                $"HEARTSEEKER: a crit deals 10% max HP more ({tenth}; plain extra {plain.Extra}, crit extra {crit.Extra}) [{crit.Log}]");
            Check(Math.Abs(r.Hero.StandingBlockPercent - 1.10) < 1e-9, $"HEARTSEEKER: 110% armor ({r.Hero.StandingBlockPercent})");
        }

        private static void PainSharpens()
        {
            Name("Pain Sharpens");
            var r = Make("WAR CRY", "BRUTE SWING");
            Learn(r.Hero, "tb-painsharp", 1);
            // A roll that lands WAR CRY without critting (a crit would clear the stacks).
            var w1 = Live.At(r, 1, 15);
            var w2 = Live.At(r, 1, 15);
            Check(Stores.Get(r.Hero, BarbarianKit.Edge) == 2 && Math.Abs(CrossWires.Passive(r.Hero, "CRIT") - 2) < 1e-9,
                $"Pain Sharpens: each HP payment +1 crit (edge {Stores.Get(r.Hero, BarbarianKit.Edge)}, crit {CrossWires.Passive(r.Hero, "CRIT")}) [{w1.Log}] [{w2.Log}]");
            Live.At(r, 2, 20);
            Check(Stores.Get(r.Hero, BarbarianKit.Edge) == 0, $"Pain Sharpens: a crit clears the stacks (edge {Stores.Get(r.Hero, BarbarianKit.Edge)})");
        }

        private static void Shatterer()
        {
            Name("Shatterer");
            var r = Make("BRUTE SWING");
            Learn(r.Hero, "tb-shatterer", 2);
            Check(Math.Abs(CrossWires.Passive(r.Hero, "SPEED") + 10) < 1e-9, $"Shatterer: -10 speed ({CrossWires.Passive(r.Hero, "SPEED")})");
            int armor = r.Foe.GetMaxArmor();
            Live.At(r, 1);
            Live.At(r, 1);
            Check(BarbarianKit.ShredArmor(r.Foe) == 4 && r.Foe.GetMaxArmor() == armor - 4,
                $"Shatterer rank 2: two connects take 2 + 2 armor ({armor} -> {r.Foe.GetMaxArmor()})");
            for (int i = 0; i < 3; i++)
                BarbarianKit.OnEnemyTurnStart(r.Foe);
            Check(BarbarianKit.ShredArmor(r.Foe) == 0 && r.Foe.GetMaxArmor() == armor, $"Shatterer: the stacks end after the foe's 3 turns ({r.Foe.GetMaxArmor()})");
        }

        private static void Cull()
        {
            Name("CULL");
            int Dmg(bool cull, bool low)
            {
                var r = Make(cull ? "CULL" : "GUARDED SWING", "BRUTE SWING");
                Live.At(r, 1);
                if (low) r.Foe.CurrentHealth = r.Foe.GetEffectiveMaxHealth() / 3;
                return Live.At(r, 2).CardDmg("BRUTE SWING");
            }
            int plainLow = Dmg(false, true), cullLow = Dmg(true, true), plainHigh = Dmg(false, false), cullHigh = Dmg(true, false);
            Check(cullLow > plainLow, $"CULL: +STR base damage vs a foe below 50% ({plainLow} -> {cullLow})");
            Check(cullHigh == plainHigh, $"CULL: nothing vs a foe at 50%+ ({plainHigh} -> {cullHigh})");
            var h = Make("CULL");
            h.Foe.CurrentHealth = h.Foe.GetEffectiveMaxHealth() / 3;
            Stores.Add(h.Hero, ArmedSwings.Cull, 2);
            ArmedSwings.BeginSwing(h.Hero);
            int flat = ArmedSwings.CullFlatDamage(h.Hero, h.Foe);
            ArmedSwings.EndSwing(h.Hero);
            Check(flat == h.Hero.GetEffectiveStrength(), $"CULL: flat bonus = STR ({flat} vs STR {h.Hero.GetEffectiveStrength()})");
        }

        private static void Reap()
        {
            Name("REAP");
            var r = Make("REAP", "BRUTE SWING");
            Live.At(r, 1);
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 2;
            int hp = r.Hero.CurrentHealth;
            r.Foe.CurrentHealth = 1;
            Live.At(r, 2);
            int str = r.Hero.GetEffectiveStrength();
            Check(!r.Foe.IsAlive && r.Hero.CurrentHealth == hp + str, $"REAP: a kill heals STR ({hp} -> {r.Hero.CurrentHealth}, STR {str})");
            var c = Make("GUARDED SWING", "BRUTE SWING");
            Live.At(c, 1);
            c.Hero.CurrentHealth = c.Hero.GetEffectiveMaxHealth() / 2;
            hp = c.Hero.CurrentHealth;
            c.Foe.CurrentHealth = 1;
            Live.At(c, 2);
            Check(c.Hero.CurrentHealth == hp, $"REAP: no heal without it ({hp} -> {c.Hero.CurrentHealth})");
        }

        // ------------------------------------------------------------------ passives and conditions

        private static void BruteForce()
        {
            Name("Brute Force");
            var r = Make("BRUTE SWING");
            // STR damage is a multiplier (strengthDamagePerPoint > 0) or, with that off, a flat bonus; Brute Force raises either.
            bool multiplier = GameConfiguration.Instance.Combat.StrengthDamagePerPoint > 0;
            double StrDamage() => multiplier ? r.Hero.GetStrengthDamageMultiplier() - 1 : r.Hero.GetAttributeDamageBonus();
            double m0 = StrDamage();
            foreach (var (rank, pct) in new[] { (1, 30), (2, 50), (3, 70) })
            {
                Learn(r.Hero, "tb-bruteforce", rank);
                double m = StrDamage();
                // Flat mode floors to whole points: allow one point either way.
                double tol = multiplier ? 0.001 : 1.0 / Math.Max(1, m0);
                Check(m0 > 0 && Math.Abs(m / m0 - (1 + pct / 100.0)) <= tol + 1e-9,
                    $"Brute Force rank {rank}: STR damage {m0:0.###} -> {m:0.###}, +{(m / m0 - 1) * 100:0.#}% (want +{pct}%, {(multiplier ? "multiplier" : "flat")} mode)");
            }
        }

        private static void ThickBlood()
        {
            Name("Thick Blood");
            var r = Make("BRUTE SWING");
            int str = r.Hero.GetEffectiveStrength();
            int baseMax = r.Hero.GetEffectiveMaxHealth();
            foreach (var (rank, per) in new[] { (1, 5), (2, 4), (3, 3) })
            {
                Learn(r.Hero, "tb-thickblood", rank);
                int max = r.Hero.GetEffectiveMaxHealth();
                double want = 5 * (str / per);
                Check(Math.Abs(max - baseMax - want) <= 1.5, $"Thick Blood rank {rank}: +{max - baseMax} max HP (want +{want:0} = 5 x {str / per} at STR {str})");
            }
            // Learned from the skill screen, each rank raises current HP by the max HP it adds, hurt or not.
            foreach (int missing in new[] { 0, 7 })
            {
                var menu = Make("BRUTE SWING").Hero;
                menu.Progression.LearnedSkillRanks.Remove("tb-thickblood");
                menu.Progression.BarbarianPoints = 20;
                RuleBook.Invalidate();
                menu.CurrentHealth = menu.GetEffectiveMaxHealth() - missing;
                for (int rank = 1; rank <= 3; rank++)
                {
                    int oldMax = menu.GetEffectiveMaxHealth();
                    var learned = SkillTreeService.TryLearn(menu, "tb-thickblood");
                    int newMax = menu.GetEffectiveMaxHealth();
                    Check(learned == CharacterProgression.LearnSkillResult.Success && newMax > oldMax && menu.CurrentHealth == newMax - missing,
                        $"Thick Blood learned to rank {rank} ({learned}): max {oldMax} -> {newMax}, current {menu.CurrentHealth} (want {newMax - missing})");
                }
            }
            // STR gained mid-fight raises max HP and current HP alike.
            Learn(r.Hero, "tb-painrage", 3);
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 2;
            int maxBefore = r.Hero.GetEffectiveMaxHealth(), strBefore = r.Hero.GetEffectiveStrength();
            int hpBefore = r.Hero.CurrentHealth;
            for (int i = 0; i < 4 && r.Hero.GetEffectiveStrength() - strBefore < 3; i++)
                Live.FoeSwing(r);
            int maxGain = r.Hero.GetEffectiveMaxHealth() - maxBefore;
            int taken = hpBefore + maxGain - r.Hero.CurrentHealth;
            Check(maxGain > 0, $"Thick Blood: STR {strBefore} -> {r.Hero.GetEffectiveStrength()} raises max HP (+{maxGain})");
            Check(r.Hero.CurrentHealth > 0 && taken >= 0 && r.Hero.CurrentHealth == hpBefore + maxGain - taken,
                $"Thick Blood: current HP rises with max HP (hp {hpBefore} -> {r.Hero.CurrentHealth}, max +{maxGain})");
        }

        private static void PainFuelsRage()
        {
            Name("Pain Fuels Rage");
            foreach (int rank in new[] { 1, 3 })
            {
                var r = Make("BRUTE SWING");
                Learn(r.Hero, "tb-painrage", rank);
                int str = r.Hero.GetEffectiveStrength();
                int hp = r.Hero.CurrentHealth;
                int swings = 0;
                while (r.Hero.CurrentHealth == hp && swings++ < 6)
                    Live.FoeSwing(r);
                int hits = Tallies.Get(r.Hero, "HITSTAKEN");
                int gain = r.Hero.GetEffectiveStrength() - str;
                Check(hits > 0 && gain == rank * hits, $"Pain Fuels Rage rank {rank}: {hits} hit(s) taken -> +{gain} STR (want +{rank * hits})");
            }
        }

        private static void ScarredHide()
        {
            Name("Scarred Hide");
            var r = Make("BRUTE SWING");
            int max = r.Hero.GetEffectiveMaxHealth();
            foreach (int rank in new[] { 1, 3 })
            {
                Learn(r.Hero, "tb-scarred", rank);
                r.Hero.CurrentHealth = max;
                double full = CrossWires.Passive(r.Hero, "ARMOR");
                r.Hero.CurrentHealth = max / 2 + 1;
                double half = CrossWires.Passive(r.Hero, "ARMOR");
                r.Hero.CurrentHealth = max / 4;
                double quarter = CrossWires.Passive(r.Hero, "ARMOR");
                r.Hero.CurrentHealth = 1;
                double edge = CrossWires.Passive(r.Hero, "ARMOR");
                double top = 35.0 * rank;
                Check(full == 0 && half == 0, $"Scarred Hide rank {rank}: nothing at 50%+ HP ({full}, {half})");
                Check(Math.Abs(quarter - top / 2) <= 0.8 * rank, $"Scarred Hide rank {rank}: +{quarter:0.#}% armor at 25% HP (want +{top / 2:0.#}%)");
                Check(Math.Abs(edge - top) <= 0.8 * rank, $"Scarred Hide rank {rank}: +{edge:0.#}% armor near 0 HP (want +{top}%)");
            }
        }

        private static void LastStand()
        {
            Name("Last Stand");
            foreach (var (rank, pct) in new[] { (1, 20), (2, 30), (3, 40) })
            {
                var r = Make("BRUTE SWING");
                Learn(r.Hero, "tb-laststand", rank);
                int max = r.Hero.GetEffectiveMaxHealth();
                double Speed() => r.Hero.FightCadenceBuffs.Bonuses.Where(b => b.Type == "SPEED_MOD").Sum(b => b.Value);
                // Above the line: nothing.
                r.Hero.CurrentHealth = max * (pct + 20) / 100;
                r.Hero.TakeDamage(max * 5 / 100);
                Check(Speed() == 0 && !r.Foe.IsStunned, $"Last Stand rank {rank}: nothing above {pct}% HP");
                // Crossing it: every foe stunned 1, actions twice as fast for the fight.
                r.Hero.CurrentHealth = max * (pct + 1) / 100;
                r.Hero.TakeDamage(max * 3 / 100);
                Check(Speed() == 100, $"Last Stand rank {rank}: below {pct}% HP, actions twice as fast (SPEED_MOD {Speed()}, hp {r.Hero.CurrentHealth}/{max})");
                Check(r.Foe.IsStunned && r.Foe.StunTurnsRemaining == 1, $"Last Stand rank {rank}: foe stunned 1 turn (stunned {r.Foe.IsStunned}, turns {r.Foe.StunTurnsRemaining})");
                // Only the first time each fight.
                r.Foe.IsStunned = false;
                r.Foe.StunTurnsRemaining = 0;
                r.Hero.CurrentHealth = max * (pct + 1) / 100;
                r.Hero.TakeDamage(max * 3 / 100);
                Check(Speed() == 100 && !r.Foe.IsStunned, $"Last Stand rank {rank}: only the first time each fight (SPEED_MOD {Speed()}, foe stunned {r.Foe.IsStunned})");
            }
            // Twice as fast: the hero's swings carry +100% SPEED_MOD (swing length / 2).
            var s = Make("BRUTE SWING");
            Live.At(s, 1);
            double plain = s.Hero.Effects.LastSwingSpeedModPercent;
            Learn(s.Hero, "tb-laststand", 1);
            int m = s.Hero.GetEffectiveMaxHealth();
            s.Hero.CurrentHealth = m * 21 / 100;
            s.Hero.TakeDamage(m * 3 / 100);
            Live.At(s, 1);
            double fast = s.Hero.Effects.LastSwingSpeedModPercent;
            Check(fast - plain == 100, $"Last Stand: the next swing has +100% speed (swing length halved) ({plain} -> {fast})");
        }
    }
}
