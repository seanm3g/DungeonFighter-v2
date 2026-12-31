using System;
using System.Collections.Generic;
using System.Threading;
using System.Diagnostics;
using RPGGame;
using RPGGame.Actions.RollModification;
using RPGGame.Combat.Sequence;
using RPGGame.Data;
using RPGGame.Diagnostics;

namespace RPGGame.Combat.Calculators
{
    /// <summary>
    /// Handles damage calculations including raw damage, final damage, and damage reduction.
    /// Damage is not cached: inputs (stats, armor, tags, effects) change independently of object identity.
    /// </summary>
    public static class DamageCalculator
    {
        [ThreadStatic]
        private static CombatSequenceDamageTrace? _sequenceTrace;

        /// <summary>Damage armor removed in this thread's last <see cref="CalculateDamage"/> (0 when armor added damage): what <see cref="ArmorWear"/> charges for.</summary>
        [field: ThreadStatic]
        public static int LastArmorReduced { get; private set; }

        /// <summary>Start capturing formula pieces for the live sequence HUD (one swing, this thread).</summary>
        public static void BeginSequenceTrace() => _sequenceTrace = new CombatSequenceDamageTrace();

        /// <summary>Take the captured formula, if any, and stop recording.</summary>
        public static CombatSequenceDamageTrace? TakeSequenceTrace()
        {
            var trace = _sequenceTrace;
            _sequenceTrace = null;
            return trace;
        }
        /// <summary>
        /// Legacy hook for callers that invalidate when equipment or stats change; no-op (caching removed).
        /// </summary>
        public static void InvalidateCache(Actor actor)
        {
        }

        /// <summary>
        /// Legacy hook for tests; no-op (caching removed).
        /// </summary>
        public static void ClearAllCaches()
        {
        }

        /// <summary>
        /// Clears on game start (legacy); no-op (caching removed).
        /// </summary>
        public static void Initialize()
        {
        }

        /// <summary>
        /// Legacy cache statistics; always zero (caching removed).
        /// </summary>
        public static (int rawHits, int rawMisses, int finalHits, int finalMisses, double rawHitRate, double finalHitRate) GetCacheStats()
        {
            return (0, 0, 0, 0, 0.0, 0.0);
        }

        /// <summary>
        /// Calculates raw damage before armor reduction
        /// </summary>
        private sealed class MultiHitSwing
        {
            /// <summary>Damage below one point carried to the next tick, in 1/10,000 points.</summary>
            public long FractionRaw;
        }

        private static readonly AsyncLocal<MultiHitSwing?> _multiHitSwing = new();

        /// <summary>True while a multi-hit swing is resolving its ticks (see <see cref="BeginMultiHitSwing"/>).</summary>
        public static bool InMultiHitSwing => _multiHitSwing.Value != null;

        /// <summary>
        /// Starts a multi-hit swing: each tick keeps its fractional damage for the next tick and skips the per-hit
        /// minimum/raw floors, so N hits of X% sum to about N×X% of one hit. The caller floors the swing total once
        /// (<see cref="SwingMinimumDamage"/>).
        /// </summary>
        public static IDisposable BeginMultiHitSwing()
        {
            var previous = _multiHitSwing.Value;
            _multiHitSwing.Value = new MultiHitSwing();
            return new SwingScope(previous);
        }

        /// <summary>Floor applied once to a whole multi-hit swing's damage.</summary>
        public static int SwingMinimumDamage => Math.Max(1, GameConfiguration.Instance.Combat.MinimumDamage);

        private sealed class SwingScope : IDisposable
        {
            private readonly MultiHitSwing? _previous;
            public SwingScope(MultiHitSwing? previous) => _previous = previous;
            public void Dispose() => _multiHitSwing.Value = _previous;
        }

