using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RPGGame.Combat.Events;


namespace RPGGame
{
    /// <summary>
    /// The TEST_Barbarian_v1 rows 2-5 mechanics (2026-12-21) the rule language has no word for. Cards and nodes reach
    /// them through stores (<c>ADD brace 1</c>) and custom effect ids (a node's <c>rankValues</c>):
    /// <list type="bullet">
    /// <item><c>brace</c> (Skull Splitter): until your next turn, armor wear from hits is doubled.</item>
    /// <item><c>bulwark</c> (Iron Will): until your next turn, each of your connects adds armor equal to your STR to
    /// <c>guard</c>, armor that lasts the fight.</item>
    /// <item><c>wear</c> (Reckless Charge): <c>ADD wear n</c> wears n of your armor for the dungeon, like a hit would.</item>
    /// <item><c>edge</c> (Pain Sharpens): a plain fight counter its rules fill and read.</item>
    /// <item><see cref="MissRerollEffectId"/> (Grit Teeth): on a miss, roll a d20; under max HP × rank % it keeps the
    /// combo, costs 1% max HP (at least 1) and you roll again for the same card. Once per action.</item>
    /// <item><see cref="BareFeastEffectId"/> (Bare Hide): with your armor at 0 or below, a kill heals rank % of the
    /// foe's max HP.</item>
    /// <item><see cref="ShredEffectId"/> (Sunder): each connect takes rank armor off the foe for its next 3 turns;
    /// connects stack, and the foe's armor can go below 0.</item>
    /// <item>Frenzy (<see cref="ArmedSwings"/>): an armed swing that rolls a plain HIT lands, keeps the combo and rolls
    /// again for the same card.</item>
    /// </list>
    /// A re-roll is a free action (<see cref="CombatTurnHandlerSimplified"/>) on the same strip slot.
    /// </summary>
    public static class BarbarianKit
    {
        public const string Brace = "brace", Bulwark = "bulwark", Guard = "guard", Edge = "edge", Wear = "wear";
        public const string MissRerollEffectId = "miss_reroll", BareFeastEffectId = "bare_feast", ShredEffectId = "connect_shred";

        /// <summary>Plain fight counters (cleared at fight start; brace and bulwark also at your turn start).</summary>
        public static readonly (string Id, string Label)[] FightCounters =
            { (Brace, "Brace"), (Bulwark, "Bulwark"), (Guard, "Guard armor"), (Edge, "Edge") };

        /// <summary>Turns a Sunder stack lasts (the foe's own turns).</summary>
        public const int ShredTurns = 3;

        private sealed class RerollState
        {
            public bool Pending;
            public bool InReroll;
        }

        private sealed class Shred
        {
            public int Amount;
            public int TurnsLeft;
        }

        private static readonly ConditionalWeakTable<Character, RerollState> _reroll = new();
        private static readonly ConditionalWeakTable<Actor, List<Shred>> _shred = new();

        // ------------------------------------------------------------------ stores

        /// <summary>The <c>wear</c> store: your dungeon armor wear (adds cap at the armor you have, as hits do).</summary>
        internal static StoreDef WearStore() =>
            new(Wear, "Armor wear", StoreKind.Resource, StoreScope.Dungeon,
                read: a => a is Character c ? c.ArmorWear : 0,
                add: (a, n) =>
                {
                    if (a is not Character c)
                        return 0;
                    int loss = Math.Min(n, Math.Max(0, c.GetMaxArmor()));
                    c.ArmorWear += loss;
                    return loss;
                });

        // ------------------------------------------------------------------ turns

        /// <summary>Start of the hero's real turn (not a free action): brace and bulwark end, a stale re-roll is dropped.</summary>
        public static void OnHeroTurnStart(Character hero)
        {
            if (hero is Enemy)
                return;
            Stores.SpendAll(hero, Brace);
            Stores.SpendAll(hero, Bulwark);
            ClearReroll(hero);
        }

        /// <summary>Start of an enemy's turn: its Sunder stacks count down.</summary>
        public static void OnEnemyTurnStart(Actor enemy)
        {
            if (!_shred.TryGetValue(enemy, out var list))
                return;
            for (int i = list.Count - 1; i >= 0; i--)
                if (--list[i].TurnsLeft <= 0)
                    list.RemoveAt(i);
        }

        // ------------------------------------------------------------------ armor

        /// <summary>× on armor wear while the defender is braced.</summary>
        public static int WearMultiplier(Character defender) => Stores.Get(defender, Brace) > 0 ? 2 : 1;

        /// <summary>Armor gained this fight (Iron Will).</summary>
        public static int GuardArmor(Character c) => c is Enemy ? 0 : Stores.Get(c, Guard);

        /// <summary>Armor Sunder stacks take off <paramref name="actor"/>.</summary>
        public static int ShredArmor(Actor actor)
        {
            if (!_shred.TryGetValue(actor, out var list))
                return 0;
            int sum = 0;
            foreach (var s in list)
                sum += s.Amount;
            return sum;
        }

        // ------------------------------------------------------------------ swings

