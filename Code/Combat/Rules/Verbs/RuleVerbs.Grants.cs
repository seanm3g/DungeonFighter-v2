using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>Timed-bonus verbs: NEXT and BUFF (GRANT's spans), SWING (this swing; card lines), and an enemy's own grants.</summary>
    public static partial class RuleVerbs
    {
        /// <summary>Attribute points ONSTATUSAPPLY BUFF rules have granted (never reset; sim fight logs diff it).</summary>
        public static long StatusBuffPointsGranted { get; private set; }

        /// <summary>
        /// NEXT (GRANT ... FOR rolls k / slots k). Owned: a TURN grant on the next roll(s), or an ACTION grant placed on the
        /// next k strip slots. A hero's card line (2026-11-24) goes through the owned pipeline (<see cref="CardGrant"/>).
        /// </summary>
        private static bool Next(VerbCall v)
        {
            if (v.IsCard)
                return CardGrant(v);
            if (v.Rule.Scope == "slots")
                return DepositSlots(v.Hero!, v.Rule, v.Amount, v.Event);
            QueueNext(v.Hero!, v.Rule, v.Amount);
            return v.Amount != 0;
        }

        /// <summary>BUFF (GRANT ... FOR fight / dungeon / turns n; MAXHP). A hero's card line goes through the owned pipeline.</summary>
        private static bool Buff(VerbCall v)
        {
            if (v.IsCard)
                return CardGrant(v);
            var hero = v.Hero!;
            var rule = v.Rule;
            double amount = v.Amount;
            if (rule.Store == "MAXHP")
                return MaxHpBonus.Grant(hero, amount, rule.Percent, rule.Scope);
            string stat = NextBonusType(rule.Store); // TEC -> TECH; GRANT ... FOR fight also takes DAMAGE, SPEED, ...
            // Attributes and roll bands are whole points; percent grants (DAMAGE_MOD, SPEED_MOD, ...) keep fractions.
            double n = stat.EndsWith("_MOD", StringComparison.Ordinal) ? amount : Math.Round(amount);
            if (n == 0)
                return false;
            if (rule.When.StartsWith("ONSTATUSAPPLY", StringComparison.OrdinalIgnoreCase)
                && stat is "STR" or "AGI" or "TECH" or "INT")
                StatusBuffPointsGranted += (int)n;
            var bonus = new[] { new ActionAttackBonusItem { Type = stat, Value = n } };
            bool attributeUp = stat is "STR" or "AGI" or "TECH" or "INT" && n > 0;
            int maxBefore = attributeUp ? hero.GetEffectiveMaxHealth() : 0;
            if (rule.Scope == "dungeon")
                hero.DungeonCadenceBuffs.MergeAdditively(bonus);
            else
                hero.FightCadenceBuffs.MergeAdditively(bonus);
            // Max HP that reads the attribute (MAXHP ... PER STR n) rises with it, and current HP rises by the same
            // amount (2026-12-11, TEST_Barbarian_v1 Thick Blood), as GRANT MAXHP heals what it adds.
            if (attributeUp && hero.CurrentHealth > 0 && hero.GetEffectiveMaxHealth() - maxBefore is int gained && gained > 0)
                hero.Heal(gained);
            // GRANT ... FOR turns n (2026-11-29): taken back after n of your turns.
            if (rule.Scope == "turns")
                DelayedRules.QueueAction(hero, rule.Turns,
                    () => hero.FightCadenceBuffs.MergeAdditively(new[] { new ActionAttackBonusItem { Type = stat, Value = -n } }));
            // An attribute rising raises ONGAIN:<attribute> (2026-11-28).
            if (stat is "STR" or "AGI" or "TECH" or "INT" && n > 0)
                HeroEventHub.OnGain(hero, stat == "TECH" ? "TEC" : stat, (int)n);
            return true;
        }

        /// <summary>
        /// GRANT on a hero's card line: the same timed-bonus engine item and skill rules use, through the owned pipeline
        /// (which reads the line's conditions, gates and PER itself), with the card's key and the event's damage as the
        /// event amount. Enemies' and non-characters' card grants do nothing.
        /// </summary>
        private static bool CardGrant(VerbCall v)
        {
            if (v.Hero is not { } granter || granter is Enemy)
                return false;
            var c = CardContext(granter, null, v.Card!, v.Event, v.Info) with { RuleId = v.Ctx.RuleId };
            // Resolve, not Fire: the card pipeline (FireCard) lands this line's THEN itself. Through Fire a card line
            // starting with GRANT fired its THEN twice (once owned, once as a card line); fixed 2026-12-03.
            return Resolve(c with { EventAmount = c.Event?.Damage ?? 0 }, v.Rule, takeHit: false);
        }

        /// <summary>SWING stat n%: card lines (this swing). Owned SWING lines land before damage through
        /// <see cref="RuleEngine.DispatchOwnedSwing"/>, so the owned pipeline does nothing with them.</summary>
        private static bool SwingVerb(VerbCall v) =>
            v.IsCard && SwingThisHit(v.Holder, v.Target!, v.Rule, v.Event, v.Messages!, "CARD:" + v.Card!.Name, v.Info);

        /// <summary>An enemy's SWING / NEXT / BUFF line: on its own next swing or for the fight (FOR turns n: taken back after).</summary>
        private static bool EnemyGrant(VerbCall v)
        {
            var granting = (Enemy)v.Hero!;
            var rule = v.Rule;
            double per = rule.Per == null ? 1.0 : CrossWires.PerValue(v.Ctx, rule.Per);
            double grant = rule.Amount * per;
            bool granted = EnemyBonuses.Grant(granting, rule.Store, grant, nextSwing: rule.Verb != "BUFF", dungeon: rule.Scope == "dungeon");
            if (granted && rule.Scope == "turns")
                DelayedRules.QueueAction(granting, rule.Turns, () => EnemyBonuses.Grant(granting, rule.Store, -grant, nextSwing: false));
            return granted;
        }

        // ------------------------------------------------------------------ bodies

        /// <summary>SWING stat n%: this swing's damage / speed / amp (PER scales it; heroes only).</summary>
        /// <param name="cardKey">The card's key when a card's own line swings (its CHARGES), else null.</param>
        internal static bool SwingThisHit(Actor source, Actor target, CrossWireRule rule, CombatEvent? evt, List<string> messages,
            string? cardKey = null, RuleEventInfo? info = null)
        {
            if (source is not Character hero || hero is Enemy)
                return false;
            double v = rule.Amount;
            if (rule.Per != null)
                v *= CrossWires.PerValue(new RuleContext(hero)
                    { Target = target, Event = evt, Action = evt?.Action, CardKey = cardKey, Info = info }, rule.Per);
            if (v == 0)
                return false;
            switch (rule.Store)
            {
                case "DAMAGE":
                    hero.Effects.ConsumedDamageModPercent += v;
                    // The card's own line: shown as "Card bonus", apart from banked bonuses.
                    if (cardKey != null)
                        hero.Effects.ConsumedCardDamageModPercent += v;
                    messages.Add($"{source.Name} gains {v:+0;-0}% damage this swing.");
                    return true;
                case "SPEED":
                    hero.Effects.ConsumedSpeedModPercent += v;
                    messages.Add($"{source.Name} gains {v:+0;-0}% speed this swing.");
                    return true;
                case "AMP":
                    hero.Effects.ConsumedAmpModPercent += v;
                    messages.Add($"{source.Name} gains {v:+0;-0}% amp this swing.");
                    return true;
                case "CARD":
                    hero.Effects.ConsumedCardBucketPercent += v;
                    return true;
            }
            return false;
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
            "STATDMG" => "STATDMG_MOD",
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
    }
}
