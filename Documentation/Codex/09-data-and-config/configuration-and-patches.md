[Codex](../README.md) › [Data and config](README.md) › Configuration and patches

# Configuration and patches

Every tuning number in the game lives in one configuration, loaded at startup from the active **balance patch**: a JSON
document of sections and knobs. Patches can be overlays of other patches, so a balance pass is a small document that
names its base and holds only what it changes. Which patch is active is a local choice (the patch profile), and player
preferences live apart in player settings. A few environment switches redirect data, content and safety checks for
tools.

**Zoom out:** [Data and config](README.md) · **Related:** [balance-pipeline.md](../10-tools/balance-pipeline.md), [gamedata-catalog.md](gamedata-catalog.md), [screens-and-input.md](../08-ui/screens-and-input.md), [simulation-and-bots.md](../10-tools/simulation-and-bots.md)

## Design intent

- One tuning surface: every system reads its numbers from the configuration, never from its own copy. A knob missing
  from the patch takes its built-in default.
- Balance work produces patches, not edits: a solve writes a new overlay that names its base; the active patch is
  switched, compared and committed as a document, and every tool result names the patch it ran on.
- A tool never measures the wrong config: a tool run whose patch chain fails to load stops with exit code 3 instead of
  running on built-in defaults.
- Automated writers may not overwrite the active patch (2026-11-04); hand edits in Settings may.
- Player settings are not balance: difficulty sliders, speed, fonts, audio, the card set and the optional OpenAI key are
  per player. Sims inherit the difficulty sliders.

## How it works

### Sections

A full patch has 32 sections. What each tunes:

| Section | Tunes |
|---|---|
| `character` | hero base HP (`playerBaseHealth`), HP per level, hero HP curve (`healthCurve`) |
| `attributes` | base attributes, per-level gains (primary / secondary), INT roll bonus |
| `progression`, `xpRewards`, `experienceSystem` | XP to level 2 and scaling, enemy XP and gold per level, level-difference XP multipliers, dungeon completion bonus, level cap, points per level |
| `classBalance` | per-class multipliers (`barbarian`, `warrior`, `rogue`, `wizard`); class damage and HP multipliers retired 2026-11-30 (they load, nothing applies them) |
| `classPresentation` | class names, colors and labels per path |
| `earlyGame` | early-level helpers: `startingClassPointsBonus` |
| `combat` | turn timing, crit and damage rules, status rules (`status*`), TEC milestones (`techniqueMilestones`), cash-in rates (`cashIntoPerUnit`) |
| `combatBalance` | roll damage multipliers, action mechanics, status scaling, environmental effects |
| `rollSystem` | d20 threshold bands (miss, hit, combo, crit) |
| `comboSystem` | combo amplifier, threshold rise per strip slot (`comboThresholdRisePerSlot` 1, `comboThresholdRiseEvery` 1, `comboThresholdRiseStartSlot` 2, cap 20) |
| `poison`, `statusEffects` | DoT and per-status settings |
| `enemySystem` | enemy archetypes, baselines, identities, tempo, spawn tiers, damage / health / pack-size curves, boss multipliers |
| `itemScaling`, `weaponScaling`, `equipmentScaling`, `rarityScaling` | item stat growth, rarity scaling, magic find |
| `lootSystem` | drop rules and the item roller (`lootSystem.itemGeneration`: pool weights, roll-ups, class shares, ...) |
| `itemAffixByRarity`, `modificationRarity` | affix counts and chances per rarity |
| `startingGear` | starter weapon and armor fallbacks |
| `dungeonScaling`, `dungeonGeneration` | room count (base, per level, max), post-fight heal %, enemies per room, boss room chance and `bossDamageMultiplier`, trap and treasure room chances; status effect types |
| `gameSpeed`, `gameData`, `debug` | game tick interval and speed multiplier; data generation switches; debug output |
| `balanceAnalysis`, `balanceTuningGoals` | reference targets for tools |
| `difficultySettings`, `uiCustomization` | `easy` / `normal` / `hard` presets; menu separators, rarity prefixes, action names, error and debug texts |

