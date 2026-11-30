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
| **CRUSH** | core | starter payoff | 100% / 1.0 | Core | `-> APPLY stagger 1` · `IF SLOTSLEFT=0 -> APPLY stagger 2` | Stagger 1. Close: Stagger 3 instead |
| **BRUTE SWING** | core | plain payoff | 160% / 1.4 | — | none | just a big hit |
| **SHOVE** | core | setup | 60% / 0.6 | Core | `-> APPLY rattle 1` | Rattle 1 |
| **BLOOD OATH** | wrath | setup | 70% / 0.7 | Common | `-> PAY 5% THEN GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff` · `ONSELFCOST -> ADD temphp 5` | Pay 5% max HP, then +40% damage on your next Payoff. When you pay HP: Temp HP 5 |
| **RETALIATE** | wrath | payoff | 120% / 1.2 | Common | `-> SWING DAMAGE 2% PER COUNT:ONTAKEHIT` · `IF HP<50 -> SWING DAMAGE 30%` | +2% damage per hit taken this fight. Below 50% HP: +30% damage |
| **SCAR TISSUE** | wrath | engine | 50% / 0.8 | Uncommon | `-> ADD temphp 10` · `ONGAIN:temphp -> APPLY rattle 1` | Temp HP 10. When you gain Temp HP: Rattle 1 |
| **SUNDERING BLOW** | executioner | setup | 80% / 0.8 | Common | `-> APPLY stagger 2` · `IF TARGET HP<50 -> APPLY weaken 1` | Stagger 2. Foe below 50% HP: Weaken 1 |
| **HEADSMAN** | executioner | payoff | 140% / 1.5 | Common | `-> CASH stagger 100` · `IF TARGET HP<25 -> SWING DAMAGE 100%` | Cash the foe's Stagger at 100%. Foe below 25% HP: +100% damage |
| **BREAK POINT** | executioner | engine | 60% / 0.9 | Uncommon | `-> APPLY stagger 1` · `ONHEALTHTHRESHOLD -> RETRIGGER finisher` | Stagger 1. When it breaks a health milestone: replay your finisher |
| **SLAM DOWN** | victor | sequence | 70% / 0.7 | Common | `ONCOMBO -> STRIP stop` · `ONCOMBO -> GRANT DAMAGE 50% FOR slots 1 SLOT first` | Link: end the chain, then +50% damage on your next opener |
| **TRIUMPH** | victor | payoff | 130% / 1.3 | Common | `-> SWING DAMAGE 10% PER STEP` · `IF SLOTSLEFT=0 -> ADD harden 2` | +10% damage per combo step. Close: Guard 2 |
| **ENCORE** | victor | engine | 60% / 0.8 | Uncommon | `ONCOMBOEND -> RETRIGGER opener` | When the chain ends: replay your opener |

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
| **STRIKE** | core | starter payoff | 100% / 1.0, high block | Core | `-> ADD harden 1` · `IF SLOTSLEFT=0 -> ADD harden 2` | Guard 1. Close: Guard 3 instead |
| **LONG CUT** | core | plain payoff | 150% / 1.3 | — | none | just a big hit |
| **GUARD UP** | core | setup | 60% / 0.6 | Core | `-> ADD fortify 1` | Fortify 1 |
| **QUICKSTEP** | cadence | setup | 70% / 0.6 | Common | `-> ADD haste 1` · `IF haste>=3 -> GRANT SPEED 20% FOR turns 2` | Haste 1. With 3+ Haste: +20% speed for 2 turns |
| **DRUMBEAT** | cadence | payoff | 120% / 1.1 | Common | `-> SWING DAMAGE 3% PER TURN` | +3% damage per fight turn |
| **METRONOME** | cadence | engine | 60% / 0.8 | Uncommon | `ONCOMBO IF TURN>=4 -> RETRIGGER next` | Link from turn 4: replay the next card |
| **HAMSTRING** | bulwark | setup | 70% / 0.7 | Common | `-> APPLY slow 1` · `ONSLOW -> ADD harden 1` | Slow 1. When you apply Slow: Guard 1 |
| **RIPOSTE** | bulwark | payoff | 110% / 1.2 | Common | `-> SWING DAMAGE 10% PER SELF harden` · `IF SLOT=1 -> ADD harden 2` | +10% damage per Guard. Lead: Guard 2 |
| **SHIELD WALL** | bulwark | engine | 40% / 1.0, very high block | Uncommon | `-> ADD harden 2` · `ONGAIN:harden -> DAMAGE 5` | Guard 2. When you gain Guard: deal 5 damage |
| **MARCH** | flow | setup | 70% / 0.7 | Common | `-> GRANT COMBO 2 FOR rolls 3 UNTILMISS` | +2 combo on your next 3 rolls, until a miss |
| **FLOWING CUT** | flow | payoff | 115% / 1.0 | Common | `-> SWING DAMAGE 5% PER HITSTREAK` | +5% damage per hit in your streak |
| **RALLY** | flow | engine | 60% / 0.8 | Uncommon | `ONCOMBO IF SLOT=1 -> RETRIGGER finisher` · `ONCOMBO IF SLOTSLEFT=0 -> RETRIGGER opener` | Link at Lead: replay your finisher. Link at Close: replay your opener |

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
| **STAB** | core | starter payoff | 2 hits x 50% / 0.7 | Core | `-> APPLY bleed 1` · `IF SLOTSLEFT=0 -> APPLY bleed 2` | Bleed 1. Close: Bleed 3 instead |
| **GUT STAB** | core | plain payoff | 150% / 1.2 | — | none | just a big hit |
| **FEINT JAB** | core | setup | 60% / 0.5 | Core | `-> APPLY expose 1` | Expose 1 |
| **TAKING AIM** | precision | setup | 60% / 0.7 | Common | `-> CRITFACE 18` · `ONCRITICAL -> GRANT DAMAGE 30% FOR slots 1` | Crit on 18+ this fight. Crit: +30% damage on the next card |
| **SURGICAL** | precision | payoff | 120% / 1.1 | Common | `-> SWING DAMAGE 5% PER CRITS` · `ONCRITICAL -> APPLY brittle 2` | +5% damage per crit this fight. Crit: Brittle 2 |
| **LOADED DICE** | precision | engine | 50% / 0.6 | Uncommon | `ONCE -> NEXTROLL 20` | Once per fight: your next roll is a 20 |
| **FLURRY** | shade | setup | 4 hits x 25% / 0.8 | Common | `ONEACHHIT -> APPLY bleed 1` | Each hit: Bleed 1 |
| **FAN OF KNIVES** | shade | payoff | 4 hits x 30% / 1.0 | Common | `-> SWING DAMAGE 10% PER TARGET bleed` | +10% damage per Bleed on the foe |
| **SHADOWSTEP** | shade | engine | 50% / 0.5 | Uncommon | `-> GRANT COMBO 2 FOR rolls 2` · `ONAFTERMISS -> GRANT COMBO 2 FOR rolls 1` | +2 combo on your next 2 rolls. After a miss: +2 combo on your next roll |
| **ENVENOM** | bounty | setup | 70% / 0.7 | Common | `-> APPLY poison 2` · `IF TARGET HP<50 -> APPLY bleed 2` | Poison 2. Foe below 50% HP: Bleed 2 |
| **HEADHUNT** | bounty | payoff | 100% / 1.1 | Common | `IF TARGET HP<30 -> SWING DAMAGE 100%` · `ONKILL -> RETRIGGER opener` | Foe below 30% HP: +100% damage. Kill: replay your opener |
| **OPEN VEINS** | bounty | engine | 50% / 0.9 | Uncommon | `-> APPLY bleed 1` · `ONKILL -> APPLY bleed 3 RANDOM` | Bleed 1. Kill: Bleed 3 on a random foe |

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
| **BOLT** | core | starter payoff | 100% / 1.0 | Core | `-> APPLY burn 1` · `IF SLOTSLEFT=0 -> APPLY burn 2` | Burn 1. Close: Burn 3 instead |
| **ARCANE BLAST** | core | plain payoff | 150% / 1.3 | — | none | just a big hit |
| **SPARK** | core | setup | 60% / 0.6 | Core | `-> ADD focus 1` | Focus 1 |
| **PRELUDE** | weave | setup | 60% / 0.7 | Common | `ONCOMBO -> GRANT AMP 10% FOR slots 3 RAMP` | Link: +10%, +20%, +30% AMP on the next 3 slots |
| **CODA** | weave | payoff | 120% / 1.3 | Common | `-> RELEASE 40` · `-> SWING AMP 5% PER TARGET burn` | Release everything queued at +40%. +5% AMP per Burn on the foe |
| **ECHO** | weave | engine | 50% / 0.7 | Uncommon | `-> APPLY burn 1` · `ONCOMBO -> RETRIGGER next` | Burn 1. Link: replay the next card |
| **CHANNEL** | lens | setup | 50% / 0.6 | Common | `-> ADD focus 1 PER SELF SLOT` | Focus 1 per strip slot (slot 3: Focus 3) |
| **CLARITY** | lens | payoff | 110% / 1.1 | Common | `-> SWING DAMAGE 8% PER SELF focus` | +8% damage per Focus |
| **FORESIGHT** | lens | engine | 40% / 0.6 | Uncommon | `-> ADD focus 1` · `ONFOCUS -> GRANT ADVANTAGE 1 FOR rolls 1` | Focus 1. When you gain Focus: advantage on your next roll |
| **KINDLE** | sigil | setup | 70% / 0.8 | Common | `-> APPLY burn 2` · `ONSTATUSAPPLY:burn -> APPLY expose 1` | Burn 2. When you apply Burn: Expose 1 |
| **DETONATE** | sigil | payoff | 100% / 1.2 | Common | `-> DETONATE 100` · `ONCASH -> APPLY burn 1` | Cash the foe's largest status at 100%. When you cash: Burn 1 |
| **WILDFIRE** | sigil | engine | 60% / 1.0 | Uncommon | `-> APPLY burn 1 ALL` | Burn 1 on every foe |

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

