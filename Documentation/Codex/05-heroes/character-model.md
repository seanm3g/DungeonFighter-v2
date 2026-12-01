[Codex](../README.md) › [Heroes](README.md) › Character model

# Character model

Every combat participant is an `Actor`. The hero is a `Character`, which builds itself from small components (stats,
effects, equipment, progression, actions, health, combat math) behind one facade. Enemies are `Character`s too, so
damage, statuses, rules and the strip read one model for both sides; an enemy adds its spawn data on top.

**Zoom out:** [Heroes](README.md) · **Zoom in:** [CLAUDE.md](../../../CLAUDE.md) (Entity Hierarchy) · **Related:**
[attributes-and-classes.md](attributes-and-classes.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md),
[../07-world/enemies.md](../07-world/enemies.md), [../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md)

## Design intent

- One body model for hero and enemy: a status, a rule or a damage formula written for one side works on the other.
- The hero grows in three ways only: levels (attributes, HP, a class point), gear, and skill nodes bought with class
  points. Nothing grows from hidden class multipliers (retired 2026-11-30).
- Level-up heals to full; there is no post-fight heal (full heal on level, dungeon clear or leaving).
- Gear is locked inside a dungeon (Rebuild 2.3, D5.8): equip and unequip refuse while a run is in progress.

## How it works

```mermaid
flowchart TD
    A["Actor (abstract)<br/>ActionPool, every status field"] --> C["Character : Actor"]
    C --> E["Enemy : Character<br/>prefix, affixes, archetype, rewards"]
    C --> F["CharacterFacade<br/>public API"]
    F --> S["CharacterStats"]
    F --> EF["CharacterEffects"]
    F --> EQ["CharacterEquipment"]
    F --> P["CharacterProgression"]
    F --> AC["CharacterActions"]
    C --> H["CharacterHealthManager"]
    C --> CC["CharacterCombatCalculator"]
    C --> EM["EquipmentManager"]
    C --> LU["LevelUpManager"]
    C --> SS["SessionStatistics"]
```

**Actor.** Holds the weighted `ActionPool` (`SelectAction()` picks by weight) and every status as a plain field: DoT
intensities (poison as % max HP, burn / acid / bleed with pending-from-hit queues and `DotPotency`), stun, weaken,
roll penalty, harden, fortify, focus, expose, the tempo statuses, mark and the rest. `UpdateTempEffects(actionLength)`
decays them. Status semantics live in [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).

**Character.** Adds the components below, the per-run buffs (`DungeonSearchBuffs`, `FightCadenceBuffs`,
`DungeonCadenceBuffs`), the current region, and a few combat flags (`StandingBlockPercent`, `ReplacedStripSlot`). The
`ActionLab*` fields are sandbox overrides.

**Enemy.** Adds gold / XP rewards, `Archetype` and `AttackProfile`, `Identity` (identity-mode combat shape), rarity,
tags, a spawn `Prefix` with `PrefixTags`, and its `Affixes`. Lab enemies with `UsesDirectCombatStats()` read their
damage straight from STR. Enemy pages: [../07-world/enemies.md](../07-world/enemies.md).

**Level-up** (`LevelUpManager.LevelUpWithInfo`), in order:

1. `CharacterProgression.AddXP` raises the level (the bar is dungeon-paced: about 1 at-level run at L1, 2 at L5, 3 at
   L20, 4 at L35; `GetXpRequiredToAdvanceFromLevel`).
2. Attributes grow by the equipped weapon type: +3 primary, +1 to the other three (`attributes.playerPrimaryStatPerLevel`
   3, `playerSecondaryStatPerLevel` 1); no weapon: +2 each.
3. Max HP grows by one step of the health curve (below), then current HP = effective max (a full heal).
4. One class point on the equipped weapon's path (`AwardClassPoint`); a new class tier adds a strip slot.
5. Class actions refresh, the damage cache clears, system unlocks refresh, and the hero's `ONLEVELUP` rules fire with
   the new level as the amount.

`LevelDownWithInfo` reverses one level (Action Lab).

**Hero HP.** `T(L) = (playerBaseHealth + healthPerLevel × (L − 1)) × healthCurve(L)`; each level adds
`max(1, round(T(L)) − round(T(L−1)))` (`LevelUpManager.GetHealthIncreaseForLevelStep`). Active patch (bal-v91, from
bal-v77): base 100, +42 per level, curve bands per level to L10 then per 5 levels (L11–15 ×1.85, L16–20 ×1.79,
L21–25 ×3.60, ...). That gives about 100 HP at L1, 464 at L10, 963 at L11 and 1611 at L20. The curve exists to keep
hero HP on the enemy HP growth (hero / enemy HP parity, 2026-11-07).

## Architecture

