"""Writes GameData/CardSets/minimal-2026-12-07/ (Documentation/MINIMAL_2026-12-07.md).

Minimal mode: 4 classes x 5 cards (one status each), 3 dungeons x 1 enemy, one +/- dungeon line that hits both sides.
Re-run after editing the tables below:  python Scripts/build-minimal-set.py
"""
import json, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GD = os.path.join(ROOT, "GameData")
OUT = os.path.join(GD, "CardSets", "minimal-2026-12-07")
SET_ID = "minimal-2026-12-07"

# ---------------------------------------------------------------- cards
# How each status works, said once on the card that first gives it (numbers from bal-v99b combat.status* knobs,
# Stores.DefaultStatusTurns 3, combat.dotDamagePerLevel 0.1).
REMINDER = {
    "rattle": "Rattle: -1 to the foe's next attack roll per stack (up to 5); it wears off after that roll.",
    "temphp": "Temp HP: takes damage before your HP. Lasts the whole fight.",
    "bleed": "Bleed: each time the foe acts, it takes damage equal to its Bleed (+10% per foe level), then Bleed drops by 1.",
    "focus": "Focus: +15% damage per stack (up to 3). Lasts 3 of your actions.",
}
# Cash pays combat.verbStatusCashPercentPerUnit (8) x rate/100 per stack and spends every stack, past the cap too.
CASH_RATE = 300
CASH_PER_STACK = 8 * CASH_RATE // 100

# (name, tree tier, damage, speed, hits, rules, description, role)
# tree tier: None = the weapon's starter (L1), 0 = free root, 1 / 2 / 3 = tree tiers. A hero earns 1 class point per
# level-up (none at L1), so the root and tier 1 open at L2, tier 2 at L5, tier 3 at L10.
# Every class runs the same five steps on its own status:
#   starter (plain hit) -> apply -> scale (+% per stack) -> sequence (position hook) -> cash (spend the stacks)
# Each class has its own tempo: Barbarian slow and heavy, Warrior even, Rogue fast and many hits, Wizard cheap setup
# then the slowest, biggest cash.
CLASSES = {
    "Barbarian": ("mace", "rattle", "STR", "Bronze Skin", [
        ("BRUTE SWING", None, "170%", "1.50", 1, "", "A plain hit.", "starter"),
        ("CRUSH", 0, "120%", "1.30", 1, "-> APPLY rattle 1; IF SLOTSLEFT=0 -> APPLY rattle 2",
         "Rattle 1. Close: Rattle 3 instead.", "apply"),
        ("BRUISER", 1, "140%", "1.50", 1, "-> SWING DAMAGE 12% PER TARGET rattle",
         "+12% damage per Rattle on the foe.", "scale"),
        ("QUAKE", 2, "60%", "0.80", 1, "-> APPLY rattle 1 PER STEP",
         "Rattle 1 per combo step (step 3: Rattle 3).", "sequence"),
        ("HEADSMAN", 3, "220%", "1.90", 1, f"-> CASH rattle {CASH_RATE}",
         f"Cash the foe's Rattle at {CASH_RATE}%: +{CASH_PER_STACK}% damage per stack, then the Rattle is spent.", "cash"),
    ]),
    # Temp HP is plain hit points; sized from max HP (PER MAXHP 20 = 5%) so it means the same at every level.
    "Warrior": ("sword", "temphp", "AGI", "Iron Discipline", [
        ("LONG CUT", None, "140%", "1.20", 1, "", "A plain hit.", "starter"),
        ("STRIKE", 0, "100%", "1.00", 1, "-> ADD temphp 1 PER MAXHP 20",
         "Temp HP equal to 5% of your max HP (1 per 20 max HP).", "apply"),
        ("RIPOSTE", 1, "120%", "1.10", 1, "IF temphp>0 -> SWING DAMAGE 30%",
         "With Temp HP above 0: +30% damage.", "scale"),
        ("VANGUARD", 2, "80%", "0.90", 1, "-> ADD temphp 1 PER MAXHP 20; IF SLOT=1 -> ADD temphp 1 PER MAXHP 10",
         "Temp HP equal to 5% of your max HP. Lead: 15% instead.", "sequence"),
        ("SHIELD SLAM", 3, "160%", "1.40", 1, "-> DAMAGE 1 PER SELF temphp THEN SPEND temphp all",
         "Deal 1 extra damage per Temp HP you have, then lose all your Temp HP.", "cash"),
    ]),
    "Rogue": ("dagger", "bleed", "TEC", "Shadowcraft", [
        ("GUT STAB", None, "110%", "0.80", 1, "", "A plain hit.", "starter"),
        ("NICK", 0, "35%", "0.60", 2, "-> APPLY bleed 1", "Bleed 1.", "apply"),
        ("FAN OF KNIVES", 1, "25%", "1.00", 4, "-> SWING DAMAGE 12% PER TARGET bleed",
         "+12% damage per Bleed on the foe.", "scale"),
        ("FLURRY", 2, "60%", "0.70", 1, "-> APPLY bleed 1 PER HITSTREAK",
         "Bleed 1 per hit in your streak (streak 4: Bleed 4).", "sequence"),
        ("HEMORRHAGE", 3, "140%", "1.20", 1, f"-> CASH bleed {CASH_RATE}",
         f"Cash the foe's Bleed at {CASH_RATE}%: +{CASH_PER_STACK}% damage per stack, then the Bleed is spent.", "cash"),
    ]),
    "Wizard": ("wand", "focus", "INT", "Arcane Weave", [
        ("ARCANE BLAST", None, "150%", "1.30", 1, "", "A plain hit.", "starter"),
        ("SPARK", 0, "50%", "0.60", 1, "-> ADD focus 1", "Focus 1.", "apply"),
        ("CLARITY", 1, "120%", "1.20", 1, "-> SWING DAMAGE 12% PER SELF focus",
         "+12% damage per Focus.", "scale"),
        ("LENS", 2, "40%", "0.70", 1, "-> ADD focus 1 PER SELF SLOT",
         "Focus 1 per strip slot (slot 3: Focus 3).", "sequence"),
        ("EPIPHANY", 3, "240%", "2.00", 1, f"-> CASH focus {CASH_RATE}",
         f"Cash your Focus at {CASH_RATE}%: +{CASH_PER_STACK}% damage per stack (every stack counts, past 3 too), then the Focus is spent.", "cash"),
    ]),
}

