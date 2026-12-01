[Codex](../README.md) › [UI](README.md) › Color and text

# Color and text

Every line on screen is a sequence of colored segments (a string and a color). This page specifies where colors come
from (color codes, a semantic palette, named templates, keyword groups, dungeon themes), what each color means, the
markup data text may use, and the text rules: wrapping, horizontal and vertical spacing, per-message delays and
progressive reveal.

**Zoom out:** [UI](README.md) · **Related:** [combat-display.md](combat-display.md), [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md), [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md), [gamedata-catalog.md](../09-data-and-config/gamedata-catalog.md)

## Design intent

- Color carries meaning first: damage, healing, crits, misses, statuses, rarity, class and actor each have a fixed
  color, so a line reads by color before words.
- Colors are data: codes, palette, templates and keyword lists are a data set, editable without code.
- Segments carry no edge spaces; one spacing rule inserts spaces between segments, so lines never get double or missing
  spaces from concatenation.
- Importance sets brightness: an event's significance brightens or dims its base color; older log lines darken.
- Rule text on cards, items and skills goes through one formatter: `{n}` becomes the scaled value (a skill node's power ×
  rank, or 1), `{lo-hi}` becomes `lo–hi`, any other `{token}` loses its braces, line breaks and repeated spaces collapse
  to one line.

## How it works

### Color layers

| Layer | What | Count |
|---|---|---|
| Color codes | one letter (or name) → RGB | 28 |
| Palette | named semantic colors | 57 |
| Patterns | a name → a palette color, with a category | 61 |
| Templates | a name → a list of codes and a shader (`sequence` cycles codes per character, `solid` one color, `alternation` alternates); 4 undulate (shift each frame) | 179 (154 sequence, 24 solid, 1 alternation) |
| Keyword groups | a template or pattern + words, case flag | 30 |
| Dungeon themes | theme → template, RGB, code | 25 |

**Color codes**

| Code | Color | Code | Color |
|---|---|---|---|
| `r` | dark red `#a64a2e` | `R` | red `#d74200` |
| `o` | dark orange `#f15f22` | `O` | orange `#e99f10` |
| `w` | brown `#98875f` | `W` | gold `#cfc041` |
| `g` | dark green `#009403` | `G` | green `#00c420` |
| `b` | dark blue `#0048bd` | `B` | azure `#0096ff` |
| `c` | teal `#40a4b9` | `C` | cyan `#77bfcf` |
| `m` | purple `#b154cf` | `M` | magenta `#da5bd6` |
| `k` | very dark `#0f3b3a` | `K` | dark grey `#155352` |
| `y` | grey `#b1c9c3` | `Y` | white `#ffffff` |

Plus ten neon codes (`neon_pink #ff10f0`, `neon_cyan #00ffff`, `neon_lime #39ff14`, `neon_yellow #ffff33`,
`neon_orange #ff5f1f`, `neon_blue #1e90ff`, `neon_purple #bf00ff`, `neon_magenta #ff00ff`, `neon_red #ff003c`,
`neon_green #00ff66`) used by title templates.

**Semantic palette** (selected)

| Meaning | Color | Meaning | Color |
|---|---|---|---|
| Damage, Critical | `#d74200` | Healing, Success | `#00c420` |
| Miss, Disabled | `#808080` | Block, Info | `#00bfff` |
| Dodge, Highlight | `#ffff00` | Warning | `#ffa500` |
| Error | `#dc143c` | Background | `#191919` |
| Player | `#00ffff` | Enemy, Minion | `#ffa500` |
| Boss | `#800080` | NPC | `#00ff00` |
| Weapon | `#c0c0c0` | Armor | `#0000ff` |

**Rarity colors.** Palette: Common `#d3d3d3`, Uncommon `#00c420`, Rare `#0096ff`, Epic `#da5bd6`, Legendary `#ffd700`.
Templates: `common` solid Y, `uncommon` solid G, `rare` solid B, `epic` solid M, `legendary` sequence O W O, `mythic`
M C Y C M, `transcendent` Y M C B M Y; each has an `enhanced_*` variant.

**Status templates.** `poisoned` g G g g, `burning` R O R r, `bleeding` r R r r, `stunned` W Y W y, `frozen` C B Y C,
`weakened` y r y r, `slowed` b C y b, `corroding` G Y G g. Combat: `damage` solid r, `critical` R O Y O R, `miss` solid
W, `heal` solid G, `fiery` R O W Y W O R.

**Keyword groups** (automatic coloring of words in prose):

| Group | Colors as | Words (start of list) |
|---|---|---|
| damage | damage | slash, pierce, crush, wound, injure, harm |
| critical | critical | critical, crit, devastating, crushing blow |
| miss | miss | miss, misses, missed |
| heal | heal | heal, restore, regenerate, recover, mend, revive |
| fire / ice / lightning | fiery / icy / electric | fire, flame, burn; ice, frost, freeze; lightning, thunder, shock |
| poison / shadow / holy | poisoned / shadow / holy | poison, venom, toxic; shadow, darkness, void; holy, divine, sacred |
| death / blood / stun | bloodied / bleeding / stunned | death, die, slain; blood, bleed, gore; stun, daze |
| common … legendary | the rarity templates | common; uncommon; rare; epic; legendary, mythic, artifact |
| magic / nature / gold / experience | arcane / natural / golden / golden | magic, spell, arcane; nature, earth; gold, coins; experience, xp, level up |
| enemy_types / class / action | damage / arcane / electric | boss, monster, undead; warrior, rogue, wizard, barbarian; 32 action names |
| character / environment / theme | golden / natural / crystalline | you, hero; chamber, room, cavern; forest, lava, crystal |
| buff / debuff | holy / corrupted | strengthen, fortify, empower; weaken, curse, hex |

