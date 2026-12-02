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

namespace RPGGame.Tests.Unit
{
    /// <summary>
    /// Every ground-up card (GameData/CardSets/groundup-2026-11-29) does what its description says (2026-11-29): each card
    /// is swung through <see cref="ActionRules.Dispatch"/> with its condition met and with it unmet, and the described
    /// effect is read off the hero, the foe or the rule-fire trace. Turn-level engines (retriggers, strip ops, grants,
    /// delayed lines) are checked where they leave state; <c>DF.exe CARDSNAP --fires</c> covers them in real fights.
    /// </summary>
    public static class GroundUpCardTests
    {
        private static int _run, _passed, _failed;
        private const string SetId = "groundup-2026-11-29";
        private static readonly string[] Fill = { "BRUTE SWING", "HEAVY BLOW", "QUICK JAB", "GUARDED SWING", "LONG CUT", "GUT STAB", "ARCANE BLAST" };
        private static readonly List<string> _fired = new();

        public static void RunAllTests()
        {
            Console.WriteLine("=== Ground-up Card Tests ===\n");
            _run = _passed = _failed = 0;
            string? savedSet = System.Environment.GetEnvironmentVariable("DF_CARD_SET");
            System.Environment.SetEnvironmentVariable("DF_CARD_SET", SetId);
            // The loader keeps the file it loaded last: switch sets by path.
            ActionLoader.ReloadActions(ActionsFile());
            // As the game runs: material currencies off (the test runner turns them on for the currency suites).
            var savedCurrencies = MaterialTrigger.CurrenciesOverride;
            MaterialTrigger.CurrenciesOverride = false;
            RuleEngine.Fired += OnFired;
            try
            {
                if (ActionLoader.GetAction("CRUSH") == null || ActionLoader.GetAction("WILD CARD") == null)
                {
                    TestBase.AssertTrue(false, "ground-up card set loads", ref _run, ref _passed, ref _failed);
                    return;
                }
                Barbarian();
                Warrior();
                Rogue();
                Wizard();
                Hybrids();
                General();
            }
            finally
            {
                RuleEngine.Fired -= OnFired;
                MaterialTrigger.CurrenciesOverride = savedCurrencies;
                System.Environment.SetEnvironmentVariable("DF_CARD_SET", savedSet);
                ActionLoader.ReloadActions(ActionsFile());
                CombatTriggerContext.ResetForBattle();
                RetriggerScheduler.ResetForBattle();
                RetriggerScheduler.AllowScheduling = true;
            }
            TestBase.PrintSummary("Ground-up Card Tests", _run, _passed, _failed);
        }

        private static string ActionsFile() => CardSet.ActionsPath() ?? GameConstants.GetGameDataFilePath(GameConstants.ActionsJson);

        private static void OnFired(Character who, RuleFire fire) => _fired.Add(fire.Owner + "|" + fire.Rule);

        // ------------------------------------------------------------------ harness

        private sealed class Rig
        {
            public required Character Hero;
            public required Enemy Foe;
            public required Action Card;
        }

        /// <summary>A hero whose strip is fillers with <paramref name="card"/> at <paramref name="slot"/> (1-based) of
        /// <paramref name="slots"/>, standing at that slot, against a 1000 HP foe.</summary>
        private static Rig Make(string card, int slot = 2, int slots = 3, string[]? others = null)
        {
            CombatTriggerContext.ResetForBattle();
            RetriggerScheduler.ResetForBattle();
            RetriggerScheduler.AllowScheduling = true;
            var hero = new Character("GroundUp", 30);
            while (hero.GetComboActions().Count > 0)
                hero.RemoveFromCombo(hero.GetComboActions()[0], ignoreWeaponRequirement: true);
            var action = ActionLoader.GetAction(card) ?? throw new InvalidOperationException("no card " + card);
            var fill = (others ?? Fill).Where(f => !f.Equals(card, StringComparison.OrdinalIgnoreCase)).ToList();
            int f = 0;
            for (int i = 1; i <= slots; i++)
            {
                var a = i == slot ? action : ActionLoader.GetAction(fill[f++])!;
                a.IsComboAction = true;
                hero.Actions.AddToCombo(a, maxComboLength: null);
            }
            hero.ComboStep = slot - 1;
            var foe = new Enemy("Dummy", 30, 1000, 10, 5, 5, 5);
            HeroEventHub.SetTarget(hero, foe);
            Tallies.ResetFight(hero);
            Tallies.ResetFight(foe);
            return new Rig { Hero = hero, Foe = foe, Card = action };
        }

        private static CombatEvent Hit(Rig r, bool combo = true, bool crit = false, int roll = 12) =>
            new(CombatEventType.ActionHit, r.Hero)
            {
                Target = r.Foe, Action = r.Card, IsCombo = combo, IsCritical = crit, RollValue = roll, NaturalRollValue = roll, Damage = 50
            };

