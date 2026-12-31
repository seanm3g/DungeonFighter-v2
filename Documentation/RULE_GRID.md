# Rule grid

Generated from the code by `DF.exe RULEREF` (`Code/Combat/Rules/RuleGrid.cs`); do not edit by hand.
Every "no" cell carries a decision (`RuleGrid.Decisions`): by design, or a gap. `RuleWiringTests` fails on
an undecided cell, so a new event, verb or modifier has to be decided for every owner.

859 cells: 648 yes, 211 no (21 gaps, 0 undecided).

A rule reads one system (or hears its event) and changes another, so a system can affect every system that
is changeable once it is readable or raises an event.

## Systems

| | read | change | event |
|---|---|---|---|
| Statuses | yes | yes | yes |
| Resources and currencies | yes | yes | yes |
| HP | yes | yes | yes |
| Max HP | yes | yes | gap |
| Damage and armor | yes | yes | yes |
| Rolls | yes | yes | yes |
| Strip and cards | yes | yes | yes |
| Attributes | yes | yes | yes |
| Class points | yes | no | no |
| Skill tree | yes | yes | no |
| Gear | yes | yes | no |
| Material sets | yes | yes | yes |
| Other rules | yes | yes | gap |
| Enemy | yes | yes | yes |
| Room | yes | yes | yes |
| Dungeon | yes | yes | yes |
| Loot | yes | yes | gap |
| Level and XP | yes | no | yes |

## Events by owner

| | Card | Item | Skill | Enemy | Room | Dungeon |
|---|---|---|---|---|---|---|
| ONCONNECT | yes | yes | yes | yes | yes | yes |
| ONATTACK | yes | yes | yes | yes | yes | yes |
| ONFIRSTHIT | yes | yes | yes | yes | yes | yes |
| ONKILL | yes | yes | yes | yes | yes | yes |
| ONHEALTHTHRESHOLD | yes | yes | yes | yes | yes | yes |
| ONCRITICAL | yes | yes | yes | yes | yes | yes |
| ONMISS | yes | yes | yes | yes | yes | yes |
| ONCRITICALMISS | yes | yes | yes | yes | yes | yes |
| ONAFTERMISS | yes | yes | yes | yes | yes | yes |
| ONEVEN | yes | yes | yes | yes | yes | yes |
| ONODD | yes | yes | yes | yes | yes | yes |
| ONNATURALROLL | yes | yes | yes | yes | yes | yes |
| ONROLLVALUE | yes | yes | yes | yes | yes | yes |
| ONFOCUS | yes | yes | yes | yes | yes | yes |
| ONTAKEHIT | no | yes | yes | yes | yes | yes |
| ONCOMBO | yes | yes | yes | yes | yes | yes |
| ONCOMBOEND | yes | yes | yes | yes | yes | yes |
| ONCONSECUTIVEATTACK | yes | yes | yes | yes | yes | yes |
| ONTURN | no | yes | yes | yes | yes | yes |
| ONSLOW | yes | yes | yes | yes | yes | yes |
| ONROOMSCLEARED | yes | yes | yes | no | no | yes |
| ONSTATUSAPPLY | yes | yes | yes | yes | yes | yes |
| ONCASH | yes | yes | yes | yes | yes | yes |
| ONSTOREFULL | yes | yes | yes | yes | yes | yes |
| ONSELFCOST | yes | yes | yes | yes | yes | yes |
| ONENEMYACT | no | yes | yes | yes | yes | yes |
| ONGAIN | yes | yes | yes | yes | yes | yes |
| ONSUFFER | no | yes | yes | yes | yes | yes |
| ONHPBELOW | yes | yes | yes | yes | yes | yes |
| ONHEAL | yes | yes | yes | yes | yes | yes |
| ONDAMAGED | yes | yes | yes | yes | yes | yes |
| ONDODGE | no | yes | yes | yes | yes | yes |
| ONLOSE | yes | yes | yes | yes | yes | yes |
| ONWEAROFF | yes | yes | yes | yes | yes | yes |
| ONFIGHTSTART | no | yes | yes | yes | yes | yes |
| ONEACHHIT | yes | yes | yes | yes | yes | yes |
| ONEACHHITTAKEN | no | yes | yes | yes | yes | yes |
| ONLETHAL | no | yes | yes | yes | yes | yes |
| ONFIGHTEND | no | yes | yes | no | no | yes |
| ONROOMENTER | no | yes | yes | no | no | yes |
| ONTICK | no | yes | yes | yes | yes | yes |
| ONTICKTAKEN | no | yes | yes | yes | yes | yes |
| ONDUNGEONSTART | no | yes | yes | no | no | yes |
| ONDUNGEONCLEAR | no | yes | yes | no | no | yes |
| ONMATERIAL | no | yes | yes | no | no | no |
| ONDEATH | no | yes | yes | yes | yes | yes |
| ONLEVELUP | no | yes | yes | no | no | yes |