        /// <summary>
        /// Swing + combo-slot multiplier as shown in combat roll info: matches the AMP_MOD leg inside
        /// <see cref="CalculateRawDamage"/> (queued sheet amp on the attacker) without mutating other effect state.
        /// Queued AMP_MOD is a plain % on the slot multiplier.
        /// </summary>
        public static double GetDisplayedComboMultiplier(Actor attacker, double swingComboSlotMultiplier, Action? action = null)
        {
            double m = swingComboSlotMultiplier;
            if (attacker is Character character && character.Effects.ConsumedAmpModPercent != 0)
            {
                // A plain % on this slot's multiplier (2026-11-29: it used to lift an opener to the full combo amplifier
                // first, so +5% AMP at the Lead was about +100%).
                m = swingComboSlotMultiplier * (1.0 + character.Effects.ConsumedAmpModPercent / 100.0);
            }
            if (attacker is Character skillAmpCharacter)
            {
                double skillAmp = SkillAmpPercent(skillAmpCharacter, action);
                if (skillAmp != 0)
                    m *= 1.0 + skillAmp / 100.0;
            }
            return m;
        }

        /// <summary>
        /// Consumed WEAPON_DAMAGE flat × equipped weapon tier (no weapon counts as tier 1), so "+1 WPN DMG"
        /// keeps pace with weapon damage instead of fading as gear improves.
        /// </summary>
        public static int GetScaledWeaponDamageFlat(Character character)
        {
            double flat = character.Effects.ConsumedWeaponDamageFlat;
            if (flat == 0) return 0;
            int tier = character.Weapon is WeaponItem weapon ? Math.Max(1, weapon.Tier) : 1;
            return RPGGame.Combat.FixedMath.Units(flat, tier);
        }

        /// <param name="roll">Total attack roll (modified d20 + roll bonuses) used for combo/normal damage bands.</param>
        /// <param name="rollBonusForCritEval">Same roll bonus as combat resolution; crit damage uses
        /// <see cref="CombatCalculator.GetCritThresholdEvaluationRoll"/> so accuracy does not inflate crits.</param>
        /// <summary>Skill AMP % on this swing: the consumed skill AMP plus passive AMP rules (skills / items).</summary>
        private static double SkillAmpPercent(Character hero, Action? action)
        {
            double pct = hero.Effects.ConsumedSkillAmpPercent;
            if (hero is not Enemy)
                pct += CrossWires.Passive(hero, "AMP", null, action);
            return pct;
        }

        public static int CalculateRawDamage(Actor attacker, Action? action = null, double comboAmplifier = 1.0, int roll = 0, int rollBonusForCritEval = 0)
            => CalculateRawDamage(attacker, null, action, comboAmplifier, roll, rollBonusForCritEval);

