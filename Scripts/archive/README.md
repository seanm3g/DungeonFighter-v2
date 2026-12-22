# Archived scripts

Kept for history; not part of any current workflow.

- `groundup-gen-classes.py`, `groundup-gen-shared.py`, `groundup-gen-doc.py`, `build-groundup-set.py` (archived 2026-12-03):
  generated the `groundup-2026-11-29` card set from drafts (now `Documentation/archive/groundup/`). The shipped set has
  been hand-edited since (12-03 class-parity pass), so the generators no longer reproduce it. Edit
  `GameData/CardSets/groundup-2026-11-29/*.json` directly and run `python Scripts/lint-card-text.py`.
  Paths inside these scripts still point at the old locations; do not run them against the shipped set.
- `dungeon-calibrate.py` (archived 2026-12-22): solved `enemySystem.dungeonScale`, the per-theme enemy damage / HP
  multiplier. The game no longer reads that knob, so running it has no effect.