## Verbs by owner

| | Card | Item | Skill | Enemy | Room | Dungeon |
|---|---|---|---|---|---|---|
| ADD (triggered) | yes | yes | yes | yes | yes | yes |
| APPLY (triggered) | yes | yes | yes | yes | yes | yes |
| HEAL (triggered) | yes | yes | yes | yes | yes | yes |
| REFLECT (triggered) | yes | yes | yes | yes | yes | yes |
| SPEND (triggered) | yes | yes | yes | yes | yes | yes |
| PURGE (triggered) | yes | yes | yes | yes | yes | yes |
| STEAL (triggered) | yes | yes | yes | yes | yes | yes |
| PASS (triggered) | yes | yes | yes | yes | yes | yes |
| GRANT (triggered) | yes | yes | yes | yes | yes | yes |
| SWING (triggered) | yes | yes | yes | yes | yes | yes |
| NEXTROLL (triggered) | yes | yes | yes | yes | yes | yes |
| CRITFACE (triggered) | yes | yes | yes | yes | yes | yes |
| STRIP (triggered) | yes | yes | yes | no | no | yes |
| RETRIGGER (triggered) | yes | yes | yes | yes | yes | yes |
| PLAY (triggered) | yes | yes | yes | yes | yes | yes |
| CASH (triggered) | yes | yes | yes | yes | yes | yes |
| DETONATE (triggered) | yes | yes | yes | yes | yes | yes |
| RELEASE (triggered) | yes | yes | yes | no | no | yes |
| AMPLIFY (triggered) | yes | yes | yes | no | no | yes |
| CHARGE (triggered) | yes | yes | yes | yes | yes | yes |
| RANK (triggered) | yes | yes | yes | no | no | yes |
| MUTE (triggered) | yes | yes | yes | yes | yes | yes |
| REWRITE (triggered) | yes | yes | yes | yes | yes | yes |
| SHUFFLE (triggered) | yes | yes | yes | yes | yes | yes |
| NEXTROOM (triggered) | yes | yes | yes | yes | yes | yes |
| SKIPROOM (triggered) | yes | yes | yes | no | no | yes |
| DAMAGE (triggered) | yes | yes | yes | yes | yes | yes |
| PAY (triggered) | yes | yes | yes | yes | yes | yes |
| CLEANSE (triggered) | yes | yes | yes | yes | yes | yes |
| IMMUNE (triggered) | yes | yes | yes | yes | yes | yes |
| BLOCK (triggered) | gap | yes | yes | gap | gap | yes |
| DAMAGE (passive) | yes | yes | yes | yes | yes | yes |
| ARMOR (passive) | yes | yes | yes | yes | yes | yes |
| SPEED (passive) | yes | yes | yes | yes | yes | yes |
| HIT (passive) | yes | yes | yes | yes | yes | yes |
| COMBO (passive) | yes | yes | yes | gap | gap | yes |
| CRIT (passive) | yes | yes | yes | yes | yes | yes |
| AMP (passive) | yes | yes | yes | no | no | yes |
| MULTIHIT (passive) | yes | yes | yes | gap | gap | yes |
| STR (passive) | yes | yes | yes | no | no | yes |
| TAKEN (passive) | no | yes | yes | yes | yes | yes |
| MAXHP (passive) | no | yes | yes | no | no | yes |
| POTENCY (passive) | no | yes | yes | gap | gap | yes |
| DROP (passive) | no | yes | yes | no | no | yes |
| MINTBONUS (passive) | no | yes | yes | no | no | yes |
| AMPLIFY (passive) | yes | yes | yes | no | no | yes |
| TAGAS (passive) | no | yes | yes | no | no | yes |
| RANK (passive) | no | yes | yes | no | no | yes |
| SETCOUNT (passive) | no | yes | yes | no | no | yes |
| EXEMPT (passive) | no | yes | yes | no | no | yes |
| MUTE (passive) | no | yes | yes | yes | yes | yes |
| IMMUNE (passive) | no | yes | yes | yes | yes | yes |
| CONVERT (passive) | no | yes | yes | yes | yes | yes |
| FIND (passive) | no | yes | yes | no | no | yes |
| LOOTLEVEL (passive) | no | yes | yes | no | no | yes |
| STRIPSLOT (passive) | no | yes | yes | no | no | yes |
| STATDMG (passive) | yes | yes | yes | no | no | yes |