        /// <summary>
        /// Raw damage before the target's reductions, in the integer bucket model (Codex 11-onchain/integer-math.md):
        /// <code>
        /// hero:  raw = floor( base × CARD × STAT × (1 + Σ INCREASED) × SLOT AMP × (1 + Σ AMP MODS) × INT × ROLL × REPEAT )
        /// enemy: raw = floor( BASE(level) × hit shape × CARD × STAT × (1 + Σ INCREASED) × SLOT AMP × (1 + Σ AMP MODS) × ROLL )
        /// </code>
        /// SIDE was removed 2026-12-14 (Documentation/ENEMY_DAMAGE_REWORK_2026-12-14.md): the hero keeps its retrigger trim as
        /// REPEAT; an enemy starts from its level's BASE (in basis points) and scales by STR like a hero, with its
        /// dungeon's damage scale as its own bucket.
        /// Each bucket is basis points. Bonuses inside a bucket add; buckets multiply, in this order, on a
        /// <see cref="FixedMath.Acc"/> that truncates at 1/10,000 of a point. One floor at the end. Then the convert bonus,
        /// the damage cap and the minimum. <paramref name="target"/> lets passive DAMAGE % lines read the target; previews
        /// pass null and leave those lines out.
        /// </summary>
        private static int CalculateRawDamage(Actor attacker, Actor? target, Action? action, double comboAmplifier, int roll, int rollBonusForCritEval)
        {
            // Get base damage from attacker
            int baseDamage = 0;
            // Enemy base in basis points (BASE curve values are fractional at low levels); null for heroes.
            long? enemyBaseBp = null;
            // Enemy must be checked before Character (Enemy : Character). Otherwise direct-stat lab enemies
            // and attribute-based enemy damage paths are skipped.
            if (attacker is Enemy enemy)
            {
                enemyBaseBp = GetEnemyBaseDamageBp(enemy) + GetScaledWeaponDamageFlat(enemy) * FixedMath.One;
                if (enemyBaseBp <= 0)
                    enemyBaseBp = FixedMath.One;
                baseDamage = (int)FixedMath.FloorDiv(enemyBaseBp.Value, FixedMath.One);
            }
            else if (attacker is Character character)
            {
                baseDamage = character.GetAttributeDamageBonus();

                // Add weapon damage if attacker has a weapon
                if (character.Weapon is WeaponItem weapon)
                {
                    baseDamage += weapon.GetTotalDamage();
                }

                // Flat WEAPON_DAMAGE from cadence (HERO BASE → WEAPON DAMAGE), scaled by weapon tier
                baseDamage += GetScaledWeaponDamageFlat(character);

                // Add equipment damage bonus
                baseDamage += character.GetEquipmentDamageBonus();

                // Add modification damage bonus
                baseDamage += character.GetModificationDamageBonus();

                // Cull (ArmedSwings): +STR base damage against a foe below 50% HP; previews (no target) leave it out.
                baseDamage += ArmedSwings.CullFlatDamage(character, target);
            }

            // Ensure base damage is at least 1 to prevent zero damage issues
            // This can happen if stats/equipment are not properly initialized
            if (baseDamage <= 0)
            {
                baseDamage = 1;
            }

            // CARD: the card's damage %.
            long cardBp = FixedMath.ToBp(action?.DamageMultiplier ?? 1.0);
            // The card's own SWING CARD lines add to its damage % (rank-scaled cards, TEST_Barbarian_v1).
            if (attacker is Character cardHero && cardHero is not Enemy && cardHero.Effects.ConsumedCardBucketPercent != 0)
                cardBp = Math.Max(0, cardBp + FixedMath.PctToBp(cardHero.Effects.ConsumedCardBucketPercent));

            // INCREASED: every "+X% damage" bonus, summed.
            long increasedBp = 0;
            double nextActionDamageModPercent = 0;
            double cardBonusPercent = 0;
            double bankedBonusPercent = 0;
            double strMultForTrace = 1.0;
            // Popup breakdown of the "other" increased sources, filled only when a trace is recorded.
            var otherParts = _sequenceTrace != null ? new List<(string Label, double Percent)>() : null;
            void AddPartBp(string label, long bp)
            {
                if (otherParts != null && bp != 0)
                    otherParts.Add((label, FixedMath.FromBp(bp) * 100.0));
            }
            if (attacker is Character incHero)
            {
                // Consumed DAMAGE_MOD (next action only).
                nextActionDamageModPercent = incHero.Effects.ConsumedDamageModPercent;
                increasedBp += FixedMath.PctToBp(nextActionDamageModPercent);
                // Next-attack multiplier (Follow Through and similar), consumed here.
                long nextTurnBp = FixedMath.ToBp(incHero.Effects.ConsumeNextTurnDamageMultiplier()) - FixedMath.One;
                increasedBp += nextTurnBp;
                // Display split: the card's own SWING DAMAGE vs everything banked for this swing.
                cardBonusPercent = incHero.Effects.ConsumedCardDamageModPercent;
                bankedBonusPercent = nextActionDamageModPercent - cardBonusPercent + FixedMath.FromBp(nextTurnBp) * 100.0;
                // Passive DAMAGE % lines (items, skills, an enemy's or a dungeon's WHILE lines); they may read the target.
                if (action != null && target != null)
                {
                    var passiveParts = otherParts != null ? new List<(string Source, double Value)>() : null;
                    increasedBp += FixedMath.PctToBp(AffixTemplates.OutgoingDamagePercent(incHero, action, target, passiveParts));
                    if (passiveParts != null)
                        foreach (var (source, value) in passiveParts)
                            if (value != 0)
                                otherParts!.Add((string.IsNullOrWhiteSpace(source) ? "Passive" : source, value));
                }
                // STAT: STR + primary, heroes and enemies alike (an enemy's primary is STR).
                strMultForTrace = incHero.GetStrengthDamageMultiplier();
                if (incHero is Enemy incEnemy)
                {
                    // Damage affixes (Zealot, Giant) and a merged pack's encounter scale are "+X% damage" lines.
                    long affixBp = FixedMath.ToBp(EnemyAffixRuntime.DamageBonus(incEnemy));
                    increasedBp += affixBp;
                    AddPartBp("Enemy affixes", affixBp);
                    long packBp = incEnemy.EncounterDamageMultiplierBp - FixedMath.One;
                    increasedBp += packBp;
                    AddPartBp("Pack scale", packBp);
                }
                else
                {
                    long speedBp = FixedMath.ToBp(SpeedCalculator.GetSpeedOverflowDamageMultiplier(incHero)) - FixedMath.One;
                    increasedBp += speedBp;
                    AddPartBp("Speed overflow", speedBp);
                    long animalBp = FixedMath.ToBp(AnimalSetController.GetOutgoingDamageMultiplier(incHero)) - FixedMath.One;
                    increasedBp += animalBp;
                    AddPartBp("Animal set", animalBp);
                    // Mark of Class charm: primary class-tagged cards.
                    if (action != null)
                    {
                        double classTagMult = CharmBonusController.GetClassTagDamageMultiplier(incHero);
                        if (classTagMult > 1.0 && ActionHasHeroPrimaryClassTag(incHero, action))
                        {
                            long charmBp = FixedMath.ToBp(classTagMult) - FixedMath.One;
                            increasedBp += charmBp;
                            AddPartBp("Class charm", charmBp);
                        }
                    }
                }
            }
            // Focus: +X% per active stack, for heroes and enemies alike.
            long focusBp = StatusCombatModifiers.FocusIncreasedBp(attacker);
            increasedBp += focusBp;
            AddPartBp("Focus", focusBp);
            if (_sequenceTrace != null)
                _sequenceTrace.StrengthMultiplier = strMultForTrace;
            long increasedBucket = Math.Max(0, FixedMath.One + increasedBp);
            // STAT: the hero's STR scaling (its own bucket, so card and gear bonuses aren't diluted by attributes).
            long statBp = Math.Max(0, FixedMath.ToBp(strMultForTrace));

            // SLOT AMP: the combo slot's multiplier. AMP MODS: consumed AMP_MOD, skill AMP and INT, summed.
            long slotAmpBp = Math.Max(0, FixedMath.ToBp(comboAmplifier));
            long ampModsBp = 0;
            long intBp = FixedMath.One;
            if (attacker is Character ampHero)
            {
                ampModsBp += FixedMath.PctToBp(ampHero.Effects.ConsumedAmpModPercent);
                ampModsBp += FixedMath.PctToBp(SkillAmpPercent(ampHero, action));
                // INT: the hero's AMP scaling, its own bucket.
                if (ampHero is not Enemy)
                    intBp = Math.Max(0, FixedMath.ToBp(ampHero.GetIntelligenceAmpMultiplier()));
            }
            long ampModsBucket = Math.Max(0, FixedMath.One + ampModsBp);

            // Last bucket: REPEAT for a hero (the retrigger trim on a retrigger, 1 otherwise). SIDE removed 2026-12-14,
            // the enemy's DUNGEON theme scale 2026-12-22.
            long lastBp = FixedMath.One;
            string lastBucketLabel = "";
            if (attacker is Character && attacker is not Enemy && RPGGame.Actions.Execution.ActionExecutionFlow.IsResolvingRetrigger)
            {
                lastBp = FixedMath.ToBp(GameConfiguration.Instance.Combat.GetRetriggerDamageMultiplier());
                lastBucketLabel = "Repeat";
            }

            // Get combat configuration
            var combatConfig = GameConfiguration.Instance.Combat;
            var combatBalance = GameConfiguration.Instance.CombatBalance;

            // ROLL: crit is the only roll that scales damage; every other roll is x1.0.
            double rollBandMultiplier = 1.0;
            bool appliedCritDamage = false;
            if (roll > 0)
            {
                int criticalThreshold = attacker != null
                    ? RollModificationManager.GetThresholdManager().GetCriticalHitThreshold(attacker)
                    : combatConfig.CriticalHitThreshold;

                // Match ActionExecutionFlow / MultiHitProcessor: crit uses crit-eval roll (excludes full roll bonus), not attack total.
                int critEvalRoll = attacker != null
                    ? CombatCalculator.GetCritThresholdEvaluationRoll(roll, rollBonusForCritEval, attacker.RollPenalty)
                    : roll;

                // Natural 20+ on the swing total still forces crit damage when bonuses push the die (legacy safety).
                if (critEvalRoll >= criticalThreshold || roll >= 20)
                {
                    appliedCritDamage = true;
                    rollBandMultiplier = combatBalance.CriticalHitDamageMultiplier;
                    if (_sequenceTrace != null)
                    {
                        _sequenceTrace.RollBand = "crit";
                        _sequenceTrace.RollBandMultiplier = combatBalance.CriticalHitDamageMultiplier;
                    }
                }
            }

            // No class damage multiplier (retired 2026-11-30): a class never scales its cards by a hidden number.

            var acc = (enemyBaseBp is long ebp ? new FixedMath.Acc { Raw = ebp } : FixedMath.Acc.Of(baseDamage))
                .Mul(cardBp)
                .Mul(statBp)
                .Mul(increasedBucket)
                .Mul(slotAmpBp)
                .Mul(ampModsBucket)
                .Mul(intBp)
                .Mul(FixedMath.ToBp(rollBandMultiplier))
                .Mul(lastBp);

            if (_sequenceTrace != null)
                _sequenceTrace.PreRoundTotal = acc.Raw / (double)FixedMath.One;

            // Multi-hit: each tick carries its fraction (below one point) into the next; one floor per tick.
            var swing = _multiHitSwing.Value;
            if (swing != null)
            {
                acc.AddRaw(swing.FractionRaw);
                swing.FractionRaw = acc.Fraction;
            }
            int wholeDamage = (int)Math.Min(int.MaxValue, acc.Whole);

            int result = wholeDamage;

            if (attacker is Character convertHero && convertHero is not Enemy)
                result += MaterialSetController.GetConvertDamageBonus(convertHero, action, wholeDamage);

            int convertFlat = result - wholeDamage;

            int maxCap = Math.Max(1, attacker is Enemy && combatConfig.EnemyMaximumDamageCap > 0
                ? combatConfig.EnemyMaximumDamageCap
                : combatConfig.MaximumDamageCap);
            if (result > maxCap)
                result = maxCap;

            // Ensure raw damage is never 0 (safeguard against calculation errors); multi-hit ticks may be 0 and are floored per swing.
            if (result <= 0 && swing == null)
            {
                result = 1;
            }

            if (_sequenceTrace != null)
            {
                _sequenceTrace.BaseDamage = baseDamage;
                _sequenceTrace.ExactBaseDamage = enemyBaseBp is long exactBp ? FixedMath.FromBp(exactBp) : baseDamage;
                _sequenceTrace.LastBucketLabel = lastBucketLabel;
                _sequenceTrace.LastBucketMultiplier = FixedMath.FromBp(lastBp);
                _sequenceTrace.CardMultiplier = FixedMath.FromBp(cardBp);
                _sequenceTrace.ActionMultiplier = FixedMath.FromBp(cardBp) * FixedMath.FromBp(increasedBucket);
                _sequenceTrace.NextActionDamageModPercent = nextActionDamageModPercent;
                _sequenceTrace.CardBonusPercent = cardBonusPercent;
                _sequenceTrace.BankedBonusPercent = bankedBonusPercent;
                _sequenceTrace.OtherIncreasedPercent = FixedMath.FromBp(increasedBp) * 100.0 - cardBonusPercent - bankedBonusPercent;
                _sequenceTrace.IncreasedParts.Clear();
                if (otherParts != null)
                    _sequenceTrace.IncreasedParts.AddRange(otherParts);
                _sequenceTrace.Amp = FixedMath.FromBp(slotAmpBp) * FixedMath.FromBp(ampModsBucket) * FixedMath.FromBp(intBp);
                _sequenceTrace.ConvertFlat = convertFlat;
                _sequenceTrace.Raw = result;
                _sequenceTrace.CritDamage = appliedCritDamage;
            }

            return result;
        }

