# Rules reference

Generated from the code by `DF.exe RULEREF` (`Code/Combat/Rules/RuleReference.cs`); do not edit by hand.
Check the data with `DF.exe RULELINT`.

## Shape

`EVENT[:arg] [EVERY n] [ONCE] [CHANCE n%] [IF cond [AND cond]...] -> VERB ... [PER source [div]]`, or
`WHILE [IF ...] -> passive`. Lines are separated by `;`. A card line with no event (`-> ...`, `IF ...`,
`ONCE ...`) is `ONCONNECT`. Owners: cards (fire on their own swing, and their ONMISS / ONCRITICALMISS
lines when you miss while the card is up), worn items, learned skill nodes, material sets, enemies and
rooms. The rule engine resolves gains first, then owner order; events raised while one resolves queue in
the same chain, which runs until a rule would fire a second time in it.

## Events

| Event | Family | Fires | Cards hear it |
|---|---|---|---|
| ONCONNECT | Hit | each of your attacks that connects (normal, action or crit) | yes |
| ONATTACK | Hit | each attack you make, hit or miss | yes |
| ONFIRSTHIT | Hit | your first hit that lands each fight | yes |
| ONKILL | Hit | each enemy you kill | yes |
| ONHEALTHTHRESHOLD | Hit | each time your hit pushes an enemy past a health milestone | yes |
| ONCRITICAL | Dice | each critical hit | yes |
| ONMISS | Dice | each attack you miss | yes |
| ONCRITICALMISS | Dice | each critical miss | yes |
| ONAFTERMISS | Dice | each hit that lands right after a miss | yes |
| ONEVEN | Dice | each even roll | yes |
| ONODD | Dice | each odd roll | yes |
| ONNATURALROLL | Dice | each natural roll of the given face | yes |
| ONROLLVALUE | Dice | each roll totalling the given value | yes |
| ONFOCUS | Dice | each hit that gains you Focus | yes |
| ONTAKEHIT | Defense | each time an enemy hits you | no |
| ONCOMBO | Combo | each action roll that lands | yes |
| ONCOMBOEND | Combo | each time your combo sequence ends | yes |
| ONCONSECUTIVEATTACK | Combo | each hit that lands while you have 2+ hits in a row (a miss resets the run) | yes |
| ONTURN | Time | at the start of each of your turns | no |
| ONSLOW | Time | each hit that slows the target | yes |
| ONROOMSCLEARED | Time | each room you clear | yes |
| ONSTATUSAPPLY | Hit | each time you apply a status | yes |
| ONCASH | Combo | each time you spend a stored resource | yes |
| ONSTOREFULL | Combo | each time a stored resource reaches its cap | yes |
| ONSELFCOST | Defense | each time you pay HP, item condition or a status on yourself | yes |
| ONENEMYACT | Defense | each time the enemy takes an action | no |
| ONGAIN | Combo | each time a resource or currency of yours rises (harden, focus, haste, temp HP, a mint) | yes |
| ONSUFFER | Defense | each time an enemy puts a status on you | no |
| ONHPBELOW | Defense | each time your HP drops below the given percent (50 when none) | yes |
| ONHEAL | Defense | each time you heal | yes |
| ONDAMAGED | Defense | each time you lose HP from any source (hits, your own self-damage, ticks, hazards) | yes |
| ONDODGE | Defense | each time the other side's attack misses you | no |
| ONLOSE | Combo | each time a status, resource or currency of yours runs out (expires or is spent to 0) | yes |
| ONWEAROFF | Hit | each time a status on your foe runs out | yes |
| ONFIGHTSTART | Time | at the start of each fight | no |
| ONEACHHIT | Hit | each hit of your swing that deals damage (a 3-hit card fires it 3 times) | yes |
| ONEACHHITTAKEN | Defense | each hit you take (every hit of a multi-hit swing) | no |
| ONLETHAL | Defense | each time a blow would drop you to 0 HP (a rule that fires keeps you at 1 HP) | no |
| ONFIGHTEND | Time | at the end of each fight you win | no |
| ONROOMENTER | Time | each room you enter, before its fight | no |
| ONTICK | Hit | each time a poison, burn, acid or bleed on your foe ticks | no |
| ONTICKTAKEN | Defense | each time a poison, burn, acid or bleed on you ticks | no |
| ONDUNGEONSTART | Time | when you enter a dungeon, before its first room | no |
| ONDUNGEONCLEAR | Time | when you clear a dungeon, before its rewards | no |
| ONMATERIAL | Hit | the trigger of the piece's material (Bone: take a hit, Glass: crit, Willow: combo); on a skill node its branch's material | no |
| ONDEATH | Defense | when you die (after cheat-death rules fail; a rule here never saves you) | no |
| ONLEVELUP | Time | each level you gain (the amount is the new level) | no |

