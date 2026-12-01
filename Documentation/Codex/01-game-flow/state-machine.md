[Codex](../README.md) › [Game flow](README.md) › State machine

# State machine

The game is one state machine: a `GameState` value decides which screen is drawn and which handler gets the next key
press. `Program.Main` either starts the Avalonia window (one `GameCoordinator`, one `GameStateManager`) or runs a
headless mode (MCP server, sims, linters, tests) that drives the same handlers without a screen. The state manager also
keeps a registry of characters, each with its own dungeon / room context, so the Stable can run several heroes at once.

**Zoom out:** [Game flow](README.md) · **Zoom in:** [ARCHITECTURE.md](../../ARCHITECTURE.md) (older file list; see
Loose ends) · **Related:** [dungeon-run.md](dungeon-run.md), [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md),
[../10-tools/mcp-server.md](../10-tools/mcp-server.md), [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **One state, one screen, one input owner.** Every key press goes to the handler of the current `GameState`; there is
  no second input channel, except the modal prompts that sit over a state (the run's Esc menu, the continue / leave
  prompt).
- **Every transition is allowed.** `GameStateValidator.ValidateStateTransition` returns true for every pair; the flow is
  enforced by the handlers, not by a transition table.
- **Developer screens stay out of player builds.** 11 states (Testing, DeveloperMenu, BattleStatistics, VariableEditor,
  TuningParameters, ActionEditor, CreateAction, EditAction, ViewAction, DeleteActionConfirmation, ActionInteractionLab)
  can only be entered when `DevBuild.IsEnabled` (env `DF_DEV_BUILD`, else on in Debug builds, off in Release).
- **Headless and windowed play are the same code.** MCP agents, the sim bots and the Stable's background fighters run the
  real handlers; only the screen and the input source differ.
- **Characters own their run.** The current dungeon and room live on the active character's `CharacterContext`, not on
  the game, so switching characters switches runs.

## How it works

**Entry.** `Program.Main(args)` dispatches on `args[0]`:

| `args[0]` | Runs |
|---|---|
| none | Avalonia GUI (single instance, mutex `DungeonFighter-v2-GUI-SingleInstance`); turns on `FighterHistory.RecordingEnabled` and `StableRosterSync.Enabled` |
| `MCP` | MCP server on stdout (console text moved to stderr) |
| `DUNGEONSIM`, `BUILDLAB`, `PLAYTODEATH`, `PLAYTODEATHBATCH`, `RUNLOG`, `FIGHTLOG`, `FUNDMATRIX`, `SEQLAB`, `CARDSNAP`, `ACTIONVALUE`, `SKILLVALUE`, `STATVALUE`, `ITEMSTATS`, `MCPSMOKE` | headless sims and probes ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)) |
| `RULELINT`, `RULEREF`, `RULEPARSE`, `RULECHECK` | rule tooling ([../03-rules/rule-tooling.md](../03-rules/rule-tooling.md)) |
| `--run-tests`, `--run-test-filter`, `--list-test-suites`, `TEST` | tests ([../10-tools/testing.md](../10-tools/testing.md)) |
| `PUSH_SHEETS`, `PULL_SHEETS`, `PUSH_ACTIONS`, `UPDATE_ACTIONS`, `PARSE`, ... | Google Sheets content sync |
| `TUNESIM`, `WRSOLVE`, ... (retired 2026-11-04) | prints a removal notice |

Headless modes turn on fast pacing (`SimulationPacing.EnableFastMode`), accept `--patch <name>` for that run, and print
a `Provenance:` line. If the balance patch (or a base in its chain) failed to load, a tool run stops with exit code 3
unless `DF_ALLOW_DEFAULT_CONFIG=1`.

