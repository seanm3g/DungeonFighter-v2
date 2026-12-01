[Codex](../README.md) › [Combat](README.md) › Combat log and narrative

# Combat log and narrative

Every swing produces three records: a mechanical log block (who, what, roll, damage, status lines), a list of
sequence steps that the board plays as a HUD (or, in F7 narrative mode, as prose), and a `BattleEvent` for the
fight's narrative and statistics. A separate event bus carries the same swing to audio, the fight recorder and the MCP
log. This page covers where those records are made; how they are drawn is on
[combat-display.md](../08-ui/combat-display.md).

**Zoom out:** [Combat](README.md) · **Zoom in:** [COMBAT_LOG_SPACING_STANDARD.md](../../COMBAT_LOG_SPACING_STANDARD.md) · **Related:** [turn-and-swing.md](turn-and-swing.md), [combat-display.md](../08-ui/combat-display.md), [color-and-text.md](../08-ui/color-and-text.md), [mcp-server.md](../10-tools/mcp-server.md)

## Design intent

- The overview log is action blocks only: mechanics, no flavor. Prose is opt-in (F7).
- The numbers in the log, the HUD and the HP bars come from the same swing result and the same damage trace.
- Simulations build none of it: a muted fight skips formatting, which was about 30% of sim time.
- Headless play (MCP) still gets one readable line per swing.

## How it works

```mermaid
flowchart LR
    R["ActionExecutionResult"] --> F["FormatAsColoredText<br/>action block + roll line"]
    R --> ST["status / mod / retrigger lines"]
    R --> SEQ["CombatSequenceBuilder.From<br/>(steps + damage trace)"]
    R --> TOK["CombatSequenceFlavorTokens"]
    F --> TD["TextDisplayIntegration<br/>→ BlockDisplayManager"]
    ST --> TD
    SEQ --> HUD["CombatSequencePresenter<br/>(timed HUD beats)"]
    TOK --> F7["CombatSequenceFlavorPresenter<br/>(F7 prose)"]
    BE["ActionUtilities.CreateAndAddBattleEvent"] --> BN["BattleNarrative"]
    BN --> FUN["FunMomentTracker"]
    BN --> FEED["CombatSceneLiveFeed<br/>(GameData/CombatLogs/)"]
    PUB["ActionEventPublisher"] --> BUS["CombatEventBus"]
    BUS --> AUD["AudioCueDispatcher"]
    BUS --> REC["PlaythroughFightRecorder"]
    BUS --> MCP["McpCombatLog"]
```

