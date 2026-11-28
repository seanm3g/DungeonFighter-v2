#!/usr/bin/env python3
"""Writes GameData/CardSets/redesign-2026-11-27/ (Actions.json + ActionAliases.json): the 37-card set from
Documentation/CARD_REDESIGN_2026-11-27.md as Actions.json rows, plus an alias for every
current card name (saves, starter tables, enemy kits, skill nodes and material converts
keep resolving). The game loads it instead of Actions.json when the card set is on
(GeneralSettings "cardSet" or env DF_CARD_SET=redesign-2026-11-27).

Usage: python Scripts/build-card-set.py
"""
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SET_ID = "redesign-2026-11-27"

# Body defaults by role (balance out of scope; starting points from the design doc).
BODY = {
    "setup":    {"damage": "70%",  "speed": "0.70", "numberOfHits": "1", "block": "100"},
    "sequence": {"damage": "60%",  "speed": "0.70", "numberOfHits": "1", "block": "100"},
    "payoff":   {"damage": "130%", "speed": "1.40", "numberOfHits": "1", "block": "100"},
}

STARTER = {"barbarian": "mace", "warrior": "sword", "rogue": "dagger", "wizard": "wand"}

# (name, owner, role, tier, rules, body overrides, description)
# owner: a class, "hybrid:<name>:<classA>:<classB>", or "neutral".
CARDS = [
    # Barbarian: Stagger, pain, short and heavy
    ("CRUSH", "barbarian", "payoff", 1, "-> APPLY stagger 1; IF SLOTSLEFT=0 -> APPLY stagger 2",
     {"starter": True}, "+1 Stagger. At Close: +2 more."),
    ("BLOOD PRICE", "barbarian", "setup", 1, "-> GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff; ONSELFCOST -> ADD RAGE 2",
     {"cost": "HP 5"}, "Costs 5 HP. Your next Payoff: +40% damage. Paying the HP: +2 RAGE."),
    ("WARCRY", "barbarian", "setup", 1, "ONFIRSTHIT -> GRANT STR 2 FOR fight; -> APPLY rattle 1",
     {}, "First hit of the fight: +2 STR for the fight. +1 Rattle."),
    ("ANVIL", "barbarian", "sequence", 2, "-> APPLY stagger 1; ONCOMBO IF TARGET stagger>=3 -> STRIP strip_repeat 1",
     {}, "+1 Stagger. Target at 3+ Stagger: repeat this card."),
    ("SLAM DOWN", "barbarian", "sequence", 2, "ONCOMBO -> STRIP strip_stop 1; ONCOMBO -> GRANT DAMAGE 50% FOR slots 1 SLOT first",
     {}, "Ends the chain. Your next opener: +50% damage."),
    ("TOPPLE", "barbarian", "payoff", 3, "-> CASH stagger 100; -> SWING DAMAGE 1% PER SELF MISSINGHP",
     {"speed": "1.50"}, "Cash the target's Stagger. +1% damage per 1% HP you're missing."),
    # Warrior: Guard into tempo, clean sequences
    ("STRIKE", "warrior", "payoff", 1, "-> ADD harden 1; IF SLOTSLEFT=0 -> ADD harden 2",
     {"starter": True, "block": "180"}, "+1 Guard. At Close: +2 more."),
    ("PARRY", "warrior", "setup", 1, "-> GRANT HIT 1 FOR rolls 2; IF harden>=2 -> ADD haste 2",
     {"block": "180"}, "Next 2 rolls: +1 to hit. With 2+ Guard: +2 Haste."),
    ("HAMSTRING", "warrior", "setup", 1, "-> APPLY slow 1; -> GRANT COMBO 1 FOR rolls 1",
     {}, "+1 Slow. Next roll: +1 to combo."),
    ("MARCH", "warrior", "setup", 2, "-> GRANT COMBO 2 FOR rolls 6 EVERY 2 UNTILMISS",
     {}, "Every 2nd roll of the next 6: +2 to combo, until a miss."),
    ("RALLY", "warrior", "sequence", 2, "ONCOMBO IF SLOT=1 -> RETRIGGER retrigger_finisher; ONCOMBO IF SLOTSLEFT=0 -> RETRIGGER retrigger_opener",
     {}, "At Lead: fire your Close card. At Close: replay your Lead card."),
    ("RIPOSTE", "warrior", "payoff", 3, "-> SWING DAMAGE 10% PER SELF harden; IF SLOT=1 -> ADD harden 2",
     {}, "+10% damage per Guard. At Lead: +2 Guard."),
    # Rogue: Bleed, quick hits, crits and kills
    ("STAB", "rogue", "payoff", 1, "-> APPLY bleed 1; IF SLOTSLEFT=0 -> APPLY bleed 2",
     {"starter": True, "numberOfHits": "2", "damage": "60%", "speed": "0.80"}, "2 hits. +1 Bleed. At Close: +2 more."),
    ("FAN OF KNIVES", "rogue", "payoff", 2, "-> SWING DAMAGE 10% PER TARGET bleed; ONCRITICAL -> APPLY bleed 1",
     {"numberOfHits": "4", "damage": "30%", "speed": "1.00"}, "4 hits. +10% damage per Bleed on the target. Each crit: +1 Bleed."),
    ("TAKING AIM", "rogue", "setup", 1, "-> CRITFACE 18; ONCRITICAL -> GRANT DAMAGE 30% FOR slots 1",
     {}, "Crit on 18+ this fight. On a crit: next card +30% damage."),
    ("LOADED DICE", "rogue", "sequence", 2, "ONCE -> NEXTROLL 20",
     {}, "First each fight: your next roll is a 20."),
    ("SHADOWSTEP", "rogue", "setup", 2, "-> APPLY bleed 1; ONAFTERMISS -> GRANT COMBO 2 FOR rolls 1",
     {}, "+1 Bleed. Landing right after a miss: next roll +2 to combo."),
    ("HEADHUNT", "rogue", "payoff", 3, "IF TARGET HP<30 -> SWING DAMAGE 100%; ONKILL -> RETRIGGER retrigger_opener",
     {}, "Target under 30% HP: +100% damage. On a kill: replay your opener."),
    # Wizard: composition, Burn, AMP
    ("BOLT", "wizard", "payoff", 1, "-> APPLY burn 1; IF SLOTSLEFT=0 -> APPLY burn 2",
     {"starter": True, "damage": "90%", "speed": "1.00"}, "+1 Burn. At Close: +2 more."),
    ("PRELUDE", "wizard", "setup", 1, "ONCOMBO -> GRANT AMP 10% FOR slots 3 RAMP",
     {}, "Next 3 slots: +10% AMP, ramping."),
    ("ECHO", "wizard", "sequence", 2, "-> APPLY burn 1; ONCOMBO -> RETRIGGER retrigger_next",
     {}, "+1 Burn. The next card fires twice."),
    ("WARP", "wizard", "sequence", 2, "ONCOMBO IF SLOT=1 -> STRIP strip_jump 2; ONCOMBO IF SLOTSLEFT=0 -> STRIP strip_loop 1",
     {}, "At Lead: jump 2 slots. At Close: loop the strip."),
    ("CHANNEL", "wizard", "setup", 2, "-> ADD focus 1 PER SELF SLOT",
     {}, "+1 Focus per strip slot it sits in."),
    ("CODA", "wizard", "payoff", 3, "-> RELEASE 40; -> SWING AMP 5% PER TARGET burn",
     {}, "Every queued buff lands here at +40%. +5% AMP per Burn on the target."),
    # Hybrids: one each
    ("IRONHIDE", "hybrid:warbrute:barbarian:warrior", "setup", 2, "-> ADD harden 1; IF harden>=3 -> APPLY stagger 2",
     {"block": "180"}, "+1 Guard. With 3+ Guard: +2 Stagger."),
    ("RIP", "hybrid:ravager:barbarian:rogue", "payoff", 2, "-> APPLY bleed 1 PER TARGET stagger",
     {}, "+1 Bleed per Stagger on the target."),
    ("SCREAM", "hybrid:ragecaller:barbarian:wizard", "payoff", 2, "ONSELFCOST -> APPLY burn 1 PER SELF MISSINGHP 20",
     {"cost": "HP 5"}, "Costs 5 HP. Paying it: +1 Burn per 20% HP you're missing."),
    ("FEINT", "hybrid:duelist:warrior:rogue", "setup", 2, "ONEVEN -> ADD harden 1; ONODD -> APPLY bleed 1",
     {}, "Even roll: +1 Guard. Odd roll: +1 Bleed."),
    ("WARD ECHO", "hybrid:spellblade:warrior:wizard", "sequence", 2, "-> ADD harden 1; ONCOMBO -> RETRIGGER retrigger_slot:1",
     {}, "+1 Guard. Replay your Lead card."),
    ("HEX", "hybrid:hexblade:rogue:wizard", "setup", 2,
     "-> APPLY bleed 1; ONSTATUSAPPLY:bleed -> APPLY burn 1; ONSTATUSAPPLY:burn -> APPLY bleed 1",
     {}, "+1 Bleed. Each Bleed applied on this swing: +1 Burn, and each Burn: +1 Bleed."),
    # Neutral
    ("CASH IN", "neutral", "payoff", 2, "-> CASH FULLEST 100; ONCASH -> GRANT COMBO 1 FOR rolls 1",
     {}, "Cash your fullest material store. On the cash: next roll +1 to combo."),
    ("DETONATE", "neutral", "payoff", 2, "-> DETONATE 100; ONCASH -> APPLY expose 1",
     {}, "Detonate the target's largest status. On the cash: +1 Expose."),
    ("CONVERT", "neutral", "payoff", 2, "-> SWING DAMAGE 3% PER SELF FULLEST; ONSTOREFULL -> GRANT DAMAGE 50% FOR slots 1",
     {}, "+3% damage per unit in your fullest store. A store fills: next card +50% damage."),
    ("SUNDER", "neutral", "setup", 1, "-> APPLY expose 1; IF PREFIX armored -> APPLY expose 2",
     {}, "+1 Expose. Vs Armored: +2 more."),
    ("STARE DOWN", "neutral", "setup", 1, "-> ADD focus 1; IF SLOTSLEFT=0 -> APPLY brittle 2",
     {}, "+1 Focus. At Close: +2 Brittle."),
    ("WHETSTONE", "neutral", "setup", 2, "ONFIRSTHIT -> GRANT WEAPONDAMAGE 1 FOR dungeon; ONKILL -> GRANT WEAPONDAMAGE 1 FOR dungeon",
     {}, "First hit of a fight and each kill: +1 weapon damage for the dungeon."),
    ("SECOND WIND", "neutral", "setup", 2, "-> HEAL 2 PER SELF SLOT; ONKILL -> HEAL 10 HP",
     {}, "Heal 2% max HP per strip slot it sits in. On a kill: heal 10 HP."),
]

