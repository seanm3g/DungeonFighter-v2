[Codex](../README.md) › [Tools](README.md) › Testing

# Testing

The test suites live in their own assembly, `DF.Tests.dll`, which the game loads at runtime by type and method name.
The same suites run from the command line, from Settings → Testing, and from MCP tools, so one set of checks covers the
rule language, the cards, item rolls, combat and the UI text.

**Zoom out:** [Tools](README.md) · **Zoom in:** [RULE_WIRING.md](../../RULE_WIRING.md) (what `RuleWiringTests` guards) · **Related:** [rule-tooling.md](../03-rules/rule-tooling.md), [card-sets.md](../04-cards/card-sets.md), [item-generation.md](../06-items/item-generation.md), [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)

## Design intent

- Test code stays out of `DF.dll` and out of game builds: `Code/Code.csproj` excludes `Tests/**`, and the game never
  references the test project.
- Tests must not change the checkout: saves go to a temp folder, and patch files a test touched are written back.
- Suites check behaviour against data, not only code: every card line parses, every ground-up card does what its text
  says, the generated rule reference is current, item rolls are deterministic for a seed.
- Mechanics tests are independent of the active balance patch where it matters: `TestConfigScope.CodeDefaults()` runs a
  block on code defaults, and the runners clear the level slot cap.

## How it works

```mermaid
flowchart LR
    BUILD["dotnet build<br/>Code/Tests/Tests.csproj"] --> DLL["DF.Tests.dll<br/>copied next to DF.exe"]
    CLI["DF.exe --run-tests /<br/>--run-test-filter"] --> TA["TestAssembly.Invoke<br/>by type + method name"]
    PANEL["Settings → Testing"] --> TA
    MCP["MCP run_*_tests"] --> TA
    TA --> DLL
    TA --> GUARD["temp save dir<br/>PatchFileSnapshot<br/>CurrenciesOverride = true"]
    DLL --> RUN["Runners → suites<br/>TestResultCollector"]
```

1. **Build.** `dotnet build Code/Tests/Tests.csproj` builds the game (project reference) and the tests, then copies
   `DF.Tests.dll` and its pdb into the game's output folder (`GameOutputDir`, default `Code/bin/Debug/net8.0/`).
2. **Load.** `TestAssembly` loads `DF.Tests.dll` from `AppContext.BaseDirectory` on first use and calls a public static
   method on a type under `RPGGame.Tests.` (e.g. `Run("Runners.ComprehensiveTestRunner", "RunAllTests")`). Missing
   DLL, type or method throws with "Rebuild the tests".
3. **Guard.** Around every call: saves go to `%TEMP%/DF.Tests/Saves` (`CharacterFileManager.SaveDirectoryOverride`);
   on the outermost call `PatchFileSnapshot` records `GameData/PatchProfile.json` and every `GameData/Patches/**/*.json`
   and afterwards writes back any file a test changed or deleted (named on stderr; new files are only named); and
   `MaterialTrigger.CurrenciesOverride` is set to true, so the material-currency subsystem, off in play since
   2026-11-29, keeps its tests. Material-trigger tests (`RuleWiringTests`, `GroundUpCardTests`,
   `GroundUpCardLiveTests`) set it back to false for their own checks.
4. **Run.** Each suite is a static class with `RunAllTests()`, asserting through `TestBase` (`AssertTrue`,
   `AssertEqual`, ... with run / passed / failed counters) into `TestResultCollector`. `ComprehensiveTestRunner` wraps
   each suite in `RunSuiteSafely`: a suite that throws is listed under "SUITES THAT CRASHED" and the run goes on.

**Command line** (`Code/Game/Program.cs`; every `--run-*` flag also enables fast pacing and `--patch`):

| Flag | Runs | Exit code |
|---|---|---|
| `--run-tests` | `ComprehensiveTestRunner.RunAllTests` (88 suites) | 0 when nothing failed and no suite crashed |
| `--run-test-filter [runner:]pattern` | `FilteredTestRunner.Run`: suites whose name contains the pattern (with or without a `Tests` suffix), optionally only in one runner (`combat`, `data`, `ui`, `game`, `world`, `actions`, `entity`, ...) | 1 when nothing matched |
| `--list-test-suites` | catalog grouped by runner | — |
| `--run-data-tests`, `--run-game-system-tests` | `DataSystemTestRunner`, `GameSystemTestRunner` | — |
| `TEST` | `TestBattleComparison.Main` (battle comparison, not a suite run) | — |

`Scripts/run-tests.ps1 [filter]` (and `run-tests.bat`) builds `Tests.csproj`, records the build time, then runs
`Code/bin/Debug/net8.0/DF.exe --run-tests`, or `--run-test-filter <filter>` when given one.

**Key suites**

