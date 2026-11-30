"""Ground-up content (2026-11-29): the six hybrids and the general pool. Writes Documentation/groundup/hybrids.json and
general.json in the RULECHECK corpus format. Check with: DF.exe RULECHECK Documentation/groundup/<file>.json"""
import json, os
os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


def e(i, cat, arch, name, owner, effect, line, **kw):
    d = dict(id=i, category=cat, archetype=arch, name=name, effect=effect, owner=owner, line=line, verdict="ok")
    d.update(kw)
    return d


def card(i, arch, name, role, body, tier, effect, line):
    return e(i, "card", arch, name, "card", effect, line, role=role, body=body, tier=tier)


def node(i, arch, name, where, effect, line):
    return e(i, "node", arch, name, "skill", effect, line, tierBand=where)


def counter(i, arch, name, effect, line):
    return e(i, "counter", arch, name, "enemy", effect, line)


def gear(i, arch, name, effect, line, tier):
    return e(i, "gear", arch, name, "item", effect, line, tier=tier)


T0, T1, T2, T3, T4 = "t0 (root)", "t1", "t2, either-or", "t3, rank 3", "t4 (capstone)"

hybrids = [
 # Warbrute: Barbarian + Warrior. Guard becomes Stagger; stun, thorns, toughness at low HP.
 card("h-wb-ironhide", "warbrute", "IRONHIDE", "setup", "70% / 0.8", "Uncommon", "Guard 1. With 3+ Guard: Stagger 2", "-> ADD harden 1; IF harden>=3 -> APPLY stagger 2"),
 card("h-wb-ram", "warbrute", "BATTERING RAM", "payoff", "130% / 1.4", "Uncommon", "+5% damage per Guard. Foe with 3+ Stagger: Stun 1", "-> SWING DAMAGE 5% PER SELF harden; IF TARGET stagger>=3 -> APPLY stun 1"),
 node("h-wb0", "warbrute", "Iron Hide", T0, "Every second Guard gained staggers", "ONGAIN:harden EVERY 2 -> APPLY stagger 1"),
 node("h-wb1", "warbrute", "Bruising Guard", T1, "Hit while holding 2+ Guard: Stagger", "ONTAKEHIT IF harden>=2 -> APPLY stagger 1"),
 node("h-wb2", "warbrute", "Brace", T1, "Below half HP take less", "WHILE IF HP<50 -> TAKEN -10%"),
 node("h-wb3", "warbrute", "Spikes", T2 + " (or Concuss)", "Thorns", "ONTAKEHIT -> REFLECT 10%"),
 node("h-wb4", "warbrute", "Concuss", T2 + " (or Spikes)", "Every fourth Stagger stuns", "ONSTATUSAPPLY:stagger EVERY 4 -> APPLY stun 1"),
 node("h-wb5", "warbrute", "Juggernaut", T3, "With 3+ Guard your skill lines are stronger", "WHILE IF harden>=3 -> AMPLIFY SKILLS 10%"),
 node("h-wb6", "warbrute", "Unbreakable", T4, "Once a fight a lethal blow becomes Guard and a turn of immunity", "ONLETHAL ONCE -> ADD harden 5 THEN IMMUNE all FOR turns 1"),
 counter("x-wb", "warbrute", "Unshakeable (Uncommon)", "Immune to stun", "WHILE -> IMMUNE stun"),

 # Ravager: Barbarian + Rogue. Stagger becomes Bleed; execute, overkill, kills.
 card("h-rv-rip", "ravager", "RIP", "setup", "70% / 0.8", "Uncommon", "Bleed 1 per Stagger on the foe", "-> APPLY bleed 1 PER TARGET stagger"),
 card("h-rv-carve", "ravager", "CARVE", "payoff", "120% / 1.2", "Uncommon", "Foe below 35% HP: +60% damage. Kill: deal the overkill to a random foe", "IF TARGET HP<35 -> SWING DAMAGE 60%; ONKILL -> DAMAGE 1 PER OVERKILL RANDOM"),
 node("h-rv0", "ravager", "Tearing Blows", T0, "Stagger also bleeds", "ONSTATUSAPPLY:stagger -> APPLY bleed 1"),
 node("h-rv1", "ravager", "Blood in the Water", T1, "Damage vs a foe with 3+ Bleed", "WHILE IF TARGET bleed>=3 -> DAMAGE 5%"),
 node("h-rv2", "ravager", "Feast", T1, "A kill: a shield", "ONKILL -> ADD temphp 5"),
 node("h-rv3", "ravager", "Frenzy", T2 + " (or Execution)", "A kill bleeds the whole room", "ONKILL -> APPLY bleed 2 ALL"),
 node("h-rv4", "ravager", "Execution", T2 + " (or Frenzy)", "A hit on a foe below 10% kills it", "ONCONNECT IF TARGET HP<10 -> DAMAGE 9999"),
 node("h-rv5", "ravager", "Bloodlust", T3, "Against a half-dead foe your skill lines are stronger", "WHILE IF TARGET MISSINGHP>=50 -> AMPLIFY SKILLS 10%"),
 node("h-rv6", "ravager", "Massacre", T4, "After the first kill, your kill lines fire on every hit for the fight", "ONKILL ONCE -> REWRITE SKILLS EVENT FROM ONKILL INTO ONEACHHIT"),
 counter("x-rv", "ravager", "Survivor (Uncommon)", "At a quarter HP it wards itself", "ONHPBELOW:25 ONCE -> ADD ward 3"),

 # Ragecaller: Barbarian + Wizard. Pain becomes Burn; acid, pay-then-do, max HP sacrifice.
 card("h-rc-scream", "ragecaller", "SCREAM", "setup", "60% / 0.8", "Uncommon", "Pay 5% max HP, then Burn 1 per 20% HP you are missing", "-> PAY 5% THEN APPLY burn 1 PER MISSINGHP 20"),
 card("h-rc-immolate", "ragecaller", "IMMOLATE", "payoff", "130% / 1.3", "Uncommon", "+5% damage per Burn on the foe. Pay 3% max HP, then Acid 2", "-> SWING DAMAGE 5% PER TARGET burn; -> PAY 3% THEN APPLY acid 2"),
 node("h-rc0", "ragecaller", "Burning Blood", T0, "Paying a cost burns the foe", "ONSELFCOST -> APPLY burn 1"),
 node("h-rc1", "ragecaller", "Fury Sparks", T1, "Every second hit taken burns the attacker", "ONTAKEHIT EVERY 2 -> APPLY burn 1"),
 node("h-rc2", "ragecaller", "Sacrifice", T1, "Less max HP, more damage", "WHILE -> MAXHP -10%; WHILE -> DAMAGE 8%"),
 node("h-rc3", "ragecaller", "Melt", T2 + " (or Cauterize)", "Below half HP your Burn adds acid", "ONSTATUSAPPLY:burn IF HP<50 -> APPLY acid 1"),
 node("h-rc4", "ragecaller", "Cauterize", T2 + " (or Melt)", "Burn ticks heal you", "ONTICK:burn -> HEAL 1 HP"),
 node("h-rc5", "ragecaller", "Pyre", T3, "Against a foe with 4+ Burn your skill lines are stronger", "WHILE IF TARGET burn>=4 -> AMPLIFY SKILLS 10%"),
 node("h-rc6", "ragecaller", "Phoenix", T4, "Once a fight a lethal blow heals you and burns the room", "ONLETHAL ONCE -> HEAL 15 THEN APPLY burn 10 ALL"),
 counter("x-rc", "ragecaller", "Patient (Uncommon)", "Takes much less while the hero is below half HP", "WHILE IF FOE HP<50 -> TAKEN -20%"),

 # Duelist: Warrior + Rogue. The die picks Guard or Bleed; haste, ripostes, reading the foe.
 card("h-du-feint", "duelist", "FEINT", "setup", "60% / 0.5", "Uncommon", "Even roll: Guard 1. Odd roll: Bleed 1", "ONEVEN -> ADD harden 1; ONODD -> APPLY bleed 1"),
 card("h-du-riposte", "duelist", "RIPOSTE STRIKE", "payoff", "110% / 0.9", "Uncommon", "Hit streak above the foe's: +30% damage. Crit: Haste 1", "IF HITSTREAK>FOE HITSTREAK -> SWING DAMAGE 30%; ONCRITICAL -> ADD haste 1"),
 node("h-du0", "duelist", "Riposte", T0, "A dodge plays RIPOSTE STRIKE", "ONDODGE -> PLAY RIPOSTE STRIKE"),
 node("h-du1", "duelist", "Parry Even", T1, "Even rolls: Guard", "ONEVEN -> ADD harden 1"),
 node("h-du2", "duelist", "Cut Odd", T1, "Odd rolls: Bleed", "ONODD -> APPLY bleed 1"),
 node("h-du3", "duelist", "Footwork", T2 + " (or Read the Foe)", "A dodge: Haste", "ONDODGE -> ADD haste 1"),
 node("h-du4", "duelist", "Read the Foe", T2 + " (or Footwork)", "Crit range while your streak beats the foe's", "WHILE IF HITSTREAK>FOE HITSTREAK -> CRIT 2"),
 node("h-du5", "duelist", "En Garde", T3, "With 2+ Haste your skill lines are stronger", "WHILE IF haste>=2 -> AMPLIFY SKILLS 10%"),
 node("h-du6", "duelist", "Perfect Duel", T4, "After a natural 20, your odd-roll lines fire on every hit", "ONNATURALROLL:20 ONCE -> REWRITE SKILLS EVENT FROM ONODD INTO ONCONNECT"),
 counter("x-du", "duelist", "Fencing Master (Uncommon)", "Silences the hero's Duelist cards", "WHILE -> MUTE TAG:duelist"),

 # Spellblade: Warrior + Wizard. Replay the Lead into wards; silence, immunity, delayed effects.
 card("h-sb-wardecho", "spellblade", "WARD ECHO", "setup", "60% / 0.8", "Uncommon", "Guard 1. Link: replay your Lead card", "-> ADD harden 1; ONCOMBO -> RETRIGGER slot:1"),
 card("h-sb-parry", "spellblade", "ARCANE PARRY", "payoff", "100% / 1.0, high block", "Uncommon", "Ward 1. Link: Burn 2 next turn", "-> ADD ward 1; ONCOMBO AFTER 1 -> APPLY burn 2"),
 node("h-sb0", "spellblade", "Runeguard", T0, "Every third link: a ward", "ONCOMBO EVERY 3 -> ADD ward 1"),
 node("h-sb1", "spellblade", "Charged Guard", T1, "Guard gained: AMP on the next slot", "ONGAIN:harden -> GRANT AMP 3% FOR slots 1"),
 node("h-sb2", "spellblade", "Backlash", T1, "A ward breaking burns the foe", "ONLOSE:ward -> APPLY burn 2"),
 node("h-sb3", "spellblade", "Silence", T2 + " (or Aegis)", "Your first hit silences the enemy's lines for two turns", "ONFIRSTHIT -> MUTE ENEMY FOR turns 2"),
 node("h-sb4", "spellblade", "Aegis", T2 + " (or Silence)", "Once a fight below 40% HP, immune to statuses for two turns", "ONHPBELOW:40 ONCE -> IMMUNE all FOR turns 2"),
 node("h-sb5", "spellblade", "Spellguard", T3, "While warded your skill lines are stronger", "WHILE IF ward>=1 -> AMPLIFY SKILLS 10%"),
 node("h-sb6", "spellblade", "Runeblade", T4, "Every fight starts warded and silences the enemy for a turn", "ONFIGHTSTART -> ADD ward 2 THEN MUTE ENEMY FOR turns 1"),
 counter("x-sb", "spellblade", "Ward Breaker (Uncommon)", "Every third turn strips the hero's wards", "ONTURN EVERY 3 -> PURGE ward all"),

 # Hexblade: Rogue + Wizard. Bleed and Burn feed each other; poison, conversion, moving statuses, chaos.
 card("h-hx-hex", "hexblade", "HEX", "setup", "70% / 0.8", "Uncommon", "Bleed 1. When you apply Bleed: Burn 1. When you apply Burn: Bleed 1", "-> APPLY bleed 1; ONSTATUSAPPLY:bleed -> APPLY burn 1; ONSTATUSAPPLY:burn -> APPLY bleed 1"),
 card("h-hx-curse", "hexblade", "CURSE", "payoff", "100% / 1.1", "Uncommon", "+4% damage per status stack on the foe. Scramble the foe's lines", "-> SWING DAMAGE 4% PER TARGET UNITS; -> SHUFFLE FOE ENEMY STORE"),
 node("h-hx0", "hexblade", "Twin Hex", T0, "Every second Bleed also burns", "ONSTATUSAPPLY:bleed EVERY 2 -> APPLY burn 1"),
 node("h-hx1", "hexblade", "Venom Flame", T1, "Every second Burn also poisons", "ONSTATUSAPPLY:burn EVERY 2 -> APPLY poison 1"),
 node("h-hx2", "hexblade", "Feed on Rot", T1, "Each tick on the foe: the next roll hits harder", "ONTICK -> GRANT DAMAGE 2% FOR rolls 1"),
 node("h-hx3", "hexblade", "Pass the Curse", T2 + " (or Transmute)", "When bled, pass every Bleed you carry to the foe", "ONSUFFER:bleed -> PASS bleed all"),
 node("h-hx4", "hexblade", "Transmute", T2 + " (or Pass the Curse)", "Your poison lands as Burn", "WHILE -> CONVERT poison INTO burn"),
 node("h-hx5", "hexblade", "Malediction", T3, "Against a foe with 3+ statuses your skill lines are stronger", "WHILE IF TARGET DISTINCT>=3 -> AMPLIFY SKILLS 10%"),
 node("h-hx6", "hexblade", "Chaos Hex", T4, "Every fight deals your skills' statuses out again", "ONFIGHTSTART -> SHUFFLE SKILLS STORE"),
 counter("x-hx", "hexblade", "Purifier (Uncommon)", "Every third status suffered, cleanses all", "ONSUFFER EVERY 3 -> CLEANSE all"),
]