Coloring checks registered character names first (multi-word names included), then whole words, with trailing
punctuation stripped for matching. The narrative log uses keyword coloring sparsely: severity, status and effect
words only, never substrings.

**Brightness.** An event's significance scales brightness and saturation; "white" text has a temperature (warm /
neutral / cool) set by `whiteTemperatureIntensity`; subsequent log lines darken (`subsequentLineDarkening`); colors
too dark for the background are lifted. Crit action lines undulate and carry a brightness mask.

### Markup

Text may embed color as:

| Form | Means |
|---|---|
| <code>{{template&#124;text}}</code> | color each character by the template |
| `[color:pattern]text[/color]` or `[color:pattern]text[/]` | one color from a pattern |
| `[pattern]text[/pattern]` | same, short |
| `[char:name:pattern]text[/char]` | a pattern scoped to a character's color profile |

No content data set uses markup today; markup appears only in fixed UI strings. Plain output (console, copied log)
strips it or renders it as terminal colors.

### Wrapping

Width is measured in visible characters (markup excluded). Log lines soft-wrap at word boundaries at the log text
column (center width − 4); a four-space first-line indent stays on the first line only; words are never split, no
ellipsis is added mid-sentence, and punctuation never starts a line. Lines made of single-character template segments
place each glyph on its own cell; other lines are placed by measured width.

### Spacing

- **Horizontal:** segments are written without edge spaces; one rule adds exactly one space between words and segments.
- **Vertical:** each log block has a type (dungeon header, room header, room info, enemy appearance, enemy / hero stats,
  enemy defeated, combat action, environmental action, status effect, poison damage, narrative, critical-miss
  narrative, ...). The blank lines between two blocks depend on which type follows which. `UIConfiguration` switches
  groups: `addBlankLinesBetweenEntities`, `addBlankLinesAfterDamageOverTime`, `addBlankLinesAfterStunMessages`,
  `addBlankLinesBetweenActionBlocks`, `addBlankLinesBetweenEffectBlocks`, `addBlankLinesAroundNarrativeBlocks`.
- An action block's status lines and narratives are indented under its action line.

### Delays and reveal

After each line the display waits by message type, and long text reveals in chunks:

| Message type | Delay ms | | Reveal context | ms / char | min–max ms | Chunk by |
|---|---|---|---|---|---|---|
| Combat | 50 | | Combat | 10 | 100–500 | line |
| System, Menu | 1 | | Dungeon | 15 | 200–800 | meaning |
| Title | 200 | | Room | 20 | 300–1000 | sentence |
| Environmental | 250 | | Narrative | 15 | 200–800 | sentence |
| EffectMessage | 30 | | Default | 20 | 200–1000 | sentence |
| DamageOverTime | 150 | | | | | |
| Encounter | 50 | | | | | |
| RollInfo | 5 | | | | | |

Consecutive menu lines start at 25 ms and shorten by 1 ms per line down to 0 (`ProgressiveMenuDelays`); environmental lines wait 500 ms (`EnvironmentalLineDelay`). Text animation presets layer per-character effects on a line. All delays are skipped in headless runs, by F10, and at the top speed step.

## System flow

| Owns | Lifetime |
|---|---|
| loaded color tables and keyword groups | session; reloaded when edited in Settings |
| registered character names for coloring | while the hero / enemy is on screen |
| menu delay counter | reset per menu |

Reads: the color data set, UIConfiguration, TextDelayConfig, combat speed. Produces: colored segments for every screen,
the log and tooltips; delay waits for the display. Order for a line: build segments (builder, markup or keyword
coloring) → apply significance brightness → wrap → space → place on grid → wait its message-type delay.

```mermaid
flowchart LR
    SRC["Text: UI strings,<br/>log lines, rule text"] --> SEG["Colored segments"]
    CD[("Color data:<br/>codes, palette,<br/>templates, keywords")] --> SEG
    RT["Rule text formatter"] --> SEG
    SEG --> BR["Brightness by<br/>significance, age"]
    BR --> WR["Wrap + spacing"]
    WR --> GRID["Grid"]
    TD[("TextDelayConfig")] --> WAIT["Delay / reveal"]
    WR --> WAIT
```

## Data and knobs

| Data set | Fields |
|---|---|
| ColorConfiguration | `colorCodes` (code, name, rgb, hex), `colorPalette.paletteColors` (name, rgb, hex, category), `colorTemplates` (name, shaderType, colors, description, undulate), `keywordGroups` (name, colorPattern, caseSensitive, keywords), `dungeonThemes` (name, displayName, colorTemplate, rgb, hex, colorCode), `colorPatterns` (name, colorPalette, category), `entityDefaults` (player, enemy, boss, npc → palette) |
| ColorCodes, ColorTemplates, KeywordColorGroups, ColorPalette | the same parts as separate sets; the unified set is read first, these fill only parts it lacks (Settings → Appearance saves to these when they exist) |
| UIConfiguration | `whiteTemperatureIntensity`, `subsequentLineDarkening`, `addBlankLines*`, `brightnessMask`, `undulationTimerMs`, `textAnimationPresets`, `combatLogSidePaddingPercent` |
| TextDelayConfig | `MessageTypeDelays`, `ChunkedTextReveal` (per context: BaseDelayPerCharMs, MinDelayMs, MaxDelayMs, Strategy), `ProgressiveMenuDelays`, `EnableGuiDelays`, `EnableConsoleDelays` |

## Connections

- The words: combat lines [combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md); card and rule text
  [card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- Rarity and material names: [item-generation.md](../06-items/item-generation.md),
  [materials-and-sets.md](../06-items/materials-and-sets.md).
- Where text is drawn: [screens-and-input.md](screens-and-input.md), [combat-display.md](combat-display.md).
