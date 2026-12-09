[Codex](../README.md) › [Rules](README.md) › Rule vocabulary

# Rule vocabulary

Every keyword of the rule language: events and who hears them, gates, conditions, self keys, the stack stores, PER forms,
triggered and passive verbs, the prevention stores, which owners may use which verbs, and recipes that join systems. This
is the complete reference; [rule-anatomy.md](rule-anatomy.md) explains how the parts fit into one line.

**Zoom out:** [Rules](README.md) · **Related:** [rule-anatomy.md](rule-anatomy.md), [owners-and-rule-book.md](owners-and-rule-book.md), [events-and-resolution.md](events-and-resolution.md), [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md), [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)

## Design intent

- **One vocabulary for every owner.** Cards, items, skill nodes, sets, enemies, rooms and dungeons use the same words;
  owners differ only in what they can hear and which verbs they may use (the owner tables below).
- **Rules write ids, cards write names.** A rule writes the store id (`harden`); card text writes the card name (**Guard**).
- **One spelling per idea.** GRANT is the timed-bonus verb; NEXT and BUFF are older spellings that still read the same.
  MINT reads as ADD. `ONBEAT[:n]` reads as `ONTURN EVERY n` (default 4). Older event spellings fold into one token
  (`ON_RECEIVE_HIT` = `ONTAKEHIT`, `ON CRIT` = `ONCRITICAL`).
- **Every gap is a decision** (2026-11-29). Each event × owner and verb × owner pairing is either allowed or carries a
  recorded reason ("by design" or "gap"). Today: 835 pairings, 632 allowed, 203 not (18 of them open gaps). A corpus of 207
  genre effects is written in the language: 165 exact, 30 approximate, 12 not expressible yet.
- **Content must validate.** Every rule in the data must parse and suit its owner: an event the owner can hear and verbs it
  may use. The headless modes RULELINT (every rule in the active data, set copies included), RULECHECK (a content draft),
  RULEREF (regenerates the keyword reference, the pairing grid and the corpus report) and RULEPARSE (prints every parsed
  field of a line, to compare two spellings) check this. A line that does not parse is skipped in play.

## How it works

### Events

**Combat events** (raised by the swing pipeline, once per swing however many hits the card has):

| Group | Event | Fires |
|---|---|---|
| Hit | ONCONNECT | each of your attacks that connects (normal, action or crit) |
| Hit | ONATTACK | each attack you make, hit or miss |
| Hit | ONFIRSTHIT | your first landed hit of the fight |
| Hit | ONKILL | each enemy you kill |
| Hit | ONHEALTHTHRESHOLD | your hit pushes the foe past a health milestone |
| Dice | ONCRITICAL | a critical hit (once per swing) |
| Dice | ONMISS / ONCRITICALMISS | a miss / a critical miss |
| Dice | ONAFTERMISS | the hit that lands right after a miss |
| Dice | ONEVEN / ONODD | an even / odd roll |
| Dice | ONNATURALROLL:n / ONROLLVALUE:n | a natural roll of face n / a roll totalling n |
| Dice | ONFOCUS | a hit that gains you Focus |
| Defense | ONTAKEHIT | an enemy hits you |
| Combo | ONCOMBO | an action roll that lands (the roll links) |
| Combo | ONCOMBOEND | your combo sequence ends |
| Combo | ONCONSECUTIVEATTACK | a hit that lands while you have 2+ hits in a row |
| Time | ONTURN | the start of each of your turns |
| Time | ONSLOW | a hit that slows the target |
| Time | ONROOMSCLEARED[:n] | each room you clear (n = every nth) |

The groups are the gear slot families: Hit = weapon, Dice = head, Defense = body, Combo = legs, Time = feet. A Listener
item line rolls its event from its slot's family.

**Hub, state and flow events** (raised by stores, HP, hits, ticks and the dungeon loop):

