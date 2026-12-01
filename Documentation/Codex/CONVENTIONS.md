[Codex](README.md) › Conventions

# Codex conventions

How the codex is laid out and how every page is written. Read this before adding or editing a page.

## Purpose

The codex is two references in one:

- **Design guide**: what each system is for, the rules it follows, the decisions behind it, and the levers a designer
  pulls (data files and knobs).
- **Architecture reference**: where each system lives in code, which classes own what, how data flows between them,
  and where to extend it.

Every page carries both lenses, in that order: design first, then architecture.

## Zoom levels

| Level | What | Where |
|---|---|---|
| L0 | The whole game on one page: the loop, the systems map, the index | [README.md](README.md) |
| L1 | One major section: its parts, how they connect, its code and data roots | `NN-section/README.md` |
| L2 | One subsystem: design intent, mechanics, architecture, data, connections | `NN-section/<page>.md` |
| L3 | Exhaustive wiring guides and generated references (every step, every keyword) | existing docs in `Documentation/` (e.g. [RULE_WIRING.md](../RULE_WIRING.md), [ITEM_GENERATION_WIRING.md](../ITEM_GENERATION_WIRING.md)) |

A page zooms in by linking down, never by repeating the level below. L2 pages summarise an L3 doc and point at it; they
do not copy its tables.

## Page map

Paths are relative to `Documentation/Codex/`. Link to these exact filenames.

| Section | Pages |
|---|---|
| [01-game-flow](01-game-flow/README.md) | `state-machine.md`, `dungeon-run.md`, `progression-and-saves.md` |
| [02-combat](02-combat/README.md) | `turn-and-swing.md`, `dice-and-rolls.md`, `combo-strip.md`, `damage-and-defense.md`, `statuses-and-stores.md`, `combat-log-and-narrative.md` |
| [03-rules](03-rules/README.md) | `rule-anatomy.md`, `owners-and-rule-book.md`, `events-and-resolution.md`, `rule-tooling.md` |
| [04-cards](04-cards/README.md) | `card-data-model.md`, `card-sets.md`, `verbs-and-cadence.md`, `card-text-and-tooltips.md` |
| [05-heroes](05-heroes/README.md) | `character-model.md`, `attributes-and-classes.md`, `skill-trees.md` |
| [06-items](06-items/README.md) | `item-generation.md`, `base-modifiers-and-lines.md`, `materials-and-sets.md`, `equipment-and-inventory.md` |
| [07-world](07-world/README.md) | `enemies.md`, `enemy-affixes-and-prefixes.md`, `dungeons-regions-rooms.md`, `environment-and-travel.md` |
| [08-ui](08-ui/README.md) | `rendering-and-layout.md`, `screens-and-input.md`, `color-and-text.md`, `combat-display.md` |
| [09-data-and-config](09-data-and-config/README.md) | `gamedata-catalog.md`, `configuration-and-patches.md`, `content-pipeline.md` |
| [10-tools](10-tools/README.md) | `balance-pipeline.md`, `simulation-and-bots.md`, `mcp-server.md`, `testing.md`, `labs.md` |

Also at the root: [GLOSSARY.md](GLOSSARY.md).

## Page template (L2)

```markdown
[Codex](../README.md) › [Section](README.md) › Page title

# Page title

One paragraph: what this subsystem is and why the game has it.

**Zoom out:** [Section](README.md) · **Zoom in:** [deep doc](../../X.md) · **Related:** [page](../NN-x/page.md), ...

## Design intent
## How it works
## Architecture
## Data and knobs
## Connections
## Loose ends
```

- **Design intent**: the player-facing purpose, the design rules (as rules: "a Common carries no actions"), and the
  decisions with their dates where known ("2026-11-30: every item carries a base modifier").
- **How it works**: the mechanics in order, with the real numbers (defaults) and a mermaid diagram when there is a flow.
- **Architecture**: a code map table (`File / class` → role), the data flow between classes, and the extension points
  ("to add a status: ..."). Code paths are repo-relative in backticks: `Code/Combat/Rules/RuleEngine.cs`.
- **Data and knobs**: GameData files and config keys (`lootSystem.itemGeneration.poolWeights`) with defaults.
- **Connections**: what this reads from and what reads it, each a link to the codex page that owns it.
- **Loose ends**: stale comments, dead config, gaps between docs and code found while writing. Omit if none.

Section READMEs (L1) use: summary paragraph, a mermaid map of the section's parts, a page table (page, what it covers),
key design decisions, code roots, data roots, and deep docs (L3) for the section.

## Style

- Plain declarative sentences, present tense, the voice of RULE_WIRING.md and ITEM_GENERATION_WIRING.md. No marketing,
  no emoji, no "simply".
- Tables over prose lists when items share fields. Mermaid for flows (`flowchart LR` / `TD`), short node labels.
- Real numbers with their knob: "40% (`heroClassShare`)".
- Current behaviour only. History goes in one dated line, or in the L3 design doc.
- Card / rule ids as written in data: rule ids `harden`, card text **Guard** (see [CARD_TEXT_STYLE.md](../CARD_TEXT_STYLE.md)).
- Verified against code. When an older doc and the code disagree, the code wins and the page notes it under Loose ends.

## Links

- Relative links only. Same section: `page.md`. Other section: `../02-combat/damage-and-defense.md`. Documentation
  root docs: `../../RULE_WIRING.md` from an L2 page, `../RULE_WIRING.md` from the codex root.
- Anchor links only to the template headings (`#design-intent`, `#how-it-works`, `#architecture`, `#data-and-knobs`,
  `#connections`, `#loose-ends`), so links survive edits.
- Code files are named in backticks, not linked.
- Every L2 page links to its section README and to at least one page in another section.
