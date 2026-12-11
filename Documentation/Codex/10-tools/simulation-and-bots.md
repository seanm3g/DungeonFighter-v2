[Codex](../README.md) › [Tools](README.md) › Simulation and bots

# Simulation and bots

The game can run headless: a mode name given at launch runs a tool instead of the window. The important modes play the
real game loop with a bot making the player's choices, so a number measured there is what a player would meet. These
modes and bots are requirements for the rewrite: the balance pipeline, the content checks and the MCP server depend on
them.

**Zoom out:** [Tools](README.md) · **Related:** [balance-pipeline.md](balance-pipeline.md), [dungeon-run.md](../01-game-flow/dungeon-run.md), [item-generation.md](../06-items/item-generation.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md)

## Design intent

- Measure through the real game, not a model of it. A sim hero enters dungeons through the same session an agent or a
  player uses: rooms, room search, the exit prompt, rewards.
- Measure one level at a time. The hero is raised to the level with the loot a player would have collected, then plays
  a fixed number of dungeons with XP held, so every result belongs to one level.
- Runs are reproducible. The same seed, rules, data and patch give the same numbers on any machine, and every run
  records what produced it.
- The calibration bot is fast and rule-based: the synergy bot, adopted 2026-11-08. The simulating smart bot is about
  40× slower. It is used to find the optimum and to mine the fast bot's lists, not for routine measurement.

## How it works

**Common rules for tool modes.**
- Every tool mode turns pacing off: no delays and no text reveal.
- `--patch <name>` loads a balance patch for that run only, without changing the active one.
- The fundamentals sims also accept `--set path=value` to override one config leaf.
- `--seed N` replays the dice. A seed of any size folds deterministically into the 32-bit range.
- Each tool run prints one provenance line first: `build=<fingerprint> git=<version>[+dirty] data=<hash of the static
  data sets> patch=<name>@<hash>`.
- A run whose patch, or a base of that patch, fails to load stops with exit code 3 rather than running on default
  values. An explicit override allows the run anyway.
- The retired single-fight win-rate modes print a removal notice and exit with code 2.

**Headless modes**

