namespace RPGGame.Data
{
    /// <summary>
    /// Writes <see cref="SpreadsheetActionData"/> into a sheet row using the same (context, label) rules as
    /// <see cref="SpreadsheetActionDataCsvParser"/> ingestion.
    /// </summary>
    public static class SpreadsheetActionDataSheetRowSerializer
    {
        public static string[] ToRow(SpreadsheetActionData data, SpreadsheetHeader header)
            => ToRow(data, header, existingRow: null);

        public static string[] ToRow(SpreadsheetActionData data, SpreadsheetHeader header, string[]? existingRow)
        {
            int w = header.LabelByIndex.Count;
            var row = new string[w];
            for (int i = 0; i < w; i++)
                row[i] = existingRow != null && i < existingRow.Length ? existingRow[i] ?? "" : "";

            var h = header;

            h.SetCell(row, null, "ACTION", data.Action);
            h.SetCell(row, null, "DESCRIPTION", data.Description);
            h.SetCell(row, null, "RARITY", data.Rarity);
            h.SetCell(row, null, "CATEGORY", data.Category);
            h.SetCell(row, null, "DPS(%)", data.DPS);
            h.SetCell(row, null, "# OF HITS", data.NumberOfHits);
            h.SetDamagePercentCell(row, data.Damage);
            h.SetCell(row, null, "SPEED(x)", data.Speed);
            h.SetCell(row, null, ActionBlockSheetColumns.Label, data.Block);
            // Legacy DURATION / CADENCE / MECHANICS: no longer written — CADENCES triples are authoritative.
            h.SetCell(row, "MECHANICS", "MECHANICS", "", null, allowUnscopedLabelFallback: true);
            h.SetCell(row, null, "DURATION", "");
            h.SetCell(row, null, "CADENCE", "");
            h.SetCell(row, null, "MECHANICS", "");
            ActionCadenceSheetColumns.WriteToRow(h, row, data);
            h.SetCell(row, null, "OPENER", data.Opener);
            h.SetCell(row, null, "RULES", data.Rules); // no-op until the sheet has a RULES column
            h.SetCell(row, null, "FINISHER", data.Finisher);
            h.SetCell(row, null, ActionTagSyncHelper.ReservePoolColumnLabel, data.ReservePool);
            ActionConvertScaleSheetColumns.Write(h, row, data, existingRow);
            h.SetCell(row, null, "TARGET", data.Target);

            WriteHeroEnemyAccuracy(h, row, data.HeroAccuracy, isHero: true);
            h.SetCell(row, "HERO DICE ROLL MODIFICATIONS", "HIT", data.HeroHit);
            h.SetCell(row, "HERO DICE ROLL MODIFICATIONS", "COMBO", data.HeroCombo);
            h.SetCell(row, "HERO DICE ROLL MODIFICATIONS", "CRIT", data.HeroCrit);
            h.SetCell(row, "HERO DICE ROLL MODIFICATIONS", "CRIT MISS", data.HeroCritMiss);

            WriteHeroEnemyAccuracy(h, row, data.EnemyAccuracy, isHero: false);
            h.SetCell(row, "ENEMY DICE MODIFICATIONS", "HIT", data.EnemyHit);
            h.SetCell(row, "ENEMY DICE MODIFICATIONS", "COMBO", data.EnemyCombo);
            h.SetCell(row, "ENEMY DICE MODIFICATIONS", "CRIT", data.EnemyCrit);
            h.SetCell(row, "ENEMY DICE MODIFICATIONS", "CRIT MISS", data.EnemyCritMiss);

            h.SetCell(row, "HERO ATTRIBUTE MODIFICATION", "STR", data.HeroSTR);
            h.SetCell(row, "HERO ATTRIBUTE MODIFICATION", "AGI", data.HeroAGI);
            h.SetCell(row, "HERO ATTRIBUTE MODIFICATION", "TECH", data.HeroTECH);
            h.SetCell(row, "HERO ATTRIBUTE MODIFICATION", "INT", data.HeroINT);

            h.SetCell(row, "ENEMY ATTRIBUTE MODIFICATIONS", "STR", data.EnemySTR);
            h.SetCell(row, "ENEMY ATTRIBUTE MODIFICATIONS", "AGI", data.EnemyAGI);
            h.SetCell(row, "ENEMY ATTRIBUTE MODIFICATIONS", "TECH", data.EnemyTECH);
            h.SetCell(row, "ENEMY ATTRIBUTE MODIFICATIONS", "INT", data.EnemyINT);

            WriteNextActionMods(h, row, data);

            h.SetCell(row, "HERO HEAL", "HEAL", data.HeroHeal);
            h.SetCell(row, "HERO HEAL", "MAX HEALTH", data.HeroHealMaxHealth);

            h.SetCell(row, "ENEMY TARGET", "STUN", data.Stun);
            h.SetCell(row, "ENEMY TARGET", "POISON", data.Poison);
            h.SetCell(row, "ENEMY TARGET", "BURN", data.Burn);
            h.SetCell(row, "ENEMY TARGET", "BLEED", data.Bleed);
            h.SetCell(row, "ENEMY TARGET", "WEAKEN", data.Weaken);
            h.SetCell(row, "ENEMY TARGET", "EXPOSE", data.Expose);
            h.SetCell(row, "ENEMY TARGET", "SLOW", data.Slow);
            h.SetCell(row, "ENEMY TARGET", "VULNERABILITY", data.Vulnerability);
            h.SetCell(row, "ENEMY TARGET", "HARDEN", data.Harden);
            h.SetCell(row, "ENEMY TARGET", "SILENCE", data.Silence);
            h.SetCell(row, "ENEMY TARGET", "PIERCE", data.Pierce);
            h.SetCell(row, "ENEMY TARGET", "STAT DRAIN", data.StatDrain);
            h.SetCell(row, "ENEMY TARGET", "FORTIFY", data.Fortify);
            h.SetCell(row, "ENEMY TARGET", "CONSUME", data.Consume);
            h.SetCell(row, "ENEMY TARGET", "FOCUS", data.Focus);
            h.SetCell(row, "ENEMY TARGET", "CLENSE", data.Cleanse);
            h.SetCell(row, "ENEMY TARGET", "LIFESTEAL", data.Lifesteal);
            h.SetCell(row, "ENEMY TARGET", "REFLECT", data.Reflect);
            h.SetCell(row, "ENEMY TARGET", "CONFUSE", data.Confuse);

            FallbackUnscoped(h, row, data);

            WriteOptionalMechanics(h, row, data);

            if (w > 2)
            {
                string c = SheetsPushUtilities.NormalizeSheetString(data.ColumnC);
                if (c.Length > 0)
                    row[2] = c;
            }

            return row;
        }

