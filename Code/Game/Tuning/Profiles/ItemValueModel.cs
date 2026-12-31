using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Data;

namespace RPGGame.Tuning.Profiles
{
    /// <summary>
    /// Item value in "power points": 1 point ≈ +1 weapon damage at 1.0× swing time. Weapons score damage per swing time;
    /// armor scores its armor; every stat suffix adds <see cref="StatRates"/>[stat] × value. Rates are the exchange rates
    /// between stats — calibrate them with STATVALUE, then use ITEMVALUE to compare items against a per-level budget.
    /// </summary>
    public static class ItemValueModel
    {
        /// <summary>
        /// Power points per 1 unit of each stat suffix (StatType keys, case-insensitive). Measured with STATVALUE at L10,
        /// typical gear (2026-10-11): one d20 face of HIT/COMBO/CRIT is worth ~7 flat weapon damage; +1 STR only ~0.36.
        /// </summary>
        public static readonly Dictionary<string, double> StatRates = new(StringComparer.OrdinalIgnoreCase)
        {
            ["STR"] = 0.36, ["AGI"] = 0.62, ["TEC"] = 1.15, ["INT"] = 1.15, ["ALL"] = 3.28,
            ["HIT"] = 6.8, ["COMBO"] = 7.4, ["CRIT"] = 7.5,
            ["Damage"] = 1.00, ["Armor"] = 3.0, ["Health"] = 0.5, ["HealthRegen"] = 8.6,
            // AttackSpeed is weapon speed points now (1 point = 10% speed); 2.7 was measured per 1% of base time, so ×10 until re-measured.
            ["AttackSpeed"] = 27.0, ["MagicFind"] = 0.0,
        };

        /// <summary>Power points per armor point on armor pieces (tripled 2026-12-16 when gear armor was cut to a third).</summary>
        public static double ArmorRate { get; set; } = 9.0;

        /// <summary>Power points per action bonus line on the item.</summary>
        public static double ActionBonusRate { get; set; } = 1.0;

        /// <summary>
        /// Power points per adjective prefix (2026-11-09: prefix values solved so each common prefix on every piece is worth
        /// ~+8 clear points, about a 2.5-point Damage suffix). HIT / COMBO thresholds are saturated by mid game and MAGIC FIND
        /// has no combat effect, so they score 0.
        /// </summary>
        public static double AdjectivePrefixRate { get; set; } = 2.5;

        private static double AdjectiveRate(string? effect)
        {
            string e = (effect ?? "").Replace(" ", "").Replace("-", "").ToUpperInvariant();
            return e is "HIT" or "COMBO" or "MAGICFIND" or "" ? 0 : AdjectivePrefixRate;
        }

        /// <summary>
        /// Attribute lines (STR / AGI / TEC / INT) are a percent of the wearer's own attribute, so their worth follows how
        /// much the hero runs on it. Each line is scaled by the hero's attribute / the hero's highest attribute, times
        /// this (the rates above are 4-class averages, where a line hit its class's main attribute about 1 time in 1.6).
        /// </summary>
        public static double AttributeFitScale { get; set; } = 1.6;

        /// <summary>Floor on the attribute fit, so an off-attribute line is still worth a little.</summary>
        public static double AttributeFitFloor { get; set; } = 0.1;

        /// <summary>Granted action outside the hero's class pool (off-class action on armor): fraction of <see cref="ActionBonusRate"/>.</summary>
        public static double OffClassActionShare { get; set; } = 0.3;

        /// <summary>Per extra strip slot, as a fraction of the hero's current weapon value (one more action per combo cycle).</summary>
        public static double ExtraSlotWeaponShare { get; set; } = 0.06;

        /// <summary>
        /// Base modifier (<see cref="Item.ImplicitRule"/>): a DAMAGE n% rule is worth n% of the weapon value × the share of
        /// the strip it applies to; SPEED counts this much of that; POTENCY this much while a strip action applies the status.
        /// </summary>
        public static double ImplicitSpeedShare { get; set; } = 0.8;
        public static double ImplicitPotencyShare { get; set; } = 0.3;

        /// <summary>Hero-blind score (old behavior; the gear contest log and tools without a hero).</summary>
        public static double Score(Item item) => Score(item, null);

