# Archetypes and the rule map (2026-11-29)

The rule language is close to complete (`RULE_GRID.md`, `RULE_CORPUS.md`). This document is the map for writing content
with it. **Everything starts from the archetypes:** three ways to play each of the four classes. The class trees scale
an archetype up; the general actions accent, modify and use it. Every rule component is placed by which archetype
needs it and how common it should be.

1. **Archetypes:** the 12 ways to play, and what each is made of.
2. **Class trees:** how a tree scales its archetypes (Core, three branches, Rite).
3. **General actions:** how neutral and cross-class content accents an archetype, and the complexity budget (plain but
   strong, or complex but weak).
4. **Families and hooks:** every rule component grouped, and the eight places systems meet.
5. **Bloom:** how a build grows and turns into another as the hero owns more.
6. **Tiers:** every mechanic sorted by how common it should be, with target shares.
7. **Owners:** which system carries what.
8. **The content pass.**

Balance numbers are out of scope; this is about where things go.

## 1. The 12 archetypes

Each class has three archetypes, one per material. The material's event is the archetype's **heartbeat**: gear of that
material fires on it (`ONMATERIAL`: a Bone piece's lines fire when you take a hit) and the class tree's branch for that
material reads it. That is already the shape of the class trees (one branch per material, §2), so cards, items and nodes
all meet on the same 12 identities.

**Currencies are off (2026-11-29).** The material currencies (RAGE, GRAZE, ...) are decoupled from materials and switched
off (`combat.materialCurrencies`); a heartbeat no longer mints anything. The "currency" rows below name the old currency
for reference; the **Coin** hook (§4) is dormant until currencies return as their own system. Tallies of the heartbeat
(`COUNT:ONTAKEHIT`) do what reading a currency used to.

An archetype is defined by: **heartbeat** (the event it lives on), **currency**, **home hooks** (§4), **signature
statuses and stores**, **loop** (how it builds and pays), **verbs it owns**, **its weakness** (what counters it), and
**where it reaches** as it grows.

### Barbarian (mace, STR): pain is power, short heavy chains, Stagger

| | **Wrath** (Bone) | **Executioner** (Iron) | **Victor** (Steel) |
|---|---|---|---|
| Heartbeat / currency | ONTAKEHIT / RAGE | ONHEALTHTHRESHOLD / CRISIS | ONCOMBOEND / TRIUMPH |
| Fantasy | take the hit, pay in blood, hit back harder | big blows that break the foe at its milestones | short chains that end on purpose and bank into the next |
| Home hooks | Blood → Coin → Strike | Foe (HP, stagger) → Strike | Strip (short) → Self |
| Statuses / stores | rattle, temphp | stagger, weaken | stagger, harden |
| Loop | get hit or PAY → RAGE → CASH RAGE / SWING DAMAGE PER MISSINGHP | stack stagger → cross the foe's HP lines → TOPPLE (CASH stagger), execute | STRIP stop at the right slot → GRANT FOR slots SLOT first → a stronger opener next turn |
| Verbs it owns | PAY, ONSELFCOST, ONHPBELOW, ONLETHAL, lifesteal HEAL n% | CASH stagger, DAMAGE vs `TARGET HP<x`, OVERKILL | STRIP stop / repeat, GRANT … SLOT first, ONCOMBOEND |
| Weakness | burst (no time to build), TAKEN-capped foes, heals muted | IMMUNE stagger, high-HP foes | long-strip foes that punish waits, STRIP skip (Jam) |
| Reaches | Rules: `REWRITE ENEMY GATE INTO NONE` (berserk), World: DAMAGE PER CLEARED | Rivalry: PURGE harden; World: KILLS | Dice: MARGIN payoffs; Tempo: RETRIGGER |

### Warrior (sword, AGI): guard into tempo, clean sequences, Guard (harden)

| | **Cadence** (Bronze) | **Bulwark** (Gold) | **Flow** (Mithril) |
|---|---|---|---|
| Heartbeat / currency | ONTURN / BEAT | ONSLOW / DRAG | ONCONSECUTIVEATTACK / STREAK |
| Fantasy | rhythm: every turn counts, haste builds | the wall: slow them, take nothing, punish | never break the chain |
| Home hooks | Strip (time) → Self (haste) | Self (guard) → Foe (control) | Strip → Dice (reliability) |
| Statuses / stores | haste, focus | slow, stun, harden, fortify, ward | harden, STREAK |
| Loop | ONTURN EVERY n → haste → more turns → more BEAT | slow / stun → harden → REFLECT, TAKEN, ARMOR → cash Guard into damage (RIPOSTE) | HITSTREAK → COMBO bands → EXEMPT STREAK → RETRIGGER opener / finisher |
| Verbs it owns | ONTURN EVERY, GRANT FOR turns, SPEED, haste | REFLECT (thorns), TAKEN, ARMOR, IMMUNE, ward | GRANT COMBO / HIT, ADVANTAGE, EXEMPT, RETRIGGER, ONCOMBO |
| Weakness | stagger and slow on you, short fights | PURGE harden, pierce, MUTE BODY | a missed roll, DISADVANTAGE, STRIP skip |
| Reaches | Rules: COOLDOWN-shaped lines; World: ward per room | Rivalry: MUTE (disarm), STEAL harden back | Weave: EXEMPT, REWRITE GATE |

### Rogue (dagger, TEC): crits, many quick hits, kills, Bleed

| | **Precision** (Glass) | **Shade** (Shadow) | **Bounty** (Obsidian) |
|---|---|---|---|
| Heartbeat / currency | ONCRITICAL / GRAZE | ONATTACK / SWING | ONKILL / TROPHY |
| Fantasy | the perfect strike: widen the crit range, make it count | a flurry: many small hits, expose and set up | the hunter: bleed and poison them out, profit from kills |
| Home hooks | Dice → Strike | Strike (multi) → Foe (expose) | Foe (DoT) → World (kills) |
| Statuses / stores | mark, brittle, loaded | expose, haste | bleed, poison |
| Loop | CRITFACE, NEXTROLL → crit → GRAZE → GRANT CRIT / brittle → bigger crits | multi-hit → ONEACHHIT → expose / bleed per hit → FAN OF KNIVES payoffs | bleed / poison ticks → ONTICK → execute → ONKILL → spread (APPLY … RANDOM), TROPHY, FIND |
| Verbs it owns | CRITFACE, NEXTROLL, ONNATURALROLL, GRANT CRIT | MULTIHIT, ONEACHHIT, ONDODGE, haste | ONTICK, ONKILL, DAMAGE PER OVERKILL, STEAL, FIND, SKIPROOM |
| Weakness | IMMUNE crit-ish (brittle purged), a cold streak | armor (many small hits), REFLECT per hit | IMMUNE bleed, CLEANSE, single big foes |
| Reaches | Weave: SHUFFLE (trickster); Rivalry: FOE reads | Rivalry: STEAL, PURGE | World: loot and scouting |

### Wizard (wand, INT): composition, the long strip, AMP, Burn

| | **Weave** (Willow) | **Lens** (Silver) | **Sigil** (Crystal) |
|---|---|---|---|
| Heartbeat / currency | ONCOMBO / CHAIN | ONFOCUS / LENS | ONCONNECT / CONTACT |
| Fantasy | the long strip: each card feeds the next, echoes and loops | clarity: bend the dice and see the turn coming | the spell: burn and status chains, conversions, area |
| Home hooks | Strip → Rules | Self (focus) → Dice | Foe (burn) → Rules (conversion) |
| Statuses / stores | burn, CHAIN | focus, resist | burn, acid, expose |
| Loop | ECHO / RETRIGGER next → GRANT FOR slots RAMP → RELEASE at Close → STRIP loop | focus → HIT / COMBO nudges → NEXTROLL → focus cashes into AMP | APPLY burn → ONSTATUSAPPLY chains → CONVERT → DETONATE, APPLY … ALL |
| Verbs it owns | RETRIGGER, RELEASE, GRANT FOR slots, STRIP jump / loop, AFTER | focus, NEXTROLL, ADVANTAGE, CLEANSE, resist | CONVERT, POTENCY, DETONATE, APPLY ALL, ONSTATUSAPPLY |
| Weakness | short fights, STRIP disable, MUTE CARDS | DISADVANTAGE, STEAL focus | IMMUNE burn, PURGE, CLEANSE |
| Reaches | Weave: REWRITE, AMPLIFY (spellcraft) | Rivalry: MUTE; Fate: roll control | World: NEXTROOM AFFIX (shape the room) |

### Hybrids: archetype bridges

A hybrid joins one archetype of each parent: it converts one parent's home hook into the other's, and owns one mechanic
neither parent has alone. The class tree's **Rite** branch is the door (its "Borrowed X" nodes), and each hybrid has one
card (card redesign §3).

| Hybrid | Joins | Bridge | Owns |
|---|---|---|---|
| Warbrute | Wrath / Executioner + Bulwark | Guard → Stagger | stun, REFLECT thorns, TAKEN at low HP |
| Ravager | Executioner + Bounty | Stagger → Bleed, Blood → Strike | execute, OVERKILL carry, ONDEATH |
| Ragecaller | Wrath + Sigil | pain → Burn | acid, `PAY … THEN`, MAXHP sacrifice |
| Duelist | Flow + Precision | dice parity → Guard or Bleed | haste, ONDODGE ripostes, FOE reads |
| Spellblade | Cadence / Bulwark + Weave | replay the Lead → ward | MUTE, IMMUNE FOR turns, AFTER |
| Hexblade | Bounty + Sigil | Bleed ↔ Burn | poison, CONVERT, PASS, ONTICK, SHUFFLE |

## 2. Class trees scale the archetypes

Each class tree is already **Core + three branches (one per archetype) + Rite**. A branch is an archetype's growth path,
and its tier bands map onto the bloom stages (§5):

| Tree part | Bloom stage | Tier of its lines | What it does to the archetype |
|---|---|---|---|
| **Core** (shared by the class) | Seed | Core | the class basics: its status, its store, the starter card's payoff, attribute growth |
| Branch, band 1 | Sprout | Common | the archetype's loop closes: heartbeat → currency → first payoff |
| Branch, band 2 | Branch | Uncommon | one converter to a second hook (a fork: the band's either-or picks choose which hook) |
| Branch, band 3 | Bloom | Rare | an amplifier on the loop (AMPLIFY, RANK, SETCOUNT, MINTBONUS) |
| Branch, capstone | Mutation | Mythic | a rewrite that turns the loop into something else (REWRITE / SHUFFLE / COUNTAS, persistence) |
| **Rite** | Bridge | Uncommon–Rare | the door to the hybrids: reads another class's currency or status |

**Rules for trees:**

- A branch's lines read its own archetype's heartbeat and currency first; other hooks only from band 2.
- Every branch's band 2 offers two either-or picks pointing at **different** second hooks, so two heroes of the same
  archetype can grow apart.
- Capstones name parts other classes' lines also use (ONCRITICAL, ONCONNECT, bleed, burn), so a mutation leads
  somewhere new.

## 3. General actions: accents, and the complexity budget

Everything outside the class trees (neutral cards, cross-class cards, rolled item lines, enemy and room lines) is
**general**. General content never defines an archetype; it **accents** one (more of what it does), **modifies** it (a
different shape of the same loop) or **uses** it (pays out what it built). So a general line reads a **hook**, not a
class: `PER TARGET DISTINCT` is good for any affliction archetype, `IF HITSTREAK>=3` for any chain, `CASH FULLEST` for
any currency.

| Kind | What it does | Example | Whose |
|---|---|---|---|
| **Plain** | no lines, or one Core line; the best body | a 160% slow hit; `-> ADD harden 1` on a 120% hit | every archetype, as filler that stays good |
| **Accent** | more of a hook any archetype fills | `-> APPLY expose 1`; `WHILE IF HITSTREAK>=3 -> DAMAGE 10%` | archetypes on that hook |
| **Modify** | changes how a loop runs | `ONCOMBO -> RETRIGGER next`; `-> GRANT DAMAGE 30% FOR slots 1 IFTAG payoff` | strip and timing archetypes |
| **Use** | pays out what a loop built | `-> CASH FULLEST 100`, `-> DETONATE 100`, `-> DAMAGE 5% PER TARGET UNITS` | any archetype with a store or status |
| **Engine** | a small loop of its own, or a rewrite | `ONCASH -> REWRITE ITEMS EVENT FROM ONCRITICAL INTO ONCONNECT` | late-game, any |

### The complexity budget

A card (or item) has one power budget, split between its **body** (damage, speed, hits, block) and its **lines**. The
more and rarer the lines, the weaker the body. So the pool always has both: plain cards with great stats, and complex
cards with low damage or speed that make a build work.

| Line tier (§6) | Budget per line | Body left on a card with that one line |
|---|---|---|
| none | 0 | full: the plain card is the strongest body in its role |
| Core | 1 | about 90% |
| Common | 1.5 | about 80% |
| Uncommon | 2 | about 70% |
| Rare | 3 | about 55% |
| Mythic | 4 | about 40% (the line is the card) |

A card's lines add up (cap about 5 points: a card with two Uncommon lines has about 50% body). Items follow the same
idea with their stat lines: a base whose modifier is tier 4–5 rolls fewer or smaller attribute lines. Numbers are
starting points for balance, not fixed.

**What this gives the pool at every size:** with few cards, plain cards and Core lines carry fights; as the pool grows,
an archetype finds the complex cards that complete its loop and gives up raw body for them. A build "evolves" when it
starts trading plain bodies for engine cards.

## 4. Families and hooks

### Families: every rule component, grouped by what it does in play

A rule line is a sentence: **WHEN** (event) + **GATE** + **IF** (condition) **→ VERB OBJECT AMOUNT [PER scale] [target]
[span] [THEN …]**. The grammar pieces (gates, NOT / OR, comparisons, PER, spans, THEN, target words) are glue every
family uses.

| # | Family | About | Events | Verbs and passives | Keys and conditions | Stores | Archetypes that lead it |
|---|---|---|---|---|---|---|---|
| F1 | **Strike** | hitting harder, more, faster | ONCONNECT, ONATTACK, ONFIRSTHIT, ONEACHHIT, ONKILL | DAMAGE (passive and triggered), SWING DAMAGE / AMP / SPEED, GRANT DAMAGE / AMP / MULTIHIT / WEAPONDAMAGE, AMP, MULTIHIT, SPEED | HIT, EXTRAHITS, LENGTH, DEALT, OVERKILL, HITS, DEALTSUM | — | Executioner, Shade, Precision |
| F2 | **Affliction** | statuses on the foe | ONSTATUSAPPLY, ONWEAROFF, ONTICK | APPLY (+ ALL / RANDOM / LOWEST), DETONATE, CONVERT, POTENCY, PURGE | TARGET x, TARGET DISTINCT / UNITS, PER TARGET x | DoT: bleed, burn, poison, acid · control: stun, slow, weaken, mark · tempo: expose, brittle, stagger, rattle | Sigil, Bounty, Executioner, Bulwark |
| F3 | **Guard** | resources on you | ONGAIN, ONLOSE | ADD, SPEND, CLEANSE, STEAL | IF store, PER store | harden, fortify, focus, haste, temphp, ward, resist, loaded, salvage | Bulwark, Lens, Cadence |
| F4 | **Currency** | material mints and cashing them | ONCASH, ONSTOREFULL | ADD (mint), CASH … INTO, MINTBONUS, SETCOUNT, SPEND | FULLEST, SPENT, OVERFLOW, DISTINCT | the 18 mints | all (each archetype has one) |
| F5 | **Fate** | dice and thresholds | ONCRITICAL, ONMISS, ONCRITICALMISS, ONAFTERMISS, ONEVEN, ONODD, ONNATURALROLL, ONROLLVALUE | GRANT HIT / COMBO / CRIT / ACCURACY / ADVANTAGE / DISADVANTAGE, NEXTROLL, CRITFACE, HIT / COMBO / CRIT | ROLL, TOTAL, LASTROLL, MARGIN, HITAT, COMBOAT, CRITAT, CRITS, MISSES | — | Precision, Lens, Flow |
| F6 | **Tempo** | the strip, order and time | ONCOMBO, ONCOMBOEND, ONCONSECUTIVEATTACK, ONTURN, ONSLOW, ONFOCUS | STRIP, RETRIGGER, PLAY, RELEASE, GRANT FOR slots / rolls / turns, TAGAS, AFTER | SLOT, SLOTS, SLOTSLEFT, EXTRASLOTS, STEP, TURN, HITSTREAK, PREV, NEXT, TAG, CLASS | — | Weave, Flow, Cadence, Victor |
| F7 | **Vitality** | HP, cost and survival | ONTAKEHIT, ONEACHHITTAKEN, ONTICKTAKEN, ONHPBELOW, ONHEAL, ONDODGE, ONSELFCOST, ONSUFFER, ONLETHAL, ONDEATH | HEAL, PAY, REFLECT, ARMOR, TAKEN, MAXHP, IMMUNE, EXEMPT | HP, MISSINGHP, MAXHP, ARMOR, AMOUNTPCT, TAKEN, TAKENSUM, HITSTAKEN, OVERHEAL | ward, resist, temphp | Wrath, Bulwark |
| F8 | **Body** | attributes and growth | ONLEVELUP | GRANT STR / AGI / TEC / INT, attribute passives, RANK | STR, AGI, TEC, INT, PRIMARY, class points, RANK:node, LEVEL | — | all (class Core) |
| F9 | **Weave** | rules acting on rules | any (ONCASH, ONSTOREFULL usual) | AMPLIFY, CHARGE, COUNTAS, MUTE, REWRITE, SHUFFLE, THEN | CHARGES, MUTED, TARGET MUTED | — | Weave; every capstone |
| F10 | **Rivalry** | reading and working on the other side | ONENEMYACT, ONSUFFER, ONDODGE | STEAL, PASS, PURGE, MUTE, REWRITE FOE, SHUFFLE FOE | FOE key, PREFIX, value-to-value | — | Bounty, Bulwark, Precision; enemies |
| F11 | **Journey** | rooms, dungeons, loot | ONROOMENTER, ONROOMSCLEARED, ONFIGHTSTART, ONFIGHTEND, ONDUNGEONSTART, ONDUNGEONCLEAR | NEXTROOM, SKIPROOM, FIND, LOOTLEVEL, DROP | DEPTH, ROOMS, ROOMSLEFT, CLEARED, DLEVEL, KILLS, ROOM x, DUNGEON x, REGION x | — | Bounty, Sigil, Wrath; rooms and dungeons |

### Hooks: where systems meet

Synergy is always a line that **reads one hook and writes another**. An archetype's loop runs through its home hooks;
it blooms by reaching more.

| Hook | What it is | Read with | Written with |
|---|---|---|---|
| **Foe** | the target's statuses and HP | TARGET x / DISTINCT / UNITS / HP, ONSTATUSAPPLY, ONTICK, ONWEAROFF | APPLY, DETONATE, PURGE, CONVERT, PASS, DAMAGE |
| **Self** | your resources | IF store, PER store, ONGAIN, ONLOSE | ADD, SPEND, CLEANSE, STEAL |
| **Coin** | material currencies | FULLEST, PER keyword, ONSTOREFULL, ONCASH, OVERFLOW | set earn, ADD keyword, MINTBONUS, SETCOUNT, CASH |
| **Strip** | slots, order, the next card, tags | SLOT, SLOTSLEFT, PREV, NEXT, TAG, ONCOMBO, ONCOMBOEND | STRIP, RETRIGGER, PLAY, GRANT FOR slots, RELEASE, TAGAS |
| **Dice** | rolls and thresholds | ROLL, MARGIN, ONCRITICAL, ONMISS, ONEVEN / ODD | GRANT HIT / COMBO / CRIT / ADVANTAGE, NEXTROLL, CRITFACE |
| **Blood** | your HP and the foe's | HP, MISSINGHP, ONHPBELOW, ONTAKEHIT, ONSELFCOST, OVERHEAL | HEAL, PAY, DAMAGE, REFLECT, MAXHP, TAKEN |
| **Rules** | other lines | CHARGES, MUTED, AMPLIFY SELF | AMPLIFY, CHARGE, MUTE, REWRITE, SHUFFLE, COUNTAS, RANK |
| **World** | the dungeon, rooms, loot | DEPTH, CLEARED, ROOM x, ONROOMENTER, ONDUNGEONSTART | NEXTROOM, SKIPROOM, FIND, LOOTLEVEL |

### The bridge table: one converter per hook pair

Every cell is writable today. General content should fill these on purpose: an archetype blooms by finding a path
through the table from its home hooks.

| from ↓ / to → | Foe | Self | Coin | Strip | Dice | Blood | Rules | World |
|---|---|---|---|---|---|---|---|---|
| **Foe** | `ONSTATUSAPPLY:bleed -> APPLY burn 1` | `ONSTATUSAPPLY:stagger -> ADD harden 1` | `ONTICK:burn -> ADD CHAIN 1` | `IF TARGET stagger>=3 -> STRIP repeat` | `IF TARGET mark -> GRANT CRIT 3 FOR rolls 1` | `ONTICK:bleed -> HEAL 2 HP` | `WHILE IF TARGET DISTINCT>=3 -> AMPLIFY ITEMS 20%` | `ONKILL IF TARGET burn>=5 -> NEXTROOM AFFIX Volatile` |
| **Self** | `IF harden>=3 -> APPLY stagger 2` | `ONGAIN:harden -> ADD fortify 1` | `ONGAIN:focus -> ADD LENS 1` | `IF harden>=2 -> ADD haste 2` | `WHILE -> HIT 1 PER focus` | `ONCASH:harden -> HEAL 5` | `ONGAIN:focus IF focus>=4 -> REWRITE ITEMS IF INTO NONE` | `ONROOMENTER -> ADD ward 1` |
| **Coin** | `ONSTOREFULL:RAGE -> APPLY stagger 3 ALL` | `ONCASH:STREAK -> ADD harden 2` | `ONCASH:GRAZE -> ADD TROPHY 1` | `ONSTOREFULL -> GRANT DAMAGE 50% FOR slots 1` | `ONCASH:LENS -> NEXTROLL 20` | `CASH FULLEST 100 INTO HEAL` | `ONSTOREFULL:CHAIN -> AMPLIFY SETS 25%` | `WHILE -> FIND 1 PER FULLEST` |
| **Strip** | `IF SLOTSLEFT=0 -> APPLY bleed 2` | `-> ADD focus 1 PER SELF SLOT` | `ONCOMBO -> ADD CHAIN 1` | `ONCOMBO IF SLOT=1 -> RETRIGGER finisher` | `ONCOMBOEND -> GRANT ADVANTAGE 1 FOR rolls 1` | `ONCOMBO IF SLOTSLEFT=0 -> HEAL 3` | `ONCOMBO IF SLOTS>=5 -> AMPLIFY TAG:payoff 10%` | `WHILE IF SLOTS>=5 -> LOOTLEVEL 1` |
| **Dice** | `ONNATURALROLL:20 -> APPLY stun 1` | `ONEVEN -> ADD harden 1` | `ONCRITICAL -> ADD GRAZE 1` | `ONCONNECT IF MARGIN>=5 -> RETRIGGER finisher` | `ONMISS IF MARGIN>=-2 -> GRANT COMBO 2 FOR rolls 1` | `ONCRITICAL -> HEAL 10%` | `ONNATURALROLL:20 -> RANK w-cadence 1` | `ONNATURALROLL:20 -> SKIPROOM` |
| **Blood** | `ONSELFCOST -> APPLY burn 1 PER MISSINGHP 20` | `ONTAKEHIT -> ADD harden 1` | `ONTAKEHIT -> ADD RAGE 1` | `WHILE IF HP<50 -> COMBO 2` | `WHILE IF HP<30 -> CRIT 2` | `ONHEAL IF OVERHEAL>=1 -> ADD temphp 1 PER OVERHEAL 10` | `ONHPBELOW:30 ONCE -> REWRITE ENEMY GATE INTO NONE` (enemy enrage) | `WHILE -> DAMAGE 5% PER CLEARED` |
| **Rules** | `IF CHARGES>=3` on an APPLY line | `ONKILL -> CHARGE 1; IF CHARGES>=3 -> ADD focus 2` | `WHILE -> MINTBONUS RAGE 1 PER CHARGES` | `IF MUTED>=1 -> GRANT SPEED 20% FOR turns 2` | `ONCRITICAL -> AMPLIFY SELF 10%` | `IF CHARGES>=5 -> HEAL 20` | `ONCASH -> REWRITE ITEMS EVENT FROM ONCRITICAL INTO ONCONNECT` | `ONDUNGEONSTART -> CHARGE 1 FOR dungeon` |
| **World** | `ONROOMENTER IF ROOM flooded -> APPLY slow 1 ALL` | `ONFIGHTSTART -> ADD ward 1` (dungeon line) | `ONROOMSCLEARED -> ADD TROPHY 2` | `ONDUNGEONSTART -> GRANT COMBO 1 FOR dungeon` | `WHILE IF ROOMSLEFT<=1 -> CRIT 2` | `ONROOMENTER -> HEAL 10` | `ONDUNGEONSTART -> REWRITE ITEMS SPAN FROM fight INTO dungeon` | `ONKILL ONCE -> NEXTROOM ENEMIES -1` |

Most content lines sit on the diagonal (same hook in and out). Converters (off the diagonal) let builds branch; the
**Rules** row and column multiply whatever loop exists.

## 5. Bloom: how a build grows, and turns into another

A build is an archetype's loop through hooks. It grows in five stages, which match the class tree's bands (§2) and the
tiers (§6). As the hero owns more cards, items and nodes, the share of later-stage lines rises.

| Stage | Adds | The player sees | Example (Bounty) | Tier |
|---|---|---|---|---|
| 1. **Seed** | a producer on the home hook | the class's status or store appears | STAB: `-> APPLY bleed 1` | Core |
| 2. **Sprout** | the archetype's heartbeat and payoff | the first loop: build it, cash it | `ONKILL -> ADD TROPHY 2`; `WHILE -> DAMAGE 5% PER TARGET bleed` | Common |
| 3. **Branch** | a converter to a second hook | the loop reaches another system: builds diverge here | `ONTICK:bleed -> HEAL 2 HP` (drain) or `ONKILL -> APPLY bleed 3 RANDOM` (plague) | Uncommon |
| 4. **Bloom** | an amplifier on the loop | the loop multiplies | `ONSTOREFULL:TROPHY -> AMPLIFY ITEMS 20%`, SETCOUNT, RANK | Rare |
| 5. **Mutation** | a rewrite of the loop | the build becomes a different one | `ONCASH -> REWRITE ITEMS STORE FROM bleed INTO burn` (Bounty turns Hexblade) | Mythic |

**Evolution, not just growth:**

- At **Branch**, the second hook decides the build's identity. Bounty → Blood is a drain-tank; Bounty → Foe (spread) is
  a plague; Bounty → World is a treasure hunter (FIND, SKIPROOM).
- At **Mutation**, a rewrite swaps a part of the loop (its event, store or verb), so the build rotates into a
  neighbouring archetype without losing its gear: bleed lines become burn lines, crit lines fire on connect.
- **Enemies and rooms push back** (Rivalry, Journey): MUTE, STEAL, PURGE and IMMUNE break a single-hook build, which
  rewards builds that reached a second hook.

**Content rules that make blooming possible:**

1. **Every archetype has a producer and a payoff on both home hooks at Core or Common.**
2. **Every converter has a return path:** for each A → B converter an archetype can find, there is a B → A or B → C line
   at the same tier or one above, so loops close.
3. **Every archetype reaches every hook by Uncommon,** through its branch, the Rite branch or general content.
4. **General content reads hooks, not classes or cards.** `AMPLIFY TAG:payoff`, `PER TARGET DISTINCT`, `MINTBONUS
   keyword` stay useful as the pool grows; lines naming one card do not.
5. **Rewrites name parts that at least two archetypes' lines use,** so a mutation leads somewhere.
6. **Every hook has a counter** at Common (on ordinary enemies) and at Rare (on elites).

## 6. Tiers: every mechanic sorted by how common it should be

Shares are of all rule lines across all content. Tiers line up with item rarity, tree bands (§2) and the complexity
budget (§3).

| Tier | Share | Role | Where the hero meets it |
|---|---|---|---|
| **Core** | ~40% | class basics: hit, status, store, heal | starters, plain cards, Common items, tree Core |
| **Common** | ~28% | archetype heartbeats, signatures, simple conditions | Common / Uncommon items, branch band 1, most enemy lines |
| **Uncommon** | ~18% | converters, cross-hook reads, timing | Uncommon / Rare items, branch band 2, Rite, sets' cash-ins |
| **Rare** | ~10% | amplifiers, cheat death, steal, world changes | Rare / Epic items, branch band 3, elite enemies, rooms |
| **Mythic** | ~4% | rule rewriting, mutation, big world changes | Legendary items, capstones, bosses, dungeon identities |

### Events

| Tier | Events |
|---|---|
| Core | ONCONNECT (and bare card lines), ONATTACK, ONCRITICAL, ONKILL, ONTAKEHIT, ONCOMBO, WHILE |
| Common | the 12 heartbeats not already Core (ONHEALTHTHRESHOLD, ONCOMBOEND, ONTURN, ONSLOW, ONCONSECUTIVEATTACK, ONFOCUS), ONMISS, ONFIRSTHIT, ONSTATUSAPPLY, ONFIGHTSTART, ONCASH, ONGAIN, ONHPBELOW, ONSELFCOST, ONEACHHIT |
| Uncommon | ONSTOREFULL, ONSUFFER, ONHEAL, ONDODGE, ONWEAROFF, ONLOSE, ONTICK, ONTICKTAKEN, ONEACHHITTAKEN, ONAFTERMISS, ONEVEN, ONODD, ONENEMYACT, ONFIGHTEND, ONROOMENTER, ONROOMSCLEARED |
| Rare | ONNATURALROLL, ONROLLVALUE, ONCRITICALMISS, ONLETHAL, ONDEATH, ONDUNGEONSTART |
| Mythic | ONDUNGEONCLEAR, ONLEVELUP |

### Verbs and passives

| Tier | Triggered | Passive |
|---|---|---|
| Core | APPLY, ADD, HEAL, SWING DAMAGE, GRANT (rolls / fight) | DAMAGE, ARMOR |
| Common | SPEND, CASH, GRANT (slots / turns), REFLECT, DAMAGE, CLEANSE | SPEED, HIT, COMBO, CRIT, STR / AGI / TEC / INT |
| Uncommon | DETONATE, RETRIGGER, STRIP, PLAY, NEXTROLL, CRITFACE, PURGE, PAY, IMMUNE (FOR turns), CHARGE, THEN | AMP, MULTIHIT, TAKEN, POTENCY, MINTBONUS, TAGAS, EXEMPT |
| Rare | RELEASE, STEAL, PASS, MUTE, AMPLIFY, RANK, NEXTROOM, AFTER (as a gate) | MAXHP, IMMUNE, CONVERT, SETCOUNT, RANK, AMPLIFY, MUTE, FIND, LOOTLEVEL, DROP |
| Mythic | REWRITE, SHUFFLE, SKIPROOM, COUNTAS | — |

### Keys, conditions and scales

| Tier | Keys and conditions |
|---|---|
| Core | HP, TARGET status, PER TARGET status, SLOT / SLOTSLEFT (Lead / Close faces), store IF / PER |
| Common | MISSINGHP, STEP, HITSTREAK, TURN, ROLL, TAG, CLASS, PREV / NEXT, STR..INT, PRIMARY, EXTRAHITS, PER WORN |
| Uncommon | MARGIN, HITAT / COMBOAT / CRITAT, LASTROLL, SPENT, AMOUNT / DEALT / TAKEN / AMOUNTPCT, HIT, FULLEST, DISTINCT, TARGET HP, TARGET DISTINCT / UNITS / MISSINGHP, HITS / CRITS / MISSES / HITSTAKEN, PER TAGS, PREFIX, NOT / OR, value-to-value |
| Rare | CHARGES, RANK:node, class points, DEALTSUM / TAKENSUM, KILLS, OVERKILL / OVERHEAL / OVERFLOW, FOE key, MAXHP / ARMOR keys, MUTED, DEPTH / CLEARED / ROOMSLEFT, ROOM / DUNGEON / REGION, PER QUALITY |
| Mythic | LEVEL, DLEVEL, ROOMS, TARGET MUTED, FIND key |

### Gates and glue

| Tier | Glue |
|---|---|
| Core | none (most lines are plain) |
| Common | ONCE, CHANCE, EVERY, AND |
| Uncommon | LIMIT, COOLDOWN, ONCE PER TURN / SWING, FOR turns, THEN, OR |
| Rare | AFTER, ONCE PER DUNGEON, NOT, target words (ALL / RANDOM / LOWEST), FOR dungeon |
| Mythic | FOE on REWRITE / SHUFFLE |

### Statuses, stores and currencies

| Tier | Foe statuses | Your stores | Currencies |
|---|---|---|---|
| Core | the class statuses: stagger, slow, bleed, burn | harden, focus | — (each archetype's currency is Common, its heartbeat's tier) |
| Common | expose, weaken, mark, rattle | fortify, haste, temphp | the 12 archetype currencies |
| Uncommon | brittle, poison, stun | ward, resist | the six neutral currencies (GRIT, ENIGMA, ODDITY, OMEN, KINDLING, FRAY) |
| Rare | acid | loaded, salvage | — |

## 7. Owners: which system carries what

| Owner | Job | Tiers | Notes |
|---|---|---|---|
| **Class cards** | define the archetype: its producer, heartbeat cause and payoff | Core–Uncommon; one Rare per archetype | cards cannot hear off-swing events; one to three lines |
| **General cards** | accent, modify, use (§3); plain cards with great bodies | Core–Rare, budget-priced | read hooks, not classes |
| **Items** (base modifiers) | one fixed line; base tier = line tier (1 Core … 5 Mythic pair) | all | the shape in `BASE_MODIFIERS_2026-11-17.md` |
| **Items** (rolled lines) | listeners and converters for any archetype | rarity gates the tier (a Common item rolls Core / Common lines) | mostly general |
| **Material sets** | the archetype's currency: earn on the heartbeat, pay out by CASH | Common (earn), Uncommon (cash), Rare (set bonuses) | one set per archetype, plus six neutral |
| **Class trees** | scale the three archetypes (§2) | Core → Mythic by band | Rite opens the hybrids |
| **Enemies** | counters and pressure on one hook | Common → Mythic (bosses) | the mirror: they play cards too |
| **Rooms** | local rules for one fight (`enemyRules`, `heroRules`) | Uncommon–Rare | Journey, Affliction |
| **Dungeons** | a dungeon-long twist (`heroRules` on the identity) | Rare–Mythic | Journey, Weave |

### Target mix per archetype's pool

| Share | What |
|---|---|
| ~45% | the archetype's home hooks (class cards, its branch, its set) |
| ~20% | general content it uses (payouts, expose, heal, plain cards) |
| ~20% | bridges to the other hooks: at least one line per hook by Uncommon |
| ~15% | hybrid lines with partner archetypes (Rite, hybrid cards) |

## 8. The content pass

Work archetype by archetype, in this order, so each step has what the next needs:

1. **Seeds (Core):** each class's Core: status, store, starter, plain cards, tier-1 base modifiers.
2. **Heartbeats (Common):** for each of the 12 archetypes: the card that causes its heartbeat, its set's earn, branch
   band 1 (the loop closes), its first payoff.
3. **Bridges (Uncommon):** branch band 2's either-or picks (two different second hooks), Rite nodes, general converters
   filling the bridge table, the return paths (rule 2).
4. **Blooms (Rare):** one amplifier per archetype loop; elite enemy counters; room lines.
5. **Mutations (Mythic):** capstones, Legendary pieces, bosses and dungeon identities; each rewrite points at a
   neighbouring archetype (rule 5).
6. **General pool, budget-priced (§3):** plain, accent, modify, use and engine cards across the tiers, reading hooks.
7. **Counters (all tiers):** a Common and a Rare counter for every hook (rule 6).

After each step, the new lines go into the content data (and `rule-corpus.json` where they test the grammar), and the
distribution is checked against the shares above.

## 9. Open

- **A machine-readable taxonomy.** Encode archetypes, families, hooks and tiers as data, so a report can count content
  lines by archetype, hook, tier and owner against these targets, and the linter can flag a line above its owner's tier
  (a Common item rolling a Mythic verb).
- **Budget in the data.** The complexity budget (§3) is design; cards and bases do not carry it yet.
- **Tier gates in the item roller.** Rolled lines do not yet filter by their tier.
- **Current trees against §2.** The existing branches already follow the archetypes; their bands have not been checked
  against the stage-and-tier table.
- **Remaining grammar gaps** (`RULE_GAP_REVIEW_2026-11-29.md` groups B and C) sit mostly at Rare / Mythic: status
  duration, immediate extra actions, persistence past the dungeon, choose-one, enemy phases.
