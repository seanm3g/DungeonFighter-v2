[Codex](../README.md) › [Items](README.md) › Equipment and inventory

# Equipment and inventory

How an item lives after it exists: the item record, the five equipment slots, what equipping changes on the hero,
attribute requirements, the bag and trade-up, the starter kit, how a saved item is brought up to the current rules,
the end-of-dungeon loot reveal, and room-search consumables.

**Zoom out:** [Items](README.md) · **Related:** [item-generation.md](item-generation.md),
[../05-heroes/character-model.md](../05-heroes/character-model.md), [../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md),
[../08-ui/screens-and-input.md](../08-ui/screens-and-input.md)

## Design intent

- **No input inside a dungeon**: gear is locked once a run starts. Equip, unequip and auto-equip refuse with "Your gear
  is locked inside a dungeon. Change it after you leave." The loot moment is at the end of the dungeon.
- **Swapping never destroys**: the replaced piece goes back to the bag.
- **Requirements gate, not class**: any class wears anything whose attribute gates it meets.
- **A new hero starts with a full kit**: a class weapon with its plain hit (BRUTE SWING,
  LONG CUT, GUT STAB, ARCANE BLAST) and four Leather armor pieces; the class starter card comes with the first found
  item that carries a card.
- **Saves follow the rules**: a loaded item is brought up to the current base modifier and Common rules.

## How it works

### The item record

| Group | Fields |
|---|---|
| Identity | name, type (head, chest, legs, feet, weapon, consumable, charm), base name, item class, tier, item level, rarity, drop rarity, roll-ups |
| Base | base STR / AGI / TEC / INT, base hit / combo / crit, extra strip slots, catalog attack speed; weapon: weapon type, damage, attack speed; armor: defense |
| Rules | material, base modifier, prefix lines (incl. material and Quality rows), suffix lines; each rolled line keeps pool, family, tier, prefix / suffix, keyword, rolled-up flag, suffix kind |
| Cards | gear card, rolled cards, minimum card count |
| Gates and flags | attribute requirements, catalog requirements, tags (`starter`, material, class, animal), trade-up lock |
| Consumables | food or potion kind, heal amount, potion potency |

Saved items carry their type so slot-specific fields survive.

### Slots and equipping

Slots: weapon, head, body (chest), legs, feet. A charm slot exists but charms are switched off
(`lootSystem.charmsEnabled` false): equipping a charm is refused with "Charms are off for now."

```mermaid
flowchart TD
    A["equip item in slot"] --> L{"inside a dungeon?"}
    L -->|yes| X0["refused: gear locked"]
    L -->|no| B{"charm?"}
    B -->|yes| X["refused: charms off"]
    B -->|no| C{"requirements met?"}
    C -->|no| X2["refused: Requires X n (you have m)"]
    C -->|yes| D["swap; old piece → bag"]
    D --> E["HP: + any added max HP,<br/>or same % of a lower max"]
    E --> F["card pool: drop old piece's cards,<br/>re-add class cards, add new piece's cards"]
    F --> G["strip restored by card names,<br/>trimmed to strip length,<br/>default strip if empty"]
    G --> H["set counts, convert and animal cards,<br/>roll bonuses, reroll charges"]
    H --> I["rule book rebuilds on next read"]
```

The equip message lists strip cards the change pruned. Auto-equip fills only empty slots from the bag, in bag order,
with the same requirement gate.

What a worn piece does: its base modifier and rule lines join the rule book in slot order Weapon → Feet; `ONMATERIAL`
binds to its material's event; it counts toward its material set; stat lines add to effective attributes (suffix lines
as a percent of a reference total, animal packs × 2); its cards join the pool; extra-slot lines lengthen the strip;
DROP / LOOTLEVEL / FIND lines change the next drops.

### Attribute requirements

