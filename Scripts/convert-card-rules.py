"""Card rules converter (Documentation/CARD_RULES_PLAN_2026-11-23.md, phase 2).

Moves a card's effect columns into its `rules` field (';'-separated rule strings in the item / skill grammar),
one column family at a time, and removes the columns it moved. CARDSNAP judges each family:

    python Scripts/convert-card-rules.py --in GameData/Actions.json --out <scratch>/Actions.json --families verb,scale,bundles
    DF.exe CARDSNAP --compare <baseline summary>     (with DF_GAMEDATA_DIR pointing at the scratch data)

Families:
  verb     the verb column: CASH / DETONATE / RELEASE as card verb rules, APPLY as APPLY (statuses) or ADD (hero resources)
  scale    materialScale / keywordScale / scaleFormula: dead copies of the convert defaults, dropped
  aab      actionAttackBonusesJson: a load-time cache of the cadence bundle + stat columns, dropped
  bundles  triggerBundlesJson (+ the old onCrit / onKill / onMiss / onRoomsCleared / onRollValue / triggerConditions cells
           that mirror it); a heal bundle also takes the card's heal (heroHeal + its `heal` cadence bundle)

Unchanged cards keep their exact original text; a changed card is written as plain readable JSON (2-space indent),
which the game loads the same as its own escaped style (the file already mixes both).
"""
import argparse
import json
import re
import sys

HERO_RESOURCES = {"harden", "fortify", "focus", "haste", "temphp", "salvage", "loaded"}
EVENT_CELLS = ("onCrit", "onKill", "onMiss", "onRoomsCleared", "onRollValue", "triggerConditions")
ARG_EVENTS = {"ONROOMSCLEARED", "ONNATURALROLL", "ONROLLVALUE"}
BS = chr(92)
NL = chr(10)


def stj_object(obj, indent, newline):
    """A changed card, readable: 2-space indent, UTF-8 kept, only JSON's own escapes (rules read as written)."""
    text = json.dumps(obj, indent=2, ensure_ascii=False)
    return text.replace(NL, newline + " " * indent)


def object_spans(text):
    """(start, end) of each top-level array element."""
    dec = json.JSONDecoder()
    i = text.index("[") + 1
    spans = []
    ws = " ," + chr(9) + chr(13) + NL
    while True:
        while i < len(text) and text[i] in ws:
            i += 1
        if i >= len(text) or text[i] == "]":
            return spans
        _, end = dec.raw_decode(text, i)
        spans.append((i, end))
        i = end


def add_rules(row, rules):
    if not rules:
        return
    existing = [r.strip() for r in (row.get("rules") or "").split(";") if r.strip()]
    row["rules"] = "; ".join(existing + rules)


def num(v):
    f = float(v)
    return str(int(f)) if f == int(f) else ("%g" % f)


def convert_verb(row, log):
    v = (row.get("verb") or "").strip()
    if not v:
        return False
    parts = v.split()
    if parts[0].upper() == "APPLY":
        store = parts[1]
        n = parts[2] if len(parts) > 2 else "1"
        rule = f"ONCONNECT -> {'ADD' if store.lower() in HERO_RESOURCES else 'APPLY'} {store} {n}"
    else:
        rule = "ONCONNECT -> " + v
    add_rules(row, [rule])
    del row["verb"]
    return True


def convert_scale(row, log):
    changed = False
    for k in ("materialScale", "keywordScale", "scaleFormula"):
        if k in row:
            del row[k]
            changed = True
    return changed


def bundle_rule(row, b):
    when = (b.get("when") or "ONCONNECT").upper().replace("_", "")
    count_raw = str(b.get("count") or "").strip()
    count = int(float(count_raw)) if count_raw else 1
    mech = (b.get("mechanics") or "").strip()
    value = b.get("value")
    arg = None
    if ":" in mech:
        mech, arg = mech.split(":", 1)
    mech = mech.strip().lower()
    if when in ARG_EVENTS:
        when = f"{when}:{count}"
        count = 1
    if mech in ("hero_action_damage", "hero_action_speed", "hero_action_amp"):
        stat = mech[len("hero_action_"):].upper()
        per = f" PER SELF {b['scaleFrom'].upper()}" if b.get("scaleFrom") else ""
        return f"{when} -> SWING {stat} {num(value)}%{per}"
    if mech.startswith("strip_"):
        op = f"{mech}:{arg}" if arg else mech
        return f"{when} -> STRIP {op} {count}"
    if mech.startswith("retrigger_"):
        op = f"{mech}:{arg}" if arg else mech
        return f"{when} -> RETRIGGER {op}"
    if mech == "replace_next_roll":
        return f"{when} -> NEXTROLL {int(float(arg or value or 20))}"
    if mech == "crit_face_min":
        return f"{when} -> CRITFACE {int(float(arg or value or 19))}"
    if mech == "salvage_miss":
        return f"{when} -> ADD salvage {count}"
    if mech == "heal":
        heal = row.get("heroHeal")
        if not heal:
            return None
        return f"{when} -> HEAL {num(heal)} HP"
    return None


