# Item mod affinity (2026-11-30)

What an item's lines can roll, and how likely each is, now depends on what the item **is**: its material, its slot,
its item level and the dungeon it dropped in. Class is never weighted directly (user 2026-11-30): a line leans to a
class only through the material and the item (base modifier, weapon type), which carry it by affordance. Every family also climbs the same 7-step ladder the
animal suffixes use.

Builds on `ITEM_GENERATION_REDESIGN_2026-11-14.md` (pools, tiers, roll-ups) and `AFFIX_PASS_2026-11-15.md` (animals).
Code: `ItemRoller.BuildAffinity` / `Affinity` / `EligibleTiers`; knobs `ItemAffinityConfig`
(`lootSystem.itemGeneration.affinity`); data `Scripts/build-item-mods.py --families-only` → `GameData/ItemMods.json`.

## 1. Before

- Lines picked a family by `family.weight × Tilt(tags)`: one flat bag of tokens (class, slot, weapon type, slot
  event family, material name / keyword / WHEN, base modifier, families already rolled), `min(3, 1 + 0.5 × matches)`.
- Materials barely tilted anything: family tags listed few events, so Wood (ONODD) never found Smouldering.
- Weapons and armor tilted by class the same way.
- Ladders: stats / animals 7 tiers, statuses 5, mechanic rules 3, material rules 3. Most material rules had a fixed
  number (`APPLY burn 1`) or none (`COUNTAS`), so their tiers changed only the name.

## 2. The model

```
weight = family.weight × Material × Slot × Dungeon × Coherence     (capped at x8)
```

Each channel is a multiplier from the family's tags against that channel's tokens. A channel the family's tags don't
touch stays x1, so untagged families keep their old odds. Filters run first.

### Filters (in / out)

| Filter | Rule |
|---|---|
| Item level | A tier needs `level <= item level`, then only the top `tierWindow` (3) item-level steps the family allows can roll: a level-60 item rolls the L25 / L40 / L60 versions, never L1. Tier roll-ups still climb past the window. |
| Material | `materials` on a family: the 18 material cross-wire / trigger rules (Spiteful, Smouldering, Frayed, ...) roll only on materials whose trigger event the rule reads or feeds (Smouldering `ONODD` → Wood; Spiteful `ONTAKEHIT -> COUNTAS ONCRITICAL` → Bone, Cloth, Glass). Every set material has at least one. |
| Slot | `slots`: Thorned and Towering are armor only. |
| Rarity | Unchanged (`maxRarity`, plain Commons). |

### Weights (lean)

| Channel | Tokens | Match | Otherwise |
|---|---|---|---|
| Material | material name, trigger event (Bone = `ontakehit`), keyword, `materialTags` extras (Wood: burn; Glass: crit; Stone: harden, armor, fortify; ...) | x2.5 | x1 |
| Slot | `slotTags` (weapon: damage, crit, statuses...; head: int, focus, amp...; chest: health, armor, ontakehit, reflect...; legs: combo, slot, step...; feet: speed, onturn, onmiss...) + the slot's Listener event family | x1.75 | x1 |
| Dungeon | the dungeon identity's material (+ its event, keyword, extras), its region's element (Kindled burn, Undertow slow, Rooted health, Windswept speed), its affix status | x1.5 | x1 |
| Coherence | base modifier tokens, weapon type, tags of lines already rolled (the old Tilt); class names never count | +0.25 per shared tag, cap x2 | x1 |

The pool pick uses the best family in each pool, capped at `poolTiltCap` x3 (the old cap), so affinity reshapes which
lines roll more than the stat / material / action mix. Weapon action cards use the same weights.

Material-bound families carry weight 4 (was 1): each material now sees 1-4 of them instead of all 18, so each carries
the weight the group used to share.

Measured (ItemRollerTests, L40 Legendary, 300 items): Wood rolls Smouldering 97 times, Bone 0; Bone pieces roll
take-hit lines 25.6% vs Glass 12.5%; barbarian weapons (mostly barbarian materials) roll barbarian-tagged lines 36.5%
vs 18.5% on wizard weapons, and with the same material (Stone) 17.4% vs 17.2%: no class lean of its own.

## 3. Ladders: every family scales like the animals

Every base family (stat, status, mechanic rule, material rule, slot prefix) has 7 tiers at item level
1 / 6 / 14 / 25 / 40 / 60 / 80, weights 100..340, values = base x 0.5-0.8 / 0.8-1.1 / 1.1-1.5 / 1.5-1.9 / 1.9-2.4 /
2.4-2.9 / 2.9-3.4 (base = the template's mid value). Uncanny (common-only) tiers stay on stat families: material and
mechanic lines never roll on a Common. Quality keeps its own 8-step ladder; Extra Action Slot stays one tier.

Rules that had a fixed number got a `{n}` (Modifications.json):

| Shape | Scales by |
|---|---|
| `APPLY / ADD status n`, `GRANT stat n` | the count: 1, 1, 1-2, 2, 2, 2-3, 3 (Envenomed poison 2-3 .. 12-14, Frayed temphp 2-4 .. 14-17) |
| `DAMAGE / ARMOR / CRIT / HIT +n%`, `HEAL / REFLECT n%` | the value (Vampiric 3-5% .. 17-20%) |
| `COUNTAS` (no number) | `ONX CHANCE {n}% -> COUNTAS ONY`: 20-30 / 30-40 / 40-55 / 55-70 / 70-85 / 85-100 / 100%. The alias path (`MaterialSetController.TryMintFromEvent`) now honours CHANCE, rolled once per combat event. |

Every tier has its own name (7 per family, written in the script's `MATERIAL_WORDS`, `SLOT_WORDS`, `POETIC`).

## 4. Data

`Scripts/build-item-mods.py --families-only` rewrites `ItemMods.json` only:

- `tags`: every `ON*` event in the rule, the statuses / stats it applies, adds, grants or reads, the verbs
  (damage, heal, reflect, countas...), the materials whose trigger is one of those events (with their classes), and a
  class from `CLASS_TAGS` for the fancier families.
- `materials` for material-bound rules, `slots` for `ARMOR_ONLY`.

Card-set reaction lines (`CardSets/<id>/ItemMods.json`, Etched .. Wrought per material) are untouched: they are
one-tier families at L1 / 8 / 20 / 40 / 60 that already form their own material-bound ladder.

## 5. Not done

Balance. Material and mechanic lines get much stronger at high item level (x3.4 at L80); the active patch was solved
on the old ladders. No sims run.
