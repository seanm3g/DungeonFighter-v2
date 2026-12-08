using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>Store and status verbs: ADD, APPLY, SPEND, PURGE / STEAL / PASS (store moves), IMMUNE / PAY / CLEANSE (self verbs).</summary>
    public static partial class RuleVerbs
    {
        private static readonly EffectHandlerRegistry EffectRegistry = new();

        /// <summary>ADD store n on the holder. Owned: temp HP is % of max HP. Card: <c>ADD salvage n</c> is miss salvage
        /// charges, other amounts round amount × PER.</summary>
        private static bool Add(VerbCall v)
        {
            var rule = v.Rule;
            if (v.IsCard)
            {
                if (rule.Store.Equals("salvage", StringComparison.OrdinalIgnoreCase))
                {
                    int charges = Math.Max(1, RPGGame.Combat.FixedMath.Units(rule.Amount));
                    CombatTriggerContext.AddMissSalvageCharges(v.Holder, charges);
                    v.Messages?.Add($"{v.Holder.Name} gains miss salvage ({charges}).");
                    return true;
                }
                return Stores.Add(v.Holder, rule.Store, RPGGame.Combat.FixedMath.Units(rule.Amount, v.Per)) > 0;
            }
            int units = v.Units;
            if (rule.Store.Equals("temphp", StringComparison.OrdinalIgnoreCase))
                units = Math.Max(1, RPGGame.Combat.FixedMath.PctOf(v.Hero!.GetEffectiveMaxHealth(), units)); // temp HP is % max HP
            return Stores.Add(v.Holder, rule.Store, units) > 0;
        }

        /// <summary>APPLY status n on the target (or every target the target word picks); raises ONSTATUSAPPLY. Owned: DoTs
        /// add to their intensity, stun / slow use their handlers. Card: a card status (its columns' settings) or the store
        /// added by amount × PER.</summary>
        private static bool Apply(VerbCall v)
        {
            var rule = v.Rule;
            if (v.IsCard)
            {
                var source = v.Holder;
                var target = v.Target!;
                if (rule.CardStatus)
                    return ApplyCardStatus(rule.Store, rule.Amount > 0 ? rule.Amount * v.Per : null, v.Card!, source, target, v.Messages!);
                if (ReferenceEquals(source, target))
                    return false;
                bool landed = false;
                var targets = source is Character applier ? RuleTargets.Resolve(applier, target, rule.TargetMode) : new List<Actor> { target };
                foreach (var t in targets)
                {
                    int added = Stores.Add(t, rule.Store, RPGGame.Combat.FixedMath.Units(rule.Amount, v.Per));
                    HeroEventHub.OnRuleApplied(source, t, rule.Store.ToLowerInvariant(), added);
                    landed |= added > 0;
                }
                return landed;
            }
            if (v.Target == null)
                return false;
            bool any = false;
            foreach (var t in RuleTargets.Resolve(v.Hero!, v.Target, rule.TargetMode))
            {
                ApplyToTarget(t, rule.Store.ToLowerInvariant(), v.Units);
                HeroEventHub.OnRuleApplied(v.Hero!, t, rule.Store.ToLowerInvariant(), v.Units);
                any = true;
            }
            return any;
        }

        /// <summary>SPEND store n|all (owned rules; raises ONCASH). Cards cash in through CASH instead.</summary>
        private static bool Spend(VerbCall v)
        {
            if (v.IsCard)
                return false;
            var hero = v.Hero!;
            int max = v.Written >= CrossWireRule.SpendAllAmount ? int.MaxValue : RPGGame.Combat.FixedMath.Units(v.Written);
            int spent = Stores.Spend(hero, v.Rule.Store, max);
            if (spent > 0)
                HeroEventHub.OnCash(hero, v.Rule.Store, spent);
            return spent > 0;
        }

        /// <summary>PURGE / STEAL / PASS: amplified by AMPLIFY on the owner (owned) or PER × AMPLIFY on the card.</summary>
        private static bool Move(VerbCall v) =>
            MoveStore(v.Holder, v.Target, v.Rule, v.IsCard ? v.Per : CrossWires.AmplifyFor(v.Ctx, v.Ctx.Owner));

        /// <summary>IMMUNE / PAY / CLEANSE. A card line's CLEANSE scales by PER × AMPLIFY; a card's passive line is no event effect.</summary>
        private static bool SelfVerb(VerbCall v)
        {
            if (v.IsCard && v.Rule.IsPassive)
                return false;
            return FireSelfVerb(v.Holder, v.Rule, v.IsCard ? v.Per : 1);
        }

        // ------------------------------------------------------------------ bodies

        /// <summary>
        /// PURGE / STEAL / PASS store n|all (2026-11-29): PURGE takes up to n of a status or resource off the target, STEAL
        /// takes it and adds what it took to you, PASS moves yours onto the target (IMMUNE / resist / CONVERT apply, and it
        /// raises ONSTATUSAPPLY like APPLY). Losing a store raises ONLOSE / ONWEAROFF through the usual checks.
        /// </summary>
        internal static bool MoveStore(Actor holder, Actor? target, CrossWireRule rule, double amplify = 1)
        {
            if (target == null || ReferenceEquals(target, holder))
                return false;
            // A target word (ALL / RANDOM / LOWEST, 2026-11-29) moves on each target in turn.
            if (rule.TargetMode != null && holder is Character spreader)
            {
                bool any = false;
                foreach (var t in RuleTargets.Resolve(spreader, target, rule.TargetMode))
                    if (!ReferenceEquals(t, holder))
                        any |= MoveOne(holder, t, rule, amplify);
                return any;
            }
            return MoveOne(holder, target, rule, amplify);
        }

        private static bool MoveOne(Actor holder, Actor target, CrossWireRule rule, double amplify)
        {
            string store = rule.Store.ToLowerInvariant() is var low && Stores.TryGet(low, out _) ? low : rule.Store;
            int max = rule.Amount >= CrossWireRule.SpendAllAmount ? int.MaxValue : Math.Max(1, RoundUnits(rule.Amount * amplify));
            switch (rule.Verb)
            {
                case "PURGE":
                    return Stores.Spend(target, store, max) > 0;
                case "STEAL":
                {
                    int took = Stores.Spend(target, store, max);
                    if (took <= 0)
                        return false;
                    Stores.Add(holder, store, took);
                    return true;
                }
                default:
                {
                    int gave = Stores.Spend(holder, store, max);
                    if (gave <= 0)
                        return false;
                    int added = Stores.Add(target, store, gave);
                    HeroEventHub.OnRuleApplied(holder, target, store, added);
                    return true;
                }
            }
        }

        /// <summary>IMMUNE status FOR turns n, PAY n HP, CLEANSE (2026-11-29).</summary>
        internal static bool FireSelfVerb(Actor holder, CrossWireRule rule, double amplify = 1)
        {
            switch (rule.Verb)
            {
                case "IMMUNE":
                    if (holder is not Character ih)
                        return false;
                    RPGGame.Combat.StatusGuard.GrantImmune(ih, rule.Store, rule.Turns);
                    return true;
                case "PAY":
                {
                    if (holder is not Character payer || payer.CurrentHealth <= 1)
                        return false;
                    double written = rule.Scale > 0 ? rule.Amount / rule.Scale : rule.Amount;
                    int hp = rule.Percent ? RPGGame.Combat.FixedMath.PctOf(payer.GetEffectiveMaxHealth(), written) : RPGGame.Combat.FixedMath.Units(written);
                    int paid = Math.Min(hp, payer.CurrentHealth - 1);
                    if (paid <= 0)
                        return false;
                    payer.TakeDamage(paid);
                    if (payer is not Enemy)
                        HeroEventHub.OnSelfCost(payer, "hp");
                    return true;
                }
                case "CLEANSE":
                {
                    int max = rule.Amount >= CrossWireRule.SpendAllAmount ? int.MaxValue : Math.Max(1, RoundUnits(rule.Amount * amplify));
                    var ids = rule.Store == "all"
                        ? Stores.All.Where(s => s.Kind == StoreKind.Status).Select(s => s.Id).ToList()
                        : new List<string> { rule.Store };
                    int removed = 0;
                    foreach (string id in ids)
                        removed += Stores.Spend(holder, id, max);
                    return removed > 0;
                }
            }
            return false;
        }

        /// <summary>An owned APPLY on one target. DoTs add to their intensity (their handlers tick it).</summary>
        private static void ApplyToTarget(Actor? target, string status, int n)
        {
            if (target == null)
                return;
            switch (status)
            {
                case "bleed":
                    target.BleedIntensity += n;
                    break;
                case "burn":
                    target.BurnIntensity += n;
                    break;
                case "stun":
                    target.IsStunned = true;
                    target.StunTurnsRemaining = Math.Max(target.StunTurnsRemaining, n);
                    break;
                case "slow":
                    if (target is Character c)
                    {
                        // Same values as the Slow effect handler (Freeze config, fallback 0.5 / 3).
                        var freeze = GameConfiguration.Instance.StatusEffects.Freeze;
                        double reduction = freeze.SpeedReduction > 0 ? freeze.SpeedReduction : 0.5;
                        int turns = freeze.Duration > 0 ? (int)freeze.Duration : 3;
                        c.ApplySlow(reduction, turns);
                    }
                    break;
                default:
                    Stores.Add(target, status, n);
                    break;
            }
        }

        /// <summary>The card's status, with the card's settings (a crit lands it extra times).</summary>
        private static bool ApplyCardStatus(string id, double? magnitude, Action action, Actor source, Actor target, List<string> messages)
        {
            bool landed = ApplyStatusOnce(id, action, source, target, messages, magnitude);
            int critApps = landed ? CritAmplifier.For(source) : 1;
            int extra = 0;
            for (int i = 1; i < critApps; i++)
                if (ApplyStatusOnce(id, action, source, target, new List<string>(), magnitude))
                    extra++;
            if (extra > 0)
                messages.Add($"    Critical: {id} lands {extra + 1} times");
            return landed;
        }

        private static bool ApplyStatusOnce(string mechanicId, Action action, Actor source, Actor target, List<string> messages,
            double? magnitude)
        {
            string effectType = ActionMechanicsRegistry.NormalizeMechanicId(mechanicId) switch
            {
                "confuse" => "confusion",
                "stat_drain" => "statdrain",
                var x => x
            };
            var recipient = RPGGame.Actions.Execution.ActionEffectTargetResolver.ResolveStatusEffectRecipient(action, effectType, source, target);
            var effectAction = StatusEffectActionResolver.ResolveActionForEffectApplication(action, effectType);
            // DoT rules use their value: poison = % of max HP per tick, burn / bleed = stacks.
            if (magnitude is > 0 && effectAction != null && effectType is "poison" or "burn" or "bleed")
            {
                effectAction = StatusEffectActionResolver.CreateActionWithStatusEffect(effectType) ?? effectAction;
                if (effectType == "poison")
                    effectAction.PoisonPercentToAdd = magnitude.Value;
                else if (effectType == "burn")
                    effectAction.BurnAmountToAdd = Math.Max(1, RPGGame.Combat.FixedMath.Units(magnitude.Value));
                else
                    effectAction.BleedAmountToAdd = Math.Max(1, RPGGame.Combat.FixedMath.Units(magnitude.Value));
            }
            return EffectRegistry.ApplyEffect(effectType, recipient, effectAction, messages);
        }
    }
}
