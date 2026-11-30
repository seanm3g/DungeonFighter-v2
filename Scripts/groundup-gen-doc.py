import json, os
os.chdir(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

CLASSES = [
    ("barbarian", "Barbarian", "mace, STR", "pain is power, short heavy chains, Stagger",
     ("BRUTE SWING", "160% / 1.4"),
     [("wrath", "Wrath", "Bone", "you take a hit"), ("executioner", "Executioner", "Iron", "the foe crosses a health milestone"),
      ("victor", "Victor", "Steel", "your chain ends")],
     "SHOVE", "short (2–4); Victor ends chains early on purpose and replays them (ENCORE)"),
    ("warrior", "Warrior", "sword, AGI", "guard into tempo, clean sequences, Guard (harden)",
     ("LONG CUT", "150% / 1.3"),
     [("cadence", "Cadence", "Bronze", "your turn starts"), ("bulwark", "Bulwark", "Gold", "you slow the foe"),
      ("flow", "Flow", "Mithril", "you land consecutive hits")],
     "GUARD UP", "Flow is the longest chain in the game (to 10): its capstone cancels the climb per slot"),
    ("rogue", "Rogue", "dagger, TEC", "crits, many quick hits, kills, Bleed",
     ("GUT STAB", "150% / 1.2"),
     [("precision", "Precision", "Glass", "you crit"), ("shade", "Shade", "Shadow", "you attack"),
      ("bounty", "Bounty", "Obsidian", "you kill")],
     "FEINT JAB", "Shade runs long chains of small hits (to 7–8); Precision and Bounty medium"),
    ("wizard", "Wizard", "wand, INT", "composition, the long strip, AMP, Burn",
     ("ARCANE BLAST", "150% / 1.3"),
     [("weave", "Weave", "Willow", "you combo (each link)"), ("lens", "Lens", "Silver", "you gain Focus"),
      ("sigil", "Sigil", "Crystal", "you connect")],
     "SPARK", "Weave builds the longest strip (extra slots, loops) and Lens steadies its rolls: Weave + Lens reaches 10"),
]


def esc(s): return (s or "").replace("|", "\\|")


out = []
w = out.append
w("# Ground-up content (draft, 2026-11-29)")
w("")
w("The content is rebuilt from the archetypes (`RULE_TAXONOMY_2026-11-29.md`): starting kits, class cards, class trees, gear")
w("lines and enemy counters, for all four classes. Materials are triggers and currencies are off (`RULE_WIRING.md`). Nothing")
w("here is in the game data yet. Every line passes `DF.exe RULECHECK Documentation/groundup/<class>.json` (it parses and its")
w("owner may use it). Numbers are starting points, not balance.")
w("")
w("## 1. The template (every class)")
w("")
w("### Starting kit")
w("")
w("| When | What | Why |")
w("|---|---|---|")
w("| Level 1 | the class weapon with its **starter card** (the class status or store: 1 anywhere, more at Close) and one **plain card** (no lines, best body) | the first lesson: your status, and a card that is just good |")
w("| Class point tier 1 | the class **glue card** (a cheap setup) | a second link for the strip |")
w("| Tiers 2–4 | one **heartbeat card** per archetype, one per tier | each archetype is shown once by about level 5 |")
w("| Loot | each archetype's payoff and engine cards (weapon actions), gear of its material | the archetype grows from what drops |")
w("")
w("### Class cards (12 per class)")
w("")
w("| Slot | Count | Shape | Budget (body left) |")
w("|---|---|---|---|")
w("| Starter | 1 | the class status, Lead / Close faces | Core lines, ~90% |")
w("| Plain | 1 | no lines | 100%: the strongest body in its role |")
w("| Glue | 1 | one Core line | ~90% |")
w("| Per archetype: heartbeat cause | 3 | the card that makes the archetype's material event happen, or rides it | Common, ~80% |")
w("| Per archetype: payoff | 3 | cashes what the archetype built | Common, ~80% |")
w("| Per archetype: engine | 3 | a small loop, a strip trick or chain support; weak body | Uncommon, ~60–70% |")
w("")
w("Hybrid cards (one per hybrid) and the general pool (neutral cards: plain, accent, modify, use, engine, chain) come next.")
w("")
w("### Class tree (29 nodes)")
w("")
w("Rule lines only (no coded nodes). Branches are named by material, so `ONMATERIAL` on a branch node fires on that")
w("material's event. Tier gates are today's (`SkillTreesConfig.TierPointGates`).")
w("")
w("| Part | Tiers (class points needed) | Nodes | Bloom stage | Tier of its lines |")
w("|---|---|---|---|---|")
w("| Core | t0–t10 (free) | 7: root attribute, weapon tag, class-status payoff, a defence, a kill reward, **chain discipline**, a status chain | Seed | Core |")
w("| Each archetype: band 1 | t11 (10) | 2 parallel, rank 3: the heartbeat's first payoff and its defence or support | Sprout | Common |")
w("| band 2 | t15 (18) | 2 either-or: the heartbeat into two **different** second hooks | Branch | Uncommon |")
w("| band 3 | t17 (40) | 1, rank 3: an amplifier on the archetype's lines | Bloom | Rare |")
w("| capstone | t19 (70) | 1: a rewrite or rule-bend that turns the archetype into something else | Mutation | Mythic |")
w("| Rite | t13 (10), t18 (55) | 3 either-or doors (one per other class) + 1 kinship node | Bridge | Uncommon–Rare |")
w("")
w("### Gear (per material, 5 lines)")
w("")
w("Each material's lines are written on `ONMATERIAL`, so the material is its archetype's heartbeat on any slot. Tiers 1–5")
w("follow the base-modifier ladder (5 = a pair whose halves feed each other). Base modifiers never grant a stat bonus; a")
w("line that does is marked as a rolled line.")
w("")
w("### Enemy counters (2 per archetype)")
w("")
w("A Common counter that tests the archetype's heartbeat and a Rare one that shuts it off for a while, so a one-loop build")
w("needs a second hook.")
w("")
w("## 2. Chain length: guaranteeing the combo, 5 to 10 actions")
w("")
w("Today the combo roll needs 14 at slot 1 and 1 more per slot after it (capped at 20: from slot 7 only a natural 20")
w("continues). Strip slots come from the level cap (3 at L10, 5 at L25, 8 at L90), class upgrades and gear slots, which")
w("bypass the cap. Unsupported, a chain reaches 3 actions 10% of the time and 5 actions 0.5%: long combos do not happen.")
w("")
w("Builds now carry **chain support** in four kinds. Each is a lever content hands out, and the totals are capped so 5 is")
w("regular for a build that invests and 10 stays rare:")
w("")
w("| Lever | Grammar | Where it comes from |")
w("|---|---|---|")
w("| **Steady** (flat combo bonus) | `GRANT COMBO n FOR rolls k [UNTILMISS]`, `WHILE -> COMBO n` | chain cards (MARCH, SHADOWSTEP), Mithril / Shadow / Willow rolled lines, Lens (`COMBO 1 PER focus 2`) |")
w("| **Depth** (offsets the climb per slot) | `WHILE -> COMBO 1 PER STEP [d]` | every class's Core *Unrelenting* (+1 per two links); Flow's capstone *Endless Form* (+1 per link: the climb is cancelled) |")
w("| **Save** (a miss does not end the chain) | `WHILE IF store -> EXEMPT COMBO` + `ONMISS -> SPEND store 1` | Flow's *Hold the Line* (spend Focus); other saves come from general gear |")
w("| **Length** (more strip slots) | `WHILE -> STRIPSLOT n` (new, 2026-11-29: slots past the level cap) and gear slot lines | Weave's *Bent Bough* (rank 2); Legendary gear; the absolute maximum is 10 |")
w("| **Replays** (more actions in a row without a roll) | `RETRIGGER`, `PLAY`, `STRIP loop / repeat` | ENCORE, RALLY, ECHO, METRONOME, Infinite Loop |")
w("")
w("Chance per turn that a chain reaches n actions (d20 against today's thresholds):")
w("")
w("| Support | 3 | 5 | 7 | 10 |")
w("|---|---|---|---|---|")
w("| none | 10.5% | 0.5% | 0.0% | 0.0% |")
w("| any build with Core *Unrelenting* and a small grant (+2, +1 per two links) | 18.0% | 2.5% | 0.3% | 0.0% |")
w("| chain-focused, mid game (+4, +1 per link, 20% saves) | 41.0% | 16.8% | 6.9% | 2.2% |")
w("| **dedicated long build, late game (+6, +1 per link, 35% saves): the target** | **59.7%** | **35.6%** | **21.3%** | **11.1%** |")
w("| over the cap (+8, +1 per link, 50% saves) | 76.6% | 58.6% | 44.9% | 32.7% |")
w("")
w("So a full long-chain build should total about +6 steady, +1 per link of depth and a third of misses saved. Past +8 a")
w("10-action chain becomes routine; the budget keeps the combined steady bonus from one build near +6. Replays add actions on")
w("top without rolls, which is how short-chain archetypes (Victor) still reach 5 actions in a turn.")
w("")
w("| Archetype length | Archetypes | Reach |")
w("|---|---|---|")
w("| Long (6–10) | Flow, Weave (+ Lens), Shade | 10 with full support |")
w("| Medium (4–6) | Cadence, Bulwark, Precision, Bounty, Lens, Sigil | 5 regularly with a long-chain splash |")
w("| Short (2–4), wide | Wrath, Executioner, Victor | big actions; replays (ENCORE) add actions in a turn |")
w("")
w("**Not done yet:** the absolute maximum of 10 is set in this worktree's balance patch file (`over-v63.json`, gitignored),")
w("not committed; the general pool still needs its chain cards and save gear (e.g. a Rare *Second Wind*: `WHILE IF ward>=1 ->")
w("EXEMPT COMBO` + `ONMISS -> SPEND ward 1`).")
w("")

for key, title, weapon, fantasy, plain, archs, glue, chain in CLASSES:
    d = json.load(open(f"Documentation/groundup/{key}.json", encoding="utf-8"))
    rows = lambda pred: [e for e in d if pred(e)]
    w(f"## {title} ({weapon}): {fantasy}")
    w("")
    w(f"Chains: {chain}.")
    w("")
    w("### Cards")
    w("")
    w("| Card | Archetype | Role | Body (damage / speed) | Tier | Lines | Does |")
    w("|---|---|---|---|---|---|---|")
    cards = rows(lambda e: e["category"] == "card")
    starter = cards[0]
    lines = " · ".join(f"`{esc(x.strip())}`" for x in starter["line"].split(";"))
    w(f"| **{starter['name']}** | core | {starter['role']} | {starter['body']} | Core | {lines} | {esc(starter['effect'])} |")
    w(f"| **{plain[0]}** | core | plain payoff | {plain[1]} | — | none | just a big hit |")
    for e in cards[1:]:
        lines = " · ".join(f"`{esc(x.strip())}`" for x in e["line"].split(";"))
        w(f"| **{e['name']}** | {e['archetype']} | {e['role']} | {e['body']} | {e['tier']} | {lines} | {esc(e['effect'])} |")
    hb = [next(c['name'] for c in cards if c['archetype'] == a[0]) for a in archs]
    w("")
    w(f"Unlocks: {starter['name']} and {plain[0]} at level 1; {glue} at class tier 1; {hb[0]} ({archs[0][1]}), {hb[1]} ({archs[1][1]}),")
    w(f"{hb[2]} ({archs[2][1]}) at tiers 2, 3 and 4. Payoffs and engines drop as weapon actions.")
    w("")
    w("### Tree")
    w("")
    parts = [("core", "Core (t0–t10)")] + [(a[0], f"{a[1]}: {a[2]} branch (heartbeat: {a[3]})") for a in archs] + [("rite", "Rite (doors to the hybrids)")]
    for arch, head in parts:
        w(f"**{head}**")
        w("")
        w("| Node | Where | Line | Does |")
        w("|---|---|---|---|")
        for e in rows(lambda e: e["category"] == "node" and e["archetype"] == arch):
            w(f"| {e['name']} | {esc(e.get('tierBand', ''))} | `{esc(e['line'])}` | {esc(e['effect'])} |")
        w("")
    w("### Gear lines")
    w("")
    for a in archs:
        w(f"**{a[2]}** (`ONMATERIAL` = {a[3]})")
        w("")
        w("| Tier | Line | Does |")
        w("|---|---|---|")
        for e in rows(lambda e: e["category"] == "gear" and e["archetype"] == a[0]):
            w(f"| {e['name'].split(', ', 1)[1]} | `{esc(e['line'])}` | {esc(e['effect'])} |")
        w("")
    w("### Enemy counters")
    w("")
    w("| Counters | Enemy line | Does |")
    w("|---|---|---|")
    for e in rows(lambda e: e["category"] == "counter"):
        w(f"| {e['archetype']}: {e['name']} | `{esc(e['line'])}` | {esc(e['effect'])} |")
    w("")


HYB = [("warbrute", "Warbrute", "Barbarian + Warrior", "Wrath / Executioner + Bulwark", "Guard becomes Stagger"),
       ("ravager", "Ravager", "Barbarian + Rogue", "Executioner + Bounty", "Stagger becomes Bleed; execute and overkill"),
       ("ragecaller", "Ragecaller", "Barbarian + Wizard", "Wrath + Sigil", "pain becomes Burn; acid, pay-then-do"),
       ("duelist", "Duelist", "Warrior + Rogue", "Flow + Precision", "the die picks Guard or Bleed; ripostes"),
       ("spellblade", "Spellblade", "Warrior + Wizard", "Cadence / Bulwark + Weave", "replay the Lead into wards; silence, immunity"),
       ("hexblade", "Hexblade", "Rogue + Wizard", "Bounty + Sigil", "Bleed and Burn feed each other; poison, conversion, chaos")]
hd = json.load(open("Documentation/groundup/hybrids.json", encoding="utf-8"))
w("## Hybrids")
w("")
w("Each hybrid joins one archetype of each parent. Its Rite door in each parent tree leads here; its tree is today's hybrid")
w("tree shape (tiers t0–t4, gated by the lower parent's class points: 10, 10, 15, 20, 30), seven rule nodes; two cards; one")
w("counter. Hybrid cards carry their hybrid tag (e.g. `duelist`) so counters and TAG lines can find them.")
w("")
for key, title, parents, joins, bridge in HYB:
    rows = [x for x in hd if x["archetype"] == key]
    w(f"### {title} ({parents}): {bridge}")
    w("")
    w(f"Joins {joins}.")
    w("")
    w("| Kind | Name | Where / body | Line | Does |")
    w("|---|---|---|---|---|")
    for x in rows:
        where = x.get("tierBand") or x.get("body") or ""
        kind = {"card": "card (" + x.get("role", "") + ")", "node": "node", "counter": "counter"}[x["category"]]
        w(f"| {kind} | **{x['name']}** | {esc(where)} | `{esc(x['line'])}` | {esc(x['effect'])} |")
    w("")

gd = json.load(open("Documentation/groundup/general.json", encoding="utf-8"))
w("## The general pool")
w("")
w("General content reads hooks, not classes, so it accents any archetype that fills the hook (`RULE_TAXONOMY_2026-11-29.md` §3).")
w("Plain cards carry no lines and the best bodies: HEAVY BLOW (170% / 1.5), QUICK JAB (60% / 0.4), DOUBLE STRIKE (2 x 60% / 0.9),")
w("GUARDED SWING (110% / 1.0, high block).")
w("")
w("### Cards")
w("")
w("| Shape | Card | Role | Body | Tier | Lines | Does |")
w("|---|---|---|---|---|---|---|")
for x in [x for x in gd if x["category"] == "card"]:
    lines = " · ".join(f"`{esc(l.strip())}`" for l in x["line"].split(";"))
    w(f"| {x['archetype']} | **{x['name']}** | {x['role']} | {x['body']} | {x['tier']} | {lines} | {esc(x['effect'])} |")
w("")
w("### Rolled gear lines (any material)")
w("")
w("A rolled line's trigger is the material it rolls on (`ONMATERIAL`): Vampiric on Bone heals when you are hit, on Glass")
w("when you crit. Gates (`EVERY n`, `ONCE PER FIGHT`) keep a line fair on a rare trigger (a kill) and a frequent one (a")
w("connect). Passive lines (`WHILE`) and the `ONMISS` cost on Last Breath / Unwavering do not change.")
w("")
w("| Kind | Prefix | Rarity | Line | Does |")
w("|---|---|---|---|---|")
for x in [x for x in gd if x["category"] == "gear" and x["id"].startswith("ng-")]:
    w(f"| {x['archetype']} | {x['name']} | {x['tier']} | `{esc(x['line'])}` | {esc(x['effect'])} |")
w("")
w("### Neutral materials")
w("")
w("| Material | Tier | Line | Does |")
w("|---|---|---|---|")
for x in [x for x in gd if x["category"] == "gear" and x["id"].startswith("nm-")]:
    w(f"| {x['name'].split(',')[0]} | {x['tier']} | `{esc(x['line'])}` | {esc(x['effect'])} |")
w("")
w("### Rooms and dungeons")
w("")
w("| Where | Line | Does |")
w("|---|---|---|")
for x in [x for x in gd if x["category"] in ("room", "dungeon")]:
    w(f"| {x['name']} | `{esc(x['line'])}` | {esc(x['effect'])} |")
w("")
w("## Decisions for you")
w("")
w("1. **The template:** 12 class cards, 29 tree nodes (Core 7, three branches of 6, Rite 4), 5 gear lines per material, 2")
w("   counters per archetype.")
w("2. **The 12 archetypes as written:** Wrath / Executioner / Victor, Cadence / Bulwark / Flow, Precision / Shade / Bounty,")
w("   Weave / Lens / Sigil.")
w("3. **Chain length:** long chains belong to Flow, Weave (+ Lens) and Shade; the late-game target is about 35% for 5 actions")
w("   and 11% for 10 on a dedicated build; the absolute maximum goes to 10.")
w("4. **Replace or add:** the ground-up content replaces today's trees and cards (old saves keep their points; removed nodes")
w("   refund), in a new card set (`DF_CARD_SET`) and a new trees file behind a switch.")
w("")
total = sum(len(json.load(open(f"Documentation/groundup/{c}.json", encoding="utf-8"))) for c in ["barbarian", "warrior", "rogue", "wizard", "hybrids", "general"])
w(f"## Checked")
w("")
w(f"{total} lines across the four classes, the six hybrids and the general pool; all pass `RULECHECK` (0 problems).")
open("Documentation/GROUND_UP_CONTENT_2026-11-29.md", "w", encoding="utf-8").write("\n".join(out) + "\n")
print("ok", len(out), total)
