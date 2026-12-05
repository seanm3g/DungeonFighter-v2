[Codex](../README.md) › [Cards](README.md) › Card text and tooltips

# Card text and tooltips

The player reads a card two ways: its written description on the strip and in the hover, and the generated tooltip
sections (Does, Stats, Triggers, extended details) built from the card's body and rules. The description follows one
grammar so every card reads the same way and every number in its rules is on the card; the generated parts are built from
the same parsed rules the engine runs, so they say what the card does.

**Zoom out:** [Cards](README.md) · **Related:** [card-data-model.md](card-data-model.md), [card-sets.md](card-sets.md), [../03-rules/rule-anatomy.md](../03-rules/rule-anatomy.md), [../08-ui/combat-display.md](../08-ui/combat-display.md), [../08-ui/color-and-text.md](../08-ui/color-and-text.md)

## Design intent

- **Mechanics only** (2026-11-15, user): a description states what the card does; no "starter" or "basic" labels, no flavor.
- **One grammar, every value on the card** (2026-11-30). Applies to the ground-up content; most base cards predate it
  (WIND UP reads "Next action: +25% damage.").
- **Rule ids in data, card names in text.** `harden` is **Guard**, `rattle` **Rattle**; positions **Lead** / **Close**;
  roles **Payoff**; "foe" for the target, "you" for the hero.
- **Generated text never invents.** Trigger lines are produced from the parsed rules and the live hero.

## How it works

### Card text style

**Shape**

- One effect per sentence; sentences end with a period.
- Order: what always happens, then conditional effects, then triggered effects.
- A conditional or triggered effect starts with its condition and a colon: `Close: Guard 2.`
- Every value is written out. No "more", "harder", "heavy", "big", "doubles".

**Effects**

| Effect | Write | Example |
|---|---|---|
| Status on the foe / resource on you | `<Name> N` | `Bleed 1.` `Guard 2.` `Temp HP 10.` |
| Several foes | `<Name> N on every foe` / `on a random foe` | `Burn 1 on every foe.` |
| Bonus on this swing | `+N% damage` / `+N% AMP` / `+N% speed` | `+30% damage.` |
| Scaling bonus | `+N% damage per <thing>` | `+10% damage per Bleed on the foe.` |
| Bonus later | `+N <bonus> on your next roll` / `next N rolls` / `next Payoff` / `the next card` | `+2 combo on your next 3 rolls.` |
| Ramping grant | each step listed | `+1, +2, +3 combo on your next 3 rolls.` |
| Cash | `Cash <what> at N%` | `Cash the foe's Stagger at 100%.` |
| HP cost | `Pay N% max HP, then <effect>` | `Pay 5% max HP, then Acid 2.` |
| Heal | `Heal N% max HP` / `heal N HP` | `Kill: heal 10 HP.` |
| Replays | `replay your opener / finisher / Lead card / the next card` | `Link: replay the next card.` |

**Conditions and triggers**

| Rule | Write |
|---|---|
| `IF SLOTSLEFT=0` / `IF SLOT=1` | `Close:` / `Lead:` |
| `ONCOMBO` | `Link:` (`Link at Close:`, `Link from turn 4:`) |
| `IF STEP>=n` | `Combo step n+:` |
| `IF TARGET HP<n` / `IF HP<n` | `Foe below n% HP:` / `Below n% HP:` |
| `IF <store>>=n` / `IF TARGET <status>>=n` | `With n+ Guard:` / `Foe with n+ Stagger:` |
| `IF PREFIX x` | `Armored foe:` |
| `ONCRITICAL` / `ONKILL` / `ONEACHHIT` / `ONFIRSTHIT` | `Crit:` / `Kill:` / `Each hit:` / `First hit:` |
| `ONAFTERMISS` / `ONEVEN` / `ONODD` | `After a miss:` / `Even roll:` / `Odd roll:` |
| `ONGAIN:x` / `ONSTATUSAPPLY:x` / `ONCASH` / `ONSELFCOST` | `When you gain X:` / `When you apply X:` / `When you cash:` / `When you pay HP:` |
| `ONCOMBOEND` | `When the chain ends:` |
| `ONCE` | `Once per fight:` |

