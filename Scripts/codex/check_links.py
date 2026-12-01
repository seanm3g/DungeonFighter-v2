"""Check Documentation/Codex: every link resolves inside the codex, and no page names implementation code.

Usage: python Scripts/codex/check_links.py
Prints MISSING / ANCHOR / OUTSIDE for links, CODE for forbidden implementation terms, and NAME for backticked
CamelCase identifiers that are not known data set names (review those by hand). Exit 1 on any link or CODE error.
"""
import os, re, sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'Documentation', 'Codex'))
LINK = re.compile(r'(?<!!)\[[^\]]*\]\(([^)\s]+)\)')
CODE = re.compile(r'\.cs\b|\bCode/|\bC#|\.NET\b|Avalonia|\bScripts/|\.py\b|\.ps1\b|\.csproj|\bDF\.exe|\bnamespace\b|'
                  r'\bsingleton\b|\bfacade\b', re.I)
NAME = re.compile(r'`([A-Z][a-z0-9]+(?:[A-Z][a-z0-9]+)+)(?:\.[A-Za-z]+)?`')
# Data set names (content moves to the rewrite as data) are allowed in backticks.
DATA_SETS = {'ItemMods', 'RarityTable', 'TierDistribution', 'MaterialBuilds', 'StartingGear', 'EnemyActions',
             'EnemyPrefixes', 'EnemyAffixes', 'RoomAffixes', 'EnvironmentalActions', 'TravelEvents', 'SkillTrees',
             'ActionAliases', 'BaseModifiers', 'PrefixMaterialQuality', 'StatBonuses', 'ColorCodes', 'ColorTemplates',
             'KeywordColorGroups', 'ColorConfiguration', 'ColorPalette', 'GeneralSettings', 'PatchProfile',
             'ShippedPatchDefaults', 'TextDelayConfig', 'TitleAnimationConfig', 'UIConfiguration', 'FlavorText',
             'StatusAffinities', 'ModificationTables', 'ClassActions', 'SheetsConfig', 'SheetsPushConfig',
             'CombatDelayConfig', 'ModTradeActions', 'KeywordColors'}


def anchors(path):
    out, in_code = set(), False
    for line in open(path, encoding='utf-8'):
        if line.lstrip().startswith('```'):
            in_code = not in_code
            continue
        m = None if in_code else re.match(r'^(#{1,6})\s+(.*)', line)
        if m:
            out.add(re.sub(r'[^\w\- ]', '', m.group(2).strip().lower()).replace(' ', '-'))
    return out


errors = warnings = total = 0
for dp, _, fn in os.walk(ROOT):
    for f in sorted(fn):
        if not f.endswith('.md'):
            continue
        p = os.path.join(dp, f)
        rel = os.path.relpath(p, ROOT)
        in_code = False
        for i, line in enumerate(open(p, encoding='utf-8'), 1):
            if line.lstrip().startswith('```'):
                in_code = not in_code
            for m in ([] if f == 'CONVENTIONS.md' else CODE.finditer(line)):
                errors += 1
                print(f'CODE    {rel}:{i}: {m.group(0)!r}: {line.strip()[:110]}')
            for m in NAME.finditer(line):
                if m.group(1) not in DATA_SETS:
                    warnings += 1
                    print(f'NAME    {rel}:{i}: {m.group(1)}')
            if in_code:
                continue
            for m in LINK.finditer(line):
                href = m.group(1)
                total += 1
                if href.startswith(('http://', 'https://', 'mailto:')):
                    errors += 1
                    print(f'OUTSIDE {rel}:{i} -> {href}')
                    continue
                path, _, anchor = href.partition('#')
                target = os.path.normpath(os.path.join(dp, path)) if path else p
                if not target.startswith(ROOT):
                    errors += 1
                    print(f'OUTSIDE {rel}:{i} -> {href}')
                elif not os.path.exists(target):
                    errors += 1
                    print(f'MISSING {rel}:{i} -> {href}')
                elif anchor and target.endswith('.md') and anchor not in anchors(target):
                    errors += 1
                    print(f'ANCHOR  {rel}:{i} -> {href}')
print(f'{total} links, {errors} errors, {warnings} names to review')
sys.exit(1 if errors else 0)
