[Codex](../README.md) › [Rules](README.md) › Owners and the rule book

# Owners and the rule book

Every rule belongs to an owner: a card, a worn item, a material set, a skill node, an enemy, a room or a dungeon. The
owner decides where the line is written, what it can hear and do, when it is active, and where it sits in resolution
order. The hero's active rules are gathered into one cached, ordered list, the rule book (`RuleBook.For(hero)`); every
reader of rules (triggered dispatch, passives, aliases, exemptions, tag aliases) goes through it, so "what does this hero
have" has one answer.

**Zoom out:** [Rules](README.md) · **Zoom in:** [RULE_WIRING.md §1, §8](../../RULE_WIRING.md) · **Related:** [rule-anatomy.md](rule-anatomy.md), [events-and-resolution.md](events-and-resolution.md), [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md), [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md), [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md)

## Design intent

- **Each owner has a job.** Cards are the moment-to-moment verbs (they fire on their own swing). Items and base
  modifiers are the loot chase that changes how a build plays. Skill nodes scale an archetype. Material gives gear its
  heartbeat event. Enemies and rooms are the counters. Dungeons set a theme for a whole run.
- **Order is fixed, never learn order.** Gains first, then owner order, then written order (design D6.12, 2026-11-18).
  Two heroes with the same gear and nodes resolve the same way regardless of when they learned or equipped things.
- **The card that is swinging comes first** among its peers: the item that granted the swing's card resolves before the
  other items (D6.12).
- **Materials are triggers** (2026-11-29). A line written `ONMATERIAL -> ...` fires on the piece's material event: Bone
  on taking a hit, Glass on a crit, Willow on a combo. A skill node's ONMATERIAL is its branch's material. No material
  reads as ONCONNECT. The material currencies (RAGE, GRAZE, ...) are off (`combat.materialCurrencies`, default false).
- **Owners can silence and rewrite each other** (2026-11-28 / 11-29): MUTE drops another owner's lines from its book;
  REWRITE / SHUFFLE change parts of its lines for the fight or dungeon.

## How it works

### Owners

| Owner (`RuleOwnerKind`) | Written in | Active when | Hears |
|---|---|---|---|
| Action (card) | `rules` on the card | during its own swing; ONMISS / ONCRITICALMISS when you miss while it is up | its swing's events, ONEACHHIT, and hub events raised during its swing; never ONTAKEHIT, ONTURN, ONFIGHTSTART and the other off-swing events (`RuleCapabilities.CardUnreachableEvents`) |
| Item | item RULE lines (`crossWire`), base modifier (`modifier`), affix templates (TUNE, STORECOND, OPENER, ...) | while worn | every event |
| Set | generated earn rule `<material event> -> ADD <currency>` | only while currencies are on; 2-piece gate checked on fire | combat events |
| Skill | `crossWire` on a learned node; coded rules (`SkillRules`) | while learned (rank > 0, temporary RANK counts) | every event |
| Enemy | `rules` on its affixes and region family (EnemyAffixes.json) and on its prefix (EnemyPrefixes.json) | the enemy's fight | its own swing events, being hit, hub and state events, its own ONTURN, the hero acting (ONENEMYACT); not room or dungeon flow |
| Room | `enemyRules` on a room affix (lines every enemy in the room carries); `heroRules` (lines the hero carries) | while in that room | as an enemy (`enemyRules`) or as the hero (`heroRules`) |
| Dungeon | `heroRules` on a dungeon identity (EnemyAffixes.json `dungeons`) | while in that dungeon | hero events |

What each owner may *do* is `RuleCapabilities.VerbAllowed`: cards cannot use the gear-only passives (TAGAS, RANK,
SETCOUNT, EXEMPT, DROP, MINTBONUS, POTENCY, COUNTAS, IMMUNE, CONVERT, MUTE, TAKEN, MAXHP, FIND, LOOTLEVEL, STRIPSLOT);
enemies are limited to `EnemyRules.EnemyVerbs` / `EnemyPassiveVerbs` (no STRIP, RELEASE, RANK, AMPLIFY; GRANT / SWING
take DAMAGE, SPEED, HIT, CRIT only, via `EnemyBonuses`).

### The hero's book, in order

```mermaid
flowchart TD
    W["Worn items<br/>Weapon, Head, Body, Legs, Feet<br/>order 100..104"] --> S["Material set earn rules<br/>MaterialBuilds.json order, 500+<br/>(currencies on only)"]
    S --> K["Skill nodes in tree order, 1000+<br/>Core, material branches, Rite;<br/>by tier, then position;<br/>coded rules after written"]
    K --> R["Room heroRules<br/>200000"]
    R --> D["Dungeon heroRules<br/>300000"]
```

Within an owner, lines keep written order (`RuleEntry.Index`). Each item line is passed through `MaterialTrigger.Bind`
with the item's material; each node line with its branch. The card being swung is not in the book: its rules dispatch
separately with owner order 0 ([events-and-resolution.md](events-and-resolution.md)).

An enemy's book is `EnemyRules.Written`: its affixes' lines in the order it got them (100000+), its prefix's lines
(100050), then the room's `enemyRules` (200000).

### What changes the book

