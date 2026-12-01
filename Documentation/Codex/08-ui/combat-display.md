[Codex](../README.md) › [UI](README.md) › Combat display

# Combat display

How a fight looks: the hero's action strip (the combo cards) with their tooltips, the combat board that is the default
combat view, the sequence HUD that shows each swing's math as it plays, the combat log in its mechanical and narrative
forms, health bars, the status HUD, and the hover details behind all of them. The combat engine resolves a swing at
once; the display replays it in beats so the player can follow it.

**Zoom out:** [UI](README.md) · **Zoom in:** [ARCHITECTURE.md](../../ARCHITECTURE.md) (`Code/Combat/Sequence/`, F7 notes), [COMBAT_LOG_SPACING_STANDARD.md](../../COMBAT_LOG_SPACING_STANDARD.md) · **Related:** [turn-and-swing.md](../02-combat/turn-and-swing.md), [combo-strip.md](../02-combat/combo-strip.md), [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md), [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- The combo is the thing to watch. The board puts both strips, both health bars and the last / now / next cards in
  one view; lit cards escalate per link as a chain walks toward its finisher (`ComboBoardModel`, `ComboTension`),
  louder for the hero than the enemy.
- One swing, three beats: the log's setup line, then the HUD playing the math column by column, then the log's
  punchline. HP bars hold their pre-swing value until the DAMAGE / HEAL beat (`HealthBarDisplayHold`), so the bar never
  drops before the roll is shown.
- Mechanics first, prose on request. The mechanical log is the default; the F7 narrative log rewrites each attacker's
  swings as one typed paragraph, and hovering a prose line for 1200 ms shows the mechanical block behind it
  (`CombatLogActionHoverState.ShowDelayMs`).
- The strip cards show odds as a ladder, not text: after the 2026-11-21 playtest they stopped printing
  "needs 16+ · 25%" (`ComboBoardModel`); the board's roll ruler shows the d20 bands with the roll marked.
- Every number on a card or tooltip comes from the same calculators the swing uses (`CombatActionStripBuilder`
  converts the swing's damage % to flat damage against the current defender), so the display cannot disagree with the
  result.
- Speed is the player's: Page Up / Page Down walk 0 → 0.25 → 0.5 → 1 → 2 → 3 → 4 → 5 → 10 → 20 → no delay
  (`DeveloperModeState`), and F10 skips delays outright.

## How it works

**Views.** F9 toggles the combat board (`CombatBoardLayout.Enabled`, default on); F7 cycles board → mechanical log →
narrative log. With the board on in Combat, the center column holds the enemy strip on top, the turn timeline under it,
enemy health, the hero's previous → now → next cards with the turn queue, hero health, and the hero strip at the bottom;
clicking between the health bars swaps the middle between combo cards and the log. With the board off, the action strip
sits at the top of the center column, the sequence HUD under it, and the framed combat log below.

```mermaid
flowchart LR
    EX["Swing resolved<br/>ActionExecutionResult"] --> SB["CombatSequenceBuilder<br/>record steps"]
    EX --> BLK["BlockDisplayManager<br/>action block"]
    BLK --> SET["Log: setup line"]
    SET --> PRES["CombatSequencePresenter<br/>HUD beats"]
    SB --> PRES
    PRES -->|"DAMAGE / HEAL beat"| HP["HealthBarDisplayHold<br/>release HP"]
    PRES --> PUN["Log: punchline<br/>(typewriter)"]
    PUN --> FB["Strip feedback<br/>hit / miss / combo"]
```

**Sequence HUD.** A framed two-row panel (titles over results) under the action strip, reserved only in the dungeon run
and the Action Lab (`CombatSequenceHudState.ShouldReserveBand`). Columns (`CombatSequenceHudLayout.ColumnTitles`):
ATTACKER, ROLL, OUTCOME, ACTION, DEFENSE, TARGET, EFFECTS, DAMAGE. Step kinds (`CombatSequenceStepKind`) also include
Heal, and the narrative-only Critical, CriticalMiss, Stance and Tempo beats. Each beat waits `MessageDelayMs ×
SequenceHudDelayMultiplier` (250 ms × 1.5 in `TextDelayConfig.json`); the presenter posts paints to the UI thread. In
the F7 narrative log the HUD reveals each column when its matching prose sentence appears instead of playing left to
right. The console, a muted combat and the instant log skip the HUD and keep setup and punchline.

**Combat log.** `BlockDisplayManager.DisplayActionBlock` collects an action line, roll info, status lines and
narratives into one block (`BlockMessageCollector`), spaces it by `TextSpacingSystem.BlockType`, and writes it to the
center buffer. `SetupPunchlineReservation` reserves the block's follow-up rows with the setup line so later lines fill
in place instead of scrolling. `CombatLogLineTypewriter` types each mechanical line character by character within one
`MessageDelayMs`. The narrative log (`CombatSequenceFlavorPresenter`) types one paragraph per attacker from
`FlavorText.json` banks, within `CharacterRevealRhythm.ParagraphTargetMs` (8000 ms) plus `SentencePauseMs` (250 ms) per
sentence. Each buffered swing keeps both forms (`CombatLogDualView`), so F7 converts the existing log without re-running
combat. Ctrl+C copies the log; right-click saves a combat scene JSON to `GameData/CombatLogs/`.

**Strip and cards.** `CombatActionStripBuilder.BuildPanelData` builds one `ActionPanelInfo` per strip slot (5 fixed
display slots, `ACTION_INFO_STRIP_FIXED_SLOT_COUNT`): name, swing damage and speed (flat or %, `ActionStripDamageLineMode`),
AMP, combo role, metadata, description and modifier tail lines. `ActionInfoStripLayout` holds the panel geometry.
After a swing, `HeroActionStripFeedback` flashes the card's border (Miss, Hit, ComboComplete); `ComboTension` drives
card states, a glow around the next card and a vignette; a red vignette shows while the hero is at or below 20% HP
(`ActionEventPublisher.LowHealthThreshold`). `CombatTurnBanner` unrolls a "YOUR TURN" / "ENEMY'S TURN" / "ROOM'S
TURN" box (VICTORY on a kill). The board's timeline (`DungeonRenderer.CombatTimeline`) shows the two turns before the
last, NOW, and the projected next turns, re-projected every paint from the live schedule.

**Tooltips and hovers.** Hover state lives in small static classes (`ActionStripHoverState`, `LeftPanelHoverState`,
`RightPanelActionHoverState`, `CombatLogActionHoverState`, `FighterRosterHoverState`, `TravelMapHoverState`); holding
Alt switches to the long form (`HoverTooltipDetailState`). Sources:

| Hover | Builder |
|---|---|
| Strip card / action in a list | `CombatActionStripBuilder.BuildColoredActionTooltipLines*`, `BuildActionTooltipLines`; card rule lines via `CardRuleLines` and `RuleText` |
| Item | `ItemTooltipFormatter`, `ModifierTooltipFormatter`, `ItemTriggerBundleDisplay` |
| Left panel stat / threshold / set / gear | `LeftPanelTooltipBuilder`, `StatTooltipFormatter`, `ThresholdModificationTooltipBuilder` |
| Status row | `StatusEffectHoverDetails` (what it does, live numbers, source, how it ends, enemy affinities), `HoverEffectCopy` |
| Combat-log prose (F7) | `CombatLogProseHoverMap` → `CombatLogProseHoverInfo` |

Tooltips are drawn by `HoverTooltipDrawing` / `HoverTooltipColoredDrawing` as an opaque box over the grid.

**Health and status.** HP bars are `CanvasProgressBar`s; `HealthTracker` keeps the previous values so the canvas can
animate the damage delta (16 ms timer). The d20 threshold bar under each health bar is `D20ThresholdBarRenderer`
(bands from `DiceRollThresholdResolver`). `StatusEffectDisplayLines` builds the status HUD for the hero (left panel)
and the enemy (right panel); icons come from `GameData/StatusArt/<effect>.png` (`StatusArt`, loaded once, missing
files remembered).

## Architecture

| File / class | Role |
|---|---|
| `Code/UI/CombatActionStripBuilder*.cs` (5 partials) | strip panel data, swing lines, tooltip lines (plain and colored), sequence summary |
| `Code/UI/ComboBoardModel.cs` | the numbers the board draws (ladder, roll ruler), testable |
| `Code/UI/Avalonia/Layout/CombatBoardLayout.cs`, `ActionInfoStripLayout.cs` | board and strip geometry, F9 state |
| `Code/UI/Avalonia/Renderers/DungeonRenderer.*.cs` | room and combat screen, board, timeline, completion and death |
| `Code/Combat/Sequence/CombatSequenceBuilder.cs`, `CombatSequencePresenter.cs`, `CombatSequenceHudRenderer.cs`, `CombatSequenceHudState.cs`, `CombatSequenceHudLayout.cs` | sequence HUD: record, play, draw, state, columns |
| `Code/Combat/Sequence/CombatSequenceFlavorPresenter.cs`, `CombatSequenceFlavorTokens.cs`, `CombatSequenceNarrativeEmphasis.cs` | F7 narrative paragraphs |
| `Code/Combat/UI/HealthBarDisplayHold.cs` | HP hold until the damage beat |
| `Code/UI/BlockDisplayManager.cs`, `Code/UI/BlockDisplay/` | action blocks, collector, typewriter, punchline reservation, renderer per backend |
| `Code/UI/CombatLogDualView.cs`, `CombatLogProseHoverMap.cs`, `CombatLogActionHoverState.cs` | F7 dual view and prose hovers |
| `Code/UI/Avalonia/Feedback/` | strip flash, combo tension, turn banner, turn spotlight, transition wipe, threshold bar feedback, Esc menu |
| `Code/UI/Avalonia/Layout/StatusEffectDisplayLines.cs`, `Code/UI/StatusEffectHoverDetails.cs`, `Code/UI/HoverEffectCopy.cs` | status HUD and its hovers |
| `Code/UI/Avalonia/HealthTracker.cs`, `Layout/D20ThresholdBarRenderer.cs` | HP delta, d20 band bar |

**Extension points.**

- To show a new swing value in the HUD: record it as a `CombatSequenceStep` in `CombatSequenceBuilder` and map its kind
  to a column in `CombatSequenceHudLayout.ColumnIndexFor`.
- To add a line to a card: extend `CombatActionStripBuilder.BuildPanelData` / the tooltip builders; take numbers from the
  calculators, never recompute them in the UI.
- To give a status its hover text: add its copy to `StatusEffectHoverDetails` / `HoverEffectCopy` and its icon to
  `GameData/StatusArt/`.

## Data and knobs

| Source | Key | Default |
|---|---|---|
| `GameData/TextDelayConfig.json` → `CombatDelays` | `ActionDelayMs`, `MessageDelayMs`, `SequenceHudDelayMultiplier`, `TutorialCombatDelayMultiplier` | 3000, 250, 1.5, 1.5 |
| `GameData/TextDelayConfig.json` → `CharacterRevealRhythm` | `ParagraphTargetMs`, `SentencePauseMs`, char delay min / max | 8000, 250, 1–40 ms |
| `GameData/FlavorText.json` | `combatNarratives.sequence*` banks | narrative sentences |
| `GameData/UIConfiguration.json` | `addBlankLines*`, `combatLogSidePaddingPercent`, `beatTiming` | log spacing and padding |
| `DeveloperModeState` | combat speed, F7 narrative, F10 instant | 1×, off, off (not persisted) |

## Connections

- The swing being shown: [turn-and-swing.md](../02-combat/turn-and-swing.md), [dice-and-rolls.md](../02-combat/dice-and-rolls.md),
  [damage-and-defense.md](../02-combat/damage-and-defense.md); the strip's rules: [combo-strip.md](../02-combat/combo-strip.md).
- Log wording and narrative banks: [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Card text and tooltip style: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md); item tooltips read
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Statuses shown in the HUD: [statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- The Action Lab reuses this display with manual stepping: [labs.md](../10-tools/labs.md).

## Loose ends

- The ARCHITECTURE.md sequence-HUD note lists the columns as ATTACKER / ROLL / OUTCOME / ACTION / DEFENSE / DAMAGE /
  EFFECTS; the code has eight columns with TARGET, and EFFECTS before DAMAGE.
- `GameConstants.NarrativeCharRevealMs` is 3 while `TextDelayConfig.json` sets 1; the constant is only the fallback
  `TextDelayLoader` uses when the config value is missing or 0.
- `CombatActionStripBuilder.LegacyLines.cs` (`BuildLines`, `BuildActiveModifierLines`) is the pre-board text strip;
  only tests call it.
