[Codex](../README.md) › [Combat](README.md) › Statuses and stores

# Statuses and stores

Statuses are what a swing leaves behind: damage over time, a weakness to exploit, a guard, a slower next swing. They
live as plain fields on `Actor`, so heroes and enemies carry the same set. The store registry (`Stores`) wraps those
fields, the hero's resources and the old material currencies in one read / add / spend interface, which is how rules
and card verbs (APPLY, ADD, CASH, DETONATE, PURGE, STEAL) reach any of them by name.

**Zoom out:** [Combat](README.md) · **Zoom in:** [RULE_WIRING.md](../../RULE_WIRING.md) (stores, prevention, ONSTATUSAPPLY) · **Related:** [rule-anatomy.md](../03-rules/rule-anatomy.md), [damage-and-defense.md](damage-and-defense.md), [turn-and-swing.md](turn-and-swing.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md), [enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)

## Design intent

- One status per job. Expose is the single "breaker" (Vulnerability and Armor Break fold into it, 2026-11-11); old
  data ids still load as Expose.
- Every status hooks a place combat already reads (Defense, outgoing damage, swing time, the roll, the crit), so every
  store verb and rule condition works on it without new code (tempo statuses, 2026-11-16).
- Stacks count only up to a cap, so piling past it buys nothing except Expose's tier 2.
- A crit lands the swing's statuses twice (D2.5, `CritEffectApplications`).
- Statuses are encounter state: the hero's are wiped at fight end. Material currencies (dungeon-scoped) are off since
  2026-11-29 (`combat.materialCurrencies` false); material gear fires `ONMATERIAL` instead.

## How it works

**Statuses** (store id, who usually holds it, what it does, how it ends; bal-v91 values):

| Id (card text) | Holder | Effect | Ends |
|---|---|---|---|
| `poison` | foe | each tick: floor(max HP × poison %); the % only grows in a fight (card default 1%, store unit 0.25%, gear mod 0.5%) | fight end |
| `burn` | foe | each tick deals its intensity, then intensity − 1 + new stacks; × (1 + (level − 1) × 0.1) | decays to 0 |
| `acid` | foe | as burn, no level scale; each tick also shreds that much Defense rating for the fight | decays to 0 |
| `bleed` | foe | as burn, but ticks when the holder finishes its own turn | decays to 0 |
| `expose` | foe | −0.15 × K Defense per stack (cap 3); each application at the cap strips 10% armor, up to 30% | 3 of the holder's turns |
| `harden` (**Guard**) | self | +0.15 × K Defense per stack (cap 3) | 3 of the holder's turns |
| `fortify` | self | +0.15 × K Defense per stack, + flat armor per stack | fight end (its 3 turns never count down) |
| `focus` | self | +15% outgoing damage per stack (cap 3) | 3 own actions |
| `weaken` | foe | outgoing damage × 0.5 | next own action |
| `stun` | foe | skips the holder's next turn (one swing time passes) | 1 turn |
| `slow` | foe | swing time ÷ 0.8 (Freeze config: speed reduction 0.2, 2 turns) | 2 turns |
| `brittle` | foe | next crit taken +25% per stack (cap 5), spent by it | crit or 3 turns |
| `stagger` | foe | next action +15% longer per stack (cap 5), spent by it | holder's next action |
| `haste` | self | own actions ÷ (1 + 0.10 × stacks) (cap 5); one stack falls per action | stacks run out |
| `rattle` | foe | −1 per stack to the holder's next attack roll (the roll penalty; also lowers its crit-eval roll) | next attack roll |
| `mark` | foe | the next landed hit on it is a crit (attacker's crit threshold 1) | that hit (no time decay) |
| pierce | foe | incoming hits ignore its Defense rating | 3 turns |
| confusion | foe | its swings may pick a random target | its actions |
| disrupt | foe | resets its combo on landing | at once |

Ticks: poison, burn and acid are global ticks, run on both sides after each enemy turn when at least 5 s of combat
clock passed since that type's last tick (`poison.tickInterval`, 0 → 5). On the hero, burn, acid and bleed ticks scale
by the enemy damage curve at the hero's level (`combat.enemyDotFollowsDamageCurve`); poison does not (it is already a
percent). Base-modifier POTENCY lines scale the hero's DoTs on a foe (`Actor.DotPotencyMultiplier`). Enemy tags scale
or block statuses (`StatusAffinity`, `GameData/StatusAffinities.json`: 0 = immune, <1 resists ticks, >1 weak). Every
tick raises `ONTICK` / `ONTICKTAKEN`.