def convert_bundles(row, log):
    raw = row.get("triggerBundlesJson")
    if not raw:
        return False
    rules, healed = [], False
    for b in json.loads(raw):
        if not b.get("IsEnabled", True):
            continue
        rule = bundle_rule(row, b)
        if rule is None:
            log.append(f"{row['action']}: bundle {b.get('mechanics')} has no rule form; card left as is")
            return False
        rules.append(rule)
        healed |= (b.get("mechanics") or "").strip().lower() == "heal"
    add_rules(row, rules)
    del row["triggerBundlesJson"]
    for k in EVENT_CELLS:
        row.pop(k, None)
    if healed:
        row.pop("heroHeal", None)
        cad = json.loads(row.get("cadenceBundlesJson") or "[]")
        rest = [c for c in cad if (c.get("mechanics") or "").strip().lower() != "heal"]
        if rest:
            row["cadenceBundlesJson"] = json.dumps(rest, separators=(",", ":"))
        else:
            row.pop("cadenceBundlesJson", None)
    return True


def convert_aab(row, log):
    """actionAttackBonusesJson: rebuilt at load from the cadence bundle + stat columns (dropping it changes no card)."""
    if "actionAttackBonusesJson" not in row:
        return False
    del row["actionAttackBonusesJson"]
    return True


# --- timing (UNIFIED semantics, changes behaviour; measure before keeping) ---------------------------------------------
# A card's cadence bundle + stat columns + status flags become plain card rules with rule semantics:
#   TURN N   -> ONCONNECT -> GRANT stat v FOR rolls N   (the next N rolls; the legacy path also boosted the granting swing)
#   ACTION N -> ONCOMBO   -> GRANT stat v FOR slots N   (deposited on a landed combo, as before)
#   FIGHT / DUNGEON -> ONCONNECT -> GRANT stat v FOR fight | dungeon
#   status flags -> ONCONNECT -> APPLY status 1 (rule strength); self harden -> ONCONNECT -> ADD harden 1
#   lifesteal n% -> ONCONNECT -> HEAL n% (of the damage dealt)
MECH_STAT = {
    "hero_next_action_damage": ("DAMAGE", "damageMod", True), "hero_next_action_speed": ("SPEED", "speedMod", True),
    "hero_next_action_amp": ("AMP", "ampMod", True), "hero_next_action_multihit": ("MULTIHIT", "multiHitMod", False),
    "hero_weapon_damage": ("WEAPONDAMAGE", "weaponDamageMod", False), "hero_weapon_speed": ("WEAPONSPEED", "weaponSpeedMod", False),
    "hero_hit_threshold": ("HIT", "heroHit", False), "hero_combo_threshold": ("COMBO", "heroCombo", False),
    "hero_crit_threshold": ("CRIT", "heroCrit", False),
}
STAT_BONUS = (("heroSTR", "STR"), ("heroAGI", "AGI"), ("heroTECH", "TEC"), ("heroINT", "INT"))
STATUS_FLAGS = ("weaken", "slow", "expose", "pierce", "disrupt", "confuse")
TIMING_WORDS = {"shape": lambda v: v.upper(), "ifTag": lambda v: f"IFTAG {v}", "perTag": lambda v: f"PERTAG {v}",
                "slot": lambda v: f"SLOT {v}", "slotIf": lambda v: f"SLOTIF {v}", "delay": lambda v: f"DELAY {v}",
                "every": lambda v: f"EVERY {v}", "perSlot": lambda v: "PERSLOT" if v else "",
                "untilMiss": lambda v: "UNTILMISS" if v else ""}


