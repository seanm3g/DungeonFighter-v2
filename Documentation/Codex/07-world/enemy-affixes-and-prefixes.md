[Codex](../README.md) › [World](README.md) › Enemy affixes and prefixes

# Enemy affixes and prefixes

Affixes are the named modifiers an enemy carries: its home region's element family, its home dungeon's affix when it
is Rare, a random spawn prefix (Giant, Undead, Venomous, ...), and for the final boss the Demon build. They make a Fire
region feel like fire and a dungeon's Rares and boss feel like its culmination, using only levers combat already has:
on-hit statuses, starting statuses, HP / damage / speed scaling, damage taken, evasion, lifesteal and an extra action.

**Zoom out:** [World](README.md) · **Related:** [enemies.md](enemies.md),
[dungeons-regions-rooms.md](dungeons-regions-rooms.md), [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
[../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md)

## Design intent

- **No new combat mechanics.** Every affix is a lever (`onhit`, `start`, `hp`, `damage`, `speed`, `lifesteal`,
  `taken`, `evasion`, `extraaction`) or written rule lines; trigger levers run as enemy-owned rules on the one rule
  engine (2026-11-20).
- **Complexity ladder.** Uncommon enemies carry 1 affix (region), Rare enemies 2 (region + dungeon), the Demon 3 and a
  phase (region one rank up, dungeon affix, Demonic mark). Prefixes stack on top for room enemies.
- **Home identity travels.** A wandering enemy keeps its home region family (at the current region's rank) and its
  home dungeon affix if Rare: a Fire enemy that turns up in the Den still Kindles.
- **Region rank is the cycle.** Regions cycle Forest → Water → Fire → Air every 5 levels; the nth pass of an element
  is rank n (Rooted I at L1-5, Rooted II at L21-25, ... Rooted V at L81-85).
- **Prefixes are tags with teeth.** A prefix renames the enemy ("Giant Wolf"), adds tags that change status
  affinities (Undead: poison and bleed immune) and adds its effects as affixes (2026-11-12).
- **Counters are rule lines** (2026-11-28 / 11-29). Affixes, families and prefixes can carry written `rules`. The
  groundup-2026-11-29 card set uses this for two counters per hero archetype: a Common one that tests the archetype's
  heartbeat and a Rare one (L15+) that shuts it off for a while, so a one-loop build needs a second hook.

## How it works

```mermaid
flowchart TD
    SPAWN["room enemy spawned"] --> FAM["region family<br/>at region rank"]
    FAM --> RARE{"Rare, or<br/>Lair room?"}
    RARE -->|yes| DUN["+ dungeon affix"]
    RARE -->|no| MAT
    DUN --> MAT["weapon material = dungeon's"]
    MAT --> LEV["HP x dungeonScale, lifesteal"]
    LEV --> PFX{"prefix roll"}
    PFX -->|hit| ADDP["name, tags, effects"]
    PFX -->|miss| DONE["enemy ready"]
    ADDP --> DONE
    DONE -->|"final boss"| DEMON["Demonic prefix,<br/>Demon build"]
```

**Region families** (EnemyAffixes `regionFamilies`; the affix name gets a Roman rank, "Kindled III"):

| Family | Element | Lever | Per rank (I → V) |
|---|---|---|---|
| Rooted | Forest | `hp` | +5% max HP (+25% at V) |
| Undertow | Water | `onhit` slow | 10% chance (50% at V) |
| Kindled | Fire | `onhit` burn | 10% chance (50% at V) |
| Windswept | Air | `speed` | +4% speed (+20% at V) |

Rank = the current region's cycle number (`forest` and `forest-2` → 1 and 2; the first Fire region is `lava`, rank 1).
Outside any region the rank is `(level − 1) / 20 + 1`, capped 1..5. The home region is the enemy's `region` field;
General wanderers (`region` "n/a") take the current region's family.

**Dungeon identities** (EnemyAffixes `dungeons`, 12 rows). The `affix` goes on Rare enemies, on every enemy in a Lair
room, and on the Demon; `signature` is the dungeon's template kit; `material` dyes the enemies' weapons:

| Dungeon (region) | Affix | Lever | Signature kit | Material |
|---|---|---|---|---|
| Den (Forest) | Bloodscent | 25% bleed on hit | REND, FRENZY, CRUSH | Bone |
| Labyrinth (Forest) | Turnabout | 25% disrupt (combo reset) on hit | DISRUPT, HEX, CONCUSS | Shadow |
| Dense Brush (Forest) | Overgrowth | +8% max HP | VENOM, ENSNARE, MEND | Willow |
| Mirror Pond (Water) | Leeching | lifesteal 25% | ENSNARE, DRAIN, PIERCE | Silver |
| Spring (Water) | Mineral | 25% acid on hit | ENSNARE, SCORCH, MEND | Crystal |
| Water Temple (Water) | Bulwark | starts with 2 fortify | SUNDER, SHELL, CRUSH | Mithril |
| Ashen Land (Fire) | Smolder | 25% weaken on hit | SCORCH, REND, HEX | Obsidian |
| Fire Temple (Fire) | Zealot | +25% damage below 50% HP | SCORCH, SHELL, SUNDER | Steel |
| Lava Cave (Fire) | Molten Shell | starts with 2 harden | SCORCH, DRAIN, SHELL | Iron |
| Desert (Air) | Glare | 25% expose on hit | PIERCE, ENSNARE, DRAIN | Glass |
| Pyramids (Air) | Embalmed | 25% poison on hit, 0.25% max HP per tick | CURSE, VENOM, MEND | Gold |
| Mountains (Air) | Thunderhead | 10% stun on hit | CRUSH, CONCUSS, FRENZY | Bronze |

**Prefixes** (EnemyPrefixes). A room enemy rolls one prefix with chance
`min(roomRoll.maxChance 0.35, roomRoll.chance 0.12 + roomRoll.chancePerLevel 0.002 × level)` (12.2% at L1, 16% at L20),
× the room's `prefixChanceMultiplier` (Haunted: 2), capped at 100%. Then one eligible prefix by `weight`. Eligible:
not `bossOnly`, weight above 0, level ≥ `minLevel`, has all `requiresTags`, has none of `excludesTags`. An enemy never
takes a second prefix.

| Prefix | Weight | Gates | Effect |
|---|---|---|---|
| Undead | 3 | living; not undead, elemental, plant | +15% HP; tags undead, risen (poison / bleed immune, burn ×1.5) |
| Skeleton | 2 | living, has_legs; not undead, elemental, plant, tiny | takes −25% from swords and daggers, +30% from maces; undead tags |
| Ghost | 2 | living; not undead, elemental, giant | takes −30% from maces, swords and daggers; undead tags |
| Giant | 2 | not giant, tiny, minion | +30% HP, +20% damage, −15% speed |
| Tiny | 2 | not tiny, giant, boss | −25% HP, +20% speed, evasion 1 (hero's hit threshold +1) |
| Feral | 3 | living; not undead, elemental, plant | +30% speed below 50% HP |
| Armored | 2 | not elemental, plant, incorporeal | starts with 3 fortify; acid ×2 |
| Ancient | 1 | L35+; not young, minion | +10% HP, one more signature action |
| Corrupted | 2 | L20+ | 25% weaken on hit |
| Blazing | 2 | not water, plant | 30% burn on hit; burn immune |
| Frozen | 2 | not fire | 30% slow on hit; takes +15%; burn ×2 |
| Venomous | 2 | living; not undead, elemental | 30% poison on hit (0.25%); poison immune |
| Hallowed | 1 | not undead, demon | +15% HP, starts with 1 harden; weaken immune |
| Cursed | 1 | L10+ | 25% expose on hit |
| Demonic | boss only | — | tags demon, fiend, infernal; the final-boss mark |

**The Demon.** The final boss always takes `Demonic` (`bossPrefix`), replacing any room prefix's name, and is rebuilt:

1. Affixes cleared; region family of the dungeon's region at rank + `demon.regionRankBonus` (1); the dungeon affix.
2. Weapon material = the dungeon's.
3. Signature templates become "Infernal" actions ("Infernal Rend", "Infernal Frenzy"); the first two lead the pool,
   then the merged room actions, capped at `demon.maxActions` (5). The third is held.
4. Second phase: when a hit leaves it at or below `demon.phaseAtHealth` (50%) HP, the held action joins its sequence
   and its region affix's chance (or value) is × `demon.phaseRegionMultiplier` (2). The combat log announces it.
5. The dungeon title ("Demon of the Den") is data only; the name shows the `Demonic` prefix.

**How each lever resolves**

| Lever | Resolves | When |
|---|---|---|
| `hp` | max HP × (1 + sum) × `dungeonScale[home].health`, rescaled when affixes change | spawn |
| `lifesteal` | every action's lifesteal raised to at least the value | spawn |
| `extraaction` | adds an unused signature template (Crush when the dungeon has none) | spawn |
| `damage` (`belowHealth` gate) | outgoing damage × (1 + sum) | each swing |
| `speed` (`belowHealth` gate) | swing time × 1 / (1 + sum) | each swing |
| `taken` (`weapons` filter on the attacker's weapon type) | incoming damage × (1 + sum), at least 0.1 | each hit taken |
| `evasion` | the hero's hit threshold + stacks | each hero swing |
| `onhit` | rule `ONCONNECT [CHANCE c%] -> APPLY status [n]` on whoever it hit | on connect |
| `start` | rule `ONFIGHTSTART -> ADD status n` on itself | fight start |
| `rules` | written lines in its rule book (`{rank}` = family rank) | their events |

**Written enemy lines.** Enemy books can use the verbs ADD, APPLY, HEAL, REFLECT, SPEND, NEXTROLL, CRITFACE,
RETRIGGER, CHARGE, SWING, NEXT, BUFF, GRANT, CASH, DETONATE, MUTE, PURGE, STEAL, PASS, PLAY, REWRITE, SHUFFLE,
NEXTROOM, DAMAGE, PAY, CLEANSE, IMMUNE; passive `WHILE` lines DAMAGE, ARMOR, SPEED, HIT, CRIT, IMMUNE, CONVERT, MUTE,
TAKEN. `FOE` keys read the hero. Full grammar: [../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md).

**Counters in the groundup-2026-11-29 card set** (30 prefixes added to EnemyPrefixes while the set is active; tags
`counter` plus the archetype):

| Archetype | Common (weight 1, L1+) | Rare (weight 0.5, L15+) |
|---|---|---|
| wrath | Opportunist `ONENEMYACT IF FOE HP<50 -> APPLY weaken 1` | Mercy Killer `WHILE IF FOE HP<50 -> MUTE SKILLS` |
| executioner | Steady `ONSUFFER:stagger EVERY 3 -> CLEANSE stagger` | Last Stand `ONHPBELOW:25 ONCE -> HEAL 15 THEN ADD ward 2` |
| victor | Braced `ONENEMYACT IF FOE STEP>=3 -> ADD harden 2` | Disrupter `ONFIRSTHIT -> MUTE TAG:payoff FOR turns 2` |
| cadence | Drummer `ONTURN EVERY 2 -> APPLY stagger 1` | Stopwatch `WHILE IF FOE haste>=2 -> MUTE SKILLS` |
| bulwark | Sunderer `ONTURN IF FOE harden>=3 -> PURGE harden 2` | Unslowable `WHILE -> IMMUNE slow` |
| flow | Jarring `ONTAKEHIT EVERY 3 -> APPLY rattle 1` | Spoiler `ONENEMYACT IF FOE HITSTREAK>=4 -> MUTE ITEMS FOR turns 2` |
| precision | Tempered `ONSUFFER:brittle -> CLEANSE brittle` | Hardened Shell `WHILE IF FOE CRITS>=2 -> TAKEN -30%` |
| shade | Plated `WHILE -> ARMOR 10%` | Barbed `ONEACHHITTAKEN -> REFLECT 3` |
| bounty | Clotting `ONSUFFER:bleed EVERY 2 -> CLEANSE bleed` | Antivenom `WHILE -> IMMUNE poison` |
| weave | Interrupter `ONENEMYACT IF FOE STEP>=4 -> APPLY rattle 1` | Silencer `ONFIRSTHIT -> MUTE CARDS FOR turns 1` |
| lens | Mind Thief `ONENEMYACT IF FOE focus>=3 -> STEAL focus 1` | Null Field `WHILE IF FOE focus>=4 -> MUTE SKILLS` |
| sigil | Fireproof `ONSUFFER:burn EVERY 2 -> CLEANSE burn` | Salamander `WHILE -> IMMUNE burn` |

Hybrid counters (weight 0.8, L8+): Unshakeable `WHILE -> IMMUNE stun` (warbrute), Survivor
`ONHPBELOW:25 ONCE -> ADD ward 3` (ravager), Patient `WHILE IF FOE HP<50 -> TAKEN -20%` (ragecaller), Fencing Master
`WHILE -> MUTE TAG:duelist` (duelist), Ward Breaker `ONTURN EVERY 3 -> PURGE ward all` (spellblade), Purifier
`ONSUFFER EVERY 3 -> CLEANSE all` (hexblade). The base data carries no written enemy lines.

## System flow

**Owns.** Each enemy's affix list, region affix name, home dungeon theme, wanderer flag, prefix name and tags, the
held Demon action and the second-phase flag, and the HP multiplier already applied. Lifetime: the enemy (one room).

**Reads.** The current region (rank, element) and dungeon theme from the dungeon generator; the room's rolled affix
(Lair forces the dungeon affix, Haunted doubles the prefix chance, Garrisoned adds a start status); the enemy's
`region`, `biome`, `rarity` and tags; EnemyAffixes, EnemyPrefixes and StatusAffinities; `enemySystem.dungeonScale`;
an active card set's prefix rows.

**Produces.** HP and lifesteal changes at spawn; damage, speed, damage-taken and evasion multipliers read each swing by
the damage, speed and roll systems; enemy-owned rules for the rule engine (on-hit, start, written lines); affix rows
for the combat display.

**Events.** Its rules hear ONCONNECT (on-hit levers), ONFIGHTSTART (start levers and the room's start status) and
whatever written lines name. The Demon phase checks after each hit the boss takes.

**Order.** Rule book order inside an enemy: its affixes in the order received, then its prefix's lines, then the
room affix's lines. On connect, the matching on-hit rules roll their chances in that order. At fight start, written
ONFIGHTSTART lines resolve first, then the start statuses.

```mermaid
flowchart LR
    DGEN["Dungeon generator"] -->|"region, theme"| AFX["Affix system"]
    ROOM["Room affix"] -->|"Lair, Haunted, Garrisoned"| AFX
    DATA[("EnemyAffixes, EnemyPrefixes,<br/>StatusAffinities")] --> AFX
    AFX -->|"HP, lifesteal, extra action"| EN["Enemy"]
    AFX -->|"damage, speed, taken, evasion"| COMBAT["Damage / speed / rolls"]
    AFX -->|"onhit, start, written lines"| RULES["Rule engine"]
    COMBAT -->|"boss HP below 50%"| AFX
    AFX -->|"affix rows"| UI["Combat display"]
```

## Data and knobs

| Data / knob | Value | Effect |
|---|---|---|
| EnemyAffixes `wander.enemyChance` / `roomChance` | 0.1 / 0.1 | wandering enemies and rooms |
| EnemyAffixes `regionFamilies` | `theme`, `name`, `lever`, `status`, `valuePerRank` (hp 0.05, speed 0.04), `chancePerRank` (0.1), `rules`, `description` | family strength |
| EnemyAffixes `dungeons` | `theme`, `region`, `material`, `signature`, `demon`, `affix`, `heroRules`, `enemyRules` (lines every enemy in the dungeon carries) | dungeon identities |
| affix fields | `name`, `lever`, `status`, `chance`, `stacks`, `value`, `belowHealth`, `weapons`, `rules`, `description` | one affix |
| EnemyAffixes `demon` | `regionRankBonus` 1, `maxActions` 5, `phaseAtHealth` 0.5, `phaseRegionMultiplier` 2 | Demon build |
| EnemyPrefixes `roomRoll` | `chance` 0.12, `chancePerLevel` 0.002, `maxChance` 0.35 | prefix chance |
| EnemyPrefixes `bossPrefix` | `Demonic` | final-boss mark |
| EnemyPrefixes rows | `name`, `weight`, `minLevel`, `bossOnly`, `requiresTags`, `excludesTags`, `tags`, `effects`, `rules`, `description` | one prefix |
| StatusAffinities | rows for venomous, armored, frozen, holy and the base tags | prefix immunities and weaknesses |
| `enemySystem.dungeonScale` | see [enemies.md](enemies.md#data-and-knobs) | HP and damage by home dungeon |

## Connections

- Reads: [enemies.md](enemies.md), [dungeons-regions-rooms.md](dungeons-regions-rooms.md) (region rank, room affixes),
  [../04-cards/card-sets.md](../04-cards/card-sets.md) (set prefix rows).
- Runs on: [../03-rules/owners-and-rule-book.md](../03-rules/owners-and-rule-book.md),
  [../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md),
  [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).
- Read by: [../02-combat/damage-and-defense.md](../02-combat/damage-and-defense.md),
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md) (evasion),
  [../08-ui/combat-display.md](../08-ui/combat-display.md) (one purple row per affix, hover text),
  [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md) (feature switches, enemy reports).