## Hybrids

Each hybrid joins one archetype of each parent. Its Rite door in each parent tree leads here; its tree is today's hybrid
tree shape (tiers t0–t4, gated by the lower parent's class points: 10, 10, 15, 20, 30), seven rule nodes; two cards; one
counter. Hybrid cards carry their hybrid tag (e.g. `duelist`) so counters and TAG lines can find them.

### Warbrute (Barbarian + Warrior): Guard becomes Stagger

Joins Wrath / Executioner + Bulwark.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **IRONHIDE** | 70% / 0.8 | `-> ADD harden 1; IF harden>=3 -> APPLY stagger 2` | Guard 1. With 3+ Guard: Stagger 2 |
| card (payoff) | **BATTERING RAM** | 130% / 1.4 | `-> SWING DAMAGE 5% PER SELF harden; IF TARGET stagger>=3 -> APPLY stun 1` | +5% damage per Guard. Foe with 3+ Stagger: Stun 1 |
| node | **Iron Hide** | t0 (root) | `ONGAIN:harden EVERY 2 -> APPLY stagger 1` | Every second Guard gained staggers |
| node | **Bruising Guard** | t1 | `ONTAKEHIT IF harden>=2 -> APPLY stagger 1` | Hit while holding 2+ Guard: Stagger |
| node | **Brace** | t1 | `WHILE IF HP<50 -> TAKEN -10%` | Below half HP take less |
| node | **Spikes** | t2, either-or (or Concuss) | `ONTAKEHIT -> REFLECT 10%` | Thorns |
| node | **Concuss** | t2, either-or (or Spikes) | `ONSTATUSAPPLY:stagger EVERY 4 -> APPLY stun 1` | Every fourth Stagger stuns |
| node | **Juggernaut** | t3, rank 3 | `WHILE IF harden>=3 -> AMPLIFY SKILLS 10%` | With 3+ Guard your skill lines are stronger |
| node | **Unbreakable** | t4 (capstone) | `ONLETHAL ONCE -> ADD harden 5 THEN IMMUNE all FOR turns 1` | Once a fight a lethal blow becomes Guard and a turn of immunity |
| counter | **Unshakeable (Uncommon)** |  | `WHILE -> IMMUNE stun` | Immune to stun |

### Ravager (Barbarian + Rogue): Stagger becomes Bleed; execute and overkill

Joins Executioner + Bounty.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **RIP** | 70% / 0.8 | `-> APPLY bleed 1 PER TARGET stagger` | Bleed 1 per Stagger on the foe |
| card (payoff) | **CARVE** | 120% / 1.2 | `IF TARGET HP<35 -> SWING DAMAGE 60%; ONKILL -> DAMAGE 1 PER OVERKILL RANDOM` | Foe below 35% HP: +60% damage. Kill: deal the overkill to a random foe |
| node | **Tearing Blows** | t0 (root) | `ONSTATUSAPPLY:stagger -> APPLY bleed 1` | Stagger also bleeds |
| node | **Blood in the Water** | t1 | `WHILE IF TARGET bleed>=3 -> DAMAGE 5%` | Damage vs a foe with 3+ Bleed |
| node | **Feast** | t1 | `ONKILL -> ADD temphp 5` | A kill: a shield |
| node | **Frenzy** | t2, either-or (or Execution) | `ONKILL -> APPLY bleed 2 ALL` | A kill bleeds the whole room |
| node | **Execution** | t2, either-or (or Frenzy) | `ONCONNECT IF TARGET HP<10 -> DAMAGE 9999` | A hit on a foe below 10% kills it |
| node | **Bloodlust** | t3, rank 3 | `WHILE IF TARGET MISSINGHP>=50 -> AMPLIFY SKILLS 10%` | Against a half-dead foe your skill lines are stronger |
| node | **Massacre** | t4 (capstone) | `ONKILL ONCE -> REWRITE SKILLS EVENT FROM ONKILL INTO ONEACHHIT` | After the first kill, your kill lines fire on every hit for the fight |
| counter | **Survivor (Uncommon)** |  | `ONHPBELOW:25 ONCE -> ADD ward 3` | At a quarter HP it wards itself |

### Ragecaller (Barbarian + Wizard): pain becomes Burn; acid, pay-then-do

Joins Wrath + Sigil.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **SCREAM** | 60% / 0.8 | `-> PAY 5% THEN APPLY burn 1 PER MISSINGHP 20` | Pay 5% max HP, then Burn 1 per 20% HP you are missing |
| card (payoff) | **IMMOLATE** | 130% / 1.3 | `-> SWING DAMAGE 5% PER TARGET burn; -> PAY 3% THEN APPLY acid 2` | +5% damage per Burn on the foe. Pay 3% max HP, then Acid 2 |
| node | **Burning Blood** | t0 (root) | `ONSELFCOST -> APPLY burn 1` | Paying a cost burns the foe |
| node | **Fury Sparks** | t1 | `ONTAKEHIT EVERY 2 -> APPLY burn 1` | Every second hit taken burns the attacker |
| node | **Sacrifice** | t1 | `WHILE -> MAXHP -10%; WHILE -> DAMAGE 8%` | Less max HP, more damage |
| node | **Melt** | t2, either-or (or Cauterize) | `ONSTATUSAPPLY:burn IF HP<50 -> APPLY acid 1` | Below half HP your Burn adds acid |
| node | **Cauterize** | t2, either-or (or Melt) | `ONTICK:burn -> HEAL 1 HP` | Burn ticks heal you |
| node | **Pyre** | t3, rank 3 | `WHILE IF TARGET burn>=4 -> AMPLIFY SKILLS 10%` | Against a foe with 4+ Burn your skill lines are stronger |
| node | **Phoenix** | t4 (capstone) | `ONLETHAL ONCE -> HEAL 15 THEN APPLY burn 10 ALL` | Once a fight a lethal blow heals you and burns the room |
| counter | **Patient (Uncommon)** |  | `WHILE IF FOE HP<50 -> TAKEN -20%` | Takes much less while the hero is below half HP |

### Duelist (Warrior + Rogue): the die picks Guard or Bleed; ripostes

Joins Flow + Precision.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **FEINT** | 60% / 0.5 | `ONEVEN -> ADD harden 1; ONODD -> APPLY bleed 1` | Even roll: Guard 1. Odd roll: Bleed 1 |
| card (payoff) | **RIPOSTE STRIKE** | 110% / 0.9 | `IF HITSTREAK>FOE HITSTREAK -> SWING DAMAGE 30%; ONCRITICAL -> ADD haste 1` | Hit streak above the foe's: +30% damage. Crit: Haste 1 |
| node | **Riposte** | t0 (root) | `ONDODGE -> PLAY RIPOSTE STRIKE` | A dodge plays RIPOSTE STRIKE |
| node | **Parry Even** | t1 | `ONEVEN -> ADD harden 1` | Even rolls: Guard |
| node | **Cut Odd** | t1 | `ONODD -> APPLY bleed 1` | Odd rolls: Bleed |
| node | **Footwork** | t2, either-or (or Read the Foe) | `ONDODGE -> ADD haste 1` | A dodge: Haste |
| node | **Read the Foe** | t2, either-or (or Footwork) | `WHILE IF HITSTREAK>FOE HITSTREAK -> CRIT 2` | Crit range while your streak beats the foe's |
| node | **En Garde** | t3, rank 3 | `WHILE IF haste>=2 -> AMPLIFY SKILLS 10%` | With 2+ Haste your skill lines are stronger |
| node | **Perfect Duel** | t4 (capstone) | `ONNATURALROLL:20 ONCE -> REWRITE SKILLS EVENT FROM ONODD INTO ONCONNECT` | After a natural 20, your odd-roll lines fire on every hit |
| counter | **Fencing Master (Uncommon)** |  | `WHILE -> MUTE TAG:duelist` | Silences the hero's Duelist cards |

### Spellblade (Warrior + Wizard): replay the Lead into wards; silence, immunity

Joins Cadence / Bulwark + Weave.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **WARD ECHO** | 60% / 0.8 | `-> ADD harden 1; ONCOMBO -> RETRIGGER slot:1` | Guard 1. Link: replay your Lead card |
| card (payoff) | **ARCANE PARRY** | 100% / 1.0, high block | `-> ADD ward 1; ONCOMBO AFTER 1 -> APPLY burn 2` | Ward 1. Link: Burn 2 next turn |
| node | **Runeguard** | t0 (root) | `ONCOMBO EVERY 3 -> ADD ward 1` | Every third link: a ward |
| node | **Charged Guard** | t1 | `ONGAIN:harden -> GRANT AMP 3% FOR slots 1` | Guard gained: AMP on the next slot |
| node | **Backlash** | t1 | `ONLOSE:ward -> APPLY burn 2` | A ward breaking burns the foe |
| node | **Silence** | t2, either-or (or Aegis) | `ONFIRSTHIT -> MUTE ENEMY FOR turns 2` | Your first hit silences the enemy's lines for two turns |
| node | **Aegis** | t2, either-or (or Silence) | `ONHPBELOW:40 ONCE -> IMMUNE all FOR turns 2` | Once a fight below 40% HP, immune to statuses for two turns |
| node | **Spellguard** | t3, rank 3 | `WHILE IF ward>=1 -> AMPLIFY SKILLS 10%` | While warded your skill lines are stronger |
| node | **Runeblade** | t4 (capstone) | `ONFIGHTSTART -> ADD ward 2 THEN MUTE ENEMY FOR turns 1` | Every fight starts warded and silences the enemy for a turn |
| counter | **Ward Breaker (Uncommon)** |  | `ONTURN EVERY 3 -> PURGE ward all` | Every third turn strips the hero's wards |

### Hexblade (Rogue + Wizard): Bleed and Burn feed each other; poison, conversion, chaos

Joins Bounty + Sigil.

| Kind | Name | Where / body | Line | Does |
|---|---|---|---|---|
| card (setup) | **HEX** | 70% / 0.8 | `-> APPLY bleed 1; ONSTATUSAPPLY:bleed -> APPLY burn 1; ONSTATUSAPPLY:burn -> APPLY bleed 1` | Bleed 1. When you apply Bleed: Burn 1. When you apply Burn: Bleed 1 |
| card (payoff) | **CURSE** | 100% / 1.1 | `-> SWING DAMAGE 4% PER TARGET UNITS; -> SHUFFLE FOE ENEMY STORE` | +4% damage per status stack on the foe. Scramble the foe's lines |
| node | **Twin Hex** | t0 (root) | `ONSTATUSAPPLY:bleed EVERY 2 -> APPLY burn 1` | Every second Bleed also burns |
| node | **Venom Flame** | t1 | `ONSTATUSAPPLY:burn EVERY 2 -> APPLY poison 1` | Every second Burn also poisons |
| node | **Feed on Rot** | t1 | `ONTICK -> GRANT DAMAGE 2% FOR rolls 1` | Each tick on the foe: the next roll hits harder |
| node | **Pass the Curse** | t2, either-or (or Transmute) | `ONSUFFER:bleed -> PASS bleed all` | When bled, pass every Bleed you carry to the foe |
| node | **Transmute** | t2, either-or (or Pass the Curse) | `WHILE -> CONVERT poison INTO burn` | Your poison lands as Burn |
| node | **Malediction** | t3, rank 3 | `WHILE IF TARGET DISTINCT>=3 -> AMPLIFY SKILLS 10%` | Against a foe with 3+ statuses your skill lines are stronger |
| node | **Chaos Hex** | t4 (capstone) | `ONFIGHTSTART -> SHUFFLE SKILLS STORE` | Every fight deals your skills' statuses out again |
| counter | **Purifier (Uncommon)** |  | `ONSUFFER EVERY 3 -> CLEANSE all` | Every third status suffered, cleanses all |

## The general pool

General content reads hooks, not classes, so it accents any archetype that fills the hook (`RULE_TAXONOMY_2026-11-29.md` §3).
Plain cards carry no lines and the best bodies: HEAVY BLOW (170% / 1.5), QUICK JAB (60% / 0.4), DOUBLE STRIKE (2 x 60% / 0.9),
GUARDED SWING (110% / 1.0, high block).

### Cards

| Shape | Card | Role | Body | Tier | Lines | Does |
|---|---|---|---|---|---|---|
| accent | **SUNDER** | setup | 70% / 0.7 | Core | `-> APPLY expose 1` · `IF PREFIX armored -> APPLY expose 2` | Expose 1. Armored foe: Expose 3 instead |
| accent | **BRACE** | setup | 60% / 0.6, high block | Core | `-> ADD fortify 1` · `IF HP<50 -> ADD ward 1` | Fortify 1. Below 50% HP: Ward 1 |
| accent | **STARE DOWN** | setup | 50% / 0.6 | Common | `-> ADD focus 1` · `IF SLOTSLEFT=0 -> APPLY brittle 2` | Focus 1. Close: Brittle 2 |
| accent | **SECOND WIND** | setup | 40% / 0.8 | Common | `-> HEAL 2 PER SELF SLOT` · `ONKILL -> HEAL 10 HP` | Heal 2% max HP per strip slot. Kill: heal 10 HP |
| accent | **WHETSTONE** | setup | 60% / 0.7 | Common | `ONFIRSTHIT -> GRANT WEAPONDAMAGE 1 FOR dungeon` · `ONKILL -> GRANT WEAPONDAMAGE 1 FOR dungeon` | First hit: +1 weapon damage for the dungeon. Kill: +1 weapon damage for the dungeon |
| accent | **PRESS ON** | sequence | 90% / 0.8 | Common | `IF STEP>=2 -> SWING DAMAGE 20%` | Combo step 2+: +20% damage |
| modify | **OPENING GAMBIT** | setup | 60% / 0.6 | Common | `-> GRANT DAMAGE 30% FOR rolls 1 IFTAG payoff` | +30% damage on your next Payoff |
| modify | **ECHO STEP** | sequence | 40% / 0.7 | Uncommon | `ONCOMBO -> RETRIGGER next` | Link: replay the next card |
| modify | **SWITCHBACK** | sequence | 50% / 0.8 | Uncommon | `ONCOMBO IF SLOTSLEFT=0 -> STRIP loop 1` | Link at Close: loop the strip |
| modify | **WIND UP** | setup | 60% / 0.9 | Uncommon | `ONCONNECT AFTER 1 -> GRANT DAMAGE 50% FOR rolls 1` | Next turn: +50% damage on your next roll |
| use | **CASH IN** | payoff | 100% / 1.2 | Common | `-> CASH FULLEST 100` · `ONCASH -> GRANT COMBO 1 FOR rolls 1` | Cash your fullest resource at 100%. When you cash: +1 combo on your next roll |
| use | **BURST** | payoff | 100% / 1.2 | Common | `-> DETONATE 100` · `ONCASH -> APPLY expose 1` | Cash the foe's largest status at 100%. When you cash: Expose 1 |
| use | **CONVERGENCE** | payoff | 110% / 1.2 | Uncommon | `-> SWING DAMAGE 3% PER TARGET UNITS` | +3% damage per status stack on the foe |
| use | **FINISHING BLOW** | payoff | 100% / 1.3 | Common | `IF TARGET HP<20 -> SWING DAMAGE 150%` | Foe below 20% HP: +150% damage |
| chain | **STEADY HANDS** | setup | 50% / 0.5 | Common | `-> GRANT COMBO 2 FOR rolls 1` | +2 combo on your next roll |
| chain | **MOMENTUM** | sequence | 60% / 0.7 | Uncommon | `-> GRANT COMBO 1 FOR rolls 3 RAMP` | +1, +2, +3 combo on your next 3 rolls |
| chain | **IRON NERVE** | setup | 50% / 0.6 | Uncommon | `-> ADD ward 1` · `ONCOMBO -> GRANT COMBO 1 FOR rolls 1` | Ward 1. Link: +1 combo on your next roll |
| chain | **LAST LINK** | payoff | 140% / 1.3 | Rare | `IF STEP>=4 -> SWING DAMAGE 50%` · `IF STEP>=7 -> SWING DAMAGE 100%` | Combo step 4+: +50% damage. Step 7+: +150% instead |
| engine | **GRIMOIRE PAGE** | setup | 40% / 1.0 | Mythic | `ONCE -> REWRITE CARDS GATE INTO NONE` | Once per fight: your cards lose their limits |
| engine | **WILD CARD** | setup | 50% / 0.8 | Rare | `ONCE -> SHUFFLE CARDS STORE` | Once per fight: deal your cards' statuses out again |

### Rolled gear lines (any material)

A rolled line's trigger is the material it rolls on (`ONMATERIAL`): Vampiric on Bone heals when you are hit, on Glass
when you crit. Gates (`EVERY n`, `ONCE PER FIGHT`) keep a line fair on a rare trigger (a kill) and a frequent one (a
connect). Passive lines (`WHILE`) and the `ONMISS` cost on Last Breath / Unwavering do not change.

| Kind | Prefix | Rarity | Line | Does |
|---|---|---|---|---|
| chain | Steady | Common | `ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1` | Every third time the material triggers, the next link is steadier |
| chain | Deep | Uncommon | `WHILE IF STEP>=4 -> COMBO 2` | Combo bonus 4+ links deep |
| chain | Last Breath | Rare | `WHILE IF ward>=1 -> EXEMPT COMBO; ONMISS -> SPEND ward 1` | While warded a miss does not end the combo; each miss spends a ward |
| chain | Unwavering | Rare | `WHILE IF fortify>=2 -> EXEMPT COMBO; ONMISS -> SPEND fortify 2` | With 2+ Fortify a miss does not end the combo; each miss spends 2 |
| chain | of Long Reach | Legendary | `WHILE -> STRIPSLOT 1` | One more strip slot |
| chain | Tactician's | Uncommon | `ONMATERIAL ONCE PER FIGHT -> GRANT COMBO 2 FOR rolls 1` | The material's first trigger each fight makes the next link much steadier |
| bridge | Vampiric | Uncommon | `ONMATERIAL EVERY 2 -> HEAL 2%` | Every second time the material triggers, heal 2% of max HP (to Blood) |
| bridge | Thorned | Common | `ONMATERIAL -> REFLECT 5` | Each time the material triggers, the foe takes a little damage (to Foe) |
| bridge | Opportunist | Common | `ONMATERIAL EVERY 2 -> GRANT DAMAGE 20% FOR rolls 1` | Every second time the material triggers, the next roll hits harder (to Strike) |
| bridge | Headsman's | Uncommon | `WHILE IF TARGET HP<25 -> DAMAGE 15%` | Damage vs a foe below a quarter (Foe to Strike) |
| bridge | Lucky | Uncommon | `ONMATERIAL EVERY 5 -> ADD focus 2` | Every fifth time the material triggers: Focus (to Self) |
| bridge | Plunderer's | Rare | `ONMATERIAL ONCE PER FIGHT -> GRANT DAMAGE 3% FOR dungeon` | The material's first trigger each fight: damage for the rest of the dungeon (to World) |
| bridge | Explorer's | Uncommon | `WHILE -> FIND 5 PER CLEARED` | Magic find per room cleared (World to Loot) |
| bridge | Warded | Common | `ONMATERIAL ONCE PER FIGHT -> ADD resist 1` | The material's first trigger each fight: resist (to Self) |

### Neutral materials

| Material | Tier | Line | Does |
|---|---|---|---|
| Stone (connect) | 1 | `ONMATERIAL EVERY 4 -> ADD harden 1` | Every fourth connect: Guard |
| Stone | 2 | `ONMATERIAL EVERY 5 -> APPLY expose 1` | Every fifth connect exposes |
| Stone | 3 | `ONMATERIAL EVERY 4 -> GRANT COMBO 1 FOR rolls 1` | Every fourth connect steadies the next link |
| Unknown (turn) | 1 | `ONMATERIAL EVERY 3 -> ADD focus 1` | Every third turn: Focus |
| Unknown | 2 | `ONMATERIAL EVERY 4 -> HEAL 3` | Every fourth turn heals |
| Unknown | 3 | `ONMATERIAL EVERY 5 -> SHUFFLE FOE ENEMY STORE` | Every fifth turn scrambles the foe's lines |
| Strange (first hit) | 1 | `ONMATERIAL -> APPLY expose 2` | First hit exposes heavily |
| Strange | 2 | `ONMATERIAL -> ADD ward 1` | First hit: a ward |
| Strange | 3 | `ONMATERIAL -> NEXTROLL 20` | First hit fixes the next roll at 20 |
| Celestial (after a miss) | 1 | `ONMATERIAL -> ADD focus 1` | After a miss: Focus |
| Celestial | 2 | `ONMATERIAL -> HEAL 2` | After a miss: heal a little |
| Celestial | 3 | `ONMATERIAL -> GRANT COMBO 2 FOR rolls 1` | After a miss: a much steadier next link |
| Wood (odd roll) | 1 | `ONMATERIAL EVERY 2 -> APPLY burn 1` | Every second odd roll burns |
| Wood | 2 | `ONMATERIAL EVERY 3 -> ADD fortify 1` | Every third odd roll: Fortify |
| Wood | 3 | `ONMATERIAL -> GRANT COMBO 1 FOR rolls 1` | Odd rolls steady the next link |
| Cloth (take a hit) | 1 | `ONMATERIAL EVERY 2 -> ADD temphp 2` | Every second hit taken: a shield |
| Cloth | 2 | `ONMATERIAL EVERY 3 -> ADD resist 1` | Every third hit taken: resist |
| Cloth | 3 | `ONMATERIAL -> ADD haste 1` | A hit taken: Haste |

### Rooms and dungeons

| Where | Line | Does |
|---|---|---|
| Hallowed (room, hero) | `ONFIGHTSTART -> ADD ward 1` | Each fight here starts warded |
| Bloodsoaked (room, hero) | `ONKILL -> HEAL 5` | Kills here heal |
| Haunted (room, its enemies) | `ONTURN EVERY 3 -> APPLY rattle 1` | Every third turn the enemies rattle you |
| Long Halls (dungeon) | `WHILE -> STRIPSLOT 1` | One more strip slot in this dungeon |
| Deep Dark (dungeon) | `WHILE -> DAMAGE 3% PER CLEARED` | Damage per room cleared |
| Treasure Vault (dungeon) | `WHILE -> FIND 10` | Magic find |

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

362 lines across the four classes, the six hybrids and the general pool; all pass `RULECHECK` (0 problems).
