[Codex](../README.md) › [Game flow](README.md) › Dungeon run

# Dungeon run

The core loop: pick a dungeon at the hub, walk its rooms one by one, fight what is in them, and either clear it (XP,
one rolled item, full heal) or leave early (full heal, nothing else). HP carries from room to room, so a run is a
resource race decided by the build the hero walked in with. This page follows a run from the new-game screen to the
completion or death screen; what a dungeon is made of (regions, rooms, enemies) belongs to the world section.

**Zoom out:** [Game flow](README.md) · **Related:** [state-machine.md](state-machine.md),
[progression-and-saves.md](progression-and-saves.md), [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md),
[../07-world/environment-and-travel.md](../07-world/environment-and-travel.md),
[../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md), [../06-items/item-generation.md](../06-items/item-generation.md),
[../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)

## Design intent

- **The build is the game.** After the dungeon pick nothing the player does changes a fight (2026-11-29): no
  targeting, no strip reorder, no stances. Fights play out from cards, items and skills.
- **One decision inside: continue or leave.** After every room except the last the hero sees a scouting report and
  picks CONTINUE or LEAVE. Leaving is safe (full heal) but forfeits the clear's rewards.
- **No post-fight heal** (2026-10-12). HP is spent across the whole dungeon; full heal only on a level-up, a clear or
  leaving.
- **Rewards at the end, XP on the way.** A clear pays completion XP and one rolled item, revealed in steps. Rooms and
  kills pay XP as they happen, so a hero can level up (and heal) mid-run.
- **A new hero starts in the inventory** (2026-11-30). After the weapon pick the hero lands in the inventory with its
  starter kit equipped; the first dungeon is picked from the hub like every later one. The Training Ground tutorial is an
  opt-in before the weapon pick.
- **Death ends the hero.** The save becomes a tombstone the moment the fight is lost.

## How it works

```mermaid
flowchart TD
    NG["New game"] --> TG{"Training Ground offer"}
    TG -->|"1 enter"| TGR["Training Ground run<br/>(no exploration, no rewards)"]
    TG -->|"2 skip"| WP["Weapon pick"]
    TGR --> WP
    WP -->|"kit equipped"| INV["Inventory"]
    INV -->|"leave"| HUB
    HUB["Hub"] --> DS["Dungeon pick<br/>5 areas, one per band level"]
    DS -->|"walk to site"| GEN["generate dungeon"]
    GEN --> BEGIN["run start<br/>ONDUNGEONSTART"]
    BEGIN --> ROOM["next room on the map path"]
    ROOM --> ENTER["room-entry XP, reset encounter state<br/>ONROOMENTER"]
    ENTER --> EXP["exploration d20"]
    EXP --> FIGHT["fight each living enemy"]
    FIGHT -->|"lost"| DEATH["Death"]
    FIGHT -->|"won: kill XP"| SEARCH["search d20<br/>(not last room)"]
    SEARCH --> MORE{"more rooms?"}
    MORE -->|"yes"| PROMPT["scouting report<br/>CONTINUE / LEAVE"]
    PROMPT -->|"continue"| ROOM
    PROMPT -->|"leave"| LEAVE["full heal, no rewards"] --> HUB
    MORE -->|"no"| CLEAR["ONDUNGEONCLEAR<br/>completion XP, item, full heal"]
    CLEAR --> DC["Completion<br/>loot reveal"] --> HUB
```

**1. New game.** A new level-1 hero with a random name is created and added to the roster; the player's
`PlayerHealthMultiplier` setting scales its HP. The Training Ground offer appears unless `ShowTrainingGroundOffer` is
off. The tutorial dungeon has no exploration roll, a scripted fight against a training dummy with slower combat text,
and no rewards; clearing it goes to the weapon pick, leaving it returns to the offer.

The weapon pick shows one card per starter weapon (Weapons rows tagged `starter`, values re-rolled for every new game).
Picking one:

1. equips the weapon with its starting cards (the active card set's cards tagged `startingWeapon` for that weapon type,
   all added as its bonus actions; in the ground-up set that is only the plain hit), with any attribute requirement
   cleared. The class starter card (CRUSH, STRIKE, STAB, BOLT, tagged `firstcard`) arrives on the hero's first found
   item that carries a card;
2. applies `earlyGame.startingClassPointsBonus` for that class (0 for all four today);
3. equips the starter armor (Armor rows tagged `starter`, first per slot: helmet, armor, boots, stamped Leather);
4. adds default cards and builds the strip after all gear is on;
5. shows "You selected <weapon>." and opens the inventory. A starting dungeon offer is generated in the background,
   but no run starts here; leaving the inventory goes to the hub, and the first dungeon comes from the normal dungeon pick (step 2).

No extra armor piece is rolled; the first items arrive with the first clear.

