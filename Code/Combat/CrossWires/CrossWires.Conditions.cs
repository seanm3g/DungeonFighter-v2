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

        [ThreadStatic] private static int _attributeDepth;

        /// <summary>The count a PER clause multiplies by (divided by Div, whole steps when Div &gt; 1).</summary>
        internal static double PerValue(Character hero, Actor? target, RulePer per, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null)
        {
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
                "foe" => target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, per.Arg, 0, null, null) : 0,
                _ => SelfValue(hero, per.Arg, eventAmount, evt, action)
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

        private static double SelfValue(Character hero, string key, int eventAmount, CombatEvent? evt, Action? action)
        {
            if (key.StartsWith(CrossWireRule.RankKeyPrefix, StringComparison.Ordinal))
                return EffectiveSkillRank(hero, key[CrossWireRule.RankKeyPrefix.Length..]);
            if (key.StartsWith(CrossWireRule.CountKeyPrefix, StringComparison.Ordinal))
                return Tallies.Get(hero, key);
            return SelfKeyValue(hero, key, eventAmount, evt, action);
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

        private sealed class EventContext
        {
            public int Amount;
            public string? Dir;
            public int Hit;
            public EventContext? Previous;
        }

        [ThreadStatic] private static EventContext? _ctx;

        /// <summary>
        /// The event resolving now (2026-11-28): its amount (damage, HP healed, units), whether it is damage you dealt
        /// (<c>dealt</c>), took (<c>taken</c>) or healed (<c>healed</c>), and the hit number on ONEACHHIT. Rule keys
        /// AMOUNT, DEALT, TAKEN, AMOUNTPCT and HIT read it.
        /// </summary>
        public static IDisposable WithEvent(int amount, string? dir, int hit = 0)
        {
            _ctx = new EventContext { Amount = amount, Dir = dir, Hit = hit, Previous = _ctx };
            return new EventScope();
        }

        private sealed class EventScope : IDisposable
        {
            private bool _done;
            public void Dispose()
            {
                if (_done)
                    return;
                _done = true;
                _ctx = _ctx?.Previous;
            }
        }

        private static double EventAmount(int eventAmount, CombatEvent? evt) =>
            _ctx != null ? _ctx.Amount : eventAmount != 0 ? eventAmount : evt?.Damage ?? 0;

        private static double Dealt(Character hero, int eventAmount, CombatEvent? evt) =>
            _ctx != null
                ? _ctx.Dir == "dealt" ? _ctx.Amount : 0
                : evt != null && ReferenceEquals(evt.Source, hero) && !evt.IsMiss ? evt.Damage : 0;

        private static double Taken(Character hero, int eventAmount, CombatEvent? evt) =>
            _ctx != null
                ? _ctx.Dir == "taken" ? _ctx.Amount : 0
                : evt != null && ReferenceEquals(evt.Target, hero) && !ReferenceEquals(evt.Source, hero) ? evt.Damage : 0;

        private static double SelfKeyValue(Character hero, string key, int eventAmount, CombatEvent? evt, Action? action) => key switch
        {
            "AMOUNT" => EventAmount(eventAmount, evt),
            "DEALT" => Dealt(hero, eventAmount, evt),
            "TAKEN" => Taken(hero, eventAmount, evt),
            "AMOUNTPCT" => hero.GetEffectiveMaxHealth() > 0 ? EventAmount(eventAmount, evt) * 100.0 / hero.GetEffectiveMaxHealth() : 0,
            "HIT" => _ctx?.Hit ?? 0,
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
            // Units in your fullest material store (2026-11-27, CONVERT: one card that scales with whichever set you wear).
            "FULLEST" => MaterialTrigger.CurrenciesOn
                ? FullestStore.GetBuild(hero) is { } fb ? hero.Effects.GetMaterialKeyword(fb.Keyword) : 0
                : FullestStore.GetResource(hero) is { } fr ? Stores.Get(hero, fr) : 0,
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
            "CHARGES" => ChargesOf(hero, CurrentOwnerKey()),
            _ => Stores.Get(hero, key)
        };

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

        public static bool ConditionsHold(Character hero, Actor? target, CrossWireRule rule, int eventAmount = 0, CombatEvent? evt = null,
            Action? action = null)
        {
            foreach (var c in rule.Conditions)
                if (!Holds(hero, target, c, eventAmount, evt, action ?? evt?.Action))
                    return false;
            return true;
        }

        private static bool Holds(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action)
        {
            if (HoldsOne(hero, target, c, eventAmount, evt, action) != c.Not)
                return true;
            if (c.Or == null)
                return false;
            foreach (var alt in c.Or)
                if (HoldsOne(hero, target, alt, eventAmount, evt, action) != alt.Not)
                    return true;
            return false;
        }

        private static bool HoldsOne(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action)
        {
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
                case "room":
                    return DungeonContext.RoomIs(hero, c.Key);
                case "dungeon":
                    return DungeonContext.DungeonIs(hero, c.Key);
                case "region":
                    return DungeonContext.RegionIs(hero, c.Key);
                case "foe":
                {
                    double v = target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, c.Key, 0, null, null) : 0;
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
                case "target":
                {
                    if (target == null)
                        return false;
                    double v = TargetValue(target, c.Key);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
                default:
                {
                    double v = SelfValue(hero, c.Key, eventAmount, evt, action);
                    return c.Op.Length == 0 ? v > 0 : Compare(v, c.Op, RightSide(hero, target, c, eventAmount, evt, action));
                }
            }
        }

        /// <summary>The number a condition compares with: its written value, or the value it names (2026-11-29). A
        /// <c>TARGET x</c> right side with no target reads 0.</summary>
        private static double RightSide(Character hero, Actor? target, RuleCondition c, int eventAmount, CombatEvent? evt, Action? action) =>
            c.RefKey == null ? c.Value
            : c.RefSubject == "foe"
                ? target is Character foe && !ReferenceEquals(foe, hero) ? SelfValue(foe, c.RefKey, 0, null, null) : 0
            : c.RefSubject == "target"
                ? target == null ? 0 : TargetValue(target, c.RefKey)
                : SelfValue(hero, c.RefKey, eventAmount, evt, action);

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