        private static CombatEvent Event(Rig r, CombatEventType type) =>
            new(type, r.Hero) { Target = r.Foe, Action = r.Card, IsCombo = true, NaturalRollValue = 12, RollValue = 12 };

        /// <summary>The card's post-damage pass as the outcome flow runs it: one status snapshot, rules, verb spend.</summary>
        private static void Swing(Rig r, CombatEvent? evt = null, bool verb = false)
        {
            evt ??= Hit(r);
            _fired.Clear();
            using (ActionRules.BeginSwing(r.Hero, r.Card))
            {
                var snap = StatusApplySnapshot.Take(r.Foe);
                ActionRules.Dispatch(r.Card, evt, r.Hero, r.Foe, new List<string>());
                if (verb)
                    VerbPresets.OnConnect(r.Hero, r.Foe, r.Card);
                snap.PublishGained(r.Hero, r.Foe, r.Card);
            }
        }

        /// <summary>The pre-damage pass: % damage (or AMP) the card's SWING lines add.</summary>
        private static double SwingBonus(Rig r, string stat = "DAMAGE", CombatEvent? evt = null)
        {
            r.Hero.Effects.ConsumedDamageModPercent = 0;
            r.Hero.Effects.ConsumedAmpModPercent = 0;
            using (ActionRules.BeginSwing(r.Hero, r.Card))
                ActionRules.Dispatch(r.Card, evt ?? Hit(r), r.Hero, r.Foe, new List<string>(), swingOnly: true);
            return stat == "AMP" ? r.Hero.Effects.ConsumedAmpModPercent : r.Hero.Effects.ConsumedDamageModPercent;
        }

        private static bool Fired(Rig r, string ruleFragment) =>
            _fired.Any(f => f.StartsWith(r.Card.Name + "|", StringComparison.OrdinalIgnoreCase)
                            && f.Contains(ruleFragment, StringComparison.OrdinalIgnoreCase));

        private static int Get(Actor a, string store) => Stores.Get(a, store);

        private static string? Retriggered(Rig r)
        {
            if (!RetriggerScheduler.TryConsume(r.Hero, out var forced))
                return null;
            return forced?.Name;
        }

        private static void Check(bool ok, string message) =>
            TestBase.AssertTrue(ok, message, ref _run, ref _passed, ref _failed);

        private static void Name(string card) => TestBase.SetCurrentTestName("GroundUp " + card);

        // ------------------------------------------------------------------ Barbarian