## Verbs by modifier

| | PER | ALL target | FOR dungeon | FOR turns | THEN |
|---|---|---|---|---|---|
| ADD (triggered) | yes | no | no | no | yes |
| APPLY (triggered) | yes | yes | gap | gap | yes |
| HEAL (triggered) | yes | no | no | no | yes |
| REFLECT (triggered) | yes | no | no | no | yes |
| SPEND (triggered) | no | no | no | no | yes |
| PURGE (triggered) | no | yes | no | no | yes |
| STEAL (triggered) | no | yes | no | no | yes |
| PASS (triggered) | no | yes | no | no | yes |
| GRANT (triggered) | yes | no | yes | yes | yes |
| SWING (triggered) | yes | no | no | no | yes |
| NEXTROLL (triggered) | no | no | no | no | yes |
| CRITFACE (triggered) | no | no | no | no | yes |
| STRIP (triggered) | no | no | no | no | yes |
| RETRIGGER (triggered) | no | no | no | no | yes |
| PLAY (triggered) | no | no | no | no | yes |
| CASH (triggered) | no | no | no | no | yes |
| DETONATE (triggered) | no | no | no | no | yes |
| RELEASE (triggered) | no | no | no | no | yes |
| AMPLIFY (triggered) | gap | no | yes | gap | yes |
| CHARGE (triggered) | gap | no | yes | no | yes |
| RANK (triggered) | no | no | yes | gap | yes |
| MUTE (triggered) | no | no | yes | yes | yes |
| REWRITE (triggered) | no | no | yes | gap | yes |
| SHUFFLE (triggered) | no | no | yes | gap | yes |
| NEXTROOM (triggered) | no | no | no | no | yes |
| SKIPROOM (triggered) | no | no | no | no | yes |
| DAMAGE (triggered) | yes | yes | no | no | yes |
| PAY (triggered) | no | no | no | no | yes |
| CLEANSE (triggered) | no | no | no | no | yes |
| IMMUNE (triggered) | no | no | no | yes | yes |
| BLOCK (triggered) | yes | no | no | no | yes |
| DAMAGE (passive) | yes |  |  |  |  |
| ARMOR (passive) | yes |  |  |  |  |
| SPEED (passive) | yes |  |  |  |  |
| HIT (passive) | yes |  |  |  |  |
| COMBO (passive) | yes |  |  |  |  |
| CRIT (passive) | yes |  |  |  |  |
| AMP (passive) | yes |  |  |  |  |
| MULTIHIT (passive) | yes |  |  |  |  |
| STR (passive) | yes |  |  |  |  |
| TAKEN (passive) | yes |  |  |  |  |
| MAXHP (passive) | yes |  |  |  |  |
| POTENCY (passive) | yes |  |  |  |  |
| DROP (passive) | yes |  |  |  |  |
| MINTBONUS (passive) | yes |  |  |  |  |
| AMPLIFY (passive) | gap |  |  |  |  |
| TAGAS (passive) | no |  |  |  |  |
| RANK (passive) | no |  |  |  |  |
| SETCOUNT (passive) | no |  |  |  |  |
| EXEMPT (passive) | no |  |  |  |  |
| MUTE (passive) | no |  |  |  |  |
| IMMUNE (passive) | no |  |  |  |  |
| CONVERT (passive) | no |  |  |  |  |
| FIND (passive) | yes |  |  |  |  |
| LOOTLEVEL (passive) | yes |  |  |  |  |
| STRIPSLOT (passive) | yes |  |  |  |  |
| STATDMG (passive) | yes |  |  |  |  |

