"""Write Documentation/Codex/06-items/affix-keywords.md: every item affix keyword, from the mod data.

Usage: python Scripts/codex/build_affix_keywords.py
Reads GameData/ItemMods.json, Modifications.json, StatBonuses.json and each card set's ItemMods / Modifications.
Re-run after changing any of them.
"""
import json, os, re

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
GD = os.path.join(REPO, 'GameData')
OUT = os.path.join(REPO, 'Documentation', 'Codex', '06-items', 'affix-keywords.md')
UNCANNY = 'Uncanny'


def load(*p):
    with open(os.path.join(GD, *p), encoding='utf-8') as f:
        return json.load(f)


def families(d):
    return d['families'] if isinstance(d, dict) else d


def esc(s):
    return str(s).replace('|', '\\|')


def num(v, integer):
    if integer or float(v).is_integer():
        return str(int(round(v)))
    return (f'{v:.2f}' if abs(v) < 1 else f'{v:.1f}').rstrip('0').rstrip('.')


def rng(t, integer):
    lo, hi = num(t['min'], integer), num(t['max'], integer)
    return lo if lo == hi else f'{lo}–{hi}'


def strip_uncanny(k):
    return re.sub(r'\b' + UNCANNY + r'\s+', '', k).strip()


mods = {m['Name']: m for m in load('Modifications.json')}
base = families(load('ItemMods.json'))
by_name = {f['family']: f for f in base}
LEVELS = [1, 6, 14, 25, 40, 60, 80]


def main_tiers(f):
    return [t for t in f['tiers'] if t.get('maxRarity') != 'Common']


def uncanny_check(f):
    """Every Common-only tier must be its main tier's keyword with 'Uncanny' inserted."""
    mains = {t['level']: t['keyword'] for t in main_tiers(f)}
    for t in f['tiers']:
        if t.get('maxRarity') == 'Common':
            k = t['keyword']
            assert UNCANNY in k and strip_uncanny(k) == mains.get(t['level']), (f['family'], k)
    return any(t.get('maxRarity') == 'Common' for t in f['tiers'])


def effect(f):
    if f['kind'] == 'stat':
        return f.get('description', '').replace('{n}', 'n')
    if f['kind'] == 'hybrid':
        return ' + '.join(f.get('parts', []))
    if f['kind'] == 'slots':
        return '+1 combo strip slot'
    m = mods.get(f.get('template', ''), {})
    cw = m.get('crossWire')
    if cw:
        return f'`{cw}`'
    return m.get('Effect', f.get('template', ''))


def split_pattern(words):
    """Shared leading / trailing words of a ladder: ('of …', ['Brawn', ...]). Never empties a cell."""
    toks = [w.split() for w in words]
    lead = 0
    while all(len(t) > lead + 1 for t in toks) and len({t[lead] for t in toks}) == 1:
        lead += 1
    tail = 0
    while all(len(t) > lead + tail + 1 for t in toks) and len({t[-1 - tail] for t in toks}) == 1:
        tail += 1
    if not lead and not tail:
        return '', words
    t0 = toks[0]
    pat = ' '.join(t0[:lead] + ['…'] + (t0[len(t0) - tail:] if tail else []))
    return pat, [' '.join(t[lead:len(t) - tail]) for t in toks]


def keyword_row(f):
    ts = {t['level']: t for t in main_tiers(f)}
    present = [l for l in LEVELS if l in ts]
    pat, cut = split_pattern([ts[l]['keyword'] for l in present])
    by = dict(zip(present, cut))
    cells = [esc(by[l]) if l in by else '—' for l in LEVELS]
    return '| ' + ' | '.join([f"**{esc(f['family'])}**", f'*{esc(pat)}*' if pat else ''] + cells) + ' |'


def rolls(f):
    mt = main_tiers(f)
    integer = f.get('integer', False)
    return [rng(mt[0], integer), rng(mt[-1], integer)]


def effect_table(fams, extra=None):
    """Family | Effect | [extra cols] | Lowest tier | Highest tier."""
    extra = extra or []
    out = ['| Family | Effect | ' + ''.join(h + ' | ' for h, _ in extra) + 'Lowest tier | Highest tier |',
           '|---|---|' + '---|' * len(extra) + '--:|--:|']
    for f in fams:
        out.append('| ' + ' | '.join([f"**{esc(f['family'])}**", esc(effect(f))] + [fn(f) for _, fn in extra] + rolls(f)) + ' |')
    return out


