using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Tests.Unit.Combat
{
    /// <summary>
    /// GRANT, the one timed-bonus verb (card rules plan phase 1, Documentation/CARD_RULES_PLAN_2026-11-23.md): each span
    /// parses onto the engine its older spelling used (rolls = NEXT, fight / dungeon = BUFF, swing = SWING), FOR slots is
    /// the card ACTION deposit, and the TOTAL self key reads the attack total.
    /// </summary>
    public static class GrantVerbTests
    {
        private static int _run, _passed, _failed;

        public static void RunAllTests()
        {
            Console.WriteLine("=== GRANT Verb Tests ===\n");
            _run = _passed = _failed = 0;

            TestSpansParseOntoOlderVerbs();
            TestRejects();
            TestTotalKey();
            TestRollsGrantQueues();
            TestSlotsGrantDeposits();
            TestFightGrantBuffs();
            TestCardVerbRules();
            TestRulesSheetColumn();
            TestEveryCardRuleParses();
            TestCardGrantFires();

            TestBase.PrintSummary("GRANT Verb Tests", _run, _passed, _failed);
        }

        private static void Check(bool ok, string label) => TestBase.AssertTrue(ok, label, ref _run, ref _passed, ref _failed);

        private static CrossWireRule? P(string text) => CrossWireRule.Parse(text, "test");

        private static void TestSpansParseOntoOlderVerbs()
        {
            var rolls = P("ONCOMBOEND -> GRANT DAMAGE 25% FOR rolls 2 RAMP IFTAG bludgeon");
            var next = P("ONCOMBOEND -> NEXT DAMAGE 25% FOR 2 RAMP IFTAG bludgeon");
            Check(rolls is { Verb: "NEXT", Store: "DAMAGE", Turns: 2, Shape: "ramp", IfTag: "bludgeon", Percent: true }
                  && next is { Verb: "NEXT", Turns: 2, Shape: "ramp", IfTag: "bludgeon" },
                "GRANT ... FOR rolls 2 RAMP IFTAG = NEXT ... FOR 2 RAMP IFTAG");
            Check(P("ONKILL -> GRANT DAMAGE 40%") is { Verb: "NEXT", Turns: 1 }, "no FOR = your next roll");
            Check(P("ONKILL -> GRANT DAMAGE 40% FOR 2 DECAY") is { Verb: "NEXT", Turns: 2, Shape: "decay" }, "FOR k (the NEXT spelling) = rolls k");

            var dungeon = P("ONSTATUSAPPLY:bleed -> GRANT STR 6 FOR dungeon");
            Check(dungeon is { Verb: "BUFF", Store: "STR", Scope: "dungeon" }, "GRANT STR 6 FOR dungeon = BUFF STR 6 FOR dungeon");
            Check(P("ONKILL -> GRANT DAMAGE 10% FOR fight") is { Verb: "BUFF", Store: "DAMAGE", Scope: "fight" },
                "GRANT DAMAGE FOR fight is a fight buff (cards' FIGHT cadence)");

            Check(P("ONCONNECT -> GRANT AMP 15% FOR swing") is { Verb: "SWING", Store: "AMP" }, "GRANT ... FOR swing = SWING");

            var slots = P("ONCONNECT -> GRANT SPEED 10% FOR slots 3 PERSLOT SLOTIF >=2");
            Check(slots is { Verb: "NEXT", Scope: "slots", Turns: 3 } && slots.Timing is { PerSlot: true, SlotIf: ">=2" },
                "GRANT ... FOR slots 3 PERSLOT SLOTIF carries its timing");
            Check(P("ONCONNECT -> GRANT WEAPONDAMAGE 5 FOR slots 1") is { Verb: "NEXT", Store: "WEAPONDAMAGE" },
                "card stats (WEAPONDAMAGE) grant");
        }

        private static void TestRejects()
        {
            Check(P("ONCONNECT -> GRANT DAMAGE 10% FOR swing RAMP") == null, "swing takes no timing");
            Check(P("ONCONNECT -> GRANT STR 5 FOR fight UNTILMISS") == null, "fight takes no timing");
            Check(P("ONCONNECT -> GRANT HIT 5 FOR swing") == null, "swing grants DAMAGE / SPEED / AMP only");
            Check(P("ONCONNECT -> GRANT FOO 5") == null, "unknown stat");
            Check(P("ONCONNECT -> GRANT DAMAGE 5 FOR week") == null, "unknown span");
            Check(P("ONCONNECT -> GRANT DAMAGE 0") == null, "zero amount");
        }

        private static void TestTotalKey()
        {
            var rule = P("ONATTACK IF TOTAL=15 -> HEAL 6");
            Check(rule != null && rule.Conditions.Any(c => c.Key == "TOTAL" && c.Op == "=" && c.Value == 15), "IF TOTAL=15 parses");
            var hero = TestDataBuilders.Character().WithName("Total").Build();
            var evt = new CombatEvent(CombatEventType.ActionHit, hero) { RollValue = 15, NaturalRollValue = 9 };
            var natural = P("ONATTACK IF ROLL=9 -> HEAL 6")!;
            Check(rule != null && CrossWires.ConditionsHold(hero, null, rule, evt: evt), "TOTAL reads the attack total (15)");
            Check(CrossWires.ConditionsHold(hero, null, natural, evt: evt), "ROLL reads the natural face (9)");
        }

        private static Character HeroWithRule(string name, string rule, params Action[] strip)
        {
            var hero = TestDataBuilders.Character().WithName(name).Build();
            hero.Level = 40;
            hero.Progression.BarbarianPoints = hero.Progression.WarriorPoints = hero.Progression.RoguePoints = hero.Progression.WizardPoints = 80;
            hero.Progression.EnsureSkillTreeRootsGranted();
            hero.Equipment.Weapon = TestDataBuilders.Weapon().WithName(name + "Weapon").WithWeaponType(WeaponType.Sword).WithTier(3).Build();
            hero.Equipment.Weapon!.Modifications.Add(new Modification { Name = "Granting", Effect = CrossWires.RuleEffect, CrossWire = rule, RolledValue = 1 });
            foreach (var a in strip)
                hero.AddToCombo(a);
            hero.Effects.TurnBonuses.Clear();
            hero.Effects.ClearPendingActionBonuses();
            return hero;
        }

        private static void Hit(Character hero, Action card) =>
            MaterialSetController.DispatchCombatEvent(hero, new CombatEvent(CombatEventType.ActionHit, hero)
            {
                Target = TestDataBuilders.Enemy().WithName("Dummy").Build(), Action = card, NaturalRollValue = 12, RollValue = 12, Damage = 5
            }, card);

        private static Action Card(string name) =>
            new() { Name = name, Type = ActionType.Attack, IsComboAction = true, Tags = new List<string>() };

        private static void TestRollsGrantQueues()
        {
            var a = Card("GRANT_A");
            var hero = HeroWithRule("GrantRolls", "ONCONNECT -> GRANT DAMAGE 20% FOR rolls 2", a);
            Hit(hero, a);
            var groups = hero.Effects.SnapshotTurnBonuses();
            Check(groups.Any(g => g.Count == 2 && g.Bonuses.Any(b => b.Type == "DAMAGE_MOD" && Math.Abs(b.Value - 20) < 1e-6)),
                $"FOR rolls 2 queues one TURN group of 2 rolls ({groups.Length} groups)");
        }

        private static void TestSlotsGrantDeposits()
        {
            var a = Card("GRANT_S1");
            var b = Card("GRANT_S2");
            var c = Card("GRANT_S3");
            var hero = HeroWithRule("GrantSlots", "ONCONNECT -> GRANT DAMAGE 20% FOR slots 2", a, b, c);
            bool stripOk = hero.GetComboActions().Count == 3;
            Check(stripOk, "test strip holds three cards");
            if (!stripOk)
                return;
            Hit(hero, a);
            var slots = hero.Effects.GetPendingActionBonusSlots().OrderBy(s => s).ToList();
            Check(slots.Count == 2 && slots.All(s => hero.Effects.GetPendingActionBonusesForSlot(s)
                        .Any(x => x.Type == "DAMAGE_MOD" && Math.Abs(x.Value - 20) < 1e-6)),
                $"FOR slots 2 from slot 1 puts +20% damage on the next two slots ({string.Join(",", slots)})");
        }

        /// <summary>CASH / DETONATE / RELEASE as card rules read exactly like the verb column (2026-11-24).</summary>
        private static void TestCardVerbRules()
        {
            Check(P("ONCONNECT -> CASH FULLEST 75") is { Verb: "CASH", Amount: 75, Into: "DAMAGE" }, "CASH FULLEST 75 parses");
            Check(P("ONCONNECT -> CASH FULLEST 100 INTO HEAL") is { Verb: "CASH", Into: "HEAL" }, "CASH ... INTO HEAL keeps its payout");
            Check(P("ONCONNECT -> DETONATE 100") is { Verb: "DETONATE", Amount: 100 }, "DETONATE parses");
            // Wiring audit 2026-11-27: the verbs take any event, gate and condition (items and skills use them too);
            // only a card's plain ONCONNECT line is its verb.
            Check(P("ONCRITICAL -> CASH FULLEST 75") is { When: "ONCRITICAL", IsPlainOnConnect: false }, "CASH keeps another event (not the card's verb)");
            Check(P("ONCONNECT IF HP<50 -> RELEASE 25") is { IsPlainOnConnect: false }, "RELEASE takes conditions (not the card's verb)");
            Check(P("ONCONNECT -> DETONATE 100") is { IsPlainOnConnect: true }, "a plain ONCONNECT line is the card's verb");

            var column = new Action { Name = "COLUMN CASH", Verb = "CASH FULLEST 100 INTO HEAL" };
            var written = new Action { Name = "RULE CASH", Rules = "ONCONNECT -> CASH FULLEST 100 INTO HEAL" };
            var a = VerbPresets.GetSpec(column);
            var b = VerbPresets.GetSpec(written);
            Check(a != null && b != null && a.Kind == b.Kind && a.Store == b.Store && Math.Abs(a.Rate - b.Rate) < 1e-9 && a.Into == b.Into,
                "a CASH rule gives the same spec as the verb column");
            var release = new Action { Name = "RULE RELEASE", Rules = "ONCONNECT -> RELEASE 25" };
            Check(VerbPresets.GetSpec(release) is { Kind: VerbKind.Release, Rate: 25 }, "a RELEASE rule gives the RELEASE spec");
            var mixed = new Action { Name = "RULE MIX", Rules = "ONCONNECT -> APPLY bleed 2; ONCONNECT -> DETONATE 50" };
            Check(RPGGame.Combat.Rules.ActionRules.For(mixed).Count == 2 && VerbPresets.GetSpec(mixed) is { Kind: VerbKind.Detonate },
                "written rules join the card's rules and the verb rule is found among them");
        }

        /// <summary>The RULES sheet column round-trips (2026-11-24); a sheet without it leaves Rules empty.</summary>
        private static void TestRulesSheetColumn()
        {
            var header = new SpreadsheetHeader(new[] { "", "", "" }, new[] { "ACTION", "OPENER", "RULES" }, labelRowIndex: 1, dataStartRowIndex: 2);
            var data = SpreadsheetActionDataCsvParser.FromCsvRow(new[] { "TEST CARD", "", "ONCONNECT -> APPLY bleed 2; ONKILL -> HEAL 5 HP" }, header);
            Check(data.Rules == "ONCONNECT -> APPLY bleed 2; ONKILL -> HEAL 5 HP", "RULES column reads into Rules");
            var row = SpreadsheetActionDataSheetRowSerializer.ToRow(data, header);
            Check(row.Length > 2 && row[2] == data.Rules, "Rules writes back to the RULES column");
            var noRules = new SpreadsheetHeader(new[] { "", "" }, new[] { "ACTION", "OPENER" }, labelRowIndex: 1, dataStartRowIndex: 2);
            Check(SpreadsheetActionDataCsvParser.FromCsvRow(new[] { "TEST CARD", "" }, noRules).Rules == "", "no RULES column = empty Rules");
        }

        /// <summary>Every rule written on a card parses (an unparseable rule is skipped at load, so a typo would drop an effect).</summary>
        private static void TestEveryCardRuleParses()
        {
            ActionLoader.LoadActions();
            var bad = new List<string>();
            foreach (var data in ActionLoader.GetAllActionData())
                foreach (string part in (data.Rules ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    if (CrossWireRule.Parse(RPGGame.Combat.Rules.ActionRules.WithDefaultEvent(part, out _), data.Name) == null) // bare lines read as ONCONNECT
                        bad.Add($"{data.Name}: {part}");
            Check(bad.Count == 0, $"every card rule parses ({string.Join(" | ", bad.Take(5))})");
        }

        /// <summary>A GRANT written on a card fires on that card's swing (card rules run through ActionRules, 2026-11-24).</summary>
        private static void TestCardGrantFires()
        {
            var card = new Action { Name = "GRANT CARD", Type = ActionType.Attack, IsComboAction = true, Tags = new List<string>(),
                Rules = "ONCONNECT -> GRANT TEC 3 FOR dungeon; ONCONNECT -> GRANT DAMAGE 20% FOR rolls 2" };
            var hero = TestDataBuilders.Character().WithName("CardGrant").Build();
            hero.Effects.TurnBonuses.Clear();
            hero.DungeonCadenceBuffs.Clear();
            var foe = TestDataBuilders.Enemy().WithName("Dummy").Build();
            var evt = new CombatEvent(CombatEventType.ActionHit, hero) { Target = foe, Action = card, NaturalRollValue = 12, RollValue = 12, Damage = 5 };
            RPGGame.Combat.Rules.ActionRules.Dispatch(card, evt, hero, foe, new List<string>());
            Check(hero.DungeonCadenceBuffs.GetStatBonus("TECH") == 3, $"card GRANT TEC 3 FOR dungeon lands ({hero.DungeonCadenceBuffs.GetStatBonus("TECH")})");
            Check(hero.Effects.SnapshotTurnBonuses().Any(g => g.Count == 2 && g.Bonuses.Any(b => b.Type == "DAMAGE_MOD")), "card GRANT DAMAGE FOR rolls 2 queues");
        }

        private static void TestFightGrantBuffs()
        {
            var a = Card("GRANT_F");
            var hero = HeroWithRule("GrantFight", "ONCONNECT -> GRANT DAMAGE 10% FOR fight", a);
            hero.FightCadenceBuffs.Clear();
            Hit(hero, a);
            Check(hero.FightCadenceBuffs.Bonuses.Any(x => x.Type == "DAMAGE_MOD" && Math.Abs(x.Value - 10) < 1e-6),
                "FOR fight lands in the fight cadence bag as DAMAGE_MOD");
        }
    }
}
