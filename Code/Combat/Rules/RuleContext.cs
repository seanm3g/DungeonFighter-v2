using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// The event resolving now (2026-11-28): its amount (damage, HP healed, units), whether it is damage you dealt
    /// (<c>dealt</c>), took (<c>taken</c>) or healed (<c>healed</c>), and the hit number on ONEACHHIT. Rule keys AMOUNT,
    /// DEALT, TAKEN, AMOUNTPCT and HIT read it. Hub events and combat-pipeline events carry one; a direct evaluation
    /// (passive reads, previews) has none and reads the <see cref="RuleContext.Event"/> instead.
    /// </summary>
    public sealed record RuleEventInfo(int Amount, string? Dir, int Hit);

    /// <summary>
    /// What a rule is evaluated or fired with (2026-12-03, CrossWires breakup step 2; replaces the per-thread
    /// "firing owner", "card owner key" and "event context" statics): the holder, the target, the owner of the rule being
    /// fired (AMPLIFY SELF, CHARGE, the CHARGES key and AMPLIFY on its lines read it), the card whose rules are firing
    /// (cards are not in the rule book; their key wins over the owner's), the combat event and its amount, the swing, and
    /// the event info. Passed down the fire / condition / PER / amplify chain by value.
    /// </summary>
    public readonly record struct RuleContext
    {
        public RuleContext(Character hero) => Hero = hero;

        public Character Hero { get; init; }
        public Actor? Target { get; init; }
        /// <summary>Owner of the rule being fired or evaluated (null outside a fire).</summary>
        public RuleOwner? Owner { get; init; }
        /// <summary><c>CARD:name</c> while a card's own rules fire.</summary>
        public string? CardKey { get; init; }
        /// <summary>The firing rule's identity (<see cref="CrossWires.RuleId(RuleOwner, int)"/>; its THEN line adds
        /// <c>&gt;then</c>): the key its gate counters use.</summary>
        public string? RuleId { get; init; }
        public CombatEvent? Event { get; init; }
        /// <summary>The event amount the fire was raised with (SPENT; AMOUNT when there is no <see cref="Info"/>).</summary>
        public int EventAmount { get; init; }
        /// <summary>The swing, for ACTION / TAG / CLASS / SLOT reads.</summary>
        public Action? Action { get; init; }
        public RuleEventInfo? Info { get; init; }

        /// <summary>The key CHARGE / AMPLIFY SELF / CHARGES use: the firing card's, else the owner's.</summary>
        public string? OwnerKey => CardKey ?? CrossWires.OwnerKey(Owner);

        /// <summary>A plain evaluation with no owner, card or event info (previews, passive reads, tests).</summary>
        public static RuleContext Of(Character hero, Actor? target, int eventAmount = 0, CombatEvent? evt = null, Action? action = null) =>
            new(hero) { Target = target, EventAmount = eventAmount, Event = evt, Action = action };
    }
}
