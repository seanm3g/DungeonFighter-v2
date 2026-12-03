#!/usr/bin/env python3
"""
Writes GameData/CardSets/groundup-2026-11-29/ from the ground-up drafts (Documentation/groundup/*.json,
Documentation/GROUND_UP_CONTENT_2026-11-29.md):

  Actions.json        the class, hybrid and general cards (+ the enemy-only cards the redesign set keeps)
  ActionAliases.json  every card name in GameData/Actions.json and the redesign set -> a ground-up card
  SkillTrees.json     four class trees (29 nodes each) and six hybrid trees (root + attribute kept, 7 rule nodes)
  Modifications.json  the gear lines' templates (material lines on ONMATERIAL, general rolled lines)
  ItemMods.json       their families (material lines carry a `materials` filter)

The game loads the set with DF_CARD_SET=groundup-2026-11-29 (or GeneralSettings "cardSet").
Enemy counters and room / dungeon lines are not written here (their data is not part of a card set yet).

Usage: python Scripts/build-groundup-set.py
"""
import json
import os
import re
import importlib.util

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SET_ID = "groundup-2026-11-29"
GD = os.path.join(ROOT, "GameData")
DRAFT = os.path.join(ROOT, "Documentation", "groundup")

CLASSES = {"barbarian": ("mace", "b"), "warrior": ("sword", "w"), "rogue": ("dagger", "r"), "wizard": ("wand", "z")}
PLAIN = {"barbarian": ("BRUTE SWING", "160%", "1.40"), "warrior": ("LONG CUT", "150%", "1.30"),
         "rogue": ("GUT STAB", "150%", "1.20"), "wizard": ("ARCANE BLAST", "150%", "1.30")}
GENERAL_PLAIN = [("HEAVY BLOW", "170%", "1.50", 1, "180"), ("QUICK JAB", "60%", "0.40", 1, "100"),
                 ("DOUBLE STRIKE", "60%", "0.90", 2, "100"), ("GUARDED SWING", "110%", "1.00", 1, "200")]
ARCH_MATERIAL = {"wrath": "Bone", "executioner": "Iron", "victor": "Steel", "cadence": "Bronze", "bulwark": "Gold",
                 "flow": "Mithril", "precision": "Glass", "shade": "Shadow", "bounty": "Obsidian", "weave": "Willow",
                 "lens": "Silver", "sigil": "Crystal"}
CLASS_ARCHS = {"barbarian": ["wrath", "executioner", "victor"], "warrior": ["cadence", "bulwark", "flow"],
               "rogue": ["precision", "shade", "bounty"], "wizard": ["weave", "lens", "sigil"]}
HYBRIDS = {"warbrute": ("Warbrute", "barbarian", "warrior", "wb"), "ravager": ("Ravager", "barbarian", "rogue", "rv"),
           "ragecaller": ("Ragecaller", "barbarian", "wizard", "rc"), "duelist": ("Duelist", "warrior", "rogue", "du"),
           "spellblade": ("Spellblade", "warrior", "wizard", "sb"), "hexblade": ("Hexblade", "rogue", "wizard", "hx")}
NEUTRAL_MAT = {"stone": "Stone", "unknown": "Unknown", "strange": "Strange", "celestial": "Celestial", "wood": "Wood", "cloth": "Cloth"}
TIER_WORDS = ["Etched", "Bound", "Forged", "Runed", "Wrought"]
TIER_LEVEL = [1, 8, 20, 40, 60]
RARITY_LEVEL = {"Common": 1, "Uncommon": 10, "Rare": 25, "Epic": 40, "Legendary": 50}


