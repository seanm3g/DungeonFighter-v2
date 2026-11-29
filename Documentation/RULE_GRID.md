# Rule grid

Generated from the code by `DF.exe RULEREF` (`Code/Combat/Rules/RuleGrid.cs`); do not edit by hand.
Every "no" cell carries a decision (`RuleGrid.Decisions`): by design, or a gap. `RuleWiringTests` fails on
an undecided cell, so a new event, verb or modifier has to be decided for every owner.

513 cells: 399 yes, 114 no (14 gaps, 0 undecided).

## Events by owner

| | Card | Item | Skill | Enemy | Room |
|---|---|---|---|---|---|
| ONCONNECT | yes | yes | yes | yes | yes |
| ONATTACK | yes | yes | yes | yes | yes |
| ONFIRSTHIT | yes | yes | yes | yes | yes |
| ONKILL | yes | yes | yes | yes | yes |
| ONHEALTHTHRESHOLD | yes | yes | yes | yes | yes |
| ONCRITICAL | yes | yes | yes | yes | yes |
| ONMISS | yes | yes | yes | yes | yes |
| ONCRITICALMISS | yes | yes | yes | yes | yes |
| ONAFTERMISS | yes | yes | yes | yes | yes |
| ONEVEN | yes | yes | yes | yes | yes |
| ONODD | yes | yes | yes | yes | yes |
| ONNATURALROLL | yes | yes | yes | yes | yes |
| ONROLLVALUE | yes | yes | yes | yes | yes |
| ONFOCUS | yes | yes | yes | yes | yes |
| ONTAKEHIT | no | yes | yes | yes | yes |
| ONCOMBO | yes | yes | yes | yes | yes |
| ONCOMBOEND | yes | yes | yes | yes | yes |
| ONCONSECUTIVEATTACK | yes | yes | yes | yes | yes |
| ONTURN | no | yes | yes | yes | yes |
| ONSLOW | yes | yes | yes | yes | yes |
| ONROOMSCLEARED | yes | yes | yes | no | no |
| ONSTATUSAPPLY | yes | yes | yes | yes | yes |
| ONCASH | yes | yes | yes | yes | yes |
| ONSTOREFULL | yes | yes | yes | yes | yes |
| ONSELFCOST | yes | yes | yes | yes | yes |
| ONENEMYACT | no | yes | yes | yes | yes |
| ONGAIN | yes | yes | yes | yes | yes |
| ONSUFFER | no | yes | yes | yes | yes |
| ONHPBELOW | yes | yes | yes | yes | yes |
| ONHEAL | yes | yes | yes | yes | yes |
| ONDODGE | no | yes | yes | yes | yes |
| ONLOSE | yes | yes | yes | yes | yes |
| ONWEAROFF | yes | yes | yes | yes | yes |
| ONFIGHTSTART | no | yes | yes | yes | yes |
| ONEACHHIT | yes | yes | yes | yes | yes |
| ONEACHHITTAKEN | no | yes | yes | yes | yes |
| ONLETHAL | no | yes | yes | yes | yes |
| ONFIGHTEND | no | yes | yes | no | no |
| ONROOMENTER | no | yes | yes | no | no |
| ONTICK | no | yes | yes | yes | yes |
| ONTICKTAKEN | no | yes | yes | yes | yes |

## Verbs by owner