# Class tree: Core trunk only. Tier n opens at TIER_GATES[n] class points (one per level-up in the class); a tier also
# needs any skill on the tier below. Each tier gives the class card above plus a primary-stat node.
TIER_GATES = [0, 1, 4, 9]
STAT_PER_RANK = {1: 2, 2: 3, 3: 4}
STAT_RANKS = 5

# ---------------------------------------------------------------- enemies and dungeons
# One enemy per dungeon; each borrows one hero status so the matchup reads in hero words.
# (dungeon name, theme, enemy name, enemy actions, dungeon +/- (description, heroRules, enemyRules))
ENEMY_CARDS = [
    # name, damage, speed, hits, rules, description (status cards carry the same reminder, seen from the enemy)
    ("CLAW", "90%", "0.80", 1, "", "A plain hit."),
    ("REND", "60%", "0.70", 1, "-> APPLY bleed 1",
     "Bleed 1. Bleed: each time you act, you take damage equal to your Bleed, then it drops by 1."),
    ("SHIELD UP", "50%", "1.00", 1, "-> ADD temphp 1 PER MAXHP 10",
     "Temp HP equal to 10% of its max HP (1 per 10 max HP). Temp HP: takes damage before its HP."),
    ("SHIELD BASH", "120%", "1.30", 1, "IF temphp>0 -> SWING DAMAGE 30%", "With Temp HP above 0: +30% damage."),
    ("MAUL", "150%", "1.60", 1, "", "A plain hit."),
    ("ROAR", "60%", "1.00", 1, "-> APPLY rattle 2",
     "Rattle 2. Rattle: -1 to your next attack roll per stack; it wears off after that roll."),
]

