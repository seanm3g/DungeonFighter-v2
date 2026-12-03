using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using RPGGame.Actions.Conditional;
using RPGGame.Actions.RollModification;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Action-owned rules (one rule engine, step 4, 2026-11-19): an action card's trigger bundles
    /// (<see cref="ActionTriggerBundle"/>, still the data / sheet format) converted to rules once per action, and their
    /// dispatch. A card's rules fire only on its own swing: they match with the card's own event check
    /// (<see cref="ActionTriggerGate"/>, card trigger filters included), resolve through <see cref="RuleEngine"/> (gains
    /// first, written order, logged with the card as owner) and work for heroes and enemies alike.
    /// <list type="bullet">
    /// <item><c>SWING DAMAGE|SPEED|AMP n% [PER SELF MISSINGHP]</c>: this swing (resolves before damage)</item>
    /// <item><c>STRIP op[:arg] [n]</c>, <c>RETRIGGER next|opener|finisher|slot:n</c>: the strip vocabulary</item>
    /// <item><c>NEXTROLL n</c>, <c>CRITFACE n</c> (crit on faces n+ this fight), <c>ADD salvage n</c></item>
    /// <item><c>HEAL n HP</c> (the card's heal amount), <c>APPLY status [n]</c> (the card's status settings; n overrides a
    /// DoT's size)</item>
    /// </list>
    /// </summary>
    public static class ActionRules
    {
        private sealed class Holder
        {
            public object? For;
            public string Verb = "";
            public string Written = "";
            public IReadOnlyList<CrossWireRule> Rules = Array.Empty<CrossWireRule>();
        }

        private sealed class WrittenHolder
        {
            public string Text = "";
            public IReadOnlyList<CrossWireRule> Rules = Array.Empty<CrossWireRule>();
        }

        private static readonly ConditionalWeakTable<Action, WrittenHolder> _written = new();

        /// <summary>
        /// The card's written rules (its <c>rules</c> field, <c>;</c>-separated, 2026-11-24). Only that field: no bundle or
        /// verb-column conversion, so <see cref="VerbPresets.GetSpec"/> can read the card's CASH / DETONATE / RELEASE rule
        /// from here without coming back through <see cref="For"/>. Unparseable rules are logged and skipped.
        /// </summary>
        public static IReadOnlyList<CrossWireRule> Written(Action? action)
        {
            string text = action?.Rules ?? "";
            if (action == null || text.Trim().Length == 0)
                return Array.Empty<CrossWireRule>();
            var holder = _written.GetOrCreateValue(action);
            if (holder.Text != text)
            {
                holder.Rules = ParseWritten(text, action.Name);
                holder.Text = text;
            }
            return holder.Rules;
        }

        private static readonly Dictionary<string, IReadOnlyList<CrossWireRule>> _parsedWritten = new(StringComparer.Ordinal);

        /// <summary>A card's <c>rules</c> text parsed (cached per text + card), for readers that hold loader data.</summary>
        public static IReadOnlyList<CrossWireRule> ParseWritten(string? text, string? source)
        {
            if (string.IsNullOrWhiteSpace(text))
                return Array.Empty<CrossWireRule>();
            string key = (source ?? "") + "|" + text;
            lock (_parsedWritten)
            {
                if (_parsedWritten.TryGetValue(key, out var cached))
                    return cached;
            }
            var list = new List<CrossWireRule>();
            foreach (string part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                string line = WithDefaultEvent(part, out bool bare);
                if (CrossWireRule.Parse(line, source ?? "action") is { } rule)
                {
                    rule.Bare = bare;
                    list.Add(rule);
                }
                else
                    RPGGame.DebugLogger.WriteCombatDebug("ActionRules", $"{source}: rule '{part}' does not parse and is ignored");
            }
            lock (_parsedWritten)
                _parsedWritten[key] = list;
            return list;
        }

        /// <summary>
        /// Bare card lines (2026-11-27): a card line with no event means "when this card lands". <c>-> APPLY stagger 1</c>,
        /// <c>IF SLOTSLEFT=0 -> ...</c>, <c>ONCE -> ...</c>, <c>CHANCE 50% -> ...</c> and <c>EVERY 2 -> ...</c> read as
        /// ONCONNECT. Card rules only; item and skill rules keep naming their event.
        /// </summary>
        public static string WithDefaultEvent(string part, out bool bare)
        {
            string t = part.Trim();
            string first = t.StartsWith("->", StringComparison.Ordinal) ? "->"
                : t.Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.ToUpperInvariant() ?? "";
            bare = first is "->" or "IF" or "ONCE" or "CHANCE" or "EVERY";
            return bare ? "ONCONNECT " + t : t;
        }

        private static readonly ConditionalWeakTable<Action, Holder> _cache = new();
        private static readonly EffectHandlerRegistry EffectRegistry = new();

        /// <summary>A card status flag (pierce, confuse, disrupt, ...) a card line can APPLY through its status columns.</summary>
        public static bool IsCardStatus(string? id) => id != null && StatusIds.Contains(id);

        private static readonly HashSet<string> StatusIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "weaken", "slow", "vulnerability", "harden", "focus", "confuse", "confusion",
            "stat_drain", "statdrain", "fortify", "pierce", "disrupt", "expose", "silence",
            "bleed", "poison", "burn", "acid", "stun", "mark", "hpregen", "armorbreak",
            "absorb", "temporaryhp"
        };

        /// <summary>The card's rules, converted from its trigger bundles (cached until the bundle list changes).</summary>
        public static IReadOnlyList<CrossWireRule> For(Action? action)
        {
            var bundles = action?.Triggers?.Bundles;
            string verb = action?.Verb ?? "";
            string written = action?.Rules ?? "";
            if (action == null || ((bundles == null || bundles.Count == 0) && verb.Length == 0 && written.Trim().Length == 0))
                return Array.Empty<CrossWireRule>();
            var holder = _cache.GetOrCreateValue(action);
            object key = (object?)bundles ?? verb;
            if (!ReferenceEquals(holder.For, key) || holder.Verb != verb || holder.Written != written)
            {
                var list = new List<CrossWireRule>();
                foreach (var bundle in bundles ?? new List<ActionTriggerBundle>())
                    if (bundle != null && bundle.IsEnabled)
                        list.AddRange(Convert(action, bundle));
                if (FromVerb(action) is { } verbRule)
                    list.Add(verbRule);
                list.AddRange(Written(action));
                holder.Rules = list;
                holder.For = key;
                holder.Verb = verb;
                holder.Written = written;
                foreach (string raw in Unsupported(action))
                    RPGGame.DebugLogger.WriteCombatDebug("ActionRules",
                        $"{action.Name}: trigger mechanic '{raw}' has no rule form and is ignored");
            }
            return holder.Rules;
        }

        /// <summary>Converts one bundle; mechanics with no rule form yield nothing (<see cref="Unsupported"/> names them).</summary>
        public static IEnumerable<CrossWireRule> Convert(Action action, ActionTriggerBundle bundle)
        {
            string when = WhenOf(bundle);
            string source = action.Name ?? "action";
            int count = ParsePositive(bundle.Count, 1);
            bool fight = CadenceKeywords.IsFight(CadenceKeywords.Normalize(bundle.Scope));
            foreach (string raw in bundle.ParseMechanicIds())
            {
                string id = ActionMechanicsRegistry.NormalizeMechanicId(raw);
                string? arg = null;
                int colon = (raw ?? "").IndexOf(':');
                if (colon > 0)
                {
                    id = ActionMechanicsRegistry.NormalizeMechanicId(raw!.Substring(0, colon));
                    arg = raw.Substring(colon + 1).Trim();
                }
                CrossWireRule Make(string verb, string store, double amount, string text, bool pct = false, RulePer? per = null,
                    bool flat = false) => new()
                {
                    When = when, Verb = verb, Store = store, Amount = amount, Percent = pct, Per = per, Flat = flat,
                    Scope = fight ? "fight" : "", Source = source, Text = $"{when} -> {text}"
                };

                if (id is "hero_action_damage" or "hero_action_speed" or "hero_action_amp")
                {
                    string stat = id.Substring("hero_action_".Length).ToUpperInvariant();
                    double v = bundle.Value ?? 0;
                    if (v == 0)
                        continue;
                    string scale = ScaleKey(bundle.ScaleFrom);
                    RulePer? per = scale.Length > 0 ? new RulePer { Kind = "self", Arg = scale } : null;
                    yield return Make("SWING", stat, v, $"SWING {stat} {v:0.##}%" + (per != null ? $" PER SELF {scale}" : ""), pct: true, per: per);
                }
                else if (StripMutationApplier.IsStripMechanic(id))
                {
                    string op = arg != null ? $"{id}:{arg}" : id;
                    yield return Make("STRIP", op, count, $"STRIP {op} {count}");
                }
                else if (RetriggerScheduler.IsRetriggerMechanic(id))
                {
                    string op = arg != null ? $"{id}:{arg}" : id;
                    yield return Make("RETRIGGER", op, count, $"RETRIGGER {op}");
                }
                else if (id == "replace_next_roll")
                {
                    int face = ParseFace(arg, bundle.Value, 1, 20) ?? 20;
                    yield return Make("NEXTROLL", "", face, $"NEXTROLL {face}");
                }
                else if (id == "crit_face_min")
                {
                    int face = ParseFace(arg, bundle.Value, 2, 20) ?? (action.RollMods.CriticalHitThresholdOverride > 0
                        ? action.RollMods.CriticalHitThresholdOverride
                        : 19);
                    yield return Make("CRITFACE", "", face, $"CRITFACE {face}");
                }
                else if (id == "salvage_miss")
                {
                    int charges = int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a) && a > 0
                        ? a
                        : bundle.Value is > 0 ? Math.Max(1, (int)Math.Round(bundle.Value.Value)) : count;
                    yield return Make("ADD", "salvage", charges, $"ADD salvage {charges}");
                }
                else if (id == "heal")
                {
                    yield return Make("HEAL", "", bundle.Value ?? 0, "HEAL (card) HP", flat: true);
                }
                else if (StatusIds.Contains(id))
                {
                    var status = Make("APPLY", id, bundle.Value ?? 0,
                        bundle.Value is > 0 ? $"APPLY {id} {bundle.Value.Value:0.##}" : $"APPLY {id} (card)");
                    yield return new CrossWireRule
                    {
                        When = status.When, Verb = status.Verb, Store = status.Store, Amount = status.Amount, Scope = status.Scope,
                        Source = status.Source, Text = status.Text, CardStatus = true
                    };
                }
            }
        }

        /// <summary>The card's <c>APPLY store n</c> verb as a rule: <c>ONCONNECT -> APPLY status n</c> on the target, or
        /// <c>ONCONNECT -> ADD resource n</c> on the hero (haste, fortify, …), as the verb preset did.</summary>
        public static CrossWireRule? FromVerb(Action action)
        {
            // The verb column only: a written APPLY rule is already one of the card's rules.
            var spec = string.IsNullOrWhiteSpace(action.Verb) ? null : VerbSpec.Parse(action.Verb);
            if (spec is not { Kind: VerbKind.Apply } || !Stores.TryGet(spec.Store, out var def))
                return null;
            int n = Math.Max(1, (int)Math.Round(spec.Rate));
            string verb = def.Kind == StoreKind.Status ? "APPLY" : "ADD";
            return new CrossWireRule
            {
                When = "ONCONNECT", Verb = verb, Store = def.Id, Amount = n, Source = action.Name ?? "action",
                Text = $"ONCONNECT -> {verb} {def.Id} {n}"
            };
        }

        /// <summary>Mechanic ids on enabled bundles that <see cref="Convert"/> has no rule form for (tests keep this empty
        /// for live data).</summary>
        public static IEnumerable<string> Unsupported(Action action)
        {
            foreach (var bundle in action.Triggers?.Bundles ?? new List<ActionTriggerBundle>())
            {
                if (bundle == null || !bundle.IsEnabled)
                    continue;
                foreach (string raw in bundle.ParseMechanicIds())
                {
                    var one = new ActionTriggerBundle
                    {
                        When = bundle.When, Count = bundle.Count, Scope = bundle.Scope, Mechanics = raw, Value = bundle.Value,
                        ScaleFrom = bundle.ScaleFrom
                    };
                    if (!Convert(action, one).Any())
                        yield return raw;
                }
            }
        }

        /// <summary>
        /// Fires the card's matching rules for <paramref name="evt"/>. <paramref name="swingOnly"/> = the pre-damage pass
        /// (SWING rules only); otherwise every other rule. Returns true when one took effect.
        /// </summary>
        public static bool Dispatch(Action action, CombatEvent? evt, Actor source, Actor target, List<string> messages,
            bool swingOnly = false)
        {
            var rules = Rewrites.ApplyCard(source, action, For(action));
            if (rules.Count == 0 || !ActionTriggerGate.PassesNonOutcomeFilters(action, evt) || Mutes.IsCardMuted(source, action))
                return false;
            var owner = new RuleOwner(RuleOwnerKind.Action, action.Name ?? "action", RuleBook.ActionOrder);
            var matched = new List<RuleEntry>();
            var reactive = new List<RuleEntry>();
            for (int i = 0; i < rules.Count; i++)
            {
                var rule = rules[i];
                if ((rule.Verb == "SWING") != swingOnly)
                    continue;
                // A card's ONCOMBO fires on its landed action roll only: combo-end, threshold and death events carry
                // IsCombo too, and a card grant must land once per swing (as the cadence deposit did).
                if (ActionTriggerGate.NormalizeToken(rule.When) == "ONCOMBO" && evt != null && evt.Type != CombatEventType.ActionHit)
                    continue;
                if (ActionTriggerGate.MatchesConditionToken(rule.When, action, evt))
                    matched.Add(new RuleEntry(rule, owner, i));
                else if (!swingOnly && ReactsToOwnGain(rule.When) != null && evt?.Type == CombatEventType.ActionHit && !evt.IsMiss)
                    reactive.Add(new RuleEntry(rule, owner, i));
            }
            if (matched.Count == 0)
                return false;

            using var scope = RuleEngine.Scope();
            bool any = false;
            var hero = source as Character;
            var gained = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in RuleEngine.InOrder(matched))
            {
                if (!Fire(entry.Rule, action, evt, source, target, messages))
                    continue;
                any = true;
                if (IsOwnGain(entry.Rule, "focus"))
                    gained.Add("ONFOCUS");
                if (IsOwnGain(entry.Rule, "slow"))
                    gained.Add("ONSLOW");
                if (hero != null)
                    RuleEngine.Record(hero, entry, evt?.Type.ToString() ?? "event");
            }
            // ONFOCUS / ONSLOW: the card's own lines gained Focus / slowed the foe on this hit (the CausesFocus /
            // CausesSlow columns only cover old effect columns), so its reaction lines answer.
            foreach (var entry in reactive)
            {
                if (!gained.Contains(ReactsToOwnGain(entry.Rule.When)!) || !Fire(entry.Rule, action, evt, source, target, messages))
                    continue;
                any = true;
                if (hero != null)
                    RuleEngine.Record(hero, entry, ReactsToOwnGain(entry.Rule.When)!);
            }
            return any;
        }

        private static string? ReactsToOwnGain(string when) => ActionTriggerGate.NormalizeToken(when) switch
        {
            "ONFOCUS" => "ONFOCUS",
            "ONSLOW" => "ONSLOW",
            _ => null
        };

        private static bool IsOwnGain(CrossWireRule rule, string store)
        {
            for (var r = rule; r != null; r = r.Then)
                if ((r.Verb == "ADD" || r.Verb == "APPLY") && r.Store.Equals(store, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        /// <summary>
        /// The chain ended (a miss, a plain hit, the strip wrapping or a stop): the ONCOMBOEND lines of every strip card
        /// played in that chain answer, not only the swing that ended it (2026-11-29: ENCORE in the middle of the strip never
        /// heard its chain break, because the breaking miss resolves as the plain swing). <paramref name="swung"/> already
        /// heard the event through its own outcome pass.
        /// </summary>
        public static void DispatchChainEnded(Character holder, Actor target, Action? swung, CombatEvent ended, int stepReached,
            List<string> messages)
        {
            var strip = ActionUtilities.GetComboActions(holder);
            int played = Math.Min(strip.Count, Math.Max(0, stepReached));
            var seen = new HashSet<Action>();
            for (int i = 0; i < played; i++)
            {
                var card = strip[i];
                if (card == null || ReferenceEquals(card, swung) || !seen.Add(card))
                    continue;
                if (!For(card).Any(r => ActionTriggerGate.NormalizeToken(r.When) == "ONCOMBOEND"))
                    continue;
                using (BeginSwing(holder, card))
                    Dispatch(card, ended, holder, target, messages);
            }
        }

        /// <summary>
        /// A miss resolves as the plain swing, never as the strip card, so a card's own ONMISS / ONCRITICALMISS lines fire
        /// here instead: for the card that was up on the strip when the hero missed (wiring audit 2026-11-27).
        /// </summary>
        public static bool DispatchMissed(Action upCard, CombatEvent miss, Actor source, Actor target, List<string> messages)
        {
            var rules = For(upCard);
            if (rules.Count == 0 || Mutes.IsCardMuted(source, upCard))
                return false;
            var evt = new CombatEvent(CombatEventType.ActionMiss, source)
            {
                Target = target, Action = upCard, RollValue = miss.RollValue, NaturalRollValue = miss.NaturalRollValue,
                IsMiss = true, IsCriticalMiss = miss.IsCriticalMiss, IsChainBreak = miss.IsChainBreak
            };
            var owner = new RuleOwner(RuleOwnerKind.Action, upCard.Name ?? "action", RuleBook.ActionOrder);
            var matched = new List<RuleEntry>();
            for (int i = 0; i < rules.Count; i++)
            {
                string token = ActionTriggerGate.NormalizeToken(rules[i].When);
                if (token is "ONMISS" or "ONCRITICALMISS" && ActionTriggerGate.MatchesConditionToken(rules[i].When, upCard, evt))
                    matched.Add(new RuleEntry(rules[i], owner, i));
            }
            if (matched.Count == 0)
                return false;
            using var scope = RuleEngine.Scope();
            bool any = false;
            var hero = source as Character;
            foreach (var entry in RuleEngine.InOrder(matched))
            {
                if (!Fire(entry.Rule, upCard, evt, source, target, messages))
                    continue;
                any = true;
                if (hero != null)
                    RuleEngine.Record(hero, entry, "ActionMiss");
            }
            return any;
        }

        // ------------------------------------------------------------------ hub events on the swinging card

        [ThreadStatic] private static Dictionary<Actor, Action>? _swinging;

        /// <summary>The card <paramref name="source"/> is swinging right now (null between swings).</summary>
        public static Action? Swinging(Actor? source) =>
            source != null && _swinging != null && _swinging.TryGetValue(source, out var card) ? card : null;

        /// <summary>Marks <paramref name="card"/> as the swing in progress until the returned scope is disposed, so hub
        /// events raised during it (a cash-in, a status landing, a store filling) reach the card's own rules.</summary>
        public static IDisposable BeginSwing(Actor source, Action? card)
        {
            _swinging ??= new Dictionary<Actor, Action>();
            _swinging.TryGetValue(source, out var previous);
            if (card != null)
            {
                _swinging[source] = card;
                // Swing count this fight (ONCE PER SWING, 2026-11-28).
                _swingCount ??= new Dictionary<Actor, int>();
                _swingCount[source] = _swingCount.GetValueOrDefault(source) + 1;
                // Swing history for PREV conditions: the swing before this one (plain unnamed swings count, with no tags).
                _history ??= new Dictionary<Actor, (Action? Prev, Action? Last)>();
                _history.TryGetValue(source, out var h);
                _history[source] = (h.Last, card);
            }
            return new SwingScope(source, previous);
        }

        [ThreadStatic] private static Dictionary<Actor, (Action? Prev, Action? Last)>? _history;
        [ThreadStatic] private static Dictionary<Actor, int>? _swingCount;

        /// <summary>Swings <paramref name="source"/> has started this fight (the one in progress included).</summary>
        public static int SwingNumber(Actor? source) =>
            source != null && _swingCount != null && _swingCount.TryGetValue(source, out int n) ? n : 0;

        /// <summary>The swing before the current (or latest) one this fight; null at the fight's first swing.</summary>
        public static Action? PreviousCard(Actor? source) =>
            source != null && _history != null && _history.TryGetValue(source, out var h) ? h.Prev : null;

        /// <summary>New fight: the swing history restarts.</summary>
        public static void ResetHistory(Actor? source)
        {
            if (source != null)
            {
                _history?.Remove(source);
                _swingCount?.Remove(source);
            }
        }

        private sealed class SwingScope : IDisposable
        {
            private readonly Actor _source;
            private readonly Action? _previous;
            private bool _done;
            public SwingScope(Actor source, Action? previous) { _source = source; _previous = previous; }
            public void Dispose()
            {
                if (_done || _swinging == null)
                    return;
                _done = true;
                if (_previous != null)
                    _swinging[_source] = _previous;
                else
                    _swinging.Remove(_source);
            }
        }

        /// <summary>
        /// A hub event (ONCASH, ONSTATUSAPPLY, ONSTOREFULL, ONBEAT, ONSELFCOST, ONENEMYACT) raised during
        /// <paramref name="card"/>'s swing: fires the card's rules written on it. Returns true when one took effect.
        /// </summary>
        /// <param name="info">The hub event's amount, direction and hit number (AMOUNT / DEALT / TAKEN / HIT on the card's lines).</param>
        public static bool OnHub(Character hero, Action card, string token, string? arg, RuleEventInfo? info = null)
        {
            var rules = Rewrites.ApplyCard(hero, card, For(card));
            if (rules.Count == 0 || Mutes.IsCardMuted(hero, card))
                return false;
            var target = HeroEventHub.CurrentTarget(hero) ?? (Actor)hero;
            var evt = new CombatEvent(CombatEventType.ActionHit, hero) { Target = target, Action = card };
            if (!ActionTriggerGate.PassesNonOutcomeFilters(card, evt))
                return false;
            var owner = new RuleOwner(RuleOwnerKind.Action, card.Name ?? "action", RuleBook.ActionOrder);
            var matched = new List<RuleEntry>();
            for (int i = 0; i < rules.Count; i++)
                if (rules[i].Verb != "SWING" && HeroEventHub.Matches(rules[i].When, token, arg))
                    matched.Add(new RuleEntry(rules[i], owner, i));
            bool any = false;
            string name = arg == null ? token : token + ":" + arg;
            var messages = new List<string>();
            foreach (var entry in RuleEngine.InOrder(matched))
            {
                if (!Fire(entry.Rule, card, evt, hero, target, messages, info))
                    continue;
                any = true;
                RuleEngine.Record(hero, entry, name);
            }
            foreach (string line in messages)
                RPGGame.DebugLogger.WriteCombatDebug("ActionRules", line);
            return any;
        }

        /// <param name="info">The hub event's info when the card hears a hub event (null on its own swing's events).</param>
        private static bool Fire(CrossWireRule rule, Action action, CombatEvent? evt, Actor source, Actor target, List<string> messages,
            RuleEventInfo? info = null)
        {
            // Card lines read conditions, gates and PER like item rules (2026-11-27: Lead / Close faces, ONCE, PER SELF SLOT).
            // GRANT (NEXT / BUFF) goes through the item rule path, which checks conditions, gates and PER itself.
            // The card's key rides on the rule context (CHARGE, AMPLIFY SELF, CHARGES read it).
            bool saved = DelayedRules.JustQueued;
            DelayedRules.JustQueued = false;
            bool ok = FireCard(rule, action, evt, source, target, messages, info);
            bool queued = DelayedRules.JustQueued;
            DelayedRules.JustQueued = saved;
            // THEN (2026-11-29): the second effect lands when the first took effect.
            if (ok && !queued && rule.Then != null)
                FireCard(rule.Then, action, evt, source, target, messages, info);
            return ok;
        }

        /// <summary>The rule context a card's line is read with: the card's key, its event and hub info, no owner.</summary>
        private static RuleContext CardContext(Character holder, Actor? target, Action action, CombatEvent? evt, RuleEventInfo? info) =>
            new(holder) { Target = target, Event = evt, Action = action, CardKey = "CARD:" + action.Name, Info = info };

        private static bool FireCard(CrossWireRule rule, Action action, CombatEvent? evt, Actor source, Actor target, List<string> messages,
            RuleEventInfo? info)
        {
            double per = 1.0;
            // AFTER n (2026-11-29): a line landing from the queue skips its conditions and gates (read when it fired).
            bool landing = DelayedRules.TakeReplay(rule);
            if (source is Character self && rule.Verb is not ("NEXT" or "BUFF"))
            {
                var condTarget = ReferenceEquals(target, source) ? null : target;
                var c = CardContext(self, condTarget, action, evt, info);
                if (!landing && !CrossWires.ConditionsHold(c, rule))
                    return false;
                if (!landing && !CrossWires.PassesGates(self, rule))
                    return false;
                if (!landing && rule.After > 0)
                {
                    // Lands at the holder's turn start, outside any hub event (no info).
                    DelayedRules.Queue(self, rule, () => Fire(rule, action, evt, source, target, new List<string>()));
                    return true;
                }
                // SWING applies its own PER.
                if (rule.Per != null && rule.Verb != "SWING")
                {
                    per = CrossWires.PerValue(c, rule.Per);
                    if (per <= 0)
                        return false;
                }
            }
            // 2026-11-28: AMPLIFY lines on this card scale its amounts; RANK / AMPLIFY / CHARGE from the card.
            if (source is Character ampHero)
                per *= CrossWires.AmplifyForCard(CardContext(ampHero, target, action, evt, info), action);
            switch (rule.Verb)
            {
                case "RANK" when source is Character ranker && !rule.IsPassive:
                    RuleState.For(ranker).AddTempRank(rule.Store, (int)Math.Round(rule.Amount), rule.Scope);
                    return true;
                case "AMPLIFY" when source is Character amplifier && !rule.IsPassive:
                    RuleState.For(amplifier).AddTempAmplify(rule.Store == "SELF" ? "CARD:" + action.Name : rule.Store, rule.Amount, rule.Scope);
                    return true;
                case "CHARGE" when source is Character charger:
                    RuleState.For(charger).AddCharges("CARD:" + action.Name, (int)Math.Round(rule.Amount), rule.Scope);
                    return true;
                // A card's CASH / DETONATE / RELEASE on another event or with gates fires like an item's (its plain
                // ONCONNECT line is the card's verb, run by VerbPresets).
                case "CASH" or "DETONATE" when !rule.IsPlainOnConnect && source is Character casher:
                    return VerbPresets.CashFromRule(casher, target, rule) > 0;
                case "RELEASE" when !rule.IsPlainOnConnect && source is Character releaser:
                    VerbPresets.QueueRelease(releaser, rule.Amount);
                    return true;
                case "SWING":
                    return Swing(source, target, rule, evt, messages, "CARD:" + action.Name, info);
                case "STRIP":
                    return Strip(source, action, rule, messages);
                case "RETRIGGER":
                    return Retrigger(source, action, rule, messages);
                case "NEXTROLL":
                {
                    int face = (int)Math.Round(rule.Amount);
                    CombatTriggerContext.SetPendingReplaceRollFace(source, face);
                    messages.Add($"{source.Name}'s next roll becomes {face}.");
                    return true;
                }
                case "CRITFACE":
                    return CritFace(source, (int)Math.Round(rule.Amount), rule.Scope == "fight", messages);
                case "ADD" when rule.Store.Equals("salvage", StringComparison.OrdinalIgnoreCase):
                {
                    int charges = Math.Max(1, (int)Math.Round(rule.Amount));
                    CombatTriggerContext.AddMissSalvageCharges(source, charges);
                    messages.Add($"{source.Name} gains miss salvage ({charges}).");
                    return true;
                }
                case "HEAL" when !rule.Flat && !rule.Percent && source is Character healer:
                {
                    // HEAL n = n% of max HP (the item-rule reading), × PER.
                    int hp = Math.Max(1, (int)Math.Round(healer.GetEffectiveMaxHealth() * rule.Amount * per / 100.0));
                    return HealFlat(source, hp, messages);
                }
                case "HEAL":
                {
                    int amount = action.Advanced?.HealAmount ?? 0;
                    if (amount <= 0 && rule.Amount > 0)
                        amount = Math.Max(1, (int)Math.Round(rule.Amount * per));
                    return HealFlat(source, amount, messages);
                }
                case "NEXT" or "BUFF" when source is Character granter && granter is not Enemy:
                    // GRANT on a card (2026-11-24): the same timed-bonus engine item and skill rules use.
                    return CrossWires.FireCardGrant(CardContext(granter, null, action, evt, info), rule);
                case "APPLY" when rule.CardStatus:
                    return ApplyCardStatus(rule.Store, rule.Amount > 0 ? rule.Amount * per : null, action, source, target, messages);
                case "APPLY":
                {
                    if (ReferenceEquals(source, target))
                        return false;
                    bool any = false;
                    var targets = source is Character applier ? RuleTargets.Resolve(applier, target, rule.TargetMode) : new List<Actor> { target };
                    foreach (var t in targets)
                    {
                        int added = Stores.Add(t, rule.Store, (int)Math.Round(rule.Amount * per));
                        HeroEventHub.OnRuleApplied(source, t, rule.Store.ToLowerInvariant(), added);
                        any |= added > 0;
                    }
                    return any;
                }
                case "MUTE" when source is Character && !rule.IsPassive:
                {
                    if (ReferenceEquals(source, target) || target is not Character muted)
                        return false;
                    CrossWires.ApplyMute(source, muted, rule);
                    return true;
                }
                // 2026-11-29: DAMAGE (n, or n% of the hit), PAY, CLEANSE, IMMUNE FOR turns.
                case "DAMAGE" when !rule.IsPassive:
                {
                    int dmg = rule.Percent ? (int)Math.Floor(Math.Max(0, evt?.Damage ?? 0) * rule.Amount * per / 100.0 + 1e-9)
                        : (int)Math.Round(rule.Amount * per);
                    return CrossWires.DealDamage(source, target, rule, dmg);
                }
                case "PAY" or "CLEANSE" or "IMMUNE" when !rule.IsPassive:
                    return CrossWires.FireSelfVerb(source, rule, per);
                case "PURGE" or "STEAL" or "PASS":
                    return CrossWires.MoveStore(source, target, rule, per);
                case "REWRITE" or "SHUFFLE" or "NEXTROOM" or "SKIPROOM":
                    return CrossWires.FireMeta(source, target, rule);
                case "ADD":
                    return Stores.Add(source, rule.Store, (int)Math.Round(rule.Amount * per)) > 0;
            }
            return false;
        }

        // ------------------------------------------------------------------ verb bodies (shared with item / skill rules)

        /// <summary>
        /// Item, set and skill SWING lines whose event this hit raises (ONCONNECT, ONATTACK, ONCRITICAL, ONCOMBO, ...): they land
        /// on this swing before damage, after the card's own (wiring audit 2026-11-27).
        /// </summary>
        public static bool DispatchOwnedSwing(Character hero, Actor target, Action card, CombatEvent evt, List<string> messages)
        {
            var matched = RuleBook.For(hero)
                .Where(e => e.Rule.Verb == "SWING" && !e.Rule.IsPassive && ActionTriggerGate.MatchesConditionToken(e.Rule.When, card, evt))
                .ToList();
            bool any = false;
            foreach (var entry in RuleEngine.InOrder(matched, card, hero))
            {
                var rule = entry.Rule;
                if (!CrossWires.ConditionsHold(hero, target, rule, 0, evt, card) || !CrossWires.PassesGates(hero, rule))
                    continue;
                if (!Swing(hero, target, rule, evt, messages))
                    continue;
                any = true;
                RuleEngine.Record(hero, entry, evt.Type.ToString());
            }
            return any;
        }

        /// <summary>SWING stat n%: this swing's damage / speed / amp (PER scales it; heroes only).</summary>
        /// <param name="cardKey">The card's key when a card's own line swings (its CHARGES), else null.</param>
        private static bool Swing(Actor source, Actor target, CrossWireRule rule, CombatEvent? evt, List<string> messages,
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
            }
            return false;
        }

        /// <summary>STRIP op[:arg] n.</summary>
        public static bool Strip(Actor source, Action? action, CrossWireRule rule, List<string> messages)
        {
            var (id, arg) = SplitOp(rule.Store);
            string count = ((int)Math.Max(1, Math.Round(rule.Amount))).ToString(CultureInfo.InvariantCulture);
            return StripMutationApplier.TryApply(id, arg, count, action ?? new Action { Name = rule.Source }, source, messages);
        }

        /// <summary>RETRIGGER next|opener|finisher|slot:n.</summary>
        public static bool Retrigger(Actor source, Action? action, CrossWireRule rule, List<string> messages)
        {
            var (id, arg) = SplitOp(rule.Store);
            string count = ((int)Math.Max(1, Math.Round(rule.Amount))).ToString(CultureInfo.InvariantCulture);
            return RetriggerScheduler.TrySchedule(id, arg, count, action ?? new Action { Name = rule.Source }, source, messages);
        }

        /// <summary>CRITFACE n: crits on natural faces n+ (this fight for a hero with <paramref name="fight"/>).</summary>
        public static bool CritFace(Actor source, int minFace, bool fight, List<string> messages)
        {
            if (minFace < 2 || minFace > 20)
                return false;
            CombatTriggerContext.SetCritFaceMin(source, minFace);
            if (fight && source is Character hero && hero is not Enemy)
            {
                var items = new List<ActionAttackBonusItem>
                {
                    new() { Type = RollModificationManager.SetCriticalHitThresholdType, Value = minFace }
                };
                CadenceScopedBuffApplicator.DepositToScope(hero, "FIGHT", items, 1);
            }
            messages.Add($"{source.Name}: crit on natural faces ≥ {minFace}.");
            return true;
        }

        /// <summary>HEAL n HP: a flat heal (a crit amplifies it).</summary>
        public static bool HealFlat(Actor source, int amount, List<string> messages)
        {
            if (amount <= 0)
                return false;
            amount *= CritAmplifier.For(source);
            ActionUtilities.ApplyHealing(source, amount);
            messages.Add($"{source.Name} heals {amount}.");
            return true;
        }

        /// <summary>The card's status, with the card's settings (a crit lands it extra times).</summary>
        private static bool ApplyCardStatus(string id, double? magnitude, Action action, Actor source, Actor target, List<string> messages)
        {
            bool landed = ApplyStatusOnce(id, action, source, target, messages, magnitude);
            int critApps = landed ? CritAmplifier.For(source) : 1;
            int extra = 0;
            for (int i = 1; i < critApps; i++)
                if (ApplyStatusOnce(id, action, source, target, new List<string>(), magnitude))
                    extra++;
            if (extra > 0)
                messages.Add($"    Critical: {id} lands {extra + 1} times");
            return landed;
        }

        private static bool ApplyStatusOnce(string mechanicId, Action action, Actor source, Actor target, List<string> messages,
            double? magnitude)
        {
            string effectType = ActionMechanicsRegistry.NormalizeMechanicId(mechanicId) switch
            {
                "confuse" => "confusion",
                "stat_drain" => "statdrain",
                var x => x
            };
            var recipient = RPGGame.Actions.Execution.ActionEffectTargetResolver.ResolveStatusEffectRecipient(action, effectType, source, target);
            var effectAction = StatusEffectActionResolver.ResolveActionForEffectApplication(action, effectType);
            // DoT rules use their value: poison = % of max HP per tick, burn / bleed = stacks.
            if (magnitude is > 0 && effectAction != null && effectType is "poison" or "burn" or "bleed")
            {
                effectAction = StatusEffectActionResolver.CreateActionWithStatusEffect(effectType) ?? effectAction;
                if (effectType == "poison")
                    effectAction.PoisonPercentToAdd = magnitude.Value;
                else if (effectType == "burn")
                    effectAction.BurnAmountToAdd = Math.Max(1, (int)Math.Round(magnitude.Value));
                else
                    effectAction.BleedAmountToAdd = Math.Max(1, (int)Math.Round(magnitude.Value));
            }
            return EffectRegistry.ApplyEffect(effectType, recipient, effectAction, messages);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The bundle's WHEN as a rule event. Roll-face events take the bundle count as their face; ONROOMSCLEARED
        /// takes it as "the Nth clear" only above 1 (a count of 1 used to mean "the first clear only").</summary>
        private static string WhenOf(ActionTriggerBundle bundle)
        {
            string when = ActionTriggerGate.NormalizeToken(bundle.When ?? "");
            if (when == "ONHEROHURT")
                when = "ONTAKEHIT";
            int n = ParsePositive(bundle.Count, 0);
            return when switch
            {
                "ONROLLVALUE" or "ONNATURALROLL" when n > 0 => $"{when}:{n}",
                "ONROOMSCLEARED" when n > 1 => $"{when}:{n}",
                _ => when
            };
        }

        /// <summary>A bundle's scaleFrom as a rule self key (MISSINGHEALTH → MISSINGHP, STRENGTH → STR, …).</summary>
        private static string ScaleKey(string? scaleFrom)
        {
            string key = (scaleFrom ?? "").Trim().ToUpperInvariant().Replace(" ", "").Replace("_", "");
            return key switch
            {
                "MISSINGHEALTH" => "MISSINGHP",
                "STRENGTH" => "STR",
                "AGILITY" => "AGI",
                "TECH" or "TECHNIQUE" => "TEC",
                "INTELLIGENCE" => "INT",
                _ => key
            };
        }

        private static (string Id, string? Arg) SplitOp(string op)
        {
            int colon = op.IndexOf(':');
            return colon > 0 ? (op[..colon], op[(colon + 1)..]) : (op, null);
        }

        private static int? ParseFace(string? arg, double? value, int min, int max)
        {
            if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a) && a >= min && a <= max)
                return a;
            if (value is { } v && v >= min && v <= max)
                return (int)Math.Round(v);
            return null;
        }

        private static int ParsePositive(string? cell, int fallback) =>
            int.TryParse((cell ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0 ? n : fallback;
    }
}
