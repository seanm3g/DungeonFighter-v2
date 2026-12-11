[Codex](../README.md) › [On-chain](README.md) › Rule audit

# Rule audit

This page checks whether the rule system is already shaped like something a contract can run: rules as fixed data,
bounded resolution, and small per-fight state. It separates what is a **design** question (the reference has to
settle it) from what is an **implementation** detail (the port's encoding). It reflects the shipped card set
`groundup-2026-11-29` on 2026-12-08. Regenerate the counts with the `RULEAUDIT [out.md]` headless mode
([simulation and bots](../10-tools/simulation-and-bots.md)).

**Zoom out:** [On-chain](README.md) · **Related:** [events and resolution](../03-rules/events-and-resolution.md),
[rule anatomy](../03-rules/rule-anatomy.md), [state and accounts](state-and-accounts.md),
[integer math](integer-math.md)

## Summary

984 written lines were scanned: cards, item mods, base modifiers, skill nodes, enemy and room lines, and the
affix-template rules.

| Question | Answer |
|---|---|
| Is any effect code instead of data? | No. The coded skill path (conversion rows, hybrid trees, per-rank pack mods) exists in the engine, but no shipped node uses it. The 6 affix-template rules are ordinary lines built from a mod row. |
| Is rule state keyed consistently? | Yes, since 2026-12-08: owner key + line index everywhere (below). |
| Do rules change during a fight? | Not the rules themselves. REWRITE (14 lines), SHUFFLE (4), MUTE (9) and temporary RANK (39) are stored as **overlays** in fight or dungeon state. They are applied when a rule is read, and the written rule never changes. |
| Is resolution bounded? | Yes. A rule fires at most once per chain, so a chain can't fire more rules than the holder has. Generation 32 is a backstop. |
| Is per-rule state small? | Yes. 460 lines use counters or marks (EVERY 336, ONCE 82, THEN 49, AMPLIFY 41, plus a few others), and all of them are small integers. The AFTER queue (2 cards) is the only list. |
| Do amounts fit whole basis points? | Yes, 0 lines are off. Skill rank × node power is an integer, because every node's power is 1.0. |
| Names | 32 lines refer to something by name (RANK:node, weapon, prefix, IFTAG, PLAY card, PER WORN). These become ID tables when data is published; no design change is needed. |
| Draws | 16 lines (CHANCE, SHUFFLE). All of them draw from the gameplay generator ([randomness](randomness.md)). |

## Design finding: rule identity (fixed 2026-12-08)

Per-rule state used three different keys:
- fire-once per chain: owner + index + text;
- gate counters: owner name + text;
- REWRITE / SHUFFLE targets: owner name + text.

So two identical lines on one owner, or two same-named pieces with the same line, shared one counter. A port that keys
state by slot would have diverged from this build in those cases.

**Now** a rule instance is (owner key, line index), where the owner key is `ITEM:slot`, `NODE:id`, `CARD:name`, or the
enemy / room / dungeon order. Every counter, mark, fire-once check, SHUFFLE target and CHARGE / AMPLIFY SELF key uses
it ([events and resolution](../03-rules/events-and-resolution.md#rule-identity)). Seeded runs replay identically, but
they differ from runs made before the change wherever lines had shared a counter.

## Implementation-only (the port's concern)

None of the following changes the design. They are how a port encodes it:
- compiled fixed-size records with ID tables in place of text;
- state arrays indexed by rule slot;
- caps on how many overlays and delayed effects can be stored.

The current engine can keep parsing text and caching objects. "Rebuilding the rule book" after a RANK or REWRITE is a cache
refresh, not a change in meaning.

## Connections

- Reads: [rule vocabulary](../03-rules/rule-vocabulary.md), [events and resolution](../03-rules/events-and-resolution.md).
- Read by: [state and accounts](state-and-accounts.md).