```mermaid
flowchart LR
    SRC["card status column ·<br/>gear DoT mod · rule APPLY / ADD"] --> G{"StatusGuard:<br/>CONVERT · IMMUNE · resist"}
    G -->|lands| AFF{"StatusAffinity<br/>immune?"}
    AFF -->|no| H["EffectHandlerRegistry<br/>or Stores.Add"]
    H --> F[("Actor fields")]
    F --> READ["read by Defense, damage,<br/>speed, roll, crit"]
    F --> TICK["StatusEffectProcessor ticks"]
    F --> EV["ONSTATUSAPPLY / ONSUFFER<br/>(StatusApplySnapshot)"]
    F --> SP["Stores.Spend: CASH, DETONATE,<br/>PURGE, STEAL, CLEANSE"]
```

**Timers.** `Actor.UpdateTempEffects(1)` runs at the start of the holder's swing (and on a stun skip): it ticks stun,
Harden, Expose, Brittle, pierce and crit-miss penalty, so incoming-damage statuses cover the opponent's swings until
the holder has acted. Weaken, Focus and confusion are spent after the holder's own action
(`ConsumeOwnActionStatuses`, `ConsumeConfusionAfterCombatAction`); Rattle after its attack roll.

**Stores** (`Stores`): one `StoreDef` per id with `Kind` (Mint, Status, Resource), a default `Scope` (Turn, Fight,
Dungeon) and `Read` / `Add` / `Spend` delegates over the existing fields; no extra combat state.

| Kind | Ids |
|---|---|
| Status | `expose`, `poison` (unit 0.25% max HP), `bleed`, `burn`, `acid`, `weaken`, `slow`, `stun`, `brittle`, `stagger`, `rattle`, `mark` |
| Resource (hero side, any actor) | `harden`, `fortify`, `focus`, `haste`, `temphp`, `salvage` (miss → hit charges), fight counters `loaded`, `ward` (blocks a hit), `resist` (cancels a status) |
| Mint | one per MaterialBuilds.json keyword (RAGE, GRAZE, ...), hero only; every add goes through `MaterialSetController.MintKeyword` |

`Stores.Add` on a Resource raises `ONGAIN`; statuses raise `ONSTATUSAPPLY` (attacker) and `ONSUFFER` (holder) through
`StatusApplySnapshot` once per hit; a store running out raises `ONLOSE` / `ONWEAROFF` (`StateEvents`). Adding a status
through the registry gives it 3 turns (`Stores.DefaultStatusTurns`). How rules name and read stores is on
[rule-anatomy.md](../03-rules/rule-anatomy.md).

**Where a swing applies statuses** (`CombatEffectsSimplified.ApplyStatusEffects`, per event): the hero's
modification statuses, gear DoT mods (each with its own WHEN, default `ONCRITICAL`), the card's own status columns
(gated by `ActionTriggerGate`, skipped when a card rule owns that status), × 2 on a crit hit; then enemy written rules,
enemy on-hit affixes, the Demon's phase check, the card's rules (`ActionRules.Dispatch`), the hit streak, CASH /
DETONATE spends, action costs and the material mint / `ONMATERIAL` pass.

## Architecture

| File / class | Role |
|---|---|
| `Code/Entity/Actor.cs` | every status field; DoT tick methods `ProcessPoison`, `ProcessBurn`, `ProcessAcid`, `ProcessBleedOnAction`; `UpdateTempEffects`, `ConsumeOwnActionStatuses` |
| `Code/Combat/Stores.cs` | the store registry |
| `Code/Combat/EffectHandlerRegistry.cs` | `IEffectHandler` per status (bleed, weaken, slow, poison, stun, burn, acid, fortify) |
| `Code/Combat/Effects/StackTurnEffectHandler.cs` | data-driven handlers for stack / turn statuses (expose and its aliases, harden, focus, pierce, silence, statdrain, temporaryhp, hpregen, mark) |
| `Code/Combat/Effects/AdvancedStatusEffects/` | absorb, confusion, disrupt handlers |
| `Code/Combat/TempoStatuses.cs` | Brittle, Stagger, Haste, Rattle, Mark hooks |
| `Code/Combat/ExposeStatus.cs` | Expose tiers |
| `Code/Combat/Turn/StatusEffectProcessor.cs` | DoT tick pass, curve and potency scaling, tick events |
| `Code/Combat/CombatEffectsSimplified.cs` | per-swing status application, tick messages |
| `Code/Combat/StatusAffinity.cs`, `StatusGuard.cs` | tag immunities; CONVERT / IMMUNE / resist |
| `Code/Combat/StatusApplySnapshot.cs` | before / after diff that raises ONSTATUSAPPLY once per hit |