**Log block** (`ActionExecutor.ExecuteActionWithStatusEffectsColored`): the action line and roll line
(`FormatAsColoredText`), then the room structure shift line, status lines from the swing (`StatusEffectMessages`,
shown only on a hit), queued mod lines (SPEED / DAMAGE / MULTIHIT / AMP mods), nested retrigger blocks and pack
"body fell" lines. The turn handler awaits `TextDisplayIntegration.DisplayCombatActionAsync`; DoT ticks, stun skips,
room actions, regen and free-combo notices are their own system blocks (`BlockDisplayManager.DisplaySystemBlock`).
Pacing: `CombatDelayManager` (after each action; `TextDelayConfig.json`), `CombatTurnAnnouncement` (the full-screen
"whose turn" callout), `CombatTurnQueue` (the board's turn order).

**Sequence HUD** (`Code/Combat/Sequence/`): `CombatSequenceBuilder.From` turns the result into steps (roll, ladder band,
card, damage formula pieces from `DamageCalculator`'s sequence trace, Defense, statuses);
`CombatSequencePresenter` plays them as timed columns between the log's setup and punchline when
`ShouldPlay()` (not muted, not instant, not F7, a canvas is up). `CombatSwingMathExplainer` builds the hover math.
The Action Lab can step the beats by hand (`UseManualPlayback`).

**F7 narrative mode** (`DeveloperModeState.IsNarrativeCombatLog`, runtime toggle, not saved): the HUD band stays
reserved and its columns reveal as `CombatSequenceFlavorPresenter` plays prose built from `CombatSequenceFlavorTokens`.
Flavor tokens are queued on every swing so F7 can swap a block between prose and mechanics after the fact. F10
(`IsZeroDelayDevMode`) and the instant-log setting skip delays and the HUD.

**BattleNarrative** (one per fight, `CombatStateManager`): every swing and room action adds a `BattleEvent` (actor,
target, damage, roll, natural roll, combo step, crit, heal). Each event is analysed once (`BattleEventAnalyzer`,
`NarrativeTriggerEvaluator`, `TauntSystem`, text from `FlavorText.json` via `NarrativeTextProvider`); the turn handler
consumes the swing's narratives so they cannot leak onto a later swing, and the overview log does not print them. At
fight end, with `GameSettings.EnableNarrativeEvents`, a damage summary block is shown. The narrative is kept after the
fight for metrics, the fun-moment tracker, the victory limerick (`VictoryLimerickService`, prefetched on the finale
room's kill) and the ComfyUI scene feed (`CombatSceneLiveFeed`, `CombatSceneLogWriter`).

**CombatEventBus**: a process-wide publish / subscribe bus. `ActionEventPublisher` publishes `ActionExecuted`,
`ActionHit`, `ActionMiss`, `EnemyDied`, `EnemyHealthThreshold`, `ComboEnded`, low-health and status events; outcome
handlers (`OutcomeHandlerRegistry`, conditional outcomes) run on death, threshold and combo-ended events. Subscribers
are `AudioCueDispatcher`, `PlaythroughFightRecorder` (sims) and `McpCombatLog`. Rules do not subscribe: the swing
pipeline calls the rule engine directly ([events-and-resolution.md](../03-rules/events-and-resolution.md)).

**McpCombatLog**: for MCP play, folds a swing's executed / hit / miss events into one line (actor, card, roll, combo,
crit, outcome, both HP bars) plus status, kill and room-clear lines, into the session's `OutputCapture`
(`handle_input` returns them as `NewEvents`).

## Architecture

| File / class | Role |
|---|---|
| `Code/Actions/ActionExecutor.cs` | formats the swing, queues sequence steps and flavor tokens |
| `Code/Combat/CombatResults.cs` | turn handler entry, message formatters |
| `Code/Combat/BattleNarrative.cs`, `BattleNarrativeGenerator.cs`, `BattleEventAnalyzer.cs`, `NarrativeTextProvider.cs`, `NarrativeTriggerEvaluator.cs`, `TauntSystem.cs`, `FunMomentTracker.cs` | the per-fight narrative |
| `Code/Combat/Sequence/` | HUD steps, presenter, F7 prose, math explainer, damage trace |
| `Code/Combat/Narrative/` | scene packets, live feed, scene log export, victory limerick |
| `Code/Combat/Events/CombatEventBus.cs`, `CombatEventTypes.cs` | the bus and event shape |
| `Code/Actions/Execution/ActionEventPublisher.cs` | publishes swing events |
| `Code/MCP/McpCombatLog.cs` | headless log |
| `Code/Combat/CombatUiMuteScope.cs` | mute for sims and labs (`CombatManager.DisableCombatUIOutput`) |

**Extension points.** A new log line for a swing goes into `StatusEffectMessages` (or a rule's result lines); a new
HUD column is a `CombatSequenceStep` kind with matching flavor tokens; a new listener subscribes to the bus. Keep
formatting behind `CombatUiMuteScope.IsScopedMuted` so sims stay fast.

## Data and knobs

| Data / setting | Effect |
|---|---|
| `GameData/FlavorText.json` (`CombatNarratives`) | narrative lines |
| `GameData/TextDelayConfig.json` | action, message and HUD beat delays |
| `GameSettings.EnableNarrativeEvents` (default true) | end-of-fight summary |
| F7 / F10 / instant log (`DeveloperModeState`) | prose mode, zero delay, no HUD |

## Connections

- Reads: the swing result ([turn-and-swing.md](turn-and-swing.md)), damage trace
  ([damage-and-defense.md](damage-and-defense.md)).
- Read by: the canvas ([combat-display.md](../08-ui/combat-display.md), [rendering-and-layout.md](../08-ui/rendering-and-layout.md)),
  MCP ([mcp-server.md](../10-tools/mcp-server.md)), sims and the fight recorder
  ([simulation-and-bots.md](../10-tools/simulation-and-bots.md)).

## Loose ends

- `CombatTurnHandlerSimplified` calls `BattleNarrative.GetTriggeredNarrativesIfSignificant()` and discards the result:
  narrative lines are generated (and random text drawn) for every swing but never shown outside the end summary.
- `CombatEventBus` is a static singleton shared by every fight in the process, parallel sims included;
  `McpCombatLog` and `PlaythroughFightRecorder` filter by actor reference.
- `CombatStateManager.HandleEntityChange` is an empty stub.
- CLAUDE.md lists `GameData/CombatDelayConfig.json` as a timing file; no code loads it by that name (delays come from
  `TextDelayConfig.json` through `TextDelayConfiguration`).
