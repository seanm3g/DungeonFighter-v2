# Card rules: one effect column (plan, 2026-11-23)

## Goal

A card is its **body** plus its **rules**.

- **Body**: name, damage, hits, speed, block, tags, tier, rarity, description.
- **Rules**: a list of rule strings in the same grammar items and skills use (`CrossWireRule`). They fire only on the card's own swing, as card rules do today (`ActionRules`).

Every effect a card has today moves into `rules`. Then the engine has one path for card effects, and the sheet, the editor, the bot and tooltips each read one column.

## Where card effects live today (Actions.json, 221 cards)

| Column(s) | Cards | Engine path | Notes |
|---|---|---|---|
| `verb` (APPLY 23, CASH 15, RELEASE 2, DETONATE 1) | 41 | card rules (`ActionRules.FromVerb`) | already a rule |
| `triggerBundlesJson` | 31 | card rules (`ActionRules`) | WHEN + `mechanics` id + count; 21 mechanics ids (heal, strip_*, retrigger_*, replace_next_roll, crit_face_min, salvage_miss, hero_action_damage) |
| `cadenceBundlesJson` | 110 | timing system (`CadenceTiming`, `CadenceScopedBuffApplicator`) | TURN 66, ACTION 27, DUNGEON 10, FIGHT 7; `timing` options on 18 |
| `actionAttackBonusesJson` | 83 | timing system | **derived**: all 83 match the stat columns plus the cadence bundle exactly (0 mismatches), so it is a cache, not data |
| `damageMod` `speedMod` `ampMod` `multiHitMod` `weaponDamageMod` `weaponSpeedMod` `heroHit` `heroCombo` `heroCrit` `heroSTR/AGI/TECH/INT` `heroHeal` | ~90 | timing system | the amounts the cadence bundle's `mechanics` names point at |
| status columns `weaken` `expose` `harden` `slow` `pierce` `disrupt` `confuse` + `selfTargetEffects` | ~25 | whole-row apply (skipped for parts a card rule owns, `ActionTriggerOwnership`) | the amount sits in the column; the cadence bundle gives the duration |
| `materialScale` + `keywordScale` + `scaleFormula` | 18 | convert-card damage scaling | three columns for "+n damage per unit of a currency" |
| old event columns `onCrit` `onKill` `onMiss` `onRoomsCleared` `onRollValue`, `triggerConditions` | ~9 | old trigger path | ROLL FIFTEEN, ROOM CLEAR HEAL, … |
| `cost` (HP 5), `lifesteal`, `opener`, `finisher`, `target` | ~8 | each its own code | |

The code behind the extra columns: ~6,900 lines across the sheet column families, spreadsheet DTOs and converters, cadence editor sync, the attack-bonus model and the action model converter, plus 11 files that read the row-apply / cadence buff path.

## What the rule grammar is missing

Each gap is listed with the smallest change that closes it. "Reuse" means an existing verb takes it on.

1. **Timed bonuses (the big one).** Cards grant stat bonuses over a span: this swing, the next N rolls (TURN), the next N strip slots (ACTION), the fight, the dungeon. Optional timing: slot, delay, shape ramp/decay/charge, every, perSlot, slotIf, untilMiss, ifTag, perTag. The rule grammar now spells part of this three ways (`SWING`, `NEXT … FOR k RAMP|DECAY IFTAG`, `BUFF … FOR fight|dungeon`), plus `CRITFACE`.
   **Change:** one verb, `GRANT stat n FOR swing | rolls k | slots k | fight | dungeon [timing options]`, compiled onto the existing `CadenceTiming` grant code, so there is one engine for timed bonuses. SWING, NEXT, BUFF and CRITFACE become spellings of GRANT. Stats: DAMAGE SPEED AMP MULTIHIT HIT COMBO CRIT STR AGI TEC INT WEAPONDAMAGE WEAPONSPEED HEAL.
