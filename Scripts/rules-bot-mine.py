#!/usr/bin/env python3
"""Mine the rules bot's priority lists from smart-bot DUNGEONSIM shards (dungeon-sim.py --keep folders).

The rules bot (DUNGEONSIM --bot rules) makes no simulated decisions: it learns skills in the order the smart bot
tends to learn them, fills its strip from the actions the smart bot tends to run, and builds class sets by rule.
Re-mine after a change that moves smart-bot picks (skill tree, actions, classes), then re-check the pairing:

  python Scripts/dungeon-sim.py --bot smart --levels 20,35,50,75 --keep <dir>   (smart bot, writes shard rows)
  python Scripts/rules-bot-mine.py <dir> [<dir> ...]                        (writes GameData/TuningProfiles/rules-bot.json)
"""
import argparse, collections, glob, json, os, statistics

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ap = argparse.ArgumentParser()
ap.add_argument('dirs', nargs='+', help='folders of DUNGEONSIM shard JSON (smart bot)')
ap.add_argument('--out', default=os.path.join(ROOT, 'GameData', 'TuningProfiles', 'rules-bot.json'))
ap.add_argument('--min-share', type=float, default=0.25, help='skill picks made in fewer runs than this go last')
ap.add_argument('--all-fights', action='store_true', help='mine every fight strip, not only the first per dungeon (small samples)')
ap.add_argument('--actions-only', action='store_true', help='write only the card lists (a card set rules-bot.json keeps the base skill orders)')
A = ap.parse_args()

skill_pos = collections.defaultdict(lambda: collections.defaultdict(list))   # class -> token -> [normalized index]
skill_runs = collections.Counter()
action_uses = collections.defaultdict(collections.Counter)                   # class -> action -> strips holding it
action_pos = collections.defaultdict(lambda: collections.defaultdict(list))
sources = []
def mine_strip(cls, r, strip):
    for i, a in enumerate(strip):
        action_uses[cls][a] += 1
        action_pos[cls][a].append(i / max(1, len(strip)))


for d in A.dirs:
    for f in sorted(glob.glob(os.path.join(d, '*.json'))):
        data = json.load(open(f, encoding='utf-8-sig'))
        if data.get('Bot') != 'smart':
            continue
        sources.append(os.path.basename(f))
        for m in data.get('Milestones', []):
            learned = m.get('SkillsLearned') or []
            if len(learned) < 2:
                continue
            cls = m.get('Class') or data['Outcomes'][0]['Class']
            skill_runs[cls] += 1
            seen = collections.Counter()
            for i, node in enumerate(learned):
                seen[node] += 1
                skill_pos[cls][f'{node}#{seen[node]}'].append(i / len(learned))
        for r in data.get('Fights', []):
            if r.get('FightInDungeon') != 1 and not A.all_fights:
                continue
            strip = r.get('Strip') or []
            # Strip picks shift with level: mine per class and per "Class@Level" (the bot uses the closest level).
            for cls in (r['Class'], f"{r['Class']}@{data.get('Level', 0)}"):
                mine_strip(cls, r, strip)

out = {'description': 'Rules-bot priority lists mined from smart-bot DUNGEONSIM runs by Scripts/rules-bot-mine.py.',
       'sources': len(sources), 'skillOrder': {}, 'actionPriority': {}, 'actionOrder': {}}
for cls, tokens in skill_pos.items():
    runs = skill_runs[cls]
    common = [t for t, v in tokens.items() if len(v) >= A.min_share * runs]
    rare = [t for t, v in tokens.items() if len(v) < A.min_share * runs]
    order = sorted(common, key=lambda t: statistics.mean(tokens[t])) + sorted(rare, key=lambda t: -len(tokens[t]))
    out['skillOrder'][cls] = [t.split('#')[0] for t in order]
for cls, uses in action_uses.items():
    out['actionPriority'][cls] = [a for a, _ in uses.most_common()]
    out['actionOrder'][cls] = {a: round(statistics.mean(v), 3) for a, v in action_pos[cls].items()}
if A.actions_only:
    out.pop('skillOrder')
    out['description'] = 'Card lists for this card set, mined from smart-bot DUNGEONSIM runs on it by Scripts/rules-bot-mine.py --actions-only.'
json.dump(out, open(A.out, 'w', encoding='utf-8'), indent=2)
print(f'{len(sources)} shard files -> {A.out}')
for cls in sorted(out.get('skillOrder') or out['actionPriority']):  # per-level strip keys (Class@L) are in actionPriority only
    print(f"  {cls}: {len((out.get('skillOrder') or {}).get(cls, []))} skill picks, top actions {out['actionPriority'].get(cls, [])[:6]}")
