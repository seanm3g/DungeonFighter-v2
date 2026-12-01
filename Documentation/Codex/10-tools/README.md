[Codex](../README.md) › Tools

# Tools

This section covers how the game runs without a player, and what it measures when it does.

- **Headless modes** run the real game loop with a bot making the player's choices, or price single cards, skills,
  stats and items.
- **The balance method** turns headless runs into tuned enemy curves.
- **The MCP server** lets an AI agent play the game and start the same measurements.

These tools change no game rule. They measure the game and write data that other sections own: balance patches, bot
priority lists and generated rule references. The rewrite must support all of them.

```mermaid
flowchart LR
    TGT[("Balance targets")] --> BAL["Balance method"]
    BAL -->|"levels, seeds, patch"| MODES["Headless modes<br/>DUNGEONSIM, BUILDLAB, ..."]
    MODES --> BOTS["Bots<br/>synergy / rules / smart / basic"]
    BOTS <--> SES["Game session<br/>(real loop)"]
    MODES --> RES[("Run results<br/>+ provenance")]
    RES --> BAL
    BAL --> PATCH[("Overlay patch")]
    AGENT["AI agent"] <--> MCP["MCP server"]
    MCP <--> SES
    MCP -->|"jobs"| BAL
```

| Page | Covers |
|---|---|
| [balance-pipeline.md](balance-pipeline.md) | what balance measures (clear rate, fight length, class spread), targets, scope, the scan → focus → solve → paired confirm → gate method, noise and sample sizes, overlays, experience metrics |
| [simulation-and-bots.md](simulation-and-bots.md) | every headless mode with its inputs and outputs, DUNGEONSIM rules, seeding and determinism, the four bots and item value scoring, provenance |
| [mcp-server.md](mcp-server.md) | session lifecycle, the agent play loop, every tool, balance jobs, protocol rules |

## Key design decisions

- 2026-11-04: balance is judged on real dungeon clear rate and hero actions per fight. Single-fight win rate is never a
  target, and the win-rate tuning modes were retired.
- 2026-11-05: every decision is a paired comparison on fresh seeds. A change is kept only when it beats noise, and a
  chain of changes is judged on held-out seeds.
- 2026-11-08: the synergy bot (the rules bot plus set and skill synergy scoring) is the calibration bot.
- 2026-11-29: balance scope is L1–20, band midpoints 3 / 8 / 13 / 18, until further notice.
- 2026-11-30: there are no hidden class multipliers. Class parity comes from visible content and is measured, not
  solved.
- Runs are reproducible:
  - Seeded runs are bit-identical on any machine.
  - Every run records the build, data and patch it used.
  - A run whose patch chain fails to load stops instead of running on default values.
- Tools never overwrite the active patch. Solves write a new overlay, and automated config writes are blocked.
- An agent plays through the same screens, inputs and dungeon loop as a player.

## Data sets owned

| Data set | Holds |
|---|---|
| `balance-targets` | clear and fight-length anchors, tolerances, class spread limit, retreat threshold, survival and rarity gates, experience bands |
| `rules-bot` | mined skill order, card priority and order, strip length per class and level (a card set may ship its own) |
| `synergy-bot` | synergy scoring weights |
| `build-ladders`, `hybrid-ladders` | catalog builds as stepping stones per level (the median build) |
| run results | outcomes, fight rows, decisions and provenance per run (not shipped) |