# Enemy-only cards (the mirror's extras). The swarms are copied from Actions.json unchanged.
ENEMY_CARDS = [
    ("JAM", "-> STRIP strip_skip 1", "Skips the next card."),
    ("BURN OUT", "-> STRIP strip_disable 1", "Disables a card."),
]
ENEMY_KEEP = {"BAT SWARM", "RAT SWARM", "ANT SWARM"}


# Reaction lines (doc §7c): rare item suffixes that answer a card, a roll outcome or the situation by playing a card or changing
# the next roll. Written to the set's Modifications.json (RULE templates) and ItemMods.json (rolled families, mechanic pool);
# both load on top of the game's files while the set is active. (family, description, rule with {n}, tags, tiers)
# tiers: (keyword, n, item level); lower is better for ROLL faces.
REACTIONS = [
    ("Answering", "{n}% chance a setup's hit also plays your payoff card.",
     "ONCONNECT CHANCE {n}% IF TAG setup -> RETRIGGER tag:payoff", ["rule", "reaction"],
     [("That Answers", 20, 1), ("That Replies in Kind", 30, 25), ("That Has the Last Word", 40, 55)]),
    ("Lucky", "A natural {n} or better also plays your finisher.",
     "ONCONNECT IF ROLL>={n} -> RETRIGGER finisher", ["rule", "reaction", "crit"],
     [("of Good Fortune", 19, 1), ("Kissed by Luck", 18, 25), ("Written in the Stars", 17, 55)]),
    ("Stubborn", "A natural 1 makes your next roll a {n}.",
     "ONCRITICALMISS -> NEXTROLL {n}", ["rule", "reaction"],
     [("That Will Not Fall", 12, 1), ("That Rises Again", 15, 25), ("That Defies the Dice", 18, 55)]),
    ("Pressing", "A combo on your opener gives the next roll +{n} combo.",
     "ONCOMBO IF SLOT=1 -> GRANT COMBO {n} FOR rolls 1", ["rule", "reaction", "combo"],
     [("That Presses On", 2, 1), ("That Drives Forward", 3, 25), ("That Never Relents", 4, 55)]),
    ("Steadfast", "After a miss, your next roll gets +{n} combo.",
     "ONMISS -> GRANT COMBO {n} FOR rolls 1", ["rule", "reaction", "combo"],
     [("That Holds Fast", 2, 1), ("That Shakes It Off", 3, 25), ("That Cannot Be Shaken", 4, 55)]),
    ("Culling", "{n}% chance a hit on a target under 30% HP also plays your payoff card.",
     "ONCONNECT CHANCE {n}% IF TARGET HP<30 -> RETRIGGER tag:payoff", ["rule", "reaction", "onkill"],
     [("That Culls the Weak", 30, 1), ("That Smells Blood", 45, 25), ("That Grants No Mercy", 60, 55)]),
    ("Retorting", "{n}% chance, when hit below half HP, your next hit also plays your opener.",
     "ONTAKEHIT CHANCE {n}% IF HP<50 -> RETRIGGER opener", ["rule", "reaction", "defense"],
     [("That Strikes Back", 25, 1), ("That Repays in Kind", 35, 25), ("That Avenges Every Wound", 50, 55)]),
    ("Brimming", "When a store fills, your next hit also plays CONVERT.",
     "ONSTOREFULL -> PLAY CONVERT", ["rule", "reaction", "material"],
     [("Filled to the Brim", 1, 1), ("Overflowing", 1, 25), ("Bursting at the Seams", 1, 55)]),
    ("Toppling", "{n}% chance, when stagger lands on a target with 3+, your next hit also plays TOPPLE.",
     "ONSTATUSAPPLY:stagger CHANCE {n}% IF TARGET stagger>=3 -> PLAY TOPPLE", ["rule", "reaction", "barbarian", "stagger"],
     [("That Topples Towers", 25, 1), ("That Fells Giants", 35, 25), ("That Shakes the Earth", 50, 55)]),
    ("Flensing", "{n}% chance, when bleed lands on a target with 3+, your next hit also plays FAN OF KNIVES.",
     "ONSTATUSAPPLY:bleed CHANCE {n}% IF TARGET bleed>=3 -> PLAY FAN OF KNIVES", ["rule", "reaction", "rogue", "bleed"],
     [("That Flenses", 25, 1), ("That Flays to the Bone", 35, 25), ("That Leaves Ribbons", 50, 55)]),
    ("Cresting", "{n}% chance, when burn lands on a target with 3+, your next hit also plays CODA.",
     "ONSTATUSAPPLY:burn CHANCE {n}% IF TARGET burn>=3 -> PLAY CODA", ["rule", "reaction", "wizard", "burn"],
     [("That Crests", 25, 1), ("That Surges to the Close", 35, 25), ("That Ends in Fire", 50, 55)]),
    ("Bulwarked", "{n}% chance a hit with 3+ harden also plays RIPOSTE.",
     "ONCONNECT CHANCE {n}% IF harden>=3 -> PLAY RIPOSTE", ["rule", "reaction", "warrior", "harden"],
     [("That Turns the Blade", 25, 1), ("That Answers Every Blow", 35, 25), ("That Was Never Breached", 50, 55)]),
]
REACTION_WEIGHT = 3.0


