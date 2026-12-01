[Codex](../README.md) › [UI](README.md) › Color and text

# Color and text

Every line on screen is a list of `ColoredText` segments: a string and a color. This page covers how those segments are
built (a fluent builder or a markup string), where their colors come from (color codes, a semantic palette, named
templates, keyword groups, dungeon themes), how they are drawn on the grid, and how text is wrapped, spaced and revealed
over time.

**Zoom out:** [UI](README.md) · **Zoom in:** [FORMATTING_SYSTEM_GUIDE.md](../../FORMATTING_SYSTEM_GUIDE.md), [COMBAT_LOG_SPACING_STANDARD.md](../../COMBAT_LOG_SPACING_STANDARD.md) · **Related:** [combat-display.md](combat-display.md), [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md), [gamedata-catalog.md](../09-data-and-config/gamedata-catalog.md)

## Design intent

- Color carries meaning first: damage, healing, crits, misses, statuses, rarity and class each have a fixed color, so a
  player reads a line by color before reading words.
- Colors are data. Codes, palette values, templates and keyword lists live in JSON (Settings → Appearance edits them,
  see Loose ends).
- New code builds segments directly (`ColoredTextBuilder`); string markup is kept for older call sites.
- Segments are written without edge spaces; spacing between them is added by one rule set
  (`CombatLogSpacingManager`), so a line never gets double or missing spaces from concatenation.
- A line's importance sets its brightness: `ColorLayerSystem` brightens or dims a base color by `EventSignificance`, and
  older log lines darken (`subsequentLineDarkening`).
- Rule text on cards, items and skills has one formatter (`RuleText`): `{n}` becomes the scaled value, `{lo-hi}`
  becomes `lo–hi`, any other `{token}` loses its braces, and the result is one plain line.

## How it works

```mermaid
flowchart LR
    B["ColoredTextBuilder<br/>.Add(text, palette)"] --> SEG["List&lt;ColoredText&gt;"]
    M["Markup string<br/>template, pattern"] --> P["ColoredTextParser"] --> SEG
    KW["Plain text"] --> KCS["KeywordColorSystem.Colorize"] --> SEG
    CFG[("ColorConfiguration.json")] --> LIB["Codes, palette,<br/>templates, groups"]
    LIB --> P
    LIB --> KCS
    LIB --> B
    SEG --> WRAP["TextWrappingHelper<br/>soft wrap"]
    WRAP --> SR{"SegmentRenderer"}
    SR -->|"per-char template"| TSR["TemplateSegmentRenderer<br/>integer cells"]
    SR -->|"normal"| SSR["StandardSegmentRenderer<br/>measured width"]
    SEG --> OUT["ColoredTextRenderer<br/>plain / markup / ANSI / HTML"]
```

**Markup** (`ColorSystem/Parsing/ColoredTextParser.cs`):

