[Codex](../README.md) › [UI](README.md) › Combat display

# Combat display

How a fight looks: the hero's action strip (the combo cards) and their tooltips, the combat board (the default view),
the sequence HUD that shows each swing's math as it plays, the combat log in mechanical and narrative forms, health
bars, status lines and the hover details behind them. Combat resolves a swing at once; the display replays it in beats
so the player can follow it.

**Zoom out:** [UI](README.md) · **Related:** [turn-and-swing.md](../02-combat/turn-and-swing.md), [combo-strip.md](../02-combat/combo-strip.md), [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md), [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- The combo is the thing to watch. The board puts both strips, both health bars and the previous / now / next cards in
  one view; lit cards escalate per link as a chain walks toward its finisher, louder for the hero than for the enemy.
- One swing, three beats: the log's setup line, the HUD playing the math column by column, the log's punchline. HP bars
  hold the pre-swing value until the DAMAGE / HEAL beat, so a bar never drops before the roll is shown.
- Mechanics by default, prose on request: the F7 narrative log rewrites each attacker's swings as one typed paragraph;
  hovering a prose line for 1200 ms shows the mechanical block behind it.
- Odds are shown as a ladder, not text: after the 2026-11-21 playtest the strip cards stopped printing
  "needs 16+ · 25%"; the board's roll ruler shows the d20 bands with the roll marked.
- Every number on a card or tooltip comes from the same calculation the swing uses (damage % converted to flat damage
  against the current defender), so display and result never disagree.
- Speed belongs to the player: Page Up / Page Down walk 0 → 0.25 → 0.5 → 1 → 2 → 3 → 4 → 5 → 10 → 20 → no delay; F10
  (developer build only) skips delays outright.
- The math is shown, then the bar drops: each attack or spell's damage breakdown plays as a popup over the board, and
  the fight waits for it. Popups run on a clock, never on input; a click only makes them go faster.

## How it works

### Views

F9 toggles the board (default on); F7 cycles board → mechanical log → narrative log.

| View | Center column, top to bottom |
|---|---|
| Board (in Combat) | enemy strip; turn timeline; enemy health; the hero's previous → now → next cards beside the turn queue (hero, enemy, room in speed order); hero health; hero strip at the bottom. Clicking between the health bars swaps the middle between combo cards and the log. Between fights in a run an interlude box holds the log. |
| Log | action strip (11 rows, at least 5 card slots); sequence HUD (2 rows + 1 gap); framed combat log |

**Timeline.** A row of small cards under the enemy strip: the two turns before the last (grayed, behind a divider), the
current slot over NOW, and the next turns projected as if every roll landed its combo action. It is rebuilt each paint
from the live schedule, so a miss (combo reset), a speed change or a reordered turn reshuffles it, and cards slide to
their new slots. A change an act makes is held until that act has played and flown back up, then plays as its own beat.

**Turn banner.** A double-line box with block letters "YOUR TURN", "ENEMY'S TURN" or "ROOM'S TURN" and the turn number
unrolls from its center line when the turn changes hands and rolls up before it ends; a name too wide for block letters
is written plainly. On the board it grows out of the NOW card. A kill shows VICTORY over the fallen enemy's name.

### A swing on screen

```mermaid
sequenceDiagram
    participant C as Combat
    participant L as Log
    participant H as Sequence HUD
    participant B as Health bars
    participant S as Strip
    C->>L: setup line (rows reserved for the block)
    C->>H: recorded steps
    H->>H: play columns, one beat each
    H->>B: DAMAGE / HEAL beat releases HP
    H->>L: punchline lines typed in place
    L->>S: flash: Miss / Hit / ComboComplete
```

**Sequence HUD.** A framed two-row panel (titles over results) with 8 fixed columns:

| ATTACKER | ROLL | OUTCOME | ACTION | DEFENSE | TARGET | EFFECTS | DAMAGE |
|---|---|---|---|---|---|---|---|
| who swings | the d20 and modifiers | hit band (miss, hit, combo, crit, crit miss) | the card | damage reduction % only | who the next EFFECTS lands on | status lines | damage or heal |

DEFENSE, TARGET and EFFECTS stay visible when empty. Statuses land before the damage number, matching the board's beat
order; a swing with several effects plays several TARGET / EFFECTS pairs. Each column plays its formula pieces as
beats. Each beat waits `MessageDelayMs × SequenceHudDelayMultiplier` = 250 × 1.5 = 375 ms (× speed). The band is
reserved only from dungeon select through combat and in the Action Lab; leaving drops any leftover swing. The console,
muted combat and instant mode skip the HUD but keep setup and punchline. In the narrative log the HUD reveals each
column when its matching prose sentence appears instead of playing left to right. Narrative-only beats (critical,
critical miss, stance, tempo) are not HUD columns.

### Damage popup

Every attack or spell that hits in an on-screen fight (not muted, headless or tool fights; support cards and misses do
not stage one, the log line carries a miss) queues a damage breakdown. It plays as a popup over the board at the swing's HEALTH beat, before the HP bar drops,
and again (for anything still queued) when the turn ends; the fight holds until it closes. Rows, each shown only when
it applies:

| Row | Shows |
|---|---|
| Roll | `d20 N`, or `2d20 a,b kept N` under luck dice, plus the roll bonus and total |
| Base damage | the swing's base damage (an enemy's is unrounded, e.g. `11.74`, since its level-curve base is fractional) |
| Action, AMP, Strength, roll band | each multiplier that is not ×1, as `×m` |
| Dungeon / Repeat | the last bucket when not ×1: an enemy's home dungeon damage scale (`enemySystem.dungeonScale`), or a hero retrigger's trim |
| Queued bonus | a queued next-action damage modifier, as ± % |
| Other bonuses | whatever multiplier is left between those and the pre-rounding total |
| Convert | flat damage from a conversion |
| Status & tags | the flat change from statuses and tags before armor |
| Armor / Defense | the amount blocked (Defense when the hero is hit) |
| Hits | `×n` for a multi-hit |