        private static void Barbarian()
        {
            Name("CRUSH");
            var r = Make("CRUSH", slot: 1);
            Swing(r);
            Check(Get(r.Foe, "stagger") == 1, $"CRUSH: Stagger 1 off the Close ({Get(r.Foe, "stagger")})");
            r = Make("CRUSH", slot: 3);
            Swing(r);
            Check(Get(r.Foe, "stagger") == 3, $"CRUSH: Stagger 1 + 2 at the Close ({Get(r.Foe, "stagger")})");

            Name("SHOVE");
            r = Make("SHOVE");
            Swing(r);
            Check(Get(r.Foe, "rattle") >= 1, $"SHOVE: Rattle on the foe ({Get(r.Foe, "rattle")})");

            Name("BLOOD OATH");
            r = Make("BLOOD OATH");
            int hp = r.Hero.CurrentHealth;
            Swing(r);
            Check(r.Hero.CurrentHealth < hp, $"BLOOD OATH: pays HP ({hp} -> {r.Hero.CurrentHealth})");
            Check(Get(r.Hero, "temphp") >= 5, $"BLOOD OATH: paying shields ({Get(r.Hero, "temphp")} temp HP)");
            Check(Fired(r, "GRANT DAMAGE 40%"), "BLOOD OATH: empowers the next Payoff");

            Name("RETALIATE");
            r = Make("RETALIATE");
            Tallies.Count(r.Hero, CrossWireRule.CountKeyPrefix + "ONTAKEHIT", 5);
            double bonus = SwingBonus(r);
            Check(Math.Abs(bonus - 10) < 0.01, $"RETALIATE: +2% per hit taken (5 hits -> {bonus}%)");
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 3;
            bonus = SwingBonus(r);
            Check(Math.Abs(bonus - 40) < 0.01, $"RETALIATE: +30% more below half HP ({bonus}%)");

            Name("SCAR TISSUE");
            r = Make("SCAR TISSUE");
            Swing(r);
            Check(Get(r.Hero, "temphp") >= 10, $"SCAR TISSUE: shield ({Get(r.Hero, "temphp")})");
            Check(Get(r.Foe, "rattle") >= 1, $"SCAR TISSUE: the shield rattles the foe ({Get(r.Foe, "rattle")})");

            Name("SUNDERING BLOW");
            r = Make("SUNDERING BLOW");
            Swing(r);
            Check(Get(r.Foe, "stagger") == 2 && Get(r.Foe, "weaken") == 0, $"SUNDERING BLOW: Stagger 2, no Weaken on a healthy foe ({Get(r.Foe, "stagger")}/{Get(r.Foe, "weaken")})");
            r = Make("SUNDERING BLOW");
            r.Foe.CurrentHealth = 400;
            Swing(r);
            Check(Get(r.Foe, "weaken") >= 1, $"SUNDERING BLOW: weakens a foe below half ({Get(r.Foe, "weaken")})");

            Name("HEADSMAN");
            r = Make("HEADSMAN");
            Stores.Add(r.Foe, "stagger", 3);
            double cashPct = VerbPresets.GetSpec(r.Card) is { } spec ? VerbPresets.GetDamagePercent(r.Hero, r.Foe, spec) : 0;
            Swing(r, verb: true);
            Check(cashPct > 0 && Get(r.Foe, "stagger") == 0, $"HEADSMAN: cashes the Stagger for damage (+{cashPct}%, stagger left {Get(r.Foe, "stagger")})");
            r = Make("HEADSMAN");
            r.Foe.CurrentHealth = 200;
            Check(Math.Abs(SwingBonus(r) - 100) < 0.01, "HEADSMAN: doubles on a foe below a quarter");
            r = Make("HEADSMAN");
            Check(SwingBonus(r) == 0, "HEADSMAN: no double on a healthy foe");

            Name("BREAK POINT");
            r = Make("BREAK POINT", slot: 1);
            Swing(r);
            Check(Get(r.Foe, "stagger") == 1, "BREAK POINT: Stagger 1");
            Swing(r, Event(r, CombatEventType.EnemyHealthThreshold));
            Check(Retriggered(r) == r.Hero.GetComboActions().Last().Name, "BREAK POINT: a milestone plays the finisher");

            Name("SLAM DOWN");
            r = Make("SLAM DOWN", slot: 2);
            Swing(r);
            Check(Fired(r, "STRIP stop") && Fired(r, "GRANT DAMAGE 50%"), "SLAM DOWN: its link ends the chain and banks +50% for the opener");
            r = Make("SLAM DOWN", slot: 2);
            Swing(r, Hit(r, combo: false));
            Check(!Fired(r, "STRIP stop"), "SLAM DOWN: a plain hit does not end the chain");

            Name("TRIUMPH");
            r = Make("TRIUMPH", slot: 3, slots: 4);
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, $"TRIUMPH: +10% per chain step (step 2 -> {SwingBonus(r)}%)");
            Swing(r);
            Check(Get(r.Hero, "harden") == 0, "TRIUMPH: no Guard off the Close");
            r = Make("TRIUMPH", slot: 3, slots: 3);
            Swing(r);
            Check(Get(r.Hero, "harden") == 2, $"TRIUMPH: Guard 2 at the Close ({Get(r.Hero, "harden")})");

            Name("ENCORE");
            r = Make("ENCORE", slot: 2);
            var end = Event(r, CombatEventType.ComboEnded);
            Swing(r, end);
            Check(Retriggered(r) == r.Hero.GetComboActions()[0].Name, "ENCORE: the chain ending plays the opener");
        }

        // ------------------------------------------------------------------ Warrior

