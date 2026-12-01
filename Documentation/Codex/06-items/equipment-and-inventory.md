[Codex](../README.md) › [Items](README.md) › Equipment and inventory

# Equipment and inventory

How an item lives after it exists: the `Item` model and its saved shape, the five equipment slots, what equipping
changes on the hero, attribute requirements, the bag and trade-up, the starter kit, how a saved item is brought up to
the current rules, and the end-of-dungeon loot reveal.

**Zoom out:** [Items](README.md) · **Zoom in:** [ITEM_GENERATION_WIRING.md](../../ITEM_GENERATION_WIRING.md) (§5 After
the drop) · **Related:** [item-generation.md](item-generation.md), [../05-heroes/character-model.md](../05-heroes/character-model.md),
[../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md), [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)

## Design intent

- **No input inside a dungeon**: gear is locked once a run starts (Rebuild 2.3, D5.8); equip, unequip and auto-equip
  refuse with "Your gear is locked inside a dungeon". The loot moment is at the end of the dungeon.
- **Swapping never destroys**: the replaced piece goes back to the bag.
- **Requirements gate, not class**: any class can wear anything whose attribute gates it meets.
- **A new hero starts with a full kit**: a class weapon with its starter card and four Leather armor pieces (Lucky).
- **Saves follow the rules**: a loaded item is migrated to the current base modifier and Common rules, so old saves
  never carry retired mechanics.

## How it works

### The item

| Group | Fields (`Code/Items/Item.cs`) |
|---|---|
| Identity | `Name`, `Type` (Head, Chest, Legs, Feet, Weapon, Consumable, Charm), `BaseName`, `ItemClass`, `Tier`, `Level` (item level), `Rarity`, `DropRarity`, `RollUps` |
| Base | `BaseStrength`..`BaseIntelligence`, `BaseHit` / `BaseCombo` / `BaseCrit`, `ExtraActionSlots`, `CatalogAttackSpeed`, `DefenseRolled`; weapons: `WeaponType`, damage, attack speed; armor: `Armor` |
| Rules | `Material`, `ImplicitRule` (the base modifier), `Modifications` (prefix lines, material and Quality rows), `StatBonuses` (suffix lines), each with `ModLine` (pool, family, tier, keyword, rolled up, suffix kind) |
| Cards | `GearAction`, `ActionBonuses`, `MinGeneratedActionBonuses` |
| Gates and flags | `AttributeRequirements`, `CatalogAttributeRequirements`, `Tags` (`starter`, material, class, animal), `ExcludeFromTradeUp` |
| Consumables | `RoomSearchConsumableKind`, `ConsumableHealAmount`, `ConsumablePotionPotency` |

Saves use a `$itemType` discriminator (`head`, `chest`, `legs`, `feet`, `weapon`, `charm`) so subtype fields survive.

### Slots and equipping

Slots: `weapon`, `head`, `body` (chest), `legs`, `feet`, plus `charm` (off: `lootSystem.charmsEnabled` false;
`TryEquipItem` refuses with "Charms are off for now").

```mermaid
flowchart TD
    A["TryEquipItem(item, slot)"] --> B{"charm and charms off?"}
    B -->|yes| X["refuse"]
    B -->|no| C{"requirements met?<br/>GetEquipBlockedReason"}
    C -->|no| X2["refuse: Requires X n (you have m)"]
    C -->|yes| D["slot swap → replaced item"]
    D --> E["HP: + the added max HP,<br/>or same % of a lower max"]
    E --> F["actions: drop old piece's cards,<br/>re-add class cards, add new piece's cards"]
    F --> G["restore strip by card names,<br/>trim to strip max, default strip if empty"]
    G --> H["convert + animal cards sync,<br/>roll bonuses, reroll charges"]
    H --> I["damage cache cleared;<br/>rule book rebuilds on next read"]
```

Inventory screen (`InventoryItemActionHandler.ConfirmEquipItem`): the new piece leaves the bag, the replaced piece goes
in; a note lists strip cards the change pruned. `AutoEquipEmptySlots` fills empty slots from the bag in order.

What a worn piece does (details on the linked pages): its base modifier and rule lines join the rule book in slot
order Weapon → Feet ([../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md)); `ONMATERIAL` binds to
its material ([materials-and-sets.md](materials-and-sets.md)); it counts toward its set; stat lines add through
`EquipmentBonusCalculator` (suffix lines are a percent of a reference total, packs × 2); its cards join the pool; its
extra slots lengthen the strip; DROP / LOOTLEVEL / FIND lines change the next drops.

### Attribute requirements

`AttributeRequirements` maps a key to a minimum. Keys: `strength`, `agility`, `technique`, `intelligence`, the dynamic
`primary` / `secondary` / `neglected` / `weakness` (resolved per hero), and hybrid attributes (`body`, `finesse`, ...).
They are recomputed from the base row plus every line (`RecomputeAttributeRequirementsIncludingModifications`); each
set material adds a 10 in its attribute. Starter gear has its requirements cleared (`ClearStarterEquipRequirements`).

### Bag and trade-up