| Change | Effect |
|---|---|
| Equip / unequip, rank change, tree reload, set data reload, room or dungeon change, currency switch | signature changes; the book rebuilds on next read (`RuleBook.Signature`) |
| RANK / AMPLIFY / CHARGE from events | stored per hero for the fight or dungeon; ranks invalidate the book |
| MUTE (passive or triggered) | `Mutes.Filter` drops muted owners in `RuleBook.For`; `RuleBook.Raw` stays unfiltered |
| REWRITE / SHUFFLE | `Rewrites.Apply` returns transformed copies in `RuleBook.For` and `Rewrites.ApplyCard` for card rules; coded and set rules are never rewritten |
| New fight / dungeon end | `CrossWires.ResetFight` / `ClearDungeonRuleState` clear counters, charges, mutes, rewrites, delayed lines, tallies |

## Architecture

| File / class | Role |
|---|---|
| `Code/Combat/Rules/RuleBook.cs` · `RuleBook` | `For(hero)` (filtered book), `Raw(hero)` (unfiltered), `Build`, `Signature`, `SlotsInOrder`, `TreePosition`; flags `HasPassiveMute`, `HasMaxHp`, `HasCount`; cached in a `ConditionalWeakTable` per hero |
| `RuleBook.cs` · `RuleOwner`, `RuleEntry`, `RuleOwnerKind` | owner kind, name, order (`ActionOrder` 0, `ItemOrder` 100, `SetOrder` 500, `SkillOrder` 1000, `EnemyOrder` 100000, `RoomOrder` 200000, `DungeonOrder` 300000); entry = rule + owner + written index + phase (0 = ADD / APPLY gains, 1 = the rest) |
| `Code/Combat/CrossWires.cs` · `ItemRules`, `LearnedNodeRuleGroups`, `ModifierSignatureOf` | an item's lines (RULE prefixes, base modifier, affix templates), learned nodes' lines scaled by rank × power, the gear / rank signature |
| `Code/Combat/Rules/MaterialTrigger.cs` | `EventOf(material)` (from MaterialBuilds.json `synthesis`), `Bind(rule, material)`, `CurrenciesOn` / `CurrenciesOverride` |
| `Code/Combat/Rules/SkillRules.cs` | coded skill rules (verb CODE): conversion-table rows, hybrid accumulation and unique actions, per-rank pack mods |
| `Code/Combat/Rules/EnemyRules.cs` | enemy and room books (`Written`), the fixed on-hit / fight-start affix shapes, `EnemyVerbs`, enemy turn and foe-act hooks |
| `Code/Combat/Rules/DungeonContext.cs` | the hero's room and dungeon (keys, ROOM / DUNGEON / REGION conditions, `heroRules` owners, NEXTROOM / SKIPROOM) |
| `Code/Combat/Rules/Mutes.cs`, `Rewrites.cs` | book filters for MUTE and REWRITE / SHUFFLE |
| `Code/Combat/Rules/RuleCapabilities.cs` | per-owner event reachability and verb permissions (read by the linter, the reference and the grid) |

**Extension point: a new owner.** Add a `RuleOwnerKind`, an order base in `RuleBook`, its lines in `RuleBook.Build` (or
its own book like `EnemyRules`), its reachability in `RuleCapabilities`, a column in `RuleGrid.Owners`, and a source in
`RuleLint.Run`.

## Data and knobs

| File | Field | Owner |
|---|---|---|
| `GameData/Modifications.json` | `crossWire` (49 rows in the base data) | Item |
| `GameData/Weapons.json`, `GameData/Armor.json` | `modifier` | Item (base modifier) |
| `GameData/SkillTrees.json` | `crossWire` (132 nodes), `customEffectId` | Skill |
| `GameData/MaterialBuilds.json` | `synthesis` (`ON_TAKE_HIT = RAGE`): the material's event for ONMATERIAL; 18 materials | Set / ONMATERIAL |
| `GameData/Conversions.json` | conversion rows owned by a node's `customEffectId` | Skill (coded) |
| `GameData/EnemyAffixes.json` | `rules`, `dungeons[].heroRules` | Enemy, Dungeon |
| `GameData/EnemyPrefixes.json` | `rules` | Enemy |
| `GameData/RoomAffixes.json` | `enemyRules`, `heroRules` | Room |
| `GameData/CardSets/<id>/` | copies of the files above that add rows while the set is active (`CardSet.Overlay`) | all |

Knobs: `combat.materialCurrencies` (false), `combat.listenerMintShare` (0.5, a Listener's share of a set's mint, currencies on only).

## Connections

- Items and their lines: [../06-items/base-modifiers-and-lines.md](../06-items/base-modifiers-and-lines.md),
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md).
- Skill nodes and coded rules: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md).
- Cards as owners: [../04-cards/card-data-model.md](../04-cards/card-data-model.md), [../04-cards/card-sets.md](../04-cards/card-sets.md).
- Enemies, rooms, dungeons: [../07-world/enemy-affixes-and-prefixes.md](../07-world/enemy-affixes-and-prefixes.md),
  [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- How the book is resolved: [events-and-resolution.md](events-and-resolution.md).

## Loose ends

- `RuleBook`'s summary and `RuleEngine`'s summary still say "hero-side only for now"; enemy and room owners have run on
  the engine since 2026-11-20.
- The base enemy / prefix / room data carries no written `rules` / `enemyRules` / `heroRules`; only the
  `groundup-2026-11-29` card set adds them. Everything on the Enemy, Room and Dungeon rows is live code with no base content.
- `MaterialBuilds.json` has no `whenToken` field; the event is parsed out of `synthesis` (`MaterialBuildData.WhenToken`).
  CLAUDE.md and RULE_WIRING name `whenToken` as if it were data.
- Enemy prefix lines sit at order `EnemyOrder + 50`; an enemy with more than 50 affixes would interleave (not reachable
  with current data).
