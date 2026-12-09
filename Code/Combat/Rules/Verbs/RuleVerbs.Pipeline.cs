using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// The two fire pipelines: owned rules (<see cref="Fire"/>, from <see cref="RuleEngine"/> dispatch and AFTER landings)
    /// and card lines (<see cref="FireCard"/>, from <see cref="ActionRules"/>). Each runs its shared pre-steps in one
    /// place, then hands the verb to its handler (<see cref="Find"/>).
    /// </summary>
    public static partial class RuleVerbs
    {
        // ------------------------------------------------------------------ gates

        /// <summary>
        /// A triggered rule's gates: EVERY n (counts this rule's matches this fight), ONCE (first each fight), CHANCE n%.
        /// Shared by item / skill rules and card rules (2026-11-27). Counting happens here, so call it once per match.
        /// </summary>
        /// <summary>Fallback id for a fire that carried none (a wiring bug: asserts in debug builds).</summary>
        private static string MissingId(CrossWireRule rule)
        {
            System.Diagnostics.Debug.Fail("rule fired without a rule id: " + rule.Text);
            return "?|" + rule.Source + "|" + rule.Text;
        }

        internal static bool PassesGates(Character hero, CrossWireRule rule, string ruleId)
        {
            if (rule.Every > 1)
            {
                var counters = RuleState.For(hero).Fight.Gates;
                int seen = counters.GetValueOrDefault(ruleId) + 1;
                counters[ruleId] = seen;
                if (seen % rule.Every != 0)
                    return false;
            }
            // 2026-11-28: ONCE PER turn | swing | dungeon, COOLDOWN n (own turns), LIMIT n (per fight). Checked here,
            // recorded once the rule passes its chance.
            bool spanOnce = rule.Once && rule.OncePer != "fight";
            if (spanOnce || rule.Cooldown > 0 || rule.Limit > 0)
            {
                var counters = RuleState.For(hero).Fight.Gates;
                string gk = ruleId;
                int turn = HeroEventHub.FightTurns(hero);
                int swing = ActionRules.SwingNumber(hero);
                var dungeon = spanOnce && rule.OncePer == "dungeon" ? RuleState.For(hero).Dungeon.Once : null;
                int spanMark = rule.OncePer switch { "turn" => turn + 1, "swing" => swing + 1, _ => 1 };
                if (spanOnce && (dungeon ?? counters).GetValueOrDefault("once" + rule.OncePer + "|" + gk) == spanMark)
                    return false;
                int lastFire = counters.GetValueOrDefault("cd|" + gk);
                if (rule.Cooldown > 0 && lastFire > 0 && turn - (lastFire - 1) < rule.Cooldown)
                    return false;
                if (rule.Limit > 0 && counters.GetValueOrDefault("lim|" + gk) >= rule.Limit)
                    return false;
                if (rule.Chance > 0 && rule.Chance < 1 && !RandomUtility.Current.Chance(rule.Chance))
                    return false;
                if (spanOnce)
                    (dungeon ?? counters)["once" + rule.OncePer + "|" + gk] = spanMark;
                if (rule.Cooldown > 0)
                    counters["cd|" + gk] = turn + 1;
                if (rule.Limit > 0)
                    counters["lim|" + gk] = counters.GetValueOrDefault("lim|" + gk) + 1;
                return true;
            }
            if (rule.Once)
            {
                var counters = RuleState.For(hero).Fight.Gates;
                string key = "once|" + ruleId;
                if (counters.GetValueOrDefault(key) > 0)
                    return false;
                counters[key] = 1;
            }
            return !(rule.Chance > 0 && rule.Chance < 1 && !RandomUtility.Current.Chance(rule.Chance));
        }

        // ------------------------------------------------------------------ owned rules

        /// <summary>Fires <paramref name="entry"/>'s rule with its owner on the context.</summary>
        internal static bool FireOwned(in RuleContext c, RuleEntry entry, bool takeHit = false) =>
            Fire(c with { Owner = entry.Owner, RuleId = CrossWires.RuleId(entry) }, entry.Rule, takeHit);

        /// <summary>Fires <paramref name="rule"/> with <paramref name="c"/> (holder, owner, card, event, event amount, event
        /// info; the target is worked out from the event).</summary>
        /// <returns>True when the rule resolved (its gates passed and it took effect).</returns>
        internal static bool Fire(in RuleContext c, CrossWireRule rule, bool takeHit = false)
        {
            bool saved = DelayedRules.JustQueued;
            DelayedRules.JustQueued = false;
            bool ok = Resolve(c, rule, takeHit);
            bool queued = DelayedRules.JustQueued;
            DelayedRules.JustQueued = saved;
            // THEN (2026-11-29): the second effect lands when the first took effect (a delayed first one carries it along).
            if (ok && !queued && rule.Then != null)
                Fire(c with { RuleId = c.RuleId + ">then" }, rule.Then, takeHit);
            return ok;
        }

        /// <summary>
        /// The owned-rule pre-steps, in order: COUNTAS / coded short-circuits, the target, conditions, gates, AFTER; then the
        /// verb at its stage: <see cref="VerbStage.Raw"/> verbs read the written number, the rest get the amount × PER ×
        /// crit × AMPLIFY, and ADD / APPLY get it as whole units.
        /// </summary>
        private static bool Resolve(RuleContext c, CrossWireRule rule, bool takeHit)
        {
            var hero = c.Hero;
            var evt = c.Event;
            int eventAmount = c.EventAmount;
            if (rule.Verb == "COUNTAS")
                return false;
            if (rule.Coded != null)
                return rule.Coded(hero, evt);
            var target = takeHit ? evt?.Source ?? HeroEventHub.CurrentTarget(hero) : evt?.Target ?? HeroEventHub.CurrentTarget(hero);
            if (ReferenceEquals(target, hero))
                target = HeroEventHub.CurrentTarget(hero);
            // Conditions and PER read the event's swing.
            c = c with { Target = target, Action = evt?.Action };
            if (!DelayedRules.TakeReplay(rule))
            {
                if (!CrossWires.ConditionsHold(c, rule))
                    return false;
                if (!PassesGates(hero, rule, c.RuleId ?? MissingId(rule)))
                    return false;
                // AFTER n (2026-11-29): the effect lands n of the holder's turns from now, with the same owner, the
                // event's amount as its info and no card (it lands outside any card's fire).
                if (rule.After > 0)
                {
                    var landing = c with { CardKey = null, Info = new RuleEventInfo(eventAmount, null, 0) };
                    DelayedRules.Queue(hero, rule, () => Fire(landing, rule, takeHit));
                    return true;
                }
            }

            var call = new VerbCall
            {
                Holder = hero, Hero = hero, Ctx = c, Rule = rule, Target = target, Event = evt, Swing = evt?.Action,
                EventAmount = eventAmount, TakeHit = takeHit, Info = c.Info,
                // SPEND, NEXTROLL, RANK, ... read their written number (no rank scaling, PER or crit amplification).
                Written = rule.Scale > 0 ? rule.Amount / rule.Scale : rule.Amount
            };
            // Enemies (2026-11-28): SWING / GRANT land on their own next swing or the fight (EnemyBonuses).
            var verb = hero is Enemy && rule.Verb is "SWING" or "NEXT" or "BUFF" ? EnemyGrantVerb : Find(rule.Verb);
            if (verb?.Stage == VerbStage.Raw)
                return verb.Handle(call);

            double perFactor = rule.Per == null ? 1.0 : CrossWires.PerValue(c, rule.Per);
            if (perFactor <= 0)
                return false;
            // The amount in basis points: authored amount × PER, × the crit amplifier, × AMPLIFY, each floored
            // (integer math, Codex 11-onchain/integer-math.md).
            long amountBp = RPGGame.Combat.FixedMath.ApplyBp(RPGGame.Combat.FixedMath.ToBp(rule.Amount), RPGGame.Combat.FixedMath.ToBp(perFactor));
            // Q7 (D2.5): inside the hero's crit, rule amounts are amplified, except those already read off the crit's
            // damage (HEAL n% of the hit, REFLECT).
            if (!((rule.Verb is "REFLECT" or "DAMAGE" && rule.Percent) || (rule.Verb == "HEAL" && rule.Percent)))
                amountBp = RPGGame.Combat.FixedMath.ApplyBp(amountBp, RPGGame.Combat.FixedMath.ToBp(CritAmplifier.For(hero)));
            // AMPLIFY lines on this rule's owner (2026-11-28).
            amountBp = RPGGame.Combat.FixedMath.ApplyBp(amountBp, RPGGame.Combat.FixedMath.ToBp(CrossWires.AmplifyFor(c, c.Owner)));
            double amount = RPGGame.Combat.FixedMath.FromBp(amountBp);
            call.Amount = amount;
            if (verb?.Stage == VerbStage.Amount)
                return verb.Handle(call);

            int units = rule.Percent
                ? (int)RPGGame.Combat.FixedMath.ApplyBp((long)Math.Max(0, eventAmount), amountBp / 100)
                : RoundUnits(amount);
            if (units <= 0)
                return false;
            call.Units = units;
            return verb?.Stage == VerbStage.Units && verb.Handle(call);
        }

        /// <summary>
        /// Whole units from a scaled amount: the amount in basis points, its whole part, and the fraction as a chance for
        /// one more (one draw in [0, 10,000) below the fraction's basis points; 0.5 = half the time).
        /// </summary>
        internal static int RoundUnits(double amount)
        {
            long bp = RPGGame.Combat.FixedMath.ToBp(amount);
            if (bp <= 0)
                return 0;
            int whole = (int)(bp / RPGGame.Combat.FixedMath.One);
            long frac = bp % RPGGame.Combat.FixedMath.One;
            if (frac > 0 && RandomUtility.ChanceBp(frac))
                whole++;
            return whole;
        }

        // ------------------------------------------------------------------ card lines

        /// <summary>The rule context a card's line is read with: the card's key, its event and hub info, no owner.</summary>
        internal static RuleContext CardContext(Character holder, Actor? target, Action action, CombatEvent? evt, RuleEventInfo? info) =>
            new(holder) { Target = target, Event = evt, Action = action, CardKey = "CARD:" + action.Name, Info = info };

        /// <summary>Fires a card's own line on its swing (<see cref="ActionRules"/> matched and ordered it).</summary>
        /// <param name="info">The hub event's info when the card hears a hub event (null on its own swing's events).</param>
        internal static bool FireCard(CrossWireRule rule, string ruleId, Action action, CombatEvent? evt, Actor source, Actor target, List<string> messages,
            RuleEventInfo? info = null)
        {
            // Card lines read conditions, gates and PER like item rules (2026-11-27: Lead / Close faces, ONCE, PER SELF SLOT).
            // GRANT (NEXT / BUFF) goes through the owned-rule pipeline, which checks conditions, gates and PER itself.
            // The card's key rides on the rule context (CHARGE, AMPLIFY SELF, CHARGES read it).
            bool saved = DelayedRules.JustQueued;
            DelayedRules.JustQueued = false;
            bool ok = ResolveCard(rule, ruleId, action, evt, source, target, messages, info);
            bool queued = DelayedRules.JustQueued;
            DelayedRules.JustQueued = saved;
            // THEN (2026-11-29): the second effect lands when the first took effect.
            if (ok && !queued && rule.Then != null)
                ResolveCard(rule.Then, ruleId + ">then", action, evt, source, target, messages, info);
            return ok;
        }

        /// <summary>
        /// The card-line pre-steps, in order: the AFTER replay mark, conditions / gates / AFTER / PER for a character holder
        /// (GRANT skips them: the owned pipeline reads them), AMPLIFY on the card; then the verb's handler with
        /// <see cref="VerbCall.IsCard"/> set.
        /// </summary>
        private static bool ResolveCard(CrossWireRule rule, string ruleId, Action action, CombatEvent? evt, Actor source, Actor target, List<string> messages,
            RuleEventInfo? info)
        {
            double per = 1.0;
            // AFTER n (2026-11-29): a line landing from the queue skips its conditions and gates (read when it fired).
            bool landing = DelayedRules.TakeReplay(rule);
            if (source is Character self && rule.Verb is not ("NEXT" or "BUFF"))
            {
                var condTarget = ReferenceEquals(target, source) ? null : target;
                var c = CardContext(self, condTarget, action, evt, info);
                if (!landing && !CrossWires.ConditionsHold(c, rule))
                    return false;
                if (!landing && !PassesGates(self, rule, ruleId))
                    return false;
                if (!landing && rule.After > 0)
                {
                    // Lands at the holder's turn start, outside any hub event (no info).
                    DelayedRules.Queue(self, rule, () => FireCard(rule, ruleId, action, evt, source, target, new List<string>()));
                    return true;
                }
                // SWING applies its own PER.
                if (rule.Per != null && rule.Verb != "SWING")
                {
                    per = CrossWires.PerValue(c, rule.Per);
                    if (per <= 0)
                        return false;
                }
            }
            // 2026-11-28: AMPLIFY lines on this card scale its amounts.
            if (source is Character ampHero)
                per *= CrossWires.AmplifyForCard(CardContext(ampHero, target, action, evt, info), action);
            var verb = Find(rule.Verb);
            if (verb == null)
                return false;
            var hero = source as Character;
            return verb.Handle(new VerbCall
            {
                Holder = source, Hero = hero, Ctx = hero != null ? CardContext(hero, target, action, evt, info) with { RuleId = ruleId } : default,
                Rule = rule, Target = target, Event = evt, Swing = action, Card = action, EventAmount = evt?.Damage ?? 0,
                Written = rule.Amount, Per = per, Messages = messages, Info = info
            });
        }
    }
}
