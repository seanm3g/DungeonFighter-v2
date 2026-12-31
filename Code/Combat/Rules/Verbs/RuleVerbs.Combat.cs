using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>HP and payout verbs: HEAL, REFLECT, DAMAGE, CASH / DETONATE, RELEASE.</summary>
    public static partial class RuleVerbs
    {
        /// <summary>
        /// HEAL. Owned: <c>HEAL n HP</c> flat (units), <c>HEAL n%</c> of the event amount, else n% of max HP. Card:
        /// <c>HEAL n</c> = n% of max HP × PER; <c>HEAL n HP</c> / <c>n%</c> = the card's heal amount (else n × PER), a crit
        /// amplifying it.
        /// </summary>
        private static bool Heal(VerbCall v)
        {
            var rule = v.Rule;
            if (v.IsCard)
            {
                if (!rule.Flat && !rule.Percent && v.Hero is { } healer)
                {
                    // HEAL n = n% of max HP (the item-rule reading), × PER.
                    int hp = Math.Max(1, RPGGame.Combat.FixedMath.PctOf(healer.GetEffectiveMaxHealth(), rule.Amount, v.Per));
                    return HealFlat(v.Holder, hp, v.Messages!);
                }
                int amount = v.Card!.Advanced?.HealAmount ?? 0;
                if (amount <= 0 && rule.Amount > 0)
                    amount = Math.Max(1, RPGGame.Combat.FixedMath.Units(rule.Amount, v.Per));
                return HealFlat(v.Holder, amount, v.Messages!);
            }
            var hero = v.Hero!;
            int heal = rule.Flat
                ? RoundUnits(v.Amount) // already crit-amplified
                : rule.Percent
                    ? RPGGame.Combat.FixedMath.PctOf((long)Math.Max(0, v.EventAmount), v.Amount)
                    : Math.Max(1, RPGGame.Combat.FixedMath.PctOf(hero.GetEffectiveMaxHealth(), v.Amount));
            if (heal <= 0 || hero.CurrentHealth <= 0)
                return false;
            hero.Heal(heal);
            return true;
        }

        /// <summary>BLOCK n [PER ...] (2026-12-30): the hero gains 1d(n x PER) block for a turn (<see cref="BlockPool"/>).</summary>
        private static bool Block(VerbCall v)
        {
            int sides = RPGGame.Combat.FixedMath.Units(v.Amount);
            return !v.IsCard && sides > 0 && v.Hero is { } hero && hero is not Enemy && BlockPool.Roll(hero, sides, v.Event);
        }

        /// <summary>REFLECT n (flat) or n% of the event amount back at the target (owned rules only).</summary>
        private static bool Reflect(VerbCall v)
        {
            if (v.IsCard)
                return false;
            int dmg = v.Rule.Flat
                ? RoundUnits(v.Amount) // already crit-amplified
                : RPGGame.Combat.FixedMath.PctOf((long)Math.Max(0, v.EventAmount), v.Amount);
            if (dmg <= 0 || v.Target == null || ReferenceEquals(v.Target, v.Holder))
                return false;
            ActionUtilities.ApplyDamage(v.Target, dmg);
            return true;
        }

        /// <summary>DAMAGE n or n% of the event's damage, ignoring armor. A card's passive DAMAGE line is no event effect.</summary>
        private static bool Damage(VerbCall v)
        {
            var rule = v.Rule;
            int dmg;
            if (v.IsCard)
            {
                if (rule.IsPassive)
                    return false;
                dmg = rule.Percent ? RPGGame.Combat.FixedMath.PctOf(Math.Max(0, v.Event?.Damage ?? 0), rule.Amount, v.Per)
                    : RPGGame.Combat.FixedMath.Units(rule.Amount, v.Per);
            }
            else
                dmg = rule.Percent ? RPGGame.Combat.FixedMath.PctOf((long)Math.Max(0, v.EventAmount), v.Amount) : RoundUnits(v.Amount);
            return DealDamage(v.Holder, v.Target, rule, dmg);
        }

        /// <summary>CASH / DETONATE. A card's plain ONCONNECT line is the card's verb, run by <see cref="VerbPresets"/>; on
        /// another event or with gates it fires like an item's.</summary>
        private static bool Cash(VerbCall v)
        {
            if (v.Hero == null || (v.IsCard && v.Rule.IsPlainOnConnect))
                return false;
            return VerbPresets.CashFromRule(v.Hero, v.Target, v.Rule) > 0;
        }

        /// <summary>RELEASE n (same card rule as <see cref="Cash"/>).</summary>
        private static bool Release(VerbCall v)
        {
            if (v.Hero == null || (v.IsCard && v.Rule.IsPlainOnConnect))
                return false;
            VerbPresets.QueueRelease(v.Hero, v.Rule.Amount);
            return true;
        }

        // ------------------------------------------------------------------ bodies

        /// <summary>DAMAGE n: damage to the target (or every target the target word picks), ignoring armor.</summary>
        internal static bool DealDamage(Actor holder, Actor? target, CrossWireRule rule, int dmg)
        {
            if (dmg <= 0 || target == null || ReferenceEquals(target, holder))
                return false;
            var targets = holder is Character h ? RuleTargets.Resolve(h, target, rule.TargetMode) : new List<Actor> { target };
            bool any = false;
            foreach (var t in targets)
            {
                if (ReferenceEquals(t, holder))
                    continue;
                ActionUtilities.ApplyDamage(t, dmg);
                any = true;
            }
            return any;
        }

        /// <summary>HEAL n HP on a card line: a flat heal (a crit amplifies it).</summary>
        private static bool HealFlat(Actor source, int amount, List<string> messages)
        {
            if (amount <= 0)
                return false;
            amount *= CritAmplifier.For(source);
            ActionUtilities.ApplyHealing(source, amount);
            messages.Add($"{source.Name} heals {amount}.");
            return true;
        }
    }
}