def keyword_table(fams):
    out = ['| Family | Reads | ' + ' | '.join(f'L{l}' for l in LEVELS) + ' |',
           '|---|---|' + '---|' * len(LEVELS)]
    return out + [keyword_row(f) for f in fams]


def section(fams, extra=None):
    """The effect table, then the keyword ladder."""
    lines.extend(effect_table(fams, extra))
    lines.append('')
    lines.append('Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):')
    lines.append('')
    lines.extend(keyword_table(fams))


def pick(pred):
    return [f for f in base if pred(f)]


lines = []
w = lines.append

uncanny_fams = [f['family'] for f in base if uncanny_check(f)]
assert set(uncanny_fams) == {f['family'] for f in base if f['pool'] == 'stat' and f['family'] != 'Quality'}, 'update the Uncanny sentence'

w('[Codex](../README.md) › [Items](README.md) › Affix keywords')
w('')
w('# Affix keywords')
w('')
w('Every keyword an item line can carry. A mod family is a ladder of tiers; each tier has its own keyword, which is')
w("the line's name on the tooltip and, for the item's best prefix and best suffix, a word in the item's name. This page")
w('lists every tier keyword of every family, base data and card sets.')
w('')
w('**Zoom out:** [Items](README.md) · **Related:** [base-modifiers-and-lines.md](base-modifiers-and-lines.md),')
w('[item-generation.md](item-generation.md), [materials-and-sets.md](materials-and-sets.md),')
w('[../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md)')
w('')
w('## Design intent')
w('')
w('- Every family tier has its own name (2026-11-15), so the keyword alone tells the player the family and the tier.')
w('- Tier words climb with item level on one shared ladder: L1, 6, 14, 25, 40, 60, 80 (Quality has its own).')
w('- Common-only "Uncanny" tiers are the high rolls only a Common can get; the word marks the line, not a new family.')
w('')
w('## How it works')
w('')
w('### Reading the tables')
w('')
w('- Each section has two tables. The first says what a family does and the range its lowest and highest tier roll;')
w('  `n` in an effect is the rolled value. The second is the keyword ladder: columns L1 … L80 are the item level a tier')
w('  needs (`level`), and a tier rolls only within the top 3 tier steps the item level reaches (`affinity.tierWindow`).')
w('  *Reads* holds the words every tier of the family shares, so *of …* with **Brawn** reads "of Brawn".')
w('- **Uncanny twins.** ' + str(len(uncanny_fams)) + ' families (every stat-pool family except Quality) carry a')
w('  Common-only twin at each tier: the same keyword with "Uncanny" inserted before the tier word, rolling higher')
w('  values. `Rough` → `Uncanny Rough`; `of Brawn` → `of Uncanny Brawn`; `of the Young Bear` → `of the Uncanny Young')
w('  Bear`. The twins are not repeated below.')
w('- **Item name.** `[Uncanny] [best prefix keyword] [Material] Base [best suffix keyword]`, best = highest tier of that')
w('  affix (first rolled wins ties); an Uncanny line moves one "Uncanny" to the front of the name ("Uncanny Wicked Iron')
w('  Cuirass of the Ox"). Every line still shows on the tooltip under its own keyword.')
w('')

# ---- stat suffixes
w('### Stat suffixes: descriptors (Common items)')
w('')
section(pick(lambda f: f['pool'] == 'stat' and f['affix'] == 'suffix' and f.get('suffixKind') == 'common'))
w('')
w('### Stat suffixes: animals (Uncommon items)')
w('')
section(pick(lambda f: f['pool'] == 'stat' and f['affix'] == 'suffix' and f.get('suffixKind') == 'uncommon'))
w('')
w('Hybrid creatures roll each part at 60% of its range at the same tier (`hybridPartShare`).')
w('')

# ---- stat prefixes
w('### Stat prefixes')
w('')
section(pick(lambda f: f['pool'] == 'stat' and f['affix'] == 'prefix' and f['family'] != 'Quality'))
w('')
q = by_name.get('Quality')
if q:
    w('### Quality')
    w('')
    w('Quality scales the base\'s own stats; its ladder has its own item levels.')
    w('')
    w('| Keyword | Item level |')
    w('|---|---|')
    for t in q['tiers']:
        w(f"| {esc(t['keyword'])} | {t['level']} |")
    w('')

# ---- material prefixes
w('### Material-pool prefixes (rule lines)')
w('')
w('`{n}` in the rule is the rolled value. A family with a materials filter rolls only on those materials.')
w('')
section(pick(lambda f: f['pool'] == 'material'), [('Materials', lambda f: ', '.join(f.get('materials', [])) or 'any')])
w('')

