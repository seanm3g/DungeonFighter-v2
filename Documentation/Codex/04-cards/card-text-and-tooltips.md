[Codex](../README.md) › [Cards](README.md) › Card text and tooltips

# Card text and tooltips

The player reads a card two ways: its authored description on the strip and in the hover, and the generated tooltip
sections (Does, Stats, Triggers, Alt details) built from the card's body and rules. The description follows one grammar so
every card reads the same way and every number in its rules is on the card; the generated parts come from the same parsed
rules the engine runs, so they cannot disagree with it.

**Zoom out:** [Cards](README.md) · **Zoom in:** [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md) · **Related:** [card-data-model.md](card-data-model.md), [card-sets.md](card-sets.md), [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md), [../08-ui/combat-display.md](../08-ui/combat-display.md), [../08-ui/color-and-text.md](../08-ui/color-and-text.md)

## Design intent

- **Mechanics only** (2026-11-15, user): a description states what the card does; no "starter" or "basic" labels, no flavor.
- **One grammar** (2026-11-30, [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md)): one effect per sentence; unconditional
  effects first, then conditional, then triggered; a condition or trigger leads with a short word and a colon
  (`Close: Guard 2.`); every value written out, no "more", "big" or "doubles".
- **Rule ids in data, card names in text.** `harden` is **Guard**, `rattle` **Rattle**, positions **Lead** / **Close**, roles
  **Payoff**; "foe" for the target, "you" for the hero.
- **Upgrades show both numbers.** When a condition adds more of the same effect, the text gives the total and "instead":
  `-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2` reads `Bleed 1. Close: Bleed 3 instead.`
