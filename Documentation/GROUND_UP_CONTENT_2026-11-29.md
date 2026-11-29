# Ground-up content (draft, 2026-11-29)

The content is rebuilt from the archetypes (`RULE_TAXONOMY_2026-11-29.md`): starting kits, class cards, class trees, gear
lines and enemy counters, for all four classes. Materials are triggers and currencies are off (`RULE_WIRING.md`). Nothing
here is in the game data yet. Every line passes `DF.exe RULECHECK Documentation/groundup/<class>.json` (it parses and its
owner may use it). Numbers are starting points, not balance.

## 1. The template (every class)

### Starting kit

| When | What | Why |
|---|---|---|
| Level 1 | the class weapon with its **starter card** (the class status or store: 1 anywhere, more at Close) and one **plain card** (no lines, best body) | the first lesson: your status, and a card that is just good |
| Class point tier 1 | the class **glue card** (a cheap setup) | a second link for the strip |
| Tiers 2–4 | one **heartbeat card** per archetype, one per tier | each archetype is shown once by about level 5 |
| Loot | each archetype's payoff and engine cards (weapon actions), gear of its material | the archetype grows from what drops |

### Class cards (12 per class)

| Slot | Count | Shape | Budget (body left) |
|---|---|---|---|
| Starter | 1 | the class status, Lead / Close faces | Core lines, ~90% |
| Plain | 1 | no lines | 100%: the strongest body in its role |
| Glue | 1 | one Core line | ~90% |
| Per archetype: heartbeat cause | 3 | the card that makes the archetype's material event happen, or rides it | Common, ~80% |
| Per archetype: payoff | 3 | cashes what the archetype built | Common, ~80% |
| Per archetype: engine | 3 | a small loop, a strip trick or chain support; weak body | Uncommon, ~60–70% |

Hybrid cards (one per hybrid) and the general pool (neutral cards: plain, accent, modify, use, engine, chain) come next.

### Class tree (29 nodes)

Rule lines only (no coded nodes). Branches are named by material, so `ONMATERIAL` on a branch node fires on that
material's event. Tier gates are today's (`SkillTreesConfig.TierPointGates`).

| Part | Tiers (class points needed) | Nodes | Bloom stage | Tier of its lines |
|---|---|---|---|---|
| Core | t0–t10 (free) | 7: root attribute, weapon tag, class-status payoff, a defence, a kill reward, **chain discipline**, a status chain | Seed | Core |
| Each archetype: band 1 | t11 (10) | 2 parallel, rank 3: the heartbeat's first payoff and its defence or support | Sprout | Common |
| band 2 | t15 (18) | 2 either-or: the heartbeat into two **different** second hooks | Branch | Uncommon |
| band 3 | t17 (40) | 1, rank 3: an amplifier on the archetype's lines | Bloom | Rare |
| capstone | t19 (70) | 1: a rewrite or rule-bend that turns the archetype into something else | Mutation | Mythic |
| Rite | t13 (10), t18 (55) | 3 either-or doors (one per other class) + 1 kinship node | Bridge | Uncommon–Rare |

### Gear (per material, 5 lines)

Each material's lines are written on `ONMATERIAL`, so the material is its archetype's heartbeat on any slot. Tiers 1–5
follow the base-modifier ladder (5 = a pair whose halves feed each other). Base modifiers never grant a stat bonus; a
line that does is marked as a rolled line.

### Enemy counters (2 per archetype)

A Common counter that tests the archetype's heartbeat and a Rare one that shuts it off for a while, so a one-loop build
needs a second hook.

## 2. Chain length: guaranteeing the combo, 5 to 10 actions

Today the combo roll needs 14 at slot 1 and 1 more per slot after it (capped at 20: from slot 7 only a natural 20
continues). Strip slots come from the level cap (3 at L10, 5 at L25, 8 at L90), class upgrades and gear slots, which
bypass the cap. Unsupported, a chain reaches 3 actions 10% of the time and 5 actions 0.5%: long combos do not happen.

Builds now carry **chain support** in four kinds. Each is a lever content hands out, and the totals are capped so 5 is
regular for a build that invests and 10 stays rare:

| Lever | Grammar | Where it comes from |
|---|---|---|
| **Steady** (flat combo bonus) | `GRANT COMBO n FOR rolls k [UNTILMISS]`, `WHILE -> COMBO n` | chain cards (MARCH, SHADOWSTEP), Mithril / Shadow / Willow rolled lines, Lens (`COMBO 1 PER focus 2`) |
| **Depth** (offsets the climb per slot) | `WHILE -> COMBO 1 PER STEP [d]` | every class's Core *Unrelenting* (+1 per two links); Flow's capstone *Endless Form* (+1 per link: the climb is cancelled) |
| **Save** (a miss does not end the chain) | `WHILE IF store -> EXEMPT COMBO` + `ONMISS -> SPEND store 1` | Flow's *Hold the Line* (spend Focus); other saves come from general gear |
| **Length** (more strip slots) | `WHILE -> STRIPSLOT n` (new, 2026-11-29: slots past the level cap) and gear slot lines | Weave's *Bent Bough* (rank 2); Legendary gear; the absolute maximum is 10 |
| **Replays** (more actions in a row without a roll) | `RETRIGGER`, `PLAY`, `STRIP loop / repeat` | ENCORE, RALLY, ECHO, METRONOME, Infinite Loop |