        /// <summary>
        /// Speed/Damage/MultiHit/Amp next-action mods: AD–AG under "ENEMY BASE STATS"; AJ–AM under "HERO BASE STATS".
        /// Flat weapon speed/damage: under "ENEMY BASE" / "HERO BASE" (or … BASE STATS) → WEAPON SPEED / WEAPON DAMAGE.
        /// </summary>
        private static void WriteNextActionMods(SpreadsheetHeader h, string[] row, SpreadsheetActionData data)
        {
            const string enemyCtx = "ENEMY BASE STATS";
            const string heroCtx = "HERO BASE STATS";
            SetNextActionModCell(h, row, enemyCtx, data.EnemySpeedMod, "SPEED MOD", "ACTION SPEED", "ENEMY ACTION SPEED MOD", "ENEMY SPEED MOD");
            SetNextActionModCell(h, row, enemyCtx, data.EnemyDamageMod, "DAMAGE MOD", "ACTION DAMAGE");
            SetNextActionModCell(h, row, enemyCtx, data.EnemyMultiHitMod, "MULTIHIT MOD", "ENEMY MULTIHIT MOD");
            if (h.GetColumnIndex(enemyCtx, "AMP_MOD", null, allowUnscopedLabelFallback: false) >= 0)
                h.SetCell(row, enemyCtx, "AMP_MOD", data.EnemyAmpMod, null, allowUnscopedLabelFallback: false);
            else
                h.SetCell(row, enemyCtx, "AMP MOD", data.EnemyAmpMod, null, allowUnscopedLabelFallback: false);

            SetNextActionModCell(h, row, heroCtx, data.SpeedMod, "SPEED MOD", "ACTION SPEED", "HERO ACTION SPEED MOD", "HERO SPEED MOD");
            SetNextActionModCell(h, row, heroCtx, data.DamageMod, "DAMAGE MOD", "ACTION DAMAGE");
            SetNextActionModCell(h, row, heroCtx, data.MultiHitMod, "MULTIHIT MOD", "HERO MULTIHIT MOD");
            if (h.GetColumnIndex(heroCtx, "AMP_MOD", null, allowUnscopedLabelFallback: false) >= 0)
                h.SetCell(row, heroCtx, "AMP_MOD", data.AmpMod, null, allowUnscopedLabelFallback: false);
            else
                h.SetCell(row, heroCtx, "AMP MOD", data.AmpMod, null, allowUnscopedLabelFallback: false);

            WriteWeaponBaseMod(h, row, isHero: false, data.EnemyWeaponSpeedMod, data.EnemyWeaponDamageMod);
            WriteWeaponBaseMod(h, row, isHero: true, data.WeaponSpeedMod, data.WeaponDamageMod);
        }

