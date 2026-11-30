import json, os
os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

def card(i, arch, name, role, body, tier, effect, line):
    return dict(id=i, category="card", archetype=arch, name=name, role=role, body=body, tier=tier, effect=effect, owner="card", line=line, verdict="ok")

def node(i, arch, name, where, effect, line):
    return dict(id=i, category="node", archetype=arch, name=name, tierBand=where, effect=effect, owner="skill", line=line, verdict="ok")

def gear(i, arch, name, effect, line):
    return dict(id=i, category="gear", archetype=arch, name=name, effect=effect, owner="item", line=line, verdict="ok")

def counter(i, arch, name, effect, line):
    return dict(id=i, category="counter", archetype=arch, name=name, effect=effect, owner="enemy", line=line, verdict="ok")

B1, B2a, B2b, B3, CAP = "band 1 (t11, rank 3)", "band 2 (t15), either-or", "band 2 (t15), either-or", "band 3 (t17, rank 3)", "capstone (t19)"
RITE, KIN = "Rite (t13), one of three", "Rite (t18)"

warrior = [
 card("w-card-strike", "core", "STRIKE", "starter payoff", "100% / 1.0, high block", "Core", "Guard 1. Close: Guard 3 instead", "-> ADD harden 1; IF SLOTSLEFT=0 -> ADD harden 2"),
 card("w-card-guardup", "core", "GUARD UP", "setup", "60% / 0.6", "Core", "Fortify 1", "-> ADD fortify 1"),
 card("w-card-quickstep", "cadence", "QUICKSTEP", "setup", "70% / 0.6", "Common", "Haste 1. With 3+ Haste: +20% speed for 2 turns", "-> ADD haste 1; IF haste>=3 -> GRANT SPEED 20% FOR turns 2"),
 card("w-card-drumbeat", "cadence", "DRUMBEAT", "payoff", "120% / 1.1", "Common", "+3% damage per fight turn", "-> SWING DAMAGE 3% PER TURN"),
 card("w-card-metronome", "cadence", "METRONOME", "engine", "60% / 0.8", "Uncommon", "Link from turn 4: replay the next card", "ONCOMBO IF TURN>=4 -> RETRIGGER next"),
 card("w-card-hamstring", "bulwark", "HAMSTRING", "setup", "70% / 0.7", "Common", "Slow 1. When you apply Slow: Guard 1", "-> APPLY slow 1; ONSLOW -> ADD harden 1"),
 card("w-card-riposte", "bulwark", "RIPOSTE", "payoff", "110% / 1.2", "Common", "+10% damage per Guard. Lead: Guard 2", "-> SWING DAMAGE 10% PER SELF harden; IF SLOT=1 -> ADD harden 2"),
 card("w-card-shieldwall", "bulwark", "SHIELD WALL", "engine", "40% / 1.0, very high block", "Uncommon", "Guard 2. When you gain Guard: deal 5 damage", "-> ADD harden 2; ONGAIN:harden -> DAMAGE 5"),
 card("w-card-march", "flow", "MARCH", "setup", "70% / 0.7", "Common", "+2 combo on your next 3 rolls, until a miss", "-> GRANT COMBO 2 FOR rolls 3 UNTILMISS"),
 card("w-card-flowingcut", "flow", "FLOWING CUT", "payoff", "115% / 1.0", "Common", "+5% damage per hit in your streak", "-> SWING DAMAGE 5% PER HITSTREAK"),
 card("w-card-rally", "flow", "RALLY", "engine", "60% / 0.8", "Uncommon", "Link at Lead: replay your finisher. Link at Close: replay your opener", "ONCOMBO IF SLOT=1 -> RETRIGGER finisher; ONCOMBO IF SLOTSLEFT=0 -> RETRIGGER opener"),

 node("w-agi", "core", "Agility", "t0, rank 5", "AGI", "WHILE -> AGI 2"),
 node("w-blade", "core", "Bladework", "t2", "Sword cards count as Warrior cards", "WHILE IF WEAPON sword -> TAGAS warrior"),
 node("w-guarded", "core", "Guarded Strikes", "t4, rank 3", "Damage while you hold Guard", "WHILE IF harden>=2 -> DAMAGE 5%"),
 node("w-plate", "core", "Plate Drill", "t6, rank 3", "Armor", "WHILE -> ARMOR 5%"),
 node("w-discipline", "core", "Discipline", "t8", "A kill fortifies you", "ONKILL -> ADD fortify 2"),
 node("w-chain", "core", "Unrelenting", "t9", "+1 to combo rolls per two links (the climb per slot is halved)", "WHILE -> COMBO 1 PER STEP 2"),
 node("w-sentinel", "core", "Sentinel", "t10", "Every third Guard gained: Haste", "ONGAIN:harden EVERY 3 -> ADD haste 1"),

 node("w-c1", "cadence", "Steady Beat", B1, "Every second turn: Haste", "ONMATERIAL EVERY 2 -> ADD haste 1"),
 node("w-c2", "cadence", "War Drum", B1, "Each turn: the next roll hits harder", "ONMATERIAL -> GRANT DAMAGE 4% FOR rolls 1"),
 node("w-c3", "cadence", "Crescendo", B2a + ", or Second Wind", "From turn 3, each turn rattles the foe (Time to Foe)", "ONMATERIAL IF TURN>=3 -> APPLY rattle 1"),
 node("w-c4", "cadence", "Second Wind", B2b + ", or Crescendo", "Every third turn heals (Time to Blood)", "ONMATERIAL EVERY 3 -> HEAL 3"),
 node("w-c5", "cadence", "Tempo Master", B3, "With 2+ Haste your skill lines are stronger", "WHILE IF haste>=2 -> AMPLIFY SKILLS 10%"),
 node("w-c6", "cadence", "Perpetual Motion", CAP, "From turn 5, your turn lines fire on every hit", "ONMATERIAL ONCE IF TURN>=5 -> REWRITE SKILLS EVENT FROM ONTURN INTO ONCONNECT"),

 node("w-b1", "bulwark", "Pinning Drill", B1, "Each slow: Guard", "ONMATERIAL -> ADD harden 1"),
 node("w-b2", "bulwark", "Dead Weight", B1, "Take less from a slowed foe", "WHILE IF TARGET slow -> TAKEN -5%"),
 node("w-b3", "bulwark", "Shield Bash", B2a + ", or Spiked Guard", "Every third slow stuns (Guard to Foe)", "ONMATERIAL EVERY 3 -> APPLY stun 1"),
 node("w-b4", "bulwark", "Spiked Guard", B2b + ", or Shield Bash", "While guarded, hits taken strike back (Guard to Blood)", "ONTAKEHIT IF harden>=1 -> REFLECT 10%"),
 node("w-b5", "bulwark", "Phalanx", B3, "Against a slowed foe your skill lines are stronger", "WHILE IF TARGET slow -> AMPLIFY SKILLS 10%"),
 node("w-b6", "bulwark", "Immovable", CAP, "After the first slow, your slow lines fire when you are hit too", "ONMATERIAL ONCE -> REWRITE SKILLS EVENT FROM ONSLOW INTO ONTAKEHIT"),

 node("w-f1", "flow", "Unbroken Form", B1, "Each consecutive hit steadies the next roll", "ONMATERIAL -> GRANT COMBO 1 FOR rolls 1"),
 node("w-f2", "flow", "Cutting Rhythm", B1, "Damage per hit in your streak", "WHILE -> DAMAGE 1% PER HITSTREAK"),
 node("w-f3", "flow", "Flowing Strikes", B2a + ", or Never Falter", "A long streak replays the next card (Strip to Strip)", "ONMATERIAL IF HITSTREAK>=4 -> RETRIGGER next"),
 node("w-f4", "flow", "Hold the Line", B2b + ", or Flowing Strikes", "While you hold Focus a miss does not end the combo; each miss spends 1 Focus (Strip to Self)", "WHILE IF focus>=1 -> EXEMPT COMBO; ONMISS -> SPEND focus 1"),
 node("w-f5", "flow", "Flow State", B3, "With a 3+ streak your skill lines are stronger", "WHILE IF HITSTREAK>=3 -> AMPLIFY SKILLS 10%"),
 node("w-f6", "flow", "Endless Form", CAP, "+1 to combo rolls per link: the climb per slot is cancelled", "WHILE -> COMBO 1 PER STEP"),

 node("w-r1", "rite", "Borrowed Fury", RITE, "Hit while guarded: Stagger (Barbarian door)", "ONTAKEHIT IF harden>=1 -> APPLY stagger 1"),
 node("w-r2", "rite", "Borrowed Edge", RITE, "Crits guard you (Rogue door)", "ONCRITICAL -> ADD harden 1"),
 node("w-r3", "rite", "Borrowed Focus", RITE, "Guard gained focuses you (Wizard door)", "ONGAIN:harden -> ADD focus 1"),
 node("w-r4", "rite", "Martial Kinship", KIN, "AGI per Warrior piece worn", "WHILE -> AGI 1 PER WORN warrior"),

 gear("g-bronze-1", "cadence", "Bronze, tier 1", "Every second turn: Fortify", "ONMATERIAL EVERY 2 -> ADD fortify 1"),
 gear("g-bronze-2", "cadence", "Bronze, tier 2", "Every third turn: Haste", "ONMATERIAL EVERY 3 -> ADD haste 1"),
 gear("g-bronze-3", "cadence", "Bronze, tier 3", "From turn 3, each turn rattles the foe", "ONMATERIAL IF TURN>=3 -> APPLY rattle 1"),
 gear("g-bronze-4", "cadence", "Bronze, tier 4", "Every fourth turn: a ward", "ONMATERIAL EVERY 4 -> ADD ward 1"),
 gear("g-bronze-5", "cadence", "Bronze, tier 5 (pair)", "Turns build Haste; deep Haste replays the next card", "ONMATERIAL -> ADD haste 1; ONGAIN:haste IF haste>=3 -> RETRIGGER next"),
 gear("g-gold-1", "bulwark", "Gold, tier 1", "Each slow: Guard", "ONMATERIAL -> ADD harden 1"),
 gear("g-gold-2", "bulwark", "Gold, tier 2", "Each slow weakens", "ONMATERIAL -> APPLY weaken 1"),
 gear("g-gold-3", "bulwark", "Gold, tier 3", "Each slow deals a little damage", "ONMATERIAL -> REFLECT 5"),
 gear("g-gold-4", "bulwark", "Gold, tier 4", "Every second slow stuns", "ONMATERIAL EVERY 2 -> APPLY stun 1"),
 gear("g-gold-5", "bulwark", "Gold, tier 5 (pair)", "Slows guard you; deep Guard slows again", "ONMATERIAL -> ADD harden 1; ONGAIN:harden IF harden>=4 -> APPLY slow 1"),
 gear("g-mithril-1", "flow", "Mithril, tier 1", "Every second consecutive hit: Guard", "ONMATERIAL EVERY 2 -> ADD harden 1"),
 gear("g-mithril-2", "flow", "Mithril, tier 2", "Every third consecutive hit exposes", "ONMATERIAL EVERY 3 -> APPLY expose 1"),
 gear("g-mithril-3", "flow", "Mithril, tier 3 (rolled line)", "Consecutive hits steady the next roll", "ONMATERIAL -> GRANT COMBO 1 FOR rolls 1"),
 gear("g-mithril-4", "flow", "Mithril, tier 4", "A long streak: Haste", "ONMATERIAL IF HITSTREAK>=4 -> ADD haste 1"),
 gear("g-mithril-5", "flow", "Mithril, tier 5 (pair)", "Consecutive hits focus you; deep Focus plays your finisher", "ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=3 -> RETRIGGER finisher"),

 counter("x-cadence-1", "cadence", "Drummer (Common)", "Every second turn staggers the hero (slower actions)", "ONTURN EVERY 2 -> APPLY stagger 1"),
 counter("x-cadence-2", "cadence", "Stopwatch (Rare)", "Silences the hero's skills while the hero holds 2+ Haste", "WHILE IF FOE haste>=2 -> MUTE SKILLS"),
 counter("x-bulwark-1", "bulwark", "Sunderer (Common)", "Strips the hero's Guard once it builds", "ONTURN IF FOE harden>=3 -> PURGE harden 2"),
 counter("x-bulwark-2", "bulwark", "Unslowable (Rare)", "Immune to slow", "WHILE -> IMMUNE slow"),
 counter("x-flow-1", "flow", "Jarring (Common)", "Every third hit it takes rattles the hero", "ONTAKEHIT EVERY 3 -> APPLY rattle 1"),
 counter("x-flow-2", "flow", "Spoiler (Rare)", "A long hero streak silences the hero's gear for two turns", "ONENEMYACT IF FOE HITSTREAK>=4 -> MUTE ITEMS FOR turns 2"),
]

