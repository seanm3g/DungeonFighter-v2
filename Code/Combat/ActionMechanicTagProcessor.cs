using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions;
using RPGGame.Data;

namespace RPGGame.Combat
{
    /// <summary>Applies mechanic tags (swift/bludgeon/focus/insight) as next-action bonuses on successful hits.</summary>
    public static class ActionMechanicTagProcessor
    {
        public static void QueueNextActionBonuses(Character character, Action action)
        {
            if (character == null || action?.Tags == null || action.Tags.Count == 0)
                return;

            var mechanics = GameConfiguration.Instance.CombatBalance?.ActionMechanics;
            double swiftSpeed = mechanics?.SwiftSpeedPercent ?? 10.0;
            double bludgeonDamage = mechanics?.BludgeonDamagePercent ?? 15.0;
            const double FocusAmpPercent = 10.0;
            const double InsightAccuracy = 2.0;

            // A card that grants the stat itself (its column, or a GRANT rule since 2026-11-24) gets no tag fallback.
            bool Grants(string stat) => RPGGame.Combat.Rules.ActionRules.Written(action).Any(r =>
                (r.Text ?? "").Contains("-> GRANT", System.StringComparison.OrdinalIgnoreCase)
                && string.Equals(r.Store, stat, System.StringComparison.OrdinalIgnoreCase));

            var bonuses = new List<ActionAttackBonusItem>();
            // Tags are inferred from sheet mod columns (ActionTagSyncHelper); skip duplicate FIFO layers when the sheet field already drives cadence bonuses.
            if (ActionTagSyncHelper.HasTag(action.Tags, "swift") && string.IsNullOrWhiteSpace(action.SpeedMod) && !Grants("SPEED"))
                bonuses.Add(new ActionAttackBonusItem { Type = "SPEED_MOD", Value = swiftSpeed });
            if (ActionTagSyncHelper.HasTag(action.Tags, "bludgeon") && string.IsNullOrWhiteSpace(action.DamageMod) && !Grants("DAMAGE"))
                bonuses.Add(new ActionAttackBonusItem { Type = "DAMAGE_MOD", Value = bludgeonDamage });
            if (ActionTagSyncHelper.HasTag(action.Tags, "focus") && string.IsNullOrWhiteSpace(action.AmpMod) && !Grants("AMP"))
                bonuses.Add(new ActionAttackBonusItem { Type = "AMP_MOD", Value = FocusAmpPercent });
            if (ActionTagSyncHelper.HasTag(action.Tags, "insight")
                && action.Advanced?.RollBonus == 0
                && !action.CausesFocus)
                bonuses.Add(new ActionAttackBonusItem { Type = "ACCURACY", Value = InsightAccuracy });

            if (bonuses.Count > 0)
            {
                var combo = character.GetComboActions();
                int? preview = null;
                if (combo != null && combo.Count > 0)
                    preview = ActionUtilities.GetNextComboSlotForPendingBonuses(character, action, combo);
                character.Effects.AddPendingActionBonusesNextHeroRoll(bonuses, preview);
            }
        }
    }
}