        /// <summary>
        /// Item value for <paramref name="hero"/> (2026-11-15): attribute lines scaled by the hero's attribute fit, tiered
        /// adjective prefixes by their rolled value against their family's tier-1 range, extra strip slots, granted actions by
        /// class pool, and the base modifier by the share of the hero's strip it applies to. Null hero = the hero-blind score.
        /// </summary>
        public static double Score(Item item, Character? hero)
        {
            double weaponValue = WeaponValue(hero?.Weapon as WeaponItem);
            double score = item switch
            {
                WeaponItem w => WeaponValue(w),
                HeadItem h => h.GetTotalArmor() * ArmorRate,
                ChestItem c => c.GetTotalArmor() * ArmorRate,
                LegsItem l => l.GetTotalArmor() * ArmorRate,
                FeetItem f => f.GetTotalArmor() * ArmorRate,
                _ => 0
            };

            var animals = RPGGame.Data.ItemGeneration.AnimalAffixes.Enabled
                ? RPGGame.Data.ItemGeneration.AnimalPacks.Count(new[] { item }) : null;
            foreach (var s in item.StatBonuses)
                foreach (var (type, raw) in s.EnumerateContributions())
                {
                    double value = animals == null ? raw : raw * RPGGame.Data.ItemGeneration.AnimalPacks.Multiplier(s, animals, item);
                    string key = NormalizeStat(type);
                    if (key == "ExtraActionSlots")
                        continue; // priced below from item.ExtraActionSlots
                    if (StatRates.TryGetValue(key, out double rate))
                        score += rate * value * (hero == null ? 1 : s.Flat ? FlatFit(hero) : AttributeFit(hero, key));
                }

            if (hero == null)
                score += item.ActionBonuses.Count * ActionBonusRate;
            else
            {
                var classTags = LootContext.ResolveHeroClassTags(hero);
                foreach (var a in item.ActionBonuses)
                {
                    var tags = ActionLoader.GetActionData(a.Name)?.Tags;
                    score += ActionBonusRate * (GearActionPools.IsInClassPool(tags, classTags) ? 1 : OffClassActionShare);
                }
            }

            List<string>? cards = null;
            foreach (var m in item.Modifications)
                if (m != null && m.GetPrefixCategory() == ModificationPrefixCategory.Adjective && !BaseStatAffix.Is(m)) // already in the piece's damage / armor
                {
                    double fit = 1;
                    // Reaction lines (RULE) pay only when the hero's cards can feed them (card redesign §7c).
                    if (hero != null && AffixTemplates.Is(m, CrossWires.RuleEffect))
                    {
                        cards ??= hero.GetComboActions().Select(a => a.Name)
                            .Concat(item.ActionBonuses.Select(a => a.Name))
                            .Concat(hero.GetActionPool().Select(a => a.Name))
                            .Where(n => !string.IsNullOrEmpty(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToList()!;
                        fit = RulesSynergy.ReactionFit(CrossWires.RulesOf(m, item.Name), cards);
                        var rules = CrossWires.RulesOf(m, item.Name).ToList();
                        var strip = hero.GetComboActions();
                        if (rules.Any(r => CardLevelVerbs.Contains(r.Verb)) && strip.Count > 0 && weaponValue > 0)
                        {
                            score += rules.Sum(r => TriggeredValue(r, hero, strip, weaponValue)) * fit;
                            continue;
                        }
                    }
                    score += AdjectiveRate(m.Effect) * (hero == null ? 1 : TierScale(m)) * fit;
                }

            if (hero != null)
            {
                score += item.ExtraActionSlots * ExtraSlotWeaponShare * weaponValue;
                score += ImplicitValue(item, hero, weaponValue);
            }
            return score;
        }

        private static double WeaponValue(WeaponItem? w) =>
            w == null ? 0 : w.GetTotalDamage() / Math.Max(0.1, w.GetTotalAttackSpeed());

        private static string NormalizeStat(string? raw)
        {
            string u = (raw ?? "").Replace(" ", "").Replace("_", "").ToUpperInvariant();
            return u switch
            {
                "TECH" or "TEC" => "TEC",
                "HP" or "HPBONUS" or "HEALTHBONUS" or "HEALTH" => "Health",
                "BASEDAMAGE" or "WEAPONDAMAGE" or "DAMAGE" => "Damage",
                "ARMOR" => "Armor",
                "HEALTHREGEN" => "HealthRegen",
                "ATTACKSPEED" => "AttackSpeed",
                "MAGICFIND" => "MagicFind",
                _ when u.Contains("ACTION") && u.Contains("SLOT") => "ExtraActionSlots",
                _ => raw ?? ""
            };
        }

        /// <summary>Attribute lines: the hero's attribute / its highest attribute × <see cref="AttributeFitScale"/>; 1 for other stats.</summary>
        /// <summary>
        /// The fit of a flat attribute point: n points are n / own attribute as a percent, so the own attribute cancels out of
        /// <see cref="AttributeFit"/> and a point is worth the same on any attribute, less as the hero grows.
        /// </summary>
        private static double FlatFit(Character hero) => 100.0 * AttributeFitScale / Math.Max(1, Math.Max(
            Math.Max(hero.GetEffectiveStrength(), hero.GetEffectiveAgility()), Math.Max(hero.GetEffectiveTechnique(), hero.GetEffectiveIntelligence())));

        private static double AttributeFit(Character hero, string stat)
        {
            int str = hero.GetEffectiveStrength(), agi = hero.GetEffectiveAgility(), tec = hero.GetEffectiveTechnique(), intel = hero.GetEffectiveIntelligence();
            int own = stat.ToUpperInvariant() switch { "STR" => str, "AGI" => agi, "TEC" => tec, "INT" => intel, _ => -1 };
            if (own < 0)
                return 1;
            int top = Math.Max(1, Math.Max(Math.Max(str, agi), Math.Max(tec, intel)));
            return Math.Max(AttributeFitFloor, (double)own / top) * AttributeFitScale;
        }

        private static Dictionary<string, double>? _tierOneMid;

        /// <summary>Rolled value / the family's tier-1 midpoint (ItemMods.json), clamped to [0.25, 6]; 1 for legacy lines.</summary>
        private static double TierScale(Modification m)
        {
            string family = m.ModLine?.Family ?? "";
            if (family.Length == 0 || m.RolledValue <= 0)
                return 1;
            _tierOneMid ??= LoadTierOneMid();
            return _tierOneMid.TryGetValue(family, out double mid) && mid > 0 ? Math.Clamp(m.RolledValue / mid, 0.25, 6) : 1;
        }

        private static Dictionary<string, double> LoadTierOneMid()
        {
            var map = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = GameConstants.ResolveGameDataPath("ItemMods.json");
                if (!System.IO.File.Exists(path))
                    return map;
                using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path));
                if (!doc.RootElement.TryGetProperty("families", out var families))
                    return map;
                foreach (var f in families.EnumerateArray())
                {
                    if (!f.TryGetProperty("family", out var name) || !f.TryGetProperty("tiers", out var tiers) || tiers.GetArrayLength() == 0)
                        continue;
                    var t0 = tiers[0];
                    if (t0.TryGetProperty("min", out var lo) && t0.TryGetProperty("max", out var hi)
                        && lo.TryGetDouble(out double a) && hi.TryGetDouble(out double b))
                        map[name.GetString() ?? ""] = (a + b) / 2;
                }
            }
            catch (Exception)
            {
                // Malformed data: tier scaling falls back to 1.
            }
            return map;
        }

