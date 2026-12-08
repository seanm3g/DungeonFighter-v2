using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Enemy- and room-owned rules (one rule engine, step 6, 2026-11-20; design D6.15). An enemy's trigger affixes and
    /// the room's starting status are rules on the engine, resolved in owner order (the enemy's affixes in the order it
    /// got them, then the room) and traced like hero rules:
    /// <list type="bullet">
    /// <item>on-hit affix (Venomous, Kindled, …): <c>ONCONNECT CHANCE c% -> APPLY status [n]</c> on whoever the enemy
    /// hit; the Demon's second phase multiplies its region affix's chance</item>
    /// <item>start affix (Bulwark, Molten Shell): <c>ONFIGHTSTART -> ADD status n</c> on the enemy</item>
    /// <item>the room's enemy start status (Garrisoned): a room-owned <c>ONFIGHTSTART -> ADD status n</c></item>
    /// </list>
    /// Stat levers (HP, damage, speed, damage taken, evasion, lifesteal, extra action) and the Demon phase stay spawn data
    /// in <see cref="EnemyAffixRuntime"/>.
    /// </summary>
    public static class EnemyRules
    {
        public const string FightStart = "ONFIGHTSTART";

        /// <summary>The enemy's rules, then the room's, in owner order.</summary>
        public static List<RuleEntry> For(Enemy enemy, Environment? room = null)
        {
            var list = new List<RuleEntry>();
            int i = 0;
            foreach (var affix in enemy.Affixes)
            {
                int order = RuleBook.EnemyOrder + i++;
                if (string.IsNullOrWhiteSpace(affix.Status))
                    continue;
                string status = affix.Status.Trim().ToLowerInvariant();
                string lever = affix.Lever?.Trim().ToLowerInvariant() ?? "";
                var owner = new RuleOwner(RuleOwnerKind.Enemy, affix.Name ?? enemy.Name ?? "enemy", order);
                if (lever == EnemyAffixRuntime.LeverOnHit)
                {
                    double chance = Math.Min(1.0, affix.Chance * EnemyAffixRuntime.PhaseFactor(enemy, affix));
                    if (chance <= 0)
                        continue;
                    string pct = chance >= 1 ? "" : $" CHANCE {chance * 100:0.##}%";
                    list.Add(new RuleEntry(new CrossWireRule
                    {
                        When = "ONCONNECT", Verb = "APPLY", Store = status, Amount = affix.Value,
                        Chance = chance >= 1 ? 0 : chance, Source = owner.Name,
                        Text = $"ONCONNECT{pct} -> APPLY {status}" + (affix.Value > 0 ? $" {affix.Value:0.##}" : "")
                    }, owner, 0));
                }
                else if (lever == EnemyAffixRuntime.LeverStart)
                {
                    int n = Math.Max(1, affix.Stacks);
                    list.Add(new RuleEntry(new CrossWireRule
                    {
                        When = FightStart, Verb = "ADD", Store = status, Amount = n, Source = owner.Name,
                        Text = $"{FightStart} -> ADD {status} {n}"
                    }, owner, 0));
                }
            }
            if (room?.RoomAffix is { } roomAffix && !string.IsNullOrWhiteSpace(roomAffix.EnemyStartStatus))
            {
                string status = roomAffix.EnemyStartStatus.Trim().ToLowerInvariant();
                int n = Math.Max(1, roomAffix.EnemyStartStacks);
                var owner = new RuleOwner(RuleOwnerKind.Room, roomAffix.Name ?? room.Name ?? "room", RuleBook.RoomOrder);
                list.Add(new RuleEntry(new CrossWireRule
                {
                    When = FightStart, Verb = "ADD", Store = status, Amount = n, Source = owner.Name,
                    Text = $"{FightStart} -> ADD {status} {n} (the room's enemy)"
                }, owner, 0));
            }
            return list;
        }

        // ------------------------------------------------------------------ written enemy rules (2026-11-28)

        /// <summary>Verbs an enemy's written lines can use (the rest read hero-side systems: grants, swing bonuses, strips).</summary>
        /// <remarks>2026-11-28: SWING / GRANT (parsed as SWING, NEXT, BUFF) land on its next swing or the fight
        /// (<see cref="EnemyBonuses"/>); CASH / DETONATE pay into its next swing; MUTE silences the hero's rules. STRIP,
        /// RELEASE, RANK and AMPLIFY stay hero-side (enemies have no strip, queued buffs, skill tree or gear rules).</remarks>
        public static readonly string[] EnemyVerbs =
            { "ADD", "APPLY", "HEAL", "REFLECT", "SPEND", "NEXTROLL", "CRITFACE", "RETRIGGER", "CHARGE", "SWING", "NEXT", "BUFF", "GRANT", "CASH", "DETONATE", "MUTE", "PURGE", "STEAL", "PASS", "PLAY", "REWRITE", "SHUFFLE", "NEXTROOM", "DAMAGE", "PAY", "CLEANSE", "IMMUNE" };

        /// <summary>Passive verbs an enemy's <c>WHILE</c> lines can use (2026-11-28): its damage, armor, speed and rolls,
        /// statuses it shrugs off (IMMUNE) or turns (CONVERT), and the hero's rules it silences (MUTE).</summary>
        public static readonly string[] EnemyPassiveVerbs = { "DAMAGE", "ARMOR", "SPEED", "HIT", "CRIT", "IMMUNE", "CONVERT", "MUTE", "TAKEN" };

        /// <summary>The enemy's turn starts: its written ONTURN lines.</summary>
        public static void OnTurnStart(Enemy enemy)
        {
            // Its turns this fight (TURN, COOLDOWN, ONCE PER TURN; 2026-11-28).
            RPGGame.Combat.Events.HeroEventHub.OnHeroTurnStart(enemy);
            if (RuleBook.For(enemy).Count == 0)
                return;
            OnEvent(enemy, new CombatEvent(CombatEventType.TurnStarted, enemy) { Target = enemy }, takeHit: false);
        }

        /// <summary>The hero is about to act against the enemy: its written ONENEMYACT lines.</summary>
        public static void OnFoeAct(Enemy enemy)
        {
            if (RuleBook.For(enemy).Count > 0)
                RPGGame.Combat.Events.HeroEventHub.Raise(enemy, "ONENEMYACT");
        }

        /// <summary>
        /// The enemy's written rule lines: its affixes' <c>rules</c>, its prefix's, the room affix's <c>enemyRules</c> and the dungeon identity's <c>enemyRules</c>, in
        /// that order. They live in the enemy's rule book and fire on its swing events, on taking a hit, on hub events and
        /// at fight start, through the same engine as hero rules.
        /// </summary>
        public static List<RuleEntry> Written(Enemy enemy, Environment? room)
        {
            var list = new List<RuleEntry>();
            int i = 0;
            void AddLines(string? text, RuleOwner owner)
            {
                if (string.IsNullOrWhiteSpace(text))
                    return;
                int k = 0;
                foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    var rule = CrossWireRule.Parse(part, owner.Name);
                    if (rule == null)
                    {
                        RPGGame.DebugLogger.WriteCombatDebug("EnemyRules", $"{owner.Name}: rule '{part}' does not parse and is ignored");
                        continue;
                    }
                    list.Add(new RuleEntry(rule, owner, k++));
                }
            }
            foreach (var affix in enemy.Affixes)
                AddLines(affix.Rules, new RuleOwner(RuleOwnerKind.Enemy, affix.Name ?? enemy.Name ?? "enemy", RuleBook.EnemyOrder + i++));
            if (RPGGame.Data.EnemyPrefixLoader.Find(enemy.Prefix) is { } prefix)
                AddLines(prefix.Rules, new RuleOwner(RuleOwnerKind.Enemy, prefix.Name, RuleBook.EnemyOrder + 50));
            if (room?.RoomAffix is { } roomAffix)
                AddLines(roomAffix.EnemyRules, new RuleOwner(RuleOwnerKind.Room, roomAffix.Name ?? "room", RuleBook.RoomOrder));
            if (DungeonContext.Identity(enemy) is { } identity)
                AddLines(identity.EnemyRules, new RuleOwner(RuleOwnerKind.Room, identity.Theme ?? "dungeon", RuleBook.RoomOrder + 1));
            return list;
        }

        /// <summary>
        /// A combat event for an enemy's written rules: its own swing (<paramref name="takeHit"/> false) or a hit it took.
        /// </summary>
        public static void OnEvent(Enemy enemy, CombatEvent evt, bool takeHit)
        {
            if (RuleBook.For(enemy).Count == 0)
                return;
            using var scope = RuleEngine.Scope();
            var card = evt.Action ?? new Action { Name = "enemy" };
            // The card gate reads take-hit as "a hero was hit"; for the enemy, its being hit is the event itself.
            bool Matches(string token) =>
                RPGGame.Combat.Events.TriggerEvents.IsTakeHit(token) == takeHit
                && (takeHit
                    ? evt.Type == CombatEventType.ActionHit && !evt.IsMiss && ReferenceEquals(evt.Target, enemy)
                    : RPGGame.Actions.Conditional.ActionTriggerGate.MatchesConditionToken(token, card, evt));
            RuleEngine.DispatchCombat(enemy, Matches, takeHit, evt);
        }

        /// <summary>The enemy landed a hit on <paramref name="target"/>: its on-hit rules roll their chance and apply.</summary>
        public static bool OnHit(Enemy enemy, Actor target, List<string> messages, Random random)
        {
            var matched = For(enemy).Where(e => e.Rule.When == "ONCONNECT").ToList();
            if (matched.Count == 0 || Mutes.IsEnemyMuted(enemy))
                return false;
            using var scope = RuleEngine.Scope();
            bool any = false;
            foreach (var entry in RuleEngine.InOrder(matched))
            {
                var rule = entry.Rule;
                if (rule.Chance > 0 && !random.Chance(rule.Chance))
                    continue;
                if (!CombatEffectsSimplified.ApplyNamedStatus(target, rule.Store, messages, rule.Amount))
                    continue;
                any = true;
                RuleEngine.Record(enemy, entry, "ActionHit");
            }
            return any;
        }

        /// <summary>Fight start: the enemy's start rules and the room's put their statuses on the enemy (each stack once).</summary>
        public static void OnFightStart(Enemy enemy, Environment? room, List<string> messages)
        {
            // Written ONFIGHTSTART lines (and anything they set off) through the hub.
            RuleBook.Invalidate(enemy);
            RPGGame.Combat.Events.HeroEventHub.Raise(enemy, FightStart);
            var matched = For(enemy, room).Where(e => e.Rule.When == FightStart).ToList();
            if (matched.Count == 0 || Mutes.IsEnemyMuted(enemy))
                return;
            using var scope = RuleEngine.Scope();
            foreach (var entry in RuleEngine.InOrder(matched))
            {
                bool landed = false;
                for (int k = 0; k < RPGGame.Combat.FixedMath.Units(entry.Rule.Amount); k++)
                    landed |= CombatEffectsSimplified.ApplyNamedStatus(enemy, entry.Rule.Store, messages);
                if (landed)
                    RuleEngine.Record(enemy, entry, FightStart);
            }
        }
    }
}