        /// <summary>
        /// Calculates damage dealt by an attacker to a target
        /// </summary>
        public static int CalculateDamage(Actor attacker, Actor target, Action? action = null, double comboAmplifier = 1.0, int rollBonus = 0, int roll = 0, bool showWeakenedMessage = true, int? defenseFace = null, int? attackFace = null, int mitigationHitIndex = 0, RPGGame.Combat.Events.HitEvents.SwingBlock? block = null)
        {
            var sw = CombatHotPathMetrics.IsEnabled ? Stopwatch.StartNew() : null;

            // Raw damage: the bucket product, one floor (see the private CalculateRawDamage).
            int totalDamage = CalculateRawDamage(attacker, target, action, comboAmplifier, roll, rollBonus);

            // From here on every % change is its own step, floored to a whole number, in this order. Reductions never sum
            // with each other, so stacking them can't reach 100%.
            // 1. Weaken on the attacker.
            long weakenBp = StatusCombatModifiers.WeakenBp(attacker);
            if (weakenBp != FixedMath.One)
                totalDamage = FixedMath.ApplyBp(totalDamage, weakenBp);

            if (action != null)
            {
                // 2. Tag matchups (element / class / rarity tags vs the target).
                long tagBp = FixedMath.ToBp(Combat.TagDamageCalculator.GetDamageModifier(action, target));
                if (tagBp != FixedMath.One)
                    totalDamage = FixedMath.ApplyBp(totalDamage, tagBp);
                // 3. Verb presets (CASH IN, DETONATE, RECKONING, …): a whole-number add, read before the hit spends the store.
                totalDamage += VerbPresets.GetDamageBonus(attacker, target, action, totalDamage);
            }

            // 4. Enemy prefixes that change damage taken (Skeleton / Ghost by weapon type, Frozen brittle).
            if (target is Enemy affixTarget && affixTarget.Affixes.Count > 0)
                totalDamage = FixedMath.ApplyBp(totalDamage, Math.Max(0, FixedMath.ToBp(EnemyAffixRuntime.DamageTakenMultiplier(affixTarget, attacker))));
            // 5. Passive TAKEN lines on the defender (2026-11-29): TAKEN -20% = 20% less damage taken.
            if (target is Character takenBy && !ReferenceEquals(takenBy, attacker))
                totalDamage = CrossWires.ScaleTaken(takenBy, attacker, totalDamage);

            if (_sequenceTrace != null)
                _sequenceTrace.BeforeArmor = totalDamage;
            // 6. The hero's block (user 2026-12-30: before armor; armor then reduces only what is left).
            int beforeBlock = totalDamage;
            if (block != null)
                totalDamage = block.Take(totalDamage);
            if (_sequenceTrace != null)
                _sequenceTrace.Blocked = beforeBlock - totalDamage;

            LastArmorReduced = 0;
            bool pierce = IgnoresArmor(target, action);
            bool inSwing = InMultiHitSwing;
            int minimumDamage = inSwing ? 0 : Math.Max(1, GameConfiguration.Instance.Combat.MinimumDamage);
            // The minimum never gives back what a block took off.
            if (totalDamage < beforeBlock)
                minimumDamage = Math.Min(minimumDamage, totalDamage);
            int finalDamage;
            int reducedAmount;

            if (target is Character defender)
            {
                var mit = ClassDefenseCalculator.ApplyIncoming(defender, totalDamage, pierce, mitigationHitIndex);
                finalDamage = mit.Remaining;
                reducedAmount = mit.ReducedAmount;
                LastArmorReduced = Math.Max(0, mit.ReducedAmount);
                if (mitigationHitIndex == 0)
                {
                    defender.LastHitArmorPercent = (int)Math.Round(mit.DrPercent * 100.0, MidpointRounding.AwayFromZero);
                    defender.LastHitArmorLost = 0;
                }
                finalDamage = ApplyIncomingStatus(target, finalDamage);
                if (finalDamage > 0 && finalDamage < minimumDamage)
                    finalDamage = minimumDamage;
            }
            else
            {
                int targetArmor = DamageCalculator.ResolveTargetArmor(target, action);
                finalDamage = Math.Max(minimumDamage, totalDamage - targetArmor);
                reducedAmount = Math.Max(0, totalDamage - finalDamage);
                finalDamage = ApplyIncomingStatus(target, finalDamage);
                if (finalDamage <= 0 && !inSwing)
                    finalDamage = 1;
            }

            if (_sequenceTrace != null)
            {
                _sequenceTrace.Block = reducedAmount;
                _sequenceTrace.Final = finalDamage;
            }

            if (sw != null)
            {
                sw.Stop();
                CombatHotPathMetrics.RecordDamageCalculator(sw.Elapsed);
            }

            return finalDamage;
        }

