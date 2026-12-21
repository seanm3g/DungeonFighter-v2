using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame;
using RPGGame.Actions.Conditional;
using RPGGame.Combat;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using RPGGame.Data;
using RPGGame.Tests;
using RPGGame.Utils;

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Ground-up cards through the real swing pipeline (<see cref="ActionExecutor.ExecuteAction"/> with a fixed d20): the
    /// damage the foe takes and the statuses that land, condition on vs off. Complements <see cref="GroundUpCardTests"/>,
    /// which reads the rule layer alone.
    /// </summary>
    public static class GroundUpCardLiveTests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "groundup-2026-11-29";

        public static void RunAllTests()
        {
            Console.WriteLine("=== Ground-up Card Live Tests ===\n");
            _run = _passed = _failed = 0;
            string? savedSet = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            System.Environment.SetEnvironmentVariable("DF_CARD_SET", SetId);
            ActionLoader.ReloadActions(ActionsFile());
            try
            {
                Probe();
            }
            finally
            {
                Dice.SetTestRoll(null);
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", savedSet);
                ActionLoader.ReloadActions(ActionsFile());
            }
            TestBase.PrintSummary("Ground-up Card Live Tests", _run, _passed, _failed);
        }

        private static string ActionsFile() => CardSet.ActionsPath() ?? GameConstants.GetGameDataFilePath(GameConstants.ActionsJson);

        internal sealed class Rig
        {
            public required Character Hero;
            public required Enemy Foe;
            public required RPGGame.Environment Room;
        }

        internal static Rig Make(params string[] strip) => MakeWith("Sword", strip);

        internal static Rig MakeWith(string weapon, params string[] strip)
        {
            CombatTriggerContext.ResetForBattle();
            RetriggerScheduler.ResetForBattle();
            RetriggerScheduler.AllowScheduling = true;
            var config = new RPGGame.Tuning.Profiles.SimulationProfileConfig
            {
                Mode = RPGGame.Tuning.Profiles.TuningSimulationModes.FundamentalsEncounter,
                PlayerLevel = 30, EnemyLevel = 30, WeaponType = weapon, EnemyType = "Goblin", Gear = "none"
            };
            var snapshot = RPGGame.Tuning.Profiles.FundamentalsCombatSetup.BuildSnapshot(config, strip);
            var hero = RPGGame.ActionInteractionLab.LabCombatEntityFactory.ClonePlayerFromJson(snapshot.InitialPlayerJson, "live: bad hero json");
            RPGGame.ActionInteractionLab.LabCombatEntityFactory.ApplyPanelDeltas(hero, snapshot);
            RPGGame.ActionInteractionLab.LabCombatEntityFactory.ReapplyComboStrip(hero, snapshot.ComboStripActionNames);
            var foe = RPGGame.ActionInteractionLab.LabCombatEntityFactory.BuildLabEnemy(snapshot.SessionEnemyLoaderType, snapshot.EnemyLevel,
                snapshot.LabEnemyBattleConfig ?? RPGGame.ActionInteractionLab.LabCombatSnapshot.DefaultTestEnemyBattleConfig, reloadEnemyData: false);
            foe.MaxHealth = 1000000;
            foe.CurrentHealth = 1000000;
            hero.ComboStep = 0;
            var room = RPGGame.BattleStatistics.TestCharacterFactory.CreateTestEnvironment();
            MaterialSetController.ResetFightConnects(hero);
            HeroEventHub.SetTarget(hero, foe);
            Tallies.ResetFight(hero);
            Tallies.ResetFight(foe);
            ActionRules.ResetHistory(hero);
            return new Rig { Hero = hero, Foe = foe, Room = room };
        }

        /// <summary>One hero swing with the d20 fixed; returns HP the foe lost and the log line.</summary>
        internal static (int dealt, string log) Swing(Rig r, int d20, string? card = null)
        {
            Dice.SetTestRoll(d20);
            int before = r.Foe.CurrentHealth;
            var forced = card != null ? ActionLoader.GetAction(card) : null;
            string log;
            try { log = ActionExecutor.ExecuteAction(r.Hero, r.Foe, r.Room, null, forced); }
            finally { Dice.SetTestRoll(null); }
            return (before - r.Foe.CurrentHealth, log.Replace("\n", " | "));
        }

        private static void Probe()
        {
            Statuses();
            Scaling();
            Replays();
            NextCard();
            Verbs();
            Misc();
        }

        // ------------------------------------------------------------------ helpers

        internal sealed class Out
        {
            public int Dealt;
            public List<(string Card, int Dmg)> Hits = new();
            public string Log = "";
            public int CardDmg(string card) => Hits.Where(h => h.Card.Equals(card, StringComparison.OrdinalIgnoreCase)).Sum(h => h.Dmg);
            public int Plays(string card) => Hits.Count(h => h.Card.Equals(card, StringComparison.OrdinalIgnoreCase));
            /// <summary>Foe HP lost beyond the logged hit (a replayed swing is not in the returned log).</summary>
            public int Extra => Dealt - Hits.Sum(h => h.Dmg);
            public override string ToString() => string.Join(", ", Hits.Select(h => h.Card + " " + h.Dmg));
        }

        private static readonly System.Text.RegularExpressions.Regex HitRx = new(@"hits with (?:CRITICAL )?(.+?)(?: \(\d+ hits\))? for (\d+) damage");
        private static readonly System.Text.RegularExpressions.Regex ColorRx = new(@"\[color:[^\]]*\]|\[/color\]");

        internal static Out At(Rig r, int slot, int d20 = 18)
        {
            r.Hero.ComboStep = slot - 1;
            // A straight chain to slot k has completed k - 1 combo actions (linear AMP counts them).
            r.Hero.Effects.ChainActionsCompleted = slot - 1;
            return Go(r, d20);
        }

        internal static Out Go(Rig r, int d20 = 18)
        {
            var (dealt, log) = Swing(r, d20);
            string plain = ColorRx.Replace(log, "");
            var o = new Out { Dealt = dealt, Log = plain };
            foreach (System.Text.RegularExpressions.Match m in HitRx.Matches(plain))
                o.Hits.Add((m.Groups[1].Value.Trim(), int.Parse(m.Groups[2].Value)));
            return o;
        }

        internal static void FoeSwing(Rig r, int d20 = 15)
        {
            Dice.SetTestRoll(d20);
            try { ActionExecutor.ExecuteAction(r.Foe, r.Hero, r.Room, null, null); }
            finally { Dice.SetTestRoll(null); }
        }

        private static int Get(Actor a, string s) => Stores.Get(a, s);
        private static void Check(bool ok, string msg) => TestBase.AssertTrue(ok, msg, ref _run, ref _passed, ref _failed);
        private static void Name(string n) => TestBase.SetCurrentTestName("Live " + n);

        private static Out Hit(string[] strip, int slot, Action<Rig>? setup = null, int d20 = 18)
        {
            var r = Make(strip);
            setup?.Invoke(r);
            return At(r, slot, d20);
        }

        /// <summary>% one point of rounding on the last <see cref="Gain"/>'s base hit is worth (100 / base).</summary>
        private static double _gainRounding;

        /// <summary>The card's damage with the condition on over off, as a % gain.</summary>
        private static double Gain(string card, string[] strip, int slot, Action<Rig> on, Action<Rig>? off = null, int d20 = 18)
        {
            int a = Hit(strip, slot, on, d20).CardDmg(card), b = Hit(strip, slot, off, d20).CardDmg(card);
            _gainRounding = b > 0 ? 100.0 / b : 0;
            return b <= 0 ? double.NaN : (a * 100.0 / b) - 100.0;
        }

        /// <summary>The highest d20 that does not link at <paramref name="slot"/> after a plain opener.</summary>
        private static int JustBelowLink(int slot)
        {
            for (int d = 20; d >= 2; d--)
            {
                var c = Make("QUICK JAB", "GUARDED SWING", "LONG CUT");
                At(c, 1);
                if (At(c, slot, d).Plays(slot == 2 ? "GUARDED SWING" : "LONG CUT") == 0)
                    return d;
            }
            return 2;
        }

        private static bool Near(double got, double want, double tol = 4) => Math.Abs(got - want) <= tol;
        private static string[] S(params string[] cards) => cards;
        private static string Pct(int a, int b) => b <= 0 ? "n/a" : $"{a * 100.0 / b - 100:+0.#;-0.#}%";
        // Damage is whole numbers: one point of rounding on the smaller hit moves the ratio by 100 / b %, so the tolerance allows it.
        private static bool PctNear(int a, int b, double want, double tol = 5) => b > 0 && Near(a * 100.0 / b - 100, want, tol + 100.0 / b);

        // ------------------------------------------------------------------ statuses that land

        private static void Statuses()
        {
            Name("statuses");
            var r = Make("CRUSH", "GUARDED SWING", "LONG CUT"); At(r, 1);
            Check(Get(r.Foe, "stagger") == 1, $"CRUSH Lead: Stagger 1 ({Get(r.Foe, "stagger")})");
            r = Make("GUARDED SWING", "LONG CUT", "CRUSH"); At(r, 3);
            Check(Get(r.Foe, "stagger") == 3, $"CRUSH Close: Stagger 3 ({Get(r.Foe, "stagger")})");
            r = Make("SHOVE"); At(r, 1);
            Check(Get(r.Foe, "rattle") >= 1, $"SHOVE: Rattle ({Get(r.Foe, "rattle")})");
            r = Make("SCAR TISSUE"); At(r, 1);
            Check(Get(r.Hero, "temphp") >= 10 && Get(r.Foe, "rattle") >= 1, $"SCAR TISSUE: shield {Get(r.Hero, "temphp")}, rattle {Get(r.Foe, "rattle")}");
            r = Make("SUNDERING BLOW"); At(r, 1);
            Check(Get(r.Foe, "stagger") == 2 && Get(r.Foe, "weaken") == 0, $"SUNDERING BLOW healthy foe: stagger {Get(r.Foe, "stagger")} weaken {Get(r.Foe, "weaken")}");
            r = Make("SUNDERING BLOW"); r.Foe.CurrentHealth = r.Foe.MaxHealth / 3; At(r, 1);
            Check(Get(r.Foe, "weaken") >= 1, $"SUNDERING BLOW low foe: weaken {Get(r.Foe, "weaken")}");
            r = Make("STRIKE", "GUARDED SWING", "LONG CUT"); At(r, 1);
            Check(Get(r.Hero, "harden") == 1, $"STRIKE Lead: Guard 1 ({Get(r.Hero, "harden")})");
            r = Make("GUARDED SWING", "LONG CUT", "STRIKE"); At(r, 3);
            Check(Get(r.Hero, "harden") == 3, $"STRIKE Close: Guard 3 ({Get(r.Hero, "harden")})");
            r = Make("GUARD UP"); At(r, 1);
            Check(Get(r.Hero, "fortify") >= 1, $"GUARD UP: Fortify ({Get(r.Hero, "fortify")})");
            r = Make("HAMSTRING"); At(r, 1);
            Check(Get(r.Foe, "slow") > 0 || r.Foe.Effects.SlowTurns > 0, $"HAMSTRING: foe slowed (slow {Get(r.Foe, "slow")}, turns {r.Foe.Effects.SlowTurns})");
            Check(Get(r.Hero, "harden") >= 1, $"HAMSTRING: slowing guards ({Get(r.Hero, "harden")})");
            r = Make("SHIELD WALL"); var o = At(r, 1);
            Check(Get(r.Hero, "harden") == 2 && o.Dealt > o.CardDmg("SHIELD WALL"), $"SHIELD WALL: Guard {Get(r.Hero, "harden")}, strike back (dealt {o.Dealt} vs hit {o.CardDmg("SHIELD WALL")})");
            r = Make("STAB", "GUARDED SWING", "LONG CUT"); At(r, 1);
            Check(Get(r.Foe, "bleed") == 1, $"STAB Lead: Bleed 1 ({Get(r.Foe, "bleed")})");
            r = Make("GUARDED SWING", "LONG CUT", "STAB"); At(r, 3);
            Check(Get(r.Foe, "bleed") == 3, $"STAB Close: Bleed 3 ({Get(r.Foe, "bleed")})");
            r = Make("FEINT JAB"); At(r, 1);
            Check(Get(r.Foe, "expose") >= 1, $"FEINT JAB: Expose ({Get(r.Foe, "expose")})");
            r = Make("FLURRY"); At(r, 1);
            Check(Get(r.Foe, "bleed") >= 4, $"FLURRY: each of 4 hits bleeds ({Get(r.Foe, "bleed")})");
            r = Make("ENVENOM"); At(r, 1);
            Check(Get(r.Foe, "poison") >= 2 && Get(r.Foe, "bleed") == 0, $"ENVENOM healthy: poison {Get(r.Foe, "poison")} bleed {Get(r.Foe, "bleed")}");
            r = Make("ENVENOM"); r.Foe.CurrentHealth = r.Foe.MaxHealth / 3; At(r, 1);
            Check(Get(r.Foe, "bleed") >= 2, $"ENVENOM low: bleed {Get(r.Foe, "bleed")}");
            r = Make("BOLT", "GUARDED SWING", "LONG CUT"); At(r, 1);
            Check(Get(r.Foe, "burn") == 1, $"BOLT Lead: Burn 1 ({Get(r.Foe, "burn")})");
            r = Make("GUARDED SWING", "LONG CUT", "BOLT"); At(r, 3);
            Check(Get(r.Foe, "burn") == 3, $"BOLT Close: Burn 3 ({Get(r.Foe, "burn")})");
            r = Make("SPARK"); At(r, 1);
            Check(Get(r.Hero, "focus") >= 1, $"SPARK: Focus ({Get(r.Hero, "focus")})");
            r = Make("GUARDED SWING", "LONG CUT", "CHANNEL"); At(r, 3);
            Check(Get(r.Hero, "focus") == 3, $"CHANNEL slot 3: Focus 3 ({Get(r.Hero, "focus")})");
            r = Make("KINDLE"); At(r, 1);
            Check(Get(r.Foe, "burn") == 2 && Get(r.Foe, "expose") >= 1, $"KINDLE: burn {Get(r.Foe, "burn")} expose {Get(r.Foe, "expose")}");
            r = Make("WILDFIRE"); At(r, 1);
            Check(Get(r.Foe, "burn") >= 1, $"WILDFIRE: burn {Get(r.Foe, "burn")}");
            r = Make("IRONHIDE"); Stores.Add(r.Hero, "harden", 2); At(r, 1);
            Check(Get(r.Foe, "stagger") == 2, $"IRONHIDE at 3 Guard: stagger {Get(r.Foe, "stagger")}");
            r = Make("IRONHIDE"); At(r, 1);
            Check(Get(r.Foe, "stagger") == 0, $"IRONHIDE at 1 Guard: no stagger ({Get(r.Foe, "stagger")})");
            r = Make("RIP"); Stores.Add(r.Foe, "stagger", 3); At(r, 1);
            Check(Get(r.Foe, "bleed") == 3, $"RIP: bleed per stagger ({Get(r.Foe, "bleed")})");
            r = Make("BATTERING RAM"); Stores.Add(r.Foe, "stagger", 3); At(r, 1);
            Check(r.Foe.IsStunned || Get(r.Foe, "stun") > 0, $"BATTERING RAM: stuns at 3 stagger (stunned {r.Foe.IsStunned})");
            r = Make("SCREAM"); r.Hero.CurrentHealth = (int)(r.Hero.GetEffectiveMaxHealth() * 0.6); int hp = r.Hero.CurrentHealth; At(r, 1);
            Check(r.Hero.CurrentHealth < hp && Get(r.Foe, "burn") >= 2, $"SCREAM: hp {hp}->{r.Hero.CurrentHealth}, burn {Get(r.Foe, "burn")}");
            r = Make("IMMOLATE"); hp = r.Hero.CurrentHealth; At(r, 1);
            Check(r.Hero.CurrentHealth < hp && Get(r.Foe, "acid") >= 2, $"IMMOLATE: pays HP ({hp}->{r.Hero.CurrentHealth}), acid {Get(r.Foe, "acid")}");
            r = Make("FEINT"); At(r, 1, 18);
            Check(Get(r.Hero, "harden") == 1 && Get(r.Foe, "bleed") == 0, $"FEINT even: guard {Get(r.Hero, "harden")} bleed {Get(r.Foe, "bleed")}");
            r = Make("FEINT"); At(r, 1, 17);
            Check(Get(r.Hero, "harden") == 0 && Get(r.Foe, "bleed") == 1, $"FEINT odd: guard {Get(r.Hero, "harden")} bleed {Get(r.Foe, "bleed")}");
            r = Make("HEX"); At(r, 1);
            Check(Get(r.Foe, "bleed") >= 1 && Get(r.Foe, "burn") >= 1, $"HEX: bleed {Get(r.Foe, "bleed")} burn {Get(r.Foe, "burn")}");
            r = Make("SUNDER"); At(r, 1);
            Check(Get(r.Foe, "expose") == 1, $"SUNDER: expose {Get(r.Foe, "expose")}");
            r = Make("SUNDER"); r.Foe.ApplyPrefix("Armored", new List<string> { "armored" }); At(r, 1);
            Check(Get(r.Foe, "expose") >= 3, $"SUNDER armored: expose {Get(r.Foe, "expose")}");
            r = Make("BRACE"); At(r, 1);
            Check(Get(r.Hero, "fortify") >= 1 && Get(r.Hero, "ward") == 0, $"BRACE healthy: fortify {Get(r.Hero, "fortify")} ward {Get(r.Hero, "ward")}");
            r = Make("BRACE"); r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 3; At(r, 1);
            Check(Get(r.Hero, "ward") >= 1, $"BRACE low HP: ward {Get(r.Hero, "ward")}");
            r = Make("GUARDED SWING", "LONG CUT", "STARE DOWN"); At(r, 3);
            Check(Get(r.Hero, "focus") >= 1 && Get(r.Foe, "brittle") == 2, $"STARE DOWN Close: focus {Get(r.Hero, "focus")} brittle {Get(r.Foe, "brittle")}");
            r = Make("ARCANE PARRY"); At(r, 1);
            Check(Get(r.Hero, "ward") >= 1 && Get(r.Foe, "burn") == 0, $"ARCANE PARRY: ward {Get(r.Hero, "ward")}, burn waits ({Get(r.Foe, "burn")})");
            At(r, 1);
            Check(Get(r.Foe, "burn") >= 2, $"ARCANE PARRY: next turn burn 2 ({Get(r.Foe, "burn")})");
            r = Make("IRON NERVE"); At(r, 1);
            Check(Get(r.Hero, "ward") >= 1, $"IRON NERVE: ward {Get(r.Hero, "ward")}");
            r = Make("BLOOD OATH"); hp = r.Hero.CurrentHealth; At(r, 1);
            Check(r.Hero.CurrentHealth < hp && Get(r.Hero, "temphp") >= 5, $"BLOOD OATH: hp {hp}->{r.Hero.CurrentHealth}, shield {Get(r.Hero, "temphp")}");
            r = Make("RIPOSTE STRIKE"); int hasteBefore = r.Hero.HasteStacks; At(r, 1, 20);
            Check(Get(r.Hero, "haste") >= 1, $"RIPOSTE STRIKE crit: haste {Get(r.Hero, "haste")} (before {hasteBefore})");
            r = Make("QUICKSTEP"); At(r, 1);
            int h1 = Get(r.Hero, "haste");
            double dur = TempoStatuses.AdjustDuration(r.Hero, 1.0);
            Check(h1 == 1 && dur < 1.0 && Get(r.Hero, "haste") == 0, $"QUICKSTEP: its Haste speeds this swing, then one stack falls off (haste {h1}, duration x{dur:0.00})");
            r = Make("QUICKSTEP"); Stores.Add(r.Hero, "haste", 2); At(r, 1);
            Check(Get(r.Hero, "haste") == 3 && r.Hero.Effects.ConsumedSpeedModPercent >= 0, $"QUICKSTEP at 3 Haste: haste {Get(r.Hero, "haste")}");
        }

        // ------------------------------------------------------------------ damage scaling

        private static void Scaling()
        {
            Name("scaling");
            var r = Make("DRUMBEAT");
            int t1 = At(r, 1).CardDmg("DRUMBEAT");
            for (int i = 0; i < 8; i++) At(r, 1);
            int t10 = At(r, 1).CardDmg("DRUMBEAT");
            double want = (1 + 0.03 * 10) / (1 + 0.03) * 100 - 100;
            Check(PctNear(t10, t1, want, 4), $"DRUMBEAT: turn 10 vs turn 1 {Pct(t10, t1)} (want +{want:0.#}%) [{t1} -> {t10}]");

            double g = Gain("RETALIATE", S("RETALIATE"), 1, x => { for (int i = 0; i < 5; i++) FoeSwing(x); x.Hero.CurrentHealth = x.Hero.GetEffectiveMaxHealth(); },
                x => { for (int i = 0; i < 5; i++) FoeSwing(x); x.Hero.CurrentHealth = x.Hero.GetEffectiveMaxHealth(); Tallies.ResetFight(x.Hero); });
            Check(Near(g, 10, 4 + _gainRounding), $"RETALIATE: 5 hits taken +{g:0.#}% (want +10%)");
            g = Gain("RETALIATE", S("RETALIATE"), 1, x => x.Hero.CurrentHealth = x.Hero.GetEffectiveMaxHealth() / 3);
            Check(Near(g, 30), $"RETALIATE: below half HP +{g:0.#}% (want +30%)");
            g = Gain("HEADSMAN", S("HEADSMAN"), 1, x => x.Foe.CurrentHealth = x.Foe.MaxHealth / 5);
            Check(Near(g, 100, 6), $"HEADSMAN: foe below 25% +{g:0.#}% (want +100%)");
            g = Gain("RIPOSTE", S("GUARDED SWING", "RIPOSTE"), 2, x => Stores.Add(x.Hero, "harden", 3));
            Check(Near(g, 30), $"RIPOSTE: 3 Guard +{g:0.#}% (want +30%)");
            g = Gain("FLOWING CUT", S("FLOWING CUT"), 1, x => x.Hero.Effects.MaterialConsecutiveConnects = 4);
            Check(Near(g, 20) || Near(g, 25), $"FLOWING CUT: streak 4 +{g:0.#}% (want +20..25%)");
            g = Gain("SURGICAL", S("SURGICAL"), 1, x => { At(x, 1, 20); At(x, 1, 20); At(x, 1, 20); }, x => { At(x, 1, 18); At(x, 1, 18); At(x, 1, 18); });
            Check(Near(g, 15, 5), $"SURGICAL: after 3 crits vs 3 hits +{g:0.#}% (want +15%)");
            g = Gain("FAN OF KNIVES", S("FAN OF KNIVES"), 1, x => Stores.Add(x.Foe, "bleed", 3));
            Check(Near(g, 30), $"FAN OF KNIVES: 3 Bleed +{g:0.#}% (want +30%) [{Hit(S("FAN OF KNIVES"), 1).Log}]");
            g = Gain("HEADHUNT", S("HEADHUNT"), 1, x => x.Foe.CurrentHealth = x.Foe.MaxHealth / 4);
            Check(Near(g, 100, 6), $"HEADHUNT: foe below 30% +{g:0.#}% (want +100%)");
            g = Gain("CODA", S("CODA"), 1, x => Stores.Add(x.Foe, "burn", 4));
            Check(Near(g, 20), $"CODA: 4 Burn +{g:0.#}% (want +20% AMP)");
            g = Gain("CODA", S("GUARDED SWING", "CODA"), 2, x => Stores.Add(x.Foe, "burn", 4));
            Check(Near(g, 20), $"CODA slot 2: 4 Burn +{g:0.#}% (want +20% AMP)");
            g = Gain("CLARITY", S("CLARITY"), 1, x => Stores.Add(x.Hero, "focus", 5));
            double fPlain = Gain("GUARDED SWING", S("GUARDED SWING"), 1, x => Stores.Add(x.Hero, "focus", 5));
            // CLARITY's +40% and Focus's own bonus add in the INCREASED bucket (integer math, 2026-12-08), so CLARITY's
            // total over a plain card is Focus + 40 points.
            double cl = g - fPlain;
            Check(Near(cl, 40, 6), $"CLARITY: 5 Focus +{cl:0.#} points beyond Focus itself (+{fPlain:0.#}% on a plain card) (want +40)");
            g = Gain("BATTERING RAM", S("BATTERING RAM"), 1, x => Stores.Add(x.Hero, "harden", 4));
            Check(Near(g, 20), $"BATTERING RAM: 4 Guard +{g:0.#}% (want +20%)");
            g = Gain("CARVE", S("CARVE"), 1, x => x.Foe.CurrentHealth = x.Foe.MaxHealth / 4);
            Check(Near(g, 60), $"CARVE: foe below 35% +{g:0.#}% (want +60%)");
            g = Gain("IMMOLATE", S("IMMOLATE"), 1, x => Stores.Add(x.Foe, "burn", 4));
            Check(Near(g, 20), $"IMMOLATE: 4 Burn +{g:0.#}% (want +20%)");
            g = Gain("RIPOSTE STRIKE", S("RIPOSTE STRIKE"), 1, x => x.Hero.Effects.MaterialConsecutiveConnects = 3);
            Check(Near(g, 30), $"RIPOSTE STRIKE: streak beats foe +{g:0.#}% (want +30%)");
            g = Gain("CURSE", S("CURSE"), 1, x => { Stores.Add(x.Foe, "bleed", 2); Stores.Add(x.Foe, "burn", 3); });
            Check(Near(g, 20), $"CURSE: 5 status units +{g:0.#}% (want +20%)");
            g = Gain("CONVERGENCE", S("CONVERGENCE"), 1, x => { Stores.Add(x.Foe, "bleed", 2); Stores.Add(x.Foe, "burn", 3); });
            Check(Near(g, 15), $"CONVERGENCE: 5 status units +{g:0.#}% (want +15%)");
            g = Gain("FINISHING BLOW", S("FINISHING BLOW"), 1, x => x.Foe.CurrentHealth = x.Foe.MaxHealth / 6);
            Check(Near(g, 150, 8), $"FINISHING BLOW: foe below 20% +{g:0.#}% (want +150%)");
            // Chain depth: same card at the same slot, reached by a chain vs the step forced to that slot is the same thing
            // here, so compare against a plain card of the same damage at that slot.
            Depth("TRIUMPH", 3, 20);
            Depth("PRESS ON", 3, 20);
            Depth("LAST LINK", 5, 50);
            Depth("LAST LINK", 8, 150);
        }

        /// <summary>A depth card at <paramref name="slot"/> vs the same card at slot 1, beyond what the slot's AMP gives a plain
        /// card (GUARDED SWING) between the same two slots.</summary>
        private static void Depth(string card, int slot, double wantPct)
        {
            var fill = new[] { "QUICK JAB", "GUARDED SWING", "LONG CUT", "GUT STAB", "BRUTE SWING", "HEAVY BLOW", "DOUBLE STRIKE", "ARCANE BLAST" };
            string[] StripWith(string c) { var l = fill.Where(f => f != c).Take(slot - 1).ToList(); l.Add(c); return l.ToArray(); }
            string[] StripFirst(string c) { var l = new List<string> { c }; l.AddRange(fill.Where(f => f != c).Take(slot - 1)); return l.ToArray(); }
            int deep = Hit(StripWith(card), slot).CardDmg(card), shallow = Hit(StripFirst(card), 1).CardDmg(card);
            string plain = "GUARDED SWING";
            int pDeep = Hit(StripWith(plain), slot).CardDmg(plain), pShallow = Hit(StripFirst(plain), 1).CardDmg(plain);
            double cardGain = shallow > 0 ? deep * 1.0 / shallow : 0, plainGain = pShallow > 0 ? pDeep * 1.0 / pShallow : 0;
            double extra = plainGain > 0 ? (cardGain / plainGain - 1) * 100 : double.NaN;
            // One point of rounding on the smallest hit (the plain card at slot 1) moves the ratio by 100 / pShallow %.
            double rounding = pShallow > 0 ? 100.0 / pShallow : 0;
            Check(Near(extra, wantPct, 6 + rounding), $"{card} slot {slot}: +{extra:0.#}% beyond slot AMP (want +{wantPct}%) [card {shallow}->{deep}, plain {pShallow}->{pDeep}]");
        }

        // ------------------------------------------------------------------ replays and chain control

        private static void Replays()
        {
            Name("replays");
            var r = Make("ECHO", "GUARDED SWING", "LONG CUT"); var o = At(r, 1);
            Check(o.Extra > 8, $"ECHO: replays the next card (extra {o.Extra}) [{o}]");
            r = Make("ECHO STEP", "GUARDED SWING", "LONG CUT"); o = At(r, 1);
            Check(o.Extra > 8, $"ECHO STEP: replays the next card (extra {o.Extra}) [{o}]");
            r = Make("GUARDED SWING", "WARD ECHO", "LONG CUT"); o = At(r, 2);
            Check(o.Extra > 8, $"WARD ECHO: replays the Lead (extra {o.Extra}) [{o}]");
            r = Make("RALLY", "GUARDED SWING", "LONG CUT"); o = At(r, 1);
            Check(o.Extra > 8, $"RALLY Lead: plays the finisher (extra {o.Extra}) [{o}]");
            r = Make("GUARDED SWING", "LONG CUT", "RALLY"); o = At(r, 3);
            Check(o.Extra > 8, $"RALLY Close: replays the opener (extra {o.Extra}) [{o}]");
            r = Make("METRONOME", "GUARDED SWING", "LONG CUT"); o = At(r, 1);
            Check(o.Extra < 8, $"METRONOME turn 1: no replay (extra {o.Extra}) [{o}]");
            for (int i = 0; i < 3; i++) At(r, 2);
            o = At(r, 1);
            Check(o.Extra > 8, $"METRONOME turn 5: replays the next card (extra {o.Extra}) [{o}]");
            r = Make("BREAK POINT", "GUARDED SWING", "LONG CUT");
            r.Foe.CurrentHealth = (int)(r.Foe.MaxHealth * 0.5) + 10;
            o = At(r, 1);
            var o5 = At(r, 1);
            Check(o5.Extra < 8, $"BREAK POINT: a hit that crosses no milestone plays nothing (extra {o5.Extra}) [{o5}]");
            Check(o.Extra > 8, $"BREAK POINT (extra {o.Extra}): a milestone plays the finisher (foe {r.Foe.CurrentHealth}/{r.Foe.MaxHealth}) [{o}]");
            r = Make("GUARDED SWING", "ENCORE", "LONG CUT");
            At(r, 1); At(r, 2);
            var miss = Go(r, 2);
            var after = Go(r);
            Check(after.Extra > 8, $"ENCORE (extra {after.Extra}): chain end replays the opener [miss: {miss.Log}] [next: {after}]");
            r = Make("GUARDED SWING", "HEADHUNT", "LONG CUT");
            r.Foe.CurrentHealth = 5; o = At(r, 2);
            r.Foe.CurrentHealth = r.Foe.MaxHealth; // the next foe
            var o4 = At(r, 3);
            Check(o4.Extra > 8 || o4.Plays("GUARDED SWING") == 1, $"HEADHUNT: a kill restarts the chain (the replay waits for the next foe) [{o}] then [{o4}] extra {o4.Extra}");
            r = Make("GUARDED SWING", "LONG CUT", "SWITCHBACK"); At(r, 1); At(r, 2); Go(r); int stepAfter = r.Hero.ComboStep;
            var lap = Go(r);
            var c = Make("GUARDED SWING", "LONG CUT", "QUICK JAB"); At(c, 1); At(c, 2); Go(c); int stepPlain = c.Hero.ComboStep;
            var lapPlain = Go(c);
            Check(stepAfter == 3 && stepPlain == 0, $"SWITCHBACK Close: the chain loops into the opener alive (step {stepAfter}, plain wrap {stepPlain})");
            var t = Make("TRIUMPH", "LONG CUT", "SWITCHBACK"); At(t, 1); At(t, 2); Go(t); int looped = Go(t).CardDmg("TRIUMPH");
            var t0 = Make("TRIUMPH", "LONG CUT", "QUICK JAB"); At(t0, 1); At(t0, 2); Go(t0); int wrapped = Go(t0).CardDmg("TRIUMPH");
            // The loop keeps the chain alive: TRIUMPH's +30% at step 3 and 3 completed actions of linear AMP.
            int wrappedAtDepth = (int)Math.Round(wrapped * ActionUtilities.SlotMultiplier(t.Hero.GetComboAmplifier(), 3, hero: true));
            Check(PctNear(looped, wrappedAtDepth, 30, 5), $"SWITCHBACK: the next lap keeps the chain's depth (TRIUMPH at step 3 {Pct(looped, wrappedAtDepth)} over a fresh chain with the same AMP, want +30%)");
            r = Make("SLAM DOWN", "GUARDED SWING", "LONG CUT"); At(r, 1);
            Check(r.Hero.ComboStep == 0, $"SLAM DOWN: chain ends (step after {r.Hero.ComboStep})");
        }

        // ------------------------------------------------------------------ boosts for later swings

        private static void NextCard()
        {
            Name("next card");
            var c = Make("GUARDED SWING", "CRUSH"); At(c, 1); int without = At(c, 2).CardDmg("CRUSH");
            var r = Make("BLOOD OATH", "CRUSH"); At(r, 1); int with = At(r, 2).CardDmg("CRUSH");
            Check(PctNear(with, without, 40), $"BLOOD OATH: next Payoff {Pct(with, without)} (want +40%) [{without} -> {with}]");
            r = Make("OPENING GAMBIT", "CRUSH"); At(r, 1); with = At(r, 2).CardDmg("CRUSH");
            Check(PctNear(with, without, 30), $"OPENING GAMBIT: next Payoff {Pct(with, without)} (want +30%) [{without} -> {with}]");
            c = Make("GUARDED SWING", "CRUSH"); At(c, 1); without = At(c, 2, 15).CardDmg("CRUSH");
            r = Make("TAKING AIM", "CRUSH"); At(r, 1, 20); with = At(r, 2, 15).CardDmg("CRUSH");
            // The boost is granted on a crit, and a crit doubles what its swing grants (Rebuild Q7): +30% lands as +60%.
            Check(PctNear(with, without, 60, 6), $"TAKING AIM: its crit boosts the next card {Pct(with, without)} (want +30% x crit 2 = +60%) [{without} -> {with}]");
            r = Make("TAKING AIM", "GUARDED SWING"); At(r, 1); var o = At(r, 2, 18);
            Check(o.Log.Contains("CRIT", StringComparison.OrdinalIgnoreCase), $"TAKING AIM: an 18 crits after it [{o.Log}]");

            c = Make("QUICK JAB", "GUARDED SWING", "LONG CUT"); At(c, 1); int b2 = At(c, 2).CardDmg("GUARDED SWING"); int b3 = At(c, 3).CardDmg("LONG CUT");
            r = Make("WIND UP", "GUARDED SWING", "LONG CUT"); At(r, 1); int n2 = At(r, 2).CardDmg("GUARDED SWING"); int n3 = At(r, 3).CardDmg("LONG CUT");
            Check(PctNear(n2, b2, 50) || PctNear(n3, b3, 50), $"WIND UP: next turn a roll hits +50% (next {Pct(n2, b2)}, after {Pct(n3, b3)})");

            c = Make("QUICK JAB", "GUARDED SWING"); At(c, 1); int open0 = Go(c).CardDmg("QUICK JAB");
            r = Make("SLAM DOWN", "GUARDED SWING"); At(r, 1); var next = Go(r); int open1 = next.CardDmg("SLAM DOWN");
            c = Make("SLAM DOWN", "GUARDED SWING"); At(c, 1, 5); int open2 = At(c, 1).CardDmg("SLAM DOWN");
            Check(PctNear(open1, open2, 50), $"SLAM DOWN: next opener +50% {Pct(open1, open2)} [{next}]");

            r = Make("PRELUDE", "GUARDED SWING", "LONG CUT", "GUT STAB"); At(r, 1);
            var pre = new[] { At(r, 2).CardDmg("GUARDED SWING"), At(r, 3).CardDmg("LONG CUT"), At(r, 4).CardDmg("GUT STAB") };
            c = Make("QUICK JAB", "GUARDED SWING", "LONG CUT", "GUT STAB"); At(c, 1);
            var bas = new[] { At(c, 2).CardDmg("GUARDED SWING"), At(c, 3).CardDmg("LONG CUT"), At(c, 4).CardDmg("GUT STAB") };
            Check(pre[0] > bas[0] && pre[1] > bas[1] && pre[2] > bas[2], $"PRELUDE: AMP ramps on the next three slots ({string.Join("/", bas)} -> {string.Join("/", pre)})");

            r = Make("LOADED DICE", "GUARDED SWING"); At(r, 1); o = At(r, 2, 5);
            Check(o.Plays("GUARDED SWING") == 1 && o.Log.Contains("CRIT", StringComparison.OrdinalIgnoreCase), $"LOADED DICE: the next roll is a 20 [{o.Log}]");
            At(r, 1); o = At(r, 2, 5);
            Check(o.Plays("GUARDED SWING") == 0, $"LOADED DICE: once a fight [{o.Log}]");

            r = Make("WHETSTONE"); int w1 = At(r, 1).CardDmg("WHETSTONE"); int w2 = At(r, 1).CardDmg("WHETSTONE");
            Check(w2 > w1, $"WHETSTONE: first hit grants weapon damage ({w1} -> {w2})");

            int below = JustBelowLink(2);
            foreach (var card in new[] { "STEADY HANDS", "MARCH", "SHADOWSTEP", "MOMENTUM", "IRON NERVE", "CASH IN" })
            {
                int d = below;
                r = Make(card, "GUARDED SWING", "LONG CUT");
                if (card == "CASH IN") Stores.Add(r.Hero, "harden", 3);
                At(r, 1); o = At(r, 2, d);
                c = Make("QUICK JAB", "GUARDED SWING", "LONG CUT"); At(c, 1); var co = At(c, 2, d);
                Check(o.Plays("GUARDED SWING") == 1 && co.Plays("GUARDED SWING") == 0, $"{card}: steadier next link (a {d} links after it, not after a plain card) [{o.Log}] vs [{co.Log}]");
            }
        }

        // ------------------------------------------------------------------ cash verbs

        private static void Verbs()
        {
            Name("verbs");
            double g = Gain("HEADSMAN", S("HEADSMAN"), 1, x => Stores.Add(x.Foe, "stagger", 4));
            var r = Make("HEADSMAN"); Stores.Add(r.Foe, "stagger", 4); At(r, 1);
            Check(g > 5 && Get(r.Foe, "stagger") == 0, $"HEADSMAN: cashes 4 Stagger +{g:0.#}%, left {Get(r.Foe, "stagger")}");
            g = Gain("DETONATE", S("DETONATE"), 1, x => Stores.Add(x.Foe, "bleed", 4));
            r = Make("DETONATE"); Stores.Add(r.Foe, "bleed", 4); At(r, 1);
            Check(g > 5 && Get(r.Foe, "bleed") == 0 && Get(r.Foe, "burn") >= 1, $"DETONATE: +{g:0.#}%, bleed left {Get(r.Foe, "bleed")}, burn {Get(r.Foe, "burn")}");
            g = Gain("BURST", S("BURST"), 1, x => Stores.Add(x.Foe, "burn", 4));
            r = Make("BURST"); Stores.Add(r.Foe, "burn", 4); At(r, 1);
            Check(g > 5 && Get(r.Foe, "burn") == 0 && Get(r.Foe, "expose") >= 1, $"BURST: +{g:0.#}%, burn left {Get(r.Foe, "burn")}, expose {Get(r.Foe, "expose")}");
            g = Gain("CASH IN", S("CASH IN"), 1, x => Stores.Add(x.Hero, "harden", 4));
            r = Make("CASH IN"); Stores.Add(r.Hero, "harden", 4); At(r, 1);
            Check(g > 5 && Get(r.Hero, "harden") == 0, $"CASH IN: cashes 4 Guard +{g:0.#}%, left {Get(r.Hero, "harden")}");
            r = Make("PRELUDE", "CODA", "GUARDED SWING", "LONG CUT"); At(r, 1); int coda = At(r, 2).CardDmg("CODA");
            var c = Make("QUICK JAB", "CODA", "GUARDED SWING", "LONG CUT"); At(c, 1); int codaBase = At(c, 2).CardDmg("CODA");
            Check(coda > codaBase, $"CODA: queued grants land here ({codaBase} -> {coda})");
        }

        // ------------------------------------------------------------------ the rest

        private static void Misc()
        {
            Name("misc");
            var r = Make("GUARDED SWING", "LONG CUT", "SECOND WIND");
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 2; int hp = r.Hero.CurrentHealth; At(r, 3);
            Check(r.Hero.CurrentHealth > hp, $"SECOND WIND: heals ({hp} -> {r.Hero.CurrentHealth})");
            r = Make("GRIMOIRE PAGE", "LOADED DICE", "GUARDED SWING"); At(r, 1); At(r, 2); At(r, 3, 5); At(r, 2); var o = At(r, 3, 5);
            Check(o.Plays("GUARDED SWING") == 1, $"GRIMOIRE PAGE: LOADED DICE works twice [{o.Log}]");
            r = Make("WILD CARD", "STAB", "BOLT", "SHOVE"); At(r, 1); At(r, 2); At(r, 3); At(r, 4);
            Check(Get(r.Foe, "bleed") + Get(r.Foe, "burn") + Get(r.Foe, "rattle") >= 3, $"WILD CARD: statuses still land (bleed {Get(r.Foe, "bleed")} burn {Get(r.Foe, "burn")} rattle {Get(r.Foe, "rattle")})");
        }
    }
}