def reaction_rows():
    mods, fams = [], []
    for family, desc, rule, tags, tiers in REACTIONS:
        lo = min(t[1] for t in tiers)
        hi = max(t[1] for t in tiers)
        mods.append({"ItemRank": "Common", "prefixCategory": "ADJECTIVE", "Name": family, "Description": desc,
                     "Effect": "RULE", "crossWire": rule, "Weight": 0.2, "DiceResult": 0,
                     "MinValue": lo, "MaxValue": hi, "RolledValue": 0})
        # Mechanic lines are rare (poetic) suffixes, like Vampiric: never on a plain Common.
        fams.append({"family": family, "pool": "mechanic", "affix": "suffix", "kind": "mod", "template": family,
                     "weight": REACTION_WEIGHT, "tags": tags, "integer": True,
                     "tiers": [{"keyword": k, "min": n, "max": n, "level": lvl, "weight": 100 + 40 * i}
                               for i, (k, n, lvl) in enumerate(tiers)],
                     "suffixKind": "rare"})
    return mods, fams


def row(name, owner, role, tier, rules, over, desc):
    body = dict(BODY[role])
    starter = over.pop("starter", False)
    body.update(over)
    if owner.startswith("hybrid:"):
        _, hyb, a, b = owner.split(":")
        tags = ["hybrid", hyb, a, b]
    elif owner == "neutral":
        tags = []
    else:
        tags = ["class", owner]
    tags.append(role)
    if starter:
        tags = ["startingweapon", STARTER[owner], "weapon_basic", "required"] + tags
    r = {"action": name, "description": desc, "tier": tier, "rarity": "COMMON" if tier == 1 else "",
         "numberOfHits": body["numberOfHits"], "damage": body["damage"], "speed": body["speed"],
         "block": body["block"], "tags": ", ".join(tags), "rules": rules}
    if body.get("cost"):
        r["cost"] = body["cost"]
    return {k: v for k, v in r.items() if v != ""}


