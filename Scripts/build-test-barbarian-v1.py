"""Builds the TEST_Barbarian_v1 card set (GameData/CardSets/test-barbarian-v1/) from the shipped groundup set.

The set is the shipped set with the Barbarian tree replaced by the 5-row test tree (2026-12-21 sheet) and its cards added.
Switch to it with GeneralSettings.json "cardSet": "test-barbarian-v1" (or env DF_CARD_SET=test-barbarian-v1).
Re-run after editing the shipped set to pick up its changes:  python Scripts/build-test-barbarian-v1.py
Only rewrite the Barbarian tree and the tree's cards in the existing set (keeps other edits to it):
    python Scripts/build-test-barbarian-v1.py --update
Mechanics the rule language has no word for live in Code/Combat/BarbarianKit.cs (stores brace / bulwark / wear / edge,
custom effects miss_reroll / bare_feast / connect_shred) and Code/Combat/ArmedSwings.cs (frenzy / feast / cull).
"""
import json
import os
import shutil
import sys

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


def speed(points):
    """Card length for a SPEED change (+20 = 20 SPEED faster): SPEED = 100 / length - 100."""
    return f"{100.0 / (100.0 + points):.2f}"


# Row 1 (bottom) = tier 0 (open) ... row 5 (top) = tier 4. Core tiers: a node needs any one node on the tier below
# (a point in row 1 opens row 2, and so on). "column" places each node on its row (0-4, gaps allowed); the skill tree
# screen draws a tree whose nodes all have one as rows split by divider lines.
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
    # --- row 2
    node("tb-painrage", "Pain Fuels Rage", 1, 0, "Rule", "When you take damage: +1 / 2 / 3 STR for the fight.", max_rank=3,
         cross="ONDAMAGED -> GRANT STR 1 FOR fight"),
    node("tb-act-reap", "Reap", 1, 1, "Action", "ACTION: REAP: Your next 2 actions: a kill heals you HP equal to your STR.",
         unlock="REAP"),
    node("tb-act-cull", "Cull", 1, 2, "Action",
         "ACTION: CULL: Your next 2 actions: against a foe below 50% HP, +1 base damage per STR.", unlock="CULL"),
    node("tb-act-skullsplit", "Skull Splitter", 1, 3, "Action",
         "ACTION: SKULL SPLITTER: 140% / 170% / 200% damage, -40 speed, 150% armor. Until your next turn, armor wear you take is doubled.",
         max_rank=3, unlock="SKULL SPLITTER"),
    # --- row 3
    node("tb-scarred", "Scarred Hide", 2, 0, "Passive",
         "Below 50% HP: bonus armor that grows as you near death, up to +35% / 70% / 105% at 0 HP.", max_rank=3,
         cross="WHILE IF HP<50 -> ARMOR 0.7% PER MISSINGHP; WHILE IF HP<50 -> ARMOR -35%"),
    node("tb-act-frenzy", "Frenzy", 2, 1, "Action",
         "ACTION: FRENZY: Take 5 damage. Your next 2 actions: a plain HIT lands, keeps the combo and rolls again for this card.",
         unlock="FRENZY"),
    node("tb-laststand", "Last Stand", 2, 3, "Rule",
         "The first time you drop below 20% / 30% / 40% HP in a fight: Stun every foe 1 and your actions are twice as fast for the fight.",
         max_rank=3, scale=False,
         cross=ranked("tb-laststand", [
             [(f"ONHPBELOW:{p} ONCE", "APPLY stun 1 ALL"), (f"ONHPBELOW:{p} ONCE", "GRANT SPEED 100% FOR fight")]
             for p in (20, 30, 40)])),
    node("tb-ironjaw", "Iron Jaw", 2, 4, "Rule",
         "When you miss: roll a d20. Under 4% / 8% / 12% of your max HP: the combo holds and you roll again for this card, "
         "paying 1% max HP (at least 1). Once per action.",
         max_rank=3, custom="miss_reroll", rank_values=[4, 8, 12]),
    # --- row 4
    node("tb-act-reckless", "Reckless Charge", 3, 1, "Action",
         "ACTION: RECKLESS CHARGE: Take 2 damage and 1 armor wear, then +1 hit and +1 combo on your next 3 rolls. 50% armor.",
         unlock="RECKLESS CHARGE"),
    node("tb-barehide", "Bare Hide", 3, 2, "Rule",
         "With your armor at 0 or below: Kill: heal 5% / 10% / 15% of that foe's max HP.",
         max_rank=3, custom="bare_feast", rank_values=[5, 10, 15]),
    node("tb-act-bulwark", "Bulwark Blow", 3, 3, "Action",
         "ACTION: BULWARK BLOW: 110% / 120% / 130% damage, -20 / +0 / +20 speed. Until your next turn: each connect gives armor equal to your STR for the fight.",
         max_rank=3, unlock="BULWARK BLOW"),
    node("tb-trophy", "Trophy Hunger", 3, 4, "Passive", "Kill: +20% / 30% / 40% damage for the dungeon (stacks).", max_rank=3,
         scale=False, cross=ranked("tb-trophy", [[("ONKILL", f"GRANT DAMAGE {p}% FOR dungeon")] for p in (20, 30, 40)])),
    # --- row 5
    node("tb-act-heartseeker", "Heartseeker", 4, 1, "Action",
         "ACTION: HEARTSEEKER: +10 speed, 110% armor. Crit: deal damage equal to 10% of your max HP.", unlock="HEARTSEEKER"),
    node("tb-painsharp", "Pain Sharpens", 4, 2, "Rule",
         "When you pay HP: +1 crit (stacks). A crit clears every stack.",
         cross="ONSELFCOST -> ADD edge 1; WHILE -> CRIT 1 PER edge; ONCRITICAL -> SPEND edge all"),
    node("tb-act-flurry", "Mauling Flurry", 4, 3, "Action", "ACTION: MAULING FLURRY: 5 hits of 25% damage, +20 speed, 70% armor.",
         unlock="MAULING FLURRY"),
    node("tb-shatterer", "Shatterer", 4, 4, "Passive",
         "Your actions -10 speed. Each connect takes 1 / 2 / 3 armor off the foe for its next 3 turns (stacks).",
         max_rank=3, scale=False, cross="WHILE -> SPEED -10%", custom="connect_shred", rank_values=[1, 2, 3]),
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
    {"action": "FRENZY", "description": "Take 5 damage. Your next 2 actions: a plain HIT lands, keeps the combo and rolls again for this card.",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "50%", "speed": "1.00", "block": "100",
     "rules": "-> PAY 5 THEN ADD frenzy 2", "tags": "common, class, barbarian, mace, setup"},
    # 2026-12-21 sheet: rows 2-5. Speed is written as SPEED (+20 = faster); armor % is the card's stance armor as written.
    {"action": "SKULL SPLITTER",
     "description": "140% / 170% / 200% damage at Skull Splitter rank 1 / 2 / 3 (+30% / +60% card damage). "
                    "Until your next turn, armor wear you take is doubled (brace 1).",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "140%", "speed": speed(-40), "block": "150",
     "rules": "-> ADD brace 1; "
              "IF RANK:tb-act-skullsplit>=2 AND RANK:tb-act-skullsplit<3 -> SWING CARD 30%; "
              "IF RANK:tb-act-skullsplit>=3 -> SWING CARD 60%", "tags": "common, class, barbarian, mace, payoff"},
    {"action": "RECKLESS CHARGE",
     "description": "Take 2 damage, then 1 armor wear. +1 hit and +1 combo on your next 3 rolls.",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "70%", "speed": speed(20), "block": "50",
     "rules": "-> PAY 2 THEN ADD wear 1; -> GRANT HIT 1 FOR rolls 3; -> GRANT COMBO 1 FOR rolls 3",
     "tags": "common, class, barbarian, mace, setup"},
    {"action": "BULWARK BLOW",
     "description": "110% / 120% / 130% damage and -20 / +0 / +20 speed at Bulwark Blow rank 1 / 2 / 3 "
                    "(+10% / +20% card damage, +20% / +40% speed). Until your next turn: each connect gives armor equal to "
                    "your STR for the fight (bulwark 1).",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "110%", "speed": speed(-20), "block": "100",
     "rules": "-> ADD bulwark 1; "
              "IF RANK:tb-act-bulwark>=2 AND RANK:tb-act-bulwark<3 -> SWING CARD 10%; "
              "IF RANK:tb-act-bulwark>=2 AND RANK:tb-act-bulwark<3 -> SWING SPEED 20%; "
              "IF RANK:tb-act-bulwark>=3 -> SWING CARD 20%; "
              "IF RANK:tb-act-bulwark>=3 -> SWING SPEED 40%", "tags": "common, class, barbarian, mace, setup"},
    {"action": "HEARTSEEKER", "description": "Crit: deal 1 damage per 10 max HP (10% of your max HP).",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "1", "damage": "100%", "speed": speed(10), "block": "110",
     "rules": "ONCRITICAL -> DAMAGE 1 PER MAXHP 10", "tags": "common, class, barbarian, mace, payoff"},
    {"action": "MAULING FLURRY", "description": "5 hits of 25% damage.",
     "rarity": "COMMON", "tier": 1, "numberOfHits": "5", "damage": "25%", "speed": speed(20), "block": "70",
     "rules": "", "tags": "common, class, barbarian, mace, payoff"},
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


def write_json(path, data):
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write("\n")


def update():
    """Rewrites only the Barbarian tree and the tree's cards in the existing set (other edits to the set stay)."""
    path = os.path.join(DST, "SkillTrees.json")
    with open(path, encoding="utf-8") as f:
        trees = json.load(f)
    barb = next(t for t in trees["trees"] if t.get("classKey") == "Barbarian")
    barb["nodes"] = NODES
    write_json(path, trees)

    path = os.path.join(DST, "Actions.json")
    with open(path, encoding="utf-8") as f:
        actions = json.load(f)
    by_name = {c["action"]: c for c in CARDS}
    seen = set()
    for i, a in enumerate(actions):
        if a["action"] in by_name:
            actions[i] = by_name[a["action"]]
            seen.add(a["action"])
    actions.extend(c for c in CARDS if c["action"] not in seen)
    write_json(path, actions)
    print(f"updated the Barbarian tree ({len(NODES)} nodes) and {len(CARDS)} cards in {DST}")


def main():
    if "--update" in sys.argv:
        update()
        return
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