def load(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def card_tier(t):
    return {"Core": 1, "Common": 1, "Uncommon": 2}.get(t, 3)


def body_of(body):
    """'70% / 0.7', '2 hits x 50% / 0.7', '100% / 1.0, high block' -> damage, speed, hits, block."""
    hits = 1
    m = re.match(r"\s*(\d+)\s*hits?\s*x\s*(.+)", body)
    if m:
        hits, body = int(m.group(1)), m.group(2)
    dmg, rest = [s.strip() for s in body.split("/", 1)]
    speed = rest.split(",")[0].strip()
    block = "200" if "very high block" in rest else "180" if "high block" in rest else "100"
    return dmg, f"{float(speed):.2f}", str(hits), block


def role_tags(role):
    r = role.replace("starter ", "")
    return {"engine": ["setup", "engine"], "sequence": ["sequence"], "payoff": ["payoff"], "setup": ["setup"]}.get(r, [r])


def card_row(c, tags):
    dmg, speed, hits, block = body_of(c["body"])
    t = card_tier(c.get("tier", "Common"))
    r = {"action": c["name"], "description": c["effect"] + ".", "tier": t, "rarity": "COMMON" if t == 1 else "",
         "numberOfHits": hits, "damage": dmg, "speed": speed, "block": block, "tags": ", ".join(tags), "rules": c["line"]}
    return {k: v for k, v in r.items() if v != ""}


def plain_row(name, dmg, speed, hits, block, tags, desc="A plain hit."):
    return {"action": name, "description": desc, "tier": 1, "rarity": "COMMON", "numberOfHits": str(hits), "damage": dmg,
            "speed": speed, "block": block, "tags": ", ".join(tags)}


def build_cards():
    cards = []
    for cls, (weapon, _) in CLASSES.items():
        d = load(os.path.join(DRAFT, f"{cls}.json"))
        cs = [e for e in d if e["category"] == "card"]
        # The plain hit is the only starting card and so the strip's required card (WeaponCards: "startingweapon");
        # the class starter (CRUSH, STRIKE, STAB, BOLT) is the first card the hero finds ("firstcard") (user 2026-11-30).
        name, dmg, speed = PLAIN[cls]
        cards.append(plain_row(name, dmg, speed, 1, "100", ["startingweapon", weapon, "class", cls, "payoff"]))
        for i, c in enumerate(cs):
            if i == 0:  # the class starter: the first card found
                tags = ["class", cls, weapon, "firstcard", "payoff"]
            else:
                tags = ["class", cls, weapon] + role_tags(c["role"]) + [c["archetype"]]
            cards.append(card_row(c, tags))
    for e in load(os.path.join(DRAFT, "hybrids.json")):
        if e["category"] == "card":
            title, a, b, _ = HYBRIDS[e["archetype"]]
            cards.append(card_row(e, ["hybrid", e["archetype"], a, b] + role_tags(e["role"])))
    for e in load(os.path.join(DRAFT, "general.json")):
        if e["category"] == "card":
            cards.append(card_row(e, role_tags(e["role"]) + [e["archetype"]]))
    for name, dmg, speed, hits, block in GENERAL_PLAIN:
        cards.append(plain_row(name, dmg, speed, hits, block, ["payoff", "plain"]))
    return cards


# ------------------------------------------------------------------ aliases

def nearest(old, names):
    tags = {t.strip().lower() for t in (old.get("tags") or "").split(",")}
    rules = (old.get("rules") or "").upper()
    for hyb, card in (("warbrute", "IRONHIDE"), ("ravager", "RIP"), ("ragecaller", "SCREAM"), ("duelist", "FEINT"),
                      ("spellblade", "WARD ECHO"), ("hexblade", "HEX")):
        if hyb in tags:
            return card
    checks = [
        ("CASH FULLEST", "CASH IN"), ("CASH ", "CASH IN"), ("DETONATE", "BURST"), ("RELEASE", "CODA"),
        ("STRIP_LOOP", "SWITCHBACK"), ("STRIP_JUMP", "SWITCHBACK"), ("STRIP_SKIP", "SWITCHBACK"),
        ("STRIP_REPEAT", "ENCORE"), ("STRIP_STOP", "SLAM DOWN"), ("RETRIGGER_NEXT", "ECHO STEP"),
        ("RETRIGGER_OPENER", "ENCORE"), ("RETRIGGER_FINISHER", "RALLY"), ("RETRIGGER_SLOT", "WARD ECHO"),
        ("NEXTROLL", "LOADED DICE"), ("CRITFACE", "TAKING AIM"), ("STAGGER", "SUNDERING BLOW"), ("BLEED", "STAB"),
        ("BURN", "BOLT"), ("POISON", "ENVENOM"), ("HARDEN", "STRIKE"), ("FORTIFY", "GUARD UP"), ("EXPOSE", "SUNDER"),
        ("BRITTLE", "STARE DOWN"), ("FOCUS", "SPARK"), ("RATTLE", "SHOVE"), ("SLOW", "HAMSTRING"),
        ("HASTE", "QUICKSTEP"), ("HEAL", "SECOND WIND"), ("AMP", "PRELUDE"), ("COMBO", "STEADY HANDS"),
        ("HIT ", "STEADY HANDS"), ("WEAPONDAMAGE", "WHETSTONE"), ("DAMAGE", "OPENING GAMBIT"),
    ]
    for needle, card in checks:
        if needle in rules and card in names:
            return card
    for cls, card in (("barbarian", "CRUSH"), ("mace", "CRUSH"), ("warrior", "STRIKE"), ("sword", "STRIKE"),
                      ("rogue", "STAB"), ("dagger", "STAB"), ("wizard", "BOLT"), ("wand", "BOLT")):
        if cls in tags:
            return card
    return "HEAVY BLOW"


FIXED = {"SLAM": "CRUSH", "WIND UP": "WIND UP", "BLUDGEON": "SUNDERING BLOW", "SLASH": "STRIKE", "CUT": "STAB",
         "MAGIC MISSILE": "BOLT", "MAGIC MISSLE": "BOLT", "ECHO SPELL": "ECHO", "BARBARIAN RAGE": "BLOOD OATH",
         "WARCRY": "SHOVE", "ANVIL": "SUNDERING BLOW", "TOPPLE": "HEADSMAN", "BLOOD PRICE": "BLOOD OATH",
         "PARRY": "GUARD UP", "WARP": "SWITCHBACK", "CONVERT": "CASH IN", "JAB": "QUICK JAB", "TAUNT": "BRACE",
         "MIGHT": "BRUTE SWING", "EXTRA EFFORT": "BRUTE SWING", "MIGHTY SWING": "BRUTE SWING", "CHALLENGE": "GUARD UP",
         "MEASURED CUT": "LONG CUT", "REACTION TRAINING": "GUARD UP", "MISDIRECT": "FEINT JAB", "REWRITE FATE": "FORESIGHT"}


def build_aliases(cards, enemy_names):
    names = {c["action"].upper() for c in cards} | enemy_names
    pool = load(os.path.join(GD, "Actions.json"))
    red = os.path.join(GD, "CardSets", "redesign-2026-11-27", "Actions.json")
    if os.path.exists(red):
        pool += load(red)
    aliases = {}
    for o in pool:
        n = o.get("action", "")
        if not n or n.upper() in names:
            continue
        target = FIXED.get(n.upper()) or nearest(o, names)
        aliases[n] = target
    for k, v in FIXED.items():
        if k.upper() not in names:
            aliases.setdefault(k, v)
    bad = {k: v for k, v in aliases.items() if v.upper() not in names}
    assert not bad, bad
    return dict(sorted(aliases.items()))


# ------------------------------------------------------------------ trees

def tier_of(where):
    m = re.search(r"\bt(\d+)", where)
    return int(m.group(1)) if m else 0


def rank_of(where):
    m = re.search(r"rank (\d+)", where)
    return int(m.group(1)) if m else 1


def class_tree(cls, header):
    weapon, p = CLASSES[cls]
    d = load(os.path.join(DRAFT, f"{cls}.json"))
    nodes = []
    cards = [e for e in d if e["category"] == "card"]
    # Action nodes: the glue card at t1, one heartbeat card per archetype at t3 / t5 / t7 (the starting kit).
    glue = cards[1]
    beats = [next(c for c in cards if c["archetype"] == a) for a in CLASS_ARCHS[cls]]
    for t, c in [(1, glue)] + list(zip((3, 5, 7), beats)):
        nodes.append({"id": f"{p}-act-{re.sub('[^a-z]', '', c['name'].lower())}", "name": c["name"].title(), "branch": "Core",
                      "tier": t, "type": "Action", "cost": 1, "maxRank": 1, "requires": [],
                      "effect": f"ACTION: {c['name']}: {c['effect']}.", "payoff": "A new card for the strip.",
                      "unlockActionName": c["name"], "customEffectId": None, "power": 1.0, "sharedWith": []})
    rules = [e for e in d if e["category"] == "node"]
    by_arch = {}
    for e in rules:
        by_arch.setdefault(e["archetype"], []).append(e)
    for arch, group in by_arch.items():
        branch = "Core" if arch == "core" else "Rite" if arch == "rite" else ARCH_MATERIAL[arch]
        band2 = [e for e in group if "band 2" in e.get("tierBand", "")]
        rite = [e for e in group if arch == "rite" and "one of three" in e.get("tierBand", "")]
        for e in group:
            where = e.get("tierBand", "")
            t = 19 if "capstone" in where else 17 if "band 3" in where else 15 if "band 2" in where else \
                11 if "band 1" in where else 13 if (arch == "rite" and "one of three" in where) else tier_of(where)
            cost = {0: 1}.get(t, 1 if t <= 10 else 2 if t <= 13 else 3 if t <= 17 else 5)
            excl = [o["id"] for o in (band2 if e in band2 else rite if e in rite else []) if o["id"] != e["id"]]
            n = {"id": e["id"], "name": e["name"], "branch": branch, "tier": t, "type": "Rule", "cost": cost,
                 "maxRank": rank_of(where), "requires": [], "effect": e["effect"] + ".", "payoff": e["effect"] + ".",
                 "customEffectId": "rule", "power": 1.0, "sharedWith": [], "crossWire": e["line"]}
            if excl:
                n["excludes"] = excl
            nodes.append(n)
    tree = dict(header)
    tree["nodes"] = sorted(nodes, key=lambda n: (n["tier"], n["branch"], n["id"]))
    return tree


def hybrid_tree(key, old_tree):
    title, a, b, p = HYBRIDS[key]
    d = [e for e in load(os.path.join(DRAFT, "hybrids.json")) if e["archetype"] == key and e["category"] == "node"]
    keep = [n for n in old_tree["nodes"] if n.get("branch") in ("Core", "Attribute")][:2]  # root + the hybrid attribute
    root = keep[0]["id"]
    nodes = list(keep)
    t2 = [e for e in d if "either-or" in e.get("tierBand", "")]
    for e in d:
        where = e["tierBand"]
        t = 0 if where.startswith("t0") else 1 if where.startswith("t1") else 2 if where.startswith("t2") else \
            3 if where.startswith("t3") else 4
        n = {"id": e["id"], "name": e["name"], "branch": "Core", "tier": t, "type": "Rule", "cost": 1 if t < 2 else 2,
             "maxRank": rank_of(where), "requires": [root] if t == 0 else [d[0]["id"]], "effect": e["effect"] + ".",
             "payoff": e["effect"] + ".", "customEffectId": "rule", "power": 1.0, "sharedWith": [], "crossWire": e["line"]}
        if e in t2:
            n["excludes"] = [o["id"] for o in t2 if o["id"] != e["id"]]
        nodes.append(n)
    tree = {k: v for k, v in old_tree.items() if k != "nodes"}
    tree["identity"] = f"{tree.get('identity', '')} Ground-up: {[x for x in load(os.path.join(DRAFT, 'hybrids.json')) if x['archetype'] == key][0]['effect']}."
    tree["nodes"] = nodes
    return tree


IDENTITY = {"barbarian": "Pain is power: Wrath (Bone, hits taken), Executioner (Iron, foe milestones), Victor (Steel, chain ends).",
            "warrior": "Guard into tempo: Cadence (Bronze, turns), Bulwark (Gold, slows), Flow (Mithril, consecutive hits).",
            "rogue": "Crits, quick hits, kills: Precision (Glass, crits), Shade (Shadow, attacks), Bounty (Obsidian, kills).",
            "wizard": "Composition and the long strip: Weave (Willow, links), Lens (Silver, Focus), Sigil (Crystal, connects)."}


def build_trees():
    old = load(os.path.join(GD, "SkillTrees.json"))
    out = []
    for t in old["trees"]:
        key = t["classKey"].lower()
        if key in CLASSES:
            header = {k: v for k, v in t.items() if k != "nodes"}
            header["identity"] = IDENTITY[key]
            out.append(class_tree(key, header))
        elif key in HYBRIDS:
            out.append(hybrid_tree(key, t))
    return {"trees": out}


# ------------------------------------------------------------------ gear lines

def build_gear(existing_families, existing_mods):
    mods, fams = [], []

    def add(name, desc, line, pool, affix, level, tags, materials=None, suffix_kind=None, weight=3.0):
        assert name not in existing_families and name not in existing_mods, f"name clash: {name}"
        mods.append({"ItemRank": "Common", "prefixCategory": "ADJECTIVE", "Name": name, "Description": desc,
                     "Effect": "RULE", "crossWire": line, "Weight": 0.2, "DiceResult": 0, "MinValue": 1, "MaxValue": 1,
                     "RolledValue": 0})
        fam = {"family": name, "pool": pool, "affix": affix, "kind": "mod", "template": name, "weight": weight,
               "tags": tags, "integer": True, "tiers": [{"keyword": name, "min": 1, "max": 1, "level": level, "weight": 100}]}
        if materials:
            fam["materials"] = materials
        if suffix_kind:
            fam["suffixKind"] = suffix_kind
        fams.append(fam)

    for cls in CLASSES:
        for e in load(os.path.join(DRAFT, f"{cls}.json")):
            if e["category"] != "gear":
                continue
            mat = ARCH_MATERIAL[e["archetype"]]
            tier = int(re.search(r"tier (\d)", e["name"]).group(1))
            add(f"{TIER_WORDS[tier - 1]} {mat}", e["effect"] + ".", e["line"], "material", "prefix", TIER_LEVEL[tier - 1],
                ["rule", "material", cls, e["archetype"]], materials=[mat])
    for e in load(os.path.join(DRAFT, "general.json")):
        if e["category"] != "gear":
            continue
        if e["id"].startswith("nm-"):
            mat = NEUTRAL_MAT[e["archetype"]]
            tier = int(e["tier"])
            add(f"{TIER_WORDS[tier - 1]} {mat}", e["effect"] + ".", e["line"], "material", "prefix", TIER_LEVEL[tier - 1],
                ["rule", "material", e["archetype"]], materials=[mat])
        else:
            name = e["name"]
            if name in existing_families or name in existing_mods:
                name = name + " (ground-up)"
            suffix = name.startswith("of ")
            add(name, e["effect"] + ".", e["line"], "mechanic", "suffix" if suffix else "prefix",
                RARITY_LEVEL.get(e["tier"], 1), ["rule", e["archetype"]], suffix_kind="rare" if suffix else None, weight=2.0)
    return mods, fams


def build_bot(trees):
    """rules-bot.json for the set: skill order = Core by tier, then each branch band by band (first either-or pick),
    Rite first pick; card priority = starter, glue, heartbeat cards, plain card."""
    skill, prio = {}, {}
    for t in trees["trees"]:
        key = t["classKey"].lower()
        if key not in CLASSES:
            continue
        nodes = t["nodes"]
        taken, order = set(), []
        for n in sorted(nodes, key=lambda n: (n["tier"], n["branch"] != "Core", n["id"])):
            if any(x in taken for x in n.get("excludes", [])):
                continue
            taken.add(n["id"])
            order += [n["id"]] * n.get("maxRank", 1)
        cls = key.capitalize()
        skill[cls] = order
        d = load(os.path.join(DRAFT, f"{key}.json"))
        cs = [e["name"] for e in d if e["category"] == "card"]
        prio[cls] = cs[:2] + [next(e["name"] for e in d if e["category"] == "card" and e["archetype"] == a)
                              for a in CLASS_ARCHS[key]] + [PLAIN[key][0]]
    return {"description": "Ground-up set bot lists (Scripts/build-groundup-set.py): tree order, starting kit first. "
                           "Not mined; re-mine with Scripts/rules-bot-mine.py --actions-only.",
            "sources": 0, "skillOrder": skill, "actionPriority": prio, "actionOrder": {}}


COUNTER_RARITY = {"Common": (1.0, 1), "Uncommon": (0.8, 8), "Rare": (0.5, 15)}
DUNGEON_LINES = {"w-dun-longhalls": ["Labyrinth", "Pyramids", "Water Temple", "Fire Temple"],
                 "w-dun-deepdark": ["Den", "Lava Cave", "Mountains", "Mirror Pond"],
                 "w-dun-vault": ["Desert", "Spring", "Dense Brush", "Ashen Land"]}


def build_world():
    """Enemy counters as spawn prefixes, room lines as room affixes, dungeon lines on dungeon themes (all added to the
    base files by the loaders while the set is active)."""
    prefixes = []
    for f in ("barbarian", "warrior", "rogue", "wizard", "hybrids"):
        for e in load(os.path.join(DRAFT, f"{f}.json")):
            if e["category"] != "counter":
                continue
            m = re.match(r"(.+?) \((\w+)\)", e["name"])
            name, rarity = m.group(1), m.group(2)
            weight, level = COUNTER_RARITY[rarity]
            prefixes.append({"name": name, "weight": weight, "minLevel": level, "tags": ["counter", e["archetype"]],
                             "description": e["effect"] + ".", "rules": e["line"]})
    rooms, dungeons = [], []
    for e in load(os.path.join(DRAFT, "general.json")):
        if e["category"] == "room":
            name = e["name"].split(" (")[0]
            row = {"name": name, "weight": 1, "description": e["effect"] + "."}
            row["enemyRules" if e["owner"] == "room" else "heroRules"] = e["line"]
            rooms.append(row)
        elif e["category"] == "dungeon":
            for theme in DUNGEON_LINES[e["id"]]:
                dungeons.append({"theme": theme, "heroRules": e["line"]})
    return ({"_doc": "Ground-up enemy counters, added to GameData/EnemyPrefixes.json while the set is active.",
             "prefixes": prefixes},
            {"_doc": "Ground-up room lines, added to GameData/RoomAffixes.json (a same-named affix adds its rules).",
             "affixes": rooms},
            {"_doc": "Ground-up dungeon lines: heroRules joined onto the base dungeon theme.", "dungeons": dungeons})


# Numbers in a rule line that are conditions or engine words, not values the player reads off the card.
_SILENT_NUMBER = re.compile(r"(SLOTSLEFT=|SLOT=|SLOT:|AFTER |ADVANTAGE |STRIP \w+ |FOR (?:rolls|slots) (?=1\b)|DAMAGE (?=1 PER)|RAMP\b.*)\d+")


def missing_numbers(line, desc):
    """Card text style check: every value in a card's rules shows on its description (a conditional upgrade may show
    its total instead: `-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2` reads `Bleed 1. Close: Bleed 3 instead.`)."""
    shown = set(re.findall(r"\d+", desc))
    out = []
    for n in re.findall(r"\d+", _SILENT_NUMBER.sub("", line or "")):
        if n not in shown and n not in out:
            out.append(n)
    if "instead" in desc:  # upgrade totals: the added amount needn't appear by itself
        out = []
    return out


def main():
    cards = build_cards()
    names = [c["action"].upper() for c in cards]
    dupes = {n for n in names if names.count(n) > 1}
    assert not dupes, dupes
    for c in cards:
        for miss in missing_numbers(c.get("rules", ""), c["description"]):
            print(f"warning: {c['action']} description lacks {miss} from its rules (Documentation/CARD_TEXT_STYLE.md)")

    # Enemy-only cards the redesign set keeps (Swarm, Jam, Burn out and the animal swarms).
    spec = importlib.util.spec_from_file_location("bcs", os.path.join(ROOT, "Scripts", "build-card-set.py"))
    bcs = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(bcs)
    enemy = [{"action": n, "description": d, "tier": 1, "numberOfHits": "1", "damage": "60%", "speed": "0.80", "block": "0",
              "tags": "enemy", "rules": r} for n, r, d in bcs.ENEMY_CARDS]
    enemy += [o for o in load(os.path.join(GD, "Actions.json")) if o.get("action") in bcs.ENEMY_KEEP]
    aliases = build_aliases(cards, {e["action"].upper() for e in enemy})

    base_fams = {f["family"] for f in load(os.path.join(GD, "ItemMods.json"))["families"]}
    base_mods = {m.get("Name") for m in load(os.path.join(GD, "Modifications.json"))}
    mods, fams = build_gear(base_fams, base_mods)
    trees = build_trees()
    world = build_world()

    out_dir = os.path.join(GD, "CardSets", SET_ID)
    os.makedirs(out_dir, exist_ok=True)
    item_mods = {"_doc": "Ground-up gear lines, added to GameData/ItemMods.json while the set is active "
                         "(Scripts/build-groundup-set.py).", "families": fams}
    for fname, data in (("Actions.json", cards + enemy), ("ActionAliases.json", aliases), ("SkillTrees.json", trees),
                        ("Modifications.json", mods), ("ItemMods.json", item_mods),
                        ("rules-bot.json", build_bot(trees)),
                        ("EnemyPrefixes.json", world[0]), ("RoomAffixes.json", world[1]), ("EnemyAffixes.json", world[2])):
        with open(os.path.join(out_dir, fname), "w", encoding="utf-8", newline=chr(10)) as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
            f.write(chr(10))
    nodes = sum(len(t["nodes"]) for t in trees["trees"])
    print(f"{out_dir}: {len(cards)} hero cards + {len(enemy)} enemy, {len(aliases)} aliases, {len(trees['trees'])} trees "
          f"({nodes} nodes), {len(fams)} gear families, "
          f"{len(world[0]['prefixes'])} enemy counters, {len(world[1]['affixes'])} room lines, {len(world[2]['dungeons'])} dungeon rows")


if __name__ == "__main__":
    main()