**Upgrades.** When a condition adds more of the same effect, write the total and "instead":
`-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2` reads `Bleed 1. Close: Bleed 3 instead.` When it adds a different
effect or stacks on a bonus, write only the addition: `Focus 1. Close: Brittle 2.`

**Words.** Statuses, resources and positions are capitalised (Bleed, Guard, Temp HP, Lead, Close, Payoff); roles are
not (opener, finisher). "Stack" for a status unit, "combo step" for chain depth.

**Value check.** When a set is built, every number in a card's rules must appear in its description, except numbers that
are conditions or engine words (slot tests, AFTER, ADVANTAGE, STRIP counts, a `FOR rolls 1` / `FOR slots 1` count, the
`DAMAGE 1 PER` unit, ramp steps). A card whose description says "instead" is not checked. Each ground-up card is also
swung with its condition met and unmet and its described effect checked against what happened.

### The tooltip

```mermaid
flowchart TD
    C["Card record<br/>+ hero + strip slot"] --> H["Header<br/>name, rarity, tags"]
    C --> D["Does<br/>description, status grants,<br/>already on you, convert payoff"]
    C --> S["Stats<br/>damage, speed, hits for this hero"]
    C --> T["Triggers<br/>each rule line as text"]
    C --> X["Extended details<br/>held modifier key"]
```

| Section | Built from |
|---|---|
| Header | name; rarity from the card record; display tags |
| Does | the written description (an all-caps description is sentence-cased; a material convert's flat text is restated at the active convert rate); then up to 8 lines: each status the card grants explained (said as "to you" when the card's own rule ADDs it to you, "to the target" when it APPLYs it), stacks of it already on you, and a convert card's payoff and your current units |
| Stats | damage, speed and hits for this hero at this strip slot, with the card math |
| Triggers | older trigger conditions and bundles, then each rule line as player text; a card's own CASH / DETONATE / RELEASE line, and the APPLY line that is its verb, are left out because the verb shows elsewhere |
| Extended details | declared mechanics, accuracy, older stat columns, cadence groups, roll mechanics, thresholds, statuses, combo routing, advanced mechanics; shown while the modifier key is held, else a "Hold Alt for more" line |

The tooltip stops at 28 lines by default (40 for the MCP card details). The same text serves the strip hover, the action
pool panel and MCP `get_action_details`.

### Rule lines as text

Each rule line becomes one sentence: the event's label ("On crit"), its conditions joined by "and", then the effect with
its amount, PER source and span: `ONCRITICAL -> HEAL 10 HP` reads "On crit: heal 10 HP". Gates are spelled out (once per
turn, every 2nd time, after 2 turns, cooldown, limit). Card shorthand lines (no event) read as the card's plain effect.
Keys read in words ("per Wizard point", "Bloodlust rank ≥ 2", "right after a setup action", "with a payoff action next on
your strip", "when the roll makes the combo"). Verbs describe themselves: a CASH line reads "Cashes <store> at n%", a RELEASE
line "Every queued buff lands on this action at +n%", a cost "Costs n% max HP".

## System flow

Tooltip text owns no state; it is rebuilt each time a card is hovered or described.

Reads: the card record (name, rarity, tags, description, body), its parsed rules, the hero (attributes, stores already on
them, strip slot, convert units), active rates (convert rate, cash rates). Writes: text lines. Raises no events.

```mermaid
flowchart LR
    REC["Card record"] --> TIP["Tooltip text"]
    RULES["Parsed card rules"] -->|"describe each line"| TIP
    HERO["Hero: stats, slot,<br/>stores on you"] --> TIP
    RATES["Active rates<br/>convert, cash"] --> TIP
    TIP --> STRIP["Strip hover"]
    TIP --> PANEL["Action pool panel"]
    TIP --> MCP["MCP card details"]
```

## Data and knobs

- Actions `description`, `rules`, `rarity`, `tags`. Ground-up descriptions are written with the content drafts.
- Tooltip length 28 lines (40 for MCP details); 8 lines at most in Does.

## Connections

- Where the tooltip is drawn: [../08-ui/combat-display.md](../08-ui/combat-display.md); colours and keyword emphasis:
  [../08-ui/color-and-text.md](../08-ui/color-and-text.md).
- Rule describe text shared with item hovers: [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md).
- Statuses being explained: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- MCP card details: [../10-tools/mcp-server.md](../10-tools/mcp-server.md).