rogue = [
 card("r-card-stab", "core", "STAB", "starter payoff", "2 hits x 50% / 0.7", "Core", "Bleed 1. Close: Bleed 3 instead", "-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2"),
 card("r-card-feint", "core", "FEINT JAB", "setup", "60% / 0.5", "Core", "Expose 1", "-> APPLY expose 1"),
 card("r-card-aim", "precision", "TAKING AIM", "setup", "60% / 0.7", "Common", "Crit on 18+ this fight. Crit: +30% damage on the next card", "-> CRITFACE 18; ONCRITICAL -> GRANT DAMAGE 30% FOR slots 1"),
 card("r-card-surgical", "precision", "SURGICAL", "payoff", "120% / 1.1", "Common", "+5% damage per crit this fight. Crit: Brittle 2", "-> SWING DAMAGE 5% PER CRITS; ONCRITICAL -> APPLY brittle 2"),
 card("r-card-dice", "precision", "LOADED DICE", "engine", "50% / 0.6", "Uncommon", "Once per fight: your next roll is a 20", "ONCE -> NEXTROLL 20"),
 card("r-card-flurry", "shade", "FLURRY", "setup", "4 hits x 25% / 0.8", "Common", "Each hit: Bleed 1", "ONEACHHIT -> APPLY bleed 1"),
 card("r-card-fan", "shade", "FAN OF KNIVES", "payoff", "4 hits x 30% / 1.0", "Common", "+10% damage per Bleed on the foe", "-> SWING DAMAGE 10% PER TARGET bleed"),
 card("r-card-shadowstep", "shade", "SHADOWSTEP", "engine", "50% / 0.5", "Uncommon", "+2 combo on your next 2 rolls. After a miss: +2 combo on your next roll", "-> GRANT COMBO 2 FOR rolls 2; ONAFTERMISS -> GRANT COMBO 2 FOR rolls 1"),
 card("r-card-envenom", "bounty", "ENVENOM", "setup", "70% / 0.7", "Common", "Poison 2. Foe below 50% HP: Bleed 2", "-> APPLY poison 2; IF TARGET HP<50 -> APPLY bleed 2"),
 card("r-card-headhunt", "bounty", "HEADHUNT", "payoff", "100% / 1.1", "Common", "Foe below 30% HP: +100% damage. Kill: replay your opener", "IF TARGET HP<30 -> SWING DAMAGE 100%; ONKILL -> RETRIGGER opener"),
 card("r-card-veins", "bounty", "OPEN VEINS", "engine", "50% / 0.9", "Uncommon", "Bleed 1. Kill: Bleed 3 on a random foe", "-> APPLY bleed 1; ONKILL -> APPLY bleed 3 RANDOM"),

 node("r-tec", "core", "Technique", "t0, rank 5", "TEC", "WHILE -> TEC 2"),
 node("r-dagger", "core", "Knifework", "t2", "Dagger cards count as Rogue cards", "WHILE IF WEAPON dagger -> TAGAS rogue"),
 node("r-edge", "core", "Find the Gap", "t4, rank 3", "Damage vs a bleeding foe", "WHILE IF TARGET bleed -> DAMAGE 5%"),
 node("r-evade", "core", "Light Feet", "t6, rank 3", "A dodge: Haste", "ONDODGE -> ADD haste 1"),
 node("r-cutpurse", "core", "Cutpurse", "t8", "A kill: Haste", "ONKILL -> ADD haste 2"),
 node("r-chain", "core", "Unrelenting", "t9", "+1 to combo rolls per two links (the climb per slot is halved)", "WHILE -> COMBO 1 PER STEP 2"),
 node("r-wound", "core", "Worrying Wounds", "t10", "Every third Bleed exposes", "ONSTATUSAPPLY:bleed EVERY 3 -> APPLY expose 1"),

 node("r-p1", "precision", "Keen Edge", B1, "Each crit makes the foe brittle", "ONMATERIAL -> APPLY brittle 1"),
 node("r-p2", "precision", "Hairline", B1, "Crit range", "WHILE -> CRIT 1"),
 node("r-p3", "precision", "Shatter", B2a + ", or Snake Eyes", "A crit on a brittle foe deals extra (Dice to Strike)", "ONMATERIAL IF TARGET brittle>=2 -> DAMAGE 10%"),
 node("r-p4", "precision", "Snake Eyes", B2b + ", or Shatter", "Every third crit fixes the next roll at 20 (Dice to Dice)", "ONMATERIAL EVERY 3 -> NEXTROLL 20"),
 node("r-p5", "precision", "Glass Cannon", B3, "After two crits your skill lines are stronger", "WHILE IF CRITS>=2 -> AMPLIFY SKILLS 15%"),
 node("r-p6", "precision", "Perfect Aim", CAP, "After the first crit, your crit lines fire on every hit", "ONMATERIAL ONCE -> REWRITE SKILLS EVENT FROM ONCRITICAL INTO ONCONNECT"),

 node("r-s1", "shade", "Open Wounds", B1, "Every second attack bleeds", "ONMATERIAL EVERY 2 -> APPLY bleed 1"),
 node("r-s2", "shade", "Setup Artist", B1, "Every third attack exposes", "ONMATERIAL EVERY 3 -> APPLY expose 1"),
 node("r-s3", "shade", "Scatter", B2a + ", or Feint Step", "Late hits of a flurry bleed another foe (Strike to Foe, spread)", "ONEACHHIT IF HIT>=3 -> APPLY bleed 1 RANDOM"),
 node("r-s4", "shade", "Feint Step", B2b + ", or Scatter", "Every second attack steadies the next combo roll (Strike to Dice)", "ONMATERIAL EVERY 2 -> GRANT COMBO 1 FOR rolls 1"),
 node("r-s5", "shade", "Exposed Nerve", B3, "Against an exposed foe your skill lines are stronger", "WHILE IF TARGET expose -> AMPLIFY SKILLS 10%"),
 node("r-s6", "shade", "Shadow Dance", CAP, "With a 3-hit streak, your attack lines fire on every hit", "ONMATERIAL ONCE IF HITSTREAK>=3 -> REWRITE SKILLS EVENT FROM ONATTACK INTO ONEACHHIT"),

 node("r-o1", "bounty", "Bounty", B1, "A kill: the next two rolls hit harder", "ONMATERIAL -> GRANT DAMAGE 20% FOR rolls 2"),
 node("r-o2", "bounty", "Deep Cut", B1, "Bleed ticks harder", "WHILE -> POTENCY bleed 10%"),
 node("r-o3", "bounty", "Contagion", B2a + ", or Treasure Hunter", "A kill bleeds another foe (Foe to Foe, spread)", "ONMATERIAL -> APPLY bleed 3 RANDOM"),
 node("r-o4", "bounty", "Treasure Hunter", B2b + ", or Contagion", "Magic find per kill this dungeon (Foe to World)", "WHILE -> FIND 5 PER KILLS"),
 node("r-o5", "bounty", "Hemorrhage", B3, "Against a foe with 2+ statuses your skill lines are stronger", "WHILE IF TARGET DISTINCT>=2 -> AMPLIFY SKILLS 10%"),
 node("r-o6", "bounty", "Plague", CAP, "After the dungeon's first kill, your skill statuses spread to every foe", "ONMATERIAL ONCE PER DUNGEON -> REWRITE SKILLS TARGET INTO ALL FOR dungeon"),

 node("r-r1", "rite", "Borrowed Fury", RITE, "Hits taken bleed the attacker (Barbarian door)", "ONTAKEHIT -> APPLY bleed 1"),
 node("r-r2", "rite", "Borrowed Guard", RITE, "Crits guard you (Warrior door)", "ONCRITICAL -> ADD harden 1"),
 node("r-r3", "rite", "Borrowed Flame", RITE, "Every second Bleed also burns (Wizard door)", "ONSTATUSAPPLY:bleed EVERY 2 -> APPLY burn 1"),
 node("r-r4", "rite", "Shadow Kinship", KIN, "TEC per Rogue piece worn", "WHILE -> TEC 1 PER WORN rogue"),

 gear("g-glass-1", "precision", "Glass, tier 1", "A crit makes the foe brittle", "ONMATERIAL -> APPLY brittle 1"),
 gear("g-glass-2", "precision", "Glass, tier 2", "A crit marks the foe", "ONMATERIAL -> APPLY mark 1"),
 gear("g-glass-3", "precision", "Glass, tier 3 (rolled line)", "A crit widens the next roll's crit range", "ONMATERIAL -> GRANT CRIT 2 FOR rolls 1"),
 gear("g-glass-4", "precision", "Glass, tier 4", "A crit deals 15% of it again", "ONMATERIAL -> DAMAGE 15%"),
 gear("g-glass-5", "precision", "Glass, tier 5 (pair)", "Crits stack Brittle; deep Brittle fixes the next roll at 20", "ONMATERIAL -> APPLY brittle 1; ONSTATUSAPPLY:brittle IF TARGET brittle>=3 -> NEXTROLL 20"),
 gear("g-shadow-1", "shade", "Shadow, tier 1", "Every third attack bleeds", "ONMATERIAL EVERY 3 -> APPLY bleed 1"),
 gear("g-shadow-2", "shade", "Shadow, tier 2", "Every third attack exposes", "ONMATERIAL EVERY 3 -> APPLY expose 1"),
 gear("g-shadow-3", "shade", "Shadow, tier 3 (rolled line)", "Every third attack steadies the next combo roll", "ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1"),
 gear("g-shadow-4", "shade", "Shadow, tier 4", "A multi-hit attack bleeds more", "ONMATERIAL IF EXTRAHITS>=2 -> APPLY bleed 2"),
 gear("g-shadow-5", "shade", "Shadow, tier 5 (pair)", "Attacks build Haste; deep Haste exposes", "ONMATERIAL EVERY 2 -> ADD haste 1; ONGAIN:haste IF haste>=3 -> APPLY expose 2"),
 gear("g-obsidian-1", "bounty", "Obsidian, tier 1", "A kill: Haste", "ONMATERIAL -> ADD haste 2"),
 gear("g-obsidian-2", "bounty", "Obsidian, tier 2", "A kill bleeds another foe", "ONMATERIAL -> APPLY bleed 3 RANDOM"),
 gear("g-obsidian-3", "bounty", "Obsidian, tier 3", "A kill heals", "ONMATERIAL -> HEAL 10"),
 gear("g-obsidian-4", "bounty", "Obsidian, tier 4", "A kill carries its overkill to another foe", "ONMATERIAL -> DAMAGE 1 PER OVERKILL RANDOM"),
 gear("g-obsidian-5", "bounty", "Obsidian, tier 5 (pair)", "A kill poisons the room; poison ticks heal you", "ONMATERIAL -> APPLY poison 3 ALL; ONTICK:poison EVERY 3 -> HEAL 2 HP"),

 counter("x-precision-1", "precision", "Tempered (Common)", "Shakes off Brittle", "ONSUFFER:brittle -> CLEANSE brittle"),
 counter("x-precision-2", "precision", "Hardened Shell (Rare)", "After the hero's second crit it takes much less", "WHILE IF FOE CRITS>=2 -> TAKEN -30%"),
 counter("x-shade-1", "shade", "Plated (Common)", "Armor (many small hits suffer)", "WHILE -> ARMOR 10%"),
 counter("x-shade-2", "shade", "Barbed (Rare)", "Every hit it takes strikes back", "ONEACHHITTAKEN -> REFLECT 3"),
 counter("x-bounty-1", "bounty", "Clotting (Common)", "Every second Bleed is cleansed", "ONSUFFER:bleed EVERY 2 -> CLEANSE bleed"),
 counter("x-bounty-2", "bounty", "Antivenom (Rare)", "Immune to poison", "WHILE -> IMMUNE poison"),
]