| Event | Fires |
|---|---|
| ONSTATUSAPPLY[:status] | you put a status on the target (a hit publishes what it landed once; a rule's own APPLY outside a hit raises it too) |
| ONSUFFER[:status] | the other side puts a status on you |
| ONGAIN[:store] | a resource or attribute of yours rises (attributes from GRANT ... FOR fight / dungeon and CASH INTO an attribute) |
| ONCASH[:store] | you spend a store (CASH, DETONATE, SPEND, converts) |
| ONSTOREFULL[:store] | Expose on your foe reaches max stacks (the only store that raises it since material currencies were removed) |
| ONSELFCOST | you pay HP, item condition or a status on yourself |
| ONENEMYACT | the other side is about to act |
| ONFIGHTSTART | the fight starts |
| ONHPBELOW[:pct] | your HP crosses below pct% (50 when none); once per crossing |
| ONHEAL | you heal (the amount is SPENT) |
| ONDODGE | the other side's attack misses you |
| ONLOSE[:store] | a status or resource of yours runs out |
| ONWEAROFF[:status] | a status on your foe runs out |
| ONEACHHIT | each damaging hit of your swing (HIT = 1..n, DEALT = that hit's damage) |
| ONEACHHITTAKEN | each hit you take (TAKEN = its damage) |
| ONLETHAL | a blow would drop you to 0 HP; it resolves at once with you held at 1 HP; if any rule fires you stay up, else you fall |
| ONDEATH | you die (after any ONLETHAL rule fails); nothing here keeps you alive |
| ONFIGHTEND | the fight is won (after the last blow, before encounter effects are wiped) |
| ONROOMENTER | you enter a room, before its fight |
| ONTICK[:status] / ONTICKTAKEN[:status] | a poison, burn, acid or bleed on your foe / on you ticks (DEALT / TAKEN = the tick) |
| ONDUNGEONSTART / ONDUNGEONCLEAR | you enter a dungeon (before its first room) / clear it (before its rewards) |
| ONLEVELUP | you gain a level (the amount is the new level; after a dungeon's rewards) |
| ONMATERIAL | placeholder: a worn piece's material event; a skill node's branch material; ONCONNECT with none |

State events (ONHPBELOW, ONHEAL, ONDODGE, ONLOSE, ONWEAROFF) fire only during a fight; ONLOSE / ONWEAROFF are checked after
each action and each damage-over-time tick. The arg-only dice events, ONGAIN, ONSUFFER, ONFIGHTSTART and every state, hit,
tick and flow event are never rolled by Listener item lines.

**Who hears what**

| Owner | Hears | Never hears |
|---|---|---|
| Card | its own swing's events, ONEACHHIT on its swing, hub events raised during its swing; its ONMISS / ONCRITICALMISS when you miss while it is up | ONTAKEHIT, ONENEMYACT, ONFIGHTSTART, ONTURN, ONSUFFER, ONDODGE, ONEACHHITTAKEN, ONLETHAL, ONFIGHTEND, ONROOMENTER, ONTICK, ONTICKTAKEN, ONDUNGEONSTART, ONDUNGEONCLEAR, ONLEVELUP, ONDEATH, ONMATERIAL |
| Item, skill | every event | — (ONMATERIAL only on items and skill nodes) |
| Room / dungeon hero lines | every hero event | ONMATERIAL |
| Enemy, room enemy lines | its own swing, being hit (ONTAKEHIT, ONEACHHITTAKEN), hub and state events, its own ONTURN, the hero acting (ONENEMYACT), ONFIGHTSTART, ONDEATH | ONROOMSCLEARED, ONFIGHTEND, ONROOMENTER, ONDUNGEONSTART, ONDUNGEONCLEAR, ONLEVELUP, ONMATERIAL |

### Gates

Triggered lines only, every owner. They combine.

| Gate | Meaning |
|---|---|
| `EVERY n` | every nth time the line matches (with its conditions holding), counted per fight |
| `ONCE` | once a fight |
| `ONCE PER TURN \| SWING \| FIGHT \| DUNGEON` | once per span |
| `COOLDOWN n` | after firing, wait n of the holder's turns |
| `LIMIT n` | at most n fires a fight |
| `CHANCE n%` | an n% roll: one draw in [0, 10,000) below n% in basis points (2026-12-08) |
| `AFTER n` | the effect lands n of the holder's turns later, at that turn's start, as its own chain; a new fight drops it |

Enemies count their own turns.

### Conditions

| Form | Reads |
|---|---|
| `key op n` | a self key or store: `IF HP<50`, `IF harden>=3`, `IF MARGIN>=0`, `IF RANK:b-lvl2>=2`, `IF WIZARD>=5` |
| `TARGET status [op n]` / `TARGET HP op n` | the target's status units (no op = any) / HP % |
| `TARGET DISTINCT \| UNITS \| MISSINGHP \| MAXHP \| MUTED` | statuses the target has / its units summed / missing HP % / max HP / muted owners |
| `ACTION name` | this swing's card (underscores for spaces) |
| `TAG tag` / `CLASS class` / `WEAPON type` | the card has (or counts as having) the tag / class; your weapon |
| `PREV tag` / `NEXT tag` | the swing before this one had the tag / the strip card after this one has it |
| `PREFIX tag` | the enemy's spawn prefix |
| `FOE key op n`, `key op FOE key` | the other side's own values |
| `ROOM x` / `DUNGEON x` / `REGION x` | the room's affix, theme, type or terrain tag / the dungeon's theme or name / its region |
| `key op key`, `key op TARGET x`, `TARGET x op key` | value against value: `IF STR>AGI`, `IF HP<TARGET HP`, `IF harden>TARGET bleed` |

Ops: `>= <= > < =`. Conditions join with AND; `NOT cond` negates one; `cond OR cond` gives alternatives and binds tighter
than AND (`IF TARGET bleed OR TARGET burn AND HP<50` = (bleed or burn) and HP<50).

### Self keys

| Key | Reads |
|---|---|
| `HP`, `MISSINGHP` | your HP %, missing HP % |
| `STR`, `AGI`, `TEC`, `INT`, `PRIMARY` | effective attributes; PRIMARY = your highest |
| `BARBARIAN`, `WARRIOR`, `ROGUE`, `WIZARD` | class points spent in that class |
| `RANK:node_id` | effective rank in a skill node (worn and event RANK included) |
| `ROLL`, `TOTAL`, `LASTROLL` | this natural roll, this roll with bonuses, your latest natural roll |
| `HITAT`, `COMBOAT`, `CRITAT` | the roll needed now to hit / combo / crit |
| `MARGIN` | this roll's total minus the combo roll needed (negative = short) |
| `STEP`, `SLOT`, `SLOTS`, `SLOTSLEFT`, `EXTRASLOTS` | combo step, this card's 1-based slot, strip length, slots after it, extra slots |
| `LENGTH`, `EXTRAHITS` | the swing's action length, its extra hits |
| `HITSTREAK`, `TURN` | connects in a row, your turns this fight |
| `SPENT` | units spent on ONCASH, gained on ONGAIN |
| `AMOUNT`, `AMOUNTPCT` | the event's amount / as % of your max HP |
| `DEALT`, `TAKEN` | damage dealt / taken in this event (0 for the other kind) |
| `HIT` | the hit's number in its swing on ONEACHHIT / ONEACHHITTAKEN |
| `LEVEL`, `MAXHP`, `ARMOR`, `FIND` | level, max HP, armor, gear magic find |
| `COUNT:event` | times that event fired for you this fight |
| `HITS`, `CRITS`, `MISSES`, `HITSTAKEN`, `DEALTSUM`, `TAKENSUM` | this fight's tallies |
| `KILLS` | kills this dungeon |
| `OVERKILL`, `OVERHEAL`, `OVERFLOW` | the resolving event's leftover past a kill, past max HP, past a store's cap |
| `MUTED` | how many of your owners are muted |
| `DEPTH`, `ROOMS`, `ROOMSLEFT`, `CLEARED`, `DLEVEL` | this room's number, rooms in the dungeon, rooms after this, rooms cleared, the dungeon's level (0 outside one) |
| `CHARGES` | charges on this line's own owner |
| `FULLEST`, `DISTINCT` | units in your fullest resource, distinct materials worn |
| `<store>` | any of your stores: harden, focus, fortify, haste, temphp, ward, resist, counters (loaded, salvage); a retired material currency name (RAGE, GRAZE, ...) reads 0 |

A key that is neither a self key nor a store reads 0.

### Stack stores

Statuses go on the target (APPLY), resources on yourself (ADD).

| Rule id | Card text | Kind | Does |
|---|---|---|---|
| `harden` | **Guard** | resource | +0.15 × the armor damage-reduction constant in Defense per stack (`combat.statusHardenDefensePerStack`), cap 3 (`combat.statusMaxStacks`); lasts 3 of your turns, refreshed on each gain; besides wearing off, SPEND / CASH / PURGE / STEAL remove it |
| `rattle` | **Rattle** | status | −1 to the holder's attack and spell rolls per stack, cap 5 (`combat.statusExtraMaxStacks`); wears off after its next roll; every hit of a multi-hit swing takes it |
| `stagger` | **Stagger** | status | the holder's next action takes +15% longer per stack, then it is spent |
| `brittle` | **Brittle** | status | the next crit against it deals +25% per stack, then spent; lasts 3 of its turns |
| `haste` | **Haste** | resource | your actions 10% faster per stack; one stack falls off after each of your actions |
| `mark` | **Mark** | status | the next hit that lands on it is a critical |
| `expose` | **Expose** | status | −0.15 × the constant in Defense per stack, up to 3 (`combat.statusMaxStacks`); applying at the cap strips armor |
| `focus` | **Focus** | resource | +15% damage per stack |
| `weaken` | **Weaken** | status | the holder deals ×0.5 damage while it lasts |

The damage-over-time statuses (bleed, burn, poison, acid) and the rest are on
[../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md).

### Prevention stores

| Store | Does |
|---|---|
| `ward` | each charge blocks one incoming hit (not damage-over-time, hazards or HP costs) |
| `resist` | each charge cancels one status the other side puts on you |

Both are fight counters: `ADD ward 1`, `IF ward>=1`, `ONLOSE:ward`.

### PER

| Form | Scales by |
|---|---|
| `PER key [div]` / `PER SELF key [div]` | a self key or store divided by div, whole steps (`PER MISSINGHP 10` = per 10% missing) |
| `PER TARGET status` (or TARGET DISTINCT / UNITS / MISSINGHP ...) | the target's value |
| `PER FOE key` | the other side's value |
| `PER WORN tag` | worn pieces with the tag (a class tag counts pieces of the class's materials) |
| `PER TAGS tag` | gear, strip and hybrid partners with the tag |
| `PER QUALITY a\|b` | worn pieces with those quality prefixes |

A PER of 0 skips the line.

### Triggered verbs

| Verb | Does |
|---|---|
| `ADD store n[%]` | adds to one of your stores (`%` = of the event amount; temphp is % of max HP) |
| `APPLY status n [ALL\|RANDOM\|LOWEST]` | a status on the target; ALL = every living enemy in the room, RANDOM = one of them, LOWEST = lowest HP % |
| `HEAL n` / `HEAL n%` / `HEAL n HP` | n% of max HP / n% of the damage dealt / n flat |
| `REFLECT n[%]` | damage back (% of the hit, or flat) |
| `DAMAGE n[%] [PER ...] [ALL\|RANDOM\|LOWEST]` | damage to the target (n% = of the event amount), past armor |
| `PAY n[%]` | lose n HP (n% of max HP), never the last; raises ONSELFCOST |
| `SPEND store n\|all` | spends a store; raises ONCASH |
| `CLEANSE status\|all [n\|all]` | takes statuses off yourself; no ONCASH |
| `PURGE store n\|all` | takes up to n of a status or resource off the target |
| `STEAL store n\|all` | takes it off the target and adds it to you |
| `PASS store n\|all` | moves yours onto the target (IMMUNE / resist / CONVERT apply; raises ONSTATUSAPPLY) |
| `IMMUNE status\|all FOR turns n` | immune for n of your turns |
| `MUTE who [FOR dungeon\|turns n]` | the other side's rules of that owner do nothing for the fight; who = ITEMS, SKILLS, SETS, CARDS, WEAPON, HEAD, BODY, LEGS, FEET, ENEMY, ROOM, ALL, TAG:x |
| `GRANT stat n[%] FOR span [k] [timing]` | a timed bonus; spans `swing`, `rolls k`, `slots k`, `turns k`, `fight`, `dungeon`; stats DAMAGE, SPEED, AMP, MULTIHIT, HIT, COMBO, CRIT, ACCURACY, STR, AGI, TEC, INT, WEAPONDAMAGE, WEAPONSPEED, ADVANTAGE, DISADVANTAGE, MAXHP (fight / dungeon, heroes); timing on [../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md) |
| `SWING stat n%` | this swing's DAMAGE / SPEED / AMP, before damage |
| `NEXTROLL n` | your next natural roll is n |
| `CRITFACE n` | crit on natural n+ this fight |
| `STRIP op [n]` | repeat, stop, jump, loop, skip, shuffle, random, disable, replace_next |
| `RETRIGGER which` | replays a strip card after your next hit: next, opener, finisher, slot:n, tag:x |
| `PLAY card` | swings a named card after your next hit, on the strip or not |
| `CASH store\|FULLEST n [INTO payout]` | spends a store for a payout (DAMAGE default, HEAL, STR..INT, PRIMARY, any store); card: % of this hit; item / skill: damage on your next hit |
| `DETONATE n` | as CASH on the target's largest status |
| `RELEASE n` | every queued bonus lands on the swing at +n% (items and skills: your next swing) |
| `COUNTAS EVENT` | a combat event also counts as another (one hop, combat events only) |
| `RANK node n [FOR dungeon]` | a temporary rank in a learned node; node lines scale by it at once |
| `AMPLIFY who n% [FOR dungeon]` | that owner's rule amounts n% stronger; SELF = this line's owner |
| `CHARGE n [FOR dungeon]` | ±n charges on this line's owner (read as CHARGES) |
| `REWRITE [FOE] who PART [FROM x] INTO y [FOR dungeon]` | one part of every matching line of that owner changes: EVENT, STORE, VERB (ADD / APPLY / SPEND / PURGE / STEAL / PASS), TARGET (ALL / RANDOM / LOWEST / NONE), SPAN, AMOUNT (`INTO 150%`), IF and GATE (`INTO NONE`) |
| `SHUFFLE [FOE] who EVENT\|STORE\|AMOUNT` | deals that part out again at random among the owner's lines (one Fisher-Yates shuffle on the fight's stream) |
| `NEXTROOM AFFIX name` / `NEXTROOM ENEMIES -n` | the next room takes that affix / loses up to n enemies (one stays) |
| `SKIPROOM [n]` | pass the next n rooms (never the last): no fight, no loot |
| `A THEN B` | B lands only if A took effect; B has no gates or conditions of its own |

### Passive verbs (`WHILE`)

| Verb | Does |
|---|---|
| `DAMAGE`, `ARMOR`, `SPEED`, `HIT`, `COMBO`, `CRIT`, `AMP`, `MULTIHIT`, `STR`..`INT` `n[%]` | a standing bonus (`ARMOR n` without % = flat armor) |
| `AMPLIFY who n%` | an owner's rule amounts stronger: ITEMS, SKILLS, SETS, CARDS, a slot, TAG:x (not NEXTROLL, SPEND, RETRIGGER, STRIP) |
| `TAGAS tag` | the swing counts as having the tag |
| `RANK node n` | +n effective rank in a learned node |
| `SETCOUNT n` | the piece counts n more toward its material set |
| `EXEMPT STREAK\|COMBO` | a miss does not end the streak / combo |
| `DROP who n%` | that share of armor drops take that material (a class tag or a material) |
| `MINTBONUS who n` | +n per mint of that currency; parses, but with material currencies removed nothing mints |
| `POTENCY status n%` | strength of your bleed / burn / poison / acid ticks |
| `MUTE who` | while the conditions hold, the other side's rules of that owner do nothing |
| `IMMUNE status\|all` | that status does not land on you (no ONSUFFER) |
| `CONVERT from [INTO] to` | statuses you put on someone land as the other (events report what landed) |
| `TAKEN n%` | damage you take from hits and ticks (`TAKEN -20%` = 20% less) |
| `MAXHP n` / `MAXHP n%` | more max HP (heroes) |
| `FIND n`, `LOOTLEVEL n` | magic find, item level of drops |
| `STRIPSLOT n` | n more strip slots on top of the weapon's slots (no ceiling) |

### Which owners may use which verbs

| Verb group | Card | Item, skill | Room / dungeon hero lines | Enemy, room enemy lines |
|---|---|---|---|---|
| ADD, APPLY, HEAL, REFLECT, DAMAGE, PAY, SPEND, CLEANSE, PURGE, STEAL, PASS, NEXTROLL, CRITFACE, RETRIGGER, PLAY, CHARGE, CASH, DETONATE, REWRITE, SHUFFLE, NEXTROOM, triggered IMMUNE, triggered MUTE | yes | yes | yes | yes |
| GRANT, SWING | yes | yes | yes | yes, DAMAGE / SPEED / HIT / CRIT only (next swing or the fight) |
| STRIP, RELEASE, triggered RANK, triggered AMPLIFY, SKIPROOM | yes | yes | yes | no |
| COUNTAS | no | yes | yes | no |
| Passive DAMAGE, ARMOR, SPEED, HIT, CRIT | yes | yes | yes | yes |
| Passive COMBO, AMP, MULTIHIT, STR..INT, AMPLIFY | yes | yes | yes | no |
| Passive IMMUNE, CONVERT, MUTE, TAKEN | no | yes | yes | yes |
| Passive TAGAS, RANK, SETCOUNT, EXEMPT, DROP, MINTBONUS, POTENCY, MAXHP, FIND, LOOTLEVEL, STRIPSLOT | no | yes | yes | no |

MAXHP is hero-only. Enemies keep their base HP, damage, lifesteal, extra actions and boss phase as spawn data.

### Recipes

| Link | Example |
|---|---|
| Class points → anything | `WHILE -> DAMAGE +1% PER WIZARD` |
| Skill rank → item | `ONCOMBO IF RANK:b-lvl2>=2 -> ADD harden 2` |
| Roll outcome → card | `ONCONNECT IF MARGIN>=5 -> RETRIGGER finisher` |
| Near miss → roll | `ONMISS IF MARGIN>=-2 -> GRANT COMBO 2 FOR rolls 1` |
| Setup → payoff | `ONCONNECT IF TAG setup AND NEXT payoff -> GRANT DAMAGE 30% FOR rolls 1` |
| Attribute payout | `ONKILL -> CASH FULLEST 100 INTO PRIMARY` |
| Defense → offense | `ONSUFFER:bleed -> ADD harden 1`, `ONGAIN:harden IF harden>=3 -> PLAY RIPOSTE` |
| Rolls → skills | `ONNATURALROLL:20 -> RANK w-cadence 1` |
| Item boosts items | `WHILE -> AMPLIFY WEAPON 30%`, `WHILE IF HP<50 -> AMPLIFY SKILLS 25%` |
| Item grows in a fight | `ONKILL -> CHARGE 1; ONCONNECT IF CHARGES>=3 -> PLAY TOPPLE`, `ONCRITICAL -> AMPLIFY SELF 10%` |
| Enemy enrage | `ONHPBELOW:50 ONCE -> ADD haste 2; WHILE IF HP<50 -> DAMAGE 25%; ONTURN EVERY 3 -> ADD harden 2` |
| Low-HP hero | `ONHPBELOW:30 ONCE -> ADD temphp 20; WHILE IF HP<30 -> AMP 20%` |
| Status ends | `ONWEAROFF:bleed -> APPLY bleed 1`, `ONLOSE:harden -> ADD fortify 1` |
| Per hit | `ONEACHHIT -> APPLY bleed 1`, `ONEACHHITTAKEN IF TAKEN>=20 -> ADD harden 1` |
| Cheat death | `ONLETHAL ONCE -> HEAL 25`, `ONLETHAL ONCE PER DUNGEON -> ADD ward 1` |
| Prevent | `ONFIGHTSTART -> ADD ward 1`, `WHILE -> IMMUNE stun`, `WHILE -> CONVERT bleed INTO poison` |
| Silence | enemy `ONTURN EVERY 3 -> MUTE CARDS`; hero `ONFIRSTHIT -> MUTE ENEMY` |
| Rate limits | `ONCONNECT ONCE PER TURN -> ADD focus 1`, `ONCRITICAL COOLDOWN 2 -> PLAY TOPPLE`, `ONKILL LIMIT 3 -> GRANT STR 1 FOR dungeon` |
| Spread | `ONKILL -> APPLY bleed 2 ALL`, `ONCRITICAL -> APPLY expose 1 LOWEST` |
| Steal | `ONCRITICAL -> PURGE harden all`, `ONKILL -> STEAL focus 2`; enemy `ONCONNECT -> STEAL focus 1` |
| Toughness | `WHILE IF HP<30 -> TAKEN -25%`, `ONKILL ONCE -> GRANT MAXHP 20 FOR dungeon` |
| Ticks | `ONTICK:bleed -> HEAL 2 HP`, `ONTICKTAKEN:poison -> ADD harden 1` |
| Delayed | `ONCONNECT AFTER 2 -> APPLY burn 3` |
| Pay then do | `ONFIGHTSTART -> PAY 5% THEN ADD ward 1` |
| Rewrite | `-> REWRITE ITEMS STORE FROM bleed INTO burn`; enemy `ONCONNECT ONCE -> SHUFFLE FOE ITEMS EVENT` |
| Rooms and dungeons | `WHILE -> DAMAGE 5% PER CLEARED`, `WHILE IF ROOM flooded -> FIND 20`, `ONFIGHTEND IF HP>=90 -> SKIPROOM` |
| Foe reads | enemy `ONTAKEHIT IF FOE HITSTREAK>=3 -> REFLECT 30%` |
| Compare | `ONCONNECT IF HP<TARGET HP -> GRANT DAMAGE 20% FOR rolls 1` |
| Status chain | `ONSTATUSAPPLY:bleed -> APPLY burn 1` |

## System flow

The vocabulary is static: it owns no state. It is read when lines are parsed (at load and when an owner's book is built)
and by the content validation modes. The state the verbs write (stores, grants, mutes, rewrites, charges, delayed
effects, tallies) is owned by the engine and the systems listed on [events-and-resolution.md](events-and-resolution.md).

```mermaid
flowchart LR
    DATA["Rule lines in data"] --> PARSE["Parser<br/>this vocabulary"]
    CAPS["Owner permissions<br/>events heard, verbs allowed"] --> CHECK["Content validation<br/>RULELINT, RULECHECK"]
    PARSE --> CHECK
    PARSE --> BOOK["Rule books"]
    CAPS --> REF["Reference, pairing grid,<br/>corpus report (RULEREF)"]
```

## Data and knobs

- Rule lines live in the `rules`, `crossWire`, `modifier`, `enemyRules` and `heroRules` fields
  ([owners-and-rule-book.md](owners-and-rule-book.md#data-and-knobs)).
- Status knobs: `combat.statusMaxStacks` 3, `combat.statusExtraMaxStacks` 5, `combat.statusHardenDefensePerStack` 0.15.
- Material currencies were removed 2026-12-03 (off since 2026-11-29): their store names still parse and read 0, take
  no adds, and content validation (RULELINT) warns on any line that uses one; FULLEST reads resources.
- `combat.cashIntoPerUnit`, `combat.verbStatusCashPercentPerUnit` 8: CASH rates ([../04-cards/verbs-and-cadence.md](../04-cards/verbs-and-cadence.md)).

## Connections

- Stores and statuses: [../02-combat/statuses-and-stores.md](../02-combat/statuses-and-stores.md); rolls and thresholds:
  [../02-combat/dice-and-rolls.md](../02-combat/dice-and-rolls.md); the strip: [../02-combat/combo-strip.md](../02-combat/combo-strip.md).
- Skill ranks and nodes: [../05-heroes/skill-trees.md](../05-heroes/skill-trees.md); materials and sets:
  [../06-items/materials-and-sets.md](../06-items/materials-and-sets.md).
- Rooms and dungeons: [../07-world/dungeons-regions-rooms.md](../07-world/dungeons-regions-rooms.md).
- How sims price verbs and events: [../10-tools/simulation-and-bots.md](../10-tools/simulation-and-bots.md).
