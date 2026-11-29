#!/usr/bin/env python3
"""
Material currencies -> material triggers (2026-11-29, Documentation/RULE_WIRING.md).

Currencies (RAGE, GRAZE, ...) are off by default (combat.materialCurrencies); a material now gives its gear a trigger
(ONMATERIAL). This rewrites rule lines that read or pay a currency onto the currency's own trigger event, so the content
keeps working:

  ONCASH:RAGE -> X PER SPENT      ->  ONTAKEHIT -> X                (one unit was earned per take-hit)
  ONCASH:RAGE -> X                ->  ONTAKEHIT EVERY 3 -> X        (every firing for once-a-fight events)
  ONSTOREFULL:RAGE -> X           ->  ONTAKEHIT EVERY 5 -> X        (EVERY 2 for once-a-fight events)
  IF RAGE>=n                      ->  IF COUNT:ONTAKEHIT>=n          (times the trigger fired this fight)
  PER RAGE [d]                    ->  PER COUNT:ONTAKEHIT [d]
  E -> ADD GRAZE n (items, skills; E and the trigger both combat events, E different)
                                  ->  E -> COUNTAS ONCRITICAL        (E also counts as that trigger)
  any other mint (cards, hub events, the trigger itself)
                                  ->  -> GRANT DAMAGE 10n% FOR rolls 1 (5% for a share of the event)

Fractional per-unit amounts on ADD / APPLY become EVERY k with 1 unit. Run from the repo root:

  python Scripts/migrate-currencies-to-triggers.py [--dry-run] [--gamedata GameData]
"""
import argparse
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

CURRENCY_EVENT = {
    "RAGE": "ONTAKEHIT", "CRISIS": "ONHEALTHTHRESHOLD", "TRIUMPH": "ONCOMBOEND",
    "BEAT": "ONTURN", "DRAG": "ONSLOW", "STREAK": "ONCONSECUTIVEATTACK",
    "GRAZE": "ONCRITICAL", "SWING": "ONATTACK", "TROPHY": "ONKILL",
    "CHAIN": "ONCOMBO", "LENS": "ONFOCUS", "CONTACT": "ONCONNECT",
    "GRIT": "ONCONNECT", "ENIGMA": "ONTURN", "ODDITY": "ONFIRSTHIT", "OMEN": "ONAFTERMISS",
    "KINDLING": "ONODD", "FRAY": "ONTAKEHIT",
}
KW = "|".join(CURRENCY_EVENT)
# Fights run about 8 hero actions: a cash was every ~3 units, a store full at 10. Events that fire about once a fight
# (a first hit, a kill, a threshold) keep the effect on every firing.
RARE_EVENTS = {"ONFIRSTHIT", "ONKILL", "ONHEALTHTHRESHOLD", "ONCOMBOEND", "ONAFTERMISS", "ONSLOW"}
FULL_EVERY, FULL_EVERY_RARE = 5, 2
CASH_EVERY, CASH_EVERY_RARE = 3, 0


def combat_events():
    """Tokens of the combat-pipeline events (TriggerEvents entries without emitted: false)."""
    path = os.path.join(ROOT, "Code", "Combat", "Events", "TriggerEvents.cs")
    out = set()
    for line in open(path, encoding="utf-8-sig"):
        m = re.match(r'\s*new\("([A-Z]+)"', line)
        if m and "emitted: false" not in line:
            out.add(m.group(1))
    return out


COMBAT = combat_events()


def fmt(x):
    return str(int(x)) if abs(x - round(x)) < 1e-9 else f"{x:.2f}".rstrip("0").rstrip(".")


