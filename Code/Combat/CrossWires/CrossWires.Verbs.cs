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
        /// <summary>Statuses rules can put on the target. DoTs add to their intensity (their handlers tick it).</summary>
        /// <summary>
        /// PURGE / STEAL / PASS store n|all (2026-11-29): PURGE takes up to n of a status or resource off the target, STEAL
        /// takes it and adds what it took to you, PASS moves yours onto the target (IMMUNE / resist / CONVERT apply, and it
        /// raises ONSTATUSAPPLY like APPLY). Losing a store raises ONLOSE / ONWEAROFF through the usual checks. Shared with cards.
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

        /// <summary>MUTE from an event: for the fight, the dungeon, or n of the holder's turns.</summary>
        internal static void ApplyMute(Actor holder, Character victim, CrossWireRule rule)
        {
            if (rule.Scope == "turns")
            {
                Mutes.Add(victim, rule.Store, "fight");
                if (holder is Character h)
                    DelayedRules.QueueAction(h, rule.Turns, () => Mutes.Remove(victim, rule.Store));
                return;
            }
            Mutes.Add(victim, rule.Store, rule.Scope);
        }

        /// <summary>DAMAGE n: damage to the target (or every target the target word picks), ignoring armor. Shared with cards.</summary>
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

        /// <summary>IMMUNE status FOR turns n, PAY n HP, CLEANSE (2026-11-29). Shared with cards.</summary>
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
                    int hp = rule.Percent ? (int)Math.Round(payer.GetEffectiveMaxHealth() * written / 100.0) : (int)Math.Round(written);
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

        /// <summary>REWRITE / SHUFFLE (rules on rules) and NEXTROOM / SKIPROOM (the dungeon ahead), 2026-11-29. Shared with cards.</summary>
        internal static bool FireMeta(Actor holder, Actor? target, CrossWireRule rule)
        {
            switch (rule.Verb)
            {
                case "NEXTROOM":
                    return rule.Store == "enemies"
                        ? holder is Character nh && DungeonContext.RemoveNextRoomEnemies(nh, (int)Math.Round(rule.Amount))
                        : holder is Character na && DungeonContext.SetNextRoomAffix(na, rule.Store["affix:".Length..]);
                case "SKIPROOM":
                    return holder is Character ns && DungeonContext.Skip(ns, (int)Math.Round(rule.Amount));
            }
            bool foe = rule.Store.StartsWith("FOE:", StringComparison.Ordinal);
            string who = foe ? rule.Store[4..] : rule.Store;
            var victim = foe ? target as Character : holder as Character;
            if (victim == null || (foe && ReferenceEquals(victim, holder)))
                return false;
            if (rule.Verb == "SHUFFLE")
                return Rewrites.Shuffle(victim, who, rule.Into, rule.Scope);
            var parts = rule.Into.Split('|');
            Rewrites.Add(victim, new Rewrites.Op(who, parts[0], parts[1] == "*" ? null : parts[1], parts[2], null), rule.Scope);
            return true;
        }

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
    }
}
