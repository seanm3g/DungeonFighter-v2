# Rule wiring

How the game's synergies are wired: one rule language that cards, items, skill nodes, material sets, enemies, rooms
and dungeons all write in. This is the guide. The full keyword tables are generated from the code in
[RULES_REFERENCE.md](RULES_REFERENCE.md) (`DF.exe RULEREF`), and `DF.exe RULELINT` checks every rule in the data.

Code: `Code/Combat/Rules/Parsing/RuleParser*.cs` (text to rules), `Code/Combat/CrossWires/` (the rule model, conditions,
keys and values, passive readers), `Code/Combat/Rules/RuleEngine.cs` (event dispatch, order and chains),
`Code/Combat/Rules/Verbs/RuleVerbs*.cs` (the fire pipelines and one handler per verb, shared by every owner),
`Code/Combat/Rules/RuleContext.cs` / `RuleState.cs` (what a fire carries; per-hero rule state),
`Code/Combat/Rules/Text/RuleDescriber.cs` (rule text), `Code/Combat/Rules/ActionRules.cs` (card rules: matching on the
card's swing), `Code/Combat/Rules/EnemyRules.cs` (enemy and room lines), `Code/Combat/Rules/RuleBook.cs` (who owns what), `Code/Combat/Events/HeroEventHub.cs` (hub events),
`Code/Combat/Rules/RuleCapabilities.cs` (what each owner can hear and do; the linter and reference read it),
`Code/Combat/Rules/MaterialTrigger.cs` (ONMATERIAL and the currency switch), `Code/Combat/Rules/DungeonContext.cs`
(the room and dungeon the hero is in).

## 1. How a rule is built

A rule is one line. Lines are separated by `;`.

```
EVENT[:arg]  [EVERY n] [ONCE [PER span]] [COOLDOWN n] [LIMIT n] [AFTER n] [CHANCE n%]  [IF [NOT] cond [OR cond] [AND ...]]
\_ when ___/ \___________________________________ gates ________________________/ \______________ conditions ________/

    ->  VERB what amount  [extras]  [PER source [div]]  [ALL|RANDOM|LOWEST]  [FOR span]  [THEN VERB ...]
        \______ effect ______/      \___ scale ___/     \___ targets ___/     \_ length _/ \_ follow-up _/
```

Or a standing (passive) rule: `WHILE [IF cond ...] -> PASSIVE stat amount [PER source]`.

Worked example (an item line):

```
ONSTATUSAPPLY:bleed EVERY 2 CHANCE 50% IF TARGET bleed>=3 AND PREV setup -> APPLY burn 1 PER RANK:z-kindle
```

| Part | Here | Meaning |
|---|---|---|
| Event | `ONSTATUSAPPLY:bleed` | fires each time you apply Bleed (the `:bleed` arg narrows it; without it, any status) |
| Gate | `EVERY 2` | only every 2nd time the event fires (counted per fight) |
| Gate | `CHANCE 50%` | then a 50% roll |
| Condition | `IF TARGET bleed>=3` | the target has 3+ Bleed |
| Condition | `AND PREV setup` | the swing before this one was a setup card |
| Verb | `APPLY burn 1` | put 1 Burn on the target |
| Scale | `PER RANK:z-kindle` | times your rank in the Kindle node (0 ranks = nothing) |

Order of checks when the event fires: owner reachable → gates → conditions → PER (a PER of 0 skips the rule) → verb.

**Writing it in each owner**

| Owner | Where | Notes |
|---|---|---|
| Card | `rules` column (Actions.json, a card set's Actions.json) | A line that starts with `->`, `IF`, `ONCE`, `CHANCE` or `EVERY` is `ONCONNECT`. Fires on the card's own swing; its ONMISS / ONCRITICALMISS lines fire when you miss while it is up on the strip. Hears hub events only during its own swing. |
| Item RULE line | `crossWire` in Modifications.json, rolled through an ItemMods.json family (`template` = the Modifications row) | `{n}` = the rolled value. A family's optional `materials` list limits it to items of those materials (the material is set before lines roll). |
| Base modifier | `modifier` in Weapons.json / Armor.json (written by `Scripts/build-item-mods.py`) | `{lo-hi}` = the rolled value range. |
| Affix template | `Effect` TUNE, STORECOND, COUNTSDOUBLE, OPENER, FINISHER, BLOODPRICE, LISTEN | Generated as item rules (`AffixTemplates.Rules`). |
| Skill node | `crossWire` in SkillTrees.json | Amounts scale by rank × power (NEXTROLL and SPEND read their written number). Some nodes are coded rules (`SkillRules`). An `Action` node (`unlockActionName`) adds a card instead of a rule. |
| Material set | MaterialBuilds.json `whenToken` + keyword | One earn rule per set: `<when> -> ADD <keyword>` (2-piece gate checked when it fires). Only while material currencies are on (`combat.materialCurrencies`, off by default); with them off sets add no rules. |
| Enemy | `rules` on an affix or region family in EnemyAffixes.json (`{rank}` = the family's rank), `rules` on a prefix in EnemyPrefixes.json | Written lines in the enemy's own rule book (owner kind Enemy): they hear the enemy's swing events, ONTAKEHIT (it is hit), ONEACHHITTAKEN, hub and state events (ONSTATUSAPPLY, ONSUFFER, ONGAIN, ONCASH, ONHPBELOW, ONHEAL, ONDODGE, ONLOSE, ONWEAROFF, ...), its own turn start (ONTURN), the hero acting (ONENEMYACT), ONFIGHTSTART and ONDEATH. `EnemyRules.EnemyVerbs` / `EnemyPassiveVerbs` list what they can do (see §12). The older affix fields (`lever` onhit / start, `status`, `chance`) still build `ONCONNECT [CHANCE c%] -> APPLY status n` and `ONFIGHTSTART -> ADD status n`. |
| Room (its enemies) | `enemyRules` on a room affix in RoomAffixes.json | Every enemy in the room carries the lines (owner kind Room), with the enemy's events and verbs. |
| Room / dungeon (the hero) | `heroRules` on a room affix in RoomAffixes.json, or on a dungeon identity in EnemyAffixes.json `dungeons` | The hero carries the lines while in that room / dungeon (owner kinds Room and Dungeon, after skills in the hero's book). Hero events and verbs. |

**Card sets.** With `DF_CARD_SET=<id>` (or GeneralSettings `cardSet`), `GameData/CardSets/<id>/` changes the content (`CardSet`):

| File | Effect |
|---|---|
| Actions.json | replaces the card catalog |
| ActionAliases.json | maps every retired card name to a set card (saves, starter tables, enemy kits keep resolving) |
| SkillTrees.json | replaces the skill trees |
| Modifications.json, ItemMods.json | add to the base item lines (an ItemMods family joins only if its name is free) |
| EnemyPrefixes.json | adds prefixes (a same-named one replaces the base row) |
| RoomAffixes.json | adds room affixes (a same-named one adds its `enemyRules` / `heroRules` to the base row) |
| EnemyAffixes.json | each `dungeons` row adds its `heroRules` to the base dungeon theme |
| rules-bot.json | the sim bot's card lists (and skill order, when given) |

Sets in the repo: `redesign-2026-11-27` (37 cards, CARD_REDESIGN_2026-11-27.md) and `groundup-2026-11-29` (the archetype
content of GROUND_UP_CONTENT_2026-11-29.md, first written by `Scripts/archive/build-groundup-set.py`; hand-edited since, so
the JSON is the source of truth and the generators are archived).

## 2. Events

Combat events (raised by the swing pipeline):

| Group | Events |
|---|---|
| Hits | ONATTACK (every swing), ONCONNECT (lands), ONFIRSTHIT (first landed hit of the fight), ONKILL, ONHEALTHTHRESHOLD (your hit pushes the foe past a health milestone) |
| Dice | ONCRITICAL, ONMISS, ONCRITICALMISS, ONAFTERMISS (the hit after a miss), ONEVEN, ONODD, ONNATURALROLL:n, ONROLLVALUE:n |
| Combo | ONCOMBO, ONCOMBOEND, ONCONSECUTIVEATTACK |
| Defense | ONTAKEHIT |
| Time | ONTURN, ONSLOW, ONFOCUS, ONROOMSCLEARED[:n] |

Hub events (raised by stores and costs, `HeroEventHub`):

| Event | Fires |
|---|---|
| ONSTATUSAPPLY[:status] | you put a status on the target (a hit's snapshot raises it once; a rule's own APPLY outside a hit raises it too) |
| ONSUFFER[:status] | the other side puts a status on you (hero: an enemy statuses you; enemy: the hero statuses it) |
| ONGAIN[:store] | a resource, currency or attribute of yours rises (harden, focus, haste, temp HP, a mint; STR / AGI / TEC / INT from GRANT ... FOR fight / dungeon and CASH INTO an attribute) |
| ONCASH[:store] | you spend a store (CASH, DETONATE, SPEND, converts) |
| ONSTOREFULL[:store] | a currency reaches its cap (also Expose at max stacks) |
| ONSELFCOST | you pay HP, item condition or a status on yourself |
| ONENEMYACT | the other side is about to act (hero: the enemy acts; enemy: the hero acts) |
| ONFIGHTSTART | the fight starts |
| ONHPBELOW[:pct] | your HP drops below pct% (50 when none); fires on the crossing, not on every hit below the line |
| ONHEAL | you heal (any source; the amount is `SPENT`) |
| ONDODGE | the other side's attack misses you |
| ONLOSE[:store] | a status, resource or currency of yours runs out (expires or is spent to 0) |
| ONWEAROFF[:status] | a status on your foe runs out |
| ONEACHHIT | each hit of your swing that deals damage (a 3-hit card fires it 3 times; `HIT` = 1..n, `DEALT` = that hit's damage) |
| ONEACHHITTAKEN | each hit you take (`TAKEN` = that hit's damage) |
| ONLETHAL | a blow would drop you to 0 HP: it resolves at once with you held at 1 HP; if any rule fires you stay up (1 HP plus what the rules heal), else you fall. Packs are left out |
| ONFIGHTEND | the fight is won (after the last blow, before encounter effects are wiped) |
| ONROOMENTER | you enter a room, before its fight |
| ONTICK[:status] | a poison, burn, acid or bleed on your foe ticks (`DEALT` = the tick's damage) |
| ONTICKTAKEN[:status] | one on you ticks (`TAKEN` = the tick's damage) |
| ONMATERIAL | a placeholder: on a worn piece, its material's trigger (Bone: take a hit, Glass: crit, Willow: combo, ...); on a skill node, its branch's material; ONCONNECT with no material |
| ONDUNGEONSTART / ONDUNGEONCLEAR | you enter a dungeon (before its first room) / clear it (before its rewards) |
| ONDEATH | you die (after any ONLETHAL rule fails to save you); its rules resolve, and nothing they do keeps you alive. Enemies too |
| ONLEVELUP | you gain a level (the amount is the new level; happens after a dungeon's rewards) |

**Per swing and per hit.** Every combat event (ONCONNECT, ONCRITICAL, ONSTATUSAPPLY, ONTAKEHIT, ...) fires once per
swing, however many hits the card has. ONEACHHIT / ONEACHHITTAKEN are the per-hit layer: each hit is its own chain,
so `ONEACHHIT -> APPLY bleed 1` lands one bleed per hit. A ward charge on the target blocks a hit before it lands.

Cards never hear ONTAKEHIT, ONENEMYACT, ONFIGHTSTART, ONTURN, ONSUFFER, ONDODGE, ONEACHHITTAKEN, ONLETHAL, ONFIGHTEND,
ONROOMENTER, ONTICK or ONTICKTAKEN (they happen off the card's swing); they do hear ONEACHHIT on their own swing.
ONGAIN, ONSUFFER, the five state events (ONHPBELOW, ONHEAL, ONDODGE, ONLOSE, ONWEAROFF) and the arg-only dice events
are not in Listener affix pools. State events fire only during a fight (between fights heals and HP changes raise
nothing); ONLOSE / ONWEAROFF are checked after each action and after DoT ticks. `ONBEAT[:n]` reads as `ONTURN EVERY n`.

## 3. Gates

`EVERY n` (every nth firing, per fight), `ONCE` (once a fight), `ONCE PER TURN|SWING|FIGHT|DUNGEON`, `COOLDOWN n`
(after firing, wait n of your turns), `LIMIT n` (at most n fires a fight), `CHANCE n%`, `AFTER n` (the effect lands n of your turns later, at the start of
that turn, as its own chain; conditions and gates are read when the line fires, and a new fight drops what has not
landed). They can be combined; triggered lines only, on every owner. Enemies count their own turns.

## 4. Conditions

| Form | Reads |
|---|---|
| `key op n` | a self key or store: `IF HP<50`, `IF harden>=3`, `IF MARGIN>=0`, `IF RANK:b-lvl2>=2`, `IF WIZARD>=5` |
| `TARGET status [op n]`, `TARGET HP op n` | the target's status units (no op = any) / HP % |
| `TARGET DISTINCT`, `TARGET UNITS`, `TARGET MISSINGHP`, `TARGET MAXHP`, `TARGET MUTED` | statuses the target has, its status units summed, its missing HP %, max HP, muted owners; also `PER TARGET x` |
| `ACTION name` | this swing's card (underscores for spaces: `ACTION FAN_OF_KNIVES`) |
| `TAG tag` / `CLASS class` / `WEAPON type` | the card has (or counts as having) the tag / class; your weapon |
| `PREV tag` / `NEXT tag` | the swing before this one had the tag / the strip card after this one has it |
| `PREFIX tag` | the enemy's spawn prefix (undead, giant, ...) |
| `FOE key op n`, `key op FOE key`, `PER FOE key` | the other side's own values: an enemy line reads the hero's (`IF FOE HITSTREAK>=3`), the hero's read the foe's |
| `ROOM x`, `DUNGEON x`, `REGION x` | the room you are in (its affix, theme, type or a terrain tag), the dungeon (theme or name), its region |
| `key op key`, `key op TARGET x`, `TARGET x op key` | one value against another: `IF STR>AGI`, `IF harden>=FULLEST`, `IF HP<TARGET HP` (HP %), `IF harden>TARGET bleed`, `IF TARGET bleed>=harden` |

Ops: `>= <= > < =`. Conditions join with `AND`; `NOT cond` negates one; `cond OR cond` gives alternatives, and OR binds
tighter than AND (`IF TARGET bleed OR TARGET burn AND HP<50` = (bleed or burn) and HP<50).

## 5. Self keys

| Key | Reads |
|---|---|
| `HP`, `MISSINGHP` | your HP %, missing HP % |
| `STR`, `AGI`, `TEC`, `INT`, `PRIMARY` | your effective attributes; PRIMARY = your highest |
| `BARBARIAN`, `WARRIOR`, `ROGUE`, `WIZARD` | class points you have spent in that class |
| `RANK:node_id` | your effective rank in a skill node (worn RANK lines included) |
| `ROLL`, `TOTAL`, `LASTROLL` | this natural roll, this roll with bonuses, your latest natural roll |
| `HITAT`, `COMBOAT`, `CRITAT` | the roll you need right now to hit / combo / crit |
| `MARGIN` | this roll's total minus the combo roll needed (negative = short) |
| `STEP`, `SLOT`, `SLOTS`, `SLOTSLEFT`, `EXTRASLOTS` | combo step, this card's strip slot (1-based), strip length, slots after it, extra slots |
| `LENGTH`, `EXTRAHITS` | the swing's action length, its extra hits |
| `HITSTREAK`, `TURN` | connects in a row, your turns this fight |
| `SPENT` | the event's amount (units spent on ONCASH, gained on ONGAIN) |
| `AMOUNT`, `AMOUNTPCT` | the event's amount (damage dealt or taken, HP healed, units spent or gained) / as % of your max HP |
| `DEALT`, `TAKEN` | damage you dealt / took in this event (0 when the event is the other kind) |
| `HIT` | the hit's number in its swing (1..n) on ONEACHHIT / ONEACHHITTAKEN |
| `LEVEL`, `MAXHP`, `ARMOR`, `FIND` | your level, max HP, armor, gear magic find |
| `COUNT:event` | times that event fired for you this fight (`IF COUNT:ONTAKEHIT>=3`, `PER COUNT:ONCOMBO`) |
| `HITS`, `CRITS`, `MISSES`, `HITSTAKEN`, `DEALTSUM`, `TAKENSUM` | this fight's tallies: hits you landed, crits, misses, hits taken, damage your hits dealt, damage hits dealt you |
| `KILLS` | kills this dungeon |
| `OVERKILL`, `OVERHEAL`, `OVERFLOW` | the resolving event's leftover: damage past what a kill needed, heal past max HP, units of a mint past the full line |
| `MUTED` | how many of your owners are muted |
| `DEPTH`, `ROOMS`, `ROOMSLEFT`, `CLEARED`, `DLEVEL` | this room's number, rooms in the dungeon, rooms after this one, rooms cleared this dungeon, the dungeon's level (0 outside one) |
| `CHARGES` | charges on this rule's own owner (the item, node, set or card), from CHARGE |
| `FULLEST`, `DISTINCT` | units in your fullest material store (with currencies off: your fullest resource), distinct materials worn |
| `<store>` | any of your stores: harden, focus, fortify, haste, temphp, ward, resist, counters (loaded, salvage), a currency (RAGE, ...) while currencies are on |

### What the stack stores do

Rules write the store id; card text writes the card name (`Documentation/CARD_TEXT_STYLE.md`). Statuses go on the target
(APPLY), resources on yourself (ADD). Code: `Code/Combat/Stores.cs` (ids, add / spend), `Code/Combat/TempoStatuses.cs`,
`Code/Combat/Calculators/StatusCombatModifiers.cs`; knobs `combat.status*`.

| Rule id | Card text | Kind | What it does |
|---|---|---|---|
| `harden` | **Guard** | resource (you) | +`statusHardenDefensePerStack` (0.20) × the armor DR constant in Defense per stack, so less damage taken. No stack cap. Lasts 3 of your turns, refreshed to 3 on each gain; hits do not spend it (only SPEND / CASH / PURGE / STEAL do). The hover calls it "Hardened" |
| `rattle` | **Rattle** | status (foe) | −1 to the holder's attack / spell rolls per stack (the roll-penalty status, `Actor.RollPenalty`), cap `statusExtraMaxStacks` (5). Wears off after the holder's next Attack / Spell roll (a fresh Rattle lasts 1 roll; adding to an active one keeps its remaining count). Multi-hit swings take the penalty on every hit |
| `stagger` | Stagger | status (foe) | the holder's next action takes +15% longer per stack, then it is spent |
| `brittle` | Brittle | status (foe) | the next crit against it deals +25% per stack, then it is spent; lasts 3 of its turns |
| `haste` | Haste | resource (you) | your actions are 10% faster per stack; one stack falls off after each of your actions |
| `mark` | Mark | status (foe) | the next hit that lands on it is a critical |
| `expose` | Expose | status (foe) | −0.20 × DR constant Defense per stack up to `statusMaxStacks` (4); applying at the cap strips armor |
| `focus` | Focus | resource (you) | +20% damage per stack |
| `weaken` | Weaken | status (foe) | the holder deals ×0.5 damage while it lasts |

## 6. PER (scaling)

| Form | Scales by |
|---|---|
| `PER key [div]` / `PER SELF key [div]` | a self key or store, divided by div (`PER MISSINGHP 10` = per 10% missing) |
| `PER TARGET status` | the target's units of a status |
| `PER WORN tag` | worn pieces with the tag |
| `PER TAGS tag` | gear, strip and hybrid partners with the tag |
| `PER QUALITY a|b` | item quality |

## 7. Verbs

**Triggered** (on an event):

| Verb | Does |
|---|---|
| `ADD store n[%]` | adds to one of your stores (a resource, counter, or a currency while currencies are on; `%` = of the event amount) |
| `APPLY status n [ALL\|RANDOM\|LOWEST]` | puts a status on the target; ALL = every living enemy in the room (the one you fight and those waiting), RANDOM = one of them, LOWEST = the lowest HP % |
| `MUTE who [FOR dungeon\|turns n]` | the other side's rules of that owner do nothing for the fight (or dungeon). Who: ITEMS, SKILLS, SETS, CARDS, WEAPON..FEET, ENEMY (an enemy's own lines and affixes), ROOM, ALL, TAG:x |
| `HEAL n` / `HEAL n%` / `HEAL n HP` | heals n% of max HP / n% of the damage dealt / n flat |
| `REFLECT n[%]` | deals damage back (% of the hit, or flat) |
| `SPEND store n\|all` | spends a store (raises ONCASH) |
| `CLEANSE status\|all [n\|all]` | takes statuses off yourself (no ONCASH). Stun, slow, weaken, acid and mark can be spent, purged, stolen, passed and cleansed since 2026-11-29 |
| `DAMAGE n` / `DAMAGE n%` `[PER ...] [ALL\|RANDOM\|LOWEST]` | damage to the target (n% = of the event's amount), past armor like REFLECT. `WHILE -> DAMAGE n%` stays the passive bonus |
| `PAY n` / `PAY n%` | lose n HP (n% of max HP), never the last; raises ONSELFCOST |
| `IMMUNE status\|all FOR turns n` | immune to it for n of your turns |
| `A THEN B` | B lands only when A took effect: `-> PAY 5 THEN APPLY bleed 2`, `IF RAGE>=3 -> SPEND RAGE 3 THEN PLAY TOPPLE`. B has no gates or conditions of its own; a delayed A carries B along |
| `PURGE store n\|all` | takes up to n of a status or resource off the target |
| `STEAL store n\|all` | takes it off the target and adds what it took to you (enemies: `STEAL focus 1` drains the hero) |
| `REWRITE [FOE] who PART [FROM x] INTO y [FOR dungeon]` | one part of every matching line of that owner changes for the fight: EVENT, STORE, VERB (ADD / APPLY / SPEND / PURGE / STEAL / PASS), TARGET (ALL / RANDOM / LOWEST / NONE), SPAN, AMOUNT (`INTO 150%`), IF and GATE (`INTO NONE`). Without FOE your own lines; with FOE the other side's |
| `SHUFFLE [FOE] who EVENT\|STORE\|AMOUNT` | deals that part out again at random among the owner's lines |
| `NEXTROOM AFFIX name` / `NEXTROOM ENEMIES -n` | the next room takes that room affix (hazards and rules; its enemies are already rolled) / loses up to n enemies (one stays) |
| `SKIPROOM [n]` | pass by the next n rooms (never the last): no fight, no loot from them |
| `PASS store n\|all` | moves yours onto the target (IMMUNE / resist / CONVERT apply; raises ONSTATUSAPPLY) |
| `GRANT stat n[%] FOR span [k] [timing]` | a bonus later. Spans: `rolls k`, `slots k`, `swing`, `turns k` (taken back after k of your turns), `fight`, `dungeon`. Stats: DAMAGE, SPEED, AMP, MULTIHIT, HIT, COMBO, CRIT, ACCURACY, STR, AGI, TEC, INT, WEAPONDAMAGE, WEAPONSPEED, ADVANTAGE, DISADVANTAGE. Timing: `RAMP`, `DECAY`, `CHARGE`, `IFTAG tag`, `PERTAG tag`, `SLOT n\|first\|last`, `SLOTIF cond`, `DELAY n`, `EVERY n`, `PERSLOT`, `UNTILMISS`. `NEXT` and `BUFF` are older spellings (linted). |
| `SWING stat n%` | this swing's DAMAGE / SPEED / AMP (lands before damage; items and skills on the hit whose event they hear) |
| `NEXTROLL n` | your next natural roll is n |
| `CRITFACE n` | crit on natural n+ this fight |
| `STRIP op [n]` | changes the strip: repeat, stop, jump, loop, skip, shuffle, random, disable, replace_next |
| `RETRIGGER which` | replays a strip card after your next hit: next, opener, finisher, slot:n, tag:x |
| `PLAY card` | swings a named card after your next hit, on the strip or not |
| `CASH store\|FULLEST n [INTO payout]` | spends a store for a payout. Payouts: DAMAGE (default), HEAL, STR..INT, PRIMARY, any store. On a card it is % of the hit; on items and skills the damage lands on your next hit |
| `DETONATE n` | spends the target's largest status (as CASH) |
| `RELEASE n` | pulls every queued bonus onto the swing at +n% (items and skills: your next swing) |
| `COUNTAS EVENT` | a combat event also counts as another (one hop; items and skills) |
| `RANK node n [FOR dungeon]` | a temporary rank in a learned node for the fight (or dungeon): node rules scale by it at once |
| `AMPLIFY who n% [FOR dungeon]` | the named owner's rule amounts are n% stronger for the fight (or dungeon); `SELF` = this line's own owner, so a piece grows as things happen |
| `CHARGE n [FOR dungeon]` | +n (or -n) charges on this line's own owner; its lines read `CHARGES` (`IF CHARGES>=3`, `PER CHARGES`) |

**Passive** (`WHILE`):

| Verb | Does |
|---|---|
| `DAMAGE`, `ARMOR`, `SPEED`, `HIT`, `COMBO`, `CRIT`, `AMP`, `MULTIHIT`, `STR`..`INT` `n[%]` | a standing bonus while the conditions hold |
| `AMPLIFY who n%` | the named owner's rule amounts (triggered and passive) are n% stronger. Who: ITEMS, SKILLS, SETS, CARDS, WEAPON / HEAD / BODY / LEGS / FEET (that worn piece), TAG:x (cards with the tag). Not NEXTROLL, SPEND, RETRIGGER, STRIP |
| `TAGAS tag` | the swing counts as having the tag (conditions, PER TAGS, strip adjacency) |
| `RANK node n` | +n effective rank in a learned node |
| `SETCOUNT n` | the piece counts n more toward its material set |
| `EXEMPT STREAK\|COMBO` | a miss does not end the streak / combo |
| `DROP who n%`, `MINTBONUS who n`, `POTENCY status n%` | loot material share, +n per mint, DoT strength |
| `MUTE who` | while the conditions hold (read on the line's holder), the other side's rules of that owner do nothing |
| `IMMUNE status\|all` | that status does not land on you (no ONSUFFER) |
| `FIND n`, `LOOTLEVEL n` | magic find, loot level of drops |
| `TAKEN n%` | damage you take from hits and damage-over-time ticks: `TAKEN -20%` = 20% less |
| `MAXHP n` / `MAXHP n%` | more max HP, flat or % of your max HP (heroes; HP above a cap that drops stays until you take damage). `GRANT MAXHP n[%] FOR fight\|dungeon` raises it for the span and heals what it adds |
| `CONVERT from [INTO] to` | statuses of that kind you put on someone land as the other (events report what landed) |

TAGAS, RANK, SETCOUNT, EXEMPT, DROP, MINTBONUS, POTENCY and COUNTAS are for worn items and skills; IMMUNE, CONVERT,
TAKEN and passive MUTE for items, skills, enemies and rooms; MAXHP for items and skills.

**Prevention stores.** `ward` (each charge blocks one incoming hit) and `resist` (each charge cancels one status the
other side puts on you) are fight counters: `ADD ward 1`, `IF ward>=1`, `ONLOSE:ward`.

## 8. How rules resolve

- **Order:** the rule engine fires gains (ADD / APPLY) first, then by owner: the item that granted the swing's card, worn
  items Weapon → Feet, material sets in MaterialBuilds.json order (currencies on only), skill nodes in tree order (coded
  rules after the node's written ones), then the room's and the dungeon's hero lines; each owner's lines in written
  order. Cards resolve on their own swing. An enemy's book: its affix lines, its prefix's, then the room's `enemyRules`.
- **ONMATERIAL** is bound when the book is built: a worn piece's line takes its material's event, a skill node's takes
  its branch's material event (ONCONNECT when there is none).
- **Rule chains** (one rule's effect raising an event that fires another rule; not combo chains down the strip): an event
  raised while another resolves queues behind it in the same chain. A chain runs as long as each link is a different
  rule; a rule that already fired in the chain is skipped ("Chain stops: X already fired in this chain" in the combat
  log, `RuleEngine.ChainsStopped`), so loops end after one pass. 32 links is a backstop (`RuleEngine.MaxGeneration`).
- **A hit:** card SWING lines, then item and skill SWING lines, land before damage; then the hit's events; statuses that
  landed are published once (ONSTATUSAPPLY) from the hit's before/after snapshot.
- **Misses:** a miss is the plain swing, never the strip card; the card that was up hears ONMISS / ONCRITICALMISS.
- **Replays** (RETRIGGER, PLAY): wait for your next hit, queue in order (3 at most, drops logged); a replayed swing cannot
  queue another.
- **Crits** amplify rule amounts inside the crit (except heals and reflects read off the hit). ONCRITICAL fires once per
  swing, not once per hit.
- **Skill nodes** scale amounts by rank × power (worn RANK, and RANK from events, count).
- **AMPLIFY** multiplies a rule's amount after PER and crit; several add up. **Charges** and event AMPLIFY / RANK end with
  the fight (or the dungeon with `FOR dungeon`).
- **Items change during a fight** through their own state: CHARGE counts up on the piece, AMPLIFY SELF makes its lines
  stronger, and lines can gate on `CHARGES`. The piece's written lines and rolled values stay as they are.

## 9. Recipes (cross-system)

| Link | Example |
|---|---|
| Class points → anything | `WHILE -> DAMAGE +1% PER WIZARD` |
| Skill rank → item | `ONCOMBO IF RANK:b-lvl2>=2 -> ADD RAGE 2` |
| Roll outcome → card | `ONCONNECT IF MARGIN>=5 -> RETRIGGER finisher` (a big combo roll plays the finisher) |
| Near miss → roll | `ONMISS IF MARGIN>=-2 -> GRANT COMBO 2 FOR rolls 1` |
| Setup → payoff (item) | `ONCONNECT IF TAG setup AND NEXT payoff -> GRANT DAMAGE 30% FOR rolls 1` |
| Sequence (item) | `ONCONNECT IF TAG payoff AND PREV setup -> APPLY expose 1` |
| Attribute → payout | `ONKILL -> CASH FULLEST 100 INTO PRIMARY` |
| Defense → offense | `ONSUFFER:bleed -> ADD harden 1`, `ONGAIN:harden IF harden>=3 -> PLAY RIPOSTE` |
| Cards / rolls → skills | `ONNATURALROLL:20 -> RANK w-cadence 1` (a perfect roll ranks up a node for the fight) |
| Item boosts items | `WHILE -> AMPLIFY WEAPON 30%`, `WHILE IF HP<50 -> AMPLIFY SKILLS 25%` |
| Item grows in a fight | `ONKILL -> CHARGE 1; ONCONNECT IF CHARGES>=3 -> PLAY TOPPLE`, `ONCRITICAL -> AMPLIFY SELF 10%` |
| Attribute threshold | `ONGAIN:STR IF STR>=50 ONCE -> GRANT CRIT 2 FOR fight` |
| Enemy | affix `rules`: `ONTAKEHIT EVERY 3 -> ADD harden 2; ONSUFFER:bleed -> APPLY burn 1; ONCONNECT IF HP<50 -> HEAL 5` |
| Enemy enrage | `ONHPBELOW:50 ONCE -> ADD haste 2; WHILE IF HP<50 -> DAMAGE 25%; ONTURN EVERY 3 -> ADD harden 2` |
| Low-HP hero | `ONHPBELOW:30 ONCE -> ADD temphp 20; WHILE IF HP<30 -> AMP 20%` |
| Heal / dodge | `ONHEAL -> ADD focus 1`, `ONDODGE -> PLAY RIPOSTE`, `ONDODGE EVERY 2 -> ADD haste 1` |
| Status ends | `ONWEAROFF:bleed -> APPLY bleed 1` (re-open a wound), `ONLOSE:harden -> ADD fortify 1` |
| Per hit | `ONEACHHIT -> APPLY bleed 1` (a bleed per hit), `ONEACHHIT IF HIT>=3 -> ADD RAGE 1`, `ONEACHHITTAKEN IF TAKEN>=20 -> ADD harden 1` |
| Big hits | `ONTAKEHIT IF AMOUNTPCT>=20 -> ADD temphp 10`, `ONCONNECT IF DEALT>=100 -> APPLY expose 1` |
| Cheat death | `ONLETHAL ONCE -> HEAL 25` (once a fight), `ONLETHAL ONCE PER DUNGEON -> ADD ward 1` |
| Prevent | `ONFIGHTSTART -> ADD ward 1`, `ONHPBELOW:30 ONCE -> ADD resist 2`, `WHILE -> IMMUNE stun`, `WHILE -> CONVERT bleed INTO poison` |
| Silence | enemy: `WHILE IF HP<50 -> MUTE HEAD`, `ONTURN EVERY 3 -> MUTE CARDS`; hero: `ONFIRSTHIT -> MUTE ENEMY` |
| Group A (2026-11-29) | `ONSUFFER:stun -> CLEANSE stun`, `ONSUFFER:stun -> IMMUNE stun FOR turns 2`, `ONCRITICAL -> GRANT DAMAGE 25% FOR turns 2`, `WHILE -> DAMAGE 5% PER TARGET DISTINCT`, `WHILE -> DAMAGE 1% PER TARGET MISSINGHP`, `WHILE IF KILLS>=5 -> DAMAGE 20%`, `ONCONNECT CHANCE 20% -> DAMAGE 15`, `ONKILL -> DAMAGE 1 PER OVERKILL RANDOM`, `ONFIGHTSTART -> PAY 5% THEN ADD ward 1`, enemy `ONDEATH -> APPLY poison 5` |
| Rate limits | `ONCONNECT ONCE PER TURN -> ADD focus 1`, `ONCRITICAL COOLDOWN 2 -> PLAY TOPPLE`, `ONKILL LIMIT 3 -> GRANT STR 1 FOR dungeon` |
| Spread | `ONKILL -> APPLY bleed 2 ALL`, `ONCRITICAL -> APPLY expose 1 LOWEST` |
| Enemy tempo | `ONTURN EVERY 3 -> SWING DAMAGE 50%`, `ONHPBELOW:50 ONCE -> GRANT HIT 2 FOR fight`, `ONTAKEHIT IF harden>=3 -> CASH harden 100` |
| Flow | `ONROOMENTER -> ADD ward 1`, `ONFIGHTEND -> HEAL 5` |
| Strip and steal | `ONCRITICAL -> PURGE harden all`, `ONKILL -> STEAL focus 2`, `ONSUFFER:bleed -> PASS bleed 1`; enemy: `ONCONNECT -> STEAL focus 1` |
| Toughness | `WHILE IF HP<30 -> TAKEN -25%`, `WHILE -> MAXHP 10% PER DISTINCT`, `ONKILL ONCE -> GRANT MAXHP 20 FOR dungeon` |
| Ticks | `ONTICK:bleed -> HEAL 2 HP`, `ONTICK IF DEALT>=20 -> ADD RAGE 1`, `ONTICKTAKEN:poison -> ADD harden 1` |
| Delayed | `ONCONNECT AFTER 2 -> APPLY burn 3` (a slow fuse), `ONTAKEHIT AFTER 1 -> HEAL 5` |
| Rewrite | card: `-> REWRITE ITEMS STORE FROM bleed INTO burn`; `ONCRITICAL ONCE -> REWRITE ITEMS EVENT FROM ONCRITICAL INTO ONCONNECT`; enemy: `ONCONNECT ONCE -> SHUFFLE FOE ITEMS EVENT`, `ONHPBELOW:50 ONCE -> REWRITE ENEMY GATE INTO NONE` |
| Rooms and dungeons | `WHILE -> DAMAGE 5% PER CLEARED`, `WHILE IF ROOM flooded -> FIND 20`, `ONKILL ONCE -> NEXTROOM ENEMIES -1`, `ONFIGHTEND IF HP>=90 -> SKIPROOM`, `ONDUNGEONSTART -> GRANT DAMAGE 10% FOR dungeon`; dungeon heroRules: `ONFIGHTSTART -> ADD ward 1` |
| Foe reads | enemy: `ONTAKEHIT IF FOE HITSTREAK>=3 -> REFLECT 30%`, `ONTURN IF FOE FULLEST>=5 -> ADD harden 2` |
| Compare | `ONCONNECT IF HP<TARGET HP -> GRANT DAMAGE 20% FOR rolls 1` (the underdog), `WHILE IF STR>AGI -> ARMOR 10%`, `ONCONNECT IF harden>TARGET bleed -> APPLY bleed 1` |
| Status chain | `ONSTATUSAPPLY:bleed -> APPLY burn 1` (a burn this applies raises ONSTATUSAPPLY:burn in turn) |

## 10. Tools

| Tool | Does |
|---|---|
| `DF.exe RULELINT` | lints every card, item line, base modifier, affix template, skill node, material set, enemy line (affixes, prefixes, room `enemyRules`) and hero line from rooms and dungeons (`heroRules`), the active card set's copies included: parse errors, events an owner never hears, verbs an owner cannot use, PLAY of a missing card, tags no card carries, unknown skill nodes / stores, older spellings, currency reads while currencies are off. Run with `DF_CARD_SET` to lint a set |
| `DF.exe RULECHECK file.json` | checks a content draft (corpus format: `owner` + `line` per entry): every line parses and suits its owner. Was used on the ground-up drafts (`Documentation/archive/groundup/*.json`) |
| `DF.exe RULEREF [path]` | regenerates RULES_REFERENCE.md, RULE_GRID.md and RULE_CORPUS.md from the code |
| `DF.exe RULEPARSE file` | prints every parsed field of each line (compare two spellings of a rule) |
| `DF.exe CARDSNAP [--compare old.tsv]` | seeded per-card behaviour snapshot; lists cards whose behaviour changed |
| `RuleWiringTests` | fails on a parse error in the data or a stale reference |
| `RULE_GRID.md` (`RuleGrid`) | every event / verb / modifier against every owner (835 cells, 18 gaps); every "no" cell needs a decision (by design or gap), else the test fails. Probes check a modifier really took effect. A Systems table lists what reads, changes and raises events for each system |
| `rule-corpus.json` → `RULE_CORPUS.md` (`RuleCorpus`) | 207 genre effects with their rule lines and verdicts (165 ok / 30 approx / 12 gap); every line must parse and suit its owner. Add effects there; closing a gap flips it to ok. Review: RULE_GAP_REVIEW_2026-11-29.md |
| RULE_TAXONOMY_2026-11-29.md | the rule parts sorted into categories, by class and by how common they should be |

## 11. Changes

**2026-11-27 (audit: 13 gaps).** Before, class points and skill ranks could not be read, roll thresholds could not be
read, setup → payoff sequences could not be wired on items and skills, SWING / CASH / DETONATE / RELEASE were card-only,
a card's ONMISS never fired, gaining a resource or being statused raised nothing, rule-applied statuses did not chain,
the first replay won and later ones vanished, and broken lines failed silently. Built:

1. Keys `RANK:node`, `BARBARIAN` / `WARRIOR` / `ROGUE` / `WIZARD`.
2. Key `PRIMARY`.
3. Keys `HITAT`, `COMBOAT`, `CRITAT`, `MARGIN`.
4. `GRANT ADVANTAGE | DISADVANTAGE` (it parsed already; tested and documented).
5. Conditions `PREV tag`, `NEXT tag`.
6. Items and skills use SWING, CASH, DETONATE, RELEASE; those verbs keep their written event, gates and conditions (a
   card's plain ONCONNECT line is the card's verb; other such card lines fire like an item's).
7. A miss fires the up-next card's ONMISS / ONCRITICALMISS (revived STRIP STOP and CRIT MISS HEAL).
8. Events ONGAIN, ONSUFFER.
9. Rule-applied statuses raise ONSTATUSAPPLY outside a hit (HEX links twice).
10. Replays queue (3), drops logged.
11. ONCRITICAL once per swing: documented.
12. RULELINT.
13. RULEREF + generated reference.

**2026-11-28 (weak spots).**

- Player text for the new keys, conditions and verbs (`your next hit also plays TOPPLE`, `right after a setup action`,
  `with a payoff action next on your strip`, `when the roll makes the combo`, `per Wizard point`, `Bloodlust rank ≥ 2`).
- One spelling per idea: GRANT is the bonus verb. The 26 NEXT / BUFF lines in the data are rewritten as GRANT (each pair
  checked identical with RULEPARSE); the linter flags the older spellings.
- The linter also covers material-set earn rules (18) and generated affix-template rules.
- The sim bot prices card-level verbs on gear (a replay ≈ 0.8 of a swing, SWING / RELEASE by amount, CASH, NEXTROLL,
  CRITFACE, STRIP small shares) and CHANCE / ONCE gates; RULE lines that play cards are priced by what they do.

**2026-11-28 (rule chains, user).** A chain no longer stops after two generations: it runs until a rule would fire a
second time in it (each rule once per chain; 32-link backstop). Long cross-system chains (kill -> charge -> amplify ->
status -> card play) resolve fully; loops such as bleed -> burn -> bleed run each line once.

**2026-11-28 (remaining links).**

- RANK from events (`ONKILL -> RANK node 1 [FOR dungeon]`): cards, rolls and anything else can feed skill ranks.
- AMPLIFY: one owner boosts others' rules (items, skills, sets, cards, a slot, a card tag), passive or from an event;
  SELF from an event, plus CHARGE / CHARGES, so items change during a fight.
- Attributes raise ONGAIN:STR / AGI / TEC / INT when a grant or cash-in raises them.
- Enemies (and room affixes) carry written lines in the same language and engine (above); ONSUFFER works both ways.
- Linter / reference: new verbs and key, enemy data lines (`rules`, `enemyRules`) with the enemy verb list.
- No data uses them yet; CARDSNAP identical on both card sets and old-set DUNGEONSIM unchanged.

**2026-11-28 (missing pieces).**

- State events: ONHPBELOW[:pct], ONHEAL, ONDODGE, ONLOSE[:store], ONWEAROFF[:status] (`StateEvents`), for heroes and
  enemies, raised only when some rule owner listens.
- Enemies: `WHILE` lines for DAMAGE, ARMOR, SPEED, HIT, CRIT; they hear their own ONTURN and the hero acting (ONENEMYACT).
- Bot pricing (`ItemValueModel`): triggered RANK, AMPLIFY (passive and triggered), CHARGE, HEAL, and rates for the hub
  and state events.
- No data uses them yet.

**2026-11-28 (the rest of the language).**

- Per-hit layer: ONEACHHIT / ONEACHHITTAKEN with keys HIT, DEALT, TAKEN (`HitEvents`); each hit its own chain.
- Event amounts: AMOUNT, AMOUNTPCT, DEALT, TAKEN on every event (`RuleEventInfo` on the `RuleContext`).
- Conditions: NOT and OR.
- Rate limits: ONCE PER TURN / SWING / FIGHT / DUNGEON, COOLDOWN n, LIMIT n.
- Prevent / replace: ward and resist stores, IMMUNE, CONVERT (`StatusGuard`); ONLETHAL cheat-death (`StateEvents.OnLethal`).
- MUTE, passive and triggered, across both sides (`Mutes`, filtered in `RuleBook.For`).
- APPLY ... ALL / RANDOM / LOWEST (`RuleTargets`).
- ONFIGHTEND, ONROOMENTER. Both sides face each other from fight start (`HeroEventHub.SetTarget` in `CombatManager`).
- Enemies: SWING, GRANT, CASH / DETONATE (`EnemyBonuses`: next swing or the fight), MUTE, IMMUNE, CONVERT.
- Bot prices for the new events and verbs. No data uses any of it yet.

**2026-11-29 (the second gap pass).**

- PURGE / STEAL / PASS store n|all on every owner (`RuleVerbs.MoveStore`); enemies can drain hero resources.
- Passive TAKEN n% on hits and damage-over-time ticks (`CrossWires.ScaleTaken`, `DamageCalculator`, `StatusEffectProcessor`).
- ONTICK / ONTICKTAKEN per status (`TickEvents`), each tick its own chain.
- AFTER n delayed effects on every owner (`DelayedRules`, landing at the holder's turn start).
- Passive MAXHP n|n% and GRANT MAXHP FOR fight|dungeon for heroes (`MaxHpBonus`, `CharacterHealthManager.GetEffectiveMaxHealth`).
- Value-to-value conditions (`RuleCondition.RefSubject` / `RefKey`).
- Describe text for ONCE PER, COOLDOWN, LIMIT and AFTER. Bot prices for the new verbs, passives, events and AFTER. No data
  uses any of it yet: card snapshots and the L13 sim are unchanged.

**2026-11-29 (systems pass).**

- REWRITE / SHUFFLE: rules change parts of other rules, on both sides (`Rewrites`, applied in `RuleBook.For` and to card rules).
- FOE keys: each side reads the other's own values.
- Rooms and dungeons: keys, ROOM / DUNGEON / REGION conditions, ONDUNGEONSTART / ONDUNGEONCLEAR / ONLEVELUP, `heroRules` on room
  affixes and dungeon identities (owners Room and Dungeon in the hero's book), NEXTROOM / SKIPROOM (`DungeonContext`, set by
  `DungeonOrchestrator`).
- Keys LEVEL, MAXHP, ARMOR, FIND; passives FIND and LOOTLEVEL.
- RULE_GRID.md has a Systems table (read / change / event per system) and a Dungeon owner column.

**2026-11-29 (group A).**

- Spend paths for stun, slow, weaken, acid and mark; CLEANSE.
- FOR turns n on GRANT, MUTE and a triggered IMMUNE (`DelayedRules.QueueAction` takes them back).
- Target keys DISTINCT / UNITS / MISSINGHP / MAXHP / MUTED; self key MUTED.
- Fight and dungeon tallies and the event's leftovers (`Tallies`).
- Triggered DAMAGE with target words (also on PURGE / STEAL / PASS); PAY; THEN.
- ONDEATH. A CASH / DETONATE / RELEASE rule line now takes one store word and one number: extra words (a PER) used to be
  read as the store.

**2026-11-29 (materials are triggers, currencies off).**

- Material currencies (RAGE, GRAZE, ...: set earns, mints, converts) are off: `combat.materialCurrencies` (default false). The
  code stays, behind the switch, so currencies can return as their own system; their tests run with it on
  (`MaterialTrigger.CurrenciesOverride`, set by the test runner).
- A material gives its gear a trigger: lines written `ONMATERIAL -> ...` fire on the piece's material event, and a skill
  node's on its branch's (`MaterialTrigger`, bound in `RuleBook`). Base modifiers' currency shapes now use it
  (`Scripts/build-item-mods.py`).
- Content that read or paid a currency moved onto the currency's trigger (`Scripts/migrate-currencies-to-triggers.py`):
  ONCASH / ONSTOREFULL of a currency become its event (EVERY n), `IF RAGE>=n` / `PER RAGE` read `COUNT:ONTAKEHIT`, and a mint on
  another event becomes `COUNTAS` (that event also counts as the trigger) or a small damage grant.
- With currencies off, FULLEST is your fullest resource (CASH IN cashes harden, focus, ...); TUNE amplifies its piece, LISTEN
  makes its event count as the piece's trigger, STORECOND reads the trigger's tally.

**2026-11-29 (ground-up content in game data).**

- The archetype content (12 archetypes, 3 per class, each a material branch with a heartbeat event; hybrids; general cards,
  gear lines, counters, rooms and dungeons) is the `groundup-2026-11-29` card set: 84 hero cards, 10 trees (186 nodes), 92
  gear-line families, 30 enemy counters as prefixes, 3 room lines, 3 dungeon lines on 12 themes.
- Card sets can carry SkillTrees.json, EnemyPrefixes.json, RoomAffixes.json and EnemyAffixes.json (table in §1); item-line
  families take a `materials` filter.
- RULELINT reads the set's enemy / room / dungeon files too. With the set: 0 errors, 0 warnings. Not balanced (L13 clear
  27-55% by class against ~50% on the base set).

## 12. Open (not wiring)

- The base content uses little of the language. The `groundup-2026-11-29` set uses most of it (ONMATERIAL, the state
  events, tallies, FOE reads, MUTE, THEN, rooms and dungeons), but it is not balanced and the base-content tests do not
  apply to it (they check base card and node names).
- The combat loop limits what shows up: about 60-75% of swings are on strip slot 1 and fights last about 8 hero swings, so
  roll-margin and three-card synergies trigger rarely (see CARD_REDESIGN_2026-11-27.md §7c).
- CASH timing differs by owner (card: this hit; item / skill: next hit). Items fire on events outside the damage step,
  so they cannot add to a hit already resolved.
- Enemy lines cannot use STRIP, RELEASE, RANK or AMPLIFY (enemies have no strip, queued buffs, skill tree or gear), nor
  passives other than DAMAGE / ARMOR / SPEED / HIT / CRIT / IMMUNE / CONVERT / MUTE / TAKEN; MAXHP is hero-only. Their GRANT / SWING take DAMAGE,
  SPEED, HIT and CRIT only. They do not hear ONROOMSCLEARED, ONFIGHTEND or ONROOMENTER (no enemy is alive then).
  Their base HP, damage, lifesteal, extra actions and the Demon phase are still spawn data.
- Prevention covers hits and statuses. Damage over time, environment hazards and HP costs are not hits: a ward does not
  block them (TAKEN does cut damage-over-time ticks). IMMUNE / resist / CONVERT read statuses put on by the other side through a hit or a rule; statuses from
  environment actions are not checked.
- APPLY ALL reaches waiting enemies in the room; whether their statuses last until their fight depends on the fight-start
  reset, which is unchanged.
- Kept on purpose: ONCRITICAL fires once per swing; RETRIGGER / PLAY queue 3 and a replay cannot queue another;
  COUNTAS is one hop over combat events. Attributes raise ONGAIN only from grants and cash-ins (level-ups and gear
  changes happen between fights).
- Bot pricing is hand-written per verb; a generic estimate from what a rule does is not built.
- AFTER reads conditions when the line fires, not when it lands; it lands on the holder's turn start, so an enemy's
  AFTER line waits for the enemy's turns.
- REWRITE / SHUFFLE are triggered only (no standing rewrite while a condition holds) and leave coded skill rules and set earn
  rules alone. NEXTROOM AFFIX changes a room's hazards and rules, not the enemies already rolled for it.
- Level-ups land after a dungeon's rewards, and the next dungeon's start clears dungeon-long grants, so an ONLEVELUP grant
  does not reach the next dungeon (nothing outlives a dungeon yet).
- OVERFLOW reads material mints past the full line; other stores have no cap. A CASH / DETONATE / RELEASE line takes no PER.
