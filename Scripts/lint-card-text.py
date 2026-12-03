#!/usr/bin/env python3
"""Card text lint (Documentation/CARD_TEXT_STYLE.md): every value in a card's rules shows on its description.

The shipped card set JSON (GameData/CardSets/<id>/Actions.json) is the source of truth since 2026-12-03; the
ground-up generators that used to run this check on build are in Scripts/archive/.

Usage: python Scripts/lint-card-text.py [set id]     (default: ShippedPatchDefaults.json defaultCardSet)
Exit code 1 when a card is missing a value.
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GD = os.path.join(ROOT, "GameData")

# Numbers in a rule line that are conditions or engine words, not values the player reads off the card.
_SILENT_NUMBER = re.compile(r"(SLOTSLEFT=|SLOT=|SLOT:|AFTER |ADVANTAGE |STRIP \w+ |FOR (?:rolls|slots) (?=1\b)|DAMAGE (?=1 PER)|RAMP\b.*)\d+")


def load(path):
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def missing_numbers(line, desc):
    """Values in `line` not shown in `desc` (a conditional upgrade may show its total instead: `-> APPLY bleed 1;
    IF SLOTSLEFT=0 -> APPLY bleed 2` reads `Bleed 1. Close: Bleed 3 instead.`)."""
    if "instead" in desc:
        return []
    shown = set(re.findall(r"\d+", desc))
    out = []
    for n in re.findall(r"\d+", _SILENT_NUMBER.sub("", line or "")):
        if n not in shown and n not in out:
            out.append(n)
    return out


def main():
    set_id = sys.argv[1] if len(sys.argv) > 1 else load(os.path.join(GD, "ShippedPatchDefaults.json"))["defaultCardSet"]
    cards = load(os.path.join(GD, "CardSets", set_id, "Actions.json"))
    bad = 0
    for c in cards:
        if "enemy" in str(c.get("tags", "")):
            continue
        for miss in missing_numbers(c.get("rules", ""), c.get("description", "")):
            print(f"{c.get('action')}: description lacks {miss} from its rules")
            bad += 1
    print(f"{set_id}: {len(cards)} cards, {bad} missing values")
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