A requirement maps a key to a minimum: `strength`, `agility`, `technique`, `intelligence`, the per-hero categories
`primary`, `secondary`, `neglected`, `weakness`, or a hybrid attribute (`body`, `prowess`, `will`, `finesse`, `wits`,
`mind`). They are recomputed from the base plus every line; each of the twelve set materials adds 10 in its attribute.
The check uses effective attributes; the first unmet key is reported. Starter gear has no requirements.

### Bag and trade-up

The bag has no size limit. Items can be discarded or locked against trade-up. **Trade-up**: 5 items of one rarity
(not consumables, not locked) become 1 item of the next rarity (Common → Uncommon → Rare → Epic → Legendary → Mythic) at
their average tier and item level, a weapon if 3 or more of the 5 are weapons. It is rolled with those pins and no
roll-ups ([item-generation.md](item-generation.md)). The screen shows a preview item first, then asks to confirm.

### Starter kit

```mermaid
flowchart LR
    W["Weapons rows tagged starter:<br/>Log Mace · Branch Sword · Twig Dagger · Stick Wand"] --> M["weapon menu:<br/>one per type, class order"]
    M --> SW["weapon + base modifier<br/>+ family's first material"]
    A["Armor rows tagged starter:<br/>Helmet · Armor · Pants · Boots"] --> SA["first per slot + base modifier,<br/>Leather"]
    SW --> H["new hero"]
    SA --> H
```

| Starter | Base modifier |
|---|---|
| Log (Mace) | `ONMATERIAL EVERY 2 -> ADD haste 1` |
| Branch (Sword) | `ONMATERIAL EVERY 2 -> APPLY stagger 1` |
| Twig (Dagger) | `ONMATERIAL EVERY 2 -> ADD haste 1` |
| Stick (Wand) | `ONMATERIAL EVERY 2 -> ADD focus 1` |
| Helmet | `ONMATERIAL EVERY 2 -> APPLY burn 1` |
| Armor | `ONMATERIAL EVERY 3 IF ROGUE>=1 -> APPLY acid 1` |
| Pants | `ONMATERIAL EVERY 2 -> APPLY bleed 1` |
| Boots | `ONMATERIAL EVERY 2 -> ADD haste 1` |

Starters are built from their catalog rows, not rolled. Starter weapons wear Bone / Bronze / Glass / Willow, so their
modifier fires on that material's event. Starter armor is Leather, which has no material event, so its modifiers fire
on every connect; four Leather pieces form the Lucky set (4 rolls per fight). Starters keep their card even as
Commons. No random bonus armor is added at creation. StartingGear is only a fallback when no armor row is tagged
`starter` (its armor list is empty).

With `leatherLuckAffix` on (draft patch), all 5 starting pieces, the weapon included, are Leather with Luck 1: 5 re-rolls
of failed rolls per fight, and no set. See [materials-and-sets.md](materials-and-sets.md).

### Loading a saved item

For each item, in order:

1. Legacy material names are normalized (Damascus → Iron, MITHIRL → Mithril, upper case → title case).
2. An old built-in trigger becomes its base's current modifier.
3. If the base modifier's rule shape (numbers ignored) differs from the base's current template, or the piece has
   none, it re-rolls from the template, seeded by item name + base, so the result is stable across loads.