        /// <summary>
        /// Base modifier value, summed over its rules (high tiers hold two): each rule's amount (as a share of the weapon
        /// value) × the share of the hero's strip whose swings satisfy its IF ACTION / TAG / CLASS condition. A rule that also
        /// needs fight state (HP, combo step, slot, a status on the target) counts at <see cref="ImplicitStateShare"/>.
        /// POTENCY counts when a strip action applies that status.
        /// </summary>
        private static double ImplicitValue(Item item, Character hero, double weaponValue)
        {
            if (string.IsNullOrWhiteSpace(item.ImplicitRule) || weaponValue <= 0)
                return 0;
            var strip = hero.GetComboActions();
            if (strip.Count == 0)
                return 0;
            double total = 0;
            foreach (string part in item.ImplicitRule.Split(';'))
            {
                var rule = string.IsNullOrWhiteSpace(part) ? null : CrossWireRule.Parse(part.Trim());
                if (rule == null)
                    continue;
                if (!rule.IsPassive)
                {
                    total += TriggeredValue(rule, hero, strip, weaponValue);
                    continue;
                }
                if (ModifierVerbValue(item, rule, hero, strip, weaponValue) is double modifierValue)
                {
                    total += modifierValue;
                    continue;
                }
                var subject = rule.Conditions.Where(c => c.Subject is "action" or "tag" or "class").ToList();
                double stateShare = subject.Count < rule.Conditions.Count ? ImplicitStateShare : 1.0;
                var probe = new CrossWireRule { When = "WHILE", Conditions = subject, Verb = rule.Verb, Store = rule.Store, Amount = rule.Amount, Percent = rule.Percent };
                double share = strip.Count(a => CrossWires.ConditionsHold(hero, null, probe, action: a)) / (double)strip.Count;
                double amount = rule.Amount / 100.0 * stateShare;
                if (rule.Per is { Kind: "tags" or "stat" or "worn" or "quality" })
                    amount *= CrossWires.PerValue(hero, null, rule.Per); // strip / gear / attribute counts are known now
                else if (rule.Per != null)
                    amount *= ImplicitStateShare; // PER TARGET status / PER store: only while it is up
                total += rule.Verb.ToUpperInvariant() switch
                {
                    "DAMAGE" or "AMP" => amount * share * weaponValue,
                    "AMPLIFY" => amount * ImplicitAmplifyShare * weaponValue, // boosts other owners' rules (2026-11-28)
                    // Prevent / replace / silence (2026-11-28): a small flat worth while it holds.
                    "IMMUNE" or "CONVERT" or "MUTE" => ImplicitGrantShare * stateShare * weaponValue,
                    // 2026-11-29: damage taken (-n% is worth about as much as +n% damage dealt), max HP (% of max HP, or flat
                    // points against a ~300 HP hero).
                    "TAKEN" => -amount * weaponValue,
                    "MAXHP" => (rule.Percent ? amount : amount / 3.0) * weaponValue * 0.5,
                    // 2026-11-29: loot passives are worth little to winning fights.
                    "FIND" or "LOOTLEVEL" => ImplicitGrantShare * stateShare * weaponValue,
                    "SPEED" => amount * share * weaponValue * ImplicitSpeedShare,
                    "POTENCY" => strip.Any(a => RulesSynergy.Features(a.Name).ContainsKey("fx:" + rule.Store.ToLowerInvariant()))
                        ? amount * weaponValue * ImplicitPotencyShare : 0,
                    _ => 0
                };
            }
            return total;
        }

