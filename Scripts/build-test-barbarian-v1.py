"""Builds the TEST_Barbarian_v1 card set (GameData/CardSets/test-barbarian-v1/) from the shipped groundup set.

The set is the shipped set with the Barbarian tree replaced by the 10-node test tree and its 4 new cards added.
Switch to it with GeneralSettings.json "cardSet": "test-barbarian-v1" (or env DF_CARD_SET=test-barbarian-v1).
Re-run after editing the shipped set to pick up its changes:  python Scripts/build-test-barbarian-v1.py
"""
import json
import os
import shutil

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "GameData", "CardSets", "groundup-2026-11-29")
DST = os.path.join(ROOT, "GameData", "CardSets", "test-barbarian-v1")


def node(id, name, tier, column, type, effect, cross="", max_rank=1, unlock=None, custom="rule", scale=True, rank_values=None):
    n = {
        "id": id, "name": name, "branch": "Core", "tier": tier, "column": column, "type": type, "cost": 1, "maxRank": max_rank,
        "requires": [], "effect": effect, "payoff": effect, "customEffectId": custom, "power": 1.0, "sharedWith": [],
    }
    if unlock:
        n["unlockActionName"] = unlock
        n["customEffectId"] = None
    if cross:
        n["crossWire"] = cross
    if not scale:
        n["scaleByRank"] = False
    if rank_values:
        n["rankValues"] = rank_values
    return n


def ranked(node_id, lines_by_rank):
    """One line per rank (rank 3 also covers gear-boosted ranks above 3); amounts are written per rank, not scaled."""
    gates = [f"IF RANK:{node_id}<2", f"IF RANK:{node_id}>=2 AND RANK:{node_id}<3", f"IF RANK:{node_id}>=3"]
    out = []
    for gate, lines in zip(gates, lines_by_rank):
        for event, verb in lines:
            out.append(f"{event} {gate} -> {verb}")
    return "; ".join(out)


# Bottom row = tier 0 (open), middle = tier 1, top = tier 2. Core tiers: a node needs any one node on the tier below
# (a point in row 1 opens row 2, a point in row 2 opens row 3). "column" places each node on its row (0-3, gaps
# allowed); the skill tree screen draws a tree whose nodes all have one as rows split by divider lines.
NODES = [
    # --- bottom row
    node("tb-thickblood", "Thick Blood", 0, 1, "Passive", "+5 max HP per 5 / 4 / 3 STR.", max_rank=3, scale=False,
         cross=ranked("tb-thickblood", [[("WHILE", "MAXHP 5 PER STR 5")],
                                        [("WHILE", "MAXHP 5 PER STR 4")],
                                        [("WHILE", "MAXHP 5 PER STR 3")]])),
    node("tb-act-warcry", "War Cry", 0, 2, "Action",
         "ACTION: WAR CRY: Take 1 damage, then +20% / 30% / 40% damage on your next 2 actions.", max_rank=3,
         unlock="WAR CRY"),
    node("tb-bruteforce", "Brute Force", 0, 3, "Passive", "Damage from STR +30% / 50% / 70%.", max_rank=3,
         custom="str_damage_pct", rank_values=[30, 50, 70]),
    # --- middle row
    node("tb-painrage", "Pain Fuels Rage", 1, 0, "Rule", "When you take a hit: +1 / 2 / 3 STR for the fight.", max_rank=3,
         cross="ONEACHHITTAKEN -> GRANT STR 1 FOR fight"),
    node("tb-act-reap", "Reap", 1, 1, "Action", "ACTION: REAP: Your next 2 actions: a kill heals you HP equal to your STR.",
         unlock="REAP"),
    node("tb-act-cull", "Cull", 1, 2, "Action",
         "ACTION: CULL: Your next 2 actions: against a foe below 50% HP, +1 base damage per STR.", unlock="CULL"),
    # --- top row
    node("tb-scarred", "Scarred Hide", 2, 0, "Passive",
         "Below 50% HP: bonus armor that grows as you near death, up to +35% / 70% / 105% at 0 HP.", max_rank=3,
         cross="WHILE IF HP<50 -> ARMOR 0.7% PER MISSINGHP; WHILE IF HP<50 -> ARMOR -35%"),
    node("tb-act-frenzy", "Frenzy", 2, 1, "Action", "ACTION: FRENZY: Take 5 damage. Your next 2 actions repeat when they hit.",
         unlock="FRENZY"),
    node("tb-laststand", "Last Stand", 2, 3, "Rule",
         "The first time you drop below 20% / 30% / 40% HP in a fight: Stun every foe 1 and your actions are twice as fast for the fight.",
         max_rank=3, scale=False,
         cross=ranked("tb-laststand", [
             [(f"ONHPBELOW:{p} ONCE", "APPLY stun 1 ALL"), (f"ONHPBELOW:{p} ONCE", "GRANT SPEED 100% FOR fight")]
             for p in (20, 30, 40)])),
]

