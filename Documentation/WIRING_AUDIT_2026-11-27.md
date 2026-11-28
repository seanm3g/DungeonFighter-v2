# Wiring audit (2026-11-27)

Goal (user, 11-27): get the rule wiring to the place where every synergy between class skill points, items, actions,
rolls and attributes can be written. No balance changes. Branch `card-redesign-2026-11-27`.

The wiring is one rule language (`CrossWires` / `ActionRules`): an **event** (or WHILE), **gates** (EVERY, ONCE, CHANCE),
**conditions** (IF ... AND ...), a **verb** and an optional **PER** scale. Owners: cards, items (RULE lines, base
modifiers, affix templates), skill nodes, material sets, enemies and rooms. `RuleEngine` orders and chains them.

## What each system can do today

| System | Can be read (IF / PER) | Can be changed (verbs) | Raises events |
|---|---|---|---|
| Class skill points | no | RANK n (items add ranks); node amounts scale by rank | no |
| Items | WORN tag, QUALITY, SETCOUNT, DISTINCT materials | TAGAS, RANK, SETCOUNT (passive) | no |
| Actions (cards) | ACTION, TAG, CLASS, WEAPON of this swing; SLOT, SLOTS, SLOTSLEFT, STEP, LENGTH, TAGS count | STRIP, RETRIGGER, PLAY, GRANT ... FOR slots | ONATTACK, ONCONNECT, ONCOMBO, ONCOMBOEND, ONKILL, ... |
| Rolls | ROLL (natural), TOTAL, LASTROLL, HITSTREAK | NEXTROLL, CRITFACE, GRANT HIT / COMBO / CRIT | ONNATURALROLL, ONROLLVALUE, ONEVEN / ONODD, ONCRITICAL, ONCRITICALMISS, ONMISS, ONAFTERMISS |
| Attributes | STR, AGI, TEC, INT | BUFF / GRANT STR..INT, CASH INTO PRIMARY | no |
| Stores (statuses, resources, mints) | `<store>>=n`, TARGET `<status>`, FULLEST, SPENT | ADD, APPLY, SPEND, CASH, DETONATE | ONSTATUSAPPLY (target only), ONCASH, ONSTOREFULL (mints, expose) |

## Gaps that block synergies

**Class skill points**
1. Skill ranks and class points cannot be read. Nothing can say "per Barbarian point" or "if Bloodlust rank 3". Add
   self keys `RANK:<node>` and the class point totals `BARBARIAN`, `WARRIOR`, `ROGUE`, `WIZARD`.

**Attributes**
2. The primary attribute has no key (CASH INTO PRIMARY exists). Add `PRIMARY` (the hero's class attribute value).

**Rolls**
3. Thresholds cannot be read, so near-miss and margin synergies are impossible. Add keys `HITAT`, `COMBOAT`, `CRITAT`
   (this roll's thresholds) and `MARGIN` (total roll minus the combo threshold).
4. Advantage exists in the engine (cadence bonuses, Leather set) but not as a verb. Add `GRANT ADVANTAGE` /
   `GRANT DISADVANTAGE` for rolls.

**Actions**
5. No sequence awareness: PREVTAG / NEXTTAG were removed 11-23 as unused. Setup-into-payoff wiring on items and skills
   needs them. Add conditions `PREV <tag>` (the card swung before this one) and `NEXT <tag>` (the next strip card).
6. Card-only verbs: SWING (this swing's damage / speed / AMP), CASH, DETONATE and RELEASE are refused on items and skills.
   Let items and skills use them on the swing's own events (SWING on pre-damage events, CASH / DETONATE on connect).
7. A card's own ONMISS never fires (the miss event carries no card). Make miss events carry the card.

**Stores and statuses**
8. Gaining a status or resource yourself (harden, focus, haste, fortify, temphp) raises nothing, and a status an enemy
   puts on you raises nothing. Add `ONGAIN:<store>` (any store on you rises) and `ONSUFFER:<status>` (an enemy applied it).
9. A status applied by a rule does not raise ONSTATUSAPPLY (loop guard). The engine already stops chains after two
   generations, so the guard can go and status chains can link.

**Timing**
10. Replays (RETRIGGER / PLAY) wait for the next hit, the first one scheduled wins and later ones are dropped, and a
    replayed swing cannot schedule another. Queue replays in order (cap per swing) and log what was dropped.
11. ONCRITICAL fires once per swing, not per hit of a multi-hit card. State it in the reference (no change).

**Tooling**
12. Lines that do not parse are dropped into a debug log. Lines that parse but can never fire (a card's ONMISS before
    fix 7, PLAY of a missing card, IF TAG nobody carries, a verb the owner cannot use) pass silently. Add a rule linter
    that scans every owner's data at load and in a test.
13. No single reference of events x owners x verbs x keys. Generate one from code (a test writes
    `Documentation/RULES_REFERENCE.md`) so it cannot drift.

## Order

Tooling first (12, 13), so every later change is checked; then the gotchas (7, 9, 10); then new reads (1, 2, 3, 5);
then new verbs and events (4, 6, 8). Each step keeps old data meaning the same, verified with CARDSNAP (card behaviour
hashes) and the test suite. No balance knobs change.

## Built (11-27)

All 13 are in (branch `card-redesign-2026-11-27`). Reference: `Documentation/RULES_REFERENCE.md` (generated); linter:
`DF.exe RULELINT` (0 errors, 0 warnings on both card sets: 188 / 71 card lines, ~550 item lines, 153 skill lines).

1. `RANK:node_id`, `BARBARIAN` / `WARRIOR` / `ROGUE` / `WIZARD` self keys (IF and PER).
2. `PRIMARY` (highest attribute).
3. `HITAT`, `COMBOAT`, `CRITAT`, `MARGIN`.
4. `GRANT ADVANTAGE|DISADVANTAGE n FOR rolls k` (it already parsed; now tested and documented).
5. Conditions `PREV tag` (the swing before this one, per fight) and `NEXT tag` (the strip card after this one).
6. Items and skills use SWING (lands on the hit whose event they hear, before damage), CASH / DETONATE (spend now; the
   damage payout is a DAMAGE grant on your next hit) and RELEASE (your next swing). CASH / DETONATE / RELEASE keep their
   written event, gates and conditions; only a card's plain ONCONNECT line is the card's verb.
7. On a miss, the strip card that was up fires its ONMISS / ONCRITICALMISS lines (a miss is always the plain swing).
   Revived old cards: STRIP STOP, CRIT MISS HEAL.
8. Events `ONGAIN:<store>` (resources and mints rising on you) and `ONSUFFER:<status>` (an enemy statuses you); not in
   Listener pools.
9. A status a rule applies outside a hit's snapshot raises ONSTATUSAPPLY (HEX now links twice).
10. Replays queue in order, 3 at most; drops are logged (combat log when the queue is full, debug log inside a replay).
11. Documented in the reference (no change).
12. `RuleLint` + `RULELINT` mode; `RuleWiringTests` fails on parse errors.
13. `RuleReference` + `RULEREF` mode; `RuleWiringTests` fails when the committed reference is stale.

Behaviour changes in CARDSNAP (all intended): old set STRIP STOP and CRIT MISS HEAL (7), GAMBLERS BLESSING (10);
new set HEX (9). Tests: 15237 / 15238 (one flaky StableManager timing test, passes alone).
