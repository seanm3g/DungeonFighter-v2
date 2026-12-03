using System.Collections.Generic;
using RPGGame.Actions.Conditional;
using RPGGame.Combat.Events;

namespace RPGGame.Actions.Execution
{
    /// <summary>
    /// Fires <see cref="CombatEventType.RoomCleared"/> and applies status effects from hero actions
    /// gated by <c>ONROOMSCLEARED</c> (optional <c>ONROOMSCLEARED:N</c> for the Nth clear).
    /// </summary>
    public static class RoomClearedTriggerApplicator
    {
        /// <summary>
        /// Records a room clear on the hero, publishes the event, and applies matching action statuses.
        /// </summary>
        /// <returns>Status effect log lines produced by triggered actions.</returns>
        public static List<string> ApplyForHero(Character hero)
        {
            var messages = new List<string>();
            if (hero == null)
                return messages;

            hero.RecordRoomCleared();
            int cleared = hero.SessionStats.RoomsCleared;

            var roomClearedEvent = new CombatEvent(CombatEventType.RoomCleared, hero)
            {
                Target = hero,
                RoomsClearedCount = cleared,
                StatValue = cleared
            };
            CombatEventBus.Instance.Publish(roomClearedEvent);

            foreach (var action in EnumerateDistinctPoolActions(hero))
            {
                if (!ActionHasRoomsClearedTrigger(action))
                    continue;

                roomClearedEvent.Action = action;
                CombatEffectsSimplified.ApplyStatusEffects(action, hero, hero, messages, roomClearedEvent);
            }

            // Sets, item modifiers and skill rules hear the room clear exactly once (ApplyStatusEffects skips minting for
            // RoomCleared, so it no longer ran once per pool action with a room-clear trigger, or never without one).
            roomClearedEvent.Action = null;
            MaterialSetController.DispatchCombatEvent(hero, roomClearedEvent);

            return messages;
        }

        private static bool ActionHasRoomsClearedTrigger(Action action)
        {
            // Card rules (2026-11-24): ONROOMSCLEARED[:n] -> ...
            foreach (var rule in RPGGame.Combat.Rules.ActionRules.Written(action))
            {
                string when = rule.When ?? "";
                int c = when.IndexOf(':');
                if (ActionTriggerGate.NormalizeToken(c >= 0 ? when[..c] : when) == "ONROOMSCLEARED")
                    return true;
            }
            if (action.Triggers?.Bundles != null)
            {
                foreach (var bundle in action.Triggers.Bundles)
                {
                    if (bundle == null || !bundle.IsEnabled)
                        continue;
                    if (ActionTriggerGate.NormalizeToken(bundle.When) == "ONROOMSCLEARED")
                        return true;
                }
            }

            var conditions = action.Triggers?.TriggerConditions;
            if (conditions == null || conditions.Count == 0)
                return action.Triggers?.RoomsClearedTriggerValue > 0;

            foreach (var raw in conditions)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                string upper = raw.Trim().ToUpperInvariant();
                int colon = upper.IndexOf(':');
                string token = colon >= 0 ? upper.Substring(0, colon) : upper;
                token = ActionTriggerGate.NormalizeToken(token);
                if (token == "ONROOMSCLEARED")
                    return true;
            }

            return action.Triggers?.RoomsClearedTriggerValue > 0;
        }

        private static IEnumerable<Action> EnumerateDistinctPoolActions(Character hero)
        {
            var seen = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            var all = hero.Actions?.GetAllActions(hero) ?? hero.GetActionPool();
            foreach (var action in all)
            {
                if (action == null || string.IsNullOrWhiteSpace(action.Name))
                    continue;
                if (!seen.Add(action.Name))
                    continue;
                yield return action;
            }
        }
    }
}
