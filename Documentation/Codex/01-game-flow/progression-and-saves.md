[Codex](../README.md) › [Game flow](README.md) › Progression and saves

# Progression and saves

What a hero keeps between runs and how it is written to disk. XP comes from rooms, kills, finds and clears; each level
adds attributes, HP (with a full heal) and one class point on the equipped weapon's path, which is both a skill point
and progress toward extra strip slots. The save is one JSON file per hero in `GameData/`; a death turns it into a
tombstone that can never be loaded again.

**Zoom out:** [Game flow](README.md) · **Zoom in:** [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md)
(item load-time migration), [RULE_WIRING.md](../../RULE_WIRING.md) (ONLEVELUP, ONDEATH) · **Related:**
[dungeon-run.md](dungeon-run.md), [state-machine.md](state-machine.md),
[../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md),
[../05-heroes/skill-trees.md](../05-heroes/skill-trees.md),
[../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)

## Design intent

- **A level every one to three dungeons.** The XP bar is built from what an at-level run pays: one run per level at L1,
  rising to two at L5, then one more run per 15 levels (3 at L20).
- **The first clear always levels.** A level-1 hero's first cleared dungeon pays at least the L1→2 bar.
- **Levels heal.** A level-up fills HP to the effective max, mid-run included; it is one of the three full heals
  (with clearing and leaving).
- **The weapon picks the growth.** The weapon worn at level-up decides which attribute gets the primary gain and which
  class earns the point. Classes are where the points went, not a choice made once.
- **Systems arrive on their first event** (Rebuild 0.3, G1.5). Items, combos, statuses, the skill tree and so on unlock
  per hero when they first happen, and screens show nothing before its rung (`SystemUnlocks`).
- **Death is permanent; history is kept.** A lost fight tombstones the save at once (a force-quit on the death screen
  cannot bring the hero back) and adds the fighter to the History log. Clones exist only in dev builds.

## How it works

**XP sources** (all go through `Character.AddXP` → `CharacterFacade.AddXP`). Base XP of a content level L is
`enemyXPBase + L × enemyXPPerLevel` = 25 + 5L (`CharacterProgression.GetBaseXpForContentLevel`).

| Source | When | XP |
|---|---|---|
| Room entry | each room entered (`XPRewardSystem.AwardRoomEntryXP`) | 0.5 × base(dungeon level) |
| Kill | each enemy beaten (`AwardEnemyKillXP`) | `Enemy.XPReward` = base(enemy level) × rarity reward multiplier |
| Search find | a food / potion found after a fight (`AwardItemFoundXP`) | 0.3 × base(item level) |
| Clear | completion (`RewardManager`) | 10 × base(dungeon level); first clear at L1: at least the L1→2 bar + 5 |

**XP bar** (`GetXpRequiredToAdvanceFromLevel`): expected XP of one at-level run × expected runs for that level.

```
run XP(L)  = rooms(L) × 0.5·base + hostileRooms(L) × enemiesPerRoom(L) × base + 10·base + 0.3·base
runs(L)    = 1 + (L−1)/4        for L ≤ 5
           = 2 + (L−5)/15       above
bar(L)     = run XP(L) × runs(L) × anchor × progression.xpScalingFactor
```

`rooms(L)` averages the room-count roll, `hostileRooms` uses `dungeonGeneration.hostileRoomChance` (0.8, at least one
hostile), `enemiesPerRoom` = min(ceil(L/2), `dungeonScaling.enemyCountPerRoom`). `progression.baseXPToLevel2` (0 =
off) rescales the whole curve so the L1→2 bar equals it; `xpScalingFactor` (0 = 1) multiplies it. With bal-v91:

| Level | base XP | one run | runs | bar |
|---|---|---|---|---|
| 1 | 30 | 388 | 1.0 | 388 |
| 5 | 50 | 780 | 2.0 | 1560 |
| 10 | 75 | 1400 | 2.33 | 3267 |
| 15 | 100 | 1870 | 2.67 | 4988 |
| 20 | 125 | 2335 | 3.0 | 7006 |

`CharacterProgression.AddXP` loops: while XP ≥ bar, subtract the bar and raise `Level`. The facade then runs one
`LevelUpManager` reward step per level gained.

**Level-up step** (`LevelUpManager.LevelUpWithInfo`):

```mermaid
flowchart LR
    XP["AddXP"] --> LVL["Level++<br/>(per bar crossed)"]
    LVL --> ST["attributes:<br/>primary +3, others +1"]
    ST --> HP["max HP += curve step<br/>heal to full"]
    HP --> CP["class point on<br/>weapon's path"]
    CP --> ACT["re-add class actions,<br/>invalidate damage cache"]
    ACT --> UNL["RefreshSystemUnlocks"]
    UNL --> EV["ONLEVELUP<br/>(amount = new level)"]
```