| Form | Example | Means |
|---|---|---|
| Template | <code>{{fiery&#124;Burning}}</code> | color each character by the template |
| Pattern | `[color:damage]15[/color]` or `[color:damage]15[/]` | one color from a named pattern |
| Short pattern | `[damage]15[/damage]` | same |
| Character | `[char:Aldric:damage]text[/char]` | pattern, scoped to a character profile |

**Color sources** (counts from `GameData/ColorConfiguration.json`):

| Layer | What | Count | Example |
|---|---|---|---|
| Color codes | one letter → RGB | 28 | `r` dark red `#a64a2e`, `R` red `#d74200` |
| Palette | `ColorPalette` enum, values from `ColorPalette.json` | 57 entries | `White`, `Gold`, `Damage`, `Healing`, `Critical`, `Miss`, `Block` |
| Patterns | name → palette entry, with a category | 61 | `damage` → `Damage` (combat) |
| Templates | name → list of codes and a shader | 179 (154 `sequence`, 24 `solid`, 1 `alternation`; 4 undulate) | `fiery` = R O W Y W O R |
| Keyword groups | color pattern + words, case flag | 30 | `damage`: slash, pierce, crush, wound, ... |
| Dungeon themes | theme → template, RGB, code | 25 | `Forest` → `forest`, `#00c420` |

A `sequence` template cycles its codes across the characters (`charsPerBand` per code, optional start offset), `solid`
uses one color, `alternation` alternates. Undulating templates shift each frame (`ColoredText.Undulate`).

**Keyword coloring.** `KeywordColorSystem.Colorize(text)` splits on spaces, colors registered character names first
(`RegisterCharacterName`, multi-word names included), then whole words that belong to a group. The F7 narrative log
uses it sparsely (severity / status / effect words only, `CombatSequenceNarrativeEmphasis`).

**Entity and item colors.** `EntityColorHelper`, `CharacterColorProfile` and `EntityNameColorClamp` color hero and enemy
names; `AnimalEnemyNameColoredText`, `HeroNamePanelColoredText` handle special names. Items use `ItemColorSystem`,
`ItemThemeProvider` / `ItemThemeFormatter` (rarity and material) and the `ItemFormatting/` formatters (name, stats,
comparison).

**Drawing.** `ColoredTextWriter` writes a line left, right or centered; `SegmentRenderer` picks
`TemplateSegmentRenderer` when a line is mostly single-character segments (a template), placing each glyph on an integer
cell, and `StandardSegmentRenderer` otherwise. Crit action lines go through `CritLineAnimationManager` (undulation and
a brightness mask). `ColorValidator.EnsureVisible` lifts colors that are too dark for the background.

**Wrapping.** `TextWrapper` wraps by display length (markup excluded). `TextWrappingHelper` soft-wraps log lines at word
boundaries at `LayoutConstants.CenterPanelTextColumnWidth` (center width − 4), keeps a four-space first-line indent on
line 0 only, and never splits mid-word or leaves orphan punctuation.

**Spacing.** Horizontal spacing (between segments) is `CombatLogSpacingManager` with `SpacingRules` and
`SpacingValidator`. Vertical spacing (blank lines between blocks) is `TextSpacingSystem`: each `BlockType`
(DungeonHeader, RoomHeader, CombatAction, EnvironmentalAction, StatusEffect, PoisonDamage, Narrative, ...) declares what
blank lines follow which block, and the `addBlankLines*` flags in `UIConfiguration.json` switch groups of them.

**Delays and reveal.** `UIDelayManager` waits per message type after each line (`TextDelayConfig.json` →
`MessageTypeDelays`: Combat 50 ms, System 1, Menu 1, Title 200, Environmental 250, EffectMessage 30, DamageOverTime 150,
Encounter 50, RollInfo 5) and grows menu delays progressively. `ChunkedTextReveal` reveals longer text in chunks, with a
strategy per context from `Chunking/` (`ChunkedTextReveal`: Combat = Line, Dungeon = Semantic, Room / Narrative /
Default = Sentence; 10–20 ms per character, clamped). Text animation presets (`TextAnimationCompositor`, presets in
`UIConfiguration.json` → `textAnimationPresets`) layer per-character effects.

## Architecture

| File / class | Role |
|---|---|
| `Code/UI/ColorSystem/Core/ColoredText.cs` | segment: text, color, source template, undulation |
| `Code/UI/ColorSystem/Core/ColoredTextBuilder.cs` | fluent builder; `Add(text, Color)`, `Add(text, ColorPalette)`, pattern overloads |
| `Code/UI/ColorSystem/Parsing/ColoredTextParser.cs` | markup → segments |
| `Code/UI/ColorSystem/Core/ColorPalette.cs`, `ColorPatterns.cs`, `ColorTemplateLibrary.cs` | palette enum, patterns, templates |
| `Code/UI/ColorSystem/Applications/KeywordColorSystem.cs`, `KeywordGroupManager.cs` | keyword groups and auto-coloring |
| `Code/UI/ColorSystem/Applications/ColorLayerSystem.cs` | significance, white temperature, depth |
| `Code/UI/ColorSystem/Rendering/ColoredTextRenderer.cs`, `FormatRenderer.cs` | segments → plain, markup, ANSI, HTML; length, pad, center, truncate |
| `Code/Data/ColorConfigurationLoader.cs` (+ `ColorCodeLoader`, `ColorTemplateLoader`, `KeywordColorLoader`, `ColorPaletteLoader`, `ColorCacheBuilder`) | load and cache color data |
| `Code/UI/Avalonia/Renderers/ColoredTextWriter.cs`, `Text/SegmentRenderer.cs`, `SegmentRenderers/*` | draw segments on the grid |
| `Code/UI/Avalonia/Renderers/Text/TextWrappingHelper.cs`, `Code/UI/Avalonia/Utils/TextWrapper.cs` | wrapping |
| `Code/UI/CombatLogSpacingManager.cs`, `Code/UI/TextSpacingSystem.cs`, `Code/UI/Spacing/` | horizontal and vertical spacing |
| `Code/UI/UIDelayManager.cs`, `Code/UI/ChunkedTextReveal.cs`, `Code/UI/Chunking/` | delays and chunked reveal |
| `Code/UI/TextAnimation/` | animation presets and compositor |
| `Code/UI/RuleText.cs` | rule / template → player text |

**Extension points.**

- To add a color meaning: add a `ColorPalette` entry and its value in `ColorPalette.json`, then a pattern in
  `colorPatterns` if data text should name it.
- To add a template: add a row to `colorTemplates` (name, `shaderType`, `colors`, optional `undulate`), then use
  `{{name|text}}` or `ColoredText.FromTemplate`.
- To color new words everywhere: add them to a keyword group.
- To add a block kind to the log: add a `TextSpacingSystem.BlockType` and its spacing rule.

## Data and knobs

| File | Keys | Note |
|---|---|---|
| `GameData/ColorConfiguration.json` | `colorCodes`, `colorPalette`, `colorTemplates`, `keywordGroups`, `dungeonThemes`, `colorPatterns`, `entityDefaults` | read first by every color loader |
| `GameData/ColorCodes.json`, `ColorTemplates.json`, `KeywordColorGroups.json`, `ColorPalette.json` | the same parts, one per file | fallback when the unified file lacks a part |
| `GameData/UIConfiguration.json` | `whiteTemperatureIntensity`, `subsequentLineDarkening`, `addBlankLines*`, `textAnimationPresets`, `brightnessMask` | |
| `GameData/TextDelayConfig.json` | `MessageTypeDelays`, `ChunkedTextReveal`, `ProgressiveMenuDelays`, `EnableGuiDelays`, `EnableConsoleDelays` | |

## Connections

- The words themselves: combat lines [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md); card and
  rule text [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- Item name and stat formatting reads [item-generation.md](../06-items/item-generation.md) and
  [materials-and-sets.md](../06-items/materials-and-sets.md).
- Where segments are drawn: [rendering-and-layout.md](rendering-and-layout.md), [combat-display.md](combat-display.md).

## Loose ends

- The loaders read `ColorConfiguration.json` first and fall back to the per-part files only when the unified file lacks
  that part, but Settings → Appearance (`AppearanceSettingsHelper.SaveColorTemplates` / `SaveKeywordColors`) writes the
  per-part file when it exists and writes the unified file only when it does not. Edits saved there do not reach the
  game after reload. The two copies have already drifted: keyword groups `action` and `debuff` differ between
  `ColorConfiguration.json` and `KeywordColorGroups.json`.
- `ColorTemplateLibrary`'s summary says it loads `ColorTemplates.json`; it goes through `ColorTemplateLoader`, which
  prefers the unified file.
- No GameData text uses markup today (FlavorText, Actions, Enemies, Rooms hold none); about 7 C# files still write
  `{{template|text}}` strings. The parser stays for them and for console output.
- FORMATTING_SYSTEM_GUIDE.md predates the F7 narrative log, the combat board and the sequence HUD; it covers the
  mechanical log only.