        /// <summary>
        /// Calculates damage reduction from armor and other sources
        /// </summary>
        public static int ApplyDamageReduction(Actor target, int damage, Action? action = null, int? defenseFace = null, int? attackFace = null, int mitigationHitIndex = 0)
        {
            bool pierce = IgnoresArmor(target, action);
            int remaining;
            if (target is Character defender)
            {
                remaining = ClassDefenseCalculator.ApplyIncoming(defender, damage, pierce, mitigationHitIndex).Remaining;
            }
            else
            {
                int armorReduction = ResolveTargetArmor(target, action);
                remaining = damage - armorReduction;
            }

            // Damage-reduction store (bp; 5,000 = 50% less): its own floored step.
            if (target.DamageReductionBp > 0)
                remaining = FixedMath.ApplyBp(remaining, Math.Max(0, FixedMath.One - target.DamageReductionBp));

            int finalDamage = Math.Max(GameConfiguration.Instance.Combat.MinimumDamage, remaining);
            if (target is Character remainingHero && remaining <= 0)
                return 0;
            return finalDamage;
        }

        /// <summary>
        /// Enemy BASE damage at its level: <see cref="EnemySystemConfig.BaseDamageCurve"/> (points, e.g. 3.1 at L1) ×
        /// the enemy's hit shape. The hit shape is identity HitDamage (slow or fragile enemies hit harder per swing), or the
        /// archetype damage multiplier with identity off. Basis points (3.1 → 31,000); it depends only on the enemy, so a
        /// port precomputes it at spawn. Direct-stat lab enemies use their Damage field.
        /// </summary>
        public static long GetEnemyBaseDamageBp(Enemy enemy)
        {
            if (enemy.UsesDirectCombatStats())
                return Math.Max(0, enemy.GetAttributeDamageBonus()) * FixedMath.One;
            long bp = FixedMath.ToBp(GetEnemyBaseDamageCurveAt(enemy.Level));
            double shape = enemy.Identity is { } identity ? identity.HitDamage : enemy.GetArchetypeDamageMultiplier();
            bp = FixedMath.ApplyBp(bp, FixedMath.ToBp(shape));
            return Math.Max(0, bp);
        }