| Part | Rule | Knob |
|---|---|---|
| Attributes | the weapon type's primary +3, the other three +1 (Mace STR, Sword AGI, Dagger TEC, Wand INT) | `attributes.playerPrimaryStatPerLevel` 3, `playerSecondaryStatPerLevel` 1 |
| Max HP | step = total(L) − total(L−1), total(L) = (base + perLevel × (L−1)) × curve multiplier at L | `character.playerBaseHealth` 100, `healthPerLevel` 42, `character.healthCurve.bands` |
| Heal | current HP = effective max | — |
| Class point | +1 on the equipped weapon's class (Barbarian, Warrior, Rogue, Wizard); none without a weapon | — |
| Skill points | per class: class points − points spent in that class's tree | [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md) |
| Strip slots | each class adds its tier band index (capped) as extra slots | `classPresentation` tiers ([../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md)) |

`LevelDownWithInfo` reverses a step (Action Lab only). The class HP multiplier was retired 2026-11-30: every class
gains the same HP.

**Save** (`Character.SaveCharacterAsync` → `CharacterFacade` → `CharacterSaveManager` → `CharacterSaveService`):
`CharacterSerializer.Serialize` writes a `CharacterSaveData`: name, level, XP, HP, the four attributes, class points,
skill ranks, combo state, bag, the five worn slots and the charm, strip card names, region, dungeon difficulty anchor,
session statistics, system unlocks, the pending Training Ground flag and `isDead`.

| Saves happen | Where |
|---|---|
| Save & return to main menu (hub key 0), Settings save | `GameLoopInputHandler`, `SettingsMenuHandler.SaveGameAsync` |
| Window close / Exit Game, living hero only | `ApplicationShutdownHelper.RegisterBestEffortCharacterSave` |
| Death (tombstone) | `EnemyEncounterHandler`, again from `DeathScreenHandler` |
| Stable fighter steps, dev clone, cheats panel | `StableManager`, `DeathScreenHandler`, `CheatsPanelHandler` |

**File names.** The character id is `{Name}_{Level}_{8 hex}` (name sanitized for the file system, spaces to `_`), made
once when the hero is registered. Files are `GameData/character_{id}_save.json` and `character_{id}_dead.json`. The
level in the name is the level at creation (1 for every new hero), not the current one. `CharacterFileManager.SaveDirectoryOverride`
moves saves elsewhere (tests).