| Mode | Input | What it does | Output |
|---|---|---|---|
| `DUNGEONSIM` | `--level`, runs, dungeons, bot, classes, seed | real dungeons at a fixed level (below) | clear / retreat / death per dungeon with 95% intervals, HP lost and hero actions per fight, killers; optional full JSON |
| `PLAYTODEATHBATCH N` | runs per class, `--stop-at-level`, `--retreat-below`, `--start-level`, `--bot` (default basic) | N full playthroughs per class from L1 (or a start level) until death or the stop level | survival %, deaths by level / fight / killer, optional per-fight rows |
| `PLAYTODEATH` | — | one playthrough until death | trace |
| `RUNLOG` | `--class`, `--verbose`, `--bot`, start-level flags | one playthrough traced fight by fight, gear at each hub | trace |
| `BUILDLAB` | builds, level, encounters, `--long`, leave-one-out / add-one-only skill pricing, node power scales | walks each build ladder (cumulative steps: strip cards, material pieces, skill ranks, gear upgrades) and fights the evaluation enemies at each step | per step: hero turns, kill time in enemy swings, HP lost, win rate, speed-up over the previous step and over step 0 |
| `FUNDMATRIX` | level, gear none / typical, encounters, seed | every weapon × enemy at one level, seeded | hero turns, damage per turn, enemy HP, win rate per cell; JSON record |
| `FIGHTLOG` | weapon, enemy, optional strip | one seeded fight, event by event | rolls, damage, HP, swing times |
| `SEQLAB` | weapon, two or more strips | compares strips with real combo routing | per strip: turns, damage |
| `ACTIONVALUE` | weapon, encounters, shard i/n | prices every hero card in slot 1 or 2 next to the weapon basic | value (100 = no change): offense from faster kills, defense from less net HP lost |
| `SKILLVALUE` | level, classes, slots | prices every skill node at rank 1 and max rank, and the whole tree at max | value and value per skill point |
| `STATVALUE` | level, gear, amount | adds +k of each item stat and measures the change | exchange rates in weapon-damage points (feed item value scoring) |
| `ITEMSTATS` | levels, count, `--detail`, `--dump` | rolls guaranteed drops per level through the real roller | rarity mix, tier, affix and action counts, item value; the dump records every roll decision per item |
| `CARDSNAP` | level, fights, seed, card, `--compare`, `--fires`, `--tooltips` | swings every hero card (first and last on a strip next to weapon basics) and every enemy kit template in seeded fights | per-event log and state lines with a hash per card; `--compare` lists cards whose behaviour changed; `--fires` counts how often each rule line resolves at each strip position and lists lines that never fire |
| `RULELINT` | — | checks every rule line on cards, items, base modifiers, skills, enemies and rooms | issues by severity; exit 1 on an error |
| `RULEPARSE <file>` | rule lines | parses each line | parsed fields, so two spellings of a rule can be compared |
| `RULECHECK <file>` | draft entries (owner + lines) | each line parses and its owner may use it | problems list |
| `RULEREF` | optional output path | regenerates the rules reference, the rule grid and the effect corpus report from the rule capabilities | written files |
| `ONCHAINTABLES` | optional output path | exports the integer tables of the active data, patch and card set for the on-chain port (2026-12-08): AGI speed per AGI, enemy damage and health curves and hero health curve per level in basis points, XP to the next level, integer knobs ([integer math](../11-onchain/integer-math.md)) | one JSON file |
| `RULEAUDIT` | optional output path | scans every written rule line (cards, item mods, base modifiers, skill nodes, enemy and room lines, affix templates) and sorts its features by what a fixed-record on-chain rule format needs (2026-12-08; [rule audit](../11-onchain/rule-audit.md)) | report printed, and written when a path is given |
| `MCP` | — | the game as an MCP server ([mcp-server.md](mcp-server.md)) | protocol on stdout |
| `MCPSMOKE`, `PLAY`, `CLAUDE` | — | in-process players over the same session as MCP | trace |
| `PARSE`, `UPDATE_ACTIONS`, `PUSH_ACTIONS`, `PUSH_ACTION_MODEL`, `PUSH_SHEETS`, `PULL_SHEETS`, `AUDIT_ACTIONS_HEADERS` | sheet URLs / files | content exchange with the design spreadsheet ([content-pipeline.md](../09-data-and-config/content-pipeline.md)) | data sets |

**DUNGEONSIM rules.**

```mermaid
flowchart TD
    START["fresh hero per run<br/>class from the batch"] --> RAISE["raise to --level<br/>normal level-up rules"]
    RAISE --> BAG["starting bag: max(4, level/2)<br/>real drops per level<br/>for the 8 levels below"]
    BAG --> HUB["hub: bot picks skills,<br/>gear, strip"]
    HUB --> PICK["dungeon at exactly --level<br/>menu slot rotates 1-3"]
    PICK --> ROOMS["rooms, fights<br/>HP carried, no post-fight heal"]
    ROOMS --> EXIT{"exit prompt:<br/>HP < retreat %?"}
    EXIT -->|"yes"| LEAVE["leave: full heal,<br/>not cleared"]
    EXIT -->|"no"| ROOMS2["rest of dungeon"]
    ROOMS2 --> DONE["cleared or died"]
    LEAVE --> NEXT
    DONE --> NEXT{"more dungeons?"}
    NEXT -->|"yes, XP held"| HUB
    NEXT -->|"no / dead"| REC["fight rows + outcome"]
```

- Defaults: 6 heroes per class, 8 dungeons per hero, retreat below 50% HP, synergy bot.
- The hero is raised through normal level-up rules, without banners. It receives a bag of real drops sized as a player
  would have collected it: `max(4, level / 2)` drops per level for the 8 levels below. That size was calibrated against
  heroes who played up from L1 at L10 and L15, and is unverified above L15.
- XP is held at 0, so the hero stays at the level. A run that levels anyway is flagged as level drift.
- Dungeons are offered at exactly the hero's level, one per linked theme (the pre-2026-11-30 offer, kept so sim numbers
  stay comparable; players see five areas, one per band level). The dungeon menu slot rotates through the region's three dungeons
  by seed; before 2026-11-12, sims always took slot 2. A slot can be pinned. Region mix spreads runs across all four
  themes, and a region theme can be pinned.
