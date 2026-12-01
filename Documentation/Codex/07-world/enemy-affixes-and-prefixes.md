[Codex](../README.md) › [World](README.md) › Enemy affixes and prefixes

# Enemy affixes and prefixes

Affixes are the named modifiers an enemy carries: its home region's element family, its home dungeon's signature
affix when Rare, a random spawn prefix (Giant, Undead, Venomous, ...), and for the final boss the Demon build. They make
a Fire region feel like fire and a dungeon's Rares and boss feel like its culmination, using only levers the combat
already has: on-hit statuses, starting statuses, HP / damage / speed scaling, damage taken, evasion, lifesteal and an
extra action.

**Zoom out:** [World](README.md) · **Zoom in:**
[ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md](../../ENEMY_ROOM_AFFIX_DESIGN_2026-11-12.md),
[RULE_WIRING.md](../../RULE_WIRING.md) (enemy rule lines) · **Related:** [enemies.md](enemies.md),
[dungeons-regions-rooms.md](dungeons-regions-rooms.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
[../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **No new combat mechanics.** Every affix is a lever (`onhit`, `start`, `hp`, `damage`, `speed`, `lifesteal`,
  `taken`, `evasion`, `extraaction`); trigger levers run as enemy-owned rules on the one rule engine.
- **Complexity ladder.** Uncommon enemies carry 1 affix (region), Rare enemies 2 (region + dungeon), the Demon 3 and a
  phase (region a rank up, dungeon affix, Demonic mark).
- **Home identity travels.** A wandering enemy keeps its home region family (at the current region's rank) and its
  home dungeon affix if Rare: a Fire enemy that turns up in the Den still Kindles.
- **Region rank is the cycle.** Regions cycle Forest → Water → Fire → Air every 5 levels; the nth time an element comes
  round its family is rank n (Rooted I at L1-5, Rooted II at L21-25, ... Rooted V at L81-85).
- **Prefixes are tags with teeth.** A prefix renames the enemy ("Giant Wolf"), adds tags read by `StatusAffinity`
  (Undead: poison / bleed immune) and adds its effects as affixes (2026-11-12; before that prefixes were tags only).
- **Counters are rule lines.** Since 2026-11-28 affixes, families and prefixes can carry written `rules`; the
  ground-up set uses them for archetype counters (Opportunist, Mercy Killer, ...).

## How it works

```mermaid
flowchart TD
    SPAWN["room enemy spawned"] --> FAM["region family<br/>at region rank"]
    FAM --> RARE{"Rare or<br/>Lair room?"}
    RARE -->|yes| DUN["+ dungeon affix"]
    RARE -->|no| MAT
    DUN --> MAT["weapon material = dungeon's"]
    MAT --> LEV["static levers: HP x dungeonScale, lifesteal"]
    LEV --> PFX{"prefix roll<br/>12% + 0.2%/lvl"}
    PFX -->|hit| ADDP["prefix name, tags, effects"]
    PFX -->|miss| DONE["enemy ready"]
    ADDP --> DONE
    DONE -->|"final boss"| DEMON["Demonic prefix<br/>MakeDemon"]
```

**Region families** (EnemyAffixes.json `regionFamilies`; the name gets a Roman rank, "Kindled III"):

| Family | Region | Lever | Per rank (I → V) |
|---|---|---|---|
| Rooted | Forest | hp | +5% max HP (+25% at V) |
| Undertow | Water | onhit slow | 10% chance (50% at V) |
| Kindled | Fire | onhit burn | 10% chance (50% at V) |
| Windswept | Air | speed | +4% speed (+20% at V) |

Rank comes from the current region id (`forest` = 1, `fire-3` = 3; `EnemyAffixRuntime.RegionRank`); outside a region
it is `(level − 1) / 20 + 1`. General wanderers (no home region) take the current region's family.

**Dungeon identities** (`dungeons`, 12 rows: theme, region, material, 3 signature templates, Demon title, affix). The
affix goes on Rare enemies, on every enemy in a Lair room, and on the Demon:

| Dungeon | Affix | Lever | Signature kit | Material |
|---|---|---|---|---|
| Den | Bloodscent | 25% Bleed on hit | REND, FRENZY, CRUSH | Bone |
| Labyrinth | Turnabout | 25% disrupt (combo reset) | DISRUPT, HEX, CONCUSS | Shadow |
| Dense Brush | Overgrowth | +8% HP | VENOM, ENSNARE, MEND | Willow |
| Mirror Pond | Leeching | 25% lifesteal | ENSNARE, DRAIN, PIERCE | Silver |
| Spring | Mineral | 25% Acid on hit | ENSNARE, SCORCH, MEND | Crystal |
| Water Temple | Bulwark | starts with 2 Fortify | SUNDER, SHELL, CRUSH | Mithril |
| Ashen Land | Smolder | 25% Weaken on hit | SCORCH, REND, HEX | Obsidian |
| Fire Temple | Zealot | +25% damage below 50% HP | SCORCH, SHELL, SUNDER | Steel |
| Lava Cave | Molten Shell | starts with 2 Harden | SCORCH, DRAIN, SHELL | Iron |
| Desert | Glare | 25% Expose on hit | PIERCE, ENSNARE, DRAIN | Glass |
| Pyramids | Embalmed | 25% Poison on hit (0.25% max HP per tick) | CURSE, VENOM, MEND | Gold |
| Mountains | Thunderhead | 10% Stun on hit | CRUSH, CONCUSS, FRENZY | Bronze |

**Prefixes** (EnemyPrefixes.json). Roll chance `roomRoll.chance` 0.12 + `chancePerLevel` 0.002 × level, capped at
`maxChance` 0.35 (×2 in a Haunted room); then one eligible prefix by `weight`. Eligibility: not `bossOnly`, level ≥
`minLevel`, all `requiresTags` present, no `excludesTags`. An enemy never takes two prefixes.

| Prefix | Weight | Effect |
|---|---|---|
| Undead | 3 | +15% HP; undead tags (poison / bleed immune, Burn ×1.5) |
| Skeleton | 2 | takes −25% from swords / daggers, +30% from maces |
| Ghost | 2 | takes −30% from maces, swords, daggers |
| Giant | 2 | +30% HP, +20% damage, −15% speed |
| Tiny | 2 | −25% HP, +20% speed, evasion 1 (hero needs 1 higher to hit) |
| Feral | 3 | +30% speed below 50% HP |
| Armored | 2 | starts with 3 Fortify |
| Ancient (L35+) | 1 | +10% HP, one more signature action |
| Corrupted (L20+) | 2 | 25% Weaken on hit |
| Blazing | 2 | 30% Burn on hit; burn immune |
| Frozen | 2 | 30% Slow on hit; takes +15% |
| Venomous | 2 | 30% Poison on hit (0.25%); poison immune |
| Hallowed | 1 | +15% HP, starts with 1 Harden |
| Cursed (L10+) | 1 | 25% Expose on hit |
| Demonic | boss only | the final-boss mark |

**The Demon** (`EnemyAffixRuntime.MakeDemon`, `demon` block): the final boss gets the `Demonic` prefix
(`bossPrefix`), its region family at rank + `regionRankBonus` (1), the dungeon affix, the dungeon's material, and two
signature templates up front as "Infernal Rend", "Infernal Frenzy". The merged room actions follow, the pool capped at
`maxActions` (5). The third signature waits: at `phaseAtHealth` (50%) HP the Demon enters its second phase, the held
action joins its sequence and its region affix's chance or value is multiplied by `phaseRegionMultiplier` (2). The
title ("Demon of the Den") stays in data and is not shown.

**How levers resolve**

| Lever | Resolved by | When |
|---|---|---|
| `hp` | `ApplyStaticLevers` (× `dungeonScale[home].health`) | at spawn, rescaled when affixes change |
| `lifesteal` | raises every action's lifesteal % | at spawn |
| `damage` (`belowHealth` gate) | `DamageMultiplier` in `DamageCalculator` | each swing |
| `speed` (`belowHealth` gate) | `AttackTimeMultiplier` in `SpeedCalculator` | each swing |
| `taken` (`weapons` filter) | `DamageTakenMultiplier` in `DamageCalculator` | each hit taken |
| `evasion` | `ActionExecutionFlow.Selection` raises the hero's hit threshold | each hero swing |
| `extraaction` | adds an unused signature template | at spawn |
| `onhit` | `EnemyRules.For` → `ONCONNECT [CHANCE c%] -> APPLY status [n]` | on connect |
| `start` | `EnemyRules.For` → `ONFIGHTSTART -> ADD status n` | fight start |
| `rules` (written) | `EnemyRules.Written` → the enemy's rule book | its events |

## Architecture

| File / class | Role |
|---|---|
| `Code/Data/AffixDataLoader.cs` | Loads EnemyAffixes.json / RoomAffixes.json (`EnemyAffixDef`, `EnemyRegionFamily.AtRank`, `EnemyDungeonIdentity`, `EnemyDemonConfig`); joins an active card set's `heroRules` / `enemyRules` |
| `Code/Data/EnemyPrefixLoader.cs` | Loads EnemyPrefixes.json (card-set rows added; same name replaces) |
| `Code/World/EnemyAffixRuntime.cs` | `ApplyHome`, `ApplyPrefixEffects`, `MakeDemon`, `CheckPhase`, stat-lever readers |
| `Code/World/EnemyPrefixRoller.cs` | `TryApplyRoomPrefix`, `ApplyBossPrefix`, eligibility |
| `Code/Combat/Rules/EnemyRules.cs` | Trigger levers and written lines as enemy / room rules; `EnemyVerbs`, `EnemyPassiveVerbs` |
| `Code/Combat/CombatEffectsSimplified.cs` | Calls `EnemyRules.OnHit`, `CheckPhase`, `OnFightStart` |
| `Code/World/AffixFeatures.cs` | Tool switches (`region`, `dungeon`, `prefix`, `room`, `terrain`, `wander`, `demon`, `kits`) for `DUNGEONSIM --features-off` |
| `Code/Combat/RoomStatusEffects.cs` | HUD rows for affixes and the Demon phase |

Enemy rule books are ordered: affixes in the order received (`RuleBook.EnemyOrder` + i), then the prefix's lines
(+50), then the room's (`RoomOrder`). What enemy lines can hear and do is in
[../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md) and [RULE_WIRING.md](../../RULE_WIRING.md).

**Extension points**

- New prefix: an EnemyPrefixes.json row with `weight`, tag gates, `effects` (levers) and / or `rules`; add a
  StatusAffinities.json row if its tags should change status affinities.
- New dungeon affix: edit the identity's `affix`; a written counter goes in its `rules`.
- Region family strength: `valuePerRank` / `chancePerRank`; `{rank}` in a family's `rules` is the rank.

## Data and knobs

| Data / key | Default | Effect |
|---|---|---|
| EnemyAffixes.json `wander.enemyChance` / `roomChance` | 0.1 / 0.1 | wandering enemies and rooms |
| `regionFamilies[].valuePerRank` / `chancePerRank` | 0.05 HP, 0.04 speed, 0.1 chance | family strength per rank |
| `demon.regionRankBonus` / `maxActions` / `phaseAtHealth` / `phaseRegionMultiplier` | 1 / 5 / 0.5 / 2.0 | Demon build |
| EnemyPrefixes.json `roomRoll` | 0.12 + 0.002/level, max 0.35 | prefix chance |
| `bossPrefix` | `Demonic` | final-boss mark |
| `enemySystem.dungeonScale` | per theme | HP and damage by home dungeon |
| StatusAffinities.json | tag × status rows | immunities and DoT multipliers |
| `CardSets/groundup-2026-11-29/EnemyPrefixes.json` | 30 counter prefixes | two per archetype (Common and Rare, Rare at L15+) |

## Connections

- Reads: [enemies.md](enemies.md) (the spawned enemy and its kit), [dungeons-regions-rooms.md](dungeons-regions-rooms.md)
  (region rank, Lair / Haunted / Garrisoned room affixes).
- Runs on: [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md),
  [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Read by: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
  [../08-ui/combat-display.md](../08-ui/combat-display.md) (purple affix rows, `eafx:N` hovers),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md) (`--features-off`, enemy-env report).

## Loose ends

- CLAUDE.md calls the boss prefix "Demon"; the data and code use `Demonic` (`bossPrefix`), and the design doc's prefix
  table still says "Demon".
- The design doc counts 16 prefixes and says Lair makes enemies "roll as Rare"; the data has 14 rolled prefixes plus
  `Demonic`, and Lair only forces the dungeon affix (`forceDungeonAffix`).
- The design doc gives Ancient +20% HP in one place and +10% in another; the data is +10%.
- No base affix, family or prefix carries `rules` yet; written enemy lines exist only in the ground-up card set.
- Region ids are `forest`, `water`, `lava`, `air`, then `forest-2` ...: the first Fire region's id is `lava`, which
  `RegionRank` reads as rank 1 only because it has no dash.