**Death.** `CharacterSaveService.PersistDeadCharacter` writes the `_dead.json` tombstone (`isDead` true) and deletes the
live `_save.json`. `FighterHistory.RecordDeath` appends the fighter, killer, dungeon and room to
`GameData/fighter_history.json` (GUI runs only; the main menu's History screen reads it). On the death screen a dev
build offers **1** clone (`CharacterCloneService.CloneAfterDeath`: next-generation name "Jr.", "III"..., full HP,
session stats reset, everything else kept, saved live again); any other key returns to the main menu and the hero is
removed from the registry.

**Load** (`Character.LoadCharacterAsync(id)` → `CharacterSaveService.LoadCharacterAsync`): read with a 3 s timeout,
deserialize, refuse a tombstone, then `CharacterSerializer.CreateCharacterFromSaveData`:

| Step | Does |
|---|---|
| Skill ranks | read `LearnedSkillRanks` (or the older `LearnedSkillNodeIds` as rank 1); drop nodes no longer in SkillTrees.json; cap at `MaxRank`; grant tree roots |
| Items | `ItemTypeConverter` rebuilds each item as its real type and runs `ItemSaveMigration.Migrate` (material renames, legacy implicits, base-modifier refresh; see [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md)) |
| Charm | with the charm slot off, a worn charm moves to the bag |
| Cards | rebuild the action pool and strip from current card data (`RebuildCharacterActions`) |
| Unlocks | a save without the record opens every rung its state shows; `RefreshSystemUnlocks` |

The main menu lists live saves as fighter cards (`SavedFighterSummary` reads each file lightly, cached until written).

## Architecture

| File / class | Role |
|---|---|
| `Code/Game/Progression/XPRewardSystem.cs` | room, kill, find, clear XP |
| `Code/Entity/CharacterProgression.cs` | level, XP, bar formula, class points, skill ranks, strip-slot bonus |
| `Code/Entity/LevelUpManager.cs` | level-up step, HP curve step, ONLEVELUP, level-down |
| `Code/Entity/CharacterStats.cs` (`LevelUp`) | per-level attribute gains |
| `Code/Entity/SystemUnlocks.cs` | complexity-ladder rungs per hero |
| `Code/Entity/CharacterFacade.cs` | `AddXP`, `AddXPWithLevelUpInfo`, save calls |
| `Code/Entity/CharacterSaveManager.cs` | static entry to the save service |
| `Code/Entity/Services/CharacterSaveService.cs` | save, async save, tombstone, load, save listing |
| `Code/Entity/Services/CharacterSerializer.cs` | `CharacterSaveData` ↔ `Character`, card rebuild |
| `Code/Entity/Services/CharacterFileManager.cs` | file names, GameData path, override |
| `Code/Entity/Save/CharacterSaveData.cs`, `ItemTypeConverter.cs`, `SavedFighterSummary.cs`, `FighterHistory.cs` | save shape, item typing, roster summaries, History log |
| `Code/Game/CharacterRegistry.cs` | character id generation |
| `Code/Game/DeathScreenHandler.cs`, `CharacterCloneService.cs` | death screen, dev clone |

**Extension points.**

- To persist a new hero field: add it to `CharacterSaveData`, write it in `CharacterSerializer.Serialize`, read it in
  `CreateCharacterFromSaveData` with a default for older saves.
- To change an item on load: a step in `ItemSaveMigration.Migrate` (items section).
- To add a level-up reward: `LevelUpManager.LevelUpWithInfo` before `RefreshSystemUnlocks`, and a field on `LevelUpInfo`
  if the completion screen should show it.
- To add a ladder rung: a `GameSystem` value and the event that unlocks it.

## Data and knobs

| Knob | Default (bal-v91) | Effect |
|---|---|---|
| `progression.enemyXPBase` / `enemyXPPerLevel` | 25 / 5 | base XP per content level |
| `progression.baseXPToLevel2` | 0 (off) | pins the L1→2 bar and scales the curve |
| `progression.xpScalingFactor` | 0 (= 1) | global XP bar multiplier |
| `attributes.playerPrimaryStatPerLevel` / `playerSecondaryStatPerLevel` | 3 / 1 | attribute gains per level |
| `character.playerBaseHealth` / `healthPerLevel` | 100 / 42 | linear HP before the curve |
| `character.healthCurve.bands` | L1-2 1.0, L3 0.9, L4 0.88, ..., L11-15 1.85, L16-20 1.79 | HP multiplier by level band |
| `GameSettings.PlayerHealthMultiplier` | GeneralSettings.json | difficulty slider on a new hero's HP |

## Connections

- Fed by: the run's XP and rewards ([dungeon-run.md](dungeon-run.md)), enemy XP rewards
  ([../07-world/enemies.md](../07-world/enemies.md)).
- Feeds: attributes and class points ([../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md)),
  skill points ([../05-heroes/skill-trees.md](../05-heroes/skill-trees.md)), strip slots
  ([../02-combat/combo-strip.md](../02-combat/combo-strip.md)), ONLEVELUP / ONDEATH rules
  ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- Saves: items ([../06-items/equipment-and-inventory.md](../06-items/equipment-and-inventory.md)), the card strip
  ([../04-cards/card-data-model.md](../04-cards/card-data-model.md)).

## Loose ends

- CLAUDE.md names saves `character_{FirstName}_{LastName}_{Level}_{shortHash}_save.json`; the `{Level}` part is the
  level when the id was made (1), so every file reads `_1_` whatever the hero's level.
- `GameData/` holds about 1,000 `_dead.json` tombstones from play and test runs; nothing prunes them.
- [RULE_WIRING.md](../../RULE_WIRING.md) says ONLEVELUP "happens after a dungeon's rewards"; room-entry and kill XP are
  awarded on the spot, so it also fires mid-run.
- `XPRewardSystem.AwardDungeonCompletionXP` is only reached from the dead `RewardManager.AwardLootAndXPAsync` path
  (and tests); it prints "Level up!" whenever the hero is above level 1, gained or not.
- A level-up with no weapon worn gets both the Mace gains (`Stats.LevelUp(... ?? Mace)`) and `LevelUpNoWeapon` (+2 to
  all four), and no class point.
- `experienceSystem.*` and `xpRewards.*` are present in the balance patch but all zero / empty; nothing in the XP path
  reads them.
- `progression.enemyGoldBase` / `enemyGoldPerLevel` set `Enemy.GoldReward`, but nothing spends gold.