2. **Statuses.** Reuse: `APPLY weaken 1` (target) and `ADD harden 1` (self; replaces `selfTargetEffects`). A status's duration comes from the status, as it does when items and skills apply it.
3. **Currency scaling on converts.** Reuse CASH with a per-card rate: `CASH GRAZE all INTO DAMAGE 5` replaces the three scale columns, so converts and cash-ins become one thing.
4. **Old event columns.** Plain rules: `ONCRITICAL -> …`, `ONKILL -> …`. With IF available on cards, ROLL FIFTEEN becomes `ONATTACK IF ROLL=15 -> HEAL 6`, and NATURAL SEVEN becomes `ONATTACK IF NATROLL=7 -> HEAL 10` (new self key NATROLL, the die face). ONROLLVALUE and ONNATURALROLL can then retire.
5. **Cost.** Either a body field (kept as it is) or a verb `PAY HP n%` that raises ONSELFCOST. **Your call** (decision D3).
6. **One-offs with no home yet.** Each gets a store or verb, or is cut if it isn't worth one:
   - pierce (3 cards)
   - disrupt (3)
   - confuse (1)
   - advantage / disadvantage (1 each)
   - exploding dice (1)
   - lifesteal (1; `HEAL n%` of damage may already cover it)
   - opener / finisher (`IF SLOT=1` / `IF SLOTSLEFT=0` cover it)
   - target

## Phases

Each phase ends green: tests pass, plus the equivalence check from phase 0.

**Phase 0: inventory and oracle.**
- Write a card snapshot tool. For every card it runs one scripted swing on fixed seeds (Action Lab / SEQLAB style) and records what happened: damage, grants queued (stat, span, amounts per roll), statuses applied, stores changed, strip moves, HP paid.
- That snapshot is the oracle for every later phase. Seeded DUNGEONSIM runs are bit-identical when nothing changes, so a fixed-seed sim pair is the second oracle.
- List the bot and pricing readers of card columns: RulesSynergy, ItemValueModel, ACTIONVALUE / SEQLAB, MCP `get_action_details`, tooltips, the Action Lab.

**Phase 1: grammar.**
- Add GRANT (over `CadenceTiming`), the CASH per-card rate, NATROLL, and PAY if chosen.
- Map SWING, NEXT, BUFF and CRITFACE onto GRANT.
- Give each one-off a home.
- Unit tests only; no data changes.

**Phase 2: converter, side by side.**
- A one-time converter writes a `rules` array on every card from its columns and keeps the columns.
- The loader builds the card from `rules` when present (flag `cardRulesOnly`, off by default).
- Run the snapshot both ways: every card must match. Then run the seeded sim pair: outputs must be identical.

**Phase 3: readers.**
- Switch the bot, pricing, tooltips, MCP details and the Action Lab to read card rules.
- Check with the paired first-hub ScoreFinal (bot-change protocol) that the bot didn't drift.

**Phase 4: authoring.**
- The sheet gets one RULES column (pull and push). The in-game action editor gets a rules text box that shows parse errors.
- The per-event column families, cadence editor sync and attack-bonus JSON leave the sheet code.

**Phase 5: delete.**
- Drop the old columns from Actions.json, the row-apply path, `ActionTriggerOwnership`, `actionAttackBonusesJson`, the spreadsheet trigger fields and the old event columns.
- Retire ONROLLVALUE and ONNATURALROLL.
- Saves name actions rather than store columns, so no save migration (to confirm in phase 0).
- Expected: a few thousand lines out.

**Phase 6: confirm.**
- Seeded DUNGEONSIM pair, old vs new, must be identical. Any difference is a bug, not a balance change.
- Update CLAUDE.md and The Wiring: card mechanics (section 4h) collapses to "body + card rules".

## Phase 0 results (2026-11-23)

**The oracle: `DF.exe CARDSNAP [--level 30] [--fights 3] [--seed 1] [--card NAME] [--out dir] [--compare old-summary.tsv]`** (`Code/Game/Tuning/Profiles/CardSnapshotRunner.cs`)