## Verbs

| Verb | Kind | Does | Owners |
|---|---|---|---|
| ADD | triggered | adds n to one of your stores (a resource, a currency, a fight counter) | all |
| APPLY | triggered | puts n of a status on the target; `APPLY status n ALL|RANDOM|LOWEST` = every living enemy in the room / a random one / the lowest HP % | all |
| HEAL | triggered | heals n% max HP, n% of the damage, or n HP (`HEAL n HP`) | all |
| REFLECT | triggered | deals n% of the hit (or n flat) back | all |
| SPEND | triggered | spends n (or all) of a store, raising ONCASH | all |
| GRANT | triggered | a bonus on coming rolls, slots, the swing, the fight or the dungeon (`GRANT stat n[%] FOR rolls|slots|swing|fight|dungeon [k]`, timing words); ADVANTAGE / DISADVANTAGE roll 2d20. `NEXT stat n [FOR k]` (= FOR rolls k) and `BUFF stat n FOR fight|dungeon` are older spellings | all |
| NEXTROLL | triggered | your next natural roll is n | all |
| CRITFACE | triggered | crit on natural n+ this fight | all |
| STRIP | triggered | changes the strip (repeat, stop, jump, loop, skip, shuffle, random, disable, replace_next); `STRIP anchor[:n]` puts Anchor on you: your next turn starts the sequence from that slot (n, or the card's own slot) | all |
| RETRIGGER | triggered | replays a strip card after your next hit (next, opener, finisher, slot:n, tag:x); queued in order, 3 at most | all |
| PLAY | triggered | swings a named card after your next hit, on the strip or not | all |
| SWING | triggered | this swing's damage / speed / AMP n% (lands before damage); `SWING CARD n%` adds n points to the card's own damage % | all |
| CASH | triggered | spends a store for a payout; on a card it is % of the hit, on items and skills the damage lands on your next hit | all |
| DETONATE | triggered | spends the target's largest status (as CASH) | all |
| RELEASE | triggered | pulls every queued buff onto the swing at +n% (items and skills: your next swing) | all |
| DAMAGE / ARMOR / SPEED / HIT / COMBO / CRIT / AMP / MULTIHIT / STR..INT | passive | WHILE: a standing bonus while the conditions hold | all |
| TAGAS | passive | the swing counts as having a tag | items, skills |
| RANK | passive or triggered | +n effective rank on a learned skill node: while worn (`WHILE -> RANK node n`), or from an event for the fight / dungeon (`ONKILL -> RANK node n [FOR dungeon]`) | passive: items, skills; triggered: all |
| AMPLIFY | passive or triggered | the named owner's rule amounts are n% stronger: ITEMS, SKILLS, SETS, CARDS, a slot (WEAPON, HEAD, BODY, LEGS, FEET), TAG:x (cards with the tag), or SELF (from an event: the rule's own owner). From an event it lasts the fight (or `FOR dungeon`) | all (SELF: triggered) |
| CHARGE | triggered | +n (or -n) charges on the rule's own owner for the fight (or `FOR dungeon`); its lines read them as CHARGES | all |
| MUTE | passive or triggered | the other side's rules of that owner do nothing: ITEMS, SKILLS, SETS, CARDS, a slot (WEAPON, HEAD, BODY, LEGS, FEET), ENEMY, ROOM, ALL, TAG:x. Passive while its conditions hold; from an event for the fight (or `FOR dungeon`) | items, skills, enemies, rooms (cards: triggered) |
| IMMUNE | passive | a status (or `all`) the other side puts on you does not land | items, skills, enemies, rooms |
| CONVERT | passive | `CONVERT bleed [INTO] poison`: statuses of that kind you put on someone land as the other | items, skills, enemies, rooms |
| SETCOUNT | passive | the piece counts n more toward its material set | items, skills |
| EXEMPT | passive | a miss does not end STREAK / COMBO | items, skills |
| COUNTAS | triggered | a combat event also counts as another (one hop) | items, skills |
| DROP / MINTBONUS / POTENCY | passive | loot material share / +n per mint / DoT strength | items, skills |
| BLOCK | triggered | `BLOCK n [PER ...]`: rolls 1d(n x PER) and gains that much block (the `block` store; lines fired by the same combat event roll together and only the highest stays): damage taken comes off block before armor. Lasts one turn (your next turn and at least one more enemy action) | items, skills, sets (heroes) |
| DAMAGE | triggered | `DAMAGE n | n% [PER ...] [ALL|RANDOM|LOWEST]`: damage to the target (n% = of the event's amount), past armor | all |
| PAY | triggered | `PAY n | n%`: lose n HP (n% of max HP), never the last; raises ONSELFCOST. `-> PAY 5 THEN ...` pays first | all |
| CLEANSE | triggered | `CLEANSE status|all [n|all]`: takes statuses off yourself (no ONCASH) | all |
| IMMUNE (triggered) | triggered | `IMMUNE status|all FOR turns n`: immune for n of your turns | all |
| THEN | clause | `-> A THEN B`: B lands only when A took effect (pay-then-do); B has no gates or conditions of its own | all |
| REWRITE | triggered | `REWRITE [FOE] who PART [FROM x] INTO y [FOR dungeon]`: one part of every matching line of that owner changes for the fight. PART: EVENT, STORE, VERB (ADD / APPLY / SPEND / PURGE / STEAL / PASS), TARGET, SPAN, AMOUNT (n% multiplies), IF / GATE (INTO NONE drops them). FOE = the other side's lines | all |
| SHUFFLE | triggered | `SHUFFLE [FOE] who EVENT|STORE|AMOUNT [FOR dungeon]`: that part is dealt out again at random among the owner's lines | all |
| NEXTROOM | triggered | `NEXTROOM AFFIX name` (the next room takes that room affix) / `NEXTROOM ENEMIES -n` (it loses up to n enemies, one stays) | all |
| SKIPROOM | triggered | `SKIPROOM [n]`: pass by the next n rooms (never the last); no fight, no loot from them | all |
| STATDMG | passive | `STATDMG n%`: the damage STR + primary gives is n% higher (adds to Brute Force and every other STATDMG line); `GRANT STATDMG n% FOR rolls|slots|turns|fight|dungeon` adds it for a span | all |
| STRIPSLOT | passive | `STRIPSLOT n`: n more strip slots on top of the weapon's slots, like item slots (no ceiling) | items, skills |
| FIND / LOOTLEVEL | passive | magic find +n / loot level of drops +n | items, skills |
| PURGE | triggered | `PURGE store n|all`: takes up to n of a status or resource off the target | all |
| STEAL | triggered | `STEAL store n|all`: takes it off the target and adds what it took to you | all |
| PASS | triggered | `PASS store n|all`: moves yours onto the target (IMMUNE / resist / CONVERT apply; raises ONSTATUSAPPLY) | all |
| TAKEN | passive | `TAKEN -n%`: damage you take from hits and damage-over-time ticks is n% lower (+n% = more) | items, skills, enemies, rooms |
| MAXHP | passive | `MAXHP n | n%`: more max HP (flat, or % of your max HP); `GRANT MAXHP n[%] FOR fight|dungeon` raises it for the span and heals what it adds | items, skills (heroes) |

## Self keys

| Key | Reads |
|---|---|
| HP / MISSINGHP | your HP % / missing HP % |
| STR / AGI / TEC / INT | your effective attribute |
| PRIMARY | your highest attribute |
| BARBARIAN / WARRIOR / ROGUE / WIZARD | class points you have put into that class |
| RANK:node_id | your effective rank on a skill node (worn RANK lines included) |
| ROLL / TOTAL / LASTROLL | this natural roll / this roll with bonuses / your latest natural roll |
| HITAT / COMBOAT / CRITAT | the roll you need right now to hit / to combo / to crit |
| MARGIN | this roll's total minus the combo threshold (negative = short) |
| STEP / SLOT / SLOTS / SLOTSLEFT / EXTRASLOTS | combo step, this card's 1-based strip slot, strip length, slots after this card, extra slots |
| LENGTH / EXTRAHITS | the swing's action length / its extra hits |
| HITSTREAK / TURN | connects in a row / your turns this fight |
| SPENT | the event's amount (units spent on ONCASH, units gained on ONGAIN) |
| AMOUNT / AMOUNTPCT | the event's amount (damage dealt or taken, HP healed, units) / as % of your max HP |
| DEALT / TAKEN | damage you dealt / took in this event (0 when it is the other kind) |
| HIT | the hit's number in its swing (1..n) on ONEACHHIT / ONEACHHITTAKEN |
| COUNT:event | times that event fired for you this fight (`IF COUNT:ONTAKEHIT>=3`, `PER COUNT:ONCOMBO`) |
| LEVEL | your level |
| HITS / CRITS / MISSES / HITSTAKEN / DEALTSUM / TAKENSUM | this fight's tallies: hits you landed, crits, misses, hits taken, damage dealt and taken by hits |
| KILLS | kills this dungeon |
| OVERKILL / OVERHEAL / OVERFLOW | the resolving event's leftover: damage past a kill, heal past max HP, units past a store's cap |
| MUTED | how many of your owners are muted |
| MAXHP / ARMOR / FIND | your max HP / your armor / your gear's magic find |
| DEPTH / ROOMS / ROOMSLEFT / CLEARED / DLEVEL | this room's number in the dungeon / rooms in it / rooms after this one / rooms cleared this dungeon / the dungeon's level (0 outside a dungeon) |
| CHARGES | charges on this rule's own owner (an item, node, set or card), from CHARGE |
| FULLEST / DISTINCT | units in your fullest material store / distinct worn materials |
| <store> | units of any of your stores (harden, focus, RAGE, loaded, ...) |

## Conditions

| Form | Reads |
|---|---|
| key op n | a self key or store (`IF HP<50`, `IF RANK:b-lvl2>=2`, `IF MARGIN>=0`) |
| NOT cond / cond OR cond | negation / alternatives; OR binds tighter than AND (`IF TARGET bleed OR TARGET burn AND HP<50`) |
| TARGET status [op n] / TARGET HP op n | the target's status units / HP % |
| TARGET DISTINCT / UNITS / MISSINGHP / MAXHP / MUTED | statuses the target has / its status units summed / its missing HP % / max HP / muted owners (also in PER TARGET x) |
| ACTION name / TAG tag / CLASS class / WEAPON type | this swing's card (name with _ for spaces), a tag it has or counts as, its class, your weapon |
| PREV tag / NEXT tag | the swing before this one has the tag / the strip card after this one has it |
| PREFIX tag | the enemy's spawn prefix |
| WORN tag [op n] | worn pieces of a material or with a tag (`IF WORN bone>=2`) |
| FOE key op n / FOE key op key | the other side's own values (`IF FOE STEP>=3`, `IF HITSTREAK>FOE HITSTREAK`); `PER FOE key` |
| ROOM x / DUNGEON x / REGION x | the room you are in (its affix, theme, type or a terrain tag), the dungeon (theme or name), its region |
| key op key / key op TARGET x | value against value: `IF STR>AGI`, `IF harden>=FULLEST`, `IF HP<TARGET HP`, `IF harden>TARGET bleed`, `IF TARGET bleed>=harden` |

## PER

| Form | Reads |
|---|---|
| PER key [div] / PER SELF key [div] | a self key or store, divided by div |
| PER TARGET status | the target's units of a status |
| PER WORN tag / PER TAGS tag | worn pieces with the tag / gear, strip and hybrid partners with it |
| PER QUALITY a|b | item quality |

## Timing notes

- ONCRITICAL fires once per swing, not once per hit of a multi-hit card.
- RETRIGGER / PLAY replays wait for your next hit, queue in order (3 at most), and a replayed swing cannot queue another.
- A status a rule applies outside a hit raises ONSTATUSAPPLY itself; inside a hit the hit's snapshot raises it once.
- Item and skill SWING lines land on the swing whose event they hear, before damage, after the card's own.
- Item and skill CASH / DETONATE spend at once; their damage payout lands on your next hit. RELEASE lands on your next swing.
- Stores: acid (status), BEAT (mint), bleed (status), block (resource), brace (resource), brittle (status), bulwark (resource), burn (status), CHAIN (mint), CONTACT (mint), CRISIS (mint), cull (resource), DRAG (mint), edge (resource), ENIGMA (mint), expose (status), feast (resource), focus (resource), fortify (resource), FRAY (mint), frenzy (resource), GRAZE (mint), GRIT (mint), guard (resource), harden (resource), haste (resource), KINDLING (mint), LENS (mint), loaded (resource), mark (status), ODDITY (mint), OMEN (mint), poison (status), RAGE (mint), rattle (status), resist (resource), salvage (resource), slow (status), stagger (status), STREAK (mint), stun (status), SWING (mint), temphp (resource), TRIUMPH (mint), TROPHY (mint), ward (resource), weaken (status), wear (resource).