def convert_timing(row, log):
    cad = json.loads(row.get("cadenceBundlesJson") or "[]")
    statuses = [f for f in STATUS_FLAGS if row.get(f)]
    self_harden = (row.get("selfTargetEffects") or "").strip().lower() == "harden" or bool(row.get("harden"))
    if (row.get("selfTargetEffects") or "").strip().lower() not in ("", "harden"):
        log.append(f"{row['action']}: selfTargetEffects {row['selfTargetEffects']} has no rule form; card left as is")
        return False
    if not cad and not statuses and not self_harden and not row.get("lifesteal"):
        return False
    rules, used = [], set()
    for b in cad:
        if not b.get("IsEnabled", True):
            continue
        cadence = (b.get("cadence") or "").upper()
        n = int(float(b.get("duration") or 1))
        timing = " ".join(w for w in (TIMING_WORDS[k](v) for k, v in (b.get("timing") or {}).items() if k in TIMING_WORDS) if w)
        span = {"TURN": f"FOR rolls {n}", "ACTION": f"FOR slots {n}", "FIGHT": "FOR fight", "DUNGEON": "FOR dungeon"}.get(cadence)
        when = "ONCOMBO" if cadence == "ACTION" else "ONCONNECT"
        if span is None:
            log.append(f"{row['action']}: cadence {cadence} has no rule form; card left as is")
            return False
        for mech in [m.strip().lower() for m in (b.get("mechanics") or "").split(",") if m.strip()]:
            grants = []
            if mech in MECH_STAT:
                stat, col, pct = MECH_STAT[mech]
                if row.get(col):
                    grants.append((stat, row[col] + ("%" if pct else "")))
                    used.add(col)
            elif mech == "hero_stat_bonus":
                for col, stat in STAT_BONUS:
                    if row.get(col):
                        grants.append((stat, row[col]))
                        used.add(col)
            elif mech in STATUS_FLAGS or mech == "harden":
                continue  # the flag below states it
            else:
                log.append(f"{row['action']}: mechanic {mech} has no rule form; card left as is")
                return False
            if not grants:
                log.append(f"{row['action']}: mechanic {mech} has no value column; card left as is")
                return False
            for stat, v in grants:
                tail = (" " + timing) if timing and cadence in ("TURN", "ACTION") else ""
                if cadence in ("FIGHT", "DUNGEON") and timing:
                    log.append(f"{row['action']}: {cadence} timing {timing} dropped")
                rules.append(f"{when} -> GRANT {stat} {v} {span}{tail}")
    for f in statuses:
        rules.append(f"ONCONNECT -> APPLY {f} {row[f]}")
    if self_harden:
        rules.append("ONCONNECT -> ADD harden 1")
    if row.get("lifesteal"):
        rules.append(f"ONCONNECT -> HEAL {row['lifesteal']}")
    add_rules(row, rules)
    for k in ["cadenceBundlesJson", "selfTargetEffects", "harden", "lifesteal"] + list(statuses) + sorted(used):
        row.pop(k, None)
    return True


FAMILIES = (("verb", convert_verb), ("scale", convert_scale), ("bundles", convert_bundles), ("aab", convert_aab),
            ("timing", convert_timing))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--in", dest="src", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--families", default="verb,scale,bundles")
    ap.add_argument("--only", help="comma-separated card names to convert (others untouched)")
    args = ap.parse_args()
    fams = {f.strip() for f in args.families.split(",") if f.strip()}
    only = {n.strip().upper() for n in args.only.split(",")} if args.only else None

    with open(args.src, "rb") as fh:
        data = fh.read()
    bom = data.startswith(b"\xef\xbb\xbf")
    text = data.decode("utf-8-sig")
    rows = json.loads(text)
    spans = object_spans(text)
    assert len(spans) == len(rows), (len(spans), len(rows))
    newline = (chr(13) + NL) if (chr(13) + NL) in text else NL

    counts, log, changed = {}, [], set()
    for i, row in enumerate(rows):
        if only and row.get("action", "").upper() not in only:
            continue
        before = json.dumps(row, sort_keys=True)
        for fam, fn in FAMILIES:
            if fam in fams and fn(row, log):
                counts[fam] = counts.get(fam, 0) + 1
        if json.dumps(row, sort_keys=True) != before:
            changed.add(i)

    out, pos = [], 0
    for i, (a, b) in enumerate(spans):
        out.append(text[pos:a])
        out.append(stj_object(rows[i], 2, newline) if i in changed else text[a:b])
        pos = b
    out.append(text[pos:])
    with open(args.out, "wb") as fh:
        fh.write((b"\xef\xbb\xbf" if bom else b"") + "".join(out).encode("utf-8"))
    print("converted:", counts, "cards changed:", len(changed))
    for line in log:
        print("  " + line)


if __name__ == "__main__":
    sys.exit(main())