def nearest(old, by_name):
    """Alias target for a retired card: the new card that does the closest thing."""
    name = old.get("action", "")
    tags = {t.strip().lower() for t in (old.get("tags") or "").split(",")}
    rules = (old.get("rules") or "").upper()
    for hyb, card in (("warbrute", "IRONHIDE"), ("ravager", "RIP"), ("ragecaller", "SCREAM"),
                      ("duelist", "FEINT"), ("spellblade", "WARD ECHO"), ("hexblade", "HEX")):
        if hyb in tags:
            return card
    checks = [
        ("CASH FULLEST", "CASH IN"), ("CASH ", "CASH IN"), ("DETONATE", "DETONATE"), ("RELEASE", "CODA"),
        ("STRIP_JUMP", "WARP"), ("STRIP_LOOP", "WARP"), ("STRIP_SKIP", "WARP"), ("STRIP_DISABLE", "WARP"),
        ("STRIP_RANDOM", "WARP"), ("STRIP_SHUFFLE", "WARP"), ("STRIP_REPLACE", "WARP"),
        ("STRIP_REPEAT", "ANVIL"), ("STRIP_STOP", "SLAM DOWN"),
        ("RETRIGGER_NEXT", "ECHO"), ("RETRIGGER_OPENER", "HEADHUNT"), ("RETRIGGER_FINISHER", "RALLY"),
        ("RETRIGGER_SLOT", "WARD ECHO"), ("NEXTROLL", "LOADED DICE"), ("CRITFACE", "TAKING AIM"),
        ("STAGGER", "ANVIL"), ("BLEED", "STAB"), ("BURN", "BOLT"), ("HARDEN", "STRIKE"), ("FORTIFY", "STRIKE"),
        ("EXPOSE", "SUNDER"), ("BRITTLE", "STARE DOWN"), ("FOCUS", "STARE DOWN"), ("RATTLE", "WARCRY"),
        ("SLOW", "HAMSTRING"), ("HASTE", "PARRY"), ("HEAL", "SECOND WIND"), ("AMP", "PRELUDE"),
        ("COMBO", "MARCH"), ("HIT ", "PARRY"), ("WEAPONDAMAGE", "WHETSTONE"), ("DAMAGE", "BLOOD PRICE"),
    ]
    for needle, card in checks:
        if needle in rules:
            return card
    for cls, card in (("barbarian", "CRUSH"), ("mace", "CRUSH"), ("warrior", "STRIKE"), ("sword", "STRIKE"),
                      ("rogue", "STAB"), ("dagger", "STAB"), ("wizard", "BOLT"), ("wand", "BOLT")):
        if cls in tags:
            return card
    return "SUNDER"