**2. Hub and dungeon pick.** Between runs the windowed game shows the inventory as the hub. The dungeon pick shows five
areas, one per level of the region's 5-level band, listed lowest level first. The areas are drawn from the region's three
linked themes (each theme once, two repeated), and which area gets which level is shuffled on every visit. The offer
holds until a run starts or the hero travels ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)).
Harder levels need travel to a higher region. Only a region without a level band (none is reachable in play) adds the
**Custom difficulty** and **Reset to default level** rows. Picking a dungeon plays a
short walk on the region map (a d6 per distance step sets hours on the road; any key skips; windowed play only), clears
the offer, fixes the run seed, generates the dungeon (rooms, enemies, map path) and starts the run.

**The run seed** (2026-12-08). Choosing a dungeon fixes one 64-bit run seed for that run (today drawn from the game's
random stream; on chain it is the VRF output). Every draw of the run comes from named streams of that seed: the
dungeon build from its `dungeon` stream, and everything after (rooms, exploration and scouting rolls, fights, loot)
from its `run` stream, with each fight splitting its own `fight` stream off it. The same seed, build and data replay
the same run ([randomness](../11-onchain/randomness.md)).

**3. Run start.** The dungeon becomes the hero's current dungeon; the state goes to Dungeon. Run-scoped effects are
cleared (dungeon-long timed bonuses, dungeon rule state and counters, search buffs, banked material keywords). Cards
are reloaded from the current card data and the strip rebuilt. The bag is snapshotted (to list what the run found), a
dungeon run is counted in the hero's session statistics, and the run context starts: rule keys `DEPTH`, `ROOMS`,
`ROOMSLEFT`, `CLEARED`, `DLEVEL` and conditions `ROOM x`, `DUNGEON x`, `REGION x` now read this dungeon; the dungeon
identity's `heroRules` join the hero's rule book; ONDUNGEONSTART fires.

**4. Each room**, in map-path order:

| Step | What happens | Numbers |
|---|---|---|
| Approach | d20 + INT ≥ 15 → Smart approach, else Random | threshold 15 |
| Enter | room number and count set for rules; room-entry XP; encounter effects cleared (statuses, temporary attributes, fight-long bonuses); health thresholds reset; room armor refreshed; strip back to the first card; ONROOMENTER | XP = 0.5 × base XP of the dungeon level |
| Explore | d20 by approach: nothing / discover / hazard / spot early | Smart 1-2 / 3-8 / 9-10 / 11-20; Random 1-8 / 9-12 / 13-18 / 19-20 |
| Hazard | second d20: 1-10 a trap deals 1-5 damage, then the fight; 11-20 the path is sealed and the room's fight is skipped (any room, the last included) | sealed ≈ 15% of rooms on Random, 5% on Smart |
| Initiative | spot early → the hero strikes first; Random approach + nothing found + enemies present → ambush, enemy strikes first; a scouting critical / critical miss (step 6) overrides both | — |
| Fight | each living enemy in turn, one fight each; the first-strike flags apply to the first fight only | — |
| Search | not on the last room: d20 19-20 finds food or a potion, used at once (not bagged), plus item XP | 10% |
| Leave room | encounter effects cleared, room armor refreshed, ONROOMSCLEARED rules resolve, `CLEARED` +1; a SKIPROOM n rule skips up to n rooms, never the last | — |

Rooms with no enemies print a safe line and go straight to the search. A cleared room with no search find prints a
room-cleared line.

**5. A fight.** The state goes Dungeon → Combat for the fight and back after it
([../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md)). On a win: the kill is counted, kill XP is paid
(the enemy's XP reward), "{Enemy} has been defeated!" and the remaining HP are shown. If the hero killed the enemy in a
single blow, the dungeon's level rises by 1 (cap 100); enemies are already spawned, so this raises the XP and loot
level of the rest of the run, not the enemies. `postFightHealPercent` (0) would heal here.

**6. Continue / leave.** After every room except the last, a hidden d20 scouts the next room. The roll is never shown;
TEC milestones lower the band ceilings the same way they widen attack bands:

| Scouting d20 (no TEC steps) | Report | Effect in that room |
|---|---|---|
| 1 | a convincing false report | enemies strike first |
| 2-5 | nothing | — |
| 6-13 | enemy count | — |
| 14-19 | room, enemy count, names, levels | — |
| 20 | full report | hero strikes first, with advantage on its first roll of each fight |

The prompt shows "THE WAY AHEAD" and the report, then CONTINUE (1) or LEAVE (2). Leaving: clear temporary effects,
refresh room armor, clear search buffs, heal to full effective max HP, "You leave the dungeon safely, but receive no
rewards.", the run context ends, back to the hub. Agents get "stay" unless an exit policy is set (sims retreat below a
set HP share); Stable heroes wait for the player's call on the Stable screen.

**7. Clear.** ONDUNGEONCLEAR fires, then the rewards, in order:

1. count the clear in session statistics;
2. completion XP = 10 × base XP of the dungeon level; on the hero's first clear at level 1, at least the L1→2 bar + 5;
3. one item rolled at (hero level, dungeon level, hero) ([../06-items/item-generation.md](../06-items/item-generation.md));
   if the roll fails, a random tier-1 Common weapon;
4. a charm roll; a charm that drops goes to the bag;
5. full heal (after XP, so new max HP is filled).