wizard = [
 card("z-card-bolt", "core", "BOLT", "starter payoff", "100% / 1.0", "Core", "Burn 1. Close: Burn 3 instead", "-> APPLY burn 1; IF SLOTSLEFT=0 -> APPLY burn 2"),
 card("z-card-spark", "core", "SPARK", "setup", "60% / 0.6", "Core", "Focus 1", "-> ADD focus 1"),
 card("z-card-prelude", "weave", "PRELUDE", "setup", "60% / 0.7", "Common", "Link: +10%, +20%, +30% AMP on the next 3 slots", "ONCOMBO -> GRANT AMP 10% FOR slots 3 RAMP"),
 card("z-card-coda", "weave", "CODA", "payoff", "120% / 1.3", "Common", "Release everything queued at +40%. +5% AMP per Burn on the foe", "-> RELEASE 40; -> SWING AMP 5% PER TARGET burn"),
 card("z-card-echo", "weave", "ECHO", "engine", "50% / 0.7", "Uncommon", "Burn 1. Link: replay the next card", "-> APPLY burn 1; ONCOMBO -> RETRIGGER next"),
 card("z-card-channel", "lens", "CHANNEL", "setup", "50% / 0.6", "Common", "Focus 1 per strip slot (slot 3: Focus 3)", "-> ADD focus 1 PER SELF SLOT"),
 card("z-card-clarity", "lens", "CLARITY", "payoff", "110% / 1.1", "Common", "+8% damage per Focus", "-> SWING DAMAGE 8% PER SELF focus"),
 card("z-card-foresight", "lens", "FORESIGHT", "engine", "40% / 0.6", "Uncommon", "Focus 1. When you gain Focus: advantage on your next roll", "-> ADD focus 1; ONFOCUS -> GRANT ADVANTAGE 1 FOR rolls 1"),
 card("z-card-kindle", "sigil", "KINDLE", "setup", "70% / 0.8", "Common", "Burn 2. When you apply Burn: Expose 1", "-> APPLY burn 2; ONSTATUSAPPLY:burn -> APPLY expose 1"),
 card("z-card-detonate", "sigil", "DETONATE", "payoff", "100% / 1.2", "Common", "Cash the foe's largest status at 100%. When you cash: Burn 1", "-> DETONATE 100; ONCASH -> APPLY burn 1"),
 card("z-card-wildfire", "sigil", "WILDFIRE", "engine", "60% / 1.0", "Uncommon", "Burn 1 on every foe", "-> APPLY burn 1 ALL"),

 node("z-int", "core", "Intellect", "t0, rank 5", "INT", "WHILE -> INT 2"),
 node("z-wand", "core", "Wandwork", "t2", "Wand cards count as Wizard cards", "WHILE IF WEAPON wand -> TAGAS wizard"),
 node("z-heat", "core", "Searing", "t4, rank 3", "Damage vs a burning foe", "WHILE IF TARGET burn -> DAMAGE 5%"),
 node("z-ward", "core", "Warding", "t6, rank 3", "Start each fight with resist", "ONFIGHTSTART -> ADD resist 1"),
 node("z-mana", "core", "Mana Tap", "t8", "A kill: Focus", "ONKILL -> ADD focus 2"),
 node("z-chain", "core", "Unrelenting", "t9", "+1 to combo rolls per two links (the climb per slot is halved)", "WHILE -> COMBO 1 PER STEP 2"),
 node("z-cinder", "core", "Cinders", "t10", "Every third Burn weakens", "ONSTATUSAPPLY:burn EVERY 3 -> APPLY weaken 1"),

 node("z-w1", "weave", "Soft Echo", B1, "Each link: AMP on the next slot", "ONMATERIAL -> GRANT AMP 3% FOR slots 1"),
 node("z-w2", "weave", "Bent Bough", B1.replace("rank 3", "rank 2"), "One more strip slot per rank (past the level cap)", "WHILE -> STRIPSLOT 1"),
 node("z-w3", "weave", "Lash", B2a + ", or Tempo Weave", "Deep links burn (Strip to Foe)", "ONMATERIAL IF SLOT>=3 -> APPLY burn 1"),
 node("z-w4", "weave", "Tempo Weave", B2b + ", or Lash", "On a long strip each link makes your cards stronger this fight (Strip to Rules)", "ONMATERIAL IF SLOTS>=5 -> AMPLIFY CARDS 5%"),
 node("z-w5", "weave", "Grand Design", B3, "With 4+ slots your skill lines are stronger", "WHILE IF SLOTS>=4 -> AMPLIFY SKILLS 10%"),
 node("z-w6", "weave", "Infinite Loop", CAP, "The first Close link loops the strip and frees your cards of their limits", "ONMATERIAL ONCE IF SLOTSLEFT=0 -> STRIP loop THEN REWRITE CARDS GATE INTO NONE"),

 node("z-l1", "lens", "Focus Lens", B1, "Each Focus gained steadies the next roll", "ONMATERIAL -> GRANT HIT 1 FOR rolls 1"),
 node("z-l2", "lens", "Clear Mind", B1, "Combo per 2 Focus", "WHILE -> COMBO 1 PER focus 2"),
 node("z-l3", "lens", "Loaded Odds", B2a + ", or Refraction", "With 3+ Focus, gaining Focus fixes the next roll at 20 (Self to Dice)", "ONMATERIAL IF focus>=3 -> NEXTROLL 20"),
 node("z-l4", "lens", "Refraction", B2b + ", or Loaded Odds", "Every second Focus gained: a ward (Self to Blood)", "ONMATERIAL EVERY 2 -> ADD ward 1"),
 node("z-l5", "lens", "Harmonics", B3, "With 3+ Focus your skill lines are stronger", "WHILE IF focus>=3 -> AMPLIFY SKILLS 10%"),
 node("z-l6", "lens", "Clairvoyance", CAP, "At 5 Focus your skill lines lose every limit", "ONMATERIAL ONCE IF focus>=5 -> REWRITE SKILLS GATE INTO NONE"),

 node("z-s1", "sigil", "Sigil Burn", B1, "Every third connect burns", "ONMATERIAL EVERY 3 -> APPLY burn 1"),
 node("z-s2", "sigil", "Kindled Mind", B1, "Burn ticks harder", "WHILE -> POTENCY burn 10%"),
 node("z-s3", "sigil", "Thermal Shock", B2a + ", or Wildfire Rune", "Your Bleed lands as Burn (Foe to Foe, conversion)", "WHILE -> CONVERT bleed INTO burn"),
 node("z-s4", "sigil", "Wildfire Rune", B2b + ", or Thermal Shock", "A connect on a well-burnt foe burns the room (Foe to Foe, area)", "ONMATERIAL IF TARGET burn>=4 -> APPLY burn 1 ALL"),
 node("z-s5", "sigil", "Overload", B3, "Against a foe with 3+ Burn your skill lines are stronger", "WHILE IF TARGET burn>=3 -> AMPLIFY SKILLS 10%"),
 node("z-s6", "sigil", "Fracture Glyph", CAP, "Against a foe with 3+ statuses, your gear's Bleed lines apply Burn", "ONMATERIAL ONCE IF TARGET DISTINCT>=3 -> REWRITE ITEMS STORE FROM bleed INTO burn"),

 node("z-r1", "rite", "Borrowed Rage", RITE, "Paying a cost focuses you (Barbarian door)", "ONSELFCOST -> ADD focus 1"),
 node("z-r2", "rite", "Borrowed Drill", RITE, "Guard gained burns the foe (Warrior door)", "ONGAIN:harden -> APPLY burn 1"),
 node("z-r3", "rite", "Borrowed Venom", RITE, "Every second Burn also poisons (Rogue door)", "ONSTATUSAPPLY:burn EVERY 2 -> APPLY poison 1"),
 node("z-r4", "rite", "Arcane Kinship", KIN, "INT per Wizard piece worn", "WHILE -> INT 1 PER WORN wizard"),

 gear("g-willow-1", "weave", "Willow, tier 1", "Every third link: Focus", "ONMATERIAL EVERY 3 -> ADD focus 1"),
 gear("g-willow-2", "weave", "Willow, tier 2", "Every second link burns", "ONMATERIAL EVERY 2 -> APPLY burn 1"),
 gear("g-willow-3", "weave", "Willow, tier 3 (rolled line)", "Each link steadies the next slot's combo roll", "ONMATERIAL -> GRANT COMBO 1 FOR slots 1"),
 gear("g-willow-4", "weave", "Willow, tier 4", "A deep link replays the next card", "ONMATERIAL IF SLOT>=4 -> RETRIGGER next"),
 gear("g-willow-5", "weave", "Willow, tier 5 (pair)", "Links build Focus; deep Focus loops the strip", "ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=4 -> STRIP loop"),
 gear("g-silver-1", "lens", "Silver, tier 1", "Every second Focus gained: resist", "ONMATERIAL EVERY 2 -> ADD resist 1"),
 gear("g-silver-2", "lens", "Silver, tier 2", "Every second Focus gained rattles the foe", "ONMATERIAL EVERY 2 -> APPLY rattle 1"),
 gear("g-silver-3", "lens", "Silver, tier 3 (rolled line)", "Focus gained steadies the next roll", "ONMATERIAL -> GRANT HIT 1 FOR rolls 1"),
 gear("g-silver-4", "lens", "Silver, tier 4", "Focus gained at 3+ Focus: a ward", "ONMATERIAL IF focus>=3 -> ADD ward 1"),
 gear("g-silver-5", "lens", "Silver, tier 5 (pair)", "Focus weakens the foe; weakening focuses you", "ONMATERIAL -> APPLY weaken 1; ONSTATUSAPPLY:weaken -> ADD focus 1"),
 gear("g-crystal-1", "sigil", "Crystal, tier 1", "Every fourth connect burns", "ONMATERIAL EVERY 4 -> APPLY burn 1"),
 gear("g-crystal-2", "sigil", "Crystal, tier 2", "Every fourth connect exposes", "ONMATERIAL EVERY 4 -> APPLY expose 1"),
 gear("g-crystal-3", "sigil", "Crystal, tier 3", "A connect on a well-burnt foe focuses you", "ONMATERIAL IF TARGET burn>=3 -> ADD focus 1"),
 gear("g-crystal-4", "sigil", "Crystal, tier 4", "Every fifth connect burns the room", "ONMATERIAL EVERY 5 -> APPLY burn 2 ALL"),
 gear("g-crystal-5", "sigil", "Crystal, tier 5 (pair)", "Connects burn; Burn ticks focus you", "ONMATERIAL EVERY 3 -> APPLY burn 1; ONTICK:burn EVERY 2 -> ADD focus 1"),

 counter("x-weave-1", "weave", "Interrupter (Common)", "Rattles the hero once the hero's chain runs deep", "ONENEMYACT IF FOE STEP>=4 -> APPLY rattle 1"),
 counter("x-weave-2", "weave", "Silencer (Rare)", "Its first hit silences the hero's cards for a turn", "ONFIRSTHIT -> MUTE CARDS FOR turns 1"),
 counter("x-lens-1", "lens", "Mind Thief (Common)", "Steals Focus once the hero builds it", "ONENEMYACT IF FOE focus>=3 -> STEAL focus 1"),
 counter("x-lens-2", "lens", "Null Field (Rare)", "Silences the hero's skills while the hero holds 4+ Focus", "WHILE IF FOE focus>=4 -> MUTE SKILLS"),
 counter("x-sigil-1", "sigil", "Fireproof (Common)", "Every second Burn is cleansed", "ONSUFFER:burn EVERY 2 -> CLEANSE burn"),
 counter("x-sigil-2", "sigil", "Salamander (Rare)", "Immune to burn", "WHILE -> IMMUNE burn"),
]

for name, data in [("warrior", warrior), ("rogue", rogue), ("wizard", wizard)]:
    json.dump(data, open(f"Documentation/groundup/{name}.json", "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print(name, len(data))