- At the exit prompt, the hero leaves when its HP is below the retreat percentage of its maximum. Leaving heals fully
  and counts as not cleared.
- Tool overrides price a single thing:
  - a forced material on every loot roll,
  - a forced affix line on every piece,
  - enemy and room affix features switched off (region, dungeon, prefix, room, terrain, wander, demon, kits).
- Each fight row records:
  - class, enemy, dungeon theme, enemy level, fight number in the dungeon, boss flag,
  - hero and enemy actions, HP lost, lowest HP %, lead changes, misses and longest miss streak,
  - strip, owned cards and card uses, damage by source (hit / crit / combo / convert / DoT), swings and damage per
    strip slot, strip breaks and completions,
  - statuses applied, gear, affixes, sets, skills, attributes, max HP,
  - enemy prefix, affixes and kit uses, room affix and terrain, demon phase,
  - rule fires, chained fires and stopped chains.
- Each run also records skill, gear and strip decisions with the score of the pick against the best option, hub
  milestones, and, per material and affix, how often gear was offered versus worn.

**Seeding and determinism.**
- A batch seed derives one seed per run: `seed × 1,000,003 + menuSlot × 10,007 + runIndex`.
- Each run plays inside its own seeded random scope with its own game clock. A run therefore replays exactly, whatever
  else is in the batch and whatever order runs finish in.
