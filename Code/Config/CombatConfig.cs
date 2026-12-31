using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame
{
    /// <summary>
    /// Combat system configuration
    /// </summary>
    public class CombatConfig
    {
        /// <summary>Used when tuning JSON omits or zeroes base attack time (seconds per attack baseline before agility/weapon).</summary>
        public const double DefaultBaseAttackTimeSeconds = 8.0;

        /// <summary>Floor for final attack time when tuning omits or zeroes <see cref="MinimumAttackTime"/>.</summary>
        public const double DefaultMinimumAttackTimeSeconds = 0.1;

        public int CriticalHitThreshold { get; set; }
        public double CriticalHitMultiplier { get; set; }

        /// <summary>
        /// Rebuild 1.5 (D2.5): a crit amplifies the action's effects as well as its damage. Each status the action
        /// applies lands <see cref="CritEffectApplications"/> times (the crit multiplier, rounded: ×2 → twice).
        /// False = statuses land once on a crit, as before.
        /// </summary>
        public bool CritAmplifiesEffects { get; set; } = true;

        /// <summary>How many times a crit applies each of the action's statuses (1 when <see cref="CritAmplifiesEffects"/> is off).</summary>
        public int CritEffectApplications =>
            CritAmplifiesEffects ? Math.Clamp((int)Math.Round(CriticalHitMultiplier > 0 ? CriticalHitMultiplier : 2.0), 1, 4) : 1;
        public int MinimumDamage { get; set; }
        public int PlayerBaseArmor { get; set; }
        /// <summary>Hero armor gained per level (default 0: armor comes only from gear and other sources).</summary>
        public int PlayerArmorPerLevel { get; set; }
        public int MaximumDamageCap { get; set; } = 999;
        /// <summary>Raw-damage cap for enemy attacks; 0 = use <see cref="MaximumDamageCap"/> (lets the late damage curve scale past the hero cap).</summary>
        public int EnemyMaximumDamageCap { get; set; }
        /// <summary>
        /// Scales attribute damage: floor((STR + Primary) × scale). Default 0.05 so base-10 stats contribute 1.
        /// </summary>
        public double AttributeDamageScale { get; set; } = 0.05;
        /// <summary>
        /// Hero damage × (1 + STR × this), uncapped (0.0167 ≈ +1% per point at STR 40, matching AGI's speed per point).
        /// When &gt; 0 heroes get no flat attribute damage (<see cref="AttributeDamageScale"/>).
        /// 0 = legacy: floor((STR + primary) × AttributeDamageScale) flat. The STR / INT stat cap and its overflow share
        /// were removed 2026-11-18 (old patches' strengthDamageMaxStat / strengthOverflowEfficiency keys are ignored).
        /// </summary>
        public double StrengthDamagePerPoint { get; set; }
        /// <summary>
        /// STR damage curve (2026-12-18), heroes and enemies: when above 0 (and <see cref="StrengthDamagePerPoint"/> is
        /// above 0), the multiplier is 1 + <see cref="StrengthCurveMaxBonus"/> × (1 − (1 − S ÷ <see cref="StrengthCurveEnd"/>)^power)
        /// × stat damage boost, with S = STR + primary. Early points give the most; points past the end give nothing.
        /// The first point is worth MaxBonus × power ÷ End. 0 = linear (1 + S × <see cref="StrengthDamagePerPoint"/>).
        /// </summary>
        public double StrengthCurvePower { get; set; }
        /// <summary>STR + primary where the STR curve gives its last damage.</summary>
        public int StrengthCurveEnd { get; set; } = 1000;
        /// <summary>Damage multiplier bonus the STR curve gives at <see cref="StrengthCurveEnd"/> (8 = ×9).</summary>
        public double StrengthCurveMaxBonus { get; set; } = 8;
        /// <summary>
        /// Material converts pay a percent of the hit instead of flat damage: each banked currency adds the action's
        /// <c>materialScale</c> × this percent of the hit (e.g. materialScale 5 × 1.0 = +5% per currency). 0 = legacy flat
        /// +materialScale damage per currency, which falls behind as hit damage grows with level.
        /// </summary>
        public double MaterialConvertPercentPerUnit { get; set; }
        /// <summary>
        /// Percent mode only: % of the hit per banked unit, by currency (RAGE, CRISIS, CONTACT …). Overrides the action's
        /// materialScale × <see cref="MaterialConvertPercentPerUnit"/>, because mint rates differ by orders of magnitude
        /// (CONTACT mints every connect, TROPHY once per kill).
        /// </summary>
        public Dictionary<string, double> MaterialConvertPercentByKeyword { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Most banked currency a convert counts (0 = no cap). The convert still spends the whole bank.</summary>
        public int MaterialConvertMaxUnits { get; set; }
        /// <summary>
        /// False = converts pay no damage: the spent bank becomes the material class's primary attribute only
        /// (<see cref="MaterialConvertPrimaryStatPerUnit"/>). True (default) keeps the percent/flat damage payout.
        /// </summary>
        public bool MaterialConvertPaysDamage { get; set; } = true;
        /// <summary>
        /// Mint per trigger at 5 pieces = feed count × this (0 = legacy feed × feed, i.e. 25 at 5 pieces).
        /// </summary>
        public int MaterialFiveStackMintMultiplier { get; set; }

        /// <summary>
        /// Two worn pieces of a material add its convert card to the hero's pool. User 2026-12-30: off in the draft patch.
        /// Off with the three per-piece tables below empty = a matching set gives nothing and the set display is hidden
        /// (<see cref="MaterialSetController.SetsEnabled"/>).
        /// </summary>
        public bool MaterialSetCards { get; set; } = true;

        /// <summary>
        /// Hero swing speed % per worn piece of a material, once its set is unlocked (2+ pieces), e.g. Iron 6 → +30% at
        /// 5 pieces. Applied with the set-bonus speed % (swing time ÷ (1 + % / 100)). Empty = off.
        /// </summary>
        public Dictionary<string, double> MaterialSetSpeedPercentPerPiece { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Incoming damage reduction % per worn piece of a material once its set is unlocked (shares the fight-mint cap).</summary>
        public Dictionary<string, double> MaterialSetDamageReductionPercentPerPiece { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>
        /// Attribute points per worn piece of a material once its set is unlocked, in the material's class stat
        /// (Barbarian materials STR, Warrior AGI, Rogue TEC, Wizard INT). Empty = off.
        /// </summary>
        public Dictionary<string, double> MaterialSetAttributePerPiece { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>
        /// Converts also pay the hero's primary attribute: points per unit of currency the convert spends, for the rest of
        /// the fight (fight cadence buff), so a payoff builds the hero and not only one hit. Empty = off.
        /// </summary>
        public Dictionary<string, double> MaterialConvertPrimaryStatPerUnit { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Most primary attribute converts can add in one fight (0 = no cap).</summary>
        public int MaterialConvertPrimaryStatMaxPerFight { get; set; }
        /// <summary>
        /// Hero swing speed % per unit of a currency minted this fight (e.g. TRIUMPH on combo end). Counts what was earned,
        /// so a convert spending the bank keeps it. Empty = off.
        /// </summary>
        public Dictionary<string, double> MaterialFightMintSpeedPercentPerUnit { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Cap on the total speed % from <see cref="MaterialFightMintSpeedPercentPerUnit"/> (0 = no cap).</summary>
        public double MaterialFightMintSpeedMaxPercent { get; set; }
        /// <summary>
        /// Incoming damage reduction % per unit of a currency minted this fight (e.g. RAGE, minted when hit), so it grows
        /// with the attacks taken; a convert spending the bank keeps it. Empty = off.
        /// </summary>
        public Dictionary<string, double> MaterialFightMintDamageReductionPercentPerUnit { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>Cap on the total reduction % from <see cref="MaterialFightMintDamageReductionPercentPerUnit"/> (0 = 90).</summary>
        public double MaterialFightMintDamageReductionMaxPercent { get; set; }

        /// <summary>
        /// Overflow: a hero whose swing would be faster than <see cref="MinimumAttackTime"/> turns the excess into damage,
        /// damage × (1 + this × (minimum / raw time − 1)). 0 = off (speed past the floor is wasted).
        /// </summary>
        public double SpeedOverflowDamageEfficiency { get; set; }
        /// <summary>
        /// Hero damage on retrigger (encore) swings, which re-resolve late strip slots at their full AMP. 0 or less = 1.0 (legacy).
        /// </summary>
        public double RetriggerDamageMultiplier { get; set; }
        public double GetRetriggerDamageMultiplier() => RetriggerDamageMultiplier > 0 ? RetriggerDamageMultiplier : 1.0;
        /// <summary>Overflow: each hero AGI above <see cref="AgilityMax"/> makes the raw swing this much faster (0.01 = 1%). 0 = AGI stops at the max.</summary>
        public double AgilityOverflowSpeedPerPoint { get; set; }
        /// <summary>
        /// Hero-only soft cap on AGI's swing speed: AGI above this counts at <see cref="HeroAgilitySpeedOverCapEfficiency"/>
        /// for the speed curve (enemies use their reference AGI and are unaffected). 0 = off. Keeps +3 AGI/level classes
        /// from outpacing enemies late while early levels sit under the cap.
        /// </summary>
        public int HeroAgilitySpeedSoftCap { get; set; }
        /// <summary>Share of hero AGI above <see cref="HeroAgilitySpeedSoftCap"/> that still speeds the swing (0.5 = half).</summary>
        public double HeroAgilitySpeedOverCapEfficiency { get; set; }
        /// <summary>
        /// When true the soft cap only throttles level-up / gear AGI: AGI from class material sets and convert grants
        /// (<see cref="MaterialSetController.GetSetAndConvertAgility"/>) always counts in full, so Warrior scales through its sets.
        /// </summary>
        public bool HeroAgilitySoftCapExemptsSets { get; set; }
        /// <summary>
        /// INT potency: hero AMP × (1 + INT × this), uncapped. 0 = off (legacy: INT only gates strip slots, so points
        /// between thresholds did nothing).
        /// </summary>
        public double IntelligenceAmpPerPoint { get; set; }
        public double ArmorReductionFactor { get; set; } = 100.0;
        public double WeaponAttackTimeClampMin { get; set; } = 0.5;
        public double WeaponAttackTimeClampMax { get; set; } = 1.5;
        public double TutorialCombatDelayMultiplier { get; set; } = 2.0;
        public double EnemyEnrageThresholdPercent { get; set; } = 25.0;
        public double EnemyEnrageDamageMult { get; set; } = 1.25;
        public double StatusEffectBaseProcChance { get; set; } = 1.0;
        public double GlobalHealEffectiveness { get; set; } = 1.0;
        public int AttributeSoftCap { get; set; } = 50;
        /// <summary>
        /// TECH milestone rows (cumulative: each reached row's hit / combo / crit steps lower that threshold by 1).
        /// Empty = the built-in table in <see cref="TechniqueMilestoneThresholdBonuses"/>. Combo threshold 1 makes every
        /// landed strip step a combo, so the sequence can't break on a normal hit.
        /// </summary>
        public List<TechniqueMilestoneRow> TechniqueMilestones { get; set; } = new();
        public double BaseAttackTime { get; set; }
        public double MinimumAttackTime { get; set; }
        /// <summary>Retired 2026-12-14: enemies start from the L1 hero's swing. Kept so older patches load; not read.</summary>
        public double EnemyAttackTimeMultiplier { get; set; } = 1.0;

        /// <summary>
        /// Replaces invalid combat timing fields (e.g. <c>baseAttackTime: 0</c> in TuningConfig.json) so attack speed and UI are not stuck at the hard floor.
        /// </summary>
        public void EnsureValidCombatTimingDefaults()
        {
            if (BaseAttackTime <= 0)
                BaseAttackTime = DefaultBaseAttackTimeSeconds;
            if (MinimumAttackTime <= 0)
                MinimumAttackTime = DefaultMinimumAttackTimeSeconds;
        }

        /// <summary>
        /// Aligns with threshold and damage safeguards used at combat runtime when tuning JSON zeros these fields.
        /// </summary>
        public void EnsureValidCombatCriticalAndDamageDefaults()
        {
            if (CriticalHitThreshold <= 0)
                CriticalHitThreshold = 20;
            if (MinimumDamage <= 0)
                MinimumDamage = 1;
            if (CriticalHitMultiplier <= 0)
                CriticalHitMultiplier = 2.0;
            if (MaximumDamageCap <= 0)
                MaximumDamageCap = 999;
            if (AttributeDamageScale <= 0)
                AttributeDamageScale = 0.05;
            if (ArmorReductionFactor <= 0)
                ArmorReductionFactor = 100.0;
            if (WeaponAttackTimeClampMin <= 0)
                WeaponAttackTimeClampMin = 0.5;
            if (WeaponAttackTimeClampMax <= WeaponAttackTimeClampMin)
                WeaponAttackTimeClampMax = 1.5;
            if (TutorialCombatDelayMultiplier <= 0)
                TutorialCombatDelayMultiplier = 2.0;
            if (EnemyEnrageThresholdPercent <= 0)
                EnemyEnrageThresholdPercent = 25.0;
            if (EnemyEnrageDamageMult <= 0)
                EnemyEnrageDamageMult = 1.25;
            if (StatusEffectBaseProcChance <= 0)
                StatusEffectBaseProcChance = 1.0;
            if (GlobalHealEffectiveness <= 0)
                GlobalHealEffectiveness = 1.0;
            if (AttributeSoftCap <= 0)
                AttributeSoftCap = 50;
        }
        
        // Agility speed mapping parameters
        public int AgilityMin { get; set; } = 1;
        public int AgilityMax { get; set; } = 100;
        public double AgilityMinSpeedMultiplier { get; set; } = 0.99; // Speed multiplier at minimum agility (1% faster)
        public double AgilityMaxSpeedMultiplier { get; set; } = 0.01; // Speed multiplier at maximum agility (99% faster)
        /// <summary>Shape of the agility→speed curve: 0.5 = square root (early points worth most, legacy), 1 = linear, &gt;1 = late-loaded.</summary>
        public double AgilitySpeedCurveExponent { get; set; } = 0.5;
        /// <summary>
        /// Scales how far weapon <c>attackSpeed</c> sits from 1.0 before clamping: 1 = data as authored, 0.5 = half the spread, 0 = all weapons equal.
        /// </summary>
        public double WeaponSpeedSpread { get; set; } = 1.0;
        /// <summary>
        /// Each weapon speed point (weapon tier bonus, gear <c>AttackSpeed</c>, WEAPON_SPEED actions) is this many % speed:
        /// weapon time ÷ (1 + points × this / 100). 0 or less = 10.
        /// </summary>
        public double WeaponSpeedPercentPerPoint { get; set; } = 10.0;
        /// <summary>Whole-number SPEED. While enabled it replaces the swing-time knobs above and <see cref="BaseAttackTime"/>.</summary>
        public FlatSpeedConfig FlatSpeed { get; set; } = new();
        public double GetWeaponSpeedPercentPerPoint() => WeaponSpeedPercentPerPoint > 0 ? WeaponSpeedPercentPerPoint : 10.0;
        /// <summary>
        /// Cap on the elegant (+) / dilapidated (−) room roll shift. Defaults to 2, the value every balance patch sets, so
        /// a patch that omits it (or a worktree missing its base chain) stays playable. 0 is the legacy uncapped shift: every
        /// hero roll moves by the hero's level, which makes dilapidated rooms an automatic loss (and stalls sims) and elegant
        /// rooms an automatic win from about level 10.
        /// </summary>
        public int RoomStructureRollShiftCap { get; set; } = 2;

        /// <summary>Defense multiplier for actions authored as aggressive stance (block "0"). Neutral is always 1.0.</summary>
        public double StanceAggressiveBlock { get; set; } = 0.5;
        /// <summary>Defense multiplier for actions authored as defensive stance (block "180" or more).</summary>
        public double StanceDefensiveBlock { get; set; } = 1.5;

        /// <summary>Outgoing damage multiplier while Weakened (applies to the holder's next action).</summary>
        public double StatusWeakenDamageMultiplier { get; set; } = 0.5;
        /// <summary>Outgoing damage added per Focus stack (0.15 = +15%).</summary>
        public double StatusFocusDamagePerStack { get; set; } = 0.20;
        /// <summary>Defense added per Harden stack, as a fraction of the DR constant K (0.15 × K ≈ +13% reduction from 0).</summary>
        public double StatusHardenDefensePerStack { get; set; } = 0.10;
        /// <summary>Defense removed per Expose stack, as a fraction of K; may go below zero (then the holder takes extra damage).</summary>
        public double StatusExposeDefensePerStack { get; set; } = 0.10;
        /// <summary>Expose tier 2: armor fraction stripped per Expose application while already at <see cref="StatusMaxStacks"/>.</summary>
        public double StatusExposeArmorStripPerStack { get; set; } = 0.10;
        /// <summary>Expose tier 2: most armor fraction Expose can strip.</summary>
        public double StatusExposeArmorStripMax { get; set; } = 0.30;
        /// <summary>Verb presets (DETONATE, CASH on a status): % of the hit paid per status unit spent.</summary>
        public double VerbStatusCashPercentPerUnit { get; set; } = 8.0;
        /// <summary>
        /// CASH ... INTO payouts: amount per store unit spent, by payout (<c>HEAL</c> and <c>temphp</c> in % max HP,
        /// <c>attribute</c> in % of the stat, store ids in stacks; <c>healCapPercent</c> = most % max HP one HEAL cash restores). Missing keys use <see cref="CashPayout.DefaultRates"/>.
        /// </summary>
        public Dictionary<string, double>? CashIntoPerUnit { get; set; }
        /// <summary>SCALE presets (RECKONING): most % damage a store can add without being spent. 0 = uncapped.</summary>
        public double VerbScaleMaxPercent { get; set; } = 100.0;
        /// <summary>Listener affix: share of the set's normal mint per trigger (min 1). See <see cref="ListenerAffix"/>.</summary>
        public double ListenerMintShare { get; set; } = 0.5;
        /// <summary>TRANSMUTE: chance an unowned conversion-table row converts (owned rows always run). "Half rate".</summary>
        public double TransmuteUnownedRowRate { get; set; } = 0.5;
        /// <summary>A material bank reaching this raises ONSTOREFULL (HeroEventHub). 0 = never.</summary>
        public int MintStoreFullThreshold { get; set; } = 10;
        /// <summary>STORECOND affix: the piece's material bank needed for its damage bonus.</summary>
        public int AffixConditionStoreThreshold { get; set; } = 5;
        /// <summary>BLOODPRICE affix: % max HP each action costs per such piece.</summary>
        public double AffixBloodPriceHpPercent { get; set; } = 2.0;
        /// <summary>
        /// Defense per active Fortify stack, in units of the DR constant K (same scale as Harden). 0 = legacy: Fortify only
        /// adds its flat FortifyArmorPerStack (1 armor against K 275), and skill-granted Fortify (Crest of Triumph, Second Wind,
        /// Mobile Bulwark, Field Brief) added no defense at all.
        /// </summary>
        public double StatusFortifyDefensePerStack { get; set; }

        /// <summary>Burn / bleed tick damage × (1 + target level × this). 0 = legacy flat stacks (1 stack = 1 damage at any level).</summary>
        public double DotDamagePerLevel { get; set; }
        /// <summary>DoT ticks on the hero scale by enemySystem.damageCurve at the hero's level (false = legacy, curve ignored).</summary>
        public bool EnemyDotFollowsDamageCurve { get; set; }
        /// <summary>Most stacks of one Focus/Harden/Expose status that count (0 = no cap; Expose then has no tier 2).</summary>
        public int StatusMaxStacks { get; set; } = 4;
        /// <summary>Brittle: crit damage taken per stack (0.25 = +25%), spent by the crit.</summary>
        public double StatusBrittleCritDamagePerStack { get; set; } = 0.25;
        /// <summary>Stagger: the holder's next action takes this much longer per stack.</summary>
        public double StatusStaggerLengthPerStack { get; set; } = 0.15;
        /// <summary>Haste: the holder's actions are this much faster per stack.</summary>
        public double StatusHasteSpeedPerStack { get; set; } = 0.10;
        /// <summary>Most stacks of Brittle / Stagger / Haste / Rattle.</summary>
        public int StatusExtraMaxStacks { get; set; } = 5;
    }

    /// <summary>
    /// Combat balance configuration
    /// </summary>
    public class CombatBalanceConfig
    {
        public double CriticalHitChance { get; set; }
        public double CriticalHitDamageMultiplier { get; set; }
        public RollDamageMultipliersConfig RollDamageMultipliers { get; set; } = new();
        public StatusEffectScalingConfig StatusEffectScaling { get; set; } = new();
        public EnvironmentalEffectsConfig EnvironmentalEffects { get; set; } = new();
        public ActionMechanicsConfig ActionMechanics { get; set; } = new();
        public double CritMissComfortShift { get; set; } = -2.0;

        /// <summary>
        /// Master variance slider (0 = chaotic spikes, 1 = regular/smoothed). Stored for UI; sub-knobs remain editable.
        /// </summary>
        public double RollFeelVarianceCompression { get; set; } = 0.5;

        public string Description { get; set; } = "";

        /// <summary>
        /// Matches DamageCalculator safeguards that treat non-positive multipliers as 1.0 and crit damage multiplier as unusable when zero.
        /// </summary>
        public void EnsureValidRollDamageAndCritDefaults()
        {
            RollDamageMultipliers ??= new RollDamageMultipliersConfig();
            RollDamageMultipliers.EnsurePositiveMultipliers();
            if (CriticalHitDamageMultiplier <= 0)
                CriticalHitDamageMultiplier = 2.0;
        }
    }

    /// <summary>
    /// Roll damage multipliers configuration
    /// </summary>
    public class RollDamageMultipliersConfig
    {
        public double ComboAmplificationScalingMultiplier { get; set; }
        public double TierScalingFallbackMultiplier { get; set; }

        public void EnsurePositiveMultipliers()
        {
            // Only crit scales damage by roll (CombatBalance.CriticalHitDamageMultiplier); no other roll band exists.
            // Treat 0 in tuning JSON as "unset" and repair to these defaults.
            if (ComboAmplificationScalingMultiplier <= 0)
                ComboAmplificationScalingMultiplier = 1.0;
            if (TierScalingFallbackMultiplier <= 0)
                TierScalingFallbackMultiplier = 1.0;
        }
    }

    /// <summary>Action mechanic tag bonus percents (swift, bludgeon, etc.).</summary>
    public class ActionMechanicsConfig
    {
        public double SwiftSpeedPercent { get; set; } = 10.0;
        public double BludgeonDamagePercent { get; set; } = 15.0;

        public void EnsureValidDefaults()
        {
            if (SwiftSpeedPercent <= 0)
                SwiftSpeedPercent = 10.0;
            if (BludgeonDamagePercent <= 0)
                BludgeonDamagePercent = 15.0;
        }
    }

    /// <summary>
    /// Status effect scaling configuration
    /// </summary>
    public class StatusEffectScalingConfig
    {
        public double BleedDuration { get; set; }
        public double PoisonDuration { get; set; }
        public double StunDuration { get; set; }
        public double BurnDuration { get; set; }
        public double FreezeDuration { get; set; }
        public double StatusEffectDamageScaling { get; set; }
    }

    /// <summary>
    /// Environmental effects configuration
    /// </summary>
    public class EnvironmentalEffectsConfig
    {
        public bool EnableEnvironmentalEffects { get; set; }
        public double EnvironmentalDamageMultiplier { get; set; }
        public double EnvironmentalDebuffChance { get; set; }
    }

    /// <summary>
    /// Roll system configuration
    /// </summary>
    public class RollSystemConfig
    {
        public MinMaxConfig MissThreshold { get; set; } = new();
        public MinMaxConfig BasicAttackThreshold { get; set; } = new();
        public MinMaxConfig ComboThreshold { get; set; } = new();
        public int CriticalThreshold { get; set; }

        /// <summary>
        /// When key thresholds are missing or zero, applies the standard d20 miss/basic/combo ladder used as combat defaults.
        /// </summary>
        public void EnsureValidDefaultThresholdBands()
        {
            MissThreshold ??= new MinMaxConfig();
            BasicAttackThreshold ??= new MinMaxConfig();
            ComboThreshold ??= new MinMaxConfig();

            bool needsStandardBands = MissThreshold.Max <= 0
                || BasicAttackThreshold.Min <= 0
                || ComboThreshold.Min <= 0;

            if (needsStandardBands)
            {
                MissThreshold.Min = 1;
                MissThreshold.Max = 5;
                BasicAttackThreshold.Min = 6;
                BasicAttackThreshold.Max = 13;
                ComboThreshold.Min = 14;
                ComboThreshold.Max = 19;
            }

            if (CriticalThreshold <= 0)
                CriticalThreshold = 20;
        }
    }

    /// <summary>
    /// Combo system configuration
    /// </summary>
    public class ComboSystemConfig
    {
        /// <summary>
        /// True (legacy): any completed normal (non-combo) hit restarts the combo sequence, so slot k fires only on k
        /// consecutive combo rolls (~30%^(k-1)). False: only a miss restarts it, so later strip slots matter.
        /// </summary>
        public bool ResetChainOnNormalHit { get; set; } = true;

        /// <summary>
        /// Rebuild Q1 (D2.1, answered 2026-11-18): a plain HIT always resets the chain, whatever a balance patch sets
        /// <see cref="ResetChainOnNormalHit"/> to. A static code switch, so no patch or overlay can undo it; set false
        /// only to let the patch value decide again.
        /// </summary>
        public static bool PlainHitAlwaysResetsChain { get; set; } = true;

        /// <summary>The value combat uses: the D2.1 rule wins over the patch's <see cref="ResetChainOnNormalHit"/>.</summary>
        public static bool EffectiveResetChainOnNormalHit(ComboSystemConfig? config) =>
            PlainHitAlwaysResetsChain || (config?.ResetChainOnNormalHit ?? true);

        /// <summary>
        /// True: a swing that succeeds on its combo roll gives a free action — the next strip slot rolls right away, before
        /// anyone else acts — until a roll fails or the strip ends. Time is priced by <see cref="ComboChainGrowth"/>.
        /// Applies to heroes and enemies.
        /// </summary>
        public bool FreeActionOnComboHit { get; set; } = true;

        /// <summary>
        /// Combo growth g: recovery time of a combo chain (opening swing plus its free actions) is
        /// avg swing × (1 + g × (actions − 1)). The first action costs one full average swing, each extra combo action adds
        /// g × avg swing. 0 = extra actions free, 0.5 = half price, 1 = full price (sum). Applies to heroes and enemies.
        /// </summary>
        public double ComboChainGrowth { get; set; } = 0.25;

        /// <summary>
        /// True: mid-combo (strip step past slot 1) the plain-hit band goes away — a roll under the combo threshold misses,
        /// so a chain ends on a miss rather than a normal hit. Applies to heroes and enemies.
        /// </summary>
        public bool MissBelowComboMidChain { get; set; } = true;

        /// <summary>
        /// Combo decay: from strip slot <see cref="ComboThresholdRiseStartSlot"/> on, the combo threshold rises by this much
        /// every <see cref="ComboThresholdRiseEvery"/> slots (defaults: slot 1 at base, slot 2 at base + 1, slot 3 at base + 2, ...).
        /// Capped at 20 so a natural 20 still continues. 0 = flat threshold. Applies to heroes and enemies.
        /// Design: Documentation/COMBO_SLOT_RISE_2026-11-15.md.
        /// </summary>
        public int ComboThresholdRisePerSlot { get; set; } = 1;

        /// <summary>Slots per <see cref="ComboThresholdRisePerSlot"/> step (1 = every slot, 2 = every other slot).</summary>
        public int ComboThresholdRiseEvery { get; set; } = 1;

        /// <summary>First strip slot (1-based) that rolls at the risen threshold; earlier slots use the base threshold.</summary>
        public int ComboThresholdRiseStartSlot { get; set; } = 2;

        /// <summary>
        /// True: strip slot k deals 1 + (AMP − 1) × k instead of AMP^k, so INT's AMP keeps paying across long strips
        /// without exploding once later slots fire often. False (legacy): AMP^k.
        /// </summary>
        public bool ComboAmplifierLinearSlots { get; set; }

        /// <summary>
        /// Rebuild 1.3 (D2.3, D0.10): one AMP formula. AMP = INT curve × gear AMP, and strip slot k (1-based) deals
        /// AMP^(k−1). While true, INT potency (<see cref="CombatConfig.IntelligenceAmpPerPoint"/>), the Mythic animal set's
        /// AMP bonus, <see cref="ComboSlotDamagePercentPerStep"/> and <see cref="ComboAmplifierLinearSlots"/> are ignored.
        /// False restores the old stack (kept until the step 12 cleanup).
        /// </summary>
        public bool SingleAmpFormula { get; set; } = true;

        /// <summary>
        /// Rebuild 1.4 (D2.6): strip routing (jump / repeat / loop cards) always works. True restores the old
        /// INT gate (<see cref="LootSystemConfig.ComboSequenceIntelligenceThreshold"/>, below which routing was ignored).
        /// </summary>
        public bool IntelligenceRoutingGate { get; set; }

        /// <summary>AMP added per effective INT above <see cref="ComboAmplifierMaxTech"/> (0 = AMP stops at the cap).</summary>
        public double ComboAmplifierOverflowPerPoint { get; set; }

        /// <summary>Hero damage % per strip slot index (slot k × this), independent of INT: a reason to run longer strips. 0 = off.</summary>
        public double ComboSlotDamagePercentPerStep { get; set; }

        /// <summary>Maximum base combo AMP multiplier at <see cref="ComboAmplifierMaxTech"/> effective INT (name kept for config compatibility).</summary>
        public double ComboAmplifierMax { get; set; }

        /// <summary>Effective INT at which base combo AMP reaches <see cref="ComboAmplifierMax"/>.</summary>
        public int ComboAmplifierMaxTech { get; set; }

        /// <summary>Power exponent for the slow early/mid INT ramp (0 → knee INT).</summary>
        public double ComboAmplifierCurveExponent { get; set; }

        /// <summary>Repairs zero/invalid combo AMP tuning values from older configs.</summary>
        public void EnsureValidComboAmplifierDefaults()
        {
            if (ComboAmplifierMax <= 0)
                ComboAmplifierMax = GameConstants.COMBO_AMPLIFIER_MAX;
            if (ComboAmplifierMaxTech <= 0)
                ComboAmplifierMaxTech = GameConstants.COMBO_AMPLIFIER_MAX_TECH;
            if (ComboAmplifierCurveExponent <= 0)
                ComboAmplifierCurveExponent = GameConstants.COMBO_AMPLIFIER_CURVE_EXPONENT;
        }
    }

    /// <summary>
    /// Maps effective Intelligence to base combo amplifier (TECH only shifts dice thresholds) using a slow power ramp (0 → knee TECH)
    /// and a short linear finish (knee TECH → max TECH). Default knee: TECH 99 → 1.98×, TECH 110 → 2.00×.
    /// </summary>
    public static class ComboAmplifierCurve
    {
        public static double Compute(int technique, ComboSystemConfig combo)
        {
            int clamped = Math.Max(0, technique);
            combo.EnsureValidComboAmplifierDefaults();
            double maxAmp = combo.ComboAmplifierMax;
            int maxTech = combo.ComboAmplifierMaxTech;
            if (maxAmp <= 1.0)
                return 1.0;
            if (clamped >= maxTech)
                // Overflow: INT past the cap keeps adding AMP at a reduced rate instead of stopping dead.
                return maxAmp + (clamped - maxTech) * Math.Max(0.0, combo.ComboAmplifierOverflowPerPoint);
            if (clamped <= 0)
                return 1.0;

            int kneeTech = Math.Max(1, maxTech - GameConstants.COMBO_AMPLIFIER_KNEE_TECH_OFFSET);
            double kneeAmp = Math.Max(1.0, maxAmp - GameConstants.COMBO_AMPLIFIER_KNEE_AMP_DELTA);
            double curveExponent = combo.ComboAmplifierCurveExponent;

            if (clamped >= kneeTech)
            {
                double finishSpan = Math.Max(1, maxTech - kneeTech);
                double t = (clamped - kneeTech) / finishSpan;
                return kneeAmp + t * (maxAmp - kneeAmp);
            }

            double progress = Math.Pow(clamped / (double)kneeTech, curveExponent);
            return 1.0 + (kneeAmp - 1.0) * progress;
        }
    }

    /// <summary>Obsolete name; use <see cref="ComboAmplifierCurve"/>.</summary>
    [Obsolete("Use ComboAmplifierCurve — AMP is driven by effective Intelligence.")]
    public static class ComboAmplifierFromIntelligence
    {
        public static double Compute(int technique, ComboSystemConfig combo) =>
            ComboAmplifierCurve.Compute(technique, combo);
    }

    /// <summary>
    /// Poison configuration
    /// </summary>
    public class PoisonConfig
    {
        public double TickInterval { get; set; }
        public int DamagePerTick { get; set; }
        public int StacksPerApplication { get; set; }
    }

    /// <summary>
    /// Status effects configuration - now supports dynamic status effects
    /// </summary>
    public class StatusEffectsConfig
    {
        /// <summary>
        /// Dictionary of status effects by name (e.g., "Bleed", "Burn", "Stun")
        /// Allows dynamic addition/removal of status effects
        /// </summary>
        public Dictionary<string, StatusEffectConfig> Effects { get; set; } = new();
        
        /// <summary>
        /// Description of the status effects configuration
        /// </summary>
        public string Description { get; set; } = "";
        
        /// <summary>
        /// Legacy properties for backward compatibility - these now read/write to/from the Effects dictionary
        /// </summary>
        [System.Text.Json.Serialization.JsonIgnore]
        public StatusEffectConfig Bleed
        {
            get => Effects.TryGetValue("Bleed", out var effect) ? effect : new StatusEffectConfig();
            set => Effects["Bleed"] = value;
        }
        
        [System.Text.Json.Serialization.JsonIgnore]
        public StatusEffectConfig Burn
        {
            get => Effects.TryGetValue("Burn", out var effect) ? effect : new StatusEffectConfig();
            set => Effects["Burn"] = value;
        }
        
        [System.Text.Json.Serialization.JsonIgnore]
        public StatusEffectConfig Freeze
        {
            get => Effects.TryGetValue("Freeze", out var effect) ? effect : new StatusEffectConfig();
            set => Effects["Freeze"] = value;
        }
        
        [System.Text.Json.Serialization.JsonIgnore]
        public StatusEffectConfig Stun
        {
            get => Effects.TryGetValue("Stun", out var effect) ? effect : new StatusEffectConfig();
            set => Effects["Stun"] = value;
        }
        
        [System.Text.Json.Serialization.JsonIgnore]
        public StatusEffectConfig Poison
        {
            get => Effects.TryGetValue("Poison", out var effect) ? effect : new StatusEffectConfig();
            set => Effects["Poison"] = value;
        }
        
        /// <summary>
        /// Initialize default status effects if the dictionary is empty
        /// Also normalizes dictionary keys to PascalCase after JSON deserialization
        /// </summary>
        public void InitializeDefaults()
        {
            // Normalize dictionary keys from camelCase (JSON) to PascalCase
            var normalizedEffects = new Dictionary<string, StatusEffectConfig>();
            foreach (var kvp in Effects)
            {
                string normalizedKey = NormalizeKey(kvp.Key);
                normalizedEffects[normalizedKey] = kvp.Value;
            }
            Effects = normalizedEffects;
            
            // Ensure default effects exist
            if (!Effects.ContainsKey("Bleed"))
                Effects["Bleed"] = new StatusEffectConfig();
            if (!Effects.ContainsKey("Burn"))
                Effects["Burn"] = new StatusEffectConfig();
            if (!Effects.ContainsKey("Freeze"))
                Effects["Freeze"] = new StatusEffectConfig();
            if (!Effects.ContainsKey("Stun"))
                Effects["Stun"] = new StatusEffectConfig();
            if (!Effects.ContainsKey("Poison"))
                Effects["Poison"] = new StatusEffectConfig();
        }
        
        /// <summary>
        /// Normalize a key from camelCase to PascalCase
        /// </summary>
        private string NormalizeKey(string key)
        {
            if (string.IsNullOrEmpty(key))
                return key;
            
            // If already PascalCase, return as-is
            if (char.IsUpper(key[0]))
                return key;
            
            // Convert camelCase to PascalCase
            return char.ToUpper(key[0]) + key.Substring(1);
        }
        
        /// <summary>
        /// Get a status effect by name (case-insensitive)
        /// </summary>
        public StatusEffectConfig? GetEffect(string name)
        {
            InitializeDefaults();
            var key = Effects.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            return key != null ? Effects[key] : null;
        }
        
        /// <summary>
        /// Add or update a status effect
        /// </summary>
        public void SetEffect(string name, StatusEffectConfig config)
        {
            InitializeDefaults();
            var key = Effects.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (key != null)
            {
                Effects[key] = config;
            }
            else
            {
                Effects[name] = config;
            }
        }
        
        /// <summary>
        /// Remove a status effect (cannot remove default effects)
        /// </summary>
        public bool RemoveEffect(string name)
        {
            InitializeDefaults();
            var key = Effects.Keys.FirstOrDefault(k => k.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (key != null && !IsDefaultEffect(key))
            {
                return Effects.Remove(key);
            }
            return false;
        }
        
        /// <summary>
        /// Check if an effect is a default effect (cannot be removed)
        /// </summary>
        public bool IsDefaultEffect(string name)
        {
            return name.Equals("Bleed", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Burn", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Freeze", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Stun", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("Poison", StringComparison.OrdinalIgnoreCase);
        }
        
    }

    /// <summary>
    /// Individual status effect configuration
    /// </summary>
    public class StatusEffectConfig
    {
        public int DamagePerTick { get; set; }
        public double TickInterval { get; set; }
        public int MaxStacks { get; set; }
        public int StacksPerApplication { get; set; }
        public double SpeedReduction { get; set; }
        public double Duration { get; set; }
        public int SkipTurns { get; set; }
    }

    /// <summary>
    /// Min/Max configuration helper
    /// </summary>
    public class MinMaxConfig
    {
        public int Min { get; set; }
        public int Max { get; set; }
    }
}