Class action unlocks (ClassActions) and skill trees (SkillTrees, or the active card set's) are separate data sets,
loaded fresh with every configuration load and never stored in a patch.

### Loading

```mermaid
flowchart TD
    A["Startup / reload"] --> O{"Tool override<br/>--patch?"}
    O -->|"yes"| P["That patch"]
    O -->|"no"| PR["Patch profile:<br/>active balance patch"]
    PR -->|"no profile (first run)"| SD["Shipped default"]
    PR -->|"named patch missing"| SD2["Shipped default,<br/>profile rewritten"]
    PR --> F["Named patch"]
    SD --> F
    SD2 --> F
    P --> R["Resolve base chain"]
    F --> R
    R -->|"ok"| N["Sections loaded,<br/>bad values clamped"]
    R -->|"base missing / bad JSON"| D["Built-in defaults"]
    D -->|"tool run"| X["Exit 3 unless<br/>DF_ALLOW_DEFAULT_CONFIG=1"]
    D -->|"game"| N
```

After loading, every section clamps degenerate values (non-positive multipliers, empty threshold bands, missing
sub-objects) to sane defaults. A missing **named** patch silently falls back to the shipped default and rewrites the
profile; only a missing **base** or unreadable JSON counts as a failed load.

### Overlays

A patch may hold `"base": "<name>"` (a sibling patch) plus only what it changes. Resolving merges the chain from the
bottom up:

- objects merge key by key, keys matched case-insensitively;
- **arrays and scalars replace**: an overlay that changes one band rewrites the whole `bands` array;
- chains may be at most 16 deep; deeper fails to load.

Saving an overlay writes only its differences from the resolved base, so it stays an overlay; saving from Settings
merges onto the existing patch first, so keys the configuration does not model (`description`, notes) are kept. The
active patch, `bal-v99b`, is a full patch with no `base` (flattened 2026-12-07): it holds every configuration section
written out whole, with the resolved values of the overlay chain below, so its numbers are unchanged from that chain.
The chain it was flattened from:

| Patch | Base | Changes |
|---|---|---|
| `bal-v93` | none (full, flattened) | `bal-v91`'s resolved values with the enemy HP and damage curves re-fit per level from L1 to L20 for fight length (about 2.5 hero actions per fight at L1, rising to 10 at L10 and held near 10–10.5 to L20) |
| `bal-v94` | `bal-v93` | `combat.techniqueMilestones`: the TEC 55 and 60 combo rows emptied (no combo steps above TEC 45) |
| `bal-v95` | `bal-v94` | `enemySystem.dungeonScale` damage: Ashen Land 0.718 → 0.56, Desert 1.592 → 1.40, Water Temple 1.120 → 1.25 (dungeon spread within a band) |
| `bal-v96` | `bal-v95` | `enemySystem.damageCurve` bands: L11–15 × 1.072, L16–20 × 1.05 |
| `bal-v97` | `bal-v96` | `enemySystem.dungeonScale` per dungeon: health set so room fights hit the fight-length targets in every dungeon (Pyramids / Dense Brush 0.5 → about 1.1 / 0.96, Desert / Mountains about 1.4 → 1.04 / 1.02), damage re-solved to each band's clear target; the L6–10 dungeons untouched |
| `bal-v98` | `bal-v97` | `enemySystem.damageCurve` L9 × 0.87, L10 × 0.92, L11 3.31 → 2.90 (L11 and L12 now separate cells) |
| `bal-v99` | `bal-v98` | damage curve re-fit after Temporary HP began soaking damage: L9 1.765, L10 1.870, L11 3.13, L12 3.575 |
| `bal-v99b` (before flattening) | `bal-v99` | L1–5 dungeons (Den, Dense Brush, Labyrinth) damage × 0.95 for fresh starts: 0.74, 0.592, 1.48 |

`enemySystem.dungeonScale` in these patches is no longer read: the dungeon theme damage / HP scale was removed
2026-12-22.

A long chain is flattened into a new full patch before it reaches the limit.

### Patches that fix the card set

A patch may also hold `"cardSet": "<id>"` (2026-12-22). That patch then decides the cards and skill trees as well as the
balance numbers, and it wins over the local `cardSet` setting; an overlay takes its base's card set unless it names its own.
Save As keeps the card set.

A **dated patch** is a fixed snapshot for play tests, named `<name>-<yyyy-mm-dd>`: a full patch with no `base`, plus its
own card set folder of the same name. `Arik-balance-test-1-2026-12-22` is the first (`speed-v1` balance,
`test-barbarian-v1` cards and trees). Never edit one; make a new one.

A **draft patch** ends in `-draft` and has its own card set folder too. It is edited freely, over as many commits as it takes,
and is never the shipped default. `Arik-balance-test-2-draft` is the current one (test-1 with the BONE WRATH set card). A
draft is released only when its owner explicitly says so: patch and card set are copied to a dated name, the copy's
`cardSet` and `description` are updated, and the copy becomes the shipped default if the owner asks for that. Players
comparing results on a draft must be on the same commit.

Two players play the same game when they are on the same commit with no local data edits, press **Reset player settings**
(Settings), pick the same dated patch (Settings → Patches), and restart. The reset puts every `gameSettings` value back to
its default, the local card set, card tier limit and difficulty multipliers included. It keeps saved heroes, audio, fonts
and the patch choice.

### Curves and bands

Level curves (`enemySystem.damageCurve`, `enemySystem.healthCurve`, `enemySystem.packSizeCurve`,
`character.healthCurve`) share one form:

```
multiplier(level) = baseMultiplier × shape(level)        (enabled = false: baseMultiplier only)
shape = bands present   → the band containing level; outside every band, the nearest band
        anchors present → anchors interpolated in log space, held flat past the ends
        otherwise       → 1 + growthPerLevel × (level − 1)^exponent
```

`bands` are `[{from, to, multiplier}]`, one step per 5-level region band (1–5, 6–10, …), the form balance solves write.
The hero HP curve applies per level step so hero HP stays on the same growth as enemy HP.

### Patch library and profile

| Category | Player-selectable | Holds |
|---|---|---|
| Balance | yes | balance patches (about 150 in the library, overlays and full; 92 retired patches in an archive folder) |
| Audio | yes | `cueMap`, `stateMusicMap`; `default` is shared |
| Game settings | no (legacy) | first-run seed for player settings |

Patch names are letters, digits, `-` and `_`, at most 64 characters, starting with a letter or digit. A write goes to a
temporary file and replaces the old one, keeping a backup. Settings → Patches lists, switches, imports and exports
patches; saving tuning from Settings asks Update or Save As. Balance patches are shared through version control, but
new ones must be added explicitly (the folder is excluded by default). Patches that are not in an active chain and no
longer used move to the archive folder (2026-12-03); a patch name or `base` found only there still loads, so old runs
and chains resolve.

The patch profile (local, not shared) names the active balance and audio patch (a legacy game-settings patch field is ignored). On first run it is created from the
shipped defaults: balance `bal-v99b`, audio `default`. The shipped defaults also name the card set a fresh install
plays (`groundup-2026-11-29`) when no `cardSet` setting or `DF_CARD_SET` picks one.

The profile follows the shipped balance default until the player picks a patch: `followedBalancePatch` records the
default the game applied, and while it equals `activeBalancePatch` the next launch moves both to the current shipped
default. A picked patch (or one a tool wrote into `activeBalancePatch`) stays; picking the shipped default follows it
again. Profiles from before 2026-12-22 lack the field: one on a former shipped default follows, any other stays.

### Player settings

Local, not shared. Four groups:

| Group | Holds |
|---|---|
| `gameSettings` | difficulty multipliers (`enemyHealthMultiplier`, `enemyDamageMultiplier`, `playerHealthMultiplier`, `playerDamageMultiplier`), `combatSpeed`, `narrativeBalance`, `fastCombat`, text delays on / off, combat display toggles, `travelTimeMultiplier`, `cardSet`, auto-save, settings-window colors |
| `audioPreferences` | master / music / SFX volume and enable, music crossfade ms, transition sync |
| `uiFontPreferences` | active font, zoom per font, default zoom per font |
| `openAiPreferences` | optional victory-verse generation: enable, model (`gpt-4o-mini`), base URL, timeout 15 s, a local API key (also read from `OPENAI_API_KEY`) |

### Environment switches

| Switch | Behaviour |
|---|---|
| `DF_GAMEDATA_DIR` | use this folder as the data root (tool runs on scratch data, remote sim workers); otherwise the root is the project's data folder |
| `DF_CARD_SET=<id>` | load that card set over the base content; overrides the `cardSet` setting and the shipped default; `default` = none |
| `DF_ALLOW_DEFAULT_CONFIG=1` | let a tool run continue on built-in defaults when the patch chain failed to load |
| `DF_ALLOW_LEGACY_TUNING_WRITES=1` | let automated writers save into the active patch |
| `DF_DEV_BUILD=1` / `0` | force a developer or player build (developer screens, settings, hotkeys, Action Lab snapshot, combat-scene export and feed) |
| `DF_SIM_ROOM` | pin the room used by single-fight sims |
| `DF_COMBAT_SCENE_FEED=0`, `DF_COMBAT_SCENE_FEED_PORT` | turn off / move the localhost combat-scene feed (default port 7877; the feed runs only in a developer build) |
| `DF_PROFILE`, `DF_SMARTPROF`, `DF_MEMTRACE`, `DF_SKILLTRACE`, `DF_FRAME_TIMING` (`=1`) | profiling and trace output |
| `DF_PYTHON` | interpreter used when the MCP server starts balance jobs |
| `DF_SPARK`, `DF_SPARK_HOST`, `DF_SPARK_APP_PER_HASH` | remote sim worker settings ([simulation-and-bots.md](../10-tools/simulation-and-bots.md)) |

Headless modes also accept `--patch <name or path>`: that patch is used for the run without touching the profile. Every
tool run prints a provenance line (code, data, patch) first.

## System flow

| Owns | Lifetime |
|---|---|
| the loaded configuration | process; reloaded on patch switch, Settings save or sheet pull |
| the patch profile | local, persistent |
| player settings | local, persistent |
| the patch library | shared, versioned |

Reads: the patch profile, the patch chain, the shipped defaults, player settings, environment switches. Produces: one
configuration every system reads; a load-error state tool runs check. Writes: the active patch (Settings saves, sheet
pulls of the CLASSES and VARIABLES tabs), new patches (balance tools), the profile (switch, first run, fallback).

```mermaid
flowchart LR
    ENV["Environment switches"] --> ROOT["Data root"]
    ROOT --> PROF[("Patch profile")]
    ROOT --> LIB[("Patch library")]
    PROF --> CHAIN["Patch + base chain"]
    LIB --> CHAIN
    SHIP[("Shipped defaults")] --> PROF
    CHAIN --> CFG["Configuration"]
    CFG --> SYS["Combat, enemies, loot,<br/>heroes, dungeons"]
    PS[("Player settings")] --> SYS
    TOOLS["Balance tools"] -->|"new overlay"| LIB
    SET["Settings window"] -->|"save"| CHAIN
```

## Data and knobs

| Data | Fields |
|---|---|
| Balance patch | `base` (optional), `cardSet` (optional), `description`, the 32 sections |
| Curve | `enabled`, `baseMultiplier`, `growthPerLevel`, `exponent`, `anchors` [{level, multiplier}], `bands` [{from, to, multiplier}] |
| Patch profile | `activeBalancePatch` (now `bal-v99b`), `activeAudioPatch` (`default`) |
| Shipped defaults | `defaultBalancePatch` (`bal-v99b`), `defaultAudioPatch` (`default`), `defaultCardSet` (`groundup-2026-11-29`) |
| Audio patch | `cueMap` {cue: file, volume, rateLimitMs}, `stateMusicMap` {state: cue} |
| Player settings | `gameSettings`, `audioPreferences`, `uiFontPreferences`, `openAiPreferences` |

## Connections

- Which systems read which section: [turn-and-swing.md](../02-combat/turn-and-swing.md),
  [damage-and-defense.md](../02-combat/damage-and-defense.md), [combo-strip.md](../02-combat/combo-strip.md),
  [enemies.md](../07-world/enemies.md), [item-generation.md](../06-items/item-generation.md),
  [attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
  [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- How patches are made and judged: [balance-pipeline.md](../10-tools/balance-pipeline.md); MCP balance jobs:
  [mcp-server.md](../10-tools/mcp-server.md).
- Content data sets (not patches): [gamedata-catalog.md](gamedata-catalog.md); card sets: [card-sets.md](../04-cards/card-sets.md).
