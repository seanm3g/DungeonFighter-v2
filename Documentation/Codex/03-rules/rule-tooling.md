[Codex](../README.md) › [Rules](README.md) › Rule tooling

# Rule tooling

The rule language is large (46 events, about 40 verbs, some 70 self keys) and owners differ in what they may use, so the game
checks it from the code rather than trusting documentation. A linter reads every line in the data, a checker reads
content drafts, a generator writes the reference tables from the same capability table the engine uses, a grid forces a
decision for every event × owner and verb × owner cell, and a corpus of genre effects measures how complete the language
is. `RuleWiringTests` fails when any of these drift.

**Zoom out:** [Rules](README.md) · **Zoom in:** [RULE_WIRING.md §10](../../RULE_WIRING.md), [RULE_GRID.md](../../RULE_GRID.md), [RULE_CORPUS.md](../../RULE_CORPUS.md) · **Related:** [rule-anatomy.md](rule-anatomy.md), [owners-and-rule-book.md](owners-and-rule-book.md), [../10-tools/testing.md](../10-tools/testing.md), [../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md)

## Design intent

- **The code is the reference.** `RuleCapabilities` is one table of what each owner can hear and do; the linter, the
  generated reference and the grid all read it, so the docs, the warnings and the engine say the same thing (wiring audit
  2026-11-27).
- **Broken lines never fail silently.** The engine logs and skips a line that does not parse; the linter and the tests
  turn that into an error before it ships.
- **Every gap is a decision.** A "no" cell in the grid needs a recorded reason, `by design: ...` or `gap: ...`
  (2026-11-29). Adding an event, verb or modifier leaves cells undecided and the test fails until each is decided.
- **The language grows from effects, not from code.** New genre effects go into the corpus as plain words with a line and
  a verdict; closing a gap flips its verdict to ok.
- **Content is placed by archetype.** [RULE_TAXONOMY_2026-11-29.md](../../RULE_TAXONOMY_2026-11-29.md) sorts every rule part
  by the 12 archetypes that need it and by how common it should be; it is the map for writing content with the language.

## How it works

```mermaid
flowchart LR
    CAP["RuleCapabilities<br/>events, verbs, keys per owner"] --> LINT["RULELINT<br/>all data"]
    CAP --> REF["RULEREF<br/>RULES_REFERENCE.md"]
    CAP --> GRID["RuleGrid<br/>RULE_GRID.md"]
    CORP["rule-corpus.json"] --> CORPUS["RuleCorpus<br/>RULE_CORPUS.md"]
    DRAFT["groundup/*.json"] --> CHECK["RULECHECK"]
    LINT --> TEST["RuleWiringTests"]
    REF --> TEST
    GRID --> TEST
    CORPUS --> TEST
```

### Command-line modes (`DF.exe <MODE>`, `Code/Game/Program.cs`)

| Mode | Does | Exit |
|---|---|---|
| `RULELINT` | lints every card, item RULE line, base modifier, affix template, skill node, material set, enemy line (affixes, prefixes, room `enemyRules`) and room / dungeon `heroRules`, the active card set's copies included | 1 when any error |
| `RULECHECK file.json` | checks a draft in corpus format (`owner` + `line` per entry): every line parses and suits its owner; used on `Documentation/groundup/*.json` | prints `n entries, m problems` |
| `RULEREF [path]` | writes RULES_REFERENCE.md; with no path also RULE_GRID.md and RULE_CORPUS.md | — |
| `RULEPARSE file` | prints every parsed field of each line (`RuleLint.Dump`); equal dumps = the same rule, used to check two spellings | — |
| `CARDSNAP [--compare old.tsv] [--tooltips] [--fires]` | seeded per-card behaviour snapshot; lists cards whose behaviour changed; `--fires` counts how often each card line resolves at Lead / middle / Close / slot 8 | — |

Run with `DF_CARD_SET=<id>` to lint or snapshot a card set ([../04-cards/card-sets.md](../04-cards/card-sets.md)).

### What the linter flags

| Severity | Finding |
|---|---|
| error | a line that does not parse; a set whose WHEN is not an event; a generated affix-template rule with no event |
| warning | an event the owner never hears; a verb the owner cannot use; a currency read or write while currencies are off; PLAY of a card that is not loaded; `RANK:` of an unknown node; a self key that is not a key or store (reads 0); ADD / APPLY / SPEND of something that is not a store; a set currency that is not a store |
| info | an older spelling (NEXT / BUFF → GRANT); a TAG / PREV / NEXT / RETRIGGER tag no card carries |

Placeholders are linted at a sample value: `{n}` and `{rank}` as 1, `{lo-hi}` as lo.

### The grid and the corpus

| Report | Source | Current counts |
|---|---|---|
| RULE_GRID.md | `RuleGrid`: events × owners, triggered and passive verbs × owners, verbs × modifiers (PER, target word, FOR span), plus a Systems table (read / change / event per system). Cells are probed by parsing sample lines; a probe counts only if the parsed rule really carries the modifier | 835 cells: 632 yes, 203 no (18 gaps, 0 undecided) |
| RULE_CORPUS.md | `RuleCorpus` over `Documentation/rule-corpus.json`: genre effects in plain words, each with an owner, a line and a verdict (ok / approx / gap) and, for gaps, the missing piece | 207 effects: 165 ok, 30 approx, 12 gap |

Gap groups and the decisions on them are in [RULE_GAP_REVIEW_2026-11-29.md](../../RULE_GAP_REVIEW_2026-11-29.md); the live list
of what the gaps need is at the top of RULE_CORPUS.md.