def main():
    with open(os.path.join(ROOT, "GameData", "Actions.json"), encoding="utf-8-sig") as f:
        old = json.load(f)
    with open(os.path.join(ROOT, "GameData", "MaterialBuilds.json"), encoding="utf-8-sig") as f:
        builds = json.load(f)
    converts = {b.get("convertAction", "").upper() for b in builds if b.get("convertAction")}

    cards = [row(*c) for c in CARDS]
    for name, rules, desc in ENEMY_CARDS:
        cards.append({"action": name, "description": desc, "tier": 1, "numberOfHits": "1", "damage": "60%",
                      "speed": "0.80", "block": "0", "tags": "enemy", "rules": rules})
    cards += [o for o in old if o.get("action") in ENEMY_KEEP]
    names = {c["action"].upper() for c in cards}
    assert len(CARDS) == 37, len(CARDS)

    # Starters and the old second starters map to the new starter / class setup.
    fixed = {"SLAM": "CRUSH", "WIND UP": "WARCRY", "BLUDGEON": "ANVIL", "SLASH": "PARRY", "CUT": "TAKING AIM",
             "MAGIC MISSILE": "BOLT", "MAGIC MISSLE": "BOLT", "ECHO SPELL": "ECHO", "BARBARIAN RAGE": "WARCRY"}
    aliases = {}
    for o in old:
        n = o.get("action", "")
        if not n or n.upper() in names:
            continue
        aliases[n] = fixed.get(n.upper()) or ("CONVERT" if n.upper() in converts else nearest(o, names))
    for k, v in fixed.items():
        aliases.setdefault(k, v)
    bad = {k: v for k, v in aliases.items() if v.upper() not in names}
    assert not bad, bad

    out_dir = os.path.join(ROOT, "GameData", "CardSets", SET_ID)
    os.makedirs(out_dir, exist_ok=True)
    mods, fams = reaction_rows()
    item_mods = {"_doc": "Card-set item mod families, added to GameData/ItemMods.json while the set is active "
                         "(Scripts/build-card-set.py).", "families": fams}
    for fname, data in (("Actions.json", cards), ("ActionAliases.json", dict(sorted(aliases.items()))),
                        ("Modifications.json", mods), ("ItemMods.json", item_mods)):
        with open(os.path.join(out_dir, fname), "w", encoding="utf-8", newline=chr(10)) as f:
            json.dump(data, f, indent=2, ensure_ascii=False)
            f.write(chr(10))
    print(f"{out_dir}: {len(cards)} cards ({len(CARDS)} hero), {len(aliases)} aliases, {len(fams)} reaction families")


if __name__ == "__main__":
    main()