The run context ends, temporary effects are cleared and the hero is healed to full again, and the state goes to
Dungeon completion. The windowed game shows the summary, then plays the loot as a timed popup over it (a click or key
only jumps to the next step; [equipment-and-inventory.md](../06-items/equipment-and-inventory.md#loot-reveal)). Once
every item has played, the popup holds on the last one with a CONTINUE button (click, 1 or Enter); Continue puts every
item in the bag, closes the popup and opens the hub. Agents get a numbered menu: dungeon pick, inventory, skill tree, region travel, save and exit.

**8. Death.** A lost fight records the fighter in the history, saves the hero as a tombstone, sets the state to Death,
and the run context ends ([progression-and-saves.md](progression-and-saves.md#how-it-works)).

**Healing, in one table.**

| When | Heal |
|---|---|
| After a won fight | none (`postFightHealPercent` 0) |
| Level-up, any time (mid-run included) | to full effective max HP |
| Dungeon clear | to full |
| Leave early | to full |
| Search find, HEAL rules, lifesteal | their amount |

## System flow

| Owns | Lifetime |
|---|---|
| Current dungeon, room list, map path, next room index | per dungeon (on the hero's run context) |
| Run seed and its streams | per dungeon run (fixed at the dungeon pick, not saved) |
| Rule run context: room number, rooms, rooms cleared, pending room skips, next-room changes | per dungeon |
| Approach (Smart / Random) | per room |
| Exploration result, first-strike flags | per room |
| Scouting result for the next room | from the prompt to that room |
| Bag snapshot at run start | per dungeon |
| Encounter effects on the hero | per fight / room (cleared on entry and exit) |
| Run-scoped effects (dungeon-long bonuses, search buffs, keyword bank) | per dungeon |
| HP | carried across the run |

**Reads:** the dungeon offer and generated dungeon from the world ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md));
the hero's INT and TEC; the hero's build for combat; the card catalog (reloaded at run start); the exit decision
(player, agent policy or Stable).

**Produces:** XP grants (room, kill, search find, clear), the reward item and charm, heals, the hero's session
statistics, state changes (Dungeon, Combat, Dungeon completion, Death, hub), a tombstone save on death.

**Events raised for rules:** ONDUNGEONSTART (run start, before the first room), ONROOMENTER (each room, before its
fight), ONROOMSCLEARED (each room left), ONDUNGEONCLEAR (clear, before rewards), ONLEVELUP (from XP, any time), ONDEATH
(inside the lost fight). Combat raises its own events in between ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).

```mermaid
flowchart LR
    WORLD["World<br/>dungeon, rooms, enemies"] --> RUN["Dungeon run"]
    HERO["Hero<br/>build, HP, INT, TEC"] --> RUN
    RUN -->|"one enemy at a time"| COMBAT["Combat"]
    COMBAT -->|"won / lost, one-blow kill"| RUN
    RUN -->|"run events"| RULES["Rules"]
    RULES -->|"SKIPROOM, NEXTROOM"| RUN
    RUN -->|"XP"| PROG["Progression"]
    PROG -->|"level-up heal"| HERO
    RUN -->|"clear"| LOOT["Item generation"]
    LOOT -->|"item"| HERO
    RUN -->|"death"| SAVE[("tombstone")]
    EXIT["exit decision<br/>player / agent / Stable"] --> RUN
```

## Data and knobs

| Knob | Value (bal-v99b) | Effect |
|---|---|---|
| `dungeonScaling.postFightHealPercent` | 0 | % of max HP healed after each won fight |
| `dungeonScaling.roomCountBase` / `roomCountPerLevel` / `maxRoomCount` | 2 / 0.5 / 4 | rooms per dungeon ([../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md)) |
| `progression.enemyXPBase` / `enemyXPPerLevel` | 25 / 5 | base XP of a level: room entry 0.5×, search find 0.3×, clear 10× |
| `earlyGame.startingClassPointsBonus` | 0 per class | class points on the weapon pick |
| GeneralSettings `ShowTrainingGroundOffer` / `PlayerHealthMultiplier` | player settings | tutorial offer, new hero HP |
| Approach threshold | 15 | d20 + INT for Smart |
| Search find | d20 ≥ 19 | 10% per non-final room |
| Trap damage | 1-5 | hazard d20 1-10 |

## Connections

- Reads: the world's dungeons and rooms ([../07-world/README.md](../07-world/README.md)), the hero
  ([../05-heroes/character-model.md](../05-heroes/character-model.md)).
- Calls: combat ([../02-combat/turn-and-swing.md](../02-combat/turn-and-swing.md)), item generation
  ([../06-items/item-generation.md](../06-items/item-generation.md)), progression and saves
  ([progression-and-saves.md](progression-and-saves.md)), rules ([../03-rules/events-and-resolution.md](../03-rules/events-and-resolution.md)).
- Shown by: [../08-ui/screens-and-input.md](../08-ui/screens-and-input.md), [../08-ui/combat-display.md](../08-ui/combat-display.md).
- Measured by: real clear rate and fight length ([../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md),
  [../10-tools/balance-pipeline.md](../10-tools/balance-pipeline.md)).