### `RuleWiringTests`

`Code/Tests/Unit/RuleWiringTests.cs` (assembly `DF.Tests`) has one test per language feature (keys, PREV / NEXT, missed
cards, replay queue, gain and suffer, owner SWING / CASH / RELEASE, RANK, AMPLIFY, charges, enemy lines, long chains,
state events, rate limits, per-hit layer, ward and lethal, status guards, MUTE, targets, move verbs, TAKEN and ticks,
AFTER, MAXHP, value conditions, FOE keys, rooms and dungeons, REWRITE, SHUFFLE, cleanse, turn spans, tallies, PAY / THEN,
ONDEATH, material triggers) plus five gates on the data and docs:

| Test | Fails when |
|---|---|
| `TestGridDecided` | a grid sample does not parse, a "no" cell has no decision, a decision is left for a cell that is now yes, or RULE_GRID.md is stale |
| `TestCorpus` | a corpus line does not parse or does not suit its owner, ids repeat, or RULE_CORPUS.md is stale |
| `TestLintClean` | RULELINT finds an error, or scanned fewer than 100 lines |
| `TestReferenceCurrent` | RULES_REFERENCE.md differs from `RuleReference.Generate()` |
| `TestMaterialTriggers` | ONMATERIAL binding or the currency switch regresses |

Related card tests: `ActionRulesTests`, `GroundUpCardTests` (each ground-up card's lines against its description) and
`GroundUpCardLiveTests` (each card swung through `ActionExecutor.ExecuteAction` with a fixed d20, condition on vs off).
Engine order: `RuleEngineOrderTests`. Running tests: [../10-tools/testing.md](../10-tools/testing.md).

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/Rules/RuleCapabilities.cs` | `CardUnreachableEvents`, `EnemyUnreachableEvents`, `OwnerOnlyPassiveVerbs`, `Verbs`, `SelfKeys`, `Conditions`, `Per`; `EventReachable`, `VerbAllowed` |
| `Code/Combat/Rules/RuleLint.cs` | `Run` (gathers every source, parses, checks), `Report`, `Dump`, `LastScanned` (lines per owner kind) |
| `Code/Combat/Rules/RuleReference.cs` | `Generate` / `Write` for RULES_REFERENCE.md |
| `Code/Combat/Rules/RuleGrid.cs` | `Owners`, `Triggered` / `Passive` samples, `Modifiers` probes, `Systems`, `Decisions`, `Cells`, `Undecided`, `Gaps`, `Generate` / `Write` |
| `Code/Combat/Rules/RuleCorpus.cs` | `Load`, `OwnerOf`, `Problems`, `Report`, `WriteReport` |
| `Code/Game/Tuning/Profiles/CardSnapshotRunner.cs` | CARDSNAP |
| `Code/Game/Program.cs` | the RULELINT / RULECHECK / RULEREF / RULEPARSE modes |

**Extension point.** After adding an event, verb, key or modifier: add it to `RuleCapabilities` (and a sample to
`RuleGrid`), decide every new "no" cell in `RuleGrid.Decisions`, add corpus effects that use it, run `DF.exe RULEREF`, and
commit the regenerated RULES_REFERENCE.md, RULE_GRID.md and RULE_CORPUS.md with the code.

## Data and knobs

| File | Role |
|---|---|
| `Documentation/RULES_REFERENCE.md` | generated; do not edit |
| `Documentation/RULE_GRID.md` | generated; do not edit |
| `Documentation/rule-corpus.json` | hand-edited corpus (`id`, `category`, `effect`, `owner`, `line`, `verdict`, `note`, `needs`) |
| `Documentation/RULE_CORPUS.md` | generated from the corpus |
| `Documentation/groundup/*.json` | content drafts checked with RULECHECK, built into a card set by `Scripts/build-groundup-set.py` |
| `Documentation/RULE_TAXONOMY_2026-11-29.md` | hand-written map: archetypes, families and hooks, tiers, owners |

`RuleReference.DefaultPath()`, `RuleGrid.DefaultPath()` and `RuleCorpus.DefaultPath()` find the Documentation folder next
to GameData; tests skip the file checks when it is absent.

## Connections

- The grammar these tools check: [rule-anatomy.md](rule-anatomy.md).
- Card text checks (`missing_numbers` in the set build, `GroundUpCardTests`): [../04-cards/card-text-and-tooltips.md](../04-cards/card-text-and-tooltips.md).
- Test running and the test assembly: [../10-tools/testing.md](../10-tools/testing.md).
- Bot pricing of verbs and events (`ItemValueModel`, `RulesSynergy`): [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).

## Loose ends

- RULE_GAP_REVIEW_2026-11-29.md still opens with 513 grid cells and a 114 / 47 / 24 corpus split, and its "after the systems
  pass" line reads 140 / 48 / 19; the generated reports now say 835 cells and 165 / 30 / 12. The generated files are current.
- RULES_REFERENCE.md's "Shape" line shows the 2026-11-27 grammar (`[EVERY n] [ONCE] [CHANCE n%]`) and omits ONCE PER,
  COOLDOWN, LIMIT, AFTER, NOT / OR, target words, spans and THEN; its tables below are current.
- `RuleLint`'s class summary lists four owner kinds; it now also lints sets, affix templates, enemy lines and `heroRules`.
- `RULECHECK` exits 0 even when it finds problems; only RULELINT sets a failing exit code.