**To add a status:** add its fields on `Actor`, a handler (a `StackTurnEffectHandler` row if it is only stacks and
turns), a `StoreDef` in `Stores.BuildStatuses`, the place combat reads it, its decay in `UpdateTempEffects` or
`ConsumeOwnActionStatuses`, a `StatusApplySnapshot` entry, and its display lines
([combat-display.md](../08-ui/combat-display.md)). Then `DF.exe RULELINT` / `RULEREF` pick it up
([rule-tooling.md](../03-rules/rule-tooling.md)).

## Data and knobs

| Knob | bal-v91 | Code default |
|---|---|---|
| `combat.statusMaxStacks` (Focus, Harden, Fortify, Expose) | 3 | 4 |
| `combat.statusFocusDamagePerStack` / `statusHardenDefensePerStack` / `statusFortifyDefensePerStack` / `statusExposeDefensePerStack` | 0.15 each | 0.20 / 0.20 / 0 / 0.20 |
| `combat.statusExposeArmorStripPerStack` / `Max` | 0.10 / 0.30 | same |
| `combat.statusWeakenDamageMultiplier` | 0.5 | 0.5 |
| `combat.statusBrittleCritDamagePerStack` / `statusStaggerLengthPerStack` / `statusHasteSpeedPerStack` / `statusExtraMaxStacks` | 0.25 / 0.15 / 0.10 / 5 | same |
| `combat.dotDamagePerLevel`, `enemyDotFollowsDamageCurve` | 0.1, true | 0, false |
| `poison.tickInterval` | 0 (→ 5 s) | 5 s |
| `statusEffects.effects.Freeze.speedReduction` / `duration` (Slow) | 0.2 / 2 | 0.5 / 3 fallback |
| `combat.critAmplifiesEffects` | true | true |
| `combat.materialCurrencies` | false | false |

## Connections

- Written by: cards ([card-data-model.md](../04-cards/card-data-model.md)), rules and verbs
  ([rule-anatomy.md](../03-rules/rule-anatomy.md), [verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)), gear
  ([base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)), enemy and room affixes
  ([enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)).
- Read by: Defense and damage ([damage-and-defense.md](damage-and-defense.md)), the clock
  ([turn-and-swing.md](turn-and-swing.md)), the roll ([dice-and-rolls.md](dice-and-rolls.md)), carry-over between
  fights (`Persistence`, [skill-trees.md](../05-heroes/skill-trees.md)), status lines on the board
  ([combat-display.md](../08-ui/combat-display.md)).

## Loose ends

- **Dead statuses.** `temporaryhp` (+10 Temp HP), `hpregen`, `absorb`, `statdrain` and `silence` set their fields but
  combat never reads them for an effect: Temp HP is not drawn by `TakeDamage`, HP regen never heals, absorb never
  stores or releases, stat drain changes no stat, silence is only a rule condition (`IF SILENCED`).
- CLAUDE.md places handlers in `Code/Combat/Combat/Effects/AdvancedStatusEffects/`; the folder is
  `Code/Combat/Effects/AdvancedStatusEffects/`, and most handlers live inside `EffectHandlerRegistry.cs`.
- `CombatConfig.DotDamagePerLevel`'s comment says × (1 + level × k); `Actor.ScaleDotTickDamage` uses (level − 1).
- `FortifyTurns` and `MarkTurns` are set but nothing counts them down (`UpdateTempEffects` skips both), so Fortify
  lasts the fight and Mark waits for a landed hit; the "3 turns" on Fortify is not real.
- The effect handlers reset Focus / Harden / Fortify to 3 turns, while `Stores.Add` keeps the longer of the current
  turns and 3; the two paths can leave different durations.