        /// <summary>
        /// After the hero's roll resolves (outer swings only): Frenzy turns a plain HIT (or a HIT-band roll that would end the
        /// chain) into a hit that keeps the combo; Grit Teeth may save a miss. Either queues a re-roll.
        /// </summary>
        internal static void AfterRoll(Character hero, ActionExecutionResult result, List<string> messages)
        {
            if (hero is Enemy || result.SelectedAction == null || IsRerollSwing(hero))
                return;
            bool plainHit = result.Hit && !result.SelectedAction.IsComboAction;
            bool chainBreak = !result.Hit && result.WasMidChain && !result.IsCriticalMiss;
            if ((plainHit || chainBreak) && ArmedSwings.IsArmed(hero, ArmedSwings.Frenzy))
            {
                result.Hit = true;
                result.KeepChain = true;
                QueueReroll(hero);
                messages.Add($"{hero.Name}'s frenzy keeps the combo going and rolls again!");
                return;
            }
            if (!result.Hit && TryMissReroll(hero, messages))
            {
                result.KeepChain = true;
                QueueReroll(hero);
            }
        }

        /// <summary>Grit Teeth: d20 under max HP × rank %; pays 1% max HP (at least 1, never the last).</summary>
        private static bool TryMissReroll(Character hero, List<string> messages)
        {
            double pct = SkillRanks.RankValue(hero, MissRerollEffectId);
            if (pct <= 0)
                return false;
            int target = RPGGame.Combat.FixedMath.PctOf(hero.GetEffectiveMaxHealth(), pct);
            int roll = Dice.Roll(1, 20);
            if (roll >= target)
                return false;
            int cost = Math.Max(1, RPGGame.Combat.FixedMath.PctOf(hero.GetEffectiveMaxHealth(), 1));
            int paid = Math.Min(cost, hero.CurrentHealth - 1);
            if (paid > 0)
            {
                hero.TakeDamage(paid);
                HeroEventHub.OnSelfCost(hero, "hp");
            }
            messages.Add($"{hero.Name} grits their teeth (rolled {roll}, needed under {target}): the combo holds and they roll again, losing {Math.Max(0, paid)} HP.");
            return true;
        }

        /// <summary>After a swing's outcome: Iron Will armor and Sunder on a connect, Bare Hide heal on a kill.</summary>
        internal static void AfterOutcome(Character hero, Actor? target, bool connected, bool targetWasAlive, List<string> messages)
        {
            if (hero is Enemy || !connected)
                return;
            if (Stores.Get(hero, Bulwark) > 0)
            {
                int str = Math.Max(0, hero.GetEffectiveStrength());
                if (str > 0 && Stores.Add(hero, Guard, str) > 0)
                    messages.Add($"{hero.Name} braces behind the blow: +{str} armor for the fight.");
            }
            int shred = (int)Math.Round(SkillRanks.RankValue(hero, ShredEffectId));
            if (shred > 0 && target is Character foe && foe.IsAlive)
            {
                _shred.GetOrCreateValue(foe).Add(new Shred { Amount = shred, TurnsLeft = ShredTurns });
                messages.Add($"{foe.Name}'s armor is sundered by {shred} ({ShredArmor(foe)} in all).");
            }
            double feastPct = SkillRanks.RankValue(hero, BareFeastEffectId);
            if (feastPct > 0 && targetWasAlive && target is Character dead && !dead.IsAlive && hero.IsAlive
                && hero.GetMaxArmor() <= 0)
            {
                int heal = RPGGame.Combat.FixedMath.PctOf(dead.GetEffectiveMaxHealth(), feastPct);
                int before = hero.CurrentHealth;
                if (heal > 0)
                    hero.Heal(heal);
                int healed = hero.CurrentHealth - before;
                if (healed > 0)
                    messages.Add($"{hero.Name} feasts bare-hided on the kill and heals {healed} HP.");
            }
        }

        // ------------------------------------------------------------------ re-rolls

        private static void QueueReroll(Character hero) => _reroll.GetOrCreateValue(hero).Pending = true;

        /// <summary>True while a re-roll waits to be played (the arming of the swing that earned it is kept for it).</summary>
        public static bool HasPendingReroll(Character hero) => _reroll.TryGetValue(hero, out var s) && s.Pending;

        /// <summary>True during a re-roll swing (it cannot earn another, and spends no Frenzy / Reap / Cull charge).</summary>
        public static bool IsRerollSwing(Character hero) => _reroll.TryGetValue(hero, out var s) && s.InReroll;

        /// <summary>Takes the pending re-roll; the swing that follows is a re-roll until <see cref="EndRerollSwing"/>.</summary>
        public static bool TakeReroll(Actor actor)
        {
            if (actor is not Character hero || hero is Enemy || !_reroll.TryGetValue(hero, out var s) || !s.Pending)
                return false;
            s.Pending = false;
            s.InReroll = true;
            return true;
        }

        public static void EndRerollSwing(Actor actor)
        {
            if (actor is Character hero && _reroll.TryGetValue(hero, out var s))
                s.InReroll = false;
        }

        public static void ClearReroll(Actor actor)
        {
            if (actor is Character hero)
                _reroll.Remove(hero);
        }
    }
}