| | Card | Item | Skill | Enemy | Room |
|---|---|---|---|---|---|
| ADD (triggered) | yes | yes | yes | yes | yes |
| APPLY (triggered) | yes | yes | yes | yes | yes |
| HEAL (triggered) | yes | yes | yes | yes | yes |
| REFLECT (triggered) | yes | yes | yes | yes | yes |
| SPEND (triggered) | yes | yes | yes | yes | yes |
| PURGE (triggered) | yes | yes | yes | yes | yes |
| STEAL (triggered) | yes | yes | yes | yes | yes |
| PASS (triggered) | yes | yes | yes | yes | yes |
| GRANT (triggered) | yes | yes | yes | yes | yes |
| SWING (triggered) | yes | yes | yes | yes | yes |
| NEXTROLL (triggered) | yes | yes | yes | yes | yes |
| CRITFACE (triggered) | yes | yes | yes | yes | yes |
| STRIP (triggered) | yes | yes | yes | no | no |
| RETRIGGER (triggered) | yes | yes | yes | yes | yes |
| PLAY (triggered) | yes | yes | yes | yes | yes |
| CASH (triggered) | yes | yes | yes | yes | yes |
| DETONATE (triggered) | yes | yes | yes | yes | yes |
| RELEASE (triggered) | yes | yes | yes | no | no |
| AMPLIFY (triggered) | yes | yes | yes | no | no |
| CHARGE (triggered) | yes | yes | yes | yes | yes |
| RANK (triggered) | yes | yes | yes | no | no |
| MUTE (triggered) | yes | yes | yes | yes | yes |
| DAMAGE (passive) | yes | yes | yes | yes | yes |
| ARMOR (passive) | yes | yes | yes | yes | yes |
| SPEED (passive) | yes | yes | yes | yes | yes |
| HIT (passive) | yes | yes | yes | yes | yes |
| COMBO (passive) | yes | yes | yes | gap | gap |
| CRIT (passive) | yes | yes | yes | yes | yes |
| AMP (passive) | yes | yes | yes | no | no |
| MULTIHIT (passive) | yes | yes | yes | gap | gap |
| STR (passive) | yes | yes | yes | no | no |
| TAKEN (passive) | no | yes | yes | yes | yes |
| MAXHP (passive) | no | yes | yes | no | no |
| POTENCY (passive) | no | yes | yes | gap | gap |
| DROP (passive) | no | yes | yes | no | no |
| MINTBONUS (passive) | no | yes | yes | no | no |
| AMPLIFY (passive) | yes | yes | yes | no | no |
| TAGAS (passive) | no | yes | yes | no | no |
| RANK (passive) | no | yes | yes | no | no |
| SETCOUNT (passive) | no | yes | yes | no | no |
| EXEMPT (passive) | no | yes | yes | no | no |
| MUTE (passive) | no | yes | yes | yes | yes |
| IMMUNE (passive) | no | yes | yes | yes | yes |
| CONVERT (passive) | no | yes | yes | yes | yes |

## Verbs by modifier

| | PER | ALL target | FOR dungeon |
|---|---|---|---|
| ADD (triggered) | yes | no | no |
| APPLY (triggered) | yes | yes | gap |
| HEAL (triggered) | yes | no | no |
| REFLECT (triggered) | yes | gap | no |
| SPEND (triggered) | no | no | no |
| PURGE (triggered) | no | gap | no |
| STEAL (triggered) | no | gap | no |
| PASS (triggered) | no | gap | no |
| GRANT (triggered) | yes | no | yes |
| SWING (triggered) | yes | no | no |
| NEXTROLL (triggered) | no | no | no |
| CRITFACE (triggered) | no | no | no |
| STRIP (triggered) | no | no | no |
| RETRIGGER (triggered) | no | no | no |
| PLAY (triggered) | yes | yes | yes |
| CASH (triggered) | yes | yes | yes |
| DETONATE (triggered) | yes | yes | yes |
| RELEASE (triggered) | yes | yes | yes |
| AMPLIFY (triggered) | gap | no | yes |
| CHARGE (triggered) | gap | no | yes |
| RANK (triggered) | no | no | yes |
| MUTE (triggered) | no | no | yes |
| DAMAGE (passive) | yes |  |  |
| ARMOR (passive) | yes |  |  |
| SPEED (passive) | yes |  |  |
| HIT (passive) | yes |  |  |
| COMBO (passive) | yes |  |  |
| CRIT (passive) | yes |  |  |
| AMP (passive) | yes |  |  |
| MULTIHIT (passive) | yes |  |  |
| STR (passive) | yes |  |  |
| TAKEN (passive) | yes |  |  |
| MAXHP (passive) | yes |  |  |
| POTENCY (passive) | yes |  |  |
| DROP (passive) | yes |  |  |
| MINTBONUS (passive) | yes |  |  |
| AMPLIFY (passive) | gap |  |  |
| TAGAS (passive) | no |  |  |
| RANK (passive) | no |  |  |
| SETCOUNT (passive) | no |  |  |
| EXEMPT (passive) | no |  |  |
| MUTE (passive) | no |  |  |
| IMMUNE (passive) | no |  |  |
| CONVERT (passive) | no |  |  |