DUNGEONS = [
    {
        "name": "Haunted Crypt", "theme": "Crypt", "enemy": "Ghoul", "rest": "Quiet Ossuary", "actions": ["CLAW", "REND"],
        "boon": ("Feast", "Kills heal 10% max HP.", "ONKILL -> HEAL 10%"),
        "bane": ("Open Wounds", "Every crit also Bleeds 1.", "ONCRITICAL -> APPLY bleed 1"),
    },
    {
        "name": "Fire Temple", "theme": "Fire Temple", "enemy": "Temple Knight", "rest": "Cooling Alcove", "actions": ["SHIELD UP", "SHIELD BASH"],
        "boon": ("Tempered", "Fights start with Temp HP equal to 10% max HP.", "ONFIGHTSTART -> ADD temphp 1 PER MAXHP 10"),
        "bane": ("Searing Floor", "Every miss costs 3% max HP.", "ONMISS -> PAY 3%"),
    },
    {
        "name": "The Den", "theme": "Den", "enemy": "Cursed Bear", "rest": "Empty Burrow", "actions": ["MAUL", "ROAR"],
        "boon": ("Cornered", "Below half HP: +25% damage.", "WHILE IF HP<50 -> DAMAGE 25%"),
        "bane": ("Thunder", "Every 3rd turn: Rattle 1.", "ONTURN EVERY 3 -> APPLY rattle 1"),
    },
]


# ---------------------------------------------------------------- loot trim
# Only the four class statuses may appear on gear. Base modifiers are rewritten onto the item's class status;
# mod families and templates naming any other status (or a retired mechanic) are dropped.
CLASS_STATUS = {"barbarian": "rattle", "warrior": "temphp", "rogue": "bleed", "wizard": "focus"}
SELF_STORES = {"temphp", "focus"}
KEEP = set(CLASS_STATUS.values())
OFF = ["acid", "brittle", "burn", "expose", "mark", "poison", "stagger", "harden", "slow", "stun", "weaken", "fortify", "haste",
       "ward", "resist", "loaded", "regen", "reflect", "pierce", "silence", "confusion", "absorb", "freeze", "chill"]
OFF_RX = re.compile(r"(?<![A-Za-z])(" + "|".join(OFF) + r")(?![A-Za-z])", re.I)
STATUS_RX = re.compile(r"(?<![A-Za-z])(" + "|".join(OFF + sorted(KEEP)) + r")(?![A-Za-z])", re.I)


def class_modifier(text, cls):
    """The base's one line, on its class status, fired on a landed hit (no material trigger). The old line's shape
    picks one of three: every k hits / from combo step 2 / snowball once the stacks reach 3."""
    st = CLASS_STATUS.get(cls)
    if not st:
        return ""
    verb = "ADD" if st in SELF_STORES else "APPLY"
    cond = st if st in SELF_STORES else f"TARGET {st}"
    m = re.search(r"EVERY (\d+)", text or "")
    if st == "temphp":  # hit points: 2% of max HP every k hits, whatever the old shape
        return f"ONCONNECT EVERY {m.group(1) if m else '2'} -> ADD temphp 1 PER MAXHP 50"
    k = m.group(1) if m else "2"
    if "STEP>=" in (text or ""):
        return f"ONCONNECT IF STEP>=2 -> {verb} {st} 1"
    if re.search(r"IF [A-Z ]*\w+>=\d", text or "") and "EVERY" not in (text or ""):
        return f"ONCONNECT IF {cond}>=3 -> {verb} {st} 1"
    return f"ONCONNECT EVERY {k} -> {verb} {st} 1"


# Gear lines kept: stats, the roll bonuses (hit / combo / crit), speed, damage, armor, HP and extra strip slots.
GEAR_STATS = {"STR", "AGI", "TEC", "INT", "Health", "Armor"}
GEAR_MODS = {"DAMAGE", "HIT", "CRIT", "COMBO", "SPEED"}