- **What it runs:** every hero card from Actions.json (218; the 3 enemy-tagged swarm rows are skipped) in two strips: card first, and card last, with two plain weapon basics around it.
- **Setup:**
  - three seeded fights per strip at L30 vs Goblin
  - hero HP ×20 and enemy HP ×0.3, so fights run long enough for effects to show
  - every material currency seeded at 5
  - a material's convert card runs in typical gear made of that material, so its set is formed
- **Output:** `cardsnap.txt` (24 MB) and `cardsnap-summary.tsv` (a hash per card). The text holds the per-event combat log plus a state line on every change: hero HP and attributes, every non-zero store on both sides, and queued grants (roll grants `T[…]`, slot grants `S[…]`, the next-action bank `N[…]`). The bank needed a read-only accessor, `CharacterEffects.PeekNextActionBank()`.
- **Repeatable:** two full runs match on all 218 cards. A run takes about 85 s.
- **Sensitive:** WIND UP's +25% changed to +26% in a scratch data copy flips exactly one card (WIND UP).
- **Baseline:** `GameData/TuningRuns/cardsnap-baseline-2026-11-23/cardsnap-summary.tsv` (gitignored; `git add -f` to commit it). It holds 233 entries: 218 hero cards and 15 enemy kits.
- **How to use it:** take a baseline before a phase, then run with `--compare` against the baseline summary after. Exit code 1 lists the cards that changed.

**Readers of card effect columns: up to 82 files** (some property names, such as DamageMod and Cost, are shared with other classes, so this is an upper bound). Phase 3 must move these to card rules:

- **Bot and pricing:** `PlaythroughRulesPolicy`, `PlaythroughSmartPolicy`, `RulesSynergy`, `ItemValueModel`, `BuildLadderRunner`, `SkillValueRunner`
- **Tooltips and the strip:** `CombatActionStripBuilder` (+ `.Tooltips`, `.LegacyLines`), `ActionSynergy`, `ActionCardExternalBonusCollector`, `HoverEffectCopy`, `ModifierTooltipFormatter`, `ActionDetailRenderer`, `SkillTreeRenderer`
- **Editor:** `ActionFormSectionBuilders` (+ `.CadenceMechanics`), `ActionsTabManager`, `CreateActionFormRenderer`, `Game/Editors` (2)
- **MCP:** `ScreenDescriber`
- **Engine:**
  - `Actions/Execution` (4), `Actions/Conditional` (3), `Actions/RollModification`, `ActionCadenceDurationResolver`
  - `Combat/Verbs` (2), `Combat/Rules` (2), `Combat/Calculators` (2), `StatusEffectActionResolver`, `EffectHandlerRegistry`, `CombatEffectsSimplified`, `ActionMechanicTagProcessor`, `MaterialSetController`, `CrossWires`, `Combat/Narrative`
  - `Entity/CharacterEffects(State)`, `Game/SkillTree` (3), `World/*Affix*`, `World/EnvironmentalActions`
- **Data:** about 20 load and sheet files (they go away in phases 4–5)

**Scope found in phase 0:**

- **Enemy kits use the same columns.** EnemyActions.json's 15 templates carry `triggerBundlesJson` (4), `expose`, `lifesteal`, `weaken`, `slow`, `disrupt`, `harden`, `selfTargetEffects` and `pierce`, so they are in scope.
- **CARDSNAP's enemy pass covers them (added 2026-11-24).** Each template is the Goblin's only action, against a Sword hero with STRIKE > SLAM > STAB, on the same seeds; entries are named `enemy:<TEMPLATE>`. It uses a new diagnostics hook, `ActionLabEncounterSimulator.EnemySetup`.
  - A full run is now 233 entries, and two runs match on all of them.
  - The 218 hero entries are unchanged from the hero-only baseline.
  - Removing ENEMY SHELL's self-target Harden in a scratch copy flips only `enemy:ENEMY SHELL`.
