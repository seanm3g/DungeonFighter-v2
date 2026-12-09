[Codex](README.md) › Conventions

# Codex conventions

How the codex is laid out and how every page is written. Read this before adding or editing a page.

## Purpose

The codex describes the game as systems and the information that flows between them. It is the reference for the
rewrite: the game is being rebuilt from scratch in a new language, so the codex is engine- and language-agnostic. It
serves two readers:

- **Designers**: what each system is for, the rules it follows, the decisions behind it, and the levers in data.
- **Engineers**: what each system owns (its state), what it reads, what it produces, which events it raises and hears,
  and in what order things happen. Enough to rebuild the behaviour without the old code.

The codex describes the game **as it behaves today** (2026-11-30), numbers included. Where the stated design and the
current behaviour differ, the page describes the current behaviour.

## What never goes in a page

- Code: no class, method, file, folder or namespace names from the current implementation, no code paths, no
  language or framework names (C#, .NET, Avalonia), no implementation patterns (facade, singleton, registry).
- Implementation bugs and code notes ("dead config", "stale comment", "unused class"). A behaviour the player or a sim
  can observe is described as behaviour, plainly, in How it works.
- Script names, test suites, developer labs and build steps.

What may appear: data set names (Actions, ItemMods, RarityTable, ...) and their fields, because content moves to the
rewrite as data; config knob names (`lootSystem.itemGeneration.poolWeights`) with their values, because they are the
tuning surface; rule language keywords; headless mode names (DUNGEONSIM, ...) and MCP tool names in the tools section.

## Zoom levels

| Level | What | Where |
|---|---|---|
| L0 | The whole game on one page: the loop, the systems map, the index | [README.md](README.md) |
| L1 | One major section: its parts, how information flows between them | `NN-section/README.md` |
| L2 | One subsystem: design intent, mechanics, system flow, data, connections | `NN-section/<page>.md` |

L2 is the deepest level. Exhaustive tables (every rule keyword, every item roll step) live on L2 pages.

## Page map

Paths are relative to `Documentation/Codex/`. Link to these exact filenames.

| Section | Pages |
|---|---|
| [01-game-flow](01-game-flow/README.md) | `state-machine.md`, `dungeon-run.md`, `progression-and-saves.md` |
| [02-combat](02-combat/README.md) | `turn-and-swing.md`, `dice-and-rolls.md`, `combo-strip.md`, `damage-and-defense.md`, `statuses-and-stores.md`, `combat-log-and-narrative.md` |
| [03-rules](03-rules/README.md) | `rule-anatomy.md`, `rule-vocabulary.md`, `owners-and-rule-book.md`, `events-and-resolution.md` |
| [04-cards](04-cards/README.md) | `card-data-model.md`, `card-sets.md`, `verbs-and-cadence.md`, `card-text-and-tooltips.md` |
| [05-heroes](05-heroes/README.md) | `character-model.md`, `attributes-and-classes.md`, `skill-trees.md` |
| [06-items](06-items/README.md) | `item-generation.md`, `base-modifiers-and-lines.md`, `affix-keywords.md`, `materials-and-sets.md`, `equipment-and-inventory.md` |
| [07-world](07-world/README.md) | `enemies.md`, `enemy-affixes-and-prefixes.md`, `dungeons-regions-rooms.md`, `environment-and-travel.md` |
| [08-ui](08-ui/README.md) | `screens-and-input.md`, `color-and-text.md`, `combat-display.md` |
| [09-data-and-config](09-data-and-config/README.md) | `gamedata-catalog.md`, `configuration-and-patches.md`, `content-pipeline.md` |
| [10-tools](10-tools/README.md) | `balance-pipeline.md`, `simulation-and-bots.md`, `mcp-server.md` |
| [11-onchain](11-onchain/README.md) | `determinism-contract.md`, `randomness.md`, `integer-math.md`, `numbers-and-rounding.md`, `state-and-accounts.md` |

Also at the root: [GLOSSARY.md](GLOSSARY.md).

## Page template (L2)

```markdown
[Codex](../README.md) › [Section](README.md) › Page title

# Page title

One paragraph: what this subsystem is and why the game has it.

**Zoom out:** [Section](README.md) · **Related:** [page](../NN-x/page.md), ...

## Design intent
## How it works
## System flow
## Data and knobs
## Connections
```

- **Design intent**: the player-facing purpose, the design rules ("a Common carries no actions"), and the decisions
  with their dates where known.
- **How it works**: the mechanics in order, with the real numbers and formulas, and a mermaid diagram when there is a
  sequence or decision.
- **System flow**: what the system owns (its state and lifetime: per swing, per fight, per dungeon, saved), what it
  reads from other systems, what it writes or produces, the events it raises and hears, and the order of operations. A
  mermaid diagram of the information flow. No code names: name systems and data, as the codex does.
- **Data and knobs**: data sets and their fields, config knobs with current values.
- **Connections**: what this reads from and what reads it, each a link to the codex page that owns it.

Section READMEs (L1) use: summary paragraph, a mermaid map of the section's parts and the information between them, a
page table, key design decisions, and the data sets the section owns.

## Style

- Plain declarative sentences, present tense. No marketing, no emoji.
- Tables over prose lists when items share fields. Mermaid for flows (`flowchart LR` / `TD`, `sequenceDiagram`), short
  node labels.
- Real numbers with their knob: "40% (`heroClassShare`)".
- Rule ids as written in data (`harden`), card text by card name (**Guard**).

## Links

- Relative links between codex pages only. Same section: `page.md`. Other section: `../02-combat/damage-and-defense.md`.
- No links to documents outside the codex.
- Anchor links only to the template headings (`#design-intent`, `#how-it-works`, `#system-flow`, `#data-and-knobs`,
  `#connections`).
- Every L2 page links to its section README and to at least one page in another section.
