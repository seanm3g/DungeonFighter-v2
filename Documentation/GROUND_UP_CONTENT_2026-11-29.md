# Ground-up content (draft, 2026-11-29)

The content is rebuilt from the archetypes (`RULE_TAXONOMY_2026-11-29.md`): starting kits, class cards, class trees, gear
lines and enemy counters. Materials are triggers and currencies are off (`RULE_WIRING.md`, 2026-11-29). This draft sets
the template every class follows and writes **Barbarian** out in full. The other three classes follow once the template
is agreed. Nothing here is in the game data yet; every line below passes `DF.exe RULECHECK Documentation/groundup/barbarian.json`
(it parses and its owner may use it). Numbers are starting points, not balance.

## 1. The template (every class)

### Starting kit

| When | What | Why |
|---|---|---|
| Level 1 | the class weapon with its **starter card** (the class status: 1 anywhere, more at Close) and one **plain card** (no lines, best body) | the first lesson: your status, and a card that is just good |
| Class point tier 1 | the class **glue card** (a cheap setup on the class status family) | a second link for the strip |
| Tiers 2–4 | one **heartbeat card** per archetype, one per tier | each archetype is shown once; the player sees three ways to play by level 5 |
| Loot | each archetype's payoff and engine cards (weapon actions), gear of its material | the archetype grows from what drops |

### Class cards (12 per class)

| Slot | Count | Shape | Budget (body left) |
|---|---|---|---|
| Starter | 1 | the class status, Lead / Close faces | Core lines, ~90% |
| Plain | 1 | no lines | 100%: the strongest body in its role |
| Glue | 1 | one Core line | ~90% |
| Per archetype: heartbeat cause | 3 | the card that makes the archetype's material event happen, or rides it | Common, ~80% |
| Per archetype: payoff | 3 | cashes what the archetype built | Common, ~80% |
| Per archetype: engine | 3 | a small loop or a strip trick; weak body | Uncommon, ~60–70% |

Hybrid cards (one per hybrid) and the general pool (neutral cards: plain, accent, modify, use, engine) are shared and come
after the four classes.

### Class tree (28 nodes)

Rule lines only (no coded nodes). Branches are named by material, so `ONMATERIAL` on a branch node fires on that
material's event. Tier gates are today's (`SkillTreesConfig.TierPointGates`).

| Part | Tiers (class points needed) | Nodes | Bloom stage | Tier of its lines |
|---|---|---|---|---|
| Core | t0–t10 (free) | 6: root attribute, weapon tag, class-status payoff, a defence, a kill reward, a status chain | Seed | Core |
| Each archetype: band 1 | t11 (10) | 2 parallel, rank 3: the heartbeat's first payoff and its defence | Sprout | Common |
| band 2 | t15 (18) | 2 either-or: the heartbeat into two **different** second hooks | Branch | Uncommon |
| band 3 | t17 (40) | 1, rank 3: an amplifier on the archetype's lines | Bloom | Rare |
| capstone | t19 (70) | 1: a rewrite that turns the archetype into something else | Mutation | Mythic |
| Rite | t13 (10), t18 (55) | 3 either-or doors (one per other class) + 1 kinship node | Bridge | Uncommon–Rare |

6 + 3 × 6 + 4 = 28 nodes (today: 39, many coded or currency-based).

### Gear (per material, 5 lines)

Each material's lines are written on `ONMATERIAL`, so the material is the archetype's heartbeat on any slot. Tier 1–5
follow the base-modifier ladder (1 = one effect, 5 = a pair whose halves feed each other). Base modifiers never grant a
stat bonus; a line that does is a rolled prefix.

### Enemy counters (2 per archetype)

A Common counter that tests the archetype's heartbeat, and a Rare one that shuts it off for a while, so a one-loop build
needs a second hook.

## 2. Barbarian (mace, STR): pain is power, short heavy chains, Stagger

### Cards

| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Reads |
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

Unlocks: CRUSH and BRUTE SWING at level 1; SHOVE at class tier 1; BLOOD OATH (Wrath), SUNDERING BLOW (Executioner), SLAM
DOWN (Victor) at tiers 2, 3 and 4. The payoffs and engines drop as mace actions.

### Tree

**Core (t0–t10)**

| Node | Where | Line | Does |
|---|---|---|---|
| Might | t0, rank 5 | `WHILE -> STR 2` | STR |
| Heavy Hands | t2 | `WHILE IF WEAPON mace -> TAGAS barbarian` | Mace cards count as Barbarian cards |
| Bruiser | t4, rank 3 | `WHILE IF TARGET stagger>=3 -> DAMAGE 5%` | Damage vs a well-staggered foe |
| Thick Skull | t6, rank 3 | `WHILE IF HP<50 -> TAKEN -5%` | Take less below half HP |
| Momentum | t8 | `ONKILL -> ADD temphp 10` | A kill shields you |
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

### How Barbarian builds bloom (examples)

- **Wrath → drain tank:** BLOOD OATH + RETALIATE, Bone gear (Guard, thorns); band 2 Bloodthirst (hits heal below half);
  band 3 Wrath Unbound; capstone Undying Rage cheats death and lifts every limit on the skill lines.
- **Wrath → stagger brawler:** band 2 Spite instead (each hit taken staggers); now Executioner's HEADSMAN cashes the
  Stagger the foe gave you. Two archetypes share the Stagger hook.
- **Executioner → room clearer:** SUNDERING BLOW + HEADSMAN, Iron gear; band 2 Trophy Hunter (+STR per kill for the
  dungeon), band 3 Headcount (stronger lines per kill); Iron tier 5 spreads Stagger and carries overkill.
- **Victor → rhythm:** SLAM DOWN ends the chain early on purpose; Steel gear guards on every end; band 2 Fresh Start
  steadies the next opener; capstone Endless Victory makes every link count as an end, turning a short-chain build into
  a long-chain one (it rotates toward Warrior's Flow).
- **Doors:** Borrowed Edge (crits count as hits taken) opens Ravager-style crit-pain; Borrowed Spark (Stagger burns)
  opens Ragecaller.

## 3. Decisions for you

1. **The template:** 12 class cards, 28 tree nodes (Core 6, three branches of 6, Rite 4), 5 gear lines per material, 2
   counters per archetype. Too few or too many?
2. **Barbarian's three archetypes:** Wrath (Bone), Executioner (Iron), Victor (Steel), as above. Right fantasy for each?
3. **Replace or add:** the ground-up content replaces today's Barbarian tree and cards (old saves keep their learned
   points; nodes that no longer exist refund). The new cards would live in a new card set (`DF_CARD_SET`, like the
   card redesign), and the tree in a new trees file behind a switch.
4. **Starting kit:** starter + plain card at level 1, glue at tier 1, one heartbeat card per tier 2–4.

## 4. What it uses (checked)

60 lines: 11 cards, 28 nodes, 15 gears, 6 counters. All pass `RULECHECK` (0 problems).
Systems touched: Foe (stagger, rattle, weaken, expose), Self (harden, temphp, ward, haste), Strip (STRIP stop / repeat,
RETRIGGER, GRANT FOR slots), Dice (GRANT COMBO / HIT), Blood (PAY, HEAL, TAKEN, ONLETHAL), Rules (AMPLIFY, REWRITE, COUNTAS),
World (GRANT FOR dungeon, kills).
