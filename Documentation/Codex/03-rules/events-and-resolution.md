[Codex](../README.md) › [Rules](README.md) › Events and resolution

# Events and resolution

Rules fire on events. The swing pipeline, the stores, HP changes, hits, damage-over-time ticks and the dungeon loop all
raise events; one engine (`RuleEngine`) decides which rules hear each one, in what order, and how the effects that raise
further events chain. This page is the path a line takes in code from parse to effect, and the rules that keep chains
finite and deterministic.

**Zoom out:** [Rules](README.md) · **Zoom in:** [RULE_WIRING.md §2, §8](../../RULE_WIRING.md), [RULES_REFERENCE.md](../../RULES_REFERENCE.md) · **Related:** [owners-and-rule-book.md](owners-and-rule-book.md), [rule-anatomy.md](rule-anatomy.md), [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **One event vocabulary.** Every spelling (`ONCONNECT`, sheet labels like `ON CRIT`, synthesis tokens like
  `ON_RECEIVE_HIT`) resolves to one canonical token in `TriggerEvents`, so items, cards, sets and enemies agree on what
  an event is.
- **Gains first, then owner order, then written order** (D6.12). A rule that adds Bleed resolves before a rule that cashes
  Bleed on the same event.
- **Events raised while another resolves wait their turn** (D6.13): they queue first-in, first-out behind the current
  event, in the same chain.
- **A chain stops when a rule would fire a second time in it** (D6.14, revised 2026-11-28 by the user). Long chains of
  different rules (kill → charge → amplify → status → card play) resolve fully; loops (bleed → burn → bleed) run each line
  once. The player sees "Chain stops: X already fired in this chain". 32 generations is only a backstop.
- **Per swing by default, per hit on request.** Combat events fire once per swing; ONEACHHIT / ONEACHHITTAKEN fire per
  damaging hit, each hit its own chain.
- **Nothing is raised that nobody hears.** State, hit and tick events check `Listens` first, so fights without such lines
  run exactly as before.
- **Kept on purpose:** ONCRITICAL fires once per swing; replays (RETRIGGER, PLAY) queue at most 3 and a replay cannot
  queue another; COUNTAS is one hop over combat events.

## How it works

### Event sources

| Family | Raised by | Examples | Notes |
|---|---|---|---|
| Combat events (`Emitted`) | the swing pipeline (`CombatEffectsSimplified.ApplyStatusEffects` calls `ActionRules.Dispatch`, `MaterialSetController.TryMintFromEvent` and `EnemyRules.OnEvent`; turn start and room clears call `TryMintFromEvent` directly) | ONCONNECT, ONATTACK, ONCRITICAL, ONMISS, ONKILL, ONCOMBO, ONCOMBOEND, ONTAKEHIT, ONTURN | slot families: Hit (weapon), Dice (head), Defense (body), Combo (legs), Time (feet) |
| Hub events | `HeroEventHub` (stores, costs, fight start, enemy acting) | ONSTATUSAPPLY, ONSUFFER, ONGAIN, ONCASH, ONSTOREFULL, ONSELFCOST, ONENEMYACT, ONFIGHTSTART | also reach the card being swung when raised |
| State events | `StateEvents` (HP changes, misses, store checks after each action and tick) | ONHPBELOW[:pct], ONHEAL, ONDODGE, ONLOSE, ONWEAROFF, ONLETHAL, ONDEATH | fight only; ONLETHAL resolves at once with the actor held at 1 HP |
| Hit events | `HitEvents` (`MultiHitProcessor`, single-hit outcome) | ONEACHHIT, ONEACHHITTAKEN | keys HIT, DEALT, TAKEN; the ward store blocks a hit here |
| Tick events | `TickEvents` (`StatusEffectProcessor`) | ONTICK, ONTICKTAKEN | each tick its own chain; passive TAKEN scales ticks |
| Flow events | `DungeonContext`, `DungeonOrchestrator`, `LevelUpManager`, room clears | ONROOMENTER, ONROOMSCLEARED, ONFIGHTEND, ONDUNGEONSTART, ONDUNGEONCLEAR, ONLEVELUP | enemies never hear these |
| Placeholder | bound at book build | ONMATERIAL | becomes the piece's or branch's material event |

The full event table with descriptions and who hears what is [RULE_WIRING.md §2](../../RULE_WIRING.md).

### One combat event, end to end

```mermaid
flowchart TD
    A["Swing resolves<br/>ActionExecutionFlow"] --> SW["Pre-damage pass<br/>card SWING lines,<br/>item / skill SWING lines"]
    SW --> DMG["Damage, hits<br/>HitEvents per hit"]
    DMG --> CE["CombatEffectsSimplified<br/>ApplyStatusEffects"]
    CE --> CARD["ActionRules.Dispatch<br/>card's own rules"]
    CE --> MINT["TryMintFromEvent<br/>RuleEngine.Scope"]
    MINT --> MATCH["OnCombatEvent<br/>RuleBook.For, match WHEN<br/>(aliases via COUNTAS)"]
    MATCH --> ORDER["RuleEngine.InOrder<br/>skip fired-in-chain,<br/>phase, granting item, owner, index"]
    ORDER --> FIRE["FireCore: conditions,<br/>gates, AFTER, PER, crit,<br/>AMPLIFY, verb"]
    FIRE -->|"store / status / HP change"| HUB["HeroEventHub.Raise<br/>RuleEngine.Raise"]
    HUB -->|"queued, generation + 1"| DRAIN["Drain on scope close"]
    DRAIN --> ORDER
    FIRE --> REC["RuleEngine.Record<br/>trace, fired set"]
```

1. **Pre-damage.** The card's SWING lines (`ActionRules.Dispatch(..., swingOnly: true)`) and the item / skill SWING lines
   on this hit's events (`ActionRules.DispatchOwnedSwing`) change this swing's DAMAGE / SPEED / AMP before damage.
2. **Damage and hits.** Ward charges block hits (`HitEvents.Ward`); each damaging hit raises ONEACHHIT / ONEACHHITTAKEN in
   isolation (`RuleEngine.RaiseIsolated`). From here a crit amplifies rule amounts (`CritAmplifier`), except heals and
   reflects read off the hit.
3. **Card rules.** `ActionRules.Dispatch` fires the card's non-SWING lines whose event matches (`ActionTriggerGate`),
   inside its own `RuleEngine.Scope`.
4. **The hero's book.** `MaterialSetController.TryMintFromEvent` opens one scope per combat event and calls
   `CrossWires.OnCombatEvent`, which counts tallies, takes the matching triggered entries from `RuleBook.For(hero)` and
   resolves them in `RuleEngine.InOrder`. Enemies take the same path through `EnemyRules.OnEvent`.
5. **Firing one rule** (`CrossWires.FireCore`): coded and set-earn rules run their own code; otherwise conditions
   (`ConditionsHold`), then gates (`PassesGates`: EVERY counts, ONCE / COOLDOWN / LIMIT marks, CHANCE roll); AFTER queues
   the effect for a later turn (`DelayedRules`); then the verb. Amount = written × PER (a PER of 0 skips the rule) × crit
   × AMPLIFY on the owner. THEN fires its second effect only when the first took effect.
6. **Chaining.** A verb that changes a store, status or HP raises a hub or state event. Inside a scope that event queues
   one generation deeper; the queue drains when the outermost scope closes. Every resolved rule is recorded
   (`RuleEngine.Record`) and added to the chain's fired set; `InOrder` drops a rule already in the set and logs the stop.
7. **Log.** `RuleEngine.TakeStoppedLines` adds "Chain stops: ..." lines to the combat log after the event.

### Ordering within one event

| Key | Rule |
|---|---|
| Phase | 0 = ADD / APPLY (and coded rules marked gain), 1 = everything else |
| Granting item | the worn piece whose gear action is the swing's card goes first (combat events only) |
| Owner order | `RuleOwner.Order` ([owners-and-rule-book.md](owners-and-rule-book.md)) |
| Written order | `RuleEntry.Index`; coded skill rules after the node's written lines |

### Special cases

| Case | Behaviour |
|---|---|
| Miss | a miss is the plain swing, never the strip card; `ActionRules.DispatchMissed` fires the up-next card's ONMISS / ONCRITICALMISS |
| Chain end | `ActionRules.DispatchChainEnded` gives ONCOMBOEND to every strip card played in the chain, not only the one that broke it |
| Status landing | a hit's statuses are published once from its before / after snapshot; a rule's own APPLY outside a hit raises ONSTATUSAPPLY itself (`HeroEventHub.OnRuleApplied`); `StatusGuard` cancels (IMMUNE, resist) or converts (CONVERT) first |
| Delayed | AFTER lines land at the start of the holder's turn as their own chain; conditions were read when they fired; a new fight drops them |
| Cheat death | ONLETHAL holds the actor at 1 HP while its rules resolve; if none fires the actor falls; ONDEATH rules never save |
| Gate counters | keyed by the rule's source and text per hero, reset each fight (ONCE PER DUNGEON per dungeon) |

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/Events/TriggerEvents.cs` | `TriggerEventDef` (token, family, label, description, aliases, `Emitted`, `Listenable`); `NormalizeToken`, `TryGet`, `SameEvent`, `Label` |
| `Code/Combat/Rules/RuleEngine.cs` | `Raise`, `RaiseIsolated`, `Scope`, `InOrder`, `Record`, `Trace` (last 64 fires), `ChainsStopped`, `TakeStoppedLines`, `MaxGeneration` (32), events `Fired` / `ChainStopped` |
| `Code/Combat/Events/HeroEventHub.cs` | `Raise` (hero book, then the swinging card; enemies: their written lines, then their card), `OnCash`, `OnGain`, `OnRuleApplied`, `SetTarget` / `CurrentTarget`, turn counter |
| `Code/Combat/Events/StateEvents.cs`, `HitEvents.cs`, `TickEvents.cs` | the state, per-hit and tick layers |
| `Code/Combat/CrossWires.cs` | `OnCombatEvent`, `OnHub`, `FireOwned`, `Fire` / `FireCore`, `PassesGates`, `ConditionsHold`, `PerValue`, `WithEvent` (AMOUNT / DEALT / TAKEN / HIT context), `ResetFight` |
| `Code/Combat/Rules/ActionRules.cs` | card dispatch: `Dispatch`, `DispatchOwnedSwing`, `DispatchMissed`, `DispatchChainEnded`, `OnHub`, `BeginSwing` (swing history for PREV, ONCE PER SWING) |
| `Code/Combat/MaterialSetController.cs` · `TryMintFromEvent` | combat event → hero book, with COUNTAS aliases |
| `Code/Combat/Rules/DelayedRules.cs`, `Tallies.cs`, `RuleTargets.cs`, `Mutes.cs`, `Rewrites.cs`, `MaxHpBonus.cs`, `EnemyBonuses.cs` | the state the verbs write (delayed effects, tallies and leftovers, spread targets, mutes, rewrites, max HP, enemy grants) |
| `Code/Combat/StatusGuard.cs` | IMMUNE / resist / CONVERT on statuses landing |

**Extension point: a new event.** Add a `TriggerEventDef` (family, label, `emitted: false` for a hub event,
`listenable: false` unless Listener affixes may roll it), raise it through `HeroEventHub.Raise` (or the right layer),
decide its reachability per owner in `RuleCapabilities`, decide each owner cell in `RuleGrid.Decisions`, add bot pricing
in `ItemValueModel`, and run `DF.exe RULEREF`.

## Data and knobs

Events are code, not data. The knobs here are engine constants: `RuleEngine.MaxGeneration` (32), `RuleEngine.TraceSize`
(64), `RetriggerScheduler.MaxQueued` (3), `StateEvents` default ONHPBELOW threshold (50). Material events come from
`GameData/MaterialBuilds.json` (`synthesis`).

## Connections

- The swing pipeline that raises combat events: [../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md),
  [../02-combat/combo-strip.md](../02-combat/combo-strip.md).
- Stores and statuses whose changes raise hub events: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Combat log lines (rule fires, chain stops): [../02-combat/combat-log-and-narrative.md](../02-combat/combat-log-and-narrative.md).
- Dungeon flow events: [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md),
  [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md).

## Loose ends

- RULE_WIRING.md §1 says checks run "gates → conditions → PER". The code (`CrossWires.FireCore`, `ActionRules.Fire`)
  checks conditions first, then gates. So EVERY n counts only matches whose conditions held, and CHANCE is not rolled
  when a condition fails.
- `RuleEngine.TakeStoppedLines`' summary says it reports events "dropped past MaxGeneration"; since 2026-11-28 it also
  reports rules skipped for repeating in their chain (the common case).
- `HeroEventHub`'s class summary lists only the original five hub events; the hub now carries many more (ONGAIN, ONSUFFER,
  ONFIGHTSTART, the state, hit and tick layers).
- `TriggerEventFamily` comments still mention an `Equip` passive channel; the Equip family was retired 2026-11-23.
- The card's own rules and the hero's book open separate root scopes for the same combat event, so a rule on the card and
  a rule in the book can each fire once on the same event without counting as a repeat.