- **The tooltip never invents.** Generated lines come from the parsed rules (`CrossWires.Describe`) and the live hero
  (damage with the hero's stats), not from a second copy of the effect.

## How it works

### Writing a description (summary of the style guide)

| Rule part | Card words |
|---|---|
| `IF SLOT=1` / `IF SLOTSLEFT=0` | `Lead:` / `Close:` |
| `ONCOMBO` | `Link:` (`Link at Close:`, `Link from turn 4:`) |
| `IF STEP>=n` | `Combo step n+:` |
| `IF TARGET HP<n` / `IF HP<n` | `Foe below n% HP:` / `Below n% HP:` |
| `IF harden>=n` / `IF TARGET stagger>=n` | `With n+ Guard:` / `Foe with n+ Stagger:` |
| `ONCRITICAL` / `ONKILL` / `ONEACHHIT` / `ONFIRSTHIT` | `Crit:` / `Kill:` / `Each hit:` / `First hit:` |
| `ONGAIN:x` / `ONSTATUSAPPLY:x` / `ONCASH` / `ONSELFCOST` | `When you gain X:` / `When you apply X:` / `When you cash:` / `When you pay HP:` |
| `ONCOMBOEND` / `ONCE` | `When the chain ends:` / `Once per fight:` |
| `GRANT DAMAGE 25% FOR rolls 3` | `+25% damage on your next 3 rolls.` |
| `CASH stagger 100` | `Cash the foe's Stagger at 100%.` |
| `PAY 5% THEN ...` | `Pay 5% max HP, then ...` |

The full table is [CARD_TEXT_STYLE.md](../../CARD_TEXT_STYLE.md).

### The tooltip

```mermaid
flowchart TD
    A["Action"] --> N["Name, rarity, Tags"]
    A --> D["Does<br/>HoverEffectCopy.BuildActionDoesLines"]
    A --> S["Stats<br/>BuildPrimaryStatSegments"]
    A --> T["Triggers<br/>BuildPrimaryTriggerSegments"]
    A --> X["Alt: extended details<br/>BuildExtendedDetailSegments"]
    D --> D1["authored description<br/>ResolveActionCardDescription"]
    D --> D2["status grants, already on you,<br/>convert payoff"]
    T --> T1["trigger conditions, legacy bundles,<br/>card rules via CrossWires.Describe"]
```

| Section | Built from |
|---|---|
| Header | name, rarity (from the loaded row), display tags (`ActionNameColors.DisplayTagsText`) |
| Does | the authored description (from loaded data; all-caps descriptions are sentence-cased by `PresentDescription`; convert text is restated at the active convert rate), then up to 8 lines of status grants, "already on you" stacks, and a convert's payoff |
| Stats | damage, speed and hits for this hero and strip slot (`ActionStripDamageLineMode`), card math |
| Triggers | legacy trigger conditions and bundles, then each written card rule as player text ("On crit: heal 10 HP"); the card's own verb line is skipped because the verb shows elsewhere (`CardRuleLines`) |
| Alt details | declared mechanics, accuracy, sheet mod lines, cadence groups, roll mechanics, thresholds, statuses, combo routing, advanced mechanics; shown when Alt is held, else a "Hold Alt for more" line |

The tooltip caps at 28 lines by default. The same builder serves the strip hover, the right-panel action pool, MCP
`get_action_details` / screen text (`McpText`) and `CARDSNAP --tooltips`.

### Keeping text and rules in step

| Check | What it catches |
|---|---|
| `missing_numbers` in `Scripts/build-groundup-set.py` | a value in a card's rules that is not in its description (warning at build) |
| `GroundUpCardTests` | each ground-up card swung through `ActionRules.Dispatch` with its condition met and unmet; the described effect is read off the hero, the foe or the rule trace |
| `GroundUpCardLiveTests` | each card through the real pipeline (`ActionExecutor.ExecuteAction`, fixed d20): damage and statuses, condition on vs off |
| `DF.exe CARDSNAP --tooltips` | tooltip text per card, comparable between builds with `--compare` |
| `DF.exe RULELINT` | lines that do not parse or cannot fire, so the Triggers section never hides a dead line |

## Architecture

| File / class | Role |
|---|---|
| `Code/UI/CombatActionStripBuilder.Tooltips.cs` | `BuildActionTooltipLines`, `BuildActionTooltipLinesForAction`, `BuildActionTooltipLinesCore`, `BuildPrimaryTriggerSegments`, `CardRuleLines`, `BuildExtendedDetailSegments`, wrapping |
| `Code/UI/CombatActionStripBuilder.cs` | `ResolveActionCardDescription`, strip description lines |
| `Code/UI/CombatActionStripBuilder.ColoredTooltips.cs`, `LegacyLines.cs` | coloured and legacy line variants |
| `Code/UI/HoverEffectCopy.cs` | `BuildActionDoesLines`, `PresentDescription`, status and keyword explanations (`HowItWorks`) |
| `Code/UI/StatusEffectHoverDetails.cs` | status hover text |
| `Code/Combat/CrossWires.cs` · `Describe` | rule → player text (conditions, PER, spans, gates, verbs) |
| `Code/Combat/Verbs/VerbPresets.cs` · `Describe`, `Code/Combat/Verbs/ActionCost.cs` · `Describe` | verb and cost lines |
| `Code/MCP/Screens/McpText.cs` | MCP card details through the same builder |

**Extension point.** A new verb, condition or key needs describe text in `CrossWires.Describe` (and its helpers) so the
Triggers section and item hovers can show it, and a row in CARD_TEXT_STYLE.md for how cards spell it.

## Data and knobs

- `description` and `rules` in Actions.json (or a set's). Ground-up descriptions are written in `Documentation/groundup/*.json`.
- Tooltip size: `maxLines` 28 by default (caller-set), wrap width from the panel.

## Connections

- Where the tooltip is drawn: [../08-ui/combat-display.md](../08-ui/combat-display.md); colours and keyword emphasis:
  [../08-ui/color-and-text.md](../08-ui/color-and-text.md).
- Rule describe text shared with item hovers: [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- MCP card details: [../10-tools/mcp-server.md](../10-tools/mcp-server.md); test runs: [../10-tools/testing.md](../10-tools/testing.md).

## Loose ends

- `missing_numbers` turns off the whole check for a card whose description contains "instead", not just for the upgraded
  value, so other missing values on such a card go unreported.
- The style guide applies to the ground-up set only; most base-catalog descriptions predate it (for example
  `Next action: +25% damage.` for a `FOR slots 1` grant).
- The working tree (uncommitted) renames the hover's Harden display to **Guard** in `Stores.cs`, `HoverEffectCopy.cs` and
  `StatusEffectHoverDetails.cs`; RULE_WIRING.md §5 still says the hover calls it "Hardened".
- `BuildPrimaryTriggerSegments`' summary says "WHEN conditions and catalog trigger bundles"; it also lists the card's
  written rules (since 2026-11-24).
