using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;
using RPGGame.Combat.Rules;
using RPGGame.Data;

namespace RPGGame
{
    public static partial class CrossWires
    {
        /// <summary>
        /// A triggered rule's gates: EVERY n (counts this rule's matches this fight), ONCE (first each fight), CHANCE n%.
        /// Shared by item / skill rules and card rules (2026-11-27). Counting happens here, so call it once per match.
        /// </summary>
        internal static bool PassesGates(Character hero, CrossWireRule rule)
        {
            if (rule.Every > 1)
            {
                var counters = _everyCounters.GetOrCreateValue(hero);
                int seen = counters.GetValueOrDefault(rule.Source + "|" + rule.Text) + 1;
                counters[rule.Source + "|" + rule.Text] = seen;
                if (seen % rule.Every != 0)
                    return false;
            }
            // 2026-11-28: ONCE PER turn | swing | dungeon, COOLDOWN n (own turns), LIMIT n (per fight). Checked here,
            // recorded once the rule passes its chance.
            bool spanOnce = rule.Once && rule.OncePer != "fight";
            if (spanOnce || rule.Cooldown > 0 || rule.Limit > 0)
            {
                var counters = _everyCounters.GetOrCreateValue(hero);
                string gk = rule.Source + "|" + rule.Text;
                int turn = HeroEventHub.FightTurns(hero);
                int swing = ActionRules.SwingNumber(hero);
                var dungeon = spanOnce && rule.OncePer == "dungeon" ? _dungeonOnce.GetOrCreateValue(hero) : null;
                int spanMark = rule.OncePer switch { "turn" => turn + 1, "swing" => swing + 1, _ => 1 };
                if (spanOnce && (dungeon ?? counters).GetValueOrDefault("once" + rule.OncePer + "|" + gk) == spanMark)
                    return false;
                int lastFire = counters.GetValueOrDefault("cd|" + gk);
                if (rule.Cooldown > 0 && lastFire > 0 && turn - (lastFire - 1) < rule.Cooldown)
                    return false;
                if (rule.Limit > 0 && counters.GetValueOrDefault("lim|" + gk) >= rule.Limit)
                    return false;
                if (rule.Chance > 0 && rule.Chance < 1 && RandomUtility.NextDouble() >= rule.Chance)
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
                var counters = _everyCounters.GetOrCreateValue(hero);
                string key = "once|" + rule.Source + "|" + rule.Text;
                if (counters.GetValueOrDefault(key) > 0)
                    return false;
                counters[key] = 1;
            }
            return !(rule.Chance > 0 && rule.Chance < 1 && RandomUtility.NextDouble() >= rule.Chance);
        }

        /// <returns>True when the rule resolved (its gates passed and it took effect).</returns>
        private static bool Fire(Character hero, CrossWireRule rule, int eventAmount, CombatEvent? evt, bool takeHit = false)
        {
            bool saved = DelayedRules.JustQueued;
            DelayedRules.JustQueued = false;
            bool ok = FireCore(hero, rule, eventAmount, evt, takeHit);
            bool queued = DelayedRules.JustQueued;
            DelayedRules.JustQueued = saved;
            // THEN (2026-11-29): the second effect lands when the first took effect (a delayed first one carries it along).
            if (ok && !queued && rule.Then != null)
                Fire(hero, rule.Then, eventAmount, evt, takeHit);
            return ok;
        }

