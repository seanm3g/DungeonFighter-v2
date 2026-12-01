[Codex](../README.md) › Data and config

# Data and config

The game is data-driven. Content (cards, items, mods, enemies, rooms, dungeons, skill trees, flavor text, colors) lives
in data sets; every tuning number is a knob in the active balance patch, read as one configuration. This section lists
every data set with its fields and owner, specifies the configuration model (sections, overlays, bands, the active-patch
profile, player settings, environment switches), and describes how content flows in from the shared spreadsheet,
content generators and card sets, and the validation rules it must pass.

## Map

```mermaid
flowchart LR
    SHEET[("Spreadsheet")] <-->|"pull / push"| CONTENT[("Content sets")]
    GEN["Content generators"] --> CONTENT
    GEN --> SETS[("Card sets")]
    CONTENT --> GAME["Game systems"]
    SETS -->|"active set"| GAME
    PROFILE[("Patch profile")] --> CFG["Configuration"]
    PATCH[("Balance patch<br/>+ base chain")] --> CFG
    CFG --> GAME
    PS[("Player settings")] --> GAME
    TOOLS["Balance tools"] -->|"new overlay"| PATCH
    SHEET -->|"CLASSES, VARIABLES"| PATCH
```

## Pages

| Page | Covers |
|---|---|
| [gamedata-catalog.md](gamedata-catalog.md) | every data set: rows, fields, owner page, source (authored, sheet, generated, local, runtime) |
| [configuration-and-patches.md](configuration-and-patches.md) | the 32 config sections and what they tune, loading and fallback, overlays and the depth limit, curves and bands, patch library and profile, shipped default, player settings, environment switches |
| [content-pipeline.md](content-pipeline.md) | spreadsheet sync per tab, content generators by function, card sets, Settings editors, validation rules |

## Key design decisions

- **Data, not code.** New content uses existing rules, verbs and stores first (2026-11-11); every rule field is written
  in one rule language ([rule-anatomy.md](../03-rules/rule-anatomy.md)).
- **Balance lives in patches.** A balance pass writes a new overlay (`"base": "<name>"` + changes); the active patch is a
  local choice. Automated writers may not overwrite the active patch (2026-11-04).
- **Overlays replace arrays.** Objects merge key by key; arrays and scalars replace; chains go at most 16 deep.
- **Tools never measure defaults by accident.** A tool run whose patch chain fails to load exits with code 3.
- **Card sets switch content** per machine (2026-11-27).
- **Player settings are separate** from balance; sims inherit the difficulty sliders.
- **Generated sets are rebuilt, not edited.**

## Data sets owned

| Data set | Holds |
|---|---|
| Balance patches, audio patches | configuration sections; sound cue and music maps |
| Patch profile, shipped defaults | active patch choice; first-run patch names |
| Player settings | game, audio, font and OpenAI preferences |
| Sheet links, sheet push settings | spreadsheet URLs, tab names, push flags |

All other data sets are owned by the section that gives them meaning; [gamedata-catalog.md](gamedata-catalog.md) maps
each one to its page.