        /// <summary>
        /// Modifier verbs (2026-11-17): RANK is worth <see cref="ImplicitRankShare"/> per rank on a learned node (nothing
        /// unlearned); SETCOUNT <see cref="ImplicitSetCountShare"/> when another worn piece shares the item's material (it
        /// moves a forming set); TAGAS a grant share × the strip actions it re-tags; EXEMPT a grant share. Null = not one.
        /// </summary>
        private static double? ModifierVerbValue(Item item, CrossWireRule rule, Character hero, IReadOnlyList<Action> strip, double weaponValue)
        {
            switch (rule.Verb)
            {
                case "RANK":
                    return hero.Progression.GetSkillRank(rule.Store) > 0 ? rule.Amount * ImplicitRankShare * weaponValue : 0;
                case "SETCOUNT":
                {
                    bool sharing = MaterialSetController.EnumerateEquipped(hero).Any(o => o != null && !ReferenceEquals(o, item)
                        && string.Equals(o.Material, item.Material, StringComparison.OrdinalIgnoreCase));
                    return sharing ? rule.Amount * ImplicitSetCountShare * weaponValue : 0;
                }
                case "TAGAS":
                {
                    var probe = new CrossWireRule { When = "WHILE", Conditions = rule.Conditions, Verb = "DAMAGE", Amount = 1 };
                    int retagged = strip.Count(a => CrossWires.ConditionsHold(hero, null, probe, action: a));
                    return retagged * ImplicitGrantShare * weaponValue;
                }
                case "EXEMPT":
                    return ImplicitGrantShare * weaponValue;
                default:
                    return null;
            }
        }