**Window.** `App` builds `MainWindow`, which creates the `GameCoordinator` (`Code/Game/Game.cs`) and hands it the
`CanvasUICoordinator`. `GameCoordinator.SetUIManager` calls `HandlerInitializationService.Initialize`, which builds
every screen handler, wires their events to the coordinator's `Show*` methods, and returns the `GameInputRouter`.
It also registers a best-effort save of the living active hero on window close.

```mermaid
flowchart TD
    KEY["key / click"] --> GC["GameCoordinator.HandleInput"]
    GC -->|"run Esc menu open"| ESC["EscapeKeyHandler"]
    GC --> IR["GameInputRouter.RouteInput"]
    IR -->|"switch CurrentState"| H["state handler<br/>(MainMenuHandler, ...)"]
    H -->|"TransitionToState"| SM["GameStateManager"]
    SM -->|"DevBuild gate, validator"| SC["StateChanged event"]
    SC --> UI["UI: animations, display mode,<br/>persistent chrome"]
    H -->|"Show* callbacks"| GSC["GameScreenCoordinator<br/>renders the screen"]
```

**States.** `GameState` has 30 values. The player-facing ones, grouped:

| Group | States |
|---|---|
| Front | `MainMenu`, `LoadCharacterSelection`, `CharacterSelection`, `Stable`, `Settings` |
| New game | `TrainingGroundOffer`, `PreWeaponPathIntro` (skipped by default), `WeaponSelection`, `CharacterCreation` (not reached by the new-game flow) |
| Hub | `GameLoop` (the inventory screen in the window), `Inventory`, `SkillTree`, `CharacterInfo`, `RegionTravel`, `DungeonSelection` |
| Run | `Dungeon` (rooms, prompts), `Combat` (a fight is running), `DungeonCompletion`, `Death` |
| Dev | the 11 dev-only states above |

`TransitionToState(newState)`: refuse a dev-only state outside a dev build (logs a warning, returns false) → validator
(always true) → set `CurrentState` → raise `StateChanged(previous, new)`. Handlers usually transition first and then
render through `GameScreenCoordinator`. While a fight runs, `EnemyEncounterHandler` moves `Dungeon` → `Combat` and back,
so UI policy (strip reorder lock) can read the state; `PushComboStripEncounterLock` / `PopComboStripEncounterLock` count
nested locks on top.

**Input routing.** `GameInputRouter.RouteInput` switches on `CurrentState` and calls that handler. In `Dungeon` /
`Combat` the only input that does anything is the continue / leave prompt (`DungeonExitChoiceHandler.IsWaitingForChoice`)
and log scrolling; fights take no input. `MenuInputRouter` / `MenuInputValidator` add per-state validation rules
([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)).

**Characters.** `GameStateManager` holds a `CharacterStateManager` over a `CharacterRegistry`:

| Call | Does |
|---|---|
| `AddCharacter(c, id?)` | registers the hero, makes an id `{Name}_{Level}_{8 hex}` when none is given (the save file name), registers the name for keyword coloring |
| `SwitchCharacter(id)` | makes that hero active, raises `CharacterSwitched` |
| `GetActiveCharacterContext()` | the active hero's `CharacterContext`: `ActiveDungeon`, `ActiveRoom`, `InventorySnapshot`, `CharacterId`, `LastActive` |
| `RemoveCharacter(id)` | drops a hero (after death) |

`CurrentPlayer`, `CurrentDungeon` and `CurrentRoom` read and write the active context; the legacy single-character
fields are only a fallback when the registry is empty. `CurrentInventory` is the active hero's bag. `AvailableDungeons`
(the dungeon offer) stays on the manager.