        /// <summary>Writes WEAPON SPEED / WEAPON DAMAGE under HERO BASE or ENEMY BASE (falls back to … BASE STATS).</summary>
        private static void WriteWeaponBaseMod(SpreadsheetHeader h, string[] row, bool isHero, string speed, string damage)
        {
            string shortCtx = isHero ? "HERO BASE" : "ENEMY BASE";
            string statsCtx = isHero ? "HERO BASE STATS" : "ENEMY BASE STATS";
            string ctx = h.GetColumnIndex(shortCtx, "WEAPON SPEED", null, allowUnscopedLabelFallback: false) >= 0
                || h.GetColumnIndex(shortCtx, "WEAPON DAMAGE", null, allowUnscopedLabelFallback: false) >= 0
                ? shortCtx
                : statsCtx;
            SetNextActionModCell(h, row, ctx, speed, "WEAPON SPEED");
            SetNextActionModCell(h, row, ctx, damage, "WEAPON DAMAGE");
        }

        /// <summary>Writes one next-action column using the first matching header (e.g. ACTION SPEED vs SPEED MOD).</summary>
        private static void SetNextActionModCell(SpreadsheetHeader h, string[] row, string ctx, string value, params string[] labelsInPriorityOrder)
        {
            foreach (string label in labelsInPriorityOrder)
            {
                int idx = h.GetColumnIndex(ctx, label, null, allowUnscopedLabelFallback: false);
                if (idx >= 0 && idx < row.Length)
                {
                    row[idx] = SheetsPushUtilities.NormalizeSheetString(value);
                    return;
                }
            }
        }

        private static void WriteHeroEnemyAccuracy(SpreadsheetHeader h, string[] row, string value, bool isHero)
        {
            string ctx = isHero ? "HERO DICE ROLL MODIFICATIONS" : "ENEMY DICE MODIFICATIONS";
            int iTypo = h.GetColumnIndex(ctx, "ACCUARCY");
            int iOk = h.GetColumnIndex(ctx, "ACCURACY");
            if (iTypo >= 0 && iTypo < row.Length)
                row[iTypo] = SheetsPushUtilities.NormalizeSheetString(value);
            else if (iOk >= 0 && iOk < row.Length)
                row[iOk] = SheetsPushUtilities.NormalizeSheetString(value);
        }

        private static string rowValueAtLabel(SpreadsheetHeader h, string[] row, string? ctx, string label)
        {
            int idx = h.GetColumnIndex(ctx, label);
            if (idx < 0 || idx >= row.Length)
                return "";
            return row[idx];
        }

        /// <summary>
        /// Same fallbacks as <see cref="SpreadsheetActionDataCsvParser"/> when section-specific cells are empty on ingest.
        /// </summary>
        private static void FallbackUnscoped(SpreadsheetHeader h, string[] row, SpreadsheetActionData data)
        {
            void SetIf(string lbl, string v, string? raw = null)
            {
                int idx = h.GetColumnIndex(null, lbl, raw);
                if (idx >= 0 && idx < row.Length && string.IsNullOrEmpty(row[idx]))
                    row[idx] = SheetsPushUtilities.NormalizeSheetString(v);
            }

            SetIf("STUN", data.Stun);
            SetIf("POISON", data.Poison);
            SetIf("BURN", data.Burn);
            SetIf("BLEED", data.Bleed);
            SetIf("WEAKEN", data.Weaken);
            SetIf("EXPOSE", data.Expose);
            SetIf("SLOW", data.Slow);
            SetIf("VULNERABILITY", data.Vulnerability);
            SetIf("HARDEN", data.Harden);
            SetIf("SILENCE", data.Silence);
            SetIf("PIERCE", data.Pierce);
            SetIf("STAT DRAIN", data.StatDrain);
            SetIf("FORTIFY", data.Fortify);
            SetIf("CONSUME", data.Consume);
            SetIf("FOCUS", data.Focus);
            SetIf("CLENSE", data.Cleanse);
            SetIf("LIFESTEAL", data.Lifesteal);
            SetIf("CONFUSE", data.Confuse);
            SetIf("REFLECT", data.Reflect);
            SetIf("HEAL", data.HeroHeal);
            SetIf("MAX HEALTH", data.HeroHealMaxHealth);
        }