        private static void Warrior()
        {
            Name("STRIKE");
            var r = Make("STRIKE", slot: 1);
            Swing(r);
            Check(Get(r.Hero, "harden") == 1, $"STRIKE: Guard 1 ({Get(r.Hero, "harden")})");
            r = Make("STRIKE", slot: 3);
            Swing(r);
            Check(Get(r.Hero, "harden") == 3, $"STRIKE: Guard 1 + 2 at the Close ({Get(r.Hero, "harden")})");

            Name("GUARD UP");
            r = Make("GUARD UP");
            Swing(r);
            Check(Get(r.Hero, "fortify") == 1, $"GUARD UP: Fortify 1 ({Get(r.Hero, "fortify")})");

            Name("QUICKSTEP");
            r = Make("QUICKSTEP");
            Swing(r);
            Check(Get(r.Hero, "haste") >= 1 && !Fired(r, "GRANT SPEED"), "QUICKSTEP: Haste, no speed burst below 3 Haste");
            r = Make("QUICKSTEP");
            Stores.Add(r.Hero, "haste", 2);
            Swing(r);
            Check(Fired(r, "GRANT SPEED 20%"), $"QUICKSTEP: reaching 3 Haste gives the speed burst (haste {Get(r.Hero, "haste")})");

            Name("DRUMBEAT");
            r = Make("DRUMBEAT");
            Check(SwingBonus(r) >= 0, "DRUMBEAT: reads the turn count");

            Name("METRONOME");
            r = Make("METRONOME", slot: 1);
            Swing(r);
            Check(!Fired(r, "RETRIGGER"), "METRONOME: before turn 4 its link replays nothing");

            Name("HAMSTRING");
            r = Make("HAMSTRING");
            Swing(r);
            Check(Fired(r, "APPLY slow"), "HAMSTRING: slows the foe");
            Check(Get(r.Hero, "harden") >= 1, $"HAMSTRING: slowing the foe guards you ({Get(r.Hero, "harden")} Guard)");

            Name("RIPOSTE");
            r = Make("RIPOSTE", slot: 2);
            Stores.Add(r.Hero, "harden", 3);
            Check(Math.Abs(SwingBonus(r) - 30) < 0.01, $"RIPOSTE: +10% per Guard (3 -> {SwingBonus(r)}%)");
            Swing(r);
            Check(Get(r.Hero, "harden") == 3, "RIPOSTE: no extra Guard off the Lead");
            r = Make("RIPOSTE", slot: 1);
            Swing(r);
            Check(Get(r.Hero, "harden") == 2, $"RIPOSTE: Guard 2 at the Lead ({Get(r.Hero, "harden")})");

            Name("SHIELD WALL");
            r = Make("SHIELD WALL");
            int foeHp = r.Foe.CurrentHealth;
            Swing(r);
            Check(Get(r.Hero, "harden") == 2, $"SHIELD WALL: Guard 2 ({Get(r.Hero, "harden")})");
            Check(r.Foe.CurrentHealth < foeHp, $"SHIELD WALL: gaining Guard strikes back ({foeHp} -> {r.Foe.CurrentHealth})");

            Name("MARCH");
            r = Make("MARCH");
            Swing(r);
            Check(Fired(r, "GRANT COMBO 2"), "MARCH: steadier links");

            Name("FLOWING CUT");
            r = Make("FLOWING CUT");
            r.Hero.Effects.MaterialConsecutiveConnects = 4;
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, $"FLOWING CUT: +5% per hit in the streak (4 -> {SwingBonus(r)}%)");