| File / class | Role |
|---|---|
| `Code/Entity/Actor.cs` | abstract base: action pool, all status fields, DoT ticks, temp-effect decay |
| `Code/Entity/Character.cs` | composition root; delegating properties (`CurrentHealth`, `MaxHealth`, ...); `IComboMemory` |
| `Code/Entity/CharacterFacade.cs` | public API: effective attributes (gear + buffs + skill + set bonus), primary attribute, damage multipliers, combo add/remove, XP |
| `Code/Entity/CharacterStats.cs` | base STR / AGI / TEC / INT, temp bonuses, per-level growth by weapon type |
| `Code/Entity/CharacterEffects.cs`, `CharacterEffectsState.cs` | combo step, shields, rerolls, pending action bonuses, cadence grants |
| `Code/Entity/CharacterEquipment.cs`, `EquipmentSlotManager.cs`, `EquipmentBonusCalculator.cs` | slots (Head, Body, Legs, Feet, Weapon, Charm), bag, gear stat sums |
| `Code/Entity/CharacterProgression.cs` | level, XP, class points per path, learned skill ranks, class tier slot bonus |
| `Code/Entity/CharacterActions.cs` (+ `Managers/`) | action pool and combo sequence: class, gear, default, environment actions |
| `Code/Entity/CharacterHealthManager.cs` | current / max HP, flat armor DR, damage, heal, pack enemies' shared HP |
| `Code/Entity/CharacterCombatCalculator.cs` | AMP from INT, attack speed, total damage, armor, magic find |
| `Code/Entity/EquipmentManager.cs` | `TryEquipItem` / `UnequipItem` and the action-pool rebuild after a gear change |
| `Code/Entity/LevelUpManager.cs` | level up / down, HP step, class point, `ONLEVELUP` |
| `Code/Entity/SessionStatistics.cs` | per-run counters (kills, damage dealt / taken, items equipped, levels) |
| `Code/Entity/Enemy.cs`, `EnemyBuilder.cs`, `EnemyData.cs` | enemy model and construction |
| `Code/Entity/Services/CharacterSaveService.cs`, `CharacterSerializer.cs` | JSON save / load in `GameData/` |

**Effective attributes.** `CharacterFacade.ExtraAttributeBonus` adds, per attribute: gear (`GetEquipmentStatBonus`),
room-search potions, fight and dungeon cadence grants, standing skill rules (`SkillEffectRouter.GetSkillAttributeBonus`
= passive `WHILE -> STR n` rules) and material set per-piece attributes. Every reader goes through
`GetEffectiveStrength()` and its siblings.

**Saves.** `Character.SaveCharacter()` → `CharacterFacade` → `CharacterSaveService` → `character_{First}_{Last}_{Level}_{hash}_save.json`.
On load (`CharacterSerializer`) a learned node no longer in the trees is dropped (its points come back), ranks above a
node's `maxRank` are clamped, and free roots are re-granted. Items migrate in `ItemTypeConverter`
([../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)).

**Extension points.**
- A new status: add its field on `Actor`, then follow [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md) (`Stores`).
- A new per-hero bonus source for an attribute: add it in `CharacterFacade.ExtraAttributeBonus`, nowhere else.
- Never reach past `Character` into a component from outside `Code/Entity/`; go through the facade.

## Data and knobs

| Key | Default (active patch) | Effect |
|---|---|---|
| `character.playerBaseHealth` | 100 | L1 max HP |
| `character.healthPerLevel` | 42 | linear HP step before the curve |
| `character.healthCurve` | bands to L100 | HP multiplier per level |
| `attributes.playerBaseAttributes` | 10 / 10 / 10 / 10 | starting STR / AGI / TEC / INT |
| `attributes.playerPrimaryStatPerLevel` / `playerSecondaryStatPerLevel` | 3 / 1 | growth on level-up |
| `progression.baseXPToLevel2`, `xpScalingFactor` | patch | XP bar scale |

## Connections

- Reads: equipment ([../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)), skill ranks
  ([skill-trees.md](skill-trees.md)), config ([../09-data-and-config/configuration-and-patches.md](../09-data-and-config/configuration-and-patches.md)).
- Read by: the swing pipeline ([../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md)), damage
  ([../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md)), the rule book
  ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)), the HUD ([../08-ui/combat-display.md](../08-ui/combat-display.md)).

## Loose ends

- The `Character` constructor sets max HP linearly (`base + (level − 1) × perLevel`) without the health curve, and
  falls back to 60 HP / +3 per level when config is zero; a hero built straight at level > 1 (tools) matches the curve
  only if `PlayerTuningApplier` (which sums `GetHealthIncreaseForLevelStep`) runs on it afterwards. `CharacterStats` falls back to base attributes 3 while
  `AttributesConfig.EnsureValidPlayerBaseStatDefaults` uses 10.
- `CharacterStats.GetStatIncreaseMessage` hard-codes "+3 / +1" instead of reading the two growth knobs.
- `CharacterConfig.HealthCurve`'s comment still multiplies the step by a class factor; the class HP multiplier is
  retired and `GetLinearHealthIncreasePerLevel` ignores it.