The bag is `CharacterEquipment`'s inventory list. Trade-up (`InventoryTradeUpHandler`): 5 items of one rarity
(non-consumable, not locked with `ExcludeFromTradeUp`) become 1 item of the next rarity (Common → ... → Mythic) at
their average tier and item level, a weapon if 3+ of the 5 are weapons, rolled by `LootGenerator.GenerateTradeUp`
with no roll-ups. The screen shows a preview item, then confirms.

### Starter gear

```mermaid
flowchart LR
    W["Weapons.json rows tagged starter<br/>Log Mace · Branch Sword · Twig Dagger · Stick Wand"] --> M["weapon menu<br/>one per type, class order"]
    M --> SW["catalog weapon + base modifier<br/>+ family's Common material"]
    A["Armor.json rows tagged starter<br/>Helmet · Armor · Pants · Boots"] --> SA["first per slot + base modifier<br/>stamped Leather"]
    SW --> H["new hero"]
    SA --> H
```

`StarterCatalogItems` builds both from catalog rows (not rolled). `StartingGear.json` (empty `armor` list) is the
fallback when no armor row is tagged `starter`. Random bonus armor at creation only with
`FirstSixtySeconds.RandomStartingArmor`. Starters keep their card even as Commons.

### Loading a saved item

`ItemTypeConverter` runs, per item: `ItemSaveMigration.Migrate` (legacy material names remapped; an old implicit
trigger becomes its base's modifier; a modifier whose rule shape, numbers ignored, differs from the catalog's re-rolls,
seeded by item name + base; a piece with no modifier gets its base's), then `CommonItemRules.MakePlain`. A base no
longer in the catalog rolls a fallback from `BaseModifiers.json`. Old `triggerBundles` / `equipEffects` are ignored.

### Loot reveal and consumables

At dungeon end `LootRevealBuilder` orders the drops Commons first (revealed fast, as a batch), the best last. Each
entry has staged beats (the drop, what it is, the comparison, its card, its modifier, its rule), a verdict (Upgrade,
Sidegrade, Worse, NewSlot) and a pre-marked choice: Equip for an upgrade or empty slot, else Keep (Salvage is off,
`LootRevealSession.SalvageEnabled` false).

Consumables are room-search food and potions (`Consumables.json`, `RoomSearchConsumableGenerator`); they apply when
found and cannot be equipped ([../07-world/environment-and-travel.md](../07-world/environment-and-travel.md)).

## Architecture

| File / class | Role |
|---|---|
| `Code/Items/Item.cs` | `Item` and subclasses, `Modification`, `StatBonus`, `ItemModLineInfo`, requirement helpers |
| `Code/Items/AttributeRequirement.cs` | `AttributeRequirements` dictionary |
| `Code/Entity/EquipmentManager.cs` | `TryEquipItem` / `UnequipItem`, action-pool rebuild |
| `Code/Entity/CharacterEquipment.cs`, `EquipmentSlotManager.cs`, `EquipmentBonusCalculator.cs` | slots, bag, gear stat sums |
| `Code/Game/Handlers/Inventory/` | inventory screen: equip / unequip / discard, comparison, trade-up, combo editing |
| `Code/Game/LootReveal/LootReveal.cs` | end-of-dungeon reveal |
| `Code/Data/StarterCatalogItems.cs`, `Code/Game/GameInitializer.cs` | starter kit |
| `Code/Data/ItemSaveMigration.cs`, `Code/Entity/Save/ItemTypeConverter.cs` | load-time migration |
| `Code/Items/InventoryManager.cs`, `Code/Items/Inventory/InventoryOperations.cs` | legacy console inventory (tests only) |

To add a slot-level behaviour on equip, add it to `EquipmentManager.TryEquipItem` / `UnequipItem` (both paths) and
let the rule book pick up rule changes itself; never mutate catalog `Action` instances.

## Data and knobs

`lootSystem.charmsEnabled` (false), `lootSystem.itemGeneration.commonsArePlain` (true), `GameData/StartingGear.json`,
starter tags in `Weapons.json` / `Armor.json`, `GameData/Consumables.json`, `GameData/Charms.json` (unused while charms
are off).

## Connections

- Reads: the roller ([item-generation.md](item-generation.md)), lines and modifiers ([base-modifiers-and-lines.md](base-modifiers-and-lines.md)).
- Read by: the hero's stats and strip ([../05-heroes/character-model.md](../05-heroes/character-model.md),
  [../02-combat/combo-strip.md](../02-combat/combo-strip.md)), the rule book, the inventory and reveal screens
  ([../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)), saves ([../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md)).

## Loose ends

- `InventoryManager` / `InventoryOperations` are a console-era path (`Console.ReadLine`) only tests construct; its
  `EquipItem` **destroys** the replaced item, unlike the real screen, which returns it to the bag.
- `StarterCatalogItems.LoadStarterArmorItems` and `GameInitializer` comments say the kit is Helmet + Armor + Boots;
  the catalog has four starter armor rows (Pants too).
- `StartingGearData`'s weapon list is marked unused; `StartingGear.json` holds only an empty `armor` array.
- `Item.ImplicitRule`'s comment still describes a passive `WHILE IF ACTION Cleave -> DAMAGE 12%` example; every
  catalog modifier is an `ONMATERIAL` trigger now.