        /// <summary>Weapon-value share of one worn skill rank on a learned node.</summary>
        public static double ImplicitRankShare { get; set; } = 0.06;

        /// <summary>Weapon-value share of one extra set count when the piece's material set is forming.</summary>
        public static double ImplicitSetCountShare { get; set; } = 0.08;

        /// <summary>Share of a base modifier rule's value kept when it also needs fight state (HP, step, slot, target status).</summary>
        private const double ImplicitStateShare = 0.5;

        /// <summary>Share of the boosted rules' worth that AMPLIFY n% adds per 100% (about a third of a piece's value is rules).</summary>
        public static double ImplicitAmplifyShare { get; set; } = 0.3;

        /// <summary>A triggered RANK / AMPLIFY lasts the rest of the fight: about this many swings' worth per firing.</summary>
        public static double ImplicitLastingShare { get; set; } = 3.0;

        private static double Span(CrossWireRule rule) =>
            string.Equals(rule.Scope, "dungeon", StringComparison.OrdinalIgnoreCase) ? 2.0 : 1.0;

        /// <summary>Weapon-value share of one replayed card (RETRIGGER / PLAY): about one extra swing, after your next hit.</summary>
        public static double ImplicitReplayShare { get; set; } = 0.8;

        private static readonly HashSet<string> CardLevelVerbs = new(StringComparer.OrdinalIgnoreCase)
            { "RETRIGGER", "SWING", "RELEASE", "CASH", "DETONATE", "NEXTROLL", "CRITFACE", "STRIP" };

        /// <summary>Weapon-value share of one status / resource / mint a triggered base modifier hands out per firing.</summary>
        public static double ImplicitGrantShare { get; set; } = 0.03;