# ---- mechanic suffixes
w('### Mechanic suffixes (poetic phrases, Rare items and up)')
w('')
section(pick(lambda f: f['pool'] == 'mechanic' and f['kind'] != 'slots'))
w('')
for f in pick(lambda f: f['kind'] == 'slots'):
    t = f['tiers'][0]
    w(f"**{esc(f['family'])}**: one tier, keyword `{esc(t['keyword'])}`, item level {t['level']}, +1 combo strip slot.")
    w('')

# ---- card sets
cs_dir = os.path.join(GD, 'CardSets')
w('### Card set families')
w('')
w('A card set adds its families while it is active; a family joins only if no base family has its name.')
w('')
for cs in sorted(os.listdir(cs_dir)):
    p = os.path.join(cs_dir, cs, 'ItemMods.json')
    if not os.path.exists(p):
        continue
    fams = families(load('CardSets', cs, 'ItemMods.json'))
    mp = os.path.join(cs_dir, cs, 'Modifications.json')
    cmods = {m['Name']: m for m in load('CardSets', cs, 'Modifications.json')} if os.path.exists(mp) else {}
    fams = [f for f in fams if f['family'] not in by_name]
    if not fams:
        continue
    w(f'#### {cs} ({len(fams)} families)')
    w('')
    w('| Keyword | Item level | Kind | Materials | Rule |')
    w('|---|--:|---|---|---|')
    for f in fams:
        m = cmods.get(f.get('template', ''), mods.get(f.get('template', ''), {}))
        rule = m.get('crossWire') or m.get('Effect', '')
        rule = f'`{esc(rule)}`' if rule else ''
        integer = f.get('integer', False)
        mats = ', '.join(f.get('materials', [])) or 'any'
        kind = f"{f['pool']} {f['affix']}" + (f" ({f['suffixKind']})" if f.get('suffixKind') else '')
        for t in main_tiers(f):
            kw = f"**{esc(t['keyword'])}**"
            if t['keyword'] != f['family']:
                kw += f" ({esc(f['family'])})"
            if not (t['min'] == t['max'] == 1):
                kw += f", n = {rng(t, integer)}"
            w(f"| {kw} | {t['level']} | {kind} | {mats} | {rule} |")
    w('')

# ---- unused templates
used = {f.get('template') for f in base}
for cs in os.listdir(cs_dir):
    p = os.path.join(cs_dir, cs, 'ItemMods.json')
    if os.path.exists(p):
        used |= {f.get('template') for f in families(load('CardSets', cs, 'ItemMods.json'))}
unused = [m for n, m in mods.items() if n not in used]
w('### Template names no family rolls')
w('')
w('These Modifications rows are not the template of any family, so no new item rolls them under this name. An old save')
w('may still show one.')
w('')
w('| Name | Effect |')
w('|---|---|')
for m in unused:
    w(f"| {esc(m['Name'])} | {m.get('crossWire') and '`' + esc(m['crossWire']) + '`' or m.get('Effect', '')} |")
w('')

w('## System flow')
w('')
w('```mermaid')
w('flowchart LR')
w('    FAM[("ItemMods family")] --> TIER["tier picked by item level"]')
w('    TIER --> KW["keyword"]')
w('    KW --> TT["tooltip line"]')
w('    KW -->|"best prefix / best suffix"| NAME["item name"]')
w('```')
w('')
w('## Data and knobs')
w('')
w('| Data / knob | Holds |')
w('|---|---|')
w('| ItemMods `tiers[].keyword`, `level`, `maxRarity` | the keyword, its item level, Common-only twins |')
w('| Modifications `Name`, `Effect`, `crossWire` | what a `mod` family\'s line does |')
w('| StatBonuses | suffix line templates for `stat` families |')
w('| Card set ItemMods / Modifications | extra families while the set is active |')
w('| `lootSystem.itemGeneration.affinity.tierWindow` | top tier steps that can roll |')
w('')
w('## Connections')
w('')
w('- Reads: [item-generation.md](item-generation.md) (which tier rolls), [materials-and-sets.md](materials-and-sets.md)')
w('  (materials filters).')
w('- Read by: [base-modifiers-and-lines.md](base-modifiers-and-lines.md), [../04-cards/card-sets.md](../04-cards/card-sets.md).')
w('')

with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n'.join(lines))
print('wrote', OUT, len(lines), 'lines;', len(base), 'base families')
