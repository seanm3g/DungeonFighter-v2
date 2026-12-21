using System;
using System.Collections.Generic;
using System.Linq;
using RPGGame.Actions;
using RPGGame.Data;

namespace RPGGame
{
    /// <summary>
    /// Consolidated state for character effects: combo, roll/shield, reroll, action bonuses, next-attack.
    /// Merged from CharacterEffectsComboState, RollAndShieldState, RerollState, ActionBonusState, NextAttackState.
    /// </summary>
    internal class CharacterEffectsState
    {
        internal Character? Owner { get; set; }

        #region Combo
        private int _comboStep;
        /// <summary>Strip position (with lap offsets). Setting it to 0 ends the chain, so <see cref="ChainActionsCompleted"/> resets.</summary>
        public int ComboStep
        {
            get => _comboStep;
            set
            {
                _comboStep = value;
                if (value == 0)
                    ChainActionsCompleted = 0;
            }
        }
        /// <summary>Combo actions completed in the current chain (2026-12-11): drives linear AMP. Counts every landed
        /// combo action, whatever slot routing jumps to; a miss, a non-combo roll or a plain wrap ends the chain (0).</summary>
        public int ChainActionsCompleted { get; set; }
        /// <summary>Stored × 10,000 (integer state; <see cref="ComboAmplifier"/> is the decimal view).</summary>
        public long ComboAmplifierBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(1.0);
        public double ComboAmplifier { get => RPGGame.Combat.FixedMath.FromBp(ComboAmplifierBp); set => ComboAmplifierBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int ComboBonus { get; set; }
        public int TempComboBonus { get; set; }
        public int TempComboBonusTurns { get; set; }
        public bool ComboModeActive { get; set; }
        public int LastComboActionIdx { get; set; } = -1;

        public void SetTempComboBonus(int bonus, int turns) { TempComboBonus = bonus; TempComboBonusTurns = turns; }
        public int ConsumeTempComboBonus()
        {
            int bonus = TempComboBonus;
            if (TempComboBonusTurns > 0) { TempComboBonusTurns--; if (TempComboBonusTurns == 0) TempComboBonus = 0; }
            return bonus;
        }
        public void ActivateComboMode() => ComboModeActive = true;
        public void DeactivateComboMode() => ComboModeActive = false;
        public void ResetCombo() { ComboStep = 0; ComboAmplifier = 1.0; LastComboActionIdx = -1; ComboModeActive = false; }
        public void ClearCombo() { ComboStep = 0; ComboAmplifier = 1.0; LastComboActionIdx = -1; ComboModeActive = false; TempComboBonus = 0; TempComboBonusTurns = 0; }
        #endregion

        #region Material keyword bank (dungeon-run scoped)
        public Dictionary<string, int> MaterialKeywordBank { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Last mint cause for a keyword, e.g. <c>SLAM · ON COMBO</c>. Cleared with the bank.</summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public Dictionary<string, string> MaterialKeywordSources { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public int MaterialConsecutiveConnects { get; set; }

        public void ClearMaterialKeywordBank()
        {
            MaterialKeywordBank.Clear();
            MaterialKeywordSources.Clear();
            MaterialConsecutiveConnects = 0;
        }

        public int GetMaterialKeyword(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return 0;
            return MaterialKeywordBank.TryGetValue(keyword.Trim(), out int v) ? v : 0;
        }

        public List<(string Keyword, int Count)> GetMaterialKeywordCounts()
        {
            var list = new List<(string, int)>();
            foreach (var kv in MaterialKeywordBank.ToArray())
            {
                if (kv.Value > 0)
                    list.Add((kv.Key, kv.Value));
            }
            list.Sort((a, b) => string.Compare(a.Item1, b.Item1, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        public void AddMaterialKeyword(string keyword, int amount)
        {
            if (string.IsNullOrWhiteSpace(keyword) || amount == 0)
                return;
            string key = keyword.Trim().ToUpperInvariant();
            MaterialKeywordBank.TryGetValue(key, out int current);
            int next = Math.Max(0, current + amount);
            MaterialKeywordBank[key] = next;
            if (next <= 0)
                MaterialKeywordSources.Remove(key);
        }

        public void SetMaterialKeywordSource(string keyword, string source)
        {
            if (string.IsNullOrWhiteSpace(keyword) || string.IsNullOrWhiteSpace(source))
                return;
            string key = keyword.Trim().ToUpperInvariant();
            if (GetMaterialKeyword(key) <= 0)
                return;
            MaterialKeywordSources[key] = source.Trim();
        }

        public string GetMaterialKeywordSource(string keyword)
        {
            if (string.IsNullOrWhiteSpace(keyword))
                return "";
            return MaterialKeywordSources.TryGetValue(keyword.Trim(), out string? source) ? source : "";
        }
        #endregion

        #region Roll and shield
        public int TempRollBonus { get; set; }
        public int TempRollBonusTurns { get; set; }
        public int EnemyRollPenalty { get; set; }
        public int EnemyRollPenaltyTurns { get; set; }
        /// <summary>Speed factor while slowed (0.5 = half speed, attack time doubled); 1.0 = not slowed.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="SlowMultiplier"/> is the decimal view).</summary>
        public long SlowMultiplierBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(1.0);
        public double SlowMultiplier { get => RPGGame.Combat.FixedMath.FromBp(SlowMultiplierBp); set => SlowMultiplierBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int SlowTurns { get; set; }
        public bool HasShield { get; set; }
        public int LastShieldReduction { get; set; }
        public int LastArmorAbsorbed { get; set; }
        /// <summary>Stored × 10,000 (integer state; <see cref="LengthReduction"/> is the decimal view).</summary>
        public long LengthReductionBp { get; set; }
        public double LengthReduction { get => RPGGame.Combat.FixedMath.FromBp(LengthReductionBp); set => LengthReductionBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int LengthReductionTurns { get; set; }
        /// <summary>Stored × 10,000 (integer state; <see cref="ComboAmplifierMultiplier"/> is the decimal view).</summary>
        public long ComboAmplifierMultiplierBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(1.0);
        public double ComboAmplifierMultiplier { get => RPGGame.Combat.FixedMath.FromBp(ComboAmplifierMultiplierBp); set => ComboAmplifierMultiplierBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int ComboAmplifierTurns { get; set; }

        public void SetTempRollBonus(int bonus, int turns) { TempRollBonus = bonus; TempRollBonusTurns = turns; }
        public int GetTempRollBonus() => TempRollBonus;
        public int ConsumeTempRollBonus()
        {
            int bonus = TempRollBonus;
            if (TempRollBonusTurns > 0) { TempRollBonusTurns--; if (TempRollBonusTurns == 0) TempRollBonus = 0; }
            return bonus;
        }
        /// <summary>Callers pass a speed <i>reduction</i> (0.5 = 50% slower), as in StatusEffects.Freeze.SpeedReduction.</summary>
        public void ApplySlow(double speedReduction, int duration) { SlowMultiplier = Math.Clamp(1.0 - speedReduction, 0.1, 1.0); SlowTurns = duration; }
        public void ApplyShield() => HasShield = true;
        public bool ConsumeShield() { if (!HasShield) return false; HasShield = false; return true; }
        public void TickRollAndShield(double turnsPassed)
        {
            if (LengthReductionTurns > 0) { LengthReductionTurns = Math.Max(0, LengthReductionTurns - (int)Math.Ceiling(turnsPassed)); if (LengthReductionTurns == 0) LengthReduction = 0.0; }
            if (EnemyRollPenaltyTurns > 0) { EnemyRollPenaltyTurns = Math.Max(0, EnemyRollPenaltyTurns - (int)Math.Ceiling(turnsPassed)); if (EnemyRollPenaltyTurns == 0) EnemyRollPenalty = 0; }
            if (ComboAmplifierTurns > 0) { ComboAmplifierTurns = Math.Max(0, ComboAmplifierTurns - (int)Math.Ceiling(turnsPassed)); if (ComboAmplifierTurns == 0) ComboAmplifierMultiplier = 1.0; }
            if (SlowTurns > 0) { SlowTurns = Math.Max(0, SlowTurns - (int)Math.Ceiling(turnsPassed)); if (SlowTurns == 0) SlowMultiplier = 1.0; }
        }
        public void ClearRollAndShield()
        {
            TempRollBonus = 0; TempRollBonusTurns = 0; EnemyRollPenalty = 0; EnemyRollPenaltyTurns = 0;
            SlowMultiplier = 1.0; SlowTurns = 0; HasShield = false; LastShieldReduction = 0; LastArmorAbsorbed = 0;
            LengthReduction = 0.0; LengthReductionTurns = 0; ComboAmplifierMultiplier = 1.0; ComboAmplifierTurns = 0;
        }
        #endregion

        #region Next turn (legacy one-shot modifiers)
        /// <summary>Stored × 10,000 (integer state; <see cref="NextTurnDamageMultiplier"/> is the decimal view).</summary>
        public long NextTurnDamageMultiplierBp { get; set; } = RPGGame.Combat.FixedMath.ToBp(1.0);
        public double NextTurnDamageMultiplier { get => RPGGame.Combat.FixedMath.FromBp(NextTurnDamageMultiplierBp); set => NextTurnDamageMultiplierBp = RPGGame.Combat.FixedMath.ToBp(value); }
        public int NextTurnStatBonus { get; set; }
        public string NextTurnStatBonusType { get; set; } = "";
        public int NextTurnStatBonusDuration { get; set; }


        public double ConsumeNextTurnDamageMultiplier() { var m = NextTurnDamageMultiplier; NextTurnDamageMultiplier = 1.0; return m; }
        public (int bonus, string statType, int duration) ConsumeNextTurnStatBonus()
        {
            var r = (NextTurnStatBonus, NextTurnStatBonusType, NextTurnStatBonusDuration);
            NextTurnStatBonus = 0; NextTurnStatBonusType = ""; NextTurnStatBonusDuration = 0;
            return r;
        }
        public void ClearNextTurn()
        {
            NextTurnDamageMultiplier = 1.0;
            NextTurnStatBonus = 0;
            NextTurnStatBonusType = "";
            NextTurnStatBonusDuration = 0;
        }
        #endregion

        #region Reroll
        public int RerollCharges { get; set; }
        public bool UsedRerollThisTurn { get; set; }
        public int RerollChargesUsed { get; set; }

        public bool UseReroll() { if (RerollCharges <= 0 || UsedRerollThisTurn) return false; RerollCharges--; UsedRerollThisTurn = true; return true; }
        public void ResetRerollUsage() => UsedRerollThisTurn = false;
        public void ResetRerollCharges() => RerollChargesUsed = 0;
        public int GetRemainingRerollCharges(int totalRerollCharges) => Math.Max(0, totalRerollCharges - RerollChargesUsed);
        public bool UseRerollCharge() { if (RerollCharges <= 0) return false; RerollChargesUsed++; return true; }
        public void ClearReroll() { RerollCharges = 0; UsedRerollThisTurn = false; RerollChargesUsed = 0; }
        #endregion

        #region Cadence bonuses (TURN / ACTION)
        /// <summary>TURN cadence: consumed per roll, apply stat portions only on hit.</summary>
        public List<ActionAttackBonusGroup> TurnBonuses { get; set; } = new List<ActionAttackBonusGroup>();
        /// <summary>ACTION cadence: slot-based. Key = combo slot index; value = bonuses to apply when that slot executes.</summary>
        public Dictionary<int, List<ActionAttackBonusItem>> PendingActionBonusesBySlot { get; set; } = new Dictionary<int, List<ActionAttackBonusItem>>();
        /// <summary>
        /// ACTION cadence: additive bank. Multiple deposits sum by bonus type; the full bank redeems on the next hit+combo.
        /// Miss and non-combo hits leave the bank pending (strip stays updated until a combo lands).
        /// Cleared when the room ends (<see cref="ClearActionBonus"/>).
        /// </summary>
        public List<ActionAttackBonusItem> PendingActionCadenceBonusBank { get; set; } = new List<ActionAttackBonusItem>();
        /// <summary>Number of deposit events stacked into <see cref="PendingActionCadenceBonusBank"/> (for HUD).</summary>
        public int PendingActionCadenceDepositCount { get; set; }
        /// <summary>
        /// Strip / combat recipient for the additive bank. Sticky across miss so bonuses do not rebind to
        /// <see cref="ComboStep"/> after a failed attempt. <c>-1</c> when the bank is empty (or unset).
        /// </summary>
        public int PendingActionCadencePreviewSlot { get; set; } = -1;
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedDamageModPercent"/> is the decimal view).</summary>
        public long ConsumedDamageModPercentBp { get; set; }
        public double ConsumedDamageModPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedDamageModPercentBp); set => ConsumedDamageModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>
        /// The part of <see cref="ConsumedDamageModPercentBp"/> the swinging card's own SWING DAMAGE lines added (display
        /// only: the damage HUD splits "Card bonus" from the banked rest). Cleared with it.
        /// </summary>
        public long ConsumedCardDamageModPercentBp { get; set; }
        public double ConsumedCardDamageModPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedCardDamageModPercentBp); set => ConsumedCardDamageModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>
        /// The card's own SWING CARD lines this swing (2026-12-21): percentage points added to the card's damage % (the CARD
        /// bucket, e.g. a 140% card at +30 deals 170%), not to the increased bucket. Cleared with the other consumed mods.
        /// </summary>
        public long ConsumedCardBucketPercentBp { get; set; }
        public double ConsumedCardBucketPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedCardBucketPercentBp); set => ConsumedCardBucketPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedSpeedModPercent"/> is the decimal view).</summary>
        public long ConsumedSpeedModPercentBp { get; set; }
        public double ConsumedSpeedModPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedSpeedModPercentBp); set => ConsumedSpeedModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>
        /// SPEED_MOD the last swing used, kept past <see cref="ClearConsumedModifierBonuses"/>: the action flow clears
        /// consumed mods when the swing resolves, and the swing's duration is computed after that.
        /// </summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="LastSwingSpeedModPercent"/> is the decimal view).</summary>
        public long LastSwingSpeedModPercentBp { get; set; }
        public double LastSwingSpeedModPercent { get => RPGGame.Combat.FixedMath.FromBp(LastSwingSpeedModPercentBp); set => LastSwingSpeedModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedMultiHitMod"/> is the decimal view).</summary>
        public long ConsumedMultiHitModBp { get; set; }
        public double ConsumedMultiHitMod { get => RPGGame.Combat.FixedMath.FromBp(ConsumedMultiHitModBp); set => ConsumedMultiHitModBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedAmpModPercent"/> is the decimal view).</summary>
        public long ConsumedAmpModPercentBp { get; set; }
        public double ConsumedAmpModPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedAmpModPercentBp); set => ConsumedAmpModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Stored × 10,000: this swing's granted stat damage boost % (GRANT STATDMG n% FOR rolls / slots).</summary>
        public long ConsumedStatDamageModPercentBp { get; set; }
        public double ConsumedStatDamageModPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedStatDamageModPercentBp); set => ConsumedStatDamageModPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Skill-tree AMP % this swing: multiplies the combo multiplier as-is (does not lift openers to the TEC amp).</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedSkillAmpPercent"/> is the decimal view).</summary>
        public long ConsumedSkillAmpPercentBp { get; set; }
        public double ConsumedSkillAmpPercent { get => RPGGame.Combat.FixedMath.FromBp(ConsumedSkillAmpPercentBp); set => ConsumedSkillAmpPercentBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Flat weapon damage from consumed WEAPON_DAMAGE cadence bonuses this swing.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedWeaponDamageFlat"/> is the decimal view).</summary>
        public long ConsumedWeaponDamageFlatBp { get; set; }
        public double ConsumedWeaponDamageFlat { get => RPGGame.Combat.FixedMath.FromBp(ConsumedWeaponDamageFlatBp); set => ConsumedWeaponDamageFlatBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>Flat weapon speed points from consumed WEAPON_SPEED (each point ≈ −0.1 weapon time mult).</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="ConsumedWeaponSpeedFlat"/> is the decimal view).</summary>
        public long ConsumedWeaponSpeedFlatBp { get; set; }
        public double ConsumedWeaponSpeedFlat { get => RPGGame.Combat.FixedMath.FromBp(ConsumedWeaponSpeedFlatBp); set => ConsumedWeaponSpeedFlatBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>WEAPON_SPEED the last swing used, kept past <see cref="ClearConsumedModifierBonuses"/> for the same reason as <see cref="LastSwingSpeedModPercent"/>.</summary>
        /// <summary>Stored × 10,000 (integer state; <see cref="LastSwingWeaponSpeedFlat"/> is the decimal view).</summary>
        public long LastSwingWeaponSpeedFlatBp { get; set; }
        public double LastSwingWeaponSpeedFlat { get => RPGGame.Combat.FixedMath.FromBp(LastSwingWeaponSpeedFlatBp); set => LastSwingWeaponSpeedFlatBp = RPGGame.Combat.FixedMath.ToBp(value); }
        /// <summary>TURN bonuses consumed this roll; apply stat bonuses on hit, then clear.</summary>
        public List<ActionAttackBonusItem> ConsumedTurnBonusesThisRoll { get; set; } = new List<ActionAttackBonusItem>();

        public void AddActionAttackBonuses(ActionAttackBonuses? bonuses, Action? sourceAction = null)
        {
            if (bonuses?.BonusGroups == null) return;
            foreach (var group in bonuses.BonusGroups)
            {
                var ct = CadenceKeywords.NormalizeCadenceType(
                    string.IsNullOrEmpty(group.CadenceType) ? group.Keyword : group.CadenceType);
                var cloned = CloneBonusGroup(group, sourceAction);
                cloned.CadenceType = ct;
                cloned.Keyword = ct;
                if (CadenceKeywords.IsTurn(ct))
                    TurnBonuses.Add(cloned);
                // ACTION cadence: deposited in ActionExecutionFlow (PendingActionCadenceBonusBank)
            }
        }

        private static ActionAttackBonusGroup CloneBonusGroup(ActionAttackBonusGroup group, Action? sourceAction)
        {
            int count = group.Count;
            if (sourceAction != null && ActionCadenceDurationResolver.IsKeywordCadenceGroup(group))
            {
                int requested = ActionCadenceDurationResolver.GetRequestedLayerCount(sourceAction, group);
                if (requested > 0)
                    count = requested;
            }
            if (count <= 0)
                count = 1;

            return new ActionAttackBonusGroup
            {
                Keyword = group.Keyword,
                CadenceType = group.CadenceType,
                Count = count,
                DurationType = group.DurationType,
                Timing = CadenceTiming.CloneOrNull(group.Timing),
                Total = count,
                Bonuses = group.Bonuses == null
                    ? new List<ActionAttackBonusItem>()
                    : group.Bonuses.Select(b => new ActionAttackBonusItem { Type = b.Type, Value = b.Value }).ToList()
            };
        }
        public void ClearConsumedModifierBonuses()
        {
            ConsumedDamageModPercent = 0;
            ConsumedCardDamageModPercent = 0;
            ConsumedCardBucketPercent = 0;
            ConsumedSpeedModPercent = 0;
            ConsumedMultiHitMod = 0;
            ConsumedAmpModPercent = 0;
            ConsumedStatDamageModPercent = 0;
            ConsumedSkillAmpPercent = 0;
            ConsumedWeaponDamageFlat = 0;
            ConsumedWeaponSpeedFlat = 0;
        }
        public void AccumulateConsumedModifierBonuses(List<ActionAttackBonusItem>? bonuses)
        {
            if (bonuses == null) return;
            foreach (var b in bonuses)
            {
                switch ((b.Type ?? "").ToUpper())
                {
                    case "SPEED_MOD": ConsumedSpeedModPercent += b.Value; break;
                    case "DAMAGE_MOD": ConsumedDamageModPercent += b.Value; break;
                    case "MULTIHIT_MOD": ConsumedMultiHitMod += b.Value; break;
                    case "AMP_MOD": ConsumedAmpModPercent += b.Value; break;
                    case "STATDMG_MOD": ConsumedStatDamageModPercent += b.Value; break;
                    case "WEAPON_DAMAGE": ConsumedWeaponDamageFlat += b.Value; break;
                    case "WEAPON_SPEED": ConsumedWeaponSpeedFlat += b.Value; break;
                }
            }
        }
        /// <summary>Builds SPEED_MOD / DAMAGE_MOD / MULTIHIT_MOD / AMP_MOD / WEAPON_* items from hero or enemy fields on <paramref name="action"/>.</summary>
        internal static List<ActionAttackBonusItem> BuildModifierBonusesFromActionFields(Action? action, bool useEnemySpreadsheetMods)
        {
            var bonuses = new List<ActionAttackBonusItem>();
            if (action == null) return bonuses;
            string speed = useEnemySpreadsheetMods ? action.EnemySpeedMod : action.SpeedMod;
            string damage = useEnemySpreadsheetMods ? action.EnemyDamageMod : action.DamageMod;
            string multi = useEnemySpreadsheetMods ? action.EnemyMultiHitMod : action.MultiHitMod;
            string amp = useEnemySpreadsheetMods ? action.EnemyAmpMod : action.AmpMod;
            string weaponSpeed = useEnemySpreadsheetMods ? action.EnemyWeaponSpeedMod : action.WeaponSpeedMod;
            string weaponDamage = useEnemySpreadsheetMods ? action.EnemyWeaponDamageMod : action.WeaponDamageMod;
            bool hasSpeed = !string.IsNullOrWhiteSpace(speed);
            bool hasDamage = !string.IsNullOrWhiteSpace(damage);
            bool hasMultiHit = !string.IsNullOrWhiteSpace(multi);
            bool hasAmp = !string.IsNullOrWhiteSpace(amp);
            if (hasSpeed && ModifierParser.ParsePercent(speed) is { } sv) bonuses.Add(new ActionAttackBonusItem { Type = "SPEED_MOD", Value = sv * 100.0 });
            if (hasDamage && ModifierParser.ParsePercent(damage) is { } dv) bonuses.Add(new ActionAttackBonusItem { Type = "DAMAGE_MOD", Value = dv * 100.0 });
            if (hasMultiHit && ModifierParser.ParseValue(multi) is { } mv) bonuses.Add(new ActionAttackBonusItem { Type = "MULTIHIT_MOD", Value = mv });
            if (hasAmp && ModifierParser.ParsePercent(amp) is { } av) bonuses.Add(new ActionAttackBonusItem { Type = "AMP_MOD", Value = av * 100.0 });
            if (!string.IsNullOrWhiteSpace(weaponSpeed) && ModifierParser.ParseValue(weaponSpeed) is { } ws)
                bonuses.Add(new ActionAttackBonusItem { Type = "WEAPON_SPEED", Value = ws });
            if (!string.IsNullOrWhiteSpace(weaponDamage) && ModifierParser.ParseValue(weaponDamage) is { } wd)
                bonuses.Add(new ActionAttackBonusItem { Type = "WEAPON_DAMAGE", Value = wd });
            return bonuses;
        }

        /// <summary>
        /// ACTION-cadence <see cref="ActionAttackBonuses"/> already banks SPEED/DAMAGE/MULTIHIT/AMP mods.
        /// Sheet columns (<c>multiHitMod</c>, etc.) mirror the same grant for editor/sheets compatibility —
        /// do not also enqueue them onto the next combo slot or they stack (e.g. RAPID STRIKE +1 → +2).
        /// </summary>
        internal static HashSet<string> GetActionCadenceSheetModTypesCoveredByBonuses(Action? action)
        {
            var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (action?.ActionAttackBonuses?.BonusGroups == null)
                return covered;

            foreach (var group in action.ActionAttackBonuses.BonusGroups)
            {
                if (group?.Bonuses == null || group.Bonuses.Count == 0)
                    continue;
                var ct = CadenceKeywords.NormalizeCadenceType(
                    string.IsNullOrEmpty(group.CadenceType) ? group.Keyword : group.CadenceType);
                if (!CadenceKeywords.IsAction(ct))
                    continue;
                foreach (var b in group.Bonuses)
                {
                    string t = (b.Type ?? "").Trim().ToUpperInvariant();
                    if (t is "SPEED_MOD" or "DAMAGE_MOD" or "MULTIHIT_MOD" or "AMP_MOD" or "WEAPON_SPEED" or "WEAPON_DAMAGE")
                        covered.Add(t);
                }
            }

            return covered;
        }

        /// <summary>
        /// Adds modifier bonuses from an action (hero fields by default; enemy AD–AG when <paramref name="useEnemySpreadsheetMods"/>).
        /// When <paramref name="nextComboSlot"/> is provided, adds to that combo slot pending queue.
        /// </summary>
        public void AddModifierBonusesFromAction(Action? action, int? nextComboSlot = null, bool useEnemySpreadsheetMods = false, Character? owner = null)
        {
            if (action == null) return;
            if (!useEnemySpreadsheetMods && CadenceKeywords.IsAction(action.Cadence) && !nextComboSlot.HasValue)
                return;
            var bonuses = BuildModifierBonusesFromActionFields(action, useEnemySpreadsheetMods);
            bonuses = Actions.Conditional.ActionTriggerOwnership.FilterOutOwnedSheetMods(
                action, bonuses, useEnemySpreadsheetMods);
            if (!useEnemySpreadsheetMods && bonuses.Count > 0)
            {
                var covered = GetActionCadenceSheetModTypesCoveredByBonuses(action);
                if (covered.Count > 0)
                    bonuses = bonuses.Where(b => !covered.Contains((b.Type ?? "").Trim())).ToList();
            }
            if (bonuses.Count == 0) return;
            // Q7: a crit amplifies the action's sheet modifiers (owner is the hero resolving the swing).
            if (CritAmplifier.For(owner) is > 1 and int critMult)
                bonuses = CadenceTiming.Scale(bonuses, critMult);

            if (nextComboSlot.HasValue)
            {
                AddPendingActionBonuses(nextComboSlot.Value, bonuses);
                return;
            }

            if (owner != null && (CadenceKeywords.IsFight(action.Cadence) || CadenceKeywords.IsDungeon(action.Cadence)))
            {
                int stackTimes = action.ComboBonusDuration > 0 ? action.ComboBonusDuration : 1;
                CadenceScopedBuffApplicator.DepositToScope(owner, CadenceKeywords.Normalize(action.Cadence), bonuses, stackTimes);
                return;
            }

            int count = action.Advanced?.StatBonusDuration > 0 ? action.Advanced.StatBonusDuration : (action.Advanced?.RollBonusDuration > 0 ? action.Advanced.RollBonusDuration : 1);
            if (count <= 0) count = 1;
            var group = new ActionAttackBonusGroup
            {
                Keyword = CadenceKeywords.Turn,
                CadenceType = CadenceKeywords.Turn,
                Count = count,
                Bonuses = bonuses
            };
            TurnBonuses.Add(group);
        }
        /// <param name="action">The swing taking the bonuses: groups with <see cref="CadenceTiming.IfTag"/> wait (no payout,
        /// no countdown) until an action with that tag rolls. Null = no tag gate check (legacy callers).</param>
        public List<ActionAttackBonusItem> GetAndConsumeTurnBonuses(Action? action = null)
        {
            var result = new List<ActionAttackBonusItem>();
            var toRemove = new List<ActionAttackBonusGroup>();
            foreach (var group in TurnBonuses.ToArray())
            {
                if (group.Count <= 0 || group.Bonuses == null) continue;
                if (group.Timing != null && !group.Timing.TagGateHolds(action, Owner)) continue;
                result.AddRange(TurnPayload(group));
                group.Elapsed++;
                // Delay rolls (timing.delay) don't spend the duration.
                if (group.Elapsed > (group.Timing?.Delay ?? 0))
                    group.Count--;
                if (group.Count <= 0) toRemove.Add(group);
            }
            foreach (var g in toRemove) TurnBonuses.Remove(g);
            return result;
        }
        public List<ActionAttackBonusItem> PeekTurnBonuses(Action? action = null) { var r = new List<ActionAttackBonusItem>(); foreach (var g in SnapshotTurnBonuses()) { if (g?.Bonuses != null && (g.Timing == null || action == null && string.IsNullOrWhiteSpace(g.Timing.IfTag) || action != null && g.Timing.TagGateHolds(action, Owner))) r.AddRange(TurnPayload(g)); } return r; }

        /// <summary>
        /// What <paramref name="group"/> gives on its next roll: nothing while delayed (timing.delay) or off-beat (timing.every);
        /// ramp / decay scale by the application index; plain groups give their bonuses as-is.
        /// </summary>
        internal static List<ActionAttackBonusItem> TurnPayload(ActionAttackBonusGroup group)
        {
            var t = group.Timing;
            if (t == null)
                return group.Bonuses ?? new List<ActionAttackBonusItem>();
            int roll = group.Elapsed + 1;
            if (roll <= t.Delay)
                return new List<ActionAttackBonusItem>();
            int k = roll - t.Delay;
            if (t.Every > 1 && k % t.Every != 0)
                return new List<ActionAttackBonusItem>();
            int total = group.Total > 0 ? group.Total : Math.Max(1, group.Count + k - 1);
            double factor = t.ShapeFactor(t.Every > 1 ? k / t.Every : k, t.Every > 1 ? Math.Max(1, total / t.Every) : total);
            return factor == 1 ? group.Bonuses ?? new List<ActionAttackBonusItem>() : CadenceTiming.Scale(group.Bonuses, factor);
        }

        /// <summary>
        /// RELEASE: every queued TURN grant pays all its remaining rolls now (tag waits ignored), and every strip-slot grant
        /// waiting on another slot moves here; values × <paramref name="multiplier"/>. The queues are emptied.
        /// </summary>
        public List<ActionAttackBonusItem> ReleaseQueuedBonuses(double multiplier, int currentSlot)
        {
            var result = new List<ActionAttackBonusItem>();
            foreach (var group in TurnBonuses.ToArray())
            {
                if (group?.Bonuses == null || group.Count <= 0)
                    continue;
                var probe = new ActionAttackBonusGroup
                {
                    Bonuses = group.Bonuses, Timing = group.Timing, Total = group.Total, Count = group.Count
                };
                int elapsed = group.Elapsed;
                int left = group.Count + Math.Max(0, (group.Timing?.Delay ?? 0) - elapsed);
                for (int k = 0; k < left; k++)
                {
                    probe.Elapsed = elapsed + k;
                    result.AddRange(TurnPayload(probe));
                }
            }
            TurnBonuses.Clear();
            foreach (int slot in PendingActionBonusesBySlot.Keys.ToArray())
            {
                if (slot == currentSlot)
                    continue;
                result.AddRange(PendingActionBonusesBySlot[slot]);
                PendingActionBonusesBySlot.Remove(slot);
            }
            return multiplier == 1 ? result : CadenceTiming.Scale(result, multiplier);
        }

        /// <summary>A miss ends TURN grants marked timing.untilMiss.</summary>
        public void BreakTurnBonusesOnMiss() =>
            TurnBonuses.RemoveAll(g => g?.Timing?.UntilMiss == true);

        /// <summary>
        /// Copy of the TURN groups for readers. Combat mutates <see cref="TurnBonuses"/> off the UI thread;
        /// List.ToArray copies without an enumerator, so a concurrent add/remove can't throw mid-read.
        /// </summary>
        public ActionAttackBonusGroup[] SnapshotTurnBonuses() => TurnBonuses.ToArray();
        public void ClearActionBonus()
        {
            TurnBonuses.Clear();
            PendingActionBonusesBySlot.Clear();
            PendingActionCadenceBonusBank.Clear();
            PendingActionCadenceDepositCount = 0;
            PendingActionCadencePreviewSlot = -1;
            ConsumedDamageModPercent = 0;
            ConsumedCardDamageModPercent = 0;
            ConsumedCardBucketPercent = 0;
            ConsumedSpeedModPercent = 0;
            ConsumedMultiHitMod = 0;
            ConsumedAmpModPercent = 0;
            ConsumedStatDamageModPercent = 0;
            ConsumedSkillAmpPercent = 0;
            ConsumedWeaponDamageFlat = 0;
            ConsumedWeaponSpeedFlat = 0;
        }
        public void AddPendingActionBonuses(int slot, List<ActionAttackBonusItem> bonuses)
        {
            if (bonuses == null || bonuses.Count == 0) return;
            if (!PendingActionBonusesBySlot.ContainsKey(slot)) PendingActionBonusesBySlot[slot] = new List<ActionAttackBonusItem>();
            PendingActionBonusesBySlot[slot].AddRange(bonuses);
        }
        public List<ActionAttackBonusItem> ConsumePendingActionBonusesForSlot(int slot)
        {
            if (!PendingActionBonusesBySlot.TryGetValue(slot, out var list) || list == null) return new List<ActionAttackBonusItem>();
            var result = new List<ActionAttackBonusItem>(list);
            PendingActionBonusesBySlot.Remove(slot);
            return result;
        }
        public List<ActionAttackBonusItem> GetPendingActionBonusesForSlot(int slot)
        {
            return PendingActionBonusesBySlot.TryGetValue(slot, out var list) ? new List<ActionAttackBonusItem>(list) : new List<ActionAttackBonusItem>();
        }
        /// <summary>Snapshot of slot keys (not the live key view) so HUD reads can't race combat writes.</summary>
        public IEnumerable<int> GetPendingActionBonusSlots() => PendingActionBonusesBySlot.Keys.ToArray();
        public void ClearPendingActionBonuses()
        {
            PendingActionBonusesBySlot.Clear();
            PendingActionCadenceBonusBank.Clear();
            PendingActionCadenceDepositCount = 0;
            PendingActionCadencePreviewSlot = -1;
        }

        /// <summary>Adds ACTION cadence bonuses to the additive bank (one deposit).</summary>
        public void AddPendingActionBonusesNextHeroRoll(List<ActionAttackBonusItem>? bonuses, int? previewSlot = null) =>
            AccumulatePendingActionCadenceBank(bonuses, 1, previewSlot);

        /// <summary>Legacy name: one additive deposit.</summary>
        public void EnqueuePendingActionCadenceLayer(List<ActionAttackBonusItem>? bonuses, int? previewSlot = null) =>
            AccumulatePendingActionCadenceBank(bonuses, 1, previewSlot);

        /// <summary>
        /// Merges bonuses into the ACTION bank. <paramref name="stackTimes"/> multiplies each value
        /// (spreadsheet duration on a single grant).
        /// When <paramref name="previewSlot"/> is set, sticks strip/combat attribution to that combo index
        /// so miss resetting <see cref="ComboStep"/> does not move the bank to another card.
        /// </summary>
        public void AccumulatePendingActionCadenceBank(List<ActionAttackBonusItem>? bonuses, int stackTimes = 1, int? previewSlot = null)
        {
            if (bonuses == null || bonuses.Count == 0 || stackTimes < 1) return;
            ActionCadenceBonusBank.MergeAdditively(PendingActionCadenceBonusBank, bonuses, stackTimes);
            PendingActionCadenceDepositCount += stackTimes;
            if (previewSlot.HasValue && previewSlot.Value >= 0)
                PendingActionCadencePreviewSlot = previewSlot.Value;
        }

        public bool HasPendingActionCadenceBank() => PendingActionCadenceBonusBank.Count > 0;

        /// <summary>
        /// Combo-strip index that should show/apply the additive bank.
        /// Falls back to <paramref name="comboStepFallback"/> when no sticky slot was recorded.
        /// </summary>
        public int GetActionCadenceBankPaintSlot(int comboStepFallback, int actionCount)
        {
            if (actionCount <= 0)
                return 0;
            if (PendingActionCadencePreviewSlot >= 0)
                return PendingActionCadencePreviewSlot % actionCount;
            return ((comboStepFallback % actionCount) + actionCount) % actionCount;
        }

        /// <summary>
        /// Strip / MH / amp preview: bank paints on the sticky recipient (or ComboStep when unset).
        /// </summary>
        public bool SlotShowsActionCadenceBank(int comboSlot, int comboStepFallback, int actionCount) =>
            HasPendingActionCadenceBank()
            && comboSlot == GetActionCadenceBankPaintSlot(comboStepFallback, actionCount);

        /// <summary>
        /// Combat roll peek: sticky slot must match the executed action; unset sticky keeps legacy next-roll peek.
        /// </summary>
        public bool ShouldPeekActionCadenceBankForExecutedSlot(int comboSlot) =>
            HasPendingActionCadenceBank()
            && (PendingActionCadencePreviewSlot < 0 || PendingActionCadencePreviewSlot == comboSlot);

        /// <summary>Peek the full additive ACTION bank (roll help until hit+combo redeems; miss keeps pending).</summary>
        public List<ActionAttackBonusItem> PeekPendingActionBonusesNextHeroRoll() =>
            ActionCadenceBonusBank.Copy(PendingActionCadenceBonusBank);

        /// <summary>Index 0 returns the bank; higher indices are empty (legacy FIFO API).</summary>
        public List<ActionAttackBonusItem> PeekPendingActionCadenceLayerAt(int layerIndex)
        {
            if (layerIndex != 0) return new List<ActionAttackBonusItem>();
            return PeekPendingActionBonusesNextHeroRoll();
        }

        /// <summary>Deposit count for HUD (how many times the bank was charged).</summary>
        public int GetPendingActionCadenceLayerCount() => PendingActionCadenceDepositCount;

        /// <summary>Redeems the full ACTION bank on hit+combo.</summary>
        public List<ActionAttackBonusItem> ConsumePendingActionBonusesNextHeroRoll()
        {
            var result = ActionCadenceBonusBank.Copy(PendingActionCadenceBonusBank);
            PendingActionCadenceBonusBank.Clear();
            PendingActionCadenceDepositCount = 0;
            PendingActionCadencePreviewSlot = -1;
            return result;
        }
        public void SetConsumedTurnBonusesThisRoll(List<ActionAttackBonusItem> bonuses) { ConsumedTurnBonusesThisRoll = bonuses ?? new List<ActionAttackBonusItem>(); }
        public List<ActionAttackBonusItem> GetAndClearConsumedTurnBonusesThisRoll() { var r = ConsumedTurnBonusesThisRoll; ConsumedTurnBonusesThisRoll = new List<ActionAttackBonusItem>(); return r; }

        private static double SumBonusValuesOfType(IEnumerable<ActionAttackBonusItem>? items, string typeUpper)
        {
            if (items == null)
                return 0;
            double sum = 0;
            foreach (var b in items)
            {
                if (string.Equals(b.Type, typeUpper, StringComparison.OrdinalIgnoreCase))
                    sum += b.Value;
            }
            return sum;
        }

        /// <summary>
        /// HUD / tooltips: AMP_MOD (percent points) that will apply on the hero's next damage roll
        /// (same sources as <see cref="ActionExecutionFlow"/> roll prep: slot pending + FIFO + TURN peeks).
        /// </summary>
        public static double PeekSheetAmpModPercentQueuedForNextHeroDamageRoll(Character character)
        {
            double sum = 0;
            var comboActions = character.GetComboActions();
            if (comboActions != null && comboActions.Count > 0)
            {
                int slot = character.ComboStep % comboActions.Count;
                sum += SumBonusValuesOfType(character.Effects.GetPendingActionBonusesForSlot(slot), "AMP_MOD");
            }
            sum += SumBonusValuesOfType(character.Effects.PeekPendingActionBonusesNextHeroRoll(), "AMP_MOD");
            sum += SumBonusValuesOfType(character.Effects.PeekTurnBonuses(), "AMP_MOD");
            sum += SumBonusValuesOfType(character.FightCadenceBuffs.CopyBonuses(), "AMP_MOD");
            sum += SumBonusValuesOfType(character.DungeonCadenceBuffs.CopyBonuses(), "AMP_MOD");
            return sum;
        }

        /// <summary>
        /// HUD: queued TURN stat bonuses (e.g. EXTRA EFFORT's +5 STR) that apply on the hero's next roll.
        /// Shown on the stats panel from the moment the action grants them; on the roll itself they are
        /// consumed into the temp stat bonus, so they are never counted twice.
        /// <paramref name="code"/> is STR / AGI / TEC (or TECH) / INT.
        /// </summary>
        public static int PeekQueuedTurnStatBonus(Character character, string code)
        {
            if (character == null || character is Enemy) return 0;
            string want = code == "TEC" ? DynamicAttributeCategoryResolver.CodeTechnique : code;
            int sum = 0;
            foreach (var b in character.Effects.PeekTurnBonuses())
            {
                string type = (b.Type ?? "").ToUpperInvariant();
                if (!DynamicAttributeCategoryResolver.IsStatOrDynamicCategoryType(type)) continue;
                string concrete = DynamicAttributeCategoryResolver.ResolveStatBonusTypeToConcreteCode(character, type);
                if (string.Equals(concrete, want, StringComparison.OrdinalIgnoreCase))
                    sum += (int)b.Value;
            }
            return sum;
        }

        /// <summary>HUD: DAMAGE_MOD (percent points) on the enemy's next attack-roll FIFO head.</summary>
        public static double PeekSheetDamageModPercentQueuedForNextEnemyAttack(Enemy enemy) =>
            SumBonusValuesOfType(enemy.Effects.PeekPendingActionBonusesNextHeroRoll(), "DAMAGE_MOD");

        #endregion
    }
}