general = [
 # Accent: one line on a hook any archetype fills.
 card("n-sunder", "accent", "SUNDER", "setup", "70% / 0.7", "Core", "Expose 1. Armored foe: Expose 3 instead", "-> APPLY expose 1; IF PREFIX armored -> APPLY expose 2"),
 card("n-brace", "accent", "BRACE", "setup", "60% / 0.6, high block", "Core", "Fortify 1. Below 50% HP: Ward 1", "-> ADD fortify 1; IF HP<50 -> ADD ward 1"),
 card("n-staredown", "accent", "STARE DOWN", "setup", "50% / 0.6", "Common", "Focus 1. Close: Brittle 2", "-> ADD focus 1; IF SLOTSLEFT=0 -> APPLY brittle 2"),
 card("n-secondwind", "accent", "SECOND WIND", "setup", "40% / 0.8", "Common", "Heal 2% max HP per strip slot. Kill: heal 10 HP", "-> HEAL 2 PER SELF SLOT; ONKILL -> HEAL 10 HP"),
 card("n-whetstone", "accent", "WHETSTONE", "setup", "60% / 0.7", "Common", "First hit: +1 weapon damage for the dungeon. Kill: +1 weapon damage for the dungeon", "ONFIRSTHIT -> GRANT WEAPONDAMAGE 1 FOR dungeon; ONKILL -> GRANT WEAPONDAMAGE 1 FOR dungeon"),
 card("n-presson", "accent", "PRESS ON", "sequence", "90% / 0.8", "Common", "Combo step 2+: +20% damage", "IF STEP>=2 -> SWING DAMAGE 20%"),
 # Modify: changes how a loop runs.
 card("n-gambit", "modify", "OPENING GAMBIT", "setup", "60% / 0.6", "Common", "+30% damage on your next Payoff", "-> GRANT DAMAGE 30% FOR rolls 1 IFTAG payoff"),
 card("n-echostep", "modify", "ECHO STEP", "sequence", "40% / 0.7", "Uncommon", "Link: replay the next card", "ONCOMBO -> RETRIGGER next"),
 card("n-switchback", "modify", "SWITCHBACK", "sequence", "50% / 0.8", "Uncommon", "Link at Close: loop the strip", "ONCOMBO IF SLOTSLEFT=0 -> STRIP loop 1"),
 card("n-delayed", "modify", "WIND UP", "setup", "60% / 0.9", "Uncommon", "Next turn: +50% damage on your next roll", "ONCONNECT AFTER 1 -> GRANT DAMAGE 50% FOR rolls 1"),
 # Use: pays out what a loop built.
 card("n-cashin", "use", "CASH IN", "payoff", "100% / 1.2", "Common", "Cash your fullest resource at 100%. When you cash: +1 combo on your next roll", "-> CASH FULLEST 100; ONCASH -> GRANT COMBO 1 FOR rolls 1"),
 card("n-burst", "use", "BURST", "payoff", "100% / 1.2", "Common", "Cash the foe's largest status at 100%. When you cash: Expose 1", "-> DETONATE 100; ONCASH -> APPLY expose 1"),
 card("n-convergence", "use", "CONVERGENCE", "payoff", "110% / 1.2", "Uncommon", "+3% damage per status stack on the foe", "-> SWING DAMAGE 3% PER TARGET UNITS"),
 card("n-finish", "use", "FINISHING BLOW", "payoff", "100% / 1.3", "Common", "Foe below 20% HP: +150% damage", "IF TARGET HP<20 -> SWING DAMAGE 150%"),
 # Chain: guaranteeing and extending the combo.
 card("n-steady", "chain", "STEADY HANDS", "setup", "50% / 0.5", "Common", "+2 combo on your next roll", "-> GRANT COMBO 2 FOR rolls 1"),
 card("n-momentum", "chain", "MOMENTUM", "sequence", "60% / 0.7", "Uncommon", "+1, +2, +3 combo on your next 3 rolls", "-> GRANT COMBO 1 FOR rolls 3 RAMP"),
 card("n-ironnerve", "chain", "IRON NERVE", "setup", "50% / 0.6", "Uncommon", "Ward 1. Link: +1 combo on your next roll", "-> ADD ward 1; ONCOMBO -> GRANT COMBO 1 FOR rolls 1"),
 card("n-lastlink", "chain", "LAST LINK", "payoff", "140% / 1.3", "Rare", "Combo step 4+: +50% damage. Step 7+: +150% instead", "IF STEP>=4 -> SWING DAMAGE 50%; IF STEP>=7 -> SWING DAMAGE 100%"),
 # Engine: a rewrite, weak body.
 card("n-grimoire", "engine", "GRIMOIRE PAGE", "setup", "40% / 1.0", "Mythic", "Once per fight: your cards lose their limits", "ONCE -> REWRITE CARDS GATE INTO NONE"),
 card("n-wildcard", "engine", "WILD CARD", "setup", "50% / 0.8", "Rare", "Once per fight: deal your cards' statuses out again", "ONCE -> SHUFFLE CARDS STORE"),

 # General rolled gear lines (any material), by rarity. Triggered lines fire on ONMATERIAL (user 2026-11-29): the
 # material the line rolls on picks its event, so gates are sized to work on a rare trigger (kill) and a frequent one
 # (connect). Last Breath / Unwavering keep ONMISS: that half is the cost of the exemption, not the line's trigger.
 gear("ng-steady", "chain", "Steady", "Every third time the material triggers, the next link is steadier", "ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1", "Common"),
 gear("ng-deep", "chain", "Deep", "Combo bonus 4+ links deep", "WHILE IF STEP>=4 -> COMBO 2", "Uncommon"),
 gear("ng-lastbreath", "chain", "Last Breath", "While warded a miss does not end the combo; each miss spends a ward", "WHILE IF ward>=1 -> EXEMPT COMBO; ONMISS -> SPEND ward 1", "Rare"),
 gear("ng-unwavering", "chain", "Unwavering", "With 2+ Fortify a miss does not end the combo; each miss spends 2", "WHILE IF fortify>=2 -> EXEMPT COMBO; ONMISS -> SPEND fortify 2", "Rare"),
 gear("ng-longreach", "chain", "of Long Reach", "One more strip slot", "WHILE -> STRIPSLOT 1", "Legendary"),
 gear("ng-tactician", "chain", "Tactician's", "The material's first trigger each fight makes the next link much steadier", "ONMATERIAL ONCE PER FIGHT -> GRANT COMBO 2 FOR rolls 1", "Uncommon"),
 gear("ng-vampiric", "bridge", "Vampiric", "Every second time the material triggers, heal 2% of max HP (to Blood)", "ONMATERIAL EVERY 2 -> HEAL 2%", "Uncommon"),
 gear("ng-thorned", "bridge", "Thorned", "Each time the material triggers, the foe takes a little damage (to Foe)", "ONMATERIAL -> REFLECT 5", "Common"),
 gear("ng-opportunist", "bridge", "Opportunist", "Every second time the material triggers, the next roll hits harder (to Strike)", "ONMATERIAL EVERY 2 -> GRANT DAMAGE 20% FOR rolls 1", "Common"),
 gear("ng-headsman", "bridge", "Headsman's", "Damage vs a foe below a quarter (Foe to Strike)", "WHILE IF TARGET HP<25 -> DAMAGE 15%", "Uncommon"),
 gear("ng-lucky", "bridge", "Lucky", "Every fifth time the material triggers: Focus (to Self)", "ONMATERIAL EVERY 5 -> ADD focus 2", "Uncommon"),
 gear("ng-plunder", "bridge", "Plunderer's", "The material's first trigger each fight: damage for the rest of the dungeon (to World)", "ONMATERIAL ONCE PER FIGHT -> GRANT DAMAGE 3% FOR dungeon", "Rare"),
 gear("ng-explorer", "bridge", "Explorer's", "Magic find per room cleared (World to Loot)", "WHILE -> FIND 5 PER CLEARED", "Uncommon"),
 gear("ng-warded", "bridge", "Warded", "The material's first trigger each fight: resist (to Self)", "ONMATERIAL ONCE PER FIGHT -> ADD resist 1", "Common"),

 # Neutral materials: three ONMATERIAL lines each.
 gear("nm-stone-1", "stone", "Stone (connect), tier 1", "Every fourth connect: Guard", "ONMATERIAL EVERY 4 -> ADD harden 1", "1"),
 gear("nm-stone-2", "stone", "Stone, tier 2", "Every fifth connect exposes", "ONMATERIAL EVERY 5 -> APPLY expose 1", "2"),
 gear("nm-stone-3", "stone", "Stone, tier 3 (rolled line)", "Every fourth connect steadies the next link", "ONMATERIAL EVERY 4 -> GRANT COMBO 1 FOR rolls 1", "3"),
 gear("nm-unknown-1", "unknown", "Unknown (turn), tier 1", "Every third turn: Focus", "ONMATERIAL EVERY 3 -> ADD focus 1", "1"),
 gear("nm-unknown-2", "unknown", "Unknown, tier 2", "Every fourth turn heals", "ONMATERIAL EVERY 4 -> HEAL 3", "2"),
 gear("nm-unknown-3", "unknown", "Unknown, tier 3", "Every fifth turn scrambles the foe's lines", "ONMATERIAL EVERY 5 -> SHUFFLE FOE ENEMY STORE", "3"),
 gear("nm-strange-1", "strange", "Strange (first hit), tier 1", "First hit exposes heavily", "ONMATERIAL -> APPLY expose 2", "1"),
 gear("nm-strange-2", "strange", "Strange, tier 2", "First hit: a ward", "ONMATERIAL -> ADD ward 1", "2"),
 gear("nm-strange-3", "strange", "Strange, tier 3", "First hit fixes the next roll at 20", "ONMATERIAL -> NEXTROLL 20", "3"),
 gear("nm-celestial-1", "celestial", "Celestial (after a miss), tier 1", "After a miss: Focus", "ONMATERIAL -> ADD focus 1", "1"),
 gear("nm-celestial-2", "celestial", "Celestial, tier 2", "After a miss: heal a little", "ONMATERIAL -> HEAL 2", "2"),
 gear("nm-celestial-3", "celestial", "Celestial, tier 3 (rolled line)", "After a miss: a much steadier next link", "ONMATERIAL -> GRANT COMBO 2 FOR rolls 1", "3"),
 gear("nm-wood-1", "wood", "Wood (odd roll), tier 1", "Every second odd roll burns", "ONMATERIAL EVERY 2 -> APPLY burn 1", "1"),
 gear("nm-wood-2", "wood", "Wood, tier 2", "Every third odd roll: Fortify", "ONMATERIAL EVERY 3 -> ADD fortify 1", "2"),
 gear("nm-wood-3", "wood", "Wood, tier 3 (rolled line)", "Odd rolls steady the next link", "ONMATERIAL -> GRANT COMBO 1 FOR rolls 1", "3"),
 gear("nm-cloth-1", "cloth", "Cloth (take a hit), tier 1", "Every second hit taken: a shield", "ONMATERIAL EVERY 2 -> ADD temphp 2", "1"),
 gear("nm-cloth-2", "cloth", "Cloth, tier 2", "Every third hit taken: resist", "ONMATERIAL EVERY 3 -> ADD resist 1", "2"),
 gear("nm-cloth-3", "cloth", "Cloth, tier 3", "A hit taken: Haste", "ONMATERIAL -> ADD haste 1", "3"),

 # Rooms and dungeons (World): hero lines and enemy lines.
 e("w-room-hallowed", "room", "world", "Hallowed (room, hero)", "dungeon", "Each fight here starts warded", "ONFIGHTSTART -> ADD ward 1"),
 e("w-room-bloodsoaked", "room", "world", "Bloodsoaked (room, hero)", "dungeon", "Kills here heal", "ONKILL -> HEAL 5"),
 e("w-room-haunted", "room", "world", "Haunted (room, its enemies)", "room", "Every third turn the enemies rattle you", "ONTURN EVERY 3 -> APPLY rattle 1"),
 e("w-dun-longhalls", "dungeon", "world", "Long Halls (dungeon)", "dungeon", "One more strip slot in this dungeon", "WHILE -> STRIPSLOT 1"),
 e("w-dun-deepdark", "dungeon", "world", "Deep Dark (dungeon)", "dungeon", "Damage per room cleared", "WHILE -> DAMAGE 3% PER CLEARED"),
 e("w-dun-vault", "dungeon", "world", "Treasure Vault (dungeon)", "dungeon", "Magic find", "WHILE -> FIND 10"),
]

for name, data in [("hybrids", hybrids), ("general", general)]:
    json.dump(data, open(f"Documentation/groundup/{name}.json", "w", encoding="utf-8"), indent=1, ensure_ascii=False)
    print(name, len(data))
