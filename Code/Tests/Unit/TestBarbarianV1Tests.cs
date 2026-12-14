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
    /// <c>Scripts/build-test-barbarian-v1.py</c>) through the real swing pipeline: its 4 cards (WAR CRY, REAP, CULL, FRENZY,
    /// armed by <see cref="ArmedSwings"/>), its 6 passive / condition nodes, and the row unlock order.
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

        private static void Frenzy()
        {
            Name("FRENZY");
            var r = Make("FRENZY", "BRUTE SWING");
            int hp = r.Hero.CurrentHealth;
            var o1 = Live.At(r, 1);
            Check(r.Hero.CurrentHealth == hp - 5, $"FRENZY: takes 5 damage ({hp} -> {r.Hero.CurrentHealth})");
            Check(o1.Extra < 5, $"FRENZY: its own swing does not repeat (extra {o1.Extra}) [{o1.Log}]");
            var o2 = Live.At(r, 2); var o3 = Live.At(r, 2); var o4 = Live.At(r, 2);
            Check(o2.Extra > 5 && o3.Extra > 5, $"FRENZY: next 2 hits repeat (extra {o2.Extra}, {o3.Extra}) [{o2.Log}]");
            Check(o4.Extra < 5, $"FRENZY: the 3rd action does not repeat (extra {o4.Extra}) [{o4.Log}]");
            r = Make("FRENZY", "BRUTE SWING");
            Live.At(r, 1);
            var miss = Live.At(r, 2, 2); var after = Live.At(r, 2); var last = Live.At(r, 2);
            Check(miss.Extra < 5 && after.Extra > 5 && last.Extra < 5,
                $"FRENZY: a miss spends a charge without repeating (miss {miss.Extra}, next {after.Extra}, then {last.Extra}) [{miss.Log}] [{last.Log}]");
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