def migrate_part(part, owner):
    """One rule line; owner = card / item / skill. Returns (new line, changed)."""
    p = part.strip()
    if "->" not in p:
        return part, False
    left, right = [s.strip() for s in p.split("->", 1)]
    orig = p
    lt = left.split()
    if not lt:
        return part, False
    head = lt[0].upper()
    every = None
    per_spent = False

    m = re.match(rf"^(ONCASH|ONSTOREFULL):({KW})$", head)
    if m:
        ev = CURRENCY_EVENT[m.group(2)]
        rare = ev in RARE_EVENTS
        if m.group(1) == "ONSTOREFULL":
            every = FULL_EVERY_RARE if rare else FULL_EVERY
        elif re.search(r"\bPER SPENT\b", right):
            per_spent = True
            right = re.sub(r"\s*\bPER SPENT\b(\s+\d+)?", "", right).strip()
        else:
            every = (CASH_EVERY_RARE if rare else CASH_EVERY) or None
        lt[0] = ev
        head = ev

    # Conditions and PER on a currency -> the trigger's tally.
    left_s = " ".join(lt)
    left_s = re.sub(rf"\b(NOT\s+)?({KW})(>=|<=|>|<|=)", lambda mm: (mm.group(1) or "") + "COUNT:" + CURRENCY_EVENT[mm.group(2)] + mm.group(3), left_s)
    right = re.sub(rf"\bPER (SELF )?({KW})\b", lambda mm: "PER COUNT:" + CURRENCY_EVENT[mm.group(2)], right)

    # Fractional per-unit ADD / APPLY after PER SPENT is dropped: EVERY k with 1 unit.
    if per_spent:
        fm = re.match(r"^(ADD|APPLY)\s+(\S+)\s+(\d*\.\d+)$", right)
        if fm and float(fm.group(3)) < 1:
            k = max(2, round(1 / float(fm.group(3))))
            right = f"{fm.group(1)} {fm.group(2)} 1"
            every = k

    # Mints.
    mm = re.match(rf"^(ADD|MINT)\s+({KW})\s+(\S+)(.*)$", right)
    if mm:
        target_ev = CURRENCY_EVENT[mm.group(2)]
        amount_raw = mm.group(3)
        src = head.split(":")[0]
        if owner in ("item", "skill") and src in COMBAT and target_ev in COMBAT and src != target_ev:
            right = f"COUNTAS {target_ev}"
            every = None  # aliases ignore gates
            left_s = re.sub(r"\s+EVERY\s+\d+", "", left_s)
        else:
            pct = amount_raw.endswith("%")
            try:
                n = float(amount_raw.rstrip("%"))
            except ValueError:
                n = 1
            dmg = 5 if pct else max(5, round(10 * n))
            rest = mm.group(4)
            right = f"GRANT DAMAGE {fmt(dmg)}% FOR rolls 1{rest}"

    if every:
        lt2 = left_s.split()
        # EVERY goes right after the event (gates come before IF).
        lt2.insert(1, f"EVERY {every}")
        left_s = " ".join(lt2)
    new = f"{left_s} -> {right}"
    lead = part[: len(part) - len(part.lstrip())]
    return (lead + new, new != orig)


def migrate_text(text, owner):
    if not isinstance(text, str) or "->" not in text or not re.search(rf"\b({KW})\b", text):
        return text, 0
    parts = text.split(";")
    changed = 0
    out = []
    for part in parts:
        new, ch = migrate_part(part, owner)
        out.append(new)
        changed += ch
    return ";".join(out), changed


def load(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def save(path, data):
    with open(path, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=2, ensure_ascii=False)
        f.write("\n")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--gamedata", default=os.path.join(ROOT, "GameData"))
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    gd = a.gamedata
    report = []

    def visit(path, owner, fields):
        if not os.path.exists(path):
            return
        data = load(path)
        total = 0

        def walk(o):
            nonlocal total
            if isinstance(o, dict):
                for k, v in list(o.items()):
                    if k in fields and isinstance(v, str):
                        new, ch = migrate_text(v, owner)
                        if ch:
                            report.append((os.path.relpath(path, gd), v, new))
                            o[k] = new
                            total += ch
                    else:
                        walk(v)
            elif isinstance(o, list):
                for x in o:
                    walk(x)

        walk(data)
        if total and not a.dry_run:
            save(path, data)

    visit(os.path.join(gd, "SkillTrees.json"), "skill", {"crossWire"})
    visit(os.path.join(gd, "Modifications.json"), "item", {"crossWire", "CrossWire"})
    visit(os.path.join(gd, "Actions.json"), "card", {"rules"})
    sets = os.path.join(gd, "CardSets")
    if os.path.isdir(sets):
        for d in sorted(os.listdir(sets)):
            visit(os.path.join(sets, d, "Actions.json"), "card", {"rules"})
            visit(os.path.join(sets, d, "Modifications.json"), "item", {"crossWire", "CrossWire"})
    for f, old, new in report:
        print(f"{f}\n  - {old}\n  + {new}")
    print(f"\n{len(report)} lines {'would change' if a.dry_run else 'changed'}")


if __name__ == "__main__":
    sys.exit(main())