A big number sits under the popup's title (block digits when there is room). It appears with the base damage row and
changes as each later row lands: over the last 60% of that row's step it eases to the running total after that row,
tinted the row's up or down color and fading back to the attacker's side color. Rows that do not change the number (the
roll) leave it alone; Hits sets it to the damage dealt. On the result step it eases to the final damage (crit color on a
crit) and the label appears under it: CRITICAL ACTION, CRITICAL, ACTION HIT or DAMAGE. Step lengths at 1×: open 280 ms,
row k (from 0) 400 + 50 k ms, so each further modification reveals slower, result 1040 ms, hold 1300 ms, close 280 ms,
scaled by the delay setting and
divided by 1 + (swings still queued, at most 2), so a busy turn plays faster. With delays off (zero-delay or the
no-delay speed step) the queue is dropped. The pause step holds the popup open. A new fight clears the queue.

### Combat log

**Mechanical log.** Each swing is one block: action line, roll info, indented status lines and narratives, spaced by
block type ([color-and-text.md](color-and-text.md#how-it-works)). The block's follow-up rows are reserved with the setup
line, so later lines fill in place instead of scrolling the block up. Each line types in character by character within
one `MessageDelayMs` (250 ms), with a sentence → word → character budget.

**Narrative log (F7).** Each attacker's swings grow one prose paragraph from the narrative banks: sentences planned
once, typed character by character within `ParagraphTargetMs` (8000 ms) plus `SentencePauseMs` (250 ms) per sentence,
re-budgeted when the paragraph grows, scaled by speed; four-space first-line indent; a blank line when the attacker
changes; enemy paragraphs stay left-justified like a book. Prose names fortune, impact and wound severity instead of numbers. Environment hazards play as their own
paragraph. Every buffered swing keeps both forms, so F7 converts the existing log without re-running combat. Hovering a
prose line for 1200 ms shows that swing's mechanical block as an opaque tip; a click dismisses it until the pointer
leaves and returns.

**Log actions.** Mouse wheel and Up / Down (Shift / Ctrl for pages) scroll; Ctrl+C copies the log as plain text;
right-click copies the log as plain text (a developer build instead saves a combat scene record and copies it).

### Strip and cards

Each strip slot shows a card panel: name, swing damage and speed (flat or %), AMP, combo role (opener, finisher,
position), metadata, description and modifier tail.

**Card art.** Action cards are laid out like trading cards: title, then the action's painting, then the text. The
painting fills a band inside the side borders, 2/5 of the card's inside rows (2 to 8 rows), cropped from the center to
the band's shape; the title and text rows keep the card's fill (a card flashing its firing beat keeps the flash color).
A fired or dimmed card darkens the painting with its text (half brightness on a dimmed hub card). Art shows on strip and
board card panels, room hazard cards on the board, and the hub's combo cards (which grow from 9 to 13 rows tall when art
is on). An action with no painting, a card under 7 rows tall, or the "Show card art" setting off leaves the card text
only. Several hundred paintings ship, covering hero, enemy and hazard actions.

The strip shows at least 5 display slots, more when the strip is longer. After a swing the card's
border flashes Miss, Hit or ComboComplete. A combo-tension value (0 on the opener, 1 when the finisher is next) drives
the card states, an accelerating glow around the next card and a vignette; a miss resets it to 0. A red vignette shows
while the hero is at or below 20% HP. Dragging cards to reorder works only outside a dungeon run.

### Hovers and tooltips

Hover shows a short tooltip; holding Alt shows the long form. Tooltips draw as an opaque box over the grid.

| Hover | Shows |
|---|---|
| Strip card or action in a list | damage, speed, AMP calculation, combo role, description, every rule line of the card in player text |
| Item | base, rolled lines, base modifier, set membership, comparison with the worn piece |
| Left panel stat / threshold / set / gear / class tag | how the number is built; threshold changes; set progress |
| Status row | what it does, how it ticks or stacks, its live numbers on this actor, what applied it, how it ends, and for enemies any tag immunity / weakness / resistance |
| Narrative prose line | the swing's mechanical block |

### Health and status

HP bars show current / max; the change animates as a delta (about 60 frames per second) once the DAMAGE / HEAL beat
releases it. Under each bar a d20 bar shows the outcome bands as colored segments with dividers. Status lines list each
status with stacks and turns, the hero's in the left panel and the enemy's in the right panel, each with a one-color
icon per status.

## System flow

| Owns | Lifetime |
|---|---|
| HUD steps, active column, reveal state | per swing |
| damage popup queue and the one showing | per turn (cleared at fight start) |
| held HP values | per swing, until the DAMAGE / HEAL beat |
| log buffer with dual forms per swing | per dungeon run (cleared by menu screens unless kept) |
| combo tension, strip flash, banner, timeline cards | per fight |
| view mode, speed step | session |

Reads: the resolved swing (attacker, roll, band, card, defense, statuses, damage), the turn schedule, both combo strips
and steps, HP, statuses, narrative banks, TextDelayConfig, speed. Writes nothing back to combat. Hears: swing resolved,
turn change, kill, combo step and reset, HP threshold crossed, fight start and end. Order per swing: setup line → HUD
beats → damage popup → HP release → punchline → strip feedback → turn banner if the turn changes hands.

```mermaid
flowchart LR
    SW["Swing result"] --> STEPS["HUD steps"]
    SW --> BLOCK["Log block<br/>mechanical + prose"]
    SCHED["Turn schedule"] --> TL["Timeline"]
    STRIP["Combo strips + step"] --> CARDS["Strip cards,<br/>tension"]
    HPS["HP, statuses"] --> BARS["Health bars,<br/>status lines"]
    STEPS -->|"DAMAGE beat"| BARS
    DELAYS[("TextDelayConfig,<br/>speed")] --> STEPS
    DELAYS --> BLOCK
    BANKS[("FlavorText<br/>narrative banks")] --> BLOCK
```

## Data and knobs

| Source | Key | Value |
|---|---|---|
| TextDelayConfig `CombatDelays` | `ActionDelayMs`, `MessageDelayMs`, `SequenceHudDelayMultiplier`, `TutorialCombatDelayMultiplier` | 3000, 250, 1.5, 1.5 |
| TextDelayConfig `CombatDelays` | `NarrativeCharRevealMs`, `NarrativeCharRevealRampChars`, `NarrativeCharRevealMaxMs`, `NarrativeSentencePauseMs` | 1, 200, 40, 250 |
| TextDelayConfig `CharacterRevealRhythm` | `ParagraphTargetMs`, `SentencePauseMs`, char delay min / max, word / sentence scale ranges | 8000, 250, 1–40 ms |
| FlavorText | `combatNarratives.sequence*` banks | narrative sentences |
| UIConfiguration | `combatLogSidePaddingPercent`, `beatTiming`, `addBlankLines*` | log layout |
| Speed ladder | steps 0, 0.25, 0.5, 1, 2, 3, 4, 5, 10, 20, no delay | starts at 1 |
| Low-HP vignette | hero HP ≤ 20% | fixed |
| Prose hover delay | 1200 ms | fixed |
| Damage popup steps (1×) | open 280, row 400 + 50 per earlier row, result 1040, hold 1300, close 280 ms | fixed |
| Card art | ActionArt: one painting per action, file name = the action name lowercased, spaces as underscores, apostrophes dropped; band = 2/5 of the card's inside rows, 2–8 rows | player setting `gameSettings.showActionArt` |

## Connections

- The swing shown: [turn-and-swing.md](../02-combat/turn-and-swing.md), [dice-and-rolls.md](../02-combat/dice-and-rolls.md),
  [damage-and-defense.md](../02-combat/damage-and-defense.md); the strip's rules: [combo-strip.md](../02-combat/combo-strip.md).
- Log wording and narrative banks: [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Card and tooltip text: [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md); item lines:
  [base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Statuses: [statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Colors, spacing and delays: [color-and-text.md](color-and-text.md); regions: [screens-and-input.md](screens-and-input.md).