**The Stable.** `StableManager` runs several saved heroes at once, each in its own headless `GameCoordinator` with its
own state manager. A fighter is `AtHub`, `Exploring`, `AwaitingExit`, `Dead` or `InHand` (checked out to the main game).
The continue / leave prompt reaches the Stable screen through `DungeonExitChoiceHandler.BeginScopedExitDecider`, an
`AsyncLocal` override for that fighter's run.

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/Program.cs` / `Program` | entry, headless dispatch, provenance and patch-load guard, GUI launch |
| `Code/UI/Avalonia/App.axaml.cs`, `MainWindow.axaml.cs` | window lifetime; creates the coordinator |
| `Code/Game/Game.cs` / `GameCoordinator` | owns the state manager and every handler; `Show*` screen methods; save on close |
| `Code/Game/Services/HandlerInitializationService.cs`, `Code/Game/Handlers/HandlerInitializer.cs` | builds and wires the handler graph (e.g. `WeaponSelectionHandler.StartFirstDungeon` → `DungeonSelectionHandler.StartFirstDungeonAsync`) |
| `Code/Game/GameState.cs` / `GameState` | the state enum |
| `Code/Game/GameStateManager.cs` / `GameStateManager` | current state, transitions, events, active-character accessors, strip lock |
| `Code/Game/GameStateValidator.cs` | transition check (allows all) |
| `Code/Config/DevBuild.cs` / `DevBuild` | dev-only states, `AllowsClone` |
| `Code/Game/CharacterStateManager.cs`, `CharacterRegistry.cs` | multi-character registry, id generation |
| `Code/Entity/CharacterContext.cs` | per-character dungeon / room / inventory snapshot |
| `Code/Game/Input/GameInputRouter.cs`, `EscapeKeyHandler` | per-state input dispatch, Esc menus |
| `Code/Game/GameScreenCoordinator.cs` | standard screen transitions and renders |
| `Code/Game/Stable/StableManager.cs`, `StableHandler.cs`, `StableFighter.cs` | the Stable |

**Extension points.**

- To add a screen: add a `GameState` value, a handler with `HandleMenuInput`, build it in
  `HandlerInitializationService`, add a `case` in `GameInputRouter.RouteInput` (and in `GameCoordinator`'s refresh
  switch if the screen redraws on zoom / resize), and a choice list in `MCP/AgentChoiceBuilder.cs` so agents can use it.
- To make a screen developer-only: add it to `DevBuild.IsDevOnlyState`.
- To add a headless tool: a branch in `Program.Main` and its name in `ShouldEnableSimulationFastPacing`.

## Data and knobs

| Setting | Default | Effect |
|---|---|---|
| env `DF_DEV_BUILD` | unset (Debug build = on) | `1`/`true`/`yes` or `0`/`false`/`no` overrides the build default |
| env `DF_ALLOW_DEFAULT_CONFIG` | unset | `1` lets a tool run on default values when the patch failed to load |
| `--patch <name>` | active patch | headless runs only |
| `GameData/PatchProfile.json` | `activeBalancePatch` (gitignored) | which balance patch loads ([../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)) |

## Connections

- Reads: `GameConfiguration` ([../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)).
- Drives: every screen ([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)), the run
  ([dungeon-run.md](dungeon-run.md)).
- Used by: the MCP server's `GameWrapper` ([../10-tools/mcp-server.md](../10-tools/mcp-server.md)), the sim runners
  ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)), the Stable.

## Loose ends

- `GameStateValidator` allows every transition; its comments list rules that were never added.
- `GameCoordinator` still constructs a `GameInputHandler` (`Code/Game/GameInputHandler.cs`) in every constructor, but
  input goes through `GameInputRouter`; the old handler is never called.
- `GameState.CharacterCreation` and `CharacterCreationHandler` are reachable only through
  `GameScreenCoordinator.ShowCharacterCreation`, which nothing in the new-game flow calls (Rebuild 1.8 goes from weapon
  pick straight into the first dungeon).
- `Code/Game/Game.cs`'s class comment ("orchestrates 10 managers, ~280 lines") is stale: the class is `GameCoordinator`,
  849 lines. [ARCHITECTURE.md](../../ARCHITECTURE.md) still lists `Code/World/DungeonRunner.cs` (gone) and
  `character_save.json` (legacy single save).