        /// <summary>BASE curve value (points) at <paramref name="level"/>.</summary>
        public static double GetEnemyBaseDamageCurveAt(int level)
        {
            var curve = GameConfiguration.Instance.EnemySystem?.BaseDamageCurve ?? EnemySystemConfig.DefaultBaseDamageCurve();
            return curve.MultiplierAt(level);
        }

        /// <summary>Enemy flat base damage, floored to whole points (display).</summary>
        public static int GetEnemyBaseDamage(Enemy enemy) => (int)FixedMath.FloorDiv(GetEnemyBaseDamageBp(enemy), FixedMath.One);

        /// <summary>
        /// Every enemy-only multiplier on its BASE for previews: STAT (STR) × (1 + damage affixes + encounter).
        /// Live combat applies the same pieces in their buckets (CalculateRawDamage).
        /// </summary>
        public static double GetEnemyDamageScaling(Enemy enemy)
        {
            double increased = 1.0 + EnemyAffixRuntime.DamageBonus(enemy) + (enemy.EncounterDamageMultiplier - 1.0);
            return enemy.GetStrengthDamageMultiplier() * Math.Max(0, increased);
        }

        /// <summary>
        /// Preview of a hit's damage after the hero's Defense and incoming-damage statuses (no state is consumed):
        /// the same hero mitigation the swing's damage resolution uses for a single hit.
        /// </summary>
        public static int PreviewMitigatedOnHero(Character defender, Action? action, int incoming)
        {
            bool pierce = IgnoresArmor(defender, action);
            int remaining = ClassDefenseCalculator.ApplyIncoming(defender, incoming, pierce, 0).Remaining;
            remaining = ApplyIncomingStatus(defender, remaining);
            int minimumDamage = Math.Max(1, GameConfiguration.Instance.Combat.MinimumDamage);
            return remaining > 0 && remaining < minimumDamage ? minimumDamage : remaining;
        }

