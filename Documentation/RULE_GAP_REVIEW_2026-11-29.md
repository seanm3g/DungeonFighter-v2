# Rule language gap review (2026-11-29)

The rule language is now checked two ways, both in `RuleWiringTests`:

- **Grid** (`Documentation/RULE_GRID.md`, `Code/Combat/Rules/RuleGrid.cs`): every event against every owner, every verb against
  every owner, every verb against PER / a target word / a FOR span. 513 cells, read from the code and the parser. Every
  "no" cell has a decision (by design, or gap); a new event, verb or modifier fails the test until each cell is decided.
- **Effect corpus** (`Documentation/rule-corpus.json`, report `Documentation/RULE_CORPUS.md`): 185 genre effects in plain
  words (offense, defense, statuses, tempo / economy / enemies), each with its rule line and a verdict. Every line must
  parse and be allowed for its owner. Result: **114 ok, 47 approx, 24 gap**.

A gap is closed by adding the grammar and flipping the entry to ok. New effects are added to the JSON; that is the
iteration loop from here on.

## Decisions so far (2026-11-29)

- Rules affecting rules and structure: yes. A rule can change a part of another rule's sentence (REWRITE) or deal one part out
  at random (SHUFFLE), on its own side or the other's. Built.
- Enemies reading the hero: yes. FOE keys on both sides. Built.
- Rooms and dungeons as systems: read, own lines, change ahead. Keys, conditions, ONDUNGEONSTART / ONDUNGEONCLEAR / ONLEVELUP,
  `heroRules` on room affixes and dungeon identities, NEXTROOM / SKIPROOM. Built.
- Also built on the way: LEVEL / MAXHP / ARMOR / FIND keys, FIND / LOOTLEVEL passives.
- Group A: built (cleanse and spend paths, FOR turns n, target keys, tallies, DAMAGE with targets, PAY and THEN, ONDEATH,
  overkill / overheal / overflow). Corpus after group A: 207 effects, 165 ok, 30 approx, 12 gap.
- Corpus after the systems pass: 207 effects, 140 ok, 48 approx, 19 gap (`RULE_CORPUS.md` has the live list). The rows below are the
  first review; groups A to C still stand except where marked built.

## The missing pieces, grouped

Below, each piece lists the corpus effects that need it. The recommendation column is mine; the decision is yours.

### A. Holes in what exists (built 2026-11-29)

| Piece | Effects | Why |
|---|---|---|
| Spend paths for stun, slow, weaken, acid and mark, plus a CLEANSE verb that does not raise ONCASH | def-17, def-18, def-19, sta-33, sta-41, sta-42 | PURGE / STEAL / PASS / SPEND parse on these statuses but silently do nothing. An engine hole, not a missing feature |
| `FOR turns n` span for GRANT, MUTE and IMMUNE | off-35, def-10, def-22, sta-21, tem-44 | "for 2 turns" is the most common duration in the genre; today it takes a CHARGE + AFTER workaround |
| Target-side keys: distinct statuses, total status units, target HP % in PER, muted | off-07, off-22, sta-22, sta-25, sta-26 | Self has DISTINCT and HP in PER; the target side does not |
| Fight / dungeon tally keys (KILLS, CRITS, HITSTAKEN, total DEALT) | def-36, tem-37, tem-38, tem-39 | Today each piece's one CHARGES counter is borrowed |
| A direct DAMAGE verb (flat / % of the hit), taking ALL / RANDOM / LOWEST | off-02, off-06, off-25, off-30 | Flat REFLECT stands in for it everywhere; grid gap "target words on APPLY only" too |
| `PAY n HP` verb (and pay-then-do on one line) | off-33, def-40, tem-19 | HP costs exist only as the card cost column and a coded affix |
| An on-death event that does not save the owner | sta-44 | ONLETHAL saves whoever has a rule firing, so "explode on death" also cheats death |
| Event amount keys: overkill, overheal, overflow past a cap | def-29, tem-20 | Small; these are read off numbers the engine already has |

### B. Write when content needs them (recommend: wait for a card or item that asks)

| Piece | Effects |
|---|---|
| Status duration and stack-cap modifiers | sta-11, sta-12, sta-13 |
| Flat TAKEN, and conditions on the incoming hit (its size, a crit) | def-05, def-08, def-41 |
| Spread target OTHERS; the slain enemy's statuses as a source | sta-04, sta-05 |
| Class words for PURGE / STEAL (all buffs, a random buff) | sta-27, sta-28 |
| Hero evasion passive; armor pierce passive; ARMOR self key **(built)** | def-24, off-18, off-32 |
| REROLL this roll; roll floor / ceiling passive | tem-12, tem-15 |
| RETRIGGER this card; STRIP exhaust (remove this card); SWING MULTIHIT | tem-09, tem-11, off-10 |
| Status-specific resist; tick crit / per-tick scaling; unamplified status multiply | sta-24, sta-45, sta-10 |
| Run-length key (the last n cards had a tag); items' CASH payout landing now | tem-06, sta-32 |

### C. New systems (a design call each, not grammar)

| Piece | Effects |
|---|---|
| Out-of-fight events (level-up, dungeon start, dungeon clear) **(built)**; persistence still open | tem-30, tem-31, tem-32 |
| Gold / loot verbs (quantity, rarity, item level) | tem-27, tem-29 |
| Persistence past the dungeon (stores, charges, grants) | tem-21, tem-25 |
| Immediate extra action / turn order | off-24, def-02, tem-01 |
| On-demand card use (pressing a card instead of the strip order) | def-34 |
| Rule-on-rule: fire twice, COPY another owner's lines (REWRITE / SHUFFLE built) | tem-34, tem-35 |
| Choose exactly one of several effects | tem-36 |
| Enemy phases that swap the action kit; telegraphing queued enemy effects in the UI | tem-41, tem-42 |
| Enemy lines reading the hero's state; a dungeon depth key for enemies **(built)** | tem-46, tem-50 |

## Also found

- `WHILE -> MAXHP 10% PER DISTINCT`, a recipe in RULE_WIRING.md, did not parse (MAXHP had its own parse path). Fixed:
  MAXHP takes PER now. Found by the grid.
- An enemy's `PLAY card` was allowed by the linter only through its RETRIGGER spelling; PLAY is now listed for enemies.
- A blow that crosses an ONHPBELOW line and is lethal resolves ONLETHAL first (def-10 note).
- RULEPARSE takes one rule per line and no card shorthand (`-> ...`); the corpus check handles both.

## Grid gaps (from RULE_GRID.md)

14 cells, all covered by the groups above: target words only on APPLY (A, DAMAGE verb), no status duration (B), AMPLIFY /
CHARGE take no PER (B), enemy MULTIHIT / COMBO / POTENCY rules (B).