- **Status columns are flags, not amounts, and can be dead.** `harden`, `weaken`, `slow`, `expose` and the rest load as `Causes*` booleans, so "2" means the same as "1". On ENEMY SHELL the `harden` flag does nothing at all: changing it, or removing it, leaves the snapshot identical, because `selfTargetEffects: harden` is what applies the Harden. The converter (phase 2) should therefore follow what the engine actually reads, not the column names. The snapshot is what proves it did.
- **Room hazards are out of scope.** EnvironmentalActions.json (30 rows) has its own format (`causesWeaken`, `damageMultiplier`, …).
- **Saves don't store card columns.** Saves keep card names only: `comboStripActionNames`, and each item's `gearAction` (`"SLAM"`). Phase 5 needs no save migration.
- **A behaviour worth checking:** WIND UP's next-action bank reaches +100% (`N[DAMAGE_MOD100]`) when grants pile up before a card spends them. The snapshot records today's behaviour as it is; whether stacking is intended is a design question.

## Phase 1 progress (2026-11-24)

**Done: GRANT and TOTAL**
- **GRANT:** `GRANT stat n[%] [FOR swing | rolls [k] | slots [k] | fight | dungeon] [timing] [PER …]` (`CrossWires.ParseGrant`).
  - Each span parses onto the engine its older spelling already used, so NEXT, BUFF and SWING keep working unchanged and become spellings of GRANT:
    - rolls (the default) = NEXT, a TURN group
    - fight / dungeon = BUFF, the fight / dungeon timing bags
    - swing = SWING, the card pre-damage pass
  - New: `FOR slots k` is an ACTION grant placed by the card deposit (`ActionExecutionFlow.DepositActionCadenceGroup`). The deposit gained an optional `layerCount` and `amplifyCrit`: a rule's count must not read the swinging card's own duration, and `Fire` has already crit-amplified the amount.
  - Timing words: RAMP / DECAY / CHARGE, IFTAG, PERTAG, SLOT, DELAY, EVERY, PERSLOT, SLOTIF, UNTILMISS.
  - Stats: everything a card grants, now including WEAPONDAMAGE, WEAPONSPEED, ADVANTAGE and DISADVANTAGE; fight/dungeon grants take DAMAGE, SPEED and so on as well.
- **TOTAL:** a new self key, the attack total. **Correction to the gap list:** ROLL already reads the natural die face, so no NATROLL is needed. NATURAL SEVEN becomes `IF ROLL=7`, and ROLL FIFTEEN becomes `IF TOTAL=15`.
- **CRITFACE stays its own verb.** It sets the crit face for the fight rather than adding a bonus, so it isn't a GRANT span (another correction to the gap list).
- **Checks:**
  - GrantVerb tests: 21 pass. Full suite: 420 suites pass.
  - CARDSNAP against the baseline: all 233 identical.
  - Seeded DUNGEONSIM, last commit vs this build (worktree), L13 and L40 (8 heroes, 20 dungeons): text and JSON identical. Skill and item rules are unchanged.

**Left in phase 1**
- **Card verbs (CASH, DETONATE, RELEASE) aren't rule verbs yet.** They run from the card's `verb` column in the damage calculator, before armor (`VerbPresets`). They need a rule form (`-> CASH …`), dispatched in the card pre-damage pass as SWING is.
- **Convert cards aren't plain CASH.** `materialScale` runs `MaterialSetController`'s convert: it spends the whole bank, pays the class primary stat, and pays damage flat or percent depending on the patch knobs `MaterialConvertPercentPerUnit` / `…ByKeyword`, then raises ONCASH. Either a `CONVERT` verb that calls that path, or CASH with a convert payout. A per-unit rate on CASH alone would not reproduce it.
- **Cost (D3) and the one-offs (D6)** wait on your decisions.

## Away block 2026-11-24: phases 1–4 (branch card-rules-2026-11-24)