| Suite | File | Guards |
|---|---|---|
| `RuleWiringTests` | `Code/Tests/Unit/RuleWiringTests.cs` | the rule language: every card, item, base modifier and skill line parses; `RULES_REFERENCE.md`, `RULE_GRID.md` and the corpus are current (fails when `DF.exe RULEREF` output is stale) |
| `RuleEngineOrderTests` | `Unit/RuleEngineOrderTests.cs` | owner order, gains first, granting item first, FIFO chains, generation cap, trace |
| `GroundUpCardTests` | `Unit/GroundUpCardTests.cs` | each ground-up card's rule lines against its description, condition met and unmet (`ActionRules.Dispatch`) |
| `GroundUpCardLiveTests` | `Unit/GroundUpCardLiveTests.cs` | the same cards through `ActionExecutor.ExecuteAction` with a fixed d20: damage and statuses, condition on vs off |
| `CardSetTests` | `Unit/CardSetTests.cs` | `DF_CARD_SET` loading and aliases (`redesign-2026-11-27`) |
| `ItemRollerTests` | `Unit/Data/ItemRollerTests.cs` | item level, line counts, tier gates, re-routing, roll-ups, base modifiers, request pins, determinism |
| `ItemGenerationLabServiceTests` | `Unit/Data/ItemGenerationLabServiceTests.cs` | the Item Generation lab's batch roller |
| `BotDecisionTests` | `Unit/BotDecisionTests.cs` | sim bot strip placement, grant scoring, hero-aware item scores |
| `TuningCliArgsSeedTests`, `ClassPlaythroughBatchTests` | `Unit/Tuning/` | seed folding, batch runner |
| `AgentGameplayTests`, `GameWrapperTests`, `DungeonFighterMCPServerTests` | `Unit/MCP/` | the MCP play path |

Folders: `Code/Tests/Unit/` by system (`Combat/` 52 files, `Data/` 77, `UI/` 128, `Game/` 33, `Rebuild/` 15 for the
core-design-pass rules, ...), `Integration/` (combat, dungeon, gameplay flow, system interaction), `Runners/`,
`Settings/`, `UI/`. Shared helpers: `TestBase`, `TestConfigScope`, `TestDataBuilders`, `TestHarnessBase`.

## Architecture

| File / class | Role |
|---|---|
| `Code/Tests/Tests.csproj` | assembly `DF.Tests`, root namespace `RPGGame.Tests`, `CopyTestsNextToGame` target |
| `Code/Utils/Testing/TestAssembly.cs` | loader, `Run` / `Invoke<T>` by name, `IsAvailable`, `NotBuiltMessage`, `PatchFileSnapshot` |
| `Code/Tests/Runners/ComprehensiveTestRunner.cs` | full run, category entry points for the Settings panel (`RunQuickTests`, `RunCombatMechanicsTests`, ...), `ExitCode` |
| `Code/Tests/Runners/FilteredTestRunner.cs`, `TestRunFilter.cs` | suite catalog and substring filter |
| `Code/Tests/Runners/*SystemTestRunner.cs` | per-domain runners; `GetSuiteEntries` feeds the catalog |
| `Code/Tests/TestBase.cs`, `TestResultCollector.cs` | asserts and totals |
| `Code/Tests/TestConfigScope.cs` | code-default config for a block (`GameConfiguration.UseCodeDefaultsForTests`) |
| `Code/UI/Avalonia/Managers/TestRunnerUI.cs`, `TextBoxTestRunner.cs`, `TestExecutionOrchestrator.cs` | Settings → Testing buttons ([labs.md](labs.md)) |
| `Code/MCP/Tools/TestTools.cs`, `Tools/Utilities/TestRunner.cs` | MCP test tools ([mcp-server.md](mcp-server.md)) |

**Adding a suite.** Write a static class under `Code/Tests/Unit/<System>/` with `public static void RunAllTests()`,
then register it by hand: a `RunSuiteSafely("Name", ...)` line in `ComprehensiveTestRunner.RunAllTests` and a
`TestSuiteEntry("<runner>", "Name", ...)` in `FilteredTestRunner.BuildCatalog` (or the runner's `GetSuiteEntries`).
Nothing discovers suites by reflection. A rename in `Tests/` needs the matching string in `TestAssembly` callers
(`Program.cs`, the Settings managers, `TestRunner.cs`).

## Data and knobs

| Setting | Meaning |
|---|---|
| `GameOutputDir` (Tests.csproj) | where `DF.Tests.dll` is copied; `mcp-server.ps1` points it at its `_mcp` build folder |
| `lootSystem.comboSlotCapByLevel` | cleared by `TestBase.ClearBalancePacingForTests` before a run |
| `MaterialTrigger.CurrenciesOverride` | true during test runs |
| `DF_DEV_BUILD` | dev screens, including Settings → Testing ([labs.md](labs.md)) |

## Connections

- Rule checks and generated references: [rule-tooling.md](../03-rules/rule-tooling.md).
- Card sets under test: [card-sets.md](../04-cards/card-sets.md). Item roller: [item-generation.md](../06-items/item-generation.md).
- Patches the snapshot protects: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Behaviour snapshots outside the suites (`CARDSNAP`): [simulation-and-bots.md](simulation-and-bots.md).

## Loose ends

- `Scripts/run-tests.ps1` does not pass DF.exe's exit code on: it exits 0 after a failing run.
- `Documentation/TESTING_STRATEGY.md` (last touched 2026-06-29) is a generic plan: it describes "Settings → Tests"
  menus and test categories, not `DF.Tests.dll`, `TestAssembly` or the runners. `BALANCE_PROCESS.md`'s test baseline
  (2026-10-11, 8,884 tests) is also old.
- `Code/Tests/README.md` says `dotnet run -- --run-tests` from `Code/`; that builds only the game, so the run uses
  whatever `DF.Tests.dll` was last copied next to it.
- Suite registration is manual in two places; a suite added to one runner and not the other runs in `--run-tests`
  but not under a filter, or the other way round.