- Every gameplay draw uses the game's own counter-based generator, the same one the on-chain port reproduces
  (2026-12-08; before, the host runtime's generator). Each dungeon takes one draw from the run's scope as its run seed
  and plays from named streams of it (`dungeon` for the build, `run` for rooms, fights and loot); each fight splits off
  its own stream ([randomness](../11-onchain/randomness.md)). Flavor text draws from a separate cosmetic stream.
- Seeds from before 2026-12-08 replay differently: the generator, the integer math (floor everywhere) and the stream
  layout all changed, so results recorded on older builds are not comparable seed for seed.
- Sharded sims give each shard its own seed derived from the base seed, level and shard index.
- Inside a run, every item roll splits its item seed into one stream per roll stage (the item seed hashed with the
  stage name). Adding a roll to one stage never shifts another stage's results.
- Seeded shards are bit-identical across machines when they read the same data (checked 2026-11-04 on 80 shards).
- An unseeded run uses fresh entropy.

**The bots.** At each hub visit a bot answers three questions: which skills to learn, what to wear, and which strip to
run. Combat itself takes no input.

| Bot | Decision procedure |
|---|---|
| basic | Equips any bag item that outscores the worn one in its slot, keeping the starting weapon type. Spends no skill points and does not optimise the strip: the floor reading. |
| rules | Learns skills in a mined priority order per class. For gear, it builds the home class's best-covered material set, then fills the remaining slots by item value. For the strip, it takes the owned cards from the mined per-class, per-level priority list closest to the hero's level, topped up to the listed strip length (2 when unset). The weapon type never changes. |
| synergy (default) | Rules bot decisions plus a scoring layer. Gear is chosen first. Skills and strip cards are then scored by how well they feed what the hero has: each worn set's trigger event, the learned skill nodes and the rule lines on worn gear. Mined priority and synergy add into one score. Cards below a minimum score stay off the strip unless a fill-slot node is learned. Cadence-timed cards keep their timing slot. |
| smart | Scores every candidate skill, gear package and strip by short seeded fights at the hero's level against two evaluation enemies (Wolf, Goblin; 6 fights each). Score = win rate × kill speed × HP kept. A screen pass at 2 fights per enemy keeps the top 3 candidates for full scoring. A change is adopted only when it beats the current setup by ×1.02, or ×0.97 for moves into a class set. A lost fight counts as 50 hero turns. |

Synergy weights (`synergy-bot` data):

| Weight | Value | Meaning |
|---|---|---|
| `minScore` | 0.5 | minimum total score for a card to take a strip slot |
| `setPieceGrowth` | 0.25 | trigger weights grow by this share per set piece past 2 (up to 5) |
| `maxRankScale` | 3 | node ranks past this add no weight |
| `branchBonus` | 1.0 | skill bonus for a node in the branch of the main worn material |
| `setNodeBonus` | 0.25 | bonus for nodes that pay per set piece, while a home set is formed |
| `crossWireNodeBonus` / `persistNodeBonus` | 0.3 / 0.2 | bonus for usable cross-wire nodes / persistence capstones |
| `unminedBase` | 0.35 | base score for a card the miner never saw, plus its grant features |
| `rules` | per trigger event / node | feature → weight tables: which card features (tags, hits, speed, statuses, roll bonuses) feed which trigger |
| `verbWeights` | per verb | weight of a cash / detonate / apply / release card, counted only while its gear condition holds (a formed set for cash-in, an owned applier for a status cash) |
| `affixWeights` | per affix template | worth their weight only on a planned set or a minted source |

**Item value scoring** is shared by every bot. Value is in power points, where 1 point ≈ +1 weapon damage at 1.0× swing
time:
- Weapons score damage per swing time; armor scores its armor.
- Each stat line adds its exchange rate × value. The rates are measured by STATVALUE.
- Attribute lines are weighted by the hero's attribute fit, and tiered prefixes by rolled tier.
- Base modifiers are scored by how many strip cards they cover. Extra strip slots and in-class cards add value.

**Bot priority lists** (`rules-bot` data) are mined from smart-bot runs: skill order per class, card priority per class
and level, card position, and optional strip length. A card set ships its own lists. The lists can also be hill-climbed
on paired seeds.

## System flow

```mermaid
flowchart LR
    PATCH[("Balance patch")] --> MODE["Headless mode"]
    DATA[("Game data sets")] --> MODE
    SEED["seed"] --> MODE
    MODE --> SESSION["Game session<br/>(real loop)"]
    BOTDATA[("rules-bot,<br/>synergy-bot data")] --> BOT["Bot"]
    SESSION -->|"hub screen, hero, bag"| BOT
    BOT -->|"skill, gear, strip inputs"| SESSION
    SESSION -->|"combat events"| REC["Fight recorder"]
    REC --> OUT[("Results: outcomes,<br/>fight rows, decisions,<br/>provenance")]
    LADDER[("Build ladders")] --> BL["BUILDLAB"]
    BL --> OUT
```

- **Owns:** per run, the hero, its bag, its seeded random scope and its clock. Per batch, the fight rows and the
  decision log. Nothing is saved to the player's saves: runs write to scratch data.
- **Reads:** game data sets, the balance patch chain, player difficulty settings, the active card set, bot lists and
  weights, and build ladders.
- **Hears:** combat events (swings, hits, statuses, rule fires, kills, room clears) to fill fight rows, and the dungeon
  exit prompt for the retreat rule.
- **Produces:** the report and the results document, both tagged with provenance.
- **Order per hub visit:** gear first (synergy bot), then skills, then strip, then the dungeon pick.

## Data and knobs

| Data / knob | Value | Meaning |
|---|---|---|
| `rules-bot` | per class / level lists | skill order, card priority and order, strip length |
| `synergy-bot` | see table above | synergy scoring weights |
| `build-ladders`, `hybrid-ladders` | catalog builds | stepping stones the median build is measured on |
| `balance-targets` | see [balance-pipeline.md](balance-pipeline.md) | targets and retreat threshold |
| DUNGEONSIM runs / dungeons / retreat | 6 / 8 / 50% | defaults |
| starting bag | max(4, level / 2) per level × 8 levels | drops handed to a raised hero |
| smart bot | 2 enemies × 6 fights, screen 2, keep 3, adopt ×1.02 (class set ×0.97) | simulation budget |

## Connections

- The dungeon loop it plays: [dungeon-run.md](../01-game-flow/dungeon-run.md), [state-machine.md](../01-game-flow/state-machine.md).
- Loot handed to the bot: [item-generation.md](../06-items/item-generation.md); sets it builds: [materials-and-sets.md](../06-items/materials-and-sets.md).
- Rule fires it records and the rule checks: [events-and-resolution.md](../03-rules/events-and-resolution.md), [rule-vocabulary.md](../03-rules/rule-vocabulary.md).
- Skills it learns: [skill-trees.md](../05-heroes/skill-trees.md).
- Patches it loads: [configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md).
- Uses its results: [balance-pipeline.md](balance-pipeline.md).
