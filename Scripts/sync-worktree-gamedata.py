"""Copy the gitignored GameData files a worktree needs from the main checkout.

Balance patches, PatchProfile.json and GeneralSettings.json are gitignored, so a new worktree or clone has only the
tracked ones. An overlay patch ("base": "<name>") whose base chain is missing fails to load (the game then runs on
default values, and tool runs stop). This copies, from the main checkout into this checkout:

  - PatchProfile.json and GeneralSettings.json when this checkout has none,
  - the active balance patch and its whole "base" chain,
  - with --all, every patch file under GameData/Patches this checkout lacks.

Existing files are never overwritten; a file that differs from the main checkout is reported.

  python Scripts/sync-worktree-gamedata.py [--all] [--patch NAME] [--main PATH] [--dry-run]
"""
import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent.parent


def main_checkout() -> Path:
    # git-common-dir is the main checkout's .git for every worktree.
    out = subprocess.run(["git", "rev-parse", "--path-format=absolute", "--git-common-dir"],
                         cwd=HERE, capture_output=True, text=True, check=True).stdout.strip()
    return Path(out).parent


def load(path: Path) -> dict:
    return json.loads(path.read_text(encoding="utf-8-sig"))


def copy(src: Path, dst: Path, dry: bool, log: list) -> None:
    rel = dst.relative_to(HERE)
    if dst.exists():
        if dst.read_bytes() != src.read_bytes():
            log.append(f"differs (kept): {rel}")
        return
    log.append(f"copy: {rel}")
    if not dry:
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst)


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--main", type=Path, help="main checkout (default: from git)")
    ap.add_argument("--patch", help="balance patch whose chain to copy (default: the main checkout's active one)")
    ap.add_argument("--all", action="store_true", help="also copy every patch file this checkout lacks")
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()

    main_root = (a.main or main_checkout()).resolve()
    if main_root == HERE:
        print("This is the main checkout; nothing to sync.")
        return 0
    src_gd, dst_gd = main_root / "GameData", HERE / "GameData"
    log: list = []

    for name in ("PatchProfile.json", "GeneralSettings.json"):
        if (src_gd / name).exists():
            copy(src_gd / name, dst_gd / name, a.dry_run, log)

    balance = Path("Patches") / "Balance"
    patch = a.patch or load(src_gd / "PatchProfile.json").get("activeBalancePatch")
    seen: list = []
    while patch and patch not in seen:
        seen.append(patch)
        rel = balance / f"{patch}.json"
        if not (src_gd / rel).exists() and (src_gd / balance / "archive" / f"{patch}.json").exists():
            rel = balance / "archive" / f"{patch}.json"  # retired patches live in archive/
        src = src_gd / rel
        if not src.exists():
            print(f"main checkout has no {balance / (patch + '.json')}", file=sys.stderr)
            return 1
        copy(src, dst_gd / rel, a.dry_run, log)
        patch = load(src).get("base")

    if a.all:
        for src in sorted((src_gd / "Patches").rglob("*.json")):
            copy(src, dst_gd / src.relative_to(src_gd), a.dry_run, log)

    print("\n".join(log) if log else "Up to date.")
    print(f"Patch chain: {' -> '.join(seen)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