        /// <summary>7–8. Incoming set reductions on the target, each its own floored step.</summary>
        private static int ApplyIncomingStatus(Actor target, int damage)
        {
            long animalBp = FixedMath.ToBp(AnimalSetController.GetIncomingDamageMultiplier(target));
            if (animalBp != FixedMath.One)
                damage = FixedMath.ApplyBp(damage, animalBp);
            long materialBp = FixedMath.ToBp(MaterialSetController.GetIncomingDamageMultiplier(target));
            if (materialBp != FixedMath.One)
                damage = FixedMath.ApplyBp(damage, materialBp);
            return damage;
        }

        /// <summary>
        /// True when this swing ignores Defense DR (action pierce, or the target is pierced).
        /// </summary>
        public static bool IgnoresArmor(Actor? target, Action? action = null)
        {
            if (action?.CausesPierce == true)
                return true;
            return target != null && target.HasPierce && target.PierceTurns > 0;
        }

        /// <summary>
        /// Base Defense rating for the target (hero gear+/effects, enemy Armor minus combat shred).
        /// Can be negative. Returns 0 when <paramref name="action"/> has pierce or the target is under pierce.
        /// </summary>
        public static int ResolveTargetArmor(Actor target, Action? action = null)
        {
            if (target == null)
                return 0;
            if (IgnoresArmor(target, action))
                return 0;
            if (target is Character character)
                return character.GetMaxArmor();
            return 0;
        }

        /// <summary>True when the action carries the hero's highest class-point tag (barbarian/warrior/rogue/wizard).</summary>
        private static bool ActionHasHeroPrimaryClassTag(Character hero, Action action)
        {
            if (action?.Tags == null || action.Tags.Count == 0)
                return false;
            string primary = ResolvePrimaryClassTag(hero);
            if (primary.Length == 0)
                return false;
            return GameDataTagHelper.HasTag(action.Tags, primary);
        }

        private static string ResolvePrimaryClassTag(Character hero)
        {
            int barb = hero.BarbarianPoints;
            int war = hero.WarriorPoints;
            int rog = hero.RoguePoints;
            int wiz = hero.WizardPoints;
            int max = Math.Max(Math.Max(barb, war), Math.Max(rog, wiz));
            if (max <= 0)
                return "";
            if (barb == max) return "barbarian";
            if (war == max) return "warrior";
            if (rog == max) return "rogue";
            if (wiz == max) return "wizard";
            return "";
        }
    }
}
