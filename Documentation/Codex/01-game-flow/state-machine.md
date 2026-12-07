[Codex](../README.md) › [Game flow](README.md) › State machine

# State machine

The game is one state machine: the current game state decides which screen is drawn and which screen gets the next
key press. The windowed game and every headless mode (agents over MCP, sims, the Stable's background heroes) run the
same states and transitions; only the screen and the input source differ. The state model also holds a roster of
heroes, each with its own run context, so several heroes can be mid-dungeon at once.

**Zoom out:** [Game flow](README.md) · **Related:** [dungeon-run.md](dungeon-run.md),
[progression-and-saves.md](progression-and-saves.md), [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md),
[../10-tools/mcp-server.md](../10-tools/mcp-server.md), [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- **One state, one screen, one input owner.** Every input goes to the current state. The only exceptions are modal
  prompts that sit over a state: the run's pause menu and the continue / leave prompt.
- **Any state can follow any state.** There is no transition table; each screen decides where it goes next.
- **Developer screens stay out of player builds.** Developer-only states can be entered only in a developer build; a
  request to enter one otherwise is refused and the state does not change.
- **Headless and windowed play are the same game.** Agents, sim bots and Stable fighters move through the same states,
  so what a sim measures is what a player gets.
- **A hero owns its run.** The current dungeon and room belong to the hero, not the game, so switching heroes switches
  runs.

## How it works

**States.** 30 states, grouped by who sees them:

| Group | State | Screen and input |
|---|---|---|
| Front | Main menu | fighter cards (hotkeys 1-9 for the nine most recent saves), New, All fighters, Overview, History, Settings, Quit |
| | Load character | the list of loadable saves |
| | Character select | switch between heroes in the roster |
| | Stable | one card per hero running dungeons side by side |
| | Settings | player settings |
| New game | Training Ground offer | 1 enter the tutorial dungeon, 2 skip, 3 toggle "don't show again" |
| | Path intro | an interstitial before the weapon pick (skipped) |
| | Weapon pick | one card per starter weapon; a pick equips the starter kit and opens the inventory |
| | Character creation | name confirmation; not on the new-game path |
| Hub | Hub (game loop) | the inventory screen with the hub buttons |
| | Inventory, Skill tree, Character info | the hub's sub-screens |
| | Region travel | the region map |
| | Dungeon pick | the dungeons on offer, custom level, reset level |
| Run | Dungeon | room entry, exploration, search, the continue / leave prompt |
| | Combat | a fight is running; input only scrolls the log |
| | Dungeon completion | summary and loot reveal |
| | Death | death screen |
| Developer | Testing, Developer menu, Battle statistics, Variable editor, Tuning parameters, Action editor, Create / Edit / View / Delete action, Action lab | developer build only |

**Transition.** A request to enter a state: refuse it if it is developer-only and the build is not a developer build;
otherwise set the new state and announce the change (previous state, new state). Screens listen to the announcement
for animations, display mode and the side panels. A screen usually changes state first and then draws itself.

```mermaid
flowchart TD
    MM["Main menu"] -->|"New"| TGO["Training Ground offer"]
    TGO -->|"1"| TG["Dungeon: Training Ground"]
    TGO -->|"2"| WP["Weapon pick"]
    TG -->|"clear"| WP
    TG -->|"leave"| TGO
    WP -->|"pick: starter kit equipped"| INV
    MM -->|"load"| HUB["Hub"]
    HUB --> DS["Dungeon pick"] --> D["Dungeon"]
    HUB --> INV["Inventory / Skill tree /<br/>Region travel / Info"] --> HUB
    D <-->|"fight start / end"| C["Combat"]
    D -->|"leave"| HUB
    D -->|"clear"| DC["Dungeon completion"] --> HUB
    C -->|"lost"| DEATH["Death"] --> MM
    HUB -->|"save & quit"| MM
```

**Input by state.** In Dungeon and Combat the only inputs that act are the continue / leave prompt (keys 1 / 2 or the
two buttons) and log scrolling; fights take no input, and the strip cannot be reordered while a fight is on (a counted
lock: nested locks must all release). Every other state hands its input to its own screen, after per-state input
validation ([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)).

**Hero roster.** The state model holds any number of heroes and one active hero:

| Operation | Effect |
|---|---|
| Add hero | registers the hero; gives it an id `{Name}_{Level}_{8 hex}` (name made file-safe, spaces to `_`) when it has none; the id names its save |
| Switch hero | makes that hero active and announces the switch |
| Remove hero | drops it (after death) |
| Active run context | per hero: current dungeon, current room, bag snapshot at run start, id, last-active time |

"Current hero", "current dungeon" and "current room" always mean the active hero's. The dungeon offer is shared.

**The Stable.** Several saved heroes run dungeons at once, each in its own copy of the game flow with no screen. Each
hero is At hub, Exploring, Awaiting exit (between rooms), Dead or In hand (taken into the main game for gear and
skills). A hero's continue / leave prompt is answered from the Stable screen while its run waits. Rooms pause 1200 ms
each so progress can be watched, and fights take as long as a watched fight.

**Headless play.** Launch modes other than the window:

| Mode | Plays |
|---|---|
| MCP | an agent drives the game through tools ([../10-tools/mcp-server.md](../10-tools/mcp-server.md)); the continue / leave prompt answers "stay" unless an exit policy is set |
| DUNGEONSIM, BUILDLAB, PLAYTODEATH, PLAYTODEATHBATCH, RUNLOG, FIGHTLOG, FUNDMATRIX, SEQLAB, CARDSNAP, ACTIONVALUE, SKILLVALUE, STATVALUE, ITEMSTATS | sims and probes ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)) |
| RULELINT, RULEREF, RULEPARSE, RULECHECK | rule checks ([../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md)) |

