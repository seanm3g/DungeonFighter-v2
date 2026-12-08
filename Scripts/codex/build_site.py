"""Build the codex artifact site: Documentation/Codex/*.md -> <out>/pages.json, plus a copy of index.html.

Usage: python Scripts/codex/build_site.py <out_dir>
Publish <out_dir>/index.html with pages.json beside it to the codex artifact.
Also writes Documentation/Codex/llms.txt (index of raw GitHub links) and llms-full.txt (every page in one file)
so other people's agents can read the codex once main is pushed.
"""
import json, os, re, sys

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
OUT = sys.argv[1]
DOC = os.path.join(REPO, 'Documentation')
CODEX = os.path.join(DOC, 'Codex')
EXTRA = []

SECTION_ORDER = ['01-game-flow', '02-combat', '03-rules', '04-cards', '05-heroes', '06-items', '07-world',
                 '08-ui', '09-data-and-config', '10-tools', '11-onchain']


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


# Agent-readable copies (llms.txt convention), written into the repo so GitHub serves them as plain text.
# The artifact link only serves a JS viewer shell to fetchers; these raw files are what agents read.
RAW = 'https://raw.githubusercontent.com/seanm3g/DungeonFighter-v2/main/'
path_of = {ids[f.lower()]: f for f in files}


def raw_url(pid):
    return RAW + os.path.relpath(path_of[pid], REPO).replace('\\', '/')


def summary(md):
    """First sentence of the first prose paragraph after the page's # title."""
    lines, seen_title, para = md.split('\n'), False, []
    for line in lines:
        s = line.strip()
        if not seen_title:
            seen_title = line.startswith('# ')
            continue
        if not s:
            if para: break
            continue
        if s.startswith(('#', '>', '|', '```', '-', '*', '<')) or s[:1].isdigit():
            if para: break
            continue
        para.append(s)
    s = re.sub(r'\[([^\]]*)\]\([^)]*\)', r'\1', ' '.join(para)).replace('`', '').replace('**', '')
    m = re.match(r'(.+?[.!?])(\s|$)', s)
    s = m.group(1) if m else s
    return s if len(s) <= 200 else s[:197].rsplit(' ', 1)[0] + '...'


index = ['# Demon Fighter Codex', '',
         '> Design and code reference for Demon Fighter (repo DungeonFighter-v2), a .NET 8 / Avalonia dungeon-crawler '
         'with combo-strip combat, a card/rule language, material sets and generated loot. '
         'Every page below is plain Markdown; fetch the ones that match the question.', '',
         f'- Whole codex in one file (large, ~{sum(len(p["md"]) for p in pages) // 1000}k characters): {RAW}Documentation/Codex/llms-full.txt',
         '- Start with the overview, then the section README, then the subsystem page. GLOSSARY.md defines terms.', '']
for p in pages:
    if p['level'] == 'L1' or p['id'] == 'home':
        index += ['', f'## {p["title"]}' if p['id'] != 'home' else '## Overview']
    line = f'- [{p["title"]}]({raw_url(p["id"])})'
    s = summary(open(path_of[p['id']], encoding='utf-8').read())
    index.append(line + (f': {s}' if s else ''))
llms = os.path.join(CODEX, 'llms.txt')
with open(llms, 'w', encoding='utf-8', newline='\n') as fh:
    fh.write('\n'.join(index) + '\n')

full = ['# Demon Fighter Codex (full text)', '',
        f'All {len(pages)} codex pages in reading order. Each page starts with a "Source:" line naming its file in the '
        'repo; relative links inside a page are relative to that file.', '']
for p in pages:
    full += ['', '=' * 80, f'Source: {os.path.relpath(path_of[p["id"]], REPO).replace(chr(92), "/")}', '=' * 80, '',
             open(path_of[p['id']], encoding='utf-8').read().strip(), '']
with open(os.path.join(CODEX, 'llms-full.txt'), 'w', encoding='utf-8', newline='\n') as fh:
    fh.write('\n'.join(full) + '\n')
print('llms.txt + llms-full.txt written to', os.path.relpath(CODEX, REPO))