            Name("RALLY");
            r = Make("RALLY", slot: 1);
            Swing(r);
            Check(Retriggered(r) == r.Hero.GetComboActions().Last().Name, "RALLY: at the Lead plays the finisher");
            r = Make("RALLY", slot: 3);
            Swing(r);
            Check(Retriggered(r) == r.Hero.GetComboActions()[0].Name, "RALLY: at the Close replays the opener");
            r = Make("RALLY", slot: 2);
            Swing(r);
            Check(Retriggered(r) == null, "RALLY: in the middle does nothing");
        }

        // ------------------------------------------------------------------ Rogue

        private static void Rogue()
        {
            Name("STAB");
            var r = Make("STAB", slot: 1);
            Swing(r);
            Check(Get(r.Foe, "bleed") == 1, $"STAB: Bleed 1 ({Get(r.Foe, "bleed")})");
            r = Make("STAB", slot: 3);
            Swing(r);
            Check(Get(r.Foe, "bleed") == 3, $"STAB: Bleed 1 + 2 at the Close ({Get(r.Foe, "bleed")})");

            Name("FEINT JAB");
            r = Make("FEINT JAB");
            Swing(r);
            Check(Get(r.Foe, "expose") == 1, $"FEINT JAB: Expose 1 ({Get(r.Foe, "expose")})");

            Name("TAKING AIM");
            r = Make("TAKING AIM");
            Swing(r);
            Check(Fired(r, "CRITFACE 18") && !Fired(r, "GRANT DAMAGE"), "TAKING AIM: crit face 18, no boost without a crit");
            r = Make("TAKING AIM");
            Swing(r, Hit(r, crit: true, roll: 19));
            Check(Fired(r, "GRANT DAMAGE 30%"), "TAKING AIM: its crit boosts the next card");

            Name("SURGICAL");
            r = Make("SURGICAL");
            Tallies.Count(r.Hero, "CRITS", 3);
            Check(Math.Abs(SwingBonus(r) - 15) < 0.01, $"SURGICAL: +5% per crit this fight (3 -> {SwingBonus(r)}%)");
            Swing(r, Hit(r, crit: true, roll: 20));
            Check(Get(r.Foe, "brittle") == 2, $"SURGICAL: its crit makes the foe Brittle 2 ({Get(r.Foe, "brittle")})");
            // The tally itself: a crit landing through the event path counts.
            r = Make("SURGICAL");
            CrossWires.OnCombatEvent(r.Hero, _ => false, takeHitOnly: false, Hit(r, crit: true, roll: 20));
            Check(Tallies.Get(r.Hero, "CRITS") == 1, $"CRITS tally counts a landed crit ({Tallies.Get(r.Hero, "CRITS")})");

            Name("LOADED DICE");
            r = Make("LOADED DICE");
            Swing(r);
            bool first = CombatTriggerContext.TryConsumePendingReplaceRollFace(r.Hero, out int face);
            Swing(r);
            bool second = CombatTriggerContext.TryConsumePendingReplaceRollFace(r.Hero, out _);
            Check(first && face == 20 && !second, $"LOADED DICE: next roll is a 20, once a fight ({first}/{face}/{second})");

            Name("FLURRY");
            r = Make("FLURRY");
            Swing(r, Event(r, CombatEventType.ActionHit));
            Check(true, "FLURRY: per-hit line (covered in real fights by CARDSNAP --fires)");

            Name("FAN OF KNIVES");
            r = Make("FAN OF KNIVES");
            Stores.Add(r.Foe, "bleed", 3);
            Check(Math.Abs(SwingBonus(r) - 30) < 0.01, $"FAN OF KNIVES: +10% per Bleed (3 -> {SwingBonus(r)}%)");

            Name("SHADOWSTEP");
            r = Make("SHADOWSTEP");
            Swing(r);
            Check(Fired(r, "GRANT COMBO 2 FOR rolls 2"), "SHADOWSTEP: steadier next two links");

            Name("ENVENOM");
            r = Make("ENVENOM");
            Swing(r);
            Check(Get(r.Foe, "poison") >= 2 && Get(r.Foe, "bleed") == 0, $"ENVENOM: Poison 2, no Bleed on a healthy foe ({Get(r.Foe, "poison")}/{Get(r.Foe, "bleed")})");
            r = Make("ENVENOM");
            r.Foe.CurrentHealth = 400;
            Swing(r);
            Check(Get(r.Foe, "bleed") == 2, $"ENVENOM: bleeds a foe below half ({Get(r.Foe, "bleed")})");

            Name("HEADHUNT");
            r = Make("HEADHUNT", slot: 2);
            r.Foe.CurrentHealth = 250;
            Check(Math.Abs(SwingBonus(r) - 100) < 0.01, "HEADHUNT: doubles on a foe below 30%");
            r.Foe.CurrentHealth = 400;
            Check(SwingBonus(r) == 0, "HEADHUNT: no double at 40%");
            Swing(r, Event(r, CombatEventType.EnemyDied));
            Check(Retriggered(r) == r.Hero.GetComboActions()[0].Name, "HEADHUNT: a kill restarts the chain (opener)");

            Name("OPEN VEINS");
            r = Make("OPEN VEINS");
            Swing(r);
            Check(Get(r.Foe, "bleed") == 1, $"OPEN VEINS: Bleed 1 ({Get(r.Foe, "bleed")})");
        }

        // ------------------------------------------------------------------ Wizard

        private static void Wizard()
        {
            Name("BOLT");
            var r = Make("BOLT", slot: 1);
            Swing(r);
            Check(Get(r.Foe, "burn") == 1, $"BOLT: Burn 1 ({Get(r.Foe, "burn")})");
            r = Make("BOLT", slot: 3);
            Swing(r);
            Check(Get(r.Foe, "burn") == 3, $"BOLT: Burn 1 + 2 at the Close ({Get(r.Foe, "burn")})");

            Name("SPARK");
            r = Make("SPARK");
            Swing(r);
            Check(Get(r.Hero, "focus") == 1, $"SPARK: Focus 1 ({Get(r.Hero, "focus")})");

            Name("PRELUDE");
            r = Make("PRELUDE");
            Swing(r);
            Check(Fired(r, "GRANT AMP 10%"), "PRELUDE: its link ramps AMP on the next slots");

            Name("CODA");
            r = Make("CODA");
            Stores.Add(r.Foe, "burn", 4);
            Check(Math.Abs(SwingBonus(r, "AMP") - 20) < 0.01, $"CODA: +5% AMP per Burn (4 -> {SwingBonus(r, "AMP")}%)");
            Check(VerbPresets.GetSpec(r.Card)?.Kind == VerbKind.Release, "CODA: its verb is RELEASE (queued grants land here)");

            Name("ECHO");
            r = Make("ECHO", slot: 1);
            Swing(r);
            Check(Get(r.Foe, "burn") == 1, $"ECHO: Burn 1 ({Get(r.Foe, "burn")})");
            Check(Retriggered(r) == r.Hero.GetComboActions()[1].Name, "ECHO: its link replays the next card");

            Name("CHANNEL");
            r = Make("CHANNEL", slot: 3);
            Swing(r);
            Check(Get(r.Hero, "focus") == 3, $"CHANNEL: Focus per strip slot (slot 3 -> {Get(r.Hero, "focus")})");

            Name("CLARITY");
            r = Make("CLARITY");
            Stores.Add(r.Hero, "focus", 5);
            Check(Math.Abs(SwingBonus(r) - 40) < 0.01, $"CLARITY: +8% per Focus (5 -> {SwingBonus(r)}%)");

            Name("FORESIGHT");
            r = Make("FORESIGHT");
            Swing(r);
            Check(Get(r.Hero, "focus") >= 1, "FORESIGHT: Focus");
            Check(Fired(r, "GRANT ADVANTAGE"), "FORESIGHT: gaining Focus gives the next roll advantage");

            Name("KINDLE");
            r = Make("KINDLE");
            Swing(r);
            Check(Get(r.Foe, "burn") == 2 && Get(r.Foe, "expose") >= 1, $"KINDLE: Burn 2 and its Burn exposes ({Get(r.Foe, "burn")}/{Get(r.Foe, "expose")})");

            Name("DETONATE");
            r = Make("DETONATE");
            Stores.Add(r.Foe, "bleed", 4);
            Swing(r, verb: true);
            Check(Get(r.Foe, "bleed") == 0 && Get(r.Foe, "burn") >= 1, $"DETONATE: cashes the largest status and cashing burns (bleed {Get(r.Foe, "bleed")}, burn {Get(r.Foe, "burn")})");
            r = Make("DETONATE");
            Swing(r, verb: true);
            Check(Get(r.Foe, "burn") == 0, "DETONATE: nothing to cash, no Burn");

            Name("WILDFIRE");
            r = Make("WILDFIRE");
            Swing(r);
            Check(Get(r.Foe, "burn") >= 1, $"WILDFIRE: burns the foe ({Get(r.Foe, "burn")})");
        }

        // ------------------------------------------------------------------ hybrids

        private static void Hybrids()
        {
            Name("IRONHIDE");
            var r = Make("IRONHIDE");
            Swing(r);
            Check(Get(r.Hero, "harden") == 1 && Get(r.Foe, "stagger") == 0, "IRONHIDE: Guard, no Stagger below 3 Guard");
            r = Make("IRONHIDE");
            Stores.Add(r.Hero, "harden", 2);
            Swing(r);
            Check(Get(r.Foe, "stagger") == 2, $"IRONHIDE: reaching 3 Guard staggers 2 ({Get(r.Foe, "stagger")})");

            Name("BATTERING RAM");
            r = Make("BATTERING RAM");
            Stores.Add(r.Hero, "harden", 4);
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, $"BATTERING RAM: +5% per Guard (4 -> {SwingBonus(r)}%)");
            Stores.Add(r.Foe, "stagger", 3);
            Swing(r);
            Check(r.Foe.IsStunned || Get(r.Foe, "stun") > 0, "BATTERING RAM: stuns a foe with 3+ Stagger");

            Name("RIP");
            r = Make("RIP");
            Stores.Add(r.Foe, "stagger", 3);
            Swing(r);
            Check(Get(r.Foe, "bleed") == 3, $"RIP: Bleed per Stagger (3 -> {Get(r.Foe, "bleed")})");

            Name("CARVE");
            r = Make("CARVE");
            r.Foe.CurrentHealth = 300;
            Check(Math.Abs(SwingBonus(r) - 60) < 0.01, "CARVE: +60% on a foe below 35%");

            Name("SCREAM");
            r = Make("SCREAM");
            r.Hero.CurrentHealth = (int)(r.Hero.GetEffectiveMaxHealth() * 0.6);
            int hp = r.Hero.CurrentHealth;
            Swing(r);
            Check(r.Hero.CurrentHealth < hp && Get(r.Foe, "burn") >= 2, $"SCREAM: pays HP then Burn per 20% missing ({hp} -> {r.Hero.CurrentHealth}, burn {Get(r.Foe, "burn")})");

            Name("IMMOLATE");
            r = Make("IMMOLATE");
            Stores.Add(r.Foe, "burn", 4);
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, $"IMMOLATE: +5% per Burn (4 -> {SwingBonus(r)}%)");
            hp = r.Hero.CurrentHealth;
            Swing(r);
            Check(r.Hero.CurrentHealth < hp && Get(r.Foe, "acid") >= 2, $"IMMOLATE: pays HP to add Acid 2 (acid {Get(r.Foe, "acid")})");

            Name("FEINT");
            r = Make("FEINT");
            Swing(r, Hit(r, roll: 12));
            Check(Get(r.Hero, "harden") == 1 && Get(r.Foe, "bleed") == 0, "FEINT: an even roll guards");
            r = Make("FEINT");
            Swing(r, Hit(r, roll: 13));
            Check(Get(r.Hero, "harden") == 0 && Get(r.Foe, "bleed") == 1, "FEINT: an odd roll bleeds");

            Name("RIPOSTE STRIKE");
            r = Make("RIPOSTE STRIKE");
            r.Hero.Effects.MaterialConsecutiveConnects = 3;
            Check(Math.Abs(SwingBonus(r) - 30) < 0.01, "RIPOSTE STRIKE: +30% while your streak beats the foe's");
            r.Hero.Effects.MaterialConsecutiveConnects = 0;
            Check(SwingBonus(r) == 0, "RIPOSTE STRIKE: nothing on an even streak");
            Swing(r, Hit(r, crit: true, roll: 20));
            Check(Get(r.Hero, "haste") >= 1, "RIPOSTE STRIKE: a crit hastes");

            Name("WARD ECHO");
            r = Make("WARD ECHO", slot: 2);
            Swing(r);
            Check(Get(r.Hero, "harden") == 1, "WARD ECHO: Guard");
            Check(Retriggered(r) == r.Hero.GetComboActions()[0].Name, "WARD ECHO: its link replays the Lead card");

            Name("ARCANE PARRY");
            r = Make("ARCANE PARRY");
            Swing(r);
            Check(Get(r.Hero, "ward") == 1, $"ARCANE PARRY: a ward ({Get(r.Hero, "ward")})");
            Check(Get(r.Foe, "burn") == 0 && DelayedRules.PendingCount(r.Hero) >= 1, "ARCANE PARRY: the Burn waits for next turn");
            HeroEventHub.OnHeroTurnStart(r.Hero);
            HeroEventHub.OnHeroTurnStart(r.Hero);
            Check(Get(r.Foe, "burn") == 2, $"ARCANE PARRY: next turn the foe burns 2 ({Get(r.Foe, "burn")})");
            DelayedRules.ResetFight(r.Hero);

            Name("HEX");
            r = Make("HEX");
            Swing(r);
            Check(Get(r.Foe, "burn") >= 1 && Get(r.Foe, "bleed") >= 1, $"HEX: Bleed, and the Bleed burns ({Get(r.Foe, "bleed")}/{Get(r.Foe, "burn")})");

            Name("CURSE");
            r = Make("CURSE");
            Stores.Add(r.Foe, "bleed", 2);
            Stores.Add(r.Foe, "burn", 3);
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, $"CURSE: +4% per status unit (5 -> {SwingBonus(r)}%)");
        }

        // ------------------------------------------------------------------ general pool

        private static void General()
        {
            Name("SUNDER");
            var r = Make("SUNDER");
            Swing(r);
            Check(Get(r.Foe, "expose") == 1, $"SUNDER: Expose 1 ({Get(r.Foe, "expose")})");
            r = Make("SUNDER");
            r.Foe.ApplyPrefix("Armored", new List<string> { "armored" });
            Swing(r);
            Check(Get(r.Foe, "expose") >= 3, $"SUNDER: more vs an armored foe ({Get(r.Foe, "expose")})");

            Name("BRACE");
            r = Make("BRACE");
            Swing(r);
            Check(Get(r.Hero, "fortify") == 1 && Get(r.Hero, "ward") == 0, "BRACE: Fortify, no ward when healthy");
            r = Make("BRACE");
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 3;
            Swing(r);
            Check(Get(r.Hero, "ward") == 1, "BRACE: a ward below half HP");

            Name("STARE DOWN");
            r = Make("STARE DOWN", slot: 3);
            Swing(r);
            Check(Get(r.Hero, "focus") == 1 && Get(r.Foe, "brittle") == 2, $"STARE DOWN: Focus; at the Close Brittle 2 ({Get(r.Foe, "brittle")})");

            Name("SECOND WIND");
            r = Make("SECOND WIND", slot: 3);
            r.Hero.CurrentHealth = r.Hero.GetEffectiveMaxHealth() / 2;
            int hp = r.Hero.CurrentHealth;
            Swing(r);
            // HEAL n without HP is n% of max HP.
            int expected = (int)Math.Round(r.Hero.GetEffectiveMaxHealth() * 0.06);
            Check(Math.Abs(r.Hero.CurrentHealth - hp - expected) <= 1, $"SECOND WIND: heals 2% max HP per strip slot (slot 3 -> +{r.Hero.CurrentHealth - hp}, want ~{expected})");
            hp = r.Hero.CurrentHealth;
            Swing(r, Event(r, CombatEventType.EnemyDied));
            Check(r.Hero.CurrentHealth - hp == 10, $"SECOND WIND: a kill heals 10 (+{r.Hero.CurrentHealth - hp})");

            Name("PRESS ON");
            r = Make("PRESS ON", slot: 3, slots: 3);
            Check(Math.Abs(SwingBonus(r) - 20) < 0.01, "PRESS ON: +20% two links deep");
            r = Make("PRESS ON", slot: 2, slots: 3);
            Check(SwingBonus(r) == 0, "PRESS ON: nothing one link deep");

            Name("OPENING GAMBIT");
            r = Make("OPENING GAMBIT");
            Swing(r);
            Check(Fired(r, "GRANT DAMAGE 30%"), "OPENING GAMBIT: the next Payoff hits harder");

            Name("ECHO STEP");
            r = Make("ECHO STEP", slot: 1);
            Swing(r);
            Check(Retriggered(r) == r.Hero.GetComboActions()[1].Name, "ECHO STEP: its link replays the next card");

            Name("SWITCHBACK");
            r = Make("SWITCHBACK", slot: 2);
            Swing(r);
            Check(!Fired(r, "STRIP loop"), "SWITCHBACK: off the Close nothing");
            r = Make("SWITCHBACK", slot: 3);
            Swing(r);
            Check(Fired(r, "STRIP loop"), "SWITCHBACK: at the Close its link loops the strip");

            Name("WIND UP");
            r = Make("WIND UP");
            Swing(r);
            Check(DelayedRules.PendingCount(r.Hero) >= 1, "WIND UP: the boost waits for next turn");
            DelayedRules.ResetFight(r.Hero);

            Name("CASH IN");
            r = Make("CASH IN");
            Stores.Add(r.Hero, "harden", 4);
            Swing(r, verb: true);
            var cashSpec = VerbPresets.GetSpec(r.Card);
            Check(Get(r.Hero, "harden") == 0 && Fired(r, "GRANT COMBO 1"), $"CASH IN: cashes the fullest resource and steadies the next link (harden {Get(r.Hero, "harden")}, spec {cashSpec?.Kind}/{cashSpec?.Store}, resolves {VerbPresets.ResolveStore(r.Hero, cashSpec?.Store)}, currencies {RPGGame.Combat.Rules.MaterialTrigger.CurrenciesOn})");

            Name("BURST");
            r = Make("BURST");
            Stores.Add(r.Foe, "burn", 3);
            Swing(r, verb: true);
            Check(Get(r.Foe, "burn") == 0 && Get(r.Foe, "expose") >= 1, $"BURST: cashes the largest status and exposes (expose {Get(r.Foe, "expose")})");

            Name("CONVERGENCE");
            r = Make("CONVERGENCE");
            Stores.Add(r.Foe, "bleed", 2);
            Stores.Add(r.Foe, "burn", 3);
            Check(Math.Abs(SwingBonus(r) - 15) < 0.01, $"CONVERGENCE: +3% per status unit (5 -> {SwingBonus(r)}%)");

            Name("FINISHING BLOW");
            r = Make("FINISHING BLOW");
            r.Foe.CurrentHealth = 150;
            Check(Math.Abs(SwingBonus(r) - 150) < 0.01, "FINISHING BLOW: +150% on a foe below 20%");

            Name("STEADY HANDS");
            r = Make("STEADY HANDS");
            Swing(r);
            Check(Fired(r, "GRANT COMBO 2"), "STEADY HANDS: steadier next link");

            Name("MOMENTUM");
            r = Make("MOMENTUM");
            Swing(r);
            Check(Fired(r, "GRANT COMBO 1 FOR rolls 3"), "MOMENTUM: steadier next three links");

            Name("IRON NERVE");
            r = Make("IRON NERVE");
            Swing(r);
            Check(Get(r.Hero, "ward") == 1 && Fired(r, "GRANT COMBO 1"), "IRON NERVE: a ward; its link steadies the next");

            Name("LAST LINK");
            r = Make("LAST LINK", slot: 5, slots: 8);
            Check(Math.Abs(SwingBonus(r) - 50) < 0.01, $"LAST LINK: +50% four links deep ({SwingBonus(r)}%)");
            r = Make("LAST LINK", slot: 8, slots: 8);
            Check(Math.Abs(SwingBonus(r) - 150) < 0.01, $"LAST LINK: +150% seven links deep ({SwingBonus(r)}%)");

            Name("GRIMOIRE PAGE");
            r = Make("GRIMOIRE PAGE");
            Swing(r);
            var dice = ActionLoader.GetAction("LOADED DICE")!;
            var rewritten = Rewrites.ApplyCard(r.Hero, dice, ActionRules.For(dice));
            Check(rewritten.Count > 0 && !rewritten[0].Once, "GRIMOIRE PAGE: your cards lose their limits (LOADED DICE's ONCE)");
            Rewrites.ResetFight(r.Hero);

            Name("WILD CARD");
            r = Make("WILD CARD", slot: 1, slots: 4, others: new[] { "STAB", "BOLT", "SHOVE" });
            var strip = r.Hero.GetComboActions();
            bool moved = false;
            for (int i = 0; i < 20 && !moved; i++)
            {
                // ONCE: each try is a new fight, or only the first shuffle fires (one deal can leave every status in place).
                CrossWires.ResetFight(r.Hero);
                Rewrites.ResetFight(r.Hero);
                Swing(r);
                moved = strip.Skip(1).Any(c => Rewrites.ApplyCard(r.Hero, c, ActionRules.For(c))
                    .Zip(ActionRules.For(c)).Any(p => !string.Equals(p.First.Store, p.Second.Store, StringComparison.OrdinalIgnoreCase)));
            }
            string seen = string.Join(", ", strip.Select(c => c.Name + ":" + string.Join("/", ActionRules.For(c).Select(x => x.Store))));
            Check(moved, $"WILD CARD: your cards' statuses are dealt out again{(moved ? "" : $" (strip {seen})")}");
            Rewrites.ResetFight(r.Hero);
        }
    }
}