        private static bool FireCore(Character hero, CrossWireRule rule, int eventAmount, CombatEvent? evt, bool takeHit = false)
        {
            if (rule.Verb == "COUNTAS")
                return false;
            if (rule.Coded != null)
                return rule.Coded(hero, evt);
            if (rule.SetBuild != null)
                return FireSetEarn(hero, rule, rule.SetBuild, evt);
            var target = takeHit ? evt?.Source ?? HeroEventHub.CurrentTarget(hero) : evt?.Target ?? HeroEventHub.CurrentTarget(hero);
            if (ReferenceEquals(target, hero))
                target = HeroEventHub.CurrentTarget(hero);
            if (!DelayedRules.TakeReplay(rule))
            {
                if (!ConditionsHold(hero, target, rule, eventAmount, evt))
                    return false;
                if (!PassesGates(hero, rule))
                    return false;
                // AFTER n (2026-11-29): the effect lands n of the holder's turns from now.
                if (rule.After > 0)
                {
                    var owner = _firingOwner;
                    DelayedRules.Queue(hero, rule, () =>
                    {
                        var previous = _firingOwner;
                        _firingOwner = owner;
                        try
                        {
                            using var context = WithEvent(eventAmount, null);
                            return Fire(hero, rule, eventAmount, evt, takeHit);
                        }
                        finally
                        {
                            _firingOwner = previous;
                        }
                    });
                    return true;
                }
            }

            // SPEND and NEXTROLL read their written number (no rank scaling, PER or crit amplification).
            double written = rule.Scale > 0 ? rule.Amount / rule.Scale : rule.Amount;
            if (rule.Verb == "NEXTROLL")
            {
                CombatTriggerContext.SetPendingReplaceRollFace(hero, (int)Math.Round(written));
                return true;
            }
            // 2026-11-28: ranks, amplifies and charges from events.
            if (rule.Verb == "RANK")
            {
                AddTempRank(hero, rule.Store, (int)Math.Round(written), rule.Scope);
                return true;
            }
            if (rule.Verb == "AMPLIFY")
            {
                string? key = rule.Store == "SELF" ? CurrentOwnerKey() : rule.Store;
                if (key == null)
                    return false;
                AddTempAmplify(hero, key, written, rule.Scope);
                return true;
            }
            if (rule.Verb == "CHARGE")
            {
                string? key = CurrentOwnerKey();
                if (key == null)
                    return false;
                AddCharges(hero, key, (int)Math.Round(written), rule.Scope);
                return true;
            }
            if (rule.Verb is "STRIP" or "RETRIGGER" or "CRITFACE")
            {
                var log = new List<string>();
                return rule.Verb switch
                {
                    "STRIP" => ActionRules.Strip(hero, evt?.Action, rule, log),
                    "RETRIGGER" => ActionRules.Retrigger(hero, evt?.Action, rule, log),
                    _ => ActionRules.CritFace(hero, (int)Math.Round(written), true, log)
                };
            }
            if (rule.Verb == "MUTE")
            {
                // The other side's rules of that owner stop for the fight (or the dungeon).
                if (target is not Character muted || ReferenceEquals(muted, hero))
                    return false;
                ApplyMute(hero, muted, rule);
                return true;
            }
            if (rule.Verb is "IMMUNE" or "PAY" or "CLEANSE")
                return FireSelfVerb(hero, rule);
            // Enemies (2026-11-28): SWING / GRANT land on their own next swing or the fight (EnemyBonuses).
            if (hero is Enemy granting && rule.Verb is "SWING" or "NEXT" or "BUFF")
            {
                double per = rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per, eventAmount, evt, evt?.Action);
                double grant = rule.Amount * per;
                bool granted = EnemyBonuses.Grant(granting, rule.Store, grant, nextSwing: rule.Verb != "BUFF", dungeon: rule.Scope == "dungeon");
                if (granted && rule.Scope == "turns")
                    DelayedRules.QueueAction(granting, rule.Turns, () => EnemyBonuses.Grant(granting, rule.Store, -grant, nextSwing: false));
                return granted;
            }
            // Wiring audit 2026-11-27: every owner can use the card verbs.
            if (rule.Verb == "SWING")
                return false; // item / skill SWING lines run before damage with the card's (ActionRules.DispatchOwnedSwing)
            if (rule.Verb is "CASH" or "DETONATE")
                return VerbPresets.CashFromRule(hero, target, rule) > 0;
            if (rule.Verb == "RELEASE")
            {
                VerbPresets.QueueRelease(hero, rule.Amount);
                return true;
            }
            if (rule.Verb == "SPEND")
            {
                int max = written >= CrossWireRule.SpendAllAmount ? int.MaxValue : (int)Math.Round(written);
                int spent = Stores.Spend(hero, rule.Store, max);
                if (spent > 0)
                    HeroEventHub.OnCash(hero, rule.Store, spent);
                return spent > 0;
            }
            if (rule.Verb is "PURGE" or "STEAL" or "PASS")
                return MoveStore(hero, target, rule, AmplifyFor(hero, _firingOwner));
            if (rule.Verb is "REWRITE" or "SHUFFLE" or "NEXTROOM" or "SKIPROOM")
                return FireMeta(hero, target, rule);