Chance per turn that a chain reaches n actions (d20 against today's thresholds):

| Support | 3 | 5 | 7 | 10 |
|---|---|---|---|---|
| none | 10.5% | 0.5% | 0.0% | 0.0% |
| any build with Core *Unrelenting* and a small grant (+2, +1 per two links) | 18.0% | 2.5% | 0.3% | 0.0% |
| chain-focused, mid game (+4, +1 per link, 20% saves) | 41.0% | 16.8% | 6.9% | 2.2% |
| **dedicated long build, late game (+6, +1 per link, 35% saves): the target** | **59.7%** | **35.6%** | **21.3%** | **11.1%** |
| over the cap (+8, +1 per link, 50% saves) | 76.6% | 58.6% | 44.9% | 32.7% |

So a full long-chain build should total about +6 steady, +1 per link of depth and a third of misses saved. Past +8 a
10-action chain becomes routine; the budget keeps the combined steady bonus from one build near +6. Replays add actions on
top without rolls, which is how short-chain archetypes (Victor) still reach 5 actions in a turn.

| Archetype length | Archetypes | Reach |
|---|---|---|
| Long (6–10) | Flow, Weave (+ Lens), Shade | 10 with full support |
| Medium (4–6) | Cadence, Bulwark, Precision, Bounty, Lens, Sigil | 5 regularly with a long-chain splash |
| Short (2–4), wide | Wrath, Executioner, Victor | big actions; replays (ENCORE) add actions in a turn |

**Not done yet:** the absolute maximum of 10 is set in this worktree's balance patch file (`over-v63.json`, gitignored),
not committed; the general pool still needs its chain cards and save gear (e.g. a Rare *Second Wind*: `WHILE IF ward>=1 ->
EXEMPT COMBO` + `ONMISS -> SPEND ward 1`).

## Barbarian (mace, STR): pain is power, short heavy chains, Stagger

Chains: short (2–4); Victor ends chains early on purpose and replays them (ENCORE).

### Cards

| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Does |
|---|---|---|---|---|---|---|
| **CRUSH** | core | starter payoff | 100% / 1.0 | Core | `-> APPLY stagger 1` · `IF SLOTSLEFT=0 -> APPLY stagger 2` | Stagger the foe; more at Close |
| **BRUTE SWING** | core | plain payoff | 160% / 1.4 | — | none | just a big hit |
| **SHOVE** | core | setup | 60% / 0.6 | Core | `-> APPLY rattle 1` | Rattle the foe (its rolls fall) |
| **BLOOD OATH** | wrath | setup | 70% / 0.7 | Common | `-> PAY 5% THEN GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff` · `ONSELFCOST -> ADD temphp 5` | Pay HP to empower your next Payoff; paying shields you |
| **RETALIATE** | wrath | payoff | 120% / 1.2 | Common | `-> SWING DAMAGE 2% PER COUNT:ONTAKEHIT` · `IF HP<50 -> SWING DAMAGE 30%` | Hits harder for every hit you took this fight, more below half HP |
| **SCAR TISSUE** | wrath | engine | 50% / 0.8 | Uncommon | `-> ADD temphp 10` · `ONGAIN:temphp -> APPLY rattle 1` | Gain a shield; each shield gained rattles the foe |
| **SUNDERING BLOW** | executioner | setup | 80% / 0.8 | Common | `-> APPLY stagger 2` · `IF TARGET HP<50 -> APPLY weaken 1` | Heavy Stagger; weakens a foe below half |
| **HEADSMAN** | executioner | payoff | 140% / 1.5 | Common | `-> CASH stagger 100` · `IF TARGET HP<25 -> SWING DAMAGE 100%` | Cash the Stagger; doubles on a foe below a quarter |
| **BREAK POINT** | executioner | engine | 60% / 0.9 | Uncommon | `-> APPLY stagger 1` · `ONHEALTHTHRESHOLD -> RETRIGGER finisher` | When its hit breaks a health milestone, your finisher plays |
| **SLAM DOWN** | victor | sequence | 70% / 0.7 | Common | `ONCOMBO -> STRIP stop` · `ONCOMBO -> GRANT DAMAGE 50% FOR slots 1 SLOT first` | End the chain here and bank +50% for the next opener |
| **TRIUMPH** | victor | payoff | 130% / 1.3 | Common | `-> SWING DAMAGE 10% PER STEP` · `IF SLOTSLEFT=0 -> ADD harden 2` | Hits harder the deeper the chain; at Close, guard |
| **ENCORE** | victor | engine | 60% / 0.8 | Uncommon | `ONCOMBOEND -> RETRIGGER opener` | When the chain ends, your opener plays again |

Unlocks: CRUSH and BRUTE SWING at level 1; SHOVE at class tier 1; BLOOD OATH (Wrath), SUNDERING BLOW (Executioner),
SLAM DOWN (Victor) at tiers 2, 3 and 4. Payoffs and engines drop as weapon actions.

### Tree

**Core (t0–t10)**

| Node | Where | Line | Does |
|---|---|---|---|
| Might | t0, rank 5 | `WHILE -> STR 2` | STR |
| Heavy Hands | t2 | `WHILE IF WEAPON mace -> TAGAS barbarian` | Mace cards count as Barbarian cards |
| Bruiser | t4, rank 3 | `WHILE IF TARGET stagger>=3 -> DAMAGE 5%` | Damage vs a well-staggered foe |
| Thick Skull | t6, rank 3 | `WHILE IF HP<50 -> TAKEN -5%` | Take less below half HP |
| Momentum | t8 | `ONKILL -> ADD temphp 10` | A kill shields you |
| Unrelenting | t9 | `WHILE -> COMBO 1 PER STEP 2` | +1 to combo rolls per two links (the climb per slot is halved) |
| Stagger Lock | t10 | `ONSTATUSAPPLY:stagger EVERY 3 -> APPLY rattle 1` | Every third Stagger also rattles |

**Wrath: Bone branch (heartbeat: you take a hit)**

| Node | Where | Line | Does |
|---|---|---|---|
| Hurt Back | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT DAMAGE 5% FOR rolls 1` | Each hit taken: next roll hits harder |
| Thick Hide | band 1 (t11, rank 3) | `ONMATERIAL EVERY 2 -> ADD temphp 3` | Every second hit taken: a shield |
| Spite | band 2 (t15), or Bloodthirst | `ONMATERIAL -> APPLY stagger 1` | Each hit taken staggers the foe (Blood to Foe) |
| Bloodthirst | band 2 (t15), or Spite | `ONCONNECT IF HP<50 -> HEAL 5%` | Below half HP your hits heal (Blood to Blood) |
| Wrath Unbound | band 3 (t17, rank 3) | `WHILE IF HP<50 -> AMPLIFY SKILLS 10%` | Below half HP your skill lines are stronger |
| Undying Rage | capstone (t19) | `ONLETHAL ONCE -> HEAL 20 THEN REWRITE SKILLS GATE INTO NONE` | Cheat death once; then your skill lines lose every limit |

**Executioner: Iron branch (heartbeat: the foe crosses a health milestone)**

| Node | Where | Line | Does |
|---|---|---|---|
| Fault Lines | band 1 (t11, rank 3) | `ONMATERIAL -> APPLY stagger 1` | Each foe milestone: Stagger |
| Crushing Weight | band 1 (t11, rank 3) | `WHILE -> DAMAGE 1% PER TARGET stagger` | Damage per Stagger on the foe |
| Break the Line | band 2 (t15), or Trophy Hunter | `ONMATERIAL -> RETRIGGER finisher` | A foe milestone plays your finisher (Foe to Strip) |
| Trophy Hunter | band 2 (t15), or Break the Line | `ONKILL -> GRANT STR 1 FOR dungeon` | Each kill: +1 STR for the dungeon (Foe to World) |
| Headcount | band 3 (t17, rank 3) | `ONKILL -> AMPLIFY SKILLS 5% FOR dungeon` | Each kill: skill lines stronger for the dungeon |
| The Executioner | capstone (t19) | `ONKILL ONCE PER DUNGEON -> REWRITE SKILLS EVENT FROM ONHEALTHTHRESHOLD INTO ONCONNECT FOR dungeon` | After the dungeon's first kill, your milestone lines fire on every hit |

**Victor: Steel branch (heartbeat: your chain ends)**

| Node | Where | Line | Does |
|---|---|---|---|
| Short and Sharp | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT DAMAGE 15% FOR slots 1 SLOT first` | A chain's end banks damage for the next opener |
| Victor's Guard | band 1 (t11, rank 3) | `ONMATERIAL -> ADD harden 1` | A chain's end: Guard |
| Tremor | band 2 (t15), or Fresh Start | `ONMATERIAL -> APPLY stagger 2` | A chain's end staggers (Strip to Foe) |
| Fresh Start | band 2 (t15), or Tremor | `ONMATERIAL -> GRANT COMBO 2 FOR rolls 1` | A chain's end steadies the next roll (Strip to Dice) |
| Victory Lap | band 3 (t17, rank 3) | `ONMATERIAL -> AMPLIFY SKILLS 3%` | Each chain end makes your skill lines stronger this fight |
| Endless Victory | capstone (t19) | `ONMATERIAL EVERY 2 -> REWRITE SKILLS EVENT FROM ONCOMBOEND INTO ONCOMBO` | After two chain ends, your chain-end lines fire on every link |

**Rite (doors to the hybrids)**

| Node | Where | Line | Does |
|---|---|---|---|
| Borrowed Edge | Rite (t13), one of three | `ONCRITICAL -> COUNTAS ONTAKEHIT` | Crits count as hits taken (Rogue door) |
| Borrowed Discipline | Rite (t13), one of three | `ONGAIN:harden -> APPLY stagger 1` | Guard gained staggers (Warrior door) |
| Borrowed Spark | Rite (t13), one of three | `ONSTATUSAPPLY:stagger -> APPLY burn 1` | Stagger also burns (Wizard door) |
| Tribal Kinship | Rite (t18) | `WHILE -> STR 1 PER WORN barbarian` | STR per Barbarian piece worn |

### Gear lines

**Bone** (`ONMATERIAL` = you take a hit)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 2 -> ADD harden 1` | Every second hit taken: Guard |
| tier 2 | `ONMATERIAL -> APPLY rattle 1` | A hit taken rattles the attacker |
| tier 3 | `ONMATERIAL -> REFLECT 5` | Thorns |
| tier 4 | `ONMATERIAL ONCE IF HP<30 -> ADD ward 1` | Once a fight, a hit taken below 30% HP gives a ward |
| tier 5 (pair) | `ONMATERIAL -> ADD temphp 2; ONGAIN:temphp IF temphp>=10 -> APPLY stagger 2` | Hits taken shield you; a big shield staggers |

**Iron** (`ONMATERIAL` = the foe crosses a health milestone)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL -> APPLY stagger 1` | A foe milestone: Stagger |
| tier 2 | `ONMATERIAL -> APPLY expose 1` | A foe milestone: Expose |
| tier 3 | `ONMATERIAL -> APPLY weaken 1 THEN ADD harden 1` | A foe milestone weakens it, then guards you |
| tier 4 | `ONMATERIAL -> PURGE harden all` | A foe milestone strips its Guard |
| tier 5 (pair) | `ONMATERIAL -> APPLY stagger 2 ALL; ONKILL -> DAMAGE 1 PER OVERKILL RANDOM` | Milestones stagger the room; kills carry overkill to another foe |

**Steel** (`ONMATERIAL` = your chain ends)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL -> ADD harden 1` | A chain's end: Guard |
| tier 2 | `ONMATERIAL -> APPLY stagger 1` | A chain's end staggers |
| tier 3 (rolled line) | `ONMATERIAL -> GRANT HIT 1 FOR rolls 2` | A chain's end steadies the next two rolls |
| tier 4 | `ONMATERIAL IF STEP>=3 -> ADD haste 2` | A long chain's end: Haste |
| tier 5 (pair) | `ONMATERIAL -> ADD harden 1; ONGAIN:harden IF harden>=4 -> STRIP repeat` | Chain ends build Guard; deep Guard repeats a card |

### Enemy counters

| Counters | Enemy line | Does |
|---|---|---|
| wrath: Opportunist (Common) | `ONENEMYACT IF FOE HP<50 -> APPLY weaken 1` | Weakens a hero below half HP |
| wrath: Mercy Killer (Rare) | `WHILE IF FOE HP<50 -> MUTE SKILLS` | Silences the hero's skills while the hero is below half HP |
| executioner: Steady (Common) | `ONSUFFER:stagger EVERY 3 -> CLEANSE stagger` | Shrugs off Stagger every third time |
| executioner: Last Stand (Rare) | `ONHPBELOW:25 ONCE -> HEAL 15 THEN ADD ward 2` | At a quarter HP heals and wards |
| victor: Braced (Common) | `ONENEMYACT IF FOE STEP>=3 -> ADD harden 2` | Guards when the hero's chain runs long |
| victor: Disrupter (Rare) | `ONFIRSTHIT -> MUTE TAG:payoff FOR turns 2` | Its first hit silences the hero's Payoff cards for two turns |

## Warrior (sword, AGI): guard into tempo, clean sequences, Guard (harden)

Chains: Flow is the longest chain in the game (to 10): its capstone cancels the climb per slot.

### Cards

| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Does |
|---|---|---|---|---|---|---|
| **STRIKE** | core | starter payoff | 100% / 1.0, high block | Core | `-> ADD harden 1` · `IF SLOTSLEFT=0 -> ADD harden 2` | Guard; more at Close |
| **LONG CUT** | core | plain payoff | 150% / 1.3 | — | none | just a big hit |
| **GUARD UP** | core | setup | 60% / 0.6 | Core | `-> ADD fortify 1` | Fortify |
| **QUICKSTEP** | cadence | setup | 70% / 0.6 | Common | `-> ADD haste 1` · `IF haste>=3 -> GRANT SPEED 20% FOR turns 2` | Haste; with 3+ Haste, faster for two turns |
| **DRUMBEAT** | cadence | payoff | 120% / 1.1 | Common | `-> SWING DAMAGE 3% PER TURN` | Hits harder every turn the fight goes on |
| **METRONOME** | cadence | engine | 60% / 0.8 | Uncommon | `ONCOMBO IF TURN>=4 -> RETRIGGER next` | From turn 4, its link replays the next card |
| **HAMSTRING** | bulwark | setup | 70% / 0.7 | Common | `-> APPLY slow 1` · `ONSLOW -> ADD harden 1` | Slow the foe; slowing it guards you |
| **RIPOSTE** | bulwark | payoff | 110% / 1.2 | Common | `-> SWING DAMAGE 10% PER SELF harden` · `IF SLOT=1 -> ADD harden 2` | Hits harder per Guard; at Lead, more Guard |
| **SHIELD WALL** | bulwark | engine | 40% / 1.0, very high block | Uncommon | `-> ADD harden 2` · `ONGAIN:harden -> DAMAGE 5` | Big Guard; gaining Guard strikes back |
| **MARCH** | flow | setup | 70% / 0.7 | Common | `-> GRANT COMBO 2 FOR rolls 3 UNTILMISS` | Steadier links until you miss |
| **FLOWING CUT** | flow | payoff | 115% / 1.0 | Common | `-> SWING DAMAGE 5% PER HITSTREAK` | Hits harder per hit in your streak |
| **RALLY** | flow | engine | 60% / 0.8 | Uncommon | `ONCOMBO IF SLOT=1 -> RETRIGGER finisher` · `ONCOMBO IF SLOTSLEFT=0 -> RETRIGGER opener` | At Lead plays your finisher; at Close replays your opener |

Unlocks: STRIKE and LONG CUT at level 1; GUARD UP at class tier 1; QUICKSTEP (Cadence), HAMSTRING (Bulwark),
MARCH (Flow) at tiers 2, 3 and 4. Payoffs and engines drop as weapon actions.

### Tree

**Core (t0–t10)**

| Node | Where | Line | Does |
|---|---|---|---|
| Agility | t0, rank 5 | `WHILE -> AGI 2` | AGI |
| Bladework | t2 | `WHILE IF WEAPON sword -> TAGAS warrior` | Sword cards count as Warrior cards |
| Guarded Strikes | t4, rank 3 | `WHILE IF harden>=2 -> DAMAGE 5%` | Damage while you hold Guard |
| Plate Drill | t6, rank 3 | `WHILE -> ARMOR 5%` | Armor |
| Discipline | t8 | `ONKILL -> ADD fortify 2` | A kill fortifies you |
| Unrelenting | t9 | `WHILE -> COMBO 1 PER STEP 2` | +1 to combo rolls per two links (the climb per slot is halved) |
| Sentinel | t10 | `ONGAIN:harden EVERY 3 -> ADD haste 1` | Every third Guard gained: Haste |

**Cadence: Bronze branch (heartbeat: your turn starts)**

| Node | Where | Line | Does |
|---|---|---|---|
| Steady Beat | band 1 (t11, rank 3) | `ONMATERIAL EVERY 2 -> ADD haste 1` | Every second turn: Haste |
| War Drum | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT DAMAGE 4% FOR rolls 1` | Each turn: the next roll hits harder |
| Crescendo | band 2 (t15), either-or, or Second Wind | `ONMATERIAL IF TURN>=3 -> APPLY rattle 1` | From turn 3, each turn rattles the foe (Time to Foe) |
| Second Wind | band 2 (t15), either-or, or Crescendo | `ONMATERIAL EVERY 3 -> HEAL 3` | Every third turn heals (Time to Blood) |
| Tempo Master | band 3 (t17, rank 3) | `WHILE IF haste>=2 -> AMPLIFY SKILLS 10%` | With 2+ Haste your skill lines are stronger |
| Perpetual Motion | capstone (t19) | `ONMATERIAL ONCE IF TURN>=5 -> REWRITE SKILLS EVENT FROM ONTURN INTO ONCONNECT` | From turn 5, your turn lines fire on every hit |

**Bulwark: Gold branch (heartbeat: you slow the foe)**

| Node | Where | Line | Does |
|---|---|---|---|
| Pinning Drill | band 1 (t11, rank 3) | `ONMATERIAL -> ADD harden 1` | Each slow: Guard |
| Dead Weight | band 1 (t11, rank 3) | `WHILE IF TARGET slow -> TAKEN -5%` | Take less from a slowed foe |
| Shield Bash | band 2 (t15), either-or, or Spiked Guard | `ONMATERIAL EVERY 3 -> APPLY stun 1` | Every third slow stuns (Guard to Foe) |
| Spiked Guard | band 2 (t15), either-or, or Shield Bash | `ONTAKEHIT IF harden>=1 -> REFLECT 10%` | While guarded, hits taken strike back (Guard to Blood) |
| Phalanx | band 3 (t17, rank 3) | `WHILE IF TARGET slow -> AMPLIFY SKILLS 10%` | Against a slowed foe your skill lines are stronger |
| Immovable | capstone (t19) | `ONMATERIAL ONCE -> REWRITE SKILLS EVENT FROM ONSLOW INTO ONTAKEHIT` | After the first slow, your slow lines fire when you are hit too |

**Flow: Mithril branch (heartbeat: you land consecutive hits)**

| Node | Where | Line | Does |
|---|---|---|---|
| Unbroken Form | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT COMBO 1 FOR rolls 1` | Each consecutive hit steadies the next roll |
| Cutting Rhythm | band 1 (t11, rank 3) | `WHILE -> DAMAGE 1% PER HITSTREAK` | Damage per hit in your streak |
| Flowing Strikes | band 2 (t15), either-or, or Never Falter | `ONMATERIAL IF HITSTREAK>=4 -> RETRIGGER next` | A long streak replays the next card (Strip to Strip) |
| Hold the Line | band 2 (t15), either-or, or Flowing Strikes | `WHILE IF focus>=1 -> EXEMPT COMBO; ONMISS -> SPEND focus 1` | While you hold Focus a miss does not end the combo; each miss spends 1 Focus (Strip to Self) |
| Flow State | band 3 (t17, rank 3) | `WHILE IF HITSTREAK>=3 -> AMPLIFY SKILLS 10%` | With a 3+ streak your skill lines are stronger |
| Endless Form | capstone (t19) | `WHILE -> COMBO 1 PER STEP` | +1 to combo rolls per link: the climb per slot is cancelled |

**Rite (doors to the hybrids)**

| Node | Where | Line | Does |
|---|---|---|---|
| Borrowed Fury | Rite (t13), one of three | `ONTAKEHIT IF harden>=1 -> APPLY stagger 1` | Hit while guarded: Stagger (Barbarian door) |
| Borrowed Edge | Rite (t13), one of three | `ONCRITICAL -> ADD harden 1` | Crits guard you (Rogue door) |
| Borrowed Focus | Rite (t13), one of three | `ONGAIN:harden -> ADD focus 1` | Guard gained focuses you (Wizard door) |
| Martial Kinship | Rite (t18) | `WHILE -> AGI 1 PER WORN warrior` | AGI per Warrior piece worn |

### Gear lines

**Bronze** (`ONMATERIAL` = your turn starts)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 2 -> ADD fortify 1` | Every second turn: Fortify |
| tier 2 | `ONMATERIAL EVERY 3 -> ADD haste 1` | Every third turn: Haste |
| tier 3 | `ONMATERIAL IF TURN>=3 -> APPLY rattle 1` | From turn 3, each turn rattles the foe |
| tier 4 | `ONMATERIAL EVERY 4 -> ADD ward 1` | Every fourth turn: a ward |
| tier 5 (pair) | `ONMATERIAL -> ADD haste 1; ONGAIN:haste IF haste>=3 -> RETRIGGER next` | Turns build Haste; deep Haste replays the next card |

**Gold** (`ONMATERIAL` = you slow the foe)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL -> ADD harden 1` | Each slow: Guard |
| tier 2 | `ONMATERIAL -> APPLY weaken 1` | Each slow weakens |
| tier 3 | `ONMATERIAL -> REFLECT 5` | Each slow deals a little damage |
| tier 4 | `ONMATERIAL EVERY 2 -> APPLY stun 1` | Every second slow stuns |
| tier 5 (pair) | `ONMATERIAL -> ADD harden 1; ONGAIN:harden IF harden>=4 -> APPLY slow 1` | Slows guard you; deep Guard slows again |

**Mithril** (`ONMATERIAL` = you land consecutive hits)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 2 -> ADD harden 1` | Every second consecutive hit: Guard |
| tier 2 | `ONMATERIAL EVERY 3 -> APPLY expose 1` | Every third consecutive hit exposes |
| tier 3 (rolled line) | `ONMATERIAL -> GRANT COMBO 1 FOR rolls 1` | Consecutive hits steady the next roll |
| tier 4 | `ONMATERIAL IF HITSTREAK>=4 -> ADD haste 1` | A long streak: Haste |
| tier 5 (pair) | `ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=3 -> RETRIGGER finisher` | Consecutive hits focus you; deep Focus plays your finisher |

### Enemy counters

| Counters | Enemy line | Does |
|---|---|---|
| cadence: Drummer (Common) | `ONTURN EVERY 2 -> APPLY stagger 1` | Every second turn staggers the hero (slower actions) |
| cadence: Stopwatch (Rare) | `WHILE IF FOE haste>=2 -> MUTE SKILLS` | Silences the hero's skills while the hero holds 2+ Haste |
| bulwark: Sunderer (Common) | `ONTURN IF FOE harden>=3 -> PURGE harden 2` | Strips the hero's Guard once it builds |
| bulwark: Unslowable (Rare) | `WHILE -> IMMUNE slow` | Immune to slow |
| flow: Jarring (Common) | `ONTAKEHIT EVERY 3 -> APPLY rattle 1` | Every third hit it takes rattles the hero |
| flow: Spoiler (Rare) | `ONENEMYACT IF FOE HITSTREAK>=4 -> MUTE ITEMS FOR turns 2` | A long hero streak silences the hero's gear for two turns |

## Rogue (dagger, TEC): crits, many quick hits, kills, Bleed

Chains: Shade runs long chains of small hits (to 7–8); Precision and Bounty medium.

### Cards

| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Does |
|---|---|---|---|---|---|---|
| **STAB** | core | starter payoff | 2 hits x 50% / 0.7 | Core | `-> APPLY bleed 1` · `IF SLOTSLEFT=0 -> APPLY bleed 2` | Bleed; more at Close |
| **GUT STAB** | core | plain payoff | 150% / 1.2 | — | none | just a big hit |
| **FEINT JAB** | core | setup | 60% / 0.5 | Core | `-> APPLY expose 1` | Expose the foe |
| **TAKING AIM** | precision | setup | 60% / 0.7 | Common | `-> CRITFACE 18` · `ONCRITICAL -> GRANT DAMAGE 30% FOR slots 1` | Crit on 18+ this fight; a crit boosts the next card |
| **SURGICAL** | precision | payoff | 120% / 1.1 | Common | `-> SWING DAMAGE 5% PER CRITS` · `ONCRITICAL -> APPLY brittle 2` | Hits harder per crit this fight; its crit makes the foe brittle |
| **LOADED DICE** | precision | engine | 50% / 0.6 | Uncommon | `ONCE -> NEXTROLL 20` | Once a fight: your next roll is a 20 |
| **FLURRY** | shade | setup | 4 hits x 25% / 0.8 | Common | `ONEACHHIT -> APPLY bleed 1` | Each hit bleeds |
| **FAN OF KNIVES** | shade | payoff | 4 hits x 30% / 1.0 | Common | `-> SWING DAMAGE 10% PER TARGET bleed` | Hits harder per Bleed |
| **SHADOWSTEP** | shade | engine | 50% / 0.5 | Uncommon | `-> GRANT COMBO 2 FOR rolls 2` · `ONAFTERMISS -> GRANT COMBO 2 FOR rolls 1` | Steadier next two links; after a miss, steadier still |
| **ENVENOM** | bounty | setup | 70% / 0.7 | Common | `-> APPLY poison 2` · `IF TARGET HP<50 -> APPLY bleed 2` | Poison; bleed a foe below half |
| **HEADHUNT** | bounty | payoff | 100% / 1.1 | Common | `IF TARGET HP<30 -> SWING DAMAGE 100%` · `ONKILL -> RETRIGGER opener` | Doubles on a foe below 30%; a kill restarts the chain |
| **OPEN VEINS** | bounty | engine | 50% / 0.9 | Uncommon | `-> APPLY bleed 1` · `ONKILL -> APPLY bleed 3 RANDOM` | Bleed; a kill spreads Bleed to another foe |

Unlocks: STAB and GUT STAB at level 1; FEINT JAB at class tier 1; TAKING AIM (Precision), FLURRY (Shade),
ENVENOM (Bounty) at tiers 2, 3 and 4. Payoffs and engines drop as weapon actions.

### Tree

**Core (t0–t10)**

| Node | Where | Line | Does |
|---|---|---|---|
| Technique | t0, rank 5 | `WHILE -> TEC 2` | TEC |
| Knifework | t2 | `WHILE IF WEAPON dagger -> TAGAS rogue` | Dagger cards count as Rogue cards |
| Find the Gap | t4, rank 3 | `WHILE IF TARGET bleed -> DAMAGE 5%` | Damage vs a bleeding foe |
| Light Feet | t6, rank 3 | `ONDODGE -> ADD haste 1` | A dodge: Haste |
| Cutpurse | t8 | `ONKILL -> ADD haste 2` | A kill: Haste |
| Unrelenting | t9 | `WHILE -> COMBO 1 PER STEP 2` | +1 to combo rolls per two links (the climb per slot is halved) |
| Worrying Wounds | t10 | `ONSTATUSAPPLY:bleed EVERY 3 -> APPLY expose 1` | Every third Bleed exposes |

**Precision: Glass branch (heartbeat: you crit)**

| Node | Where | Line | Does |
|---|---|---|---|
| Keen Edge | band 1 (t11, rank 3) | `ONMATERIAL -> APPLY brittle 1` | Each crit makes the foe brittle |
| Hairline | band 1 (t11, rank 3) | `WHILE -> CRIT 1` | Crit range |
| Shatter | band 2 (t15), either-or, or Snake Eyes | `ONMATERIAL IF TARGET brittle>=2 -> DAMAGE 10%` | A crit on a brittle foe deals extra (Dice to Strike) |
| Snake Eyes | band 2 (t15), either-or, or Shatter | `ONMATERIAL EVERY 3 -> NEXTROLL 20` | Every third crit fixes the next roll at 20 (Dice to Dice) |
| Glass Cannon | band 3 (t17, rank 3) | `WHILE IF CRITS>=2 -> AMPLIFY SKILLS 15%` | After two crits your skill lines are stronger |
| Perfect Aim | capstone (t19) | `ONMATERIAL ONCE -> REWRITE SKILLS EVENT FROM ONCRITICAL INTO ONCONNECT` | After the first crit, your crit lines fire on every hit |

**Shade: Shadow branch (heartbeat: you attack)**

| Node | Where | Line | Does |
|---|---|---|---|
| Open Wounds | band 1 (t11, rank 3) | `ONMATERIAL EVERY 2 -> APPLY bleed 1` | Every second attack bleeds |
| Setup Artist | band 1 (t11, rank 3) | `ONMATERIAL EVERY 3 -> APPLY expose 1` | Every third attack exposes |
| Scatter | band 2 (t15), either-or, or Feint Step | `ONEACHHIT IF HIT>=3 -> APPLY bleed 1 RANDOM` | Late hits of a flurry bleed another foe (Strike to Foe, spread) |
| Feint Step | band 2 (t15), either-or, or Scatter | `ONMATERIAL EVERY 2 -> GRANT COMBO 1 FOR rolls 1` | Every second attack steadies the next combo roll (Strike to Dice) |
| Exposed Nerve | band 3 (t17, rank 3) | `WHILE IF TARGET expose -> AMPLIFY SKILLS 10%` | Against an exposed foe your skill lines are stronger |
| Shadow Dance | capstone (t19) | `ONMATERIAL ONCE IF HITSTREAK>=3 -> REWRITE SKILLS EVENT FROM ONATTACK INTO ONEACHHIT` | With a 3-hit streak, your attack lines fire on every hit |

**Bounty: Obsidian branch (heartbeat: you kill)**

| Node | Where | Line | Does |
|---|---|---|---|
| Bounty | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT DAMAGE 20% FOR rolls 2` | A kill: the next two rolls hit harder |
| Deep Cut | band 1 (t11, rank 3) | `WHILE -> POTENCY bleed 10%` | Bleed ticks harder |
| Contagion | band 2 (t15), either-or, or Treasure Hunter | `ONMATERIAL -> APPLY bleed 3 RANDOM` | A kill bleeds another foe (Foe to Foe, spread) |
| Treasure Hunter | band 2 (t15), either-or, or Contagion | `WHILE -> FIND 5 PER KILLS` | Magic find per kill this dungeon (Foe to World) |
| Hemorrhage | band 3 (t17, rank 3) | `WHILE IF TARGET DISTINCT>=2 -> AMPLIFY SKILLS 10%` | Against a foe with 2+ statuses your skill lines are stronger |
| Plague | capstone (t19) | `ONMATERIAL ONCE PER DUNGEON -> REWRITE SKILLS TARGET INTO ALL FOR dungeon` | After the dungeon's first kill, your skill statuses spread to every foe |

**Rite (doors to the hybrids)**

| Node | Where | Line | Does |
|---|---|---|---|
| Borrowed Fury | Rite (t13), one of three | `ONTAKEHIT -> APPLY bleed 1` | Hits taken bleed the attacker (Barbarian door) |
| Borrowed Guard | Rite (t13), one of three | `ONCRITICAL -> ADD harden 1` | Crits guard you (Warrior door) |
| Borrowed Flame | Rite (t13), one of three | `ONSTATUSAPPLY:bleed EVERY 2 -> APPLY burn 1` | Every second Bleed also burns (Wizard door) |
| Shadow Kinship | Rite (t18) | `WHILE -> TEC 1 PER WORN rogue` | TEC per Rogue piece worn |

### Gear lines

**Glass** (`ONMATERIAL` = you crit)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL -> APPLY brittle 1` | A crit makes the foe brittle |
| tier 2 | `ONMATERIAL -> APPLY mark 1` | A crit marks the foe |
| tier 3 (rolled line) | `ONMATERIAL -> GRANT CRIT 2 FOR rolls 1` | A crit widens the next roll's crit range |
| tier 4 | `ONMATERIAL -> DAMAGE 15%` | A crit deals 15% of it again |
| tier 5 (pair) | `ONMATERIAL -> APPLY brittle 1; ONSTATUSAPPLY:brittle IF TARGET brittle>=3 -> NEXTROLL 20` | Crits stack Brittle; deep Brittle fixes the next roll at 20 |

**Shadow** (`ONMATERIAL` = you attack)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 3 -> APPLY bleed 1` | Every third attack bleeds |
| tier 2 | `ONMATERIAL EVERY 3 -> APPLY expose 1` | Every third attack exposes |
| tier 3 (rolled line) | `ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1` | Every third attack steadies the next combo roll |
| tier 4 | `ONMATERIAL IF EXTRAHITS>=2 -> APPLY bleed 2` | A multi-hit attack bleeds more |
| tier 5 (pair) | `ONMATERIAL EVERY 2 -> ADD haste 1; ONGAIN:haste IF haste>=3 -> APPLY expose 2` | Attacks build Haste; deep Haste exposes |

**Obsidian** (`ONMATERIAL` = you kill)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL -> ADD haste 2` | A kill: Haste |
| tier 2 | `ONMATERIAL -> APPLY bleed 3 RANDOM` | A kill bleeds another foe |
| tier 3 | `ONMATERIAL -> HEAL 10` | A kill heals |
| tier 4 | `ONMATERIAL -> DAMAGE 1 PER OVERKILL RANDOM` | A kill carries its overkill to another foe |
| tier 5 (pair) | `ONMATERIAL -> APPLY poison 3 ALL; ONTICK:poison EVERY 3 -> HEAL 2 HP` | A kill poisons the room; poison ticks heal you |

### Enemy counters

| Counters | Enemy line | Does |
|---|---|---|
| precision: Tempered (Common) | `ONSUFFER:brittle -> CLEANSE brittle` | Shakes off Brittle |
| precision: Hardened Shell (Rare) | `WHILE IF FOE CRITS>=2 -> TAKEN -30%` | After the hero's second crit it takes much less |
| shade: Plated (Common) | `WHILE -> ARMOR 10%` | Armor (many small hits suffer) |
| shade: Barbed (Rare) | `ONEACHHITTAKEN -> REFLECT 3` | Every hit it takes strikes back |
| bounty: Clotting (Common) | `ONSUFFER:bleed EVERY 2 -> CLEANSE bleed` | Every second Bleed is cleansed |
| bounty: Antivenom (Rare) | `WHILE -> IMMUNE poison` | Immune to poison |

## Wizard (wand, INT): composition, the long strip, AMP, Burn

Chains: Weave builds the longest strip (extra slots, loops) and Lens steadies its rolls: Weave + Lens reaches 10.

### Cards

| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Does |
|---|---|---|---|---|---|---|
| **BOLT** | core | starter payoff | 100% / 1.0 | Core | `-> APPLY burn 1` · `IF SLOTSLEFT=0 -> APPLY burn 2` | Burn; more at Close |
| **ARCANE BLAST** | core | plain payoff | 150% / 1.3 | — | none | just a big hit |
| **SPARK** | core | setup | 60% / 0.6 | Core | `-> ADD focus 1` | Focus |
| **PRELUDE** | weave | setup | 60% / 0.7 | Common | `ONCOMBO -> GRANT AMP 10% FOR slots 3 RAMP` | Its link ramps AMP on the next three slots |
| **CODA** | weave | payoff | 120% / 1.3 | Common | `-> RELEASE 40` · `-> SWING AMP 5% PER TARGET burn` | Everything queued lands here; AMP per Burn |
| **ECHO** | weave | engine | 50% / 0.7 | Uncommon | `-> APPLY burn 1` · `ONCOMBO -> RETRIGGER next` | Burn; its link replays the next card |
| **CHANNEL** | lens | setup | 50% / 0.6 | Common | `-> ADD focus 1 PER SELF SLOT` | Focus per strip slot |
| **CLARITY** | lens | payoff | 110% / 1.1 | Common | `-> SWING DAMAGE 8% PER SELF focus` | Hits harder per Focus |
| **FORESIGHT** | lens | engine | 40% / 0.6 | Uncommon | `-> ADD focus 1` · `ONFOCUS -> GRANT ADVANTAGE 1 FOR rolls 1` | Focus; gaining Focus gives the next roll advantage |
| **KINDLE** | sigil | setup | 70% / 0.8 | Common | `-> APPLY burn 2` · `ONSTATUSAPPLY:burn -> APPLY expose 1` | Burn; its Burn exposes |
| **DETONATE** | sigil | payoff | 100% / 1.2 | Common | `-> DETONATE 100` · `ONCASH -> APPLY burn 1` | Cash the foe's largest status; cashing burns |
| **WILDFIRE** | sigil | engine | 60% / 1.0 | Uncommon | `-> APPLY burn 1 ALL` | Burn every foe in the room |

Unlocks: BOLT and ARCANE BLAST at level 1; SPARK at class tier 1; PRELUDE (Weave), CHANNEL (Lens),
KINDLE (Sigil) at tiers 2, 3 and 4. Payoffs and engines drop as weapon actions.

### Tree

**Core (t0–t10)**

| Node | Where | Line | Does |
|---|---|---|---|
| Intellect | t0, rank 5 | `WHILE -> INT 2` | INT |
| Wandwork | t2 | `WHILE IF WEAPON wand -> TAGAS wizard` | Wand cards count as Wizard cards |
| Searing | t4, rank 3 | `WHILE IF TARGET burn -> DAMAGE 5%` | Damage vs a burning foe |
| Warding | t6, rank 3 | `ONFIGHTSTART -> ADD resist 1` | Start each fight with resist |
| Mana Tap | t8 | `ONKILL -> ADD focus 2` | A kill: Focus |
| Unrelenting | t9 | `WHILE -> COMBO 1 PER STEP 2` | +1 to combo rolls per two links (the climb per slot is halved) |
| Cinders | t10 | `ONSTATUSAPPLY:burn EVERY 3 -> APPLY weaken 1` | Every third Burn weakens |

**Weave: Willow branch (heartbeat: you combo (each link))**

| Node | Where | Line | Does |
|---|---|---|---|
| Soft Echo | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT AMP 3% FOR slots 1` | Each link: AMP on the next slot |
| Bent Bough | band 1 (t11, rank 2) | `WHILE -> STRIPSLOT 1` | One more strip slot per rank (past the level cap) |
| Lash | band 2 (t15), either-or, or Tempo Weave | `ONMATERIAL IF SLOT>=3 -> APPLY burn 1` | Deep links burn (Strip to Foe) |
| Tempo Weave | band 2 (t15), either-or, or Lash | `ONMATERIAL IF SLOTS>=5 -> AMPLIFY CARDS 5%` | On a long strip each link makes your cards stronger this fight (Strip to Rules) |
| Grand Design | band 3 (t17, rank 3) | `WHILE IF SLOTS>=4 -> AMPLIFY SKILLS 10%` | With 4+ slots your skill lines are stronger |
| Infinite Loop | capstone (t19) | `ONMATERIAL ONCE IF SLOTSLEFT=0 -> STRIP loop THEN REWRITE CARDS GATE INTO NONE` | The first Close link loops the strip and frees your cards of their limits |

**Lens: Silver branch (heartbeat: you gain Focus)**

| Node | Where | Line | Does |
|---|---|---|---|
| Focus Lens | band 1 (t11, rank 3) | `ONMATERIAL -> GRANT HIT 1 FOR rolls 1` | Each Focus gained steadies the next roll |
| Clear Mind | band 1 (t11, rank 3) | `WHILE -> COMBO 1 PER focus 2` | Combo per 2 Focus |
| Loaded Odds | band 2 (t15), either-or, or Refraction | `ONMATERIAL IF focus>=3 -> NEXTROLL 20` | With 3+ Focus, gaining Focus fixes the next roll at 20 (Self to Dice) |
| Refraction | band 2 (t15), either-or, or Loaded Odds | `ONMATERIAL EVERY 2 -> ADD ward 1` | Every second Focus gained: a ward (Self to Blood) |
| Harmonics | band 3 (t17, rank 3) | `WHILE IF focus>=3 -> AMPLIFY SKILLS 10%` | With 3+ Focus your skill lines are stronger |
| Clairvoyance | capstone (t19) | `ONMATERIAL ONCE IF focus>=5 -> REWRITE SKILLS GATE INTO NONE` | At 5 Focus your skill lines lose every limit |

**Sigil: Crystal branch (heartbeat: you connect)**

| Node | Where | Line | Does |
|---|---|---|---|
| Sigil Burn | band 1 (t11, rank 3) | `ONMATERIAL EVERY 3 -> APPLY burn 1` | Every third connect burns |
| Kindled Mind | band 1 (t11, rank 3) | `WHILE -> POTENCY burn 10%` | Burn ticks harder |
| Thermal Shock | band 2 (t15), either-or, or Wildfire Rune | `WHILE -> CONVERT bleed INTO burn` | Your Bleed lands as Burn (Foe to Foe, conversion) |
| Wildfire Rune | band 2 (t15), either-or, or Thermal Shock | `ONMATERIAL IF TARGET burn>=4 -> APPLY burn 1 ALL` | A connect on a well-burnt foe burns the room (Foe to Foe, area) |
| Overload | band 3 (t17, rank 3) | `WHILE IF TARGET burn>=3 -> AMPLIFY SKILLS 10%` | Against a foe with 3+ Burn your skill lines are stronger |
| Fracture Glyph | capstone (t19) | `ONMATERIAL ONCE IF TARGET DISTINCT>=3 -> REWRITE ITEMS STORE FROM bleed INTO burn` | Against a foe with 3+ statuses, your gear's Bleed lines apply Burn |

**Rite (doors to the hybrids)**

| Node | Where | Line | Does |
|---|---|---|---|
| Borrowed Rage | Rite (t13), one of three | `ONSELFCOST -> ADD focus 1` | Paying a cost focuses you (Barbarian door) |
| Borrowed Drill | Rite (t13), one of three | `ONGAIN:harden -> APPLY burn 1` | Guard gained burns the foe (Warrior door) |
| Borrowed Venom | Rite (t13), one of three | `ONSTATUSAPPLY:burn EVERY 2 -> APPLY poison 1` | Every second Burn also poisons (Rogue door) |
| Arcane Kinship | Rite (t18) | `WHILE -> INT 1 PER WORN wizard` | INT per Wizard piece worn |

### Gear lines

**Willow** (`ONMATERIAL` = you combo (each link))

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 3 -> ADD focus 1` | Every third link: Focus |
| tier 2 | `ONMATERIAL EVERY 2 -> APPLY burn 1` | Every second link burns |
| tier 3 (rolled line) | `ONMATERIAL -> GRANT COMBO 1 FOR slots 1` | Each link steadies the next slot's combo roll |
| tier 4 | `ONMATERIAL IF SLOT>=4 -> RETRIGGER next` | A deep link replays the next card |
| tier 5 (pair) | `ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=4 -> STRIP loop` | Links build Focus; deep Focus loops the strip |

**Silver** (`ONMATERIAL` = you gain Focus)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 2 -> ADD resist 1` | Every second Focus gained: resist |
| tier 2 | `ONMATERIAL EVERY 2 -> APPLY rattle 1` | Every second Focus gained rattles the foe |
| tier 3 (rolled line) | `ONMATERIAL -> GRANT HIT 1 FOR rolls 1` | Focus gained steadies the next roll |
| tier 4 | `ONMATERIAL IF focus>=3 -> ADD ward 1` | Focus gained at 3+ Focus: a ward |
| tier 5 (pair) | `ONMATERIAL -> APPLY weaken 1; ONSTATUSAPPLY:weaken -> ADD focus 1` | Focus weakens the foe; weakening focuses you |

**Crystal** (`ONMATERIAL` = you connect)

| Tier | Line | Does |
|---|---|---|
| tier 1 | `ONMATERIAL EVERY 4 -> APPLY burn 1` | Every fourth connect burns |
| tier 2 | `ONMATERIAL EVERY 4 -> APPLY expose 1` | Every fourth connect exposes |
| tier 3 | `ONMATERIAL IF TARGET burn>=3 -> ADD focus 1` | A connect on a well-burnt foe focuses you |
| tier 4 | `ONMATERIAL EVERY 5 -> APPLY burn 2 ALL` | Every fifth connect burns the room |
| tier 5 (pair) | `ONMATERIAL EVERY 3 -> APPLY burn 1; ONTICK:burn EVERY 2 -> ADD focus 1` | Connects burn; Burn ticks focus you |

### Enemy counters

| Counters | Enemy line | Does |
|---|---|---|
| weave: Interrupter (Common) | `ONENEMYACT IF FOE STEP>=4 -> APPLY rattle 1` | Rattles the hero once the hero's chain runs deep |
| weave: Silencer (Rare) | `ONFIRSTHIT -> MUTE CARDS FOR turns 1` | Its first hit silences the hero's cards for a turn |
| lens: Mind Thief (Common) | `ONENEMYACT IF FOE focus>=3 -> STEAL focus 1` | Steals Focus once the hero builds it |
| lens: Null Field (Rare) | `WHILE IF FOE focus>=4 -> MUTE SKILLS` | Silences the hero's skills while the hero holds 4+ Focus |
| sigil: Fireproof (Common) | `ONSUFFER:burn EVERY 2 -> CLEANSE burn` | Every second Burn is cleansed |
| sigil: Salamander (Rare) | `WHILE -> IMMUNE burn` | Immune to burn |

## Decisions for you

1. **The template:** 12 class cards, 29 tree nodes (Core 7, three branches of 6, Rite 4), 5 gear lines per material, 2
   counters per archetype.
2. **The 12 archetypes as written:** Wrath / Executioner / Victor, Cadence / Bulwark / Flow, Precision / Shade / Bounty,
   Weave / Lens / Sigil.
3. **Chain length:** long chains belong to Flow, Weave (+ Lens) and Shade; the late-game target is about 35% for 5 actions
   and 11% for 10 on a dedicated build; the absolute maximum goes to 10.
4. **Replace or add:** the ground-up content replaces today's trees and cards (old saves keep their points; removed nodes
   refund), in a new card set (`DF_CARD_SET`) and a new trees file behind a switch.

## Checked

244 lines across the four classes; all pass `RULECHECK` (0 problems).
