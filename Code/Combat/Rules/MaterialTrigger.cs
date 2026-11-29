using System;
using System.Collections.Concurrent;
using RPGGame.Combat.Events;
using RPGGame.Data;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Materials give gear its trigger (2026-11-29, Documentation/RULE_WIRING.md). A line written on the placeholder event
    /// <c>ONMATERIAL</c> fires on the material's event: on a Bone piece when you take a hit, on Glass when you crit, on
    /// Willow when you combo. A skill node's ONMATERIAL is its branch's material (the Bone branch: take a hit). A piece with
    /// no material (or a node outside a material branch) reads it as ONCONNECT.
    /// <para>This is decoupled from the material currencies (RAGE, GRAZE, ...), which are off by default
    /// (<c>combat.materialCurrencies</c>): a Bone piece's trigger is the take-hit event, not a RAGE mint.</para>
    /// </summary>
    public static class MaterialTrigger
    {
        public const string Token = "ONMATERIAL";
        public const string Fallback = "ONCONNECT";

        private static readonly ConcurrentDictionary<(CrossWireRule, string), CrossWireRule> _bound = new();

        public static bool IsToken(string? when) =>
            when != null && (when.Equals(Token, StringComparison.OrdinalIgnoreCase)
                             || when.StartsWith(Token + ":", StringComparison.OrdinalIgnoreCase));

        /// <summary>The event a material triggers on (ONTAKEHIT for Bone, ...), or null for no known material.</summary>
        public static string? EventOf(string? material)
        {
            if (string.IsNullOrWhiteSpace(material))
                return null;
            var build = MaterialBuildsLoader.FindByMaterial(
                MaterialBuildData.CanonicalMaterialName(ItemMaterialRules.RemapLegacyMaterial(material)));
            if (build == null || string.IsNullOrWhiteSpace(build.WhenToken))
                return null;
            return TriggerEvents.TryGet(build.WhenToken, out var def, out string? arg)
                ? string.IsNullOrEmpty(arg) ? def.Token : def.Token + ":" + arg
                : null;
        }

        /// <summary><paramref name="rule"/> with ONMATERIAL bound to <paramref name="material"/>'s event (else unchanged).</summary>
        public static CrossWireRule Bind(CrossWireRule rule, string? material)
        {
            if (rule.IsPassive || !IsToken(rule.When))
                return rule;
            string when = EventOf(material) ?? Fallback;
            return _bound.GetOrAdd((rule, when), k => Rewrites.WithWhen(k.Item1, k.Item2));
        }

        /// <summary>Material currencies (RAGE, GRAZE, ...: set earns, mints, converts) are on (<c>combat.materialCurrencies</c>).</summary>
        public static bool CurrenciesOn => CurrenciesOverride ?? GameConfiguration.Instance.Combat?.MaterialCurrencies == true;

        /// <summary>Overrides the config switch (tests: the currency subsystem's own tests run with it on).</summary>
        public static bool? CurrenciesOverride { get; set; }
    }
}
