"""Build the codex artifact site: Documentation/Codex/*.md -> <out>/pages.json, plus a copy of index.html.

Usage: python Scripts/codex/build_site.py <out_dir>
Publish <out_dir>/index.html with pages.json beside it to the codex artifact.
"""
import json, os, re, sys

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT = sys.argv[1]
DOC = os.path.join(REPO, 'Documentation')
CODEX = os.path.join(DOC, 'Codex')
EXTRA = []

SECTION_ORDER = ['01-game-flow', '02-combat', '03-rules', '04-cards', '05-heroes', '06-items', '07-world',
                 '08-ui', '09-data-and-config', '10-tools']


def page_id(path):
    rel = os.path.relpath(path, CODEX).replace('\\', '/')
    if rel.startswith('..'):
        return 'ref-' + os.path.basename(path)[:-3].lower().replace('_', '-')
    rel = rel[:-3]
    if rel == 'README':
        return 'home'
    if rel.endswith('/README'):
        rel = rel[:-7]
    return rel.lower().replace('/', '-')


files = []
for dp, _, fn in os.walk(CODEX):
    for f in fn:
        if f.endswith('.md'):
            files.append(os.path.normpath(os.path.join(dp, f)))
files += [os.path.normpath(os.path.join(DOC, e)) for e in EXTRA]
ids = {f.lower(): page_id(f) for f in files}

link_re = re.compile(r'(?<!!)\[([^\]]*)\]\(([^)\s]+)\)')


def rewrite(md, path):
    out, in_code = [], False
    d = os.path.dirname(path)
    for line in md.split('\n'):
        if line.lstrip().startswith('```'):
            in_code = not in_code
            out.append(line); continue
        if in_code:
            out.append(line); continue

        def sub(m):
            text, href = m.group(1), m.group(2)
            if href.startswith(('http://', 'https://')):
                return m.group(0)
            p, _, anchor = href.partition('#')
            target = os.path.normpath(os.path.join(d, p)) if p else path
            key = target.lower()
            if key in ids:
                h = '#' + ids[key] + ('--' + anchor if anchor else '')
                return f'[{text}]({h})'
            print('UNLINKED', os.path.relpath(path, CODEX), href)
            return text
        out.append(link_re.sub(sub, line))
    return '\n'.join(out)


def title_of(md, fallback):
    for line in md.split('\n'):
        if line.startswith('# '):
            return line[2:].strip()
    return fallback


pages = []
for f in files:
    md = open(f, encoding='utf-8').read()
    pid = ids[f.lower()]
    rel = os.path.relpath(f, CODEX).replace('\\', '/')
    if pid == 'home':
        section, level = '', 'L0'
    elif pid.startswith('ref-'):
        section, level = 'ref', 'L3'
    elif '/' not in rel:
        section, level = '', 'L0'
    else:
        section = rel.split('/')[0]
        level = 'L1' if rel.endswith('/README.md') else 'L2'
    pages.append({'id': pid, 'title': title_of(md, pid), 'section': section, 'level': level,
                  'md': rewrite(md, f)})


PAGE_ORDER = {}
for line in open(os.path.join(CODEX, 'CONVENTIONS.md'), encoding='utf-8'):
    m = re.match(r'\| \[(\d\d-[a-z-]+)\]\([^)]*\) \| (.*) \|$', line.strip())
    if m:
        PAGE_ORDER[m.group(1)] = re.findall(r'`([a-z-]+)\.md`', m.group(2))


def sort_key(p):
    if p['id'] == 'home': return (0, 0, 0)
    if p['section'] in SECTION_ORDER:
        if p['level'] == 'L1':
            return (1, SECTION_ORDER.index(p['section']), -1)
        slug = p['id'][len(p['section']) + 1:]
        order = PAGE_ORDER.get(p['section'], [])
        return (1, SECTION_ORDER.index(p['section']), order.index(slug) if slug in order else 99)
    if p['section'] == 'ref': return (2, 0, 0 if 'rule' in p['id'] else 1)
    return (3, 0, 0 if p['id'] == 'glossary' else 1)


pages.sort(key=sort_key)
os.makedirs(OUT, exist_ok=True)
with open(os.path.join(OUT, 'pages.json'), 'w', encoding='utf-8') as fh:
    import datetime
    json.dump({'updated': datetime.date.today().isoformat(), 'pages': pages}, fh, ensure_ascii=False)
print(len(pages), 'pages', os.path.getsize(os.path.join(OUT, 'pages.json')) // 1024, 'KB')
import shutil
shutil.copyfile(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'index.html'), os.path.join(OUT, 'index.html'))
