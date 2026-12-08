using System;
using System.Collections.Generic;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// Statuses added 2026-11-16 (Documentation/SYNERGY_PASS_2026-11-16.md): each one hooks a place combat already reads,
    /// so every store-reading verb (APPLY, CASH, SCALE, DETONATE) and rule (TARGET brittle, PER TARGET stagger) works on them.
    /// <list type="bullet">
    /// <item><b>Brittle</b> (on a foe): the next critical hit against it deals +<see cref="CombatConfig.StatusBrittleCritDamagePerStack"/>
    /// per stack, then Brittle is spent. Lasts <see cref="Stores.DefaultStatusTurns"/> of its turns.</item>
    /// <item><b>Stagger</b> (on a foe): its next action takes +<see cref="CombatConfig.StatusStaggerLengthPerStack"/> longer per stack
    /// (it acts later), then Stagger is spent.</item>
    /// <item><b>Haste</b> (on yourself): your actions take less time, <see cref="CombatConfig.StatusHasteSpeedPerStack"/> faster per
    /// stack; one stack falls off after each of your actions.</item>
    /// <item><b>Rattle</b> (on a foe): −1 to its rolls per stack for its next attack (the roll penalty status).</item>
    /// <item><b>Mark</b> (existing, now enforced): the next hit that lands on the target is a critical.</item>
    /// </list>
    /// </summary>
    public static class TempoStatuses
    {
        private static CombatConfig Cfg => GameConfiguration.Instance.Combat;

        public static int MaxStacks => Math.Max(1, Cfg.StatusExtraMaxStacks);

        public static int Brittle(Actor? a) => a != null && a.BrittleTurns > 0 ? a.BrittleStacks : 0;
        public static int Haste(Actor? a) => a != null && a.HasteStacks > 0 ? a.HasteStacks : 0;
        public static int Stagger(Actor? a) => a?.StaggerStacks ?? 0;
        public static int Rattle(Actor? a) => a != null && a.RollPenaltyTurns > 0 ? Math.Max(0, a.RollPenalty) : 0;

        public static int AddBrittle(Actor a, int n)
        {
            int before = a.BrittleStacks;
            a.BrittleStacks = Math.Min(MaxStacks, (a.BrittleTurns > 0 ? a.BrittleStacks : 0) + n);
            a.BrittleTurns = Math.Max(a.BrittleTurns, Stores.DefaultStatusTurns);
            return Math.Max(0, a.BrittleStacks - (a.BrittleTurns > 0 ? before : 0));
        }

        public static int AddStagger(Actor a, int n)
        {
            int before = a.StaggerStacks;
            a.StaggerStacks = Math.Min(MaxStacks, a.StaggerStacks + n);
            return a.StaggerStacks - before;
        }

        public static int AddHaste(Actor a, int n)
        {
            int before = a.HasteStacks;
            a.HasteStacks = Math.Min(MaxStacks, a.HasteStacks + n);
            return a.HasteStacks - before;
        }

        public static int AddRattle(Actor a, int n)
        {
            int current = Rattle(a);
            int next = Math.Min(MaxStacks, current + n);
            a.ApplyRollPenalty(next, Math.Max(1, a.RollPenaltyTurns));
            return next - current;
        }

        /// <summary>Spends up to <paramref name="max"/> of a stack status; returns how much was spent.</summary>
        public static int Spend(Actor a, string id, int max)
        {
            switch (id)
            {
                case "brittle":
                {
                    int n = Math.Min(max, Brittle(a));
                    a.BrittleStacks -= n;
                    if (a.BrittleStacks <= 0) { a.BrittleStacks = 0; a.BrittleTurns = 0; }
                    return n;
                }
                case "stagger":
                {
                    int n = Math.Min(max, a.StaggerStacks);
                    a.StaggerStacks -= n;
                    return n;
                }
                case "haste":
                {
                    int n = Math.Min(max, a.HasteStacks);
                    a.HasteStacks -= n;
                    return n;
                }
                case "rattle":
                {
                    int have = Rattle(a);
                    int n = Math.Min(max, have);
                    if (n >= have) { a.RollPenalty = 0; a.RollPenaltyTurns = 0; }
                    else a.RollPenalty = have - n;
                    return n;
                }
            }
            return 0;
        }

        // ------------------------------------------------------------------ combat hooks

        /// <summary>
        /// Before the roll: a marked target takes a critical from the next hit that lands (the attacker's crit threshold
        /// drops to 1 for this swing; the damage path reads the same threshold).
        /// </summary>
        public static void BeforeRoll(Actor source, Actor? target, Combat.ThresholdManager thresholds)
        {
            if (target == null || ReferenceEquals(source, target) || !target.IsMarked || target.MarkTurns <= 0)
                return;
            thresholds.SetCriticalHitThreshold(source, 1);
        }

        /// <summary>
        /// After hit / crit are known: Mark is spent by a landed hit; Brittle is spent by a critical, paying its damage bonus on
        /// this swing (a consumed DAMAGE_MOD, read by the damage calculation that follows).
        /// </summary>
        public static void AfterRoll(Actor source, Actor? target, bool hit, bool critical)
        {
            if (target == null || ReferenceEquals(source, target) || !hit)
                return;
            if (target.IsMarked && target.MarkTurns > 0)
            {
                target.IsMarked = false;
                target.MarkTurns = 0;
            }
            int brittle = Brittle(target);
            if (critical && brittle > 0 && source is Character attacker)
            {
                attacker.Effects.AccumulateConsumedModifierBonuses(new List<ActionAttackBonusItem>
                {
                    new() { Type = "DAMAGE_MOD", Value = brittle * Cfg.StatusBrittleCritDamagePerStack * 100.0 }
                });
                target.BrittleStacks = 0;
                target.BrittleTurns = 0;
            }
        }

        /// <summary>One action's time with Stagger (spent here) and Haste applied.</summary>
        public static double AdjustDuration(Actor entity, double duration) =>
            RPGGame.Combat.FixedMath.TicksToSeconds(AdjustTicks(entity, RPGGame.Combat.FixedMath.ToTicks(duration)));

        /// <summary>
        /// Stagger and Haste on a swing in ticks: × (10,000 + stagger stacks × bp) ÷ (10,000 + haste stacks × bp), each
        /// floored. Spends Stagger and one Haste stack.
        /// </summary>
        public static long AdjustTicks(Actor entity, long ticks)
        {
            int stagger = entity.StaggerStacks;
            if (stagger > 0)
            {
                ticks = RPGGame.Combat.FixedMath.ApplyBp(ticks,
                    RPGGame.Combat.FixedMath.One + stagger * RPGGame.Combat.FixedMath.ToBp(Math.Max(0, Cfg.StatusStaggerLengthPerStack)));
                entity.StaggerStacks = 0;
            }
            int haste = Haste(entity);
            if (haste > 0)
            {
                long divisor = RPGGame.Combat.FixedMath.One + haste * RPGGame.Combat.FixedMath.ToBp(Math.Max(0, Cfg.StatusHasteSpeedPerStack));
                ticks = RPGGame.Combat.FixedMath.FloorDiv(ticks * RPGGame.Combat.FixedMath.One, divisor);
                // One stack falls off per own action, once it has sped this one up (2026-11-29: it used to fall off at the
                // end of the swing, before the swing's duration was priced, so a single stack never did anything).
                entity.HasteStacks--;
            }
            return ticks;
        }

        /// <summary>After the holder acts. Haste now falls off where it is used (<see cref="AdjustDuration"/>).</summary>
        public static void AfterOwnAction(Actor actor)
        {
        }
    }
}