4. A base no longer in the catalog gets a fallback modifier from BaseModifiers.
5. A Common is made plain again ([base-modifiers-and-lines.md](base-modifiers-and-lines.md#how-it-works)).

Old saved trigger bundles and equip effects are ignored.

### Loot reveal

At the end of a dungeon the drops reveal in order: Commons first (fast, as one batch), then by rarity, the best last.
Each entry shows staged beats (the drop, what it is, how it compares with what is worn, its card, its modifier, its
rule), a verdict (Upgrade, Sidegrade, Worse, NewSlot) and a pre-marked choice: Equip for an upgrade or an empty slot,
else Keep. Salvage is switched off. Agents (and the reveal in the log) step through the entries with Continue.

In the windowed game the reveal is a timed popup over the completion screen that waits on no input while it plays; a
click or key only ends the current step early. Per item it plays: anticipation beats (Rare and up: rank − 1 beats), the drop
callout ("A COMMON DROPS" up to "A MYTHIC DROPS!!", with the pickup sound from Uncommon up), its parts one at a time
(slot, material, tier, then the comparison, card, modifier and rule beats), a "forging" build, the item, its verdict,
and a hold. Rarer items hold every step longer (rank r: Common 0 … Mythic 5):

| Step | Common | Uncommon and up |
|---|---|---|
| Anticipation beat | — | 420 + 60 r ms (Rare and up) |
| Drop callout | 380 ms | 520 + 120 r ms |
| Each part | 200 ms | 340 + 60 r ms |
| Build | 320 ms | 600 + 380 r ms |
| Item reveal | 320 ms | 560 + 140 r ms |
| Verdict | 280 ms | 480 ms |
| Hold | 650 ms | 800 + 280 r ms |

The popup opens in 180 ms. After the last item's hold it stays up on that item, and the hint row becomes a CONTINUE
button (clicks and keys no longer skip anything). Continue (the button, 1 or Enter) keeps every item in the bag (none
is auto-equipped), closes the popup at once and goes straight to the hub.

### Consumables

Room search finds food and potions (Consumables data set). They apply when found: food heals, potions give a dungeon
buff (an attribute or threshold). They cannot be equipped
([../07-world/environment-and-travel.md](../07-world/environment-and-travel.md)).

## System flow

```mermaid
flowchart LR
    ROLL["item roll"] --> REVEAL["loot reveal"]
    REVEAL -->|"Equip / Keep"| BAG[("bag (saved)")]
    BAG -->|"equip, outside dungeons"| EQ[("equipment (saved)")]
    EQ -->|"replaced piece"| BAG
    EQ --> RB["rule book"]
    EQ --> SETS["set counts"]
    EQ --> POOL["card pool, strip"]
    EQ --> ATTR["effective attributes, max HP"]
    BAG -->|"5 of a rarity"| TU["trade-up"] --> ROLL
    SAVE[("hero save")] -->|"normalize, refresh modifier,<br/>Common rules"| BAG
    SAVE --> EQ
```

- **Owns**: the equipment slots and the bag (saved); per item, everything in the record.
- **Reads**: effective attributes (requirements), whether a dungeon run is in progress, the catalogs (load-time
  refresh).
- **Writes**: on every gear change, the card pool and strip, current HP, set counts, reroll charges; the rule book
  rebuilds on its next read.
- **Events**: none raised on equip; worn lines hear combat events.
- **Order on equip**: lock check → charm check → requirement check → swap → HP → cards → strip → sets and converts →
  rules.

## Data and knobs

| Knob / data | Value |
|---|---|
| `lootSystem.charmsEnabled` | false |
| `lootSystem.itemGeneration.commonsArePlain` | true |
| Trade-up size | 5 items → 1, weapon when 3+ are weapons (fixed) |
| Weapons / Armor `tags: starter` | Log, Branch, Twig, Stick; Helmet, Armor, Pants, Boots |
| StartingGear | `armor: []` |
| Consumables | food and potion rows |

## Connections

- Reads: [item-generation.md](item-generation.md), [base-modifiers-and-lines.md](base-modifiers-and-lines.md),
  [materials-and-sets.md](materials-and-sets.md), [../05-heroes/attributes-and-classes.md](../05-heroes/attributes-and-classes.md).
- Read by: [../05-heroes/character-model.md](../05-heroes/character-model.md), [../02-combat/combo-strip.md](../02-combat/combo-strip.md),
  [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md), [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md),
  [../01-game-flow/progression-and-saves.md](../01-game-flow/progression-and-saves.md), [../01-game-flow/dungeon-run.md](../01-game-flow/dungeon-run.md).
