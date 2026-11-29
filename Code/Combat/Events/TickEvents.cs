using System;

namespace RPGGame.Combat.Events
{
    /// <summary>
    /// Damage-over-time ticks (2026-11-29, Documentation/RULE_WIRING.md):
    /// <list type="bullet">
    /// <item><c>ONTICK[:status]</c>: a poison, burn, acid or bleed on your foe ticks (DEALT / AMOUNT = the tick's damage).</item>
    /// <item><c>ONTICKTAKEN[:status]</c>: one on you ticks (TAKEN / AMOUNT = the tick's damage).</item>
    /// </list>
    /// Each tick resolves as its own chain. Ticks also go through the holder's passive TAKEN lines (<see cref="Scale"/>).
    /// </summary>
    public static class TickEvents
    {
        public const string Tick = "ONTICK";
        public const string TickTaken = "ONTICKTAKEN";

        /// <summary>A tick's damage after the holder's passive TAKEN lines (read against its foe).</summary>
        public static int Scale(Actor holder, int damage) =>
            damage > 0 && holder is Character c ? CrossWires.ScaleTaken(c, HeroEventHub.CurrentTarget(c), damage) : damage;

        /// <summary><paramref name="status"/> ticked on <paramref name="holder"/> for <paramref name="damage"/>.</summary>
        public static void Ticked(Actor holder, string status, int damage)
        {
            if (damage <= 0 || holder is not Character held)
                return;
            if (StateEvents.Listens(held, TickTaken))
                HeroEventHub.Raise(held, TickTaken, status, damage, isolated: true);
            if (HeroEventHub.CurrentTarget(held) is Character foe && !ReferenceEquals(foe, held) && foe.CurrentHealth > 0
                && StateEvents.Listens(foe, Tick))
                HeroEventHub.Raise(foe, Tick, status, damage, isolated: true);
        }
    }
}