def trim_loot(dump):
    L = lambda f: json.load(open(f, encoding="utf-8-sig"))
    gu = os.path.join(GD, "CardSets", "groundup-2026-11-29")
    changed = 0
    for fn in ("Weapons.json", "Armor.json"):
        rows = L(os.path.join(GD, fn))
        for r in rows:
            new = class_modifier(r.get("modifier", ""), (r.get("class") or "").lower())
            if new != r.get("modifier", ""):
                r["modifier"] = new
                changed += 1
        dump(fn, rows)
    # Templates: base + ground-up, minus any naming an off status.
    mods = L(os.path.join(GD, "Modifications.json")) + L(os.path.join(gu, "Modifications.json"))
    kept_mods = [m for m in mods if not OFF_RX.search(json.dumps(m))]
    dump("Modifications.json", kept_mods)
    builds = L(os.path.join(GD, "MaterialBuilds.json"))
    for b_ in builds:
        b_["convertAction"] = ""
    dump("MaterialBuilds.json", builds)
    names = {m.get("Name") for m in kept_mods}
    stat_rows = {b.get("Name"): b for b in L(os.path.join(GD, "StatBonuses.json"))}
    fams = L(os.path.join(GD, "ItemMods.json"))
    seen = {f["family"] for f in fams["families"]}
    fams["families"] += [f for f in L(os.path.join(gu, "ItemMods.json"))["families"] if f["family"] not in seen]
    mods_by = {m.get("Name"): m for m in kept_mods}
    by_name = {f["family"]: f for f in fams["families"]}

    def plain_gear(f):
        kind = f.get("kind")
        if kind == "slots":
            return True
        if kind == "stat":
            return f.get("statType") in GEAR_STATS
        if kind == "mod" and f.get("pool") == "stat":
            return (mods_by.get(f.get("template")) or {}).get("Effect") in GEAR_MODS
        if kind == "hybrid":  # two kept lines in one
            parts = f.get("parts") or f.get("families") or []
            return bool(parts) and all(p in by_name and plain_gear(by_name[p]) for p in parts) if parts else                 not re.search(r"magic|amplif|flurry|multi", json.dumps(f), re.I)
        return False

    kept = [f for f in fams["families"] if plain_gear(f)]
    dropped = len(fams["families"]) - len(kept)
    fams["families"] = kept
    fams["_doc"] = "Minimal set: stat lines only (attributes, HP, armor, hit, combo, crit, speed, damage, extra slots). " + fams.get("_doc", "")
    dump("ItemMods.json", fams)
    return changed, len(kept), dropped, len(mods) - len(kept_mods)


def card(name, dmg, spd, hits, rules, desc, tags, block="100"):
    row = {"action": name, "description": desc, "rarity": "COMMON", "tier": 1, "numberOfHits": str(hits),
           "damage": dmg, "speed": spd, "block": block, "tags": tags}
    if rules:
        row["rules"] = rules
    return row


