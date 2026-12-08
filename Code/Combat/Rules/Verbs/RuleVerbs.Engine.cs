using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;
using RPGGame.Data;
using System.Globalization;
using RPGGame.Actions.Conditional;
using RPGGame.Actions.RollModification;

namespace RPGGame.Combat.Rules
{
    /// <summary>Rule-engine and strip verbs: NEXTROLL, RANK, AMPLIFY, CHARGE (2026-11-28: ranks, amplifies and charges from
    /// events), STRIP, RETRIGGER, CRITFACE, MUTE, and the meta verbs REWRITE, SHUFFLE, NEXTROOM, SKIPROOM.</summary>
    public static partial class RuleVerbs
    {
        /// <summary>NEXTROLL n: the holder's next natural roll is n.</summary>
        private static bool NextRoll(VerbCall v)
        {
            int face = RPGGame.Combat.FixedMath.Units(v.Written);
            CombatTriggerContext.SetPendingReplaceRollFace(v.Holder, face);
            v.Messages?.Add($"{v.Holder.Name}'s next roll becomes {face}.");
            return true;
        }

        /// <summary>RANK node n [FOR fight|dungeon]. A card's passive RANK line is not an event effect.</summary>
        private static bool Rank(VerbCall v)
        {
            if (v.Hero == null || (v.IsCard && v.Rule.IsPassive))
                return false;
            RuleState.For(v.Hero).AddTempRank(v.Rule.Store, RPGGame.Combat.FixedMath.Units(v.Written), v.Rule.Scope);
            return true;
        }

        /// <summary>AMPLIFY who n%: SELF = the firing owner (a card's own key on a card line).</summary>
        private static bool AmplifyVerb(VerbCall v)
        {
            if (v.Hero == null || (v.IsCard && v.Rule.IsPassive))
                return false;
            string? key = v.Rule.Store == "SELF" ? v.Ctx.OwnerKey : v.Rule.Store;
            if (key == null)
                return false;
            RuleState.For(v.Hero).AddTempAmplify(key, v.Written, v.Rule.Scope);
            return true;
        }

        /// <summary>CHARGE n: charges on the firing owner (the card on a card line).</summary>
        private static bool Charge(VerbCall v)
        {
            if (v.Hero == null)
                return false;
            string? key = v.Ctx.OwnerKey;
            if (key == null)
                return false;
            RuleState.For(v.Hero).AddCharges(key, RPGGame.Combat.FixedMath.Units(v.Written), v.Rule.Scope);
            return true;
        }

        private static bool StripVerb(VerbCall v) => Strip(v.Holder, v.Swing, v.Rule, v.Messages ?? new List<string>());

        private static bool RetriggerVerb(VerbCall v) => Retrigger(v.Holder, v.Swing, v.Rule, v.Messages ?? new List<string>());

        /// <summary>CRITFACE n: an owned rule's lasts the fight; a card line's only with FOR fight.</summary>
        private static bool CritFaceVerb(VerbCall v) =>
            CritFace(v.Holder, RPGGame.Combat.FixedMath.Units(v.Written), !v.IsCard || v.Rule.Scope == "fight", v.Messages ?? new List<string>());

        /// <summary>MUTE from an event: the other side's rules of that owner stop for the fight (or the dungeon).</summary>
        private static bool Mute(VerbCall v)
        {
            if (v.IsCard && (v.Hero == null || v.Rule.IsPassive))
                return false;
            if (v.Target is not Character muted || ReferenceEquals(muted, v.Holder))
                return false;
            ApplyMute(v.Holder, muted, v.Rule);
            return true;
        }

        private static bool Meta(VerbCall v) => FireMeta(v.Holder, v.Target, v.Rule);

        // ------------------------------------------------------------------ bodies

        /// <summary>STRIP op[:arg] n.</summary>
        private static bool Strip(Actor source, Action? action, CrossWireRule rule, List<string> messages)
        {
            var (id, arg) = SplitOp(rule.Store);
            string count = ((int)Math.Max(1, Math.Round(rule.Amount))).ToString(CultureInfo.InvariantCulture);
            return StripMutationApplier.TryApply(id, arg, count, action ?? new Action { Name = rule.Source }, source, messages);
        }

        /// <summary>RETRIGGER next|opener|finisher|slot:n.</summary>
        private static bool Retrigger(Actor source, Action? action, CrossWireRule rule, List<string> messages)
        {
            var (id, arg) = SplitOp(rule.Store);
            string count = ((int)Math.Max(1, Math.Round(rule.Amount))).ToString(CultureInfo.InvariantCulture);
            return RetriggerScheduler.TrySchedule(id, arg, count, action ?? new Action { Name = rule.Source }, source, messages);
        }

        /// <summary>CRITFACE n: crits on natural faces n+ (this fight for a hero with <paramref name="fight"/>).</summary>
        private static bool CritFace(Actor source, int minFace, bool fight, List<string> messages)
        {
            if (minFace < 2 || minFace > 20)
                return false;
            CombatTriggerContext.SetCritFaceMin(source, minFace);
            if (fight && source is Character hero && hero is not Enemy)
            {
                var items = new List<ActionAttackBonusItem>
                {
                    new() { Type = RollModificationManager.SetCriticalHitThresholdType, Value = minFace }
                };
                CadenceScopedBuffApplicator.DepositToScope(hero, "FIGHT", items, 1);
            }
            messages.Add($"{source.Name}: crit on natural faces ≥ {minFace}.");
            return true;
        }

        private static (string Id, string? Arg) SplitOp(string op)
        {
            int colon = op.IndexOf(':');
            return colon > 0 ? (op[..colon], op[(colon + 1)..]) : (op, null);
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

        /// <summary>REWRITE / SHUFFLE (rules on rules) and NEXTROOM / SKIPROOM (the dungeon ahead), 2026-11-29.</summary>
        internal static bool FireMeta(Actor holder, Actor? target, CrossWireRule rule)
        {
            switch (rule.Verb)
            {
                case "NEXTROOM":
                    return rule.Store == "enemies"
                        ? holder is Character nh && DungeonContext.RemoveNextRoomEnemies(nh, RPGGame.Combat.FixedMath.Units(rule.Amount))
                        : holder is Character na && DungeonContext.SetNextRoomAffix(na, rule.Store["affix:".Length..]);
                case "SKIPROOM":
                    return holder is Character ns && DungeonContext.Skip(ns, RPGGame.Combat.FixedMath.Units(rule.Amount));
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
    }
}