            double perFactor = rule.Per == null ? 1.0 : PerValue(hero, target, rule.Per, eventAmount, evt, evt?.Action);
            if (perFactor <= 0)
                return false;
            double amount = rule.Amount * perFactor;
            // Q7 (D2.5): inside the hero's crit, rule amounts are amplified, except those already read off the crit's
            // damage (HEAL n% of the hit, REFLECT).
            if (!((rule.Verb is "REFLECT" or "DAMAGE" && rule.Percent) || (rule.Verb == "HEAL" && rule.Percent)))
                amount *= CritAmplifier.For(hero);
            // AMPLIFY lines on this rule's owner (2026-11-28).
            amount *= AmplifyFor(hero, _firingOwner);

            switch (rule.Verb)
            {
                case "HEAL" when rule.Flat:
                {
                    int hp = RoundUnits(amount); // already crit-amplified above
                    if (hp <= 0 || hero.CurrentHealth <= 0)
                        return false;
                    hero.Heal(hp);
                    return true;
                }
                case "HEAL":
                {
                    int hp = rule.Percent
                        ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9)
                        : Math.Max(1, (int)Math.Round(hero.GetEffectiveMaxHealth() * amount / 100.0));
                    if (hp <= 0 || hero.CurrentHealth <= 0)
                        return false;
                    hero.Heal(hp);
                    return true;
                }
                case "REFLECT":
                {
                    int dmg = rule.Flat
                        ? RoundUnits(amount) // already crit-amplified above
                        : (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9);
                    if (dmg <= 0 || target == null || ReferenceEquals(target, hero))
                        return false;
                    ActionUtilities.ApplyDamage(target, dmg);
                    return true;
                }
                case "DAMAGE":
                {
                    int dmg = rule.Percent ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9) : RoundUnits(amount);
                    return DealDamage(hero, target, rule, dmg);
                }
                case "BUFF" when rule.Store == "MAXHP":
                    return MaxHpBonus.Grant(hero, amount, rule.Percent, rule.Scope);
                case "NEXT" when rule.Scope == "slots":
                    return DepositSlots(hero, rule, amount, evt);
                case "NEXT":
                    QueueNext(hero, rule, amount);
                    return amount != 0;
                case "BUFF":
                {
                    string stat = NextBonusType(rule.Store); // TEC -> TECH; GRANT ... FOR fight also takes DAMAGE, SPEED, ...
                    // Attributes and roll bands are whole points; percent grants (DAMAGE_MOD, SPEED_MOD, ...) keep fractions.
                    double n = stat.EndsWith("_MOD", StringComparison.Ordinal) ? amount : Math.Round(amount);
                    if (n == 0)
                        return false;
                    if (rule.When.StartsWith("ONSTATUSAPPLY", StringComparison.OrdinalIgnoreCase)
                        && stat is "STR" or "AGI" or "TECH" or "INT")
                        StatusBuffPointsGranted += (int)n;
                    var bonus = new[] { new ActionAttackBonusItem { Type = stat, Value = n } };
                    if (rule.Scope == "dungeon")
                        hero.DungeonCadenceBuffs.MergeAdditively(bonus);
                    else
                        hero.FightCadenceBuffs.MergeAdditively(bonus);
                    // GRANT ... FOR turns n (2026-11-29): taken back after n of your turns.
                    if (rule.Scope == "turns")
                        DelayedRules.QueueAction(hero, rule.Turns,
                            () => hero.FightCadenceBuffs.MergeAdditively(new[] { new ActionAttackBonusItem { Type = stat, Value = -n } }));
                    // An attribute rising raises ONGAIN:<attribute> (2026-11-28).
                    if (stat is "STR" or "AGI" or "TECH" or "INT" && n > 0)
                        HeroEventHub.OnGain(hero, stat == "TECH" ? "TEC" : stat, (int)n);
                    return true;
                }
            }

            int units = rule.Percent
                ? (int)Math.Floor(Math.Max(0, eventAmount) * amount / 100.0 + 1e-9)
                : RoundUnits(amount);
            if (units <= 0)
                return false;
            switch (rule.Verb)
            {
                case "ADD" when MaterialBuildsLoader.FindByKeyword(rule.Store.ToUpperInvariant()) != null:
                    MaterialSetController.MintKeyword(hero, rule.Store.ToUpperInvariant(), units, $"{rule.Source} · rule");
                    return true;
                case "ADD":
                    if (rule.Store.Equals("temphp", StringComparison.OrdinalIgnoreCase))
                        units = Math.Max(1, (int)Math.Round(hero.GetEffectiveMaxHealth() * units / 100.0)); // temp HP is % max HP
                    return Stores.Add(hero, rule.Store, units) > 0;
                case "APPLY":
                {
                    if (target == null)
                        return false;
                    bool any = false;
                    foreach (var t in RuleTargets.Resolve(hero, target, rule.TargetMode))
                    {
                        ApplyToTarget(t, rule.Store.ToLowerInvariant(), units);
                        HeroEventHub.OnRuleApplied(hero, t, rule.Store.ToLowerInvariant(), units);
                        any = true;
                    }
                    return any;
                }
            }
            return false;
        }

        /// <summary>A set's earn rule: the set's mint amount while 2+ pieces are worn (no crit amplification, as before).</summary>
        private static bool FireSetEarn(Character hero, CrossWireRule rule, MaterialBuildData build, CombatEvent? evt)
        {
            if (MaterialSetController.CountEquipped(hero, build.Material) < MaterialBuildData.StackUnlockCount)
                return false;
            int amount = MaterialSetController.ComputeMintPerTrigger(hero, build, includeMintBonus: false);
            if (amount <= 0)
                return false;
            double setAmp = AmplifyFor(hero, _firingOwner);
            if (Math.Abs(setAmp - 1) > 1e-9)
                amount = Math.Max(1, (int)Math.Round(amount * setAmp));
            if (rule.Listener)
            {
                double share = GameConfiguration.Instance.Combat.ListenerMintShare;
                int listened = Math.Max(1, (int)Math.Round(amount * share * Math.Max(1.0, rule.Amount)));
                string label = TriggerEvents.Label(rule.When) ?? rule.When;
                MaterialSetController.MintKeyword(hero, build.Keyword, listened, $"{rule.Source} · Listening: {label}");
                return true;
            }
            string whenLabel = MaterialBuildData.FormatWhenLabel(build.Synthesis);
            string? actionName = evt?.Action?.Name;
            string cause = string.IsNullOrWhiteSpace(actionName) || actionName == "MaterialSynth"
                ? whenLabel
                : $"{actionName} · {whenLabel}";
            MaterialSetController.MintKeyword(hero, build.Keyword, amount, cause);
            return true;
        }

        private static string DescribeStrip(string op, double n)
        {
            int colon = op.IndexOf(':');
            string head = colon > 0 ? op[..colon] : op;
            string arg = colon > 0 ? op[(colon + 1)..] : "";
            return head switch
            {
                "strip_jump" => $"jump to strip slot {(arg.Length > 0 ? arg : n.ToString("0", CultureInfo.InvariantCulture))}",
                "strip_skip" => "skip the next strip slot",
                "strip_repeat" => "repeat this strip slot",
                "strip_loop" => "loop the strip",
                "strip_stop" => "end the strip",
                "strip_random" => "jump to a random strip slot",
                "strip_shuffle" => "shuffle the strip",
                "strip_replace_next" => $"the next strip action becomes {arg}",
                "strip_disable" => "disable the next strip slot",
                _ => op
            };
        }

        /// <summary>Whole units from a scaled amount: the fraction is a chance for one more (0.5 = half the time).</summary>
        private static int RoundUnits(double amount)
        {
            if (amount <= 0)
                return 0;
            int whole = (int)Math.Floor(amount + 1e-9);
            double frac = amount - whole;
            if (frac > 1e-6 && RandomUtility.NextDouble() < frac)
                whole++;
            return whole;
        }

        /// <summary>Card / cadence bonus type for a NEXT stat.</summary>
        internal static string NextBonusType(string stat) => stat.ToUpperInvariant() switch
        {
            "DAMAGE" => "DAMAGE_MOD",
            "SPEED" => "SPEED_MOD",
            "AMP" => "AMP_MOD",
            "MULTIHIT" => "MULTIHIT_MOD",
            "WEAPONDAMAGE" => "WEAPON_DAMAGE",
            "WEAPONSPEED" => "WEAPON_SPEED",
            "TEC" or "TECH" => "TECH",
            var s => s
        };

        /// <summary>+<paramref name="percent"/>% damage on the hero's next roll (item / skill CASH damage payout).</summary>
        internal static void QueueNextDamage(Character hero, double percent) =>
            QueueNext(hero, new CrossWireRule { Verb = "NEXT", Store = "DAMAGE", Amount = percent, Percent = true, Turns = 1 }, percent);

        /// <summary>NEXT: a TURN grant on the hero's next roll(s), with optional RAMP / DECAY shape and IFTAG wait.</summary>
        private static void QueueNext(Character hero, CrossWireRule rule, double amount)
        {
            if (amount == 0)
                return;
            int turns = Math.Max(1, rule.Turns);
            CadenceTiming? timing = CadenceTiming.CloneOrNull(rule.Timing);
            if (timing == null && (rule.Shape != null || rule.IfTag != null))
                timing = new CadenceTiming { Shape = rule.Shape, IfTag = rule.IfTag };
            hero.Effects.TurnBonuses.Add(new ActionAttackBonusGroup
            {
                Keyword = CadenceKeywords.Turn,
                CadenceType = CadenceKeywords.Turn,
                Count = turns,
                Total = turns,
                Timing = timing,
                Bonuses = new List<ActionAttackBonusItem> { new() { Type = NextBonusType(rule.Store), Value = amount } }
            });
        }

        /// <summary>
        /// GRANT ... FOR slots k: an ACTION grant placed like a card's cadence bundle (each of the next k strip slots, or as
        /// its timing says), from the slot of the card being swung. No card on the strip = nothing to place.
        /// </summary>
        private static bool DepositSlots(Character hero, CrossWireRule rule, double amount, CombatEvent? evt)
        {
            if (amount == 0)
                return false;
            var card = evt?.Action ?? ActionRules.Swinging(hero);
            var combo = ActionUtilities.GetComboActions(hero);
            if (card == null || combo.Count == 0)
                return false;
            int count = Math.Max(1, rule.Turns);
            var group = new ActionAttackBonusGroup
            {
                Keyword = CadenceKeywords.Action,
                CadenceType = CadenceKeywords.Action,
                Count = count,
                Total = count,
                Timing = CadenceTiming.CloneOrNull(rule.Timing),
                Bonuses = new List<ActionAttackBonusItem> { new() { Type = NextBonusType(rule.Store), Value = amount } }
            };
            int previewSlot = ActionUtilities.GetNextComboSlotForPendingBonuses(hero, card, combo);
            // amount is already crit-amplified by Fire; the layer count is the rule's, not the swinging card's duration.
            RPGGame.Actions.Execution.ActionExecutionFlow.DepositActionCadenceGroup(hero, card, group, combo, previewSlot,
                layerCount: count, amplifyCrit: false);
            return true;
        }

        /// <summary>A card's own GRANT (NEXT / BUFF / FOR slots) rule, fired by <see cref="ActionRules"/> on the card's swing.</summary>
        internal static bool FireCardGrant(Character hero, CrossWireRule rule, CombatEvent? evt) =>
            rule.Verb is "NEXT" or "BUFF" && Fire(hero, rule, evt?.Damage ?? 0, evt);
    }
}