def main():
    os.makedirs(OUT, exist_ok=True)
    actions, trees, skill_order = [], [], {}
    for cls, (weapon, status, stat, title, rows) in CLASSES.items():
        nodes, order = [], []
        pre = {"Barbarian": "b", "Warrior": "w", "Rogue": "r", "Wizard": "z"}[cls]  # node id prefix, unique per class
        for name, tier, dmg, spd, hits, rules, desc, role in rows:
            tags = ["common"] + (["startingweapon"] if role == "starter" else []) + [weapon, "class", cls.lower(),
                    "payoff" if role in ("starter", "scale", "cash") else "setup", role]
            if role == "apply":
                desc = f"{desc} {REMINDER[status]}"
            actions.append(card(name, dmg, spd, hits, rules, desc, ", ".join(tags)))
            if tier is None:
                continue
            nid = f"{pre}-{role}"
            nodes.append({"id": nid, "name": name.title(), "branch": "Core", "tier": tier, "type": "Action",
                          "cost": 0 if tier == 0 else 1, "maxRank": 1, "requires": [],
                          "effect": f"ACTION: {name}: {desc}", "payoff": "A new card for the strip.",
                          "unlockActionName": name, "customEffectId": None, "power": 1.0, "sharedWith": []})
            if tier == 0:
                continue
            per = STAT_PER_RANK[tier]
            sid = f"{pre}-{stat.lower()}{tier}"
            nodes.append({"id": sid, "name": f"{stat} {'I' * tier}", "branch": "Core", "tier": tier, "type": "Rule",
                          "cost": 1, "maxRank": STAT_RANKS, "requires": [],
                          "effect": f"+{per} {stat} per rank.", "payoff": f"+{per} {stat} per rank.",
                          "customEffectId": "rule", "power": 1.0, "sharedWith": [], "crossWire": f"WHILE -> {stat} {per}"})
            order += [nid] + [sid] * STAT_RANKS
        trees.append({"classKey": cls, "title": title, "weapon": weapon.title(), "stat": stat,
                      "identity": f"{REMINDER[status].split(':')[0]}: apply it, scale on it, then cash it.", "nodes": nodes})
        # Bot: take each card as soon as its tier opens (points = level - 1; tiers open at 1 / 4 / 9 points).
        ids = {r: f"{pre}-{r}" for r in ("scale", "sequence", "cash")}
        st = [f"{pre}-{stat.lower()}{t}" for t in (1, 2, 3)]
        # 3 points spent before the sequence card and 8 before the cash card: each lands on the level its tier opens.
        skill_order[cls] = ([ids["scale"]] + [st[0]] * 2 + [ids["sequence"]] + [st[0]] * 2 + [st[1]] * 2 + [ids["cash"]]
                            + [st[0]] + [st[1]] * 3 + [st[2]] * STAT_RANKS)
    names = {a["action"] for a in actions}
    for name, dmg, spd, hits, rules, desc in ENEMY_CARDS:
        actions.append(card(name, dmg, spd, hits, rules, desc, "enemy"))
    names = {a["action"] for a in actions}

    def dump(fn, obj):
        with open(os.path.join(OUT, fn), "w", encoding="utf-8") as f:
            json.dump(obj, f, indent=2, ensure_ascii=False)
            f.write("\n")

    dump("Actions.json", actions)
    dump("SkillTrees.json", {"tierPointGates": TIER_GATES, "trees": trees})
    priority = {cls: [r[0] for r in rows if r[7] != "starter"] + [rows[0][0]] for cls, (_, _, _, _, rows) in CLASSES.items()}
    dump("rules-bot.json", {"description": "Minimal set bot lists (Scripts/build-minimal-set.py): tree order, card priority.",
                            "sources": 0, "skillOrder": skill_order, "actionPriority": priority, "actionOrder": {}})
    stale = os.path.join(OUT, "ClassActions.json")
    if os.path.exists(stale):
        os.remove(stale)

    # Every retired card name resolves to its class's starter (else the plain enemy hit), so saves, gear and kits load.
    starters = {cls: rows[0][0] for cls, (_, _, _, _, rows) in CLASSES.items()}
    weapon_of = {w: cls for cls, (w, _, _, _, _) in CLASSES.items()}
    aliases = {}
    for src in [os.path.join(GD, "Actions.json"), os.path.join(GD, "CardSets", "groundup-2026-11-29", "Actions.json")]:
        for row in json.load(open(src, encoding="utf-8-sig")):
            n = (row.get("action") or row.get("name") or "").strip()
            if not n or n in names:
                continue
            tags = (row.get("tags") or "")
            tags = tags if isinstance(tags, str) else ",".join(tags)
            tags = [t.strip().lower() for t in tags.split(",")]
            target = "CLAW"
            for cls in CLASSES:
                if cls.lower() in tags:
                    target = starters[cls]
            for w, cls in weapon_of.items():
                if w in tags:
                    target = starters[cls]
            aliases.setdefault(n, target)
    dump("ActionAliases.json", dict(sorted(aliases.items())))

    # Dungeons: one enemy each, all open at every level (enemies scale to the hero).
    dump("Dungeons.json", [{"name": d["name"], "theme": d["theme"], "minLevel": 1, "maxLevel": 20,
                            "possibleEnemies": [d["enemy"]]} for d in DUNGEONS])

    # Enemies: the three base rows, actions swapped for the set's enemy cards (no signature kit, never Rare).
    base = {e["name"]: e for e in json.load(open(os.path.join(GD, "Enemies.json"), encoding="utf-8-sig"))}
    enemies = []
    for d in DUNGEONS:
        e = dict(base[d["enemy"]])
        e["actions"] = d["actions"]
        e["location"] = d["name"]
        e["rarity"] = "common"
        e.pop("kit", None)
        enemies.append(e)

    # One region, no level band: the select screen offers the 3 dungeons around the hero's level.
    dump("Regions.json", [{"id": "forest", "displayName": "The Three Doors", "theme": "Forest",
                           "description": "Three dungeons, one foe each. Pick the matchup.",
                           "minLevel": 0, "maxLevel": 0, "mapX": 50, "mapY": 50,
                           "linkedDungeonThemes": [d["theme"] for d in DUNGEONS]}])

    # Rooms: the base rooms of each theme, hazards and terrain stripped, the dungeon's one enemy; plus one quiet room.
    rooms = []
    base_rooms = json.load(open(os.path.join(GD, "Rooms.json"), encoding="utf-8-sig"))
    for d in DUNGEONS:
        mine = [r for r in base_rooms if r.get("biome") == d["theme"]][:2]
        for r in mine:
            rooms.append({"region": "Forest", "biome": d["theme"], "location": r["location"], "description": r["description"],
                          "actions": [], "enemies": [{"name": d["enemy"], "weight": 1.0}], "tags": []})
        rooms.append({"region": "Forest", "biome": d["theme"], "location": d["rest"], "description": "A quiet corner to catch your breath.",
                      "isHostile": False, "actions": [], "enemies": [], "tags": []})
    dump("Rooms.json", rooms)

    # No spawn prefixes, no boss prefix, no rolled room affixes or terrain.
    dump("EnemyPrefixes.json", {"description": "Minimal set: no prefixes.", "roomRoll": {"chance": 0, "chancePerLevel": 0, "maxChance": 0},
                                "bossPrefix": "", "prefixes": []})
    dump("RoomAffixes.json", {"description": "Minimal set: no room affixes or terrain.", "rollChance": 0, "maxEnemies": 3,
                              "elementStatus": {}, "terrain": [], "affixes": []})

    replaced = ["Dungeons.json", "Enemies.json", "EnemyAffixes.json", "EnemyPrefixes.json", "RoomAffixes.json",
                "Regions.json", "Rooms.json", "Weapons.json", "Armor.json", "Modifications.json", "ItemMods.json", "MaterialBuilds.json"]
    loot = trim_loot(dump)
    dump("set.json", {"_doc": "Minimal mode (Documentation/MINIMAL_2026-12-07.md). replaces: base GameData files this set swaps out "
                               "whole (CardSet.Replacement). featuresOff: AffixFeatures keys. hazards / roomSearch / gearActions: off.",
                      "replaces": replaced,
                      "featuresOff": ["region", "dungeon", "prefix", "room", "terrain", "wander", "demon", "kits"],
                      "hazards": False, "roomSearch": False, "gearActions": False})
    dump("Enemies.json", enemies)

    # Dungeon identity lines: a boon and a bane, each carried by the hero AND the enemies.
    def both(rule_pair):
        return rule_pair[2]
    dump("EnemyAffixes.json", {
        "_doc": "Minimal set: each dungeon's boon and bane apply to both sides (heroRules + enemyRules). Replaces the base file.",
        "wander": {"roomChance": 0, "enemyChance": 0},
        "regionFamilies": [],
        "dungeons": [{
            "theme": d["theme"], "region": "", "material": "", "signature": [], "demon": "",
            "boon": d["boon"][0] + ": " + d["boon"][1], "bane": d["bane"][0] + ": " + d["bane"][1],
            "affix": None,
            "heroRules": f"{both(d['boon'])}; {both(d['bane'])}",
            "enemyRules": f"{both(d['boon'])}; {both(d['bane'])}",
        } for d in DUNGEONS],
        "demon": {"regionRankBonus": 0, "maxActions": 2, "phaseAtHealth": 0, "phaseRegionMultiplier": 1.0},
    })
    print(f"loot: {loot[0]} base modifiers rewritten, {loot[1]} mod families kept ({loot[2]} dropped), {loot[3]} templates dropped")
    print(f"wrote {OUT}: {len(actions)} cards, {sum(len(t['nodes']) for t in trees)} tree nodes, {len(aliases)} aliases, {len(DUNGEONS)} dungeons")


if __name__ == "__main__":
    main()