        /// <summary>
        /// Triggered base modifiers (synergy pass 2026-11-16): NEXT n% is worth n% of the weapon value, APPLY / ADD / MINT a flat
        /// share per unit; both times how often the event fires (connect / combo / crit / kill...), the share of the strip that
        /// satisfies its swing conditions, 1/EVERY, and half when it also needs fight state.
        /// </summary>
        private static double TriggeredValue(CrossWireRule rule, Character hero, IReadOnlyList<Action> strip, double weaponValue)
        {
            double rate = rule.When.ToUpperInvariant() switch
            {
                "ONCONNECT" or "ONATTACK" => 0.7,
                "ONCOMBO" or "ONCONSECUTIVEATTACK" => 0.45,
                "ONCRITICAL" => 0.15,
                "ONTAKEHIT" => 0.4,
                "ONMISS" => 0.25,
                "ONCOMBOEND" => 0.15,
                "ONKILL" => 0.05,
                // Hub and state events (2026-11-28): rough firings per swing.
                "ONSTATUSAPPLY" or "ONGAIN" => 0.4,
                "ONHEAL" or "ONDODGE" or "ONSUFFER" => 0.25,
                "ONLOSE" or "ONWEAROFF" or "ONCASH" => 0.15,
                "ONHPBELOW" or "ONFIGHTSTART" or "ONFIRSTHIT" => 0.05,
                // 2026-11-28: per hit (a multi-hit card fires it several times), would-die and room flow.
                "ONEACHHIT" => 1.5,
                "ONEACHHITTAKEN" => 0.5,
                "ONFIGHTEND" or "ONROOMENTER" => 0.05,
                "ONLETHAL" => 0.02,
                // 2026-11-29: damage-over-time ticks (about one a turn while a DoT is up).
                "ONTICK" or "ONTICKTAKEN" => 0.3,
                "ONDUNGEONSTART" or "ONDUNGEONCLEAR" or "ONLEVELUP" => 0.01,
                "ONDEATH" => 0.02,
                _ => 0.2
            };
            if (rule.Every > 1)
                rate /= rule.Every;
            // Gates (wiring audit 2026-11-27): CHANCE scales the rate, ONCE is about one firing a fight.
            if (rule.Chance > 0)
                rate *= rule.Chance;
            if (rule.Once)
                rate = Math.Min(rate, 0.1);
            var subject = rule.Conditions.Where(c => c.Subject is "action" or "tag" or "class").ToList();
            double share = 1.0;
            if (subject.Count > 0)
            {
                var probe = new CrossWireRule { When = "WHILE", Conditions = subject, Verb = "DAMAGE", Amount = 1 };
                share = strip.Count(a => CrossWires.ConditionsHold(hero, null, probe, action: a)) / (double)strip.Count;
            }
            double state = subject.Count < rule.Conditions.Count ? ImplicitStateShare : 1.0;
            double per = rule.Verb switch
            {
                "NEXT" => rule.Store is "DAMAGE" or "AMP" ? rule.Amount / 100.0 * Math.Max(1, rule.Turns)
                    : rule.Store == "SPEED" ? rule.Amount / 100.0 * ImplicitSpeedShare * Math.Max(1, rule.Turns)
                    : ImplicitGrantShare,
                "APPLY" or "ADD" => ImplicitGrantShare * Math.Max(1, rule.Amount),
                "COUNTAS" => ImplicitGrantShare,
                // Card-level verbs on gear (wiring audit 2026-11-27): a replay is about one more swing, SWING / RELEASE a share
                // of this or the next swing, CASH a few stored units, roll and strip shaping a small share.
                "RETRIGGER" => ImplicitReplayShare,
                "SWING" => rule.Store == "SPEED" ? rule.Amount / 100.0 * ImplicitSpeedShare : rule.Amount / 100.0,
                "RELEASE" => rule.Amount / 100.0 * 0.5,
                "CASH" or "DETONATE" => ImplicitGrantShare * 3,
                "NEXTROLL" => ImplicitGrantShare * 4,
                "CRITFACE" => ImplicitGrantShare * 3,
                "STRIP" => ImplicitGrantShare,
                // Remaining links (2026-11-28): a rank or boost that lasts the fight (dungeon: about twice), charges, a heal.
                "RANK" => hero.Progression.GetSkillRank(rule.Store) > 0 ? rule.Amount * ImplicitRankShare * ImplicitLastingShare * Span(rule) : 0,
                "AMPLIFY" => rule.Amount / 100.0 * ImplicitAmplifyShare * ImplicitLastingShare * Span(rule),
                "CHARGE" => ImplicitGrantShare * Math.Max(1, Math.Abs(rule.Amount)),
                "HEAL" => ImplicitGrantShare * 2,
                "MUTE" => ImplicitGrantShare * 2,
                // 2026-11-29: moving stores (a STEAL both takes and gives), more max HP for the fight.
                "PURGE" or "PASS" => ImplicitGrantShare * Math.Min(3, Math.Max(1, rule.Amount)),
                "STEAL" => ImplicitGrantShare * 2 * Math.Min(3, Math.Max(1, rule.Amount)),
                // 2026-11-29: rewriting rules is worth about a lasting boost; dungeon verbs a little.
                "DAMAGE" => rule.Percent ? rule.Amount / 100.0 : ImplicitGrantShare * Math.Max(1, rule.Amount / 5.0),
                "PAY" => -ImplicitGrantShare,
                "BLOCK" => ImplicitGrantShare * Math.Max(1, rule.Amount),
                "CLEANSE" or "IMMUNE" => ImplicitGrantShare * 2,
                "REWRITE" or "SHUFFLE" => ImplicitAmplifyShare * 0.3 * ImplicitLastingShare * Span(rule),
                "NEXTROOM" or "SKIPROOM" => ImplicitGrantShare,
                "BUFF" when rule.Store == "MAXHP" => (rule.Percent ? rule.Amount : rule.Amount / 3.0) / 100.0 * ImplicitLastingShare * Span(rule),
                _ => 0
            };
            // AFTER n: a later effect is worth a little less.
            if (rule.After > 0)
                per *= 0.85;
            if (rule.Verb == "NEXT" && rule.IfTag != null)
                per *= strip.Count(a => a.Tags?.Any(t => string.Equals(t, rule.IfTag, StringComparison.OrdinalIgnoreCase)) == true) > 0 ? 1 : 0;
            return per * rate * share * state * weaponValue;
        }
    }
}