CARDS = [
    {"action": "WAR CRY", "description": "Take 1 damage, then +20% / 30% / 40% damage (by War Cry rank) on your next 2 actions.",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "100%", "speed": "1.00", "block": "100",
     "rules": "-> PAY 1; "
              "IF RANK:tb-act-warcry<2 -> GRANT DAMAGE 20% FOR rolls 2; "
              "IF RANK:tb-act-warcry>=2 AND RANK:tb-act-warcry<3 -> GRANT DAMAGE 30% FOR rolls 2; "
              "IF RANK:tb-act-warcry>=3 -> GRANT DAMAGE 40% FOR rolls 2", "tags": "common, class, barbarian, mace, setup"},
    {"action": "REAP", "description": "Your next 2 actions: a kill heals you HP equal to your STR.", "rarity": "COMMON",
     "tier": 1, "numberOfHits": "1", "damage": "110%", "speed": "1.20", "block": "100",
     "rules": "-> ADD feast 2", "tags": "common, class, barbarian, mace, setup"},
    {"action": "CULL", "description": "Your next 2 actions: against a foe below 50% HP, +1 base damage per STR.",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "110%", "speed": "1.00", "block": "100",
     "rules": "-> ADD cull 2", "tags": "common, class, barbarian, mace, setup"},
    {"action": "FRENZY", "description": "Take 5 damage. Your next 2 actions repeat when they hit.", "rarity": "COMMON",
     "tier": 1, "numberOfHits": "1", "damage": "50%", "speed": "1.00", "block": "100",
     "rules": "-> PAY 5 THEN ADD frenzy 2", "tags": "common, class, barbarian, mace, setup"},
]


# Barbarian card damage % is squeezed into 70%-130% (2026-12-12: 50%-160% got out of hand): a straight line from the
# old range onto the new one, rounded to the nearest 5%. Only this set's Barbarian cards; the shipped set keeps its values.
# The test tree's own cards (CARDS) keep the damage written above (2026-12-14 tree sheet: 1 / 1.1 / 1.1 / 0.5).
OLD_DAMAGE_RANGE = (50.0, 160.0)
NEW_DAMAGE_RANGE = (70.0, 130.0)


def normalize_damage(text):
    pct = float(str(text).rstrip("%"))
    (lo, hi), (new_lo, new_hi) = OLD_DAMAGE_RANGE, NEW_DAMAGE_RANGE
    pct = min(max(pct, lo), hi)
    mapped = new_lo + (pct - lo) * (new_hi - new_lo) / (hi - lo)
    return f"{int(5 * round(mapped / 5))}%"


def main():
    if os.path.isdir(DST):
        shutil.rmtree(DST)
    shutil.copytree(SRC, DST)

    path = os.path.join(DST, "SkillTrees.json")
    with open(path, encoding="utf-8") as f:
        trees = json.load(f)
    barb = next(t for t in trees["trees"] if t.get("classKey") == "Barbarian")
    barb["title"] = "TEST_Barbarian_v1"
    barb["identity"] = "Test tree v1: pain is power. STR grows max HP and damage; cards arm your next 2 actions."
    barb["nodes"] = NODES
    with open(path, "w", encoding="utf-8") as f:
        json.dump(trees, f, indent=2, ensure_ascii=False)
        f.write("\n")

    path = os.path.join(DST, "Actions.json")
    with open(path, encoding="utf-8") as f:
        actions = json.load(f)
    names = {c["action"] for c in CARDS}
    clash = [a["action"] for a in actions if a["action"] in names]
    if clash:
        raise SystemExit(f"card names already in the set: {clash}")
    actions.extend(CARDS)
    for a in actions:
        if a["action"] not in names and "barbarian" in [t.strip() for t in (a.get("tags") or "").split(",")]:
            a["damage"] = normalize_damage(a["damage"])
    with open(path, "w", encoding="utf-8") as f:
        json.dump(actions, f, indent=2, ensure_ascii=False)
        f.write("\n")
    print(f"wrote {DST}")


if __name__ == "__main__":
    main()