| Commit | What | Behaviour |
|---|---|---|
| 2e1be3a7 | Phase 1: GRANT, TOTAL, card `rules` field, CASH / DETONATE / RELEASE as card rules | identical |
| 217614ae | Phase 2a: verb (41), convert-scale (18) and trigger-bundle (31) columns become card rules (`Scripts/convert-card-rules.py`) | identical in CARDSNAP, but readers were still on the columns: **take with 57af996b** |
| 57af996b | Dead `actionAttackBonusesJson` dropped (83); readers move to card rules (bot verb reads and features, gear-pool / BUILDLAB convert checks, room clears, ActionSynergy) | identical |
| c197b635 | Tooltips list card rules under Triggers; `CARDSNAP --tooltips` | text only (31 cards) |
| 1c82292a | Phase 4: RULES sheet column (read, write, usage) | identical |
| 5ed588bb | GRANT takes negative amounts, percent fight / dungeon grants keep fractions, card-rule parse test, converter `timing` family (not applied) | identical |

**How "identical" was checked:**
- CARDSNAP (233 entries) against the 2026-11-23 baseline.
- Seeded DUNGEONSIM pairs: the 04d8d23b build on the original data, against the branch build on the converted data. Identical at L13 / L40 (seed 31), L25 / L60 (seed 7) and L5 / L18 / L80 (seed 99). The sim covers the bot, loot, room clears and skills, which CARDSNAP doesn't.
- 420 suites pass. StableManager's live-feed check is timing-flaky (1 of 3 runs) and unrelated.

**Data now:** 90 hero cards have only `rules` for their verb, bundle and convert effects. No card has `actionAttackBonusesJson`. The timing and status columns remain on 101 cards; see the next section.

**Readers found the hard way:** none of these were visible to CARDSNAP. The seeded DUNGEONSIM pair and the full test suite are what catch them; run both after any data move.
- The bot read the verb column in five places, and built card features (`fx:`, heal, oncrit / onkill) from raw JSON.
- `GearActionPools.CanRollOnGear` kept converts off gear by their `materialScale`, so dropping that dead column would have put the 18 converts into gear drops.
- `RoomClearedTriggerApplicator` found room-clear cards by their bundles.

**Sheet:** a pull rewrites Actions.json from the sheet entirely. It already dropped the JSON-only `verb` / `cost` fields. Give the sheet a RULES column and push the converted cards before anyone pulls again.

### The timing and status columns: a design call (not applied)

The remaining 101 cards (cadence bundles, stat columns, status flags, self Harden, lifesteal) cannot become plain rules without changing behaviour. The legacy card path differs from rules in three ways:
1. **The granting swing:** a TURN-cadence card's column bonuses also apply to the swing that grants them, including roll bonuses on the current roll. Rules fire after the roll, so they cannot do this. GATHERING STORM's own hit is +20% at baseline.
2. **Two grants:** TURN cards grant both a bonus group (the next N rolls) and the column package (this roll), so the bonus is granted twice.
3. **Status strength:** column status flags apply at a different strength than rule APPLY. WEAKEN's Weaken cut a Goblin hit to 89 from the column but to 44 from a rule; Expose, Harden, Pierce, Disrupt and Confuse differ too. Enemies share these rows (the Goblin's JAB / TAUNT), so the change also hits enemies.

**Measured** with the converter `timing` family: same branch build, current data vs converted data, seeded DUNGEONSIM, 3 runs × 3 dungeons per class per seed.

Correction: a first measurement showed −15 pts at L13. That was a bug, not the semantics: card GRANT rules did nothing, because `ActionRules.Fire` had no NEXT / BUFF case; fixed in 36d256a2. With card GRANTs firing:

| Level | Seeds 31 / 7 / 99 | Seeds 5 / 11 / 17 |
|---|---|---|
| L5 | 91.2% → 92.1% | |
| L13 | 62.5% → 66.7% (Rogue 70 → 85) | 72.3% → 72.3% |
| L25 | 83.2% → 84.3% | 71.7% → 72.6% |
| L40 | 85.6% → 85.6% | |
| L60 | 79.2% → 81.2% | 74.7% → 73.5% |

