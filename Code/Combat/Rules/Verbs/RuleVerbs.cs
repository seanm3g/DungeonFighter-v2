using System;
using System.Collections.Generic;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// When an owned rule's handler runs in the fire pipeline (<see cref="RuleVerbs.Fire"/>): before the amount is read
    /// (<see cref="Raw"/>: the verb reads its written number or does its own scaling), once the amount is PER-, crit- and
    /// AMPLIFY-scaled (<see cref="Amount"/>), or once that amount is rounded to whole units (<see cref="Units"/>). Card
    /// lines read their amount up front (<see cref="RuleVerbs.FireCard"/>), so the stage only matters for owned rules.
    /// </summary>
    internal enum VerbStage
    {
        Raw,
        Amount,
        Units
    }

    /// <summary>One verb's handler and the stage it runs at.</summary>
    internal sealed record RuleVerb(VerbStage Stage, Func<VerbCall, bool> Handle);

    /// <summary>
    /// One rule taking effect: who holds it, the rule, its target, the event, and the amounts the pipeline worked out.
    /// Owned rules (items, sets, skills, rooms, dungeons, enemies' written lines) fill <see cref="Written"/>,
    /// <see cref="Amount"/> and <see cref="Units"/> as their stage is reached; card lines (<see cref="IsCard"/>) carry
    /// <see cref="Per"/> (PER × AMPLIFY on the card) and the card's log instead.
    /// </summary>
    internal sealed class VerbCall
    {
        /// <summary>The rule's holder (a card line can belong to a non-character actor, the environment).</summary>
        public required Actor Holder;
        /// <summary><see cref="Holder"/> as a character, or null.</summary>
        public Character? Hero;
        /// <summary>The context the rule fires with (owner, card key, event, info). Default when the holder is not a character.</summary>
        public RuleContext Ctx;
        public required CrossWireRule Rule;
        public Actor? Target;
        public CombatEvent? Event;
        /// <summary>The swing the event belongs to: the event's action for owned rules, the card itself for card lines.</summary>
        public Action? Swing;
        /// <summary>The card whose line this is (null for owned rules).</summary>
        public Action? Card;
        /// <summary>The event amount the fire was raised with.</summary>
        public int EventAmount;
        /// <summary>Owned rules: the event is a foe's hit on the holder.</summary>
        public bool TakeHit;
        /// <summary>The written number (no rank scaling): SPEND, NEXTROLL, RANK, AMPLIFY, CHARGE, CRITFACE read it.</summary>
        public double Written;
        /// <summary>Owned rules, <see cref="VerbStage.Amount"/> on: amount × PER × crit × AMPLIFY.</summary>
        public double Amount;
        /// <summary>Owned rules, <see cref="VerbStage.Units"/>: the amount as whole units (or n% of the event amount).</summary>
        public int Units;
        /// <summary>Card lines: PER × AMPLIFY on the card (1 = none).</summary>
        public double Per = 1.0;
        /// <summary>Card lines: the swing's log (owned rules have none).</summary>
        public List<string>? Messages;
        public RuleEventInfo? Info;

        /// <summary>A card's own line (card semantics where they differ; see each handler).</summary>
        public bool IsCard => Card != null;
    }

    /// <summary>
    /// The rule verbs (2026-12-03, CrossWires breakup step 3): one handler per verb, shared by items, sets, skills, rooms,
    /// dungeons, enemies and cards. The fire pipelines (<c>RuleVerbs.Pipeline.cs</c>) run the shared pre-steps, then look
    /// the verb up here. Handlers are grouped by family:
    /// <list type="bullet">
    /// <item><c>RuleVerbs.Engine.cs</c>: rule-engine and strip verbs (NEXTROLL, RANK, AMPLIFY, CHARGE, STRIP, RETRIGGER,
    /// CRITFACE, MUTE, REWRITE, SHUFFLE, NEXTROOM, SKIPROOM)</item>
    /// <item><c>RuleVerbs.Stores.cs</c>: stores and statuses (ADD, APPLY, SPEND, PURGE, STEAL, PASS, IMMUNE, PAY, CLEANSE)</item>
    /// <item><c>RuleVerbs.Combat.cs</c>: HP and payouts (HEAL, REFLECT, DAMAGE, CASH, DETONATE, RELEASE)</item>
    /// <item><c>RuleVerbs.Grants.cs</c>: timed bonuses (NEXT, BUFF, SWING, the enemy grant)</item>
    /// </list>
    /// Where a card line behaves differently from an owned rule (card amounts, the card's log, SWING being card-only,
    /// GRANT re-entering the owned pipeline), the handler branches on <see cref="VerbCall.IsCard"/>.
    /// </summary>
    public static partial class RuleVerbs
    {
        private static readonly Dictionary<string, RuleVerb> _verbs = new(StringComparer.Ordinal)
        {
            // Engine and strip verbs
            ["NEXTROLL"] = new(VerbStage.Raw, NextRoll),
            ["RANK"] = new(VerbStage.Raw, Rank),
            ["AMPLIFY"] = new(VerbStage.Raw, AmplifyVerb),
            ["CHARGE"] = new(VerbStage.Raw, Charge),
            ["STRIP"] = new(VerbStage.Raw, StripVerb),
            ["RETRIGGER"] = new(VerbStage.Raw, RetriggerVerb),
            ["CRITFACE"] = new(VerbStage.Raw, CritFaceVerb),
            ["MUTE"] = new(VerbStage.Raw, Mute),
            ["REWRITE"] = new(VerbStage.Raw, Meta),
            ["SHUFFLE"] = new(VerbStage.Raw, Meta),
            ["NEXTROOM"] = new(VerbStage.Raw, Meta),
            ["SKIPROOM"] = new(VerbStage.Raw, Meta),
            // Stores and statuses
            ["IMMUNE"] = new(VerbStage.Raw, SelfVerb),
            ["PAY"] = new(VerbStage.Raw, SelfVerb),
            ["CLEANSE"] = new(VerbStage.Raw, SelfVerb),
            ["SPEND"] = new(VerbStage.Raw, Spend),
            ["PURGE"] = new(VerbStage.Raw, Move),
            ["STEAL"] = new(VerbStage.Raw, Move),
            ["PASS"] = new(VerbStage.Raw, Move),
            ["ADD"] = new(VerbStage.Units, Add),
            ["APPLY"] = new(VerbStage.Units, Apply),
            // HP and payouts
            ["CASH"] = new(VerbStage.Raw, Cash),
            ["DETONATE"] = new(VerbStage.Raw, Cash),
            ["RELEASE"] = new(VerbStage.Raw, Release),
            ["HEAL"] = new(VerbStage.Amount, Heal),
            ["REFLECT"] = new(VerbStage.Amount, Reflect),
            ["DAMAGE"] = new(VerbStage.Amount, Damage),
            ["BLOCK"] = new(VerbStage.Amount, Block),
            // Timed bonuses
            ["SWING"] = new(VerbStage.Raw, SwingVerb),
            ["NEXT"] = new(VerbStage.Amount, Next),
            ["BUFF"] = new(VerbStage.Amount, Buff),
        };

        /// <summary>An enemy's own SWING / NEXT / BUFF line (owned rules only): lands on its next swing or the fight
        /// (<see cref="EnemyBonuses"/>), in place of the hero handlers.</summary>
        private static readonly RuleVerb EnemyGrantVerb = new(VerbStage.Raw, EnemyGrant);

        /// <summary>The handler for <paramref name="verb"/>, or null (passive-only verbs, COUNTAS).</summary>
        internal static RuleVerb? Find(string verb) => _verbs.TryGetValue(verb, out var v) ? v : null;

        /// <summary>Verbs with a triggered handler.</summary>
        public static IReadOnlyCollection<string> Verbs => _verbs.Keys;
    }
}