## Decisions

| Cell | Decision |
|---|---|
| Max HP / event | gap: nothing fires when your max HP changes |
| Class points / change | by design: level, XP and class points come from fights and level-ups, not rules |
| Class points / event | by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments |
| Skill tree / event | by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments |
| Gear / event | by design: they change between fights; ONLEVELUP and ONDUNGEONSTART cover those moments |
| Other rules / event | gap: no event when another rule fires ("each time one of your item lines fires") |
| Loot / event | gap: no event when loot drops (loot rolls after the dungeon) |
| Level and XP / change | by design: level, XP and class points come from fights and level-ups, not rules |
| ONTAKEHIT / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONTURN / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONROOMSCLEARED / Enemy | by design: no enemy is alive then |
| ONROOMSCLEARED / Room | by design: no enemy is alive then |
| ONENEMYACT / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONSUFFER / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONDODGE / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONFIGHTSTART / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONEACHHITTAKEN / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONLETHAL / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONFIGHTEND / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONFIGHTEND / Enemy | by design: no enemy is alive then |
| ONFIGHTEND / Room | by design: no enemy is alive then |
| ONROOMENTER / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONROOMENTER / Enemy | by design: no enemy is alive then |
| ONROOMENTER / Room | by design: no enemy is alive then |
| ONTICK / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONTICKTAKEN / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONDUNGEONSTART / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONDUNGEONSTART / Enemy | by design: no enemy is alive then |
| ONDUNGEONSTART / Room | by design: no enemy is alive then |
| ONDUNGEONCLEAR / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONDUNGEONCLEAR / Enemy | by design: no enemy is alive then |
| ONDUNGEONCLEAR / Room | by design: no enemy is alive then |
| ONMATERIAL / Card | by design: a card has no material; write the material's own event |
| ONMATERIAL / Enemy | by design: enemies wear no material pieces |
| ONMATERIAL / Room | by design: rooms wear no material pieces |
| ONMATERIAL / Dungeon | by design: a dungeon has no material; write the event itself |
| ONDEATH / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONLEVELUP / Card | by design: it happens off the card's swing; write it on an item or skill |
| ONLEVELUP / Enemy | by design: no enemy is alive then |
| ONLEVELUP / Room | by design: no enemy is alive then |
| STRIP (triggered) / Enemy | by design: enemies have no strip to reorder |
| STRIP (triggered) / Room | by design: enemies have no strip to reorder |
| RELEASE (triggered) / Enemy | by design: enemies have no queued grants to pull |
| RELEASE (triggered) / Room | by design: enemies have no queued grants to pull |
| AMPLIFY (triggered) / Enemy | by design: an enemy has a few lines, write the stronger number instead |
| AMPLIFY (triggered) / Room | by design: an enemy has a few lines, write the stronger number instead |
| RANK (triggered) / Enemy | by design: enemies have no skill tree |
| RANK (triggered) / Room | by design: enemies have no skill tree |
| SKIPROOM (triggered) / Enemy | by design: the path through the dungeon is the hero's |
| SKIPROOM (triggered) / Room | by design: the path through the dungeon is the hero's |
| BLOCK (triggered) / Card | gap: no card rolls block (`ADD block n` gives a card a fixed amount) |
| BLOCK (triggered) / Enemy | gap: only the hero rolls blocks |
| BLOCK (triggered) / Room | gap: only the hero rolls blocks |
| COMBO (passive) / Enemy | gap: no rule bonus to an enemy's combo roll (HIT / CRIT only) |
| COMBO (passive) / Room | gap: no rule bonus to an enemy's combo roll (HIT / CRIT only) |
| AMP (passive) / Enemy | by design: AMP is the hero's strip amplifier; enemies use DAMAGE n% |
| AMP (passive) / Room | by design: AMP is the hero's strip amplifier; enemies use DAMAGE n% |
| MULTIHIT (passive) / Enemy | gap: an enemy's extra hits are spawn data; no rule adds hits |
| MULTIHIT (passive) / Room | gap: an enemy's extra hits are spawn data; no rule adds hits |
| STR (passive) / Enemy | by design: enemy damage is spawn data (reference damage); use DAMAGE n% |
| STR (passive) / Room | by design: enemy damage is spawn data (reference damage); use DAMAGE n% |
| TAKEN (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| MAXHP (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| MAXHP (passive) / Enemy | by design: enemy HP is spawn data |
| MAXHP (passive) / Room | by design: enemy HP is spawn data |
| POTENCY (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| POTENCY (passive) / Enemy | gap: an enemy's damage over time has no strength rule |
| POTENCY (passive) / Room | gap: an enemy's damage over time has no strength rule |
| DROP (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| DROP (passive) / Enemy | by design: loot is the hero's |
| DROP (passive) / Room | by design: loot is the hero's |
| MINTBONUS (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| MINTBONUS (passive) / Enemy | by design: material currencies are the hero's |
| MINTBONUS (passive) / Room | by design: material currencies are the hero's |
| AMPLIFY (passive) / Enemy | by design: an enemy has a few lines, write the stronger number instead |
| AMPLIFY (passive) / Room | by design: an enemy has a few lines, write the stronger number instead |
| TAGAS (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| TAGAS (passive) / Enemy | by design: enemy cards carry their own tags |
| TAGAS (passive) / Room | by design: enemy cards carry their own tags |
| RANK (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| RANK (passive) / Enemy | by design: enemies have no skill tree |
| RANK (passive) / Room | by design: enemies have no skill tree |
| SETCOUNT (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| SETCOUNT (passive) / Enemy | by design: enemies wear no material sets |
| SETCOUNT (passive) / Room | by design: enemies wear no material sets |
| EXEMPT (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| EXEMPT (passive) / Enemy | by design: enemies keep no hit streak or combo strip |
| EXEMPT (passive) / Room | by design: enemies keep no hit streak or combo strip |
| MUTE (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| IMMUNE (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| CONVERT (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| FIND (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| FIND (passive) / Enemy | by design: loot is the hero's |
| FIND (passive) / Room | by design: loot is the hero's |
| LOOTLEVEL (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| LOOTLEVEL (passive) / Enemy | by design: loot is the hero's |
| LOOTLEVEL (passive) / Room | by design: loot is the hero's |
| STRIPSLOT (passive) / Card | by design: a card is only up during its own swing; standing effects belong on items and skills |
| STRIPSLOT (passive) / Enemy | by design: an enemy's strip is its spawn kit |
| STRIPSLOT (passive) / Room | by design: an enemy's strip is its spawn kit |
| STATDMG (passive) / Enemy | by design: STR + primary scaling is a hero rule; enemy damage comes from its own scaling (DAMAGE lines change it) |
| STATDMG (passive) / Room | by design: STR + primary scaling is a hero rule; enemy damage comes from its own scaling (DAMAGE lines change it) |
| ADD (triggered) / ALL target | by design: ADD is on yourself; APPLY ... ALL puts things on others |
| ADD (triggered) / FOR dungeon | by design: each store has its own span (fight counters, dungeon currencies) |
| ADD (triggered) / FOR turns | by design: each store has its own span (fight counters, dungeon currencies) |
| APPLY (triggered) / FOR dungeon | gap: a status keeps its own duration; no line sets or extends how long it lasts |
| APPLY (triggered) / FOR turns | gap: a status keeps its own duration; no line sets or extends how long it lasts |
| HEAL (triggered) / ALL target | by design: the hero has no allies |
| HEAL (triggered) / FOR dungeon | by design: it happens at once |
| HEAL (triggered) / FOR turns | by design: it happens at once |
| REFLECT (triggered) / ALL target | by design: REFLECT answers the attacker; DAMAGE n ALL is area damage |
| REFLECT (triggered) / FOR dungeon | by design: it happens at once |
| REFLECT (triggered) / FOR turns | by design: it happens at once |
| SPEND (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| SPEND (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| SPEND (triggered) / FOR dungeon | by design: it happens at once |
| SPEND (triggered) / FOR turns | by design: it happens at once |
| PURGE (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| PURGE (triggered) / FOR dungeon | by design: it happens at once |
| PURGE (triggered) / FOR turns | by design: it happens at once |
| STEAL (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| STEAL (triggered) / FOR dungeon | by design: it happens at once |
| STEAL (triggered) / FOR turns | by design: it happens at once |
| PASS (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| PASS (triggered) / FOR dungeon | by design: it happens at once |
| PASS (triggered) / FOR turns | by design: it happens at once |
| GRANT (triggered) / ALL target | by design: the hero has no allies |
| SWING (triggered) / ALL target | by design: SWING is this swing; GRANT covers later spans |
| SWING (triggered) / FOR dungeon | by design: SWING is this swing; GRANT covers later spans |
| SWING (triggered) / FOR turns | by design: SWING is this swing; GRANT ... FOR turns n covers later turns |
| NEXTROLL (triggered) / PER | by design: not an amount |
| NEXTROLL (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| NEXTROLL (triggered) / FOR dungeon | by design: it happens at once |
| NEXTROLL (triggered) / FOR turns | by design: it happens at once |
| CRITFACE (triggered) / PER | by design: not an amount |
| CRITFACE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| CRITFACE (triggered) / FOR dungeon | by design: CRITFACE lasts the fight; GRANT CRIT n FOR dungeon covers longer |
| CRITFACE (triggered) / FOR turns | by design: CRITFACE lasts the fight; GRANT CRIT n FOR turns k covers a short window |
| STRIP (triggered) / PER | by design: not an amount |
| STRIP (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| STRIP (triggered) / FOR dungeon | by design: it happens at once |
| STRIP (triggered) / FOR turns | by design: it happens at once |
| RETRIGGER (triggered) / PER | by design: not an amount |
| RETRIGGER (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| RETRIGGER (triggered) / FOR dungeon | by design: it happens at once |
| RETRIGGER (triggered) / FOR turns | by design: it happens at once |
| PLAY (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| PLAY (triggered) / ALL target | by design: it acts on your own side or your next swing |
| PLAY (triggered) / FOR dungeon | by design: it happens at once |
| PLAY (triggered) / FOR turns | by design: it happens at once |
| CASH (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| CASH (triggered) / ALL target | by design: it acts on your own side or your next swing |
| CASH (triggered) / FOR dungeon | by design: it happens at once |
| CASH (triggered) / FOR turns | by design: it happens at once |
| DETONATE (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| DETONATE (triggered) / ALL target | by design: it acts on your own side or your next swing |
| DETONATE (triggered) / FOR dungeon | by design: it happens at once |
| DETONATE (triggered) / FOR turns | by design: it happens at once |
| RELEASE (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| RELEASE (triggered) / ALL target | by design: it acts on your own side or your next swing |
| RELEASE (triggered) / FOR dungeon | by design: it happens at once |
| RELEASE (triggered) / FOR turns | by design: it happens at once |
| AMPLIFY (triggered) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| AMPLIFY (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| AMPLIFY (triggered) / FOR turns | gap: these last the fight or dungeon; no n-turn window |
| CHARGE (triggered) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| CHARGE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| CHARGE (triggered) / FOR turns | by design: charges are a count on the owner, not a timed bonus |
| RANK (triggered) / PER | by design: not an amount |
| RANK (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| RANK (triggered) / FOR turns | gap: these last the fight or dungeon; no n-turn window |
| MUTE (triggered) / PER | by design: not an amount |
| MUTE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| REWRITE (triggered) / PER | by design: not an amount |
| REWRITE (triggered) / ALL target | by design: the owner word picks whose lines (FOE for the other side) |
| REWRITE (triggered) / FOR turns | gap: these last the fight or dungeon; no n-turn window |
| SHUFFLE (triggered) / PER | by design: not an amount |
| SHUFFLE (triggered) / ALL target | by design: the owner word picks whose lines (FOE for the other side) |
| SHUFFLE (triggered) / FOR turns | gap: these last the fight or dungeon; no n-turn window |
| NEXTROOM (triggered) / PER | by design: not an amount |
| NEXTROOM (triggered) / ALL target | by design: it acts on the dungeon, not a target |
| NEXTROOM (triggered) / FOR dungeon | by design: it changes the next room once |
| NEXTROOM (triggered) / FOR turns | by design: it happens at once |
| SKIPROOM (triggered) / PER | by design: not an amount |
| SKIPROOM (triggered) / ALL target | by design: it acts on the dungeon, not a target |
| SKIPROOM (triggered) / FOR dungeon | by design: it changes the next room once |
| SKIPROOM (triggered) / FOR turns | by design: it happens at once |
| DAMAGE (triggered) / FOR dungeon | by design: it happens at once |
| DAMAGE (triggered) / FOR turns | by design: it happens at once |
| PAY (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| PAY (triggered) / ALL target | by design: it acts on your own side or your next swing |
| PAY (triggered) / FOR dungeon | by design: it happens at once |
| PAY (triggered) / FOR turns | by design: it happens at once |
| CLEANSE (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| CLEANSE (triggered) / ALL target | by design: it acts on your own side or your next swing |
| CLEANSE (triggered) / FOR dungeon | by design: it happens at once |
| CLEANSE (triggered) / FOR turns | by design: it happens at once |
| IMMUNE (triggered) / PER | by design: it reads its written amount (CASH / DETONATE scale with the store they spend) |
| IMMUNE (triggered) / ALL target | by design: it acts on your own side or your next swing |
| IMMUNE (triggered) / FOR dungeon | by design: a lasting immunity is a passive line (WHILE -> IMMUNE x) |
| BLOCK (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| BLOCK (triggered) / FOR dungeon | by design: block lasts one turn |
| BLOCK (triggered) / FOR turns | by design: block lasts one turn |
| AMPLIFY (passive) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| TAGAS (passive) / PER | by design: not an amount |
| RANK (passive) / PER | by design: not an amount |
| SETCOUNT (passive) / PER | by design: not an amount |
| EXEMPT (passive) / PER | by design: not an amount |
| MUTE (passive) / PER | by design: not an amount |
| IMMUNE (passive) / PER | by design: not an amount |
| CONVERT (passive) / PER | by design: not an amount |