        private static void WriteOptionalMechanics(SpreadsheetHeader h, string[] row, SpreadsheetActionData data)
        {
            void L(string label, string v) => h.SetCell(row, null, label, v);

            L("REPLACE NEXT ROLL", data.ReplaceNextRoll);
            L("HIGHEST/LOWEST ROLL", data.HighestLowestRoll);
            if (string.IsNullOrEmpty(rowValueAtLabel(h, row, null, "HIGHEST/LOWEST ROLL")))
                L("HIGHEST LOWEST ROLL", data.HighestLowestRoll);
            L("DICE ROLLS", data.DiceRolls);
            L("EXPLODING DICE THRESHOLD", data.ExplodingDiceThreshold);
            L("CURSE", data.Curse);
            L("SKIP", data.Skip);
            L("JUMP", data.Jump);
            SetJumpRelativeMechanic(h, row, data.JumpRelative);
            L("DISRUPT", data.Disrupt);
            L("GRACE", data.Grace);
            L("LOOP CHAIN", data.LoopChain);
            L("SHUFFLE", data.Shuffle);
            L("REPLACE ACTION", data.ReplaceAction);
            L("CHAIN LENGTH", data.ChainLength);
            L("CHAIN POSITION", data.ChainPosition);
            L("MODIFY BASED ON CHAIN POISITION", data.ModifyBasedOnChainPosition);
            if (string.IsNullOrEmpty(rowValueAtLabel(h, row, null, "MODIFY BASED ON CHAIN POISITION")))
                L("MODIFY BASED ON CHAIN POSITION", data.ModifyBasedOnChainPosition);
            L("DISTANCE FROM X SLOT", data.DistanceFromXSlot);

            // Prefer structured bundles (count / scope / →); also keeps legacy ON HIT/KILL count cells in sync.
            ActionTriggerSheetColumns.WriteToRow(h, row, data);

            L("TRIGGER CONDITIONS", data.TriggerConditions);
            L("STAT BONUSES JSON", data.StatBonusesJson);
            L("THRESHOLDS JSON", data.ThresholdsJson);
            L("ACCUMULATIONS JSON", data.AccumulationsJson);
            L("CHAIN POSITION BONUSES JSON", data.ChainPositionBonusesJson);

            L("THRESHOLD CATEGORY", data.ThresholdCategory);
            L("THRESHOLD AMOUNT", data.ThresholdAmount);
            L("BONUS", data.Bonus);
            L("BONUS ATTRIBUTE", data.BonusAttribute);
            L("VALUE", data.Value);
            L("ATTRIBUTE", data.Attribute);
            L("RESET", data.Reset);
            L("RESET BLOCKER BUFFER", data.ResetBlockerBuffer);
            L("MODIFY ROOM", data.ModifyRoom);
            L("TAGS", data.Tags);
            L("IS DEFAULT ACTION", data.IsDefaultAction);
            L("WEAPON TYPES", data.WeaponTypes);
        }

        /// <summary>
        /// Jump (+slots) round-trips as column <c>SHIFT</c> when the sheet defines it; otherwise legacy <c>JUMP RELATIVE</c>.
        /// </summary>
        private static void SetJumpRelativeMechanic(SpreadsheetHeader h, string[] row, string value)
        {
            int shiftIdx = h.GetColumnIndex(null, "SHIFT");
            if (shiftIdx >= 0 && shiftIdx < row.Length)
                h.SetCell(row, null, "SHIFT", value);
            else
                h.SetCell(row, null, "JUMP RELATIVE", value);
        }
    }
}
