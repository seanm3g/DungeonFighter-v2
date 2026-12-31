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
        // ------------------------------------------------------------------ PER sources

        /// <summary>Re-entrancy guard only (attribute rules reading attributes), not rule semantics.</summary>
        [ThreadStatic] private static int _attributeDepth;

        /// <summary>The count a PER clause multiplies by, read outside any fire (no owner, card or event info).</summary>
        internal static double PerValue(Character hero, Actor? target, RulePer per, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null) =>
            PerValue(RuleContext.Of(hero, target, eventAmount, evt, action), per);

        /// <summary>The count a PER clause multiplies by (divided by Div, whole steps when Div &gt; 1).</summary>
        internal static double PerValue(in RuleContext c, RulePer per)
        {
            var hero = c.Hero;
            var target = c.Target;
            double raw = per.Kind switch
            {
                "target" => target == null ? 0 : TargetValue(target, per.Arg),
                "worn" => WornCount(hero, per.Arg),
                // A class tag counts gear (tagged pieces, and class materials once the Core root is learned), strip
                // actions and hybrid partners; any other tag counts strip actions.
                "tags" => ClassTags.All.Contains(per.Arg, StringComparer.OrdinalIgnoreCase)
                    ? ClassTags.Count(hero, per.Arg)
                    : ActionUtilities.GetComboActions(hero).Count(a => HasTag(hero, a, per.Arg)),
                "quality" => QualityCount(hero, per.Arg.Split('|', StringSplitOptions.RemoveEmptyEntries)),
                "foe" => target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(ForFoe(c, foe), per.Arg) : 0,
                _ => SelfValue(c, per.Arg)
            };
            if (raw <= 0)
                return 0;
            return per.Div > 1 ? Math.Floor(raw / per.Div) : raw;
        }

        private static double AttributeValue(Character hero, string stat) => stat switch
        {
            "STR" => hero.GetEffectiveStrength(),
            "AGI" => hero.GetEffectiveAgility(),
            "TEC" => hero.GetEffectiveTechnique(),
            "INT" => hero.GetEffectiveIntelligence(),
            _ => 0
        };

        /// <summary>
        /// Equipped pieces that count for <paramref name="tag"/>: a class tag counts pieces of the class's materials or with
        /// the class tag (hybrid material nodes merge in the partner class); anything else counts pieces of that material or
        /// with that item tag.
        /// </summary>
        public static int WornCount(Character hero, string tag)
        {
            var tags = new List<string> { tag };
            if (ClassTags.All.Contains(tag, StringComparer.OrdinalIgnoreCase))
            {
                tags.AddRange(ClassTags.MaterialsOf(tag).Select(m => m.ToLowerInvariant()));
                foreach (string partner in HybridTrees.MergedPartners(hero, tag))
                {
                    tags.Add(partner);
                    tags.AddRange(ClassTags.MaterialsOf(partner).Select(m => m.ToLowerInvariant()));
                }
            }
            int count = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item == null)
                    continue;
                if (!string.IsNullOrWhiteSpace(item.Material)
                    && tags.Any(t => string.Equals(ItemMaterialRules.RemapLegacyMaterial(item.Material), t, StringComparison.OrdinalIgnoreCase)))
                {
                    count++;
                    continue;
                }
                if (item.Tags != null && item.Tags.Any(it => tags.Any(t => string.Equals(it, t, StringComparison.OrdinalIgnoreCase))))
                    count++;
            }
            return count;
        }

        private static int QualityCount(Character hero, string[] qualities)
        {
            int count = 0;
            foreach (var item in MaterialSetController.EnumerateEquipped(hero))
            {
                if (item?.Modifications == null)
                    continue;
                if (item.Modifications.Any(m => string.Equals(m.PrefixCategory, "Quality", StringComparison.OrdinalIgnoreCase)
                        && qualities.Any(q => string.Equals(m.Name, q.Replace('_', ' '), StringComparison.OrdinalIgnoreCase))))
                    count++;
            }
            return count;
        }

        /// <summary>A FOE key reads the foe's own values with the caller's owner, card and event info (no swing or event).</summary>
        private static RuleContext ForFoe(in RuleContext c, Character foe) =>
            c with { Hero = foe, Target = null, Event = null, EventAmount = 0, Action = null };

        private static double SelfValue(in RuleContext c, string key)
        {
            if (key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal))
                return EffectiveSkillRank(c.Hero, key[CrossWireRule.RankKeyPrefix.Length..]);
            if (key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal))
                return Tallies.Get(c.Hero, key);
            return SelfKeyValue(c, key);
        }

        private static double Threshold(Character hero, string which)
        {
            var tm = RPGGame.Actions.RollModification.RollModificationManager.GetThresholdManager();
            return which switch
            {
                "HITAT" => tm.GetHitThreshold(hero),
                "COMBOAT" => tm.GetComboThreshold(hero),
                _ => tm.GetCriticalHitThreshold(hero)
            };
        }

        private static double EventAmount(in RuleContext c) =>
            c.Info != null ? c.Info.Amount : c.EventAmount != 0 ? c.EventAmount : c.Event?.Damage ?? 0;

        private static double Dealt(in RuleContext c) =>
            c.Info != null
                ? c.Info.Dir == "dealt" ? c.Info.Amount : 0
                : c.Event is { } evt && ReferenceEquals(evt.Source, c.Hero) && !evt.IsMiss ? evt.Damage : 0;

        private static double Taken(in RuleContext c) =>
            c.Info != null
                ? c.Info.Dir == "taken" ? c.Info.Amount : 0
                : c.Event is { } evt && ReferenceEquals(evt.Target, c.Hero) && !ReferenceEquals(evt.Source, c.Hero) ? evt.Damage : 0;

        private static double SelfKeyValue(in RuleContext c, string key)
        {
            var hero = c.Hero;
            var evt = c.Event;
            var action = c.Action;
            int eventAmount = c.EventAmount;
            return key switch
            {
                "AMOUNT" => EventAmount(c),
                "DEALT" => Dealt(c),
                "TAKEN" => Taken(c),
                "AMOUNTPCT" => hero.GetEffectiveMaxHealth() > 0 ? EventAmount(c) * 100.0 / hero.GetEffectiveMaxHealth() : 0,
                "HIT" => c.Info?.Hit ?? 0,
                "LEVEL" => hero.Level,
                "HITS" or "CRITS" or "MISSES" or "HITSTAKEN" or "DEALTSUM" or "TAKENSUM" or "KILLS" or "OVERKILL" or "OVERHEAL" or "OVERFLOW"
                    => Tallies.Get(hero, key),
                "MUTED" => Mutes.Active(hero)?.Count ?? 0,
                "MAXHP" => hero.GetEffectiveMaxHealth(),
                "ARMOR" => hero.GetTotalArmor(),
                "FIND" => hero.Equipment.GetMagicFind(hero),
                "DEPTH" or "ROOMS" or "ROOMSLEFT" or "CLEARED" or "DLEVEL" => DungeonContext.Key(hero, key),
                "HP" => HealthPercent(hero),
                "MISSINGHP" => ItemTriggerMagnitude.MissingHealthPercent(hero),
                // On ComboEnded the hero's step is already 0: read the step the chain reached.
                "STEP" => evt is { Type: CombatEventType.ComboEnded, ComboStepReached: > 0 } ? evt.ComboStepReached : hero.ComboStep,
                "SLOT" => StripSlot(hero, action),
                "SLOTS" => ActionUtilities.GetComboActions(hero).Count,
                "SLOTSLEFT" => SlotsLeft(hero, action),
                "EXTRASLOTS" => Math.Max(0, ActionUtilities.GetComboActions(hero).Count - 1),
                "SPENT" => eventAmount,
                "LENGTH" => (evt?.Action ?? action)?.Length ?? 0,
                "ROLL" => evt?.NaturalRollValue ?? 0,
                "TOTAL" => evt?.RollValue ?? 0,
                "LASTROLL" => LastRoll(hero),
                "EXTRAHITS" => ExtraHits(hero, evt?.Action ?? action),
                "DISTINCT" => FullestStore.CountDistinctMaterials(hero),
                // Units in your fullest resource (material currencies removed 2026-12-03).
                "FULLEST" => FullestStore.GetResource(hero) is { } fr ? Stores.Get(hero, fr) : 0,
                "TURN" => HeroEventHub.FightTurns(hero),
                "HITSTREAK" => hero.Effects.MaterialConsecutiveConnects,
                "STR" or "AGI" or "TEC" or "INT" => AttributeValue(hero, key),
                // Your highest attribute (the CASH INTO PRIMARY fallback).
                "PRIMARY" => CrossWireRule.AttributeStats.Max(a => AttributeValue(hero, a)),
                "BARBARIAN" => hero.BarbarianPoints,
                "WARRIOR" => hero.WarriorPoints,
                "ROGUE" => hero.RoguePoints,
                "WIZARD" => hero.WizardPoints,
                "HITAT" or "COMBOAT" or "CRITAT" => Threshold(hero, key),
                // How far this roll's total cleared (or missed) the combo threshold.
                "MARGIN" => (evt != null ? evt.RollValue : LastRoll(hero)) - Threshold(hero, "COMBOAT"),
                "CHARGES" => RuleState.For(hero).ChargesOf(c.OwnerKey),
                _ => Stores.Get(hero, key)
            };
        }

        /// <summary>The strip card after <paramref name="action"/>'s slot (wrapping), or null with no strip.</summary>
        private static Action? NextStripCard(Character hero, Action? action)
        {
            var combo = ActionUtilities.GetComboActions(hero);
            if (combo.Count == 0)
                return null;
            int slot = (int)StripSlot(hero, action); // 1-based
            return combo[slot % combo.Count];
        }

        private static bool CardHasTag(Character hero, Action card, string tag) =>
            card.Tags?.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)) == true || HasTag(hero, card, tag);

        // ------------------------------------------------------------------ conditions

        /// <summary>True when <paramref name="rule"/>'s conditions hold, read outside any fire (no owner, card or event info).</summary>
        public static bool ConditionsHold(Character hero, Actor? target, CrossWireRule rule, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null) =>
            ConditionsHold(RuleContext.Of(hero, target, eventAmount, evt, action), rule);

        /// <summary>True when <paramref name="rule"/>'s conditions hold for <paramref name="ctx"/> (the swing defaults to the
        /// event's).</summary>
        internal static bool ConditionsHold(in RuleContext ctx, CrossWireRule rule)
        {
            if (rule.Conditions.Count == 0)
                return true;
            var x = ctx.Action == null && ctx.Event?.Action != null ? ctx with { Action = ctx.Event.Action } : ctx;
            foreach (var c in rule.Conditions)
                if (!Holds(x, c))
                    return false;
            return true;
        }

        private static bool Holds(in RuleContext x, RuleCondition c)
        {
            if (HoldsOne(x, c) != c.Not)
                return true;
            if (c.Or == null)
                return false;
            foreach (var alt in c.Or)
                if (HoldsOne(x, alt) != alt.Not)
                    return true;
            return false;
        }

        private static bool HoldsOne(in RuleContext x, RuleCondition c)
        {
            var hero = x.Hero;
            var target = x.Target;
            var action = x.Action;
            switch (c.Subject)
            {
                case "action":
                    return action != null && string.Equals(action.Name?.Trim(), c.Key, StringComparison.OrdinalIgnoreCase);
                case "tag":
                    return HasTag(hero, action, c.Key);
                case "class":
                    return action != null && (GearActionPools.IsClassActionFor(action.Tags, new[] { c.Key }) || HasTag(hero, action, c.Key));
                // PREV tag: the card you swung before this one; NEXT tag: the strip card after this one (wiring audit 2026-11-27).
                case "prev":
                    return ActionRules.PreviousCard(hero) is { } prev && CardHasTag(hero, prev, c.Key);
                case "next":
                    return NextStripCard(hero, action) is { } next && CardHasTag(hero, next, c.Key);
                case "weapon":
                    return hero.Equipment.Weapon is WeaponItem w
                        && string.Equals(w.WeaponType.ToString(), c.Key, StringComparison.OrdinalIgnoreCase);
                case "prefix":
                    return target is Enemy e && e.PrefixTags.Any(t => string.Equals(t, c.Key, StringComparison.OrdinalIgnoreCase));
                // WORN tag>=n (2026-12-30): worn pieces of a material or tag, as PER WORN counts them.
                case "worn":
                {
                    int worn = WornCount(hero, c.Key);
                    return c.Op.Length == 0 ? worn > 0 : Compare(worn, c.Op, c.Value);
                }
                case "room":
                    return DungeonContext.RoomIs(hero, c.Key);
                case "dungeon":
                    return DungeonContext.DungeonIs(hero, c.Key);
                case "region":
                    return DungeonContext.RegionIs(hero, c.Key);
                case "foe":
                {
                    double v = target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(ForFoe(x, foe), c.Key) : 0;
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(x, c));
                }
                case "target":
                {
                    if (target == null)
                        return false;
                    double v = TargetValue(target, c.Key);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(x, c));
                }
                default:
                {
                    double v = SelfValue(x, c.Key);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(x, c));
                }
            }
        }

        /// <summary>The number a condition compares with: its written value, or the value it names (2026-11-29). A
        /// <c>TARGET x</c> right side with no target reads 0.</summary>
        private static double RightSide(in RuleContext x, RuleCondition c) =>
            c.RefKey == null ? c.Value
            : c.RefSubject == "foe"
                ? x.Target is Character foe && !ReferenceEquals(foe, x.Hero) ? SelfValue(ForFoe(x, foe), c.RefKey) : 0
            : c.RefSubject == "target"
                ? x.Target == null ? 0 : TargetValue(x.Target, c.RefKey)
                : SelfValue(x, c.RefKey);

        /// <summary>1-based strip slot of <paramref name="action"/> (else the hero's current combo slot); 0 with no strip.</summary>
        /// <summary>Strip slots after this action's (0 = the finisher; -1 with no strip).</summary>
        private static double SlotsLeft(Character hero, Action? action)
        {
            int slots = ActionUtilities.GetComboActions(hero).Count;
            return slots == 0 ? -1 : slots - StripSlot(hero, action);
        }

        private static double StripSlot(Character hero, Action? action)
        {
            var combo = ActionUtilities.GetComboActions(hero);
            if (combo.Count == 0)
                return 0;
            int idx = action != null ? ActionUtilities.TryGetComboActionSlotIndex(action, combo) : -1;
            if (idx < 0)
                idx = ((hero.ComboStep % combo.Count) + combo.Count) % combo.Count;
            return idx + 1;
        }

        /// <summary>
        /// A value on the target (2026-11-29): a status or store, or HP (%), MISSINGHP (%), MAXHP, DISTINCT (statuses it has),
        /// UNITS (its status units, summed), MUTED (its muted owners).
        /// </summary>
        internal static double TargetValue(Actor target, string key) => key.ToUpperInvariant() switch
        {
            "HP" => HealthPercent(target),
            "MISSINGHP" => 100.0 - HealthPercent(target),
            "MAXHP" => target is Character tc ? tc.GetEffectiveMaxHealth() : 0,
            "DISTINCT" => Stores.All.Count(s => s.Kind == StoreKind.Status && Stores.Get(target, s.Id) > 0),
            "UNITS" => Stores.All.Where(s => s.Kind == StoreKind.Status).Sum(s => Stores.Get(target, s.Id)),
            "MUTED" => target is Character mc ? Mutes.Active(mc)?.Count ?? 0 : 0,
            _ => Stores.Get(target, Stores.TryGet(key.ToLowerInvariant(), out _) ? key.ToLowerInvariant() : key)
        };

        private static double HealthPercent(Actor actor) =>
            actor is Character ch ? ch.GetHealthPercentage() * 100.0 : 100.0;

        private static bool Compare(double v, string op, double x) => op switch
        {
            ">=" => v >= x,
            "<=" => v <= x,
            ">" => v > x,
            "<" => v < x,
            "=" => Math.Abs(v - x) < 1e-9,
            _ => false
        };

        // ------------------------------------------------------------------ alias / exemption

        /// <summary>Active COUNTAS rules (From = rule.When, To = rule.Store). Empty for most heroes.</summary>
        public static List<CrossWireRule> Aliases(Character hero) =>
            Active(hero).Where(r => r.Verb == "COUNTAS").ToList();

        /// <summary>True while an active <c>EXEMPT what</c> rule's conditions hold (e.g. misses don't reset STREAK).</summary>
        public static bool Exempt(Character? hero, string what, Actor? target = null)
        {
            if (hero == null || hero is Enemy)
                return false;
            foreach (var rule in Collect(hero, includeNodes: true))
            {
                if (rule.Verb != "EXEMPT" || !rule.Store.Equals(what, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (ConditionsHold(hero, target ?? HeroEventHub.CurrentTarget(hero), rule))
                    return true;
            }
            return false;
        }
    }
}