Headless modes run without delays, may name a balance patch for that run (`--patch`), print a provenance line (code,
data and patch), and stop with exit code 3 when the balance patch or a base in its chain failed to load, unless
`DF_ALLOW_DEFAULT_CONFIG=1`. The window allows one running copy at a time; only the window writes the fighter history
and opens Stable heroes.

## System flow

| Owns | Lifetime |
|---|---|
| Current state | session |
| Hero roster, active hero, each hero's run context | session (heroes persist through their saves) |
| Dungeon offer | until a run starts or the hero travels |
| Strip lock count | per fight |

- **Reads:** player settings and the developer-build flag; the active balance patch (through configuration).
- **Produces:** the state-changed announcement (previous, new) and the hero-switched announcement (old id, new id,
  hero). Screens, the display mode and the side panels listen to both.
- **Order:** input arrives → the pause menu, if open, takes it → otherwise the current state's screen handles it →
  the screen may request a transition → the gate checks developer-only → state changes → announcement → screens draw.
- **On window close:** the active hero is saved if alive and the state is not Death.

```mermaid
flowchart LR
    IN["input<br/>(keys, clicks, agent, bot)"] --> ST["Game state"]
    ST -->|"routes"| SCR["current screen"]
    SCR -->|"request state"| ST
    ST -->|"state changed"| UI["display, panels,<br/>animations"]
    ST --> ROS["Hero roster<br/>run context per hero"]
    ROS -->|"current hero / dungeon / room"| RUN["Dungeon run"]
    ROS -->|"hero switched"| UI
    ROS -->|"close: save living hero"| SAVE[("hero save")]
```

## Data and knobs

| Setting | Value | Effect |
|---|---|---|
| `DF_DEV_BUILD` (environment) | unset: on in developer builds, off in release | `1`/`true`/`yes` or `0`/`false`/`no` forces it |
| `DF_ALLOW_DEFAULT_CONFIG` (environment) | unset | `1` lets a headless run continue on default values |
| `--patch <name>` | active patch | headless runs only |
| PatchProfile `activeBalancePatch` | `bal-v99b` | the balance patch loaded at start ([../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)) |
| Stable room pause | 1200 ms | per room for Stable heroes |

## Connections

- Reads: configuration and patches ([../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)).
- Drives: every screen ([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)), the run
  ([dungeon-run.md](dungeon-run.md)), saves ([progression-and-saves.md](progression-and-saves.md)).
- Used by: agents ([../10-tools/mcp-server.md](../10-tools/mcp-server.md)), sims
  ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md)).