## Decisions

| Cell | Decision |
|---|---|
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
| STRIP (triggered) / Enemy | by design: enemies have no strip to reorder |
| STRIP (triggered) / Room | by design: enemies have no strip to reorder |
| RELEASE (triggered) / Enemy | by design: enemies have no queued grants to pull |
| RELEASE (triggered) / Room | by design: enemies have no queued grants to pull |
| AMPLIFY (triggered) / Enemy | by design: an enemy has a few lines, write the stronger number instead |
| AMPLIFY (triggered) / Room | by design: an enemy has a few lines, write the stronger number instead |
| RANK (triggered) / Enemy | by design: enemies have no skill tree |
| RANK (triggered) / Room | by design: enemies have no skill tree |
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
| ADD (triggered) / ALL target | by design: ADD is on yourself; APPLY ... ALL puts things on others |
| ADD (triggered) / FOR dungeon | by design: each store has its own span (fight counters, dungeon currencies) |
| APPLY (triggered) / FOR dungeon | gap: a status keeps its own duration; no line sets or extends how long it lasts |
| HEAL (triggered) / ALL target | by design: the hero has no allies |
| HEAL (triggered) / FOR dungeon | by design: it happens at once |
| REFLECT (triggered) / ALL target | gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip |
| REFLECT (triggered) / FOR dungeon | by design: it happens at once |
| SPEND (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| SPEND (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| SPEND (triggered) / FOR dungeon | by design: it happens at once |
| PURGE (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| PURGE (triggered) / ALL target | gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip |
| PURGE (triggered) / FOR dungeon | by design: it happens at once |
| STEAL (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| STEAL (triggered) / ALL target | gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip |
| STEAL (triggered) / FOR dungeon | by design: it happens at once |
| PASS (triggered) / PER | by design: moves read their written amount (`all` for everything) |
| PASS (triggered) / ALL target | gap: target words (ALL / RANDOM / LOWEST) work on APPLY only; no area damage or area strip |
| PASS (triggered) / FOR dungeon | by design: it happens at once |
| GRANT (triggered) / ALL target | by design: the hero has no allies |
| SWING (triggered) / ALL target | by design: SWING is this swing; GRANT covers later spans |
| SWING (triggered) / FOR dungeon | by design: SWING is this swing; GRANT covers later spans |
| NEXTROLL (triggered) / PER | by design: not an amount |
| NEXTROLL (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| NEXTROLL (triggered) / FOR dungeon | by design: it happens at once |
| CRITFACE (triggered) / PER | by design: not an amount |
| CRITFACE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| CRITFACE (triggered) / FOR dungeon | by design: CRITFACE lasts the fight; GRANT CRIT n FOR dungeon covers longer |
| STRIP (triggered) / PER | by design: not an amount |
| STRIP (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| STRIP (triggered) / FOR dungeon | by design: it happens at once |
| RETRIGGER (triggered) / PER | by design: not an amount |
| RETRIGGER (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| RETRIGGER (triggered) / FOR dungeon | by design: it happens at once |
| AMPLIFY (triggered) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| AMPLIFY (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| CHARGE (triggered) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| CHARGE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| RANK (triggered) / PER | by design: not an amount |
| RANK (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| MUTE (triggered) / PER | by design: not an amount |
| MUTE (triggered) / ALL target | by design: it acts on your own side (or names its own target) |
| AMPLIFY (passive) / PER | gap: AMPLIFY / CHARGE take no PER (a boost that scales with a count) |
| TAGAS (passive) / PER | by design: not an amount |
| RANK (passive) / PER | by design: not an amount |
| SETCOUNT (passive) / PER | by design: not an amount |
| EXEMPT (passive) / PER | by design: not an amount |
| MUTE (passive) / PER | by design: not an amount |
| IMMUNE (passive) / PER | by design: not an amount |
| CONVERT (passive) / PER | by design: not an amount |