That's about 100 dungeons per side per cell (±10 pts per class). The unified semantics are **about balance-neutral**, within noise, leaning up to +4 at L13. Hero actions per fight barely move.

**Applying it is still work:** the converted data fails about 30 tests because these readers are still on the timing columns:
- **Bot strip placement:** `RulesSynergy.TimingOf` / `TimingPosition` read the cadence bundle's timing.
- **Hover "Does" section:** built from the columns.
- **WIND UP's carry:** a ×1 grant from the strip's finisher should carry to the next cycle's opener; the `FOR slots` rule path doesn't do that yet.
- **Tests** that check a card's cadence columns.

The bot's card features already read rules (36d256a2).

**Option (b) is built** on branch `card-rules-unified-2026-11-24` (e4ea796b, on top of this branch).
- **What it does:** applies the `timing` family to 101 cards and moves the remaining readers:
  - a card's ONCOMBO rules fire once per swing (combo-end events carry IsCombo, so WIND UP had banked twice)
  - the swift / bludgeon / focus tag bonuses skip a card that GRANTs the same stat
  - bot strip timing reads GRANT timing
  - hover Does / status sections list rule statuses
- **Re-measured with that build,** 6 seeds, about 200 dungeons per side per level: clear L5 93.2 → 93.6, L13 67.5 → 69.0, L25 77.5 → 78.5, L40 85.4 → 85.9, L60 77.2 → 78.3. Hero acts per fight are unchanged except L40 (8.29 → 8.60). **Balance-neutral within noise.**

**Options:**
- **(a) Keep legacy behaviour under rule spelling.** Card GRANT / APPLY lines expand at load back into the columns the engine reads (equivalent by construction). Data becomes body + rules; the legacy timing engine stays, and so do two meanings of GRANT (card vs item / skill).
- **(b) Unify** (measured about neutral, so likely no rebalance needed). Apply the `timing` family, move the readers above, decide whether "this swing" belongs in card grants (a `FOR swing+rolls k` span, or card-scoped WHILE rules for roll bands), then re-solve the curve.
- **(c) Leave timing columns as they are.** Cards are body + rules + timing columns. Smallest change; the redundancy stays.

Untouched either way: LUCK / UNLUCK / EXPLODING DICE (dice one-offs with no value column), the 4 enemy kit status bundles (same status-strength question), and opener / finisher / target / cost (body fields, per D3).

**Phase 5 (delete):** waits on that call. The bundle path is still used by the enemy kits, and the cadence path by the 101 cards.

## Decisions for you

- **D1 When card rules fire.** Today, effects fire when the card's slot fires, which is a landed action roll. Proposal: they stay card rules that fire on the card's own swing, with `ONCONNECT` as the default WHEN (a bare effect line with no WHEN means ONCONNECT).
- **D2 Authoring.** Does the Google Sheet stay an authoring tool (RULES column, pull and push), or do Actions.json and the in-game editor become the only places cards are written? Recent card edits have been direct Actions.json commits.
- **D3 Cost.** A body field, or the `PAY` verb.
- **D4 Descriptions.** Keep the 217 hand-written descriptions, or generate them from the rules (always accurate and mechanics-only, which matches the card-description rule) with an optional override.
- **D5 Verb name.** `GRANT` for the merged timed bonus, or another word.
- **D6 One-offs.** Keep or cut pierce, disrupt, confuse, advantage/disadvantage, exploding dice and lifesteal (about 10 cards in total).

## Risks

- **Timing.** The timing system is the largest piece (110 cards, 9 timing options). GRANT has to compile onto it exactly; phase 0's snapshot is what catches a drift.
- **Bot.** The synergy bot is the calibration bot. A reader change that shifts its picks moves every balance number, hence the paired check in phase 3.
- **Sheet.** Data still in the old sheet columns is ignored once phase 4 lands. Pull the sheet once and convert before that.
