# Card redesign (draft, 2026-11-27)

Goal (user, 2026-11-27): reimagine the cards now that we know what the rule engine can do.
- Cards emphasize **sequences**.
- A card has **more than one good place** in a combo.
- Each card has a **clear identity**.
- Cards are **broad**: they work with each other.
- Cards **synergize with the other systems**.
- Cover the mechanics with **as few cards as possible**.

This builds on decisions already made in `CORE_DESIGN_PASS_2026-11-17.md`:
- **Three roles** (D5.1): Setup, Sequence, Payoff.
- **The chain happens inside one turn** (D2.8): each action roll earns a bonus roll at +1 threshold, and a failed roll ends the chain.
- **One signature status per class** (D3.14, D3.21): Barbarian Stagger, Warrior Guard, Rogue Bleed, Wizard Burn, plus Focus, Rattle and Expose.
- **The Wizard is composition** (D3.21).
- **Hybrids remix their parents** (D3.22).
- **Materials only create their currency** (D6.9). Spend or scale is decided by the consumer (D6.8).

Every rule line below is written in the current grammar on `card-rules-unified-2026-11-24`. Lines marked ⚠ need a parse or behaviour check before they ship.

---

## 1. What the current cards taught us

From the 221 cards as rules (`ACTIONS (RULES MODEL)` tab):

- **Cards are "on hit, one effect".** 155 of 171 rule cards have one rule; 77% fire on ONCONNECT. No card uses IF, EVERY, CHANCE or ONCE. **Nothing a card does depends on where it sits.**
- **Many cards share an identical rule and differ only in their numbers.** "Weaken 1", "Harden 1" and "Expose 1" are each on 5 cards. A card's identity is mostly its damage, speed and block numbers.
- **The cards that interact with your build are the ones outside the rules:**
  - 18 material converts
  - 12 hybrid cards
  - dice cards
  - one-offs
- **Position is a flag, not a rule.** Opener and finisher are fields and tags. The engine can already read `SLOT`, `SLOTS` and `SLOTSLEFT`, but no card does.
- **Sequence effects exist but aren't central.** STRIP / RETRIGGER / RELEASE are on 20 cards, mostly as single-purpose "STRIP JUMP"-style cards named after their mechanic.

## 2. Principles

**P1. A card = a body + one to three rule lines + one role.** Body: damage, speed, hits, block, optional HP cost. Every line reads as one sentence on the card (`CrossWires.Describe`).

**Bare lines (new, §7).** A card line with no event means "when this card lands" (ONCONNECT). It's written `-> APPLY stagger 1`, `IF SLOTSLEFT=0 -> …` or `ONCE -> …`, and it reads on the card as the plain effect. A line names an event only when the event matters. That way the card's basic effect doesn't look like a trigger, and the real triggers stand out.

**Each class owns an event.** Most cards still do their main work on landing; the second line is where the class's event shows up:

| Owner | Event | Cards |
|---|---|---|
| Barbarian | ONSELFCOST (paid HP) | BLOOD PRICE, SCREAM |
| Warrior | ONCOMBO (a clean link) | RALLY, WARD ECHO (ONTAKEHIT can't fire on its own swing; Guard is the store instead) |
| Rogue | ONCRITICAL, ONKILL | TAKING AIM, FAN OF KNIVES, HEADHUNT |
| Wizard | ONSTATUSAPPLY (a status you applied) | HEX |
| Neutral payoffs | ONCASH, ONSTOREFULL | CASH IN, DETONATE, CONVERT |

**P2. Every card has at least two homes on the strip.** There are three ways to give a card more than one place:

| Way | How it reads | Grammar |
|---|---|---|
| **Position faces** | "Lead: … / Close: …": a different line at the start or the end of the strip | `IF SLOT=1`, `IF SLOTSLEFT=0`, `PER SELF SLOT` |
| **Relative effects** | "the next card", "your next Payoff", "the card after this fires twice": works anywhere something follows | `GRANT … FOR slots`, `IFTAG payoff`, `RETRIGGER` |
| **Carry-over** | reads state left from earlier, including the last turn: at Close it cashes this chain, at Lead it cashes the last one | `PER TARGET status`, `CASH`, `RELEASE` |

The three positions get names on the board:
- **Lead**: slot 1. Needs 14+, the reliable link.
- **Link**: the middle slots.
- **Close**: the last slot. The rarest link and the highest AMP.

**P3. Cards talk to each other through four shared hooks, and nothing else.**
1. **The next card**: timed grants and retriggers.
2. **The status on the target**: the class status, plus Expose / Rattle / Brittle.
3. **Your stores**: material currencies and Guard / Focus / Haste on you.
4. **Role tags**: `setup`, `sequence`, `payoff`, plus the class tag.

Any card that touches the same hook works with any other, across classes. The hidden tag bonuses (swift, bludgeon, focus) are retired: a card's effects are its lines.

**P4. Cards produce events; other systems listen.** A card's rules only fire on its own swing, so cards can't listen to defensive or time events (take hit, enemy act, turn start, fight start). That's the right split:
- **Cards are the producers.** They cause crits, slows, kills, chain ends, self-costs, statuses and cashes.
- **Items, material sets and skill nodes listen** and turn those events into currency and power.

Every material's earn event has at least one card that causes it (§5).

**P5. Starters share one pattern.** Each class starter applies its status: 1 stack anywhere, 3 at Close. It's the first thing a new player learns, and it already has two homes.

## 3. The cards (37)

Body defaults by role (balance is out of scope; numbers are starting points):

| Role | Damage | Speed | Notes |
|---|---|---|---|
| Setup | 60–80% | fast (0.6–0.8) | cheap links |
| Sequence | 50–70% | fast | the link is the point |
| Payoff | 110–150% | slow (1.2–1.6) | where the chain pays |

Exceptions are listed on the card.

### Barbarian: Stagger, pain, short and heavy (mace)

| Card | Role | Lines | Homes |
|---|---|---|---|
| **CRUSH** (starter) | Payoff | `-> APPLY stagger 1` · `IF SLOTSLEFT=0 -> APPLY stagger 2` | Lead (Stagger every turn) · Close (3 Stagger) |
| **BLOOD PRICE** | Setup | cost HP 5 · `-> GRANT DAMAGE 40% FOR rolls 1 IFTAG payoff` · `ONSELFCOST -> ADD RAGE 2` | anywhere before a Payoff (the grant waits for one) · Close (the grant waits for the next turn's Payoff ⚠). Paying the HP adds RAGE wherever it sits |
| **WARCRY** | Setup | `ONFIRSTHIT -> GRANT STR 2 FOR fight` · `-> APPLY rattle 1` | Lead (first hit of the fight) · anywhere (Rattle each turn) |
| **ANVIL** | Sequence | `-> APPLY stagger 1` · `ONCOMBO IF TARGET stagger>=3 -> STRIP strip_repeat 1` | after Stagger cards (repeats once Stagger is up) · Lead on a target still staggered from the last turn |
| **SLAM DOWN** | Sequence | `ONCOMBO -> STRIP strip_stop 1` · `ONCOMBO -> GRANT DAMAGE 50% FOR slots 1 SLOT first` | where your odds fall off (slot 2–3 on a long strip): end the chain and bank +50% for the next opener · Close (bank only) |
| **TOPPLE** | Payoff | slow 150% · `-> CASH stagger 100` · `-> SWING DAMAGE 1% PER SELF MISSINGHP` | Close (cash this chain's Stagger) · Lead (cash the last turn's) |

### Warrior: Guard into tempo, clean sequences (sword). Guard = `harden`.

| Card | Role | Lines | Homes |
|---|---|---|---|
| **STRIKE** (starter) | Payoff | high block · `-> ADD harden 1` · `IF SLOTSLEFT=0 -> ADD harden 2` | Lead · Close |
| **PARRY** | Setup | block 180 · `-> GRANT HIT 1 FOR rolls 2` · `IF harden>=2 -> ADD haste 2` | Lead (steadies the next links) · after Guard cards (Guard becomes tempo) |
| **HAMSTRING** | Setup | `-> APPLY slow 1` · `-> GRANT COMBO 1 FOR rolls 1` | Lead (slow the enemy's next turn) · right before your hardest link |
| **MARCH** | Setup | `-> GRANT COMBO 2 FOR rolls 6 EVERY 2 UNTILMISS` | Lead (covers the whole chain) · Link (covers the hard end) |
| **RALLY** | Sequence | `ONCOMBO IF SLOT=1 -> RETRIGGER retrigger_finisher` · `ONCOMBO IF SLOTSLEFT=0 -> RETRIGGER retrigger_opener` | Lead (fire your Close card now) · Close (replay your Lead card). Does nothing in the middle: that's its cost |
| **RIPOSTE** | Payoff | `-> SWING DAMAGE 10% PER SELF harden` · `IF SLOT=1 -> ADD harden 2` | Lead (builds Guard) · Close (scales off all the Guard so far; doesn't spend it) |

### Rogue: Bleed, many quick hits, crits and kills (dagger)

| Card | Role | Lines | Homes |
|---|---|---|---|
| **STAB** (starter) | Payoff | fast, 2 hits · `-> APPLY bleed 1` · `IF SLOTSLEFT=0 -> APPLY bleed 2` | Lead · Close |
| **FAN OF KNIVES** | Payoff | 4 hits × 30% · `-> SWING DAMAGE 10% PER TARGET bleed` · `ONCRITICAL -> APPLY bleed 1` (once per critting swing) | anywhere after Bleed · Lead (on the last turn's Bleed); after TAKING AIM every crit adds Bleed |
| **TAKING AIM** | Setup | `-> CRITFACE 18` · `ONCRITICAL -> GRANT DAMAGE 30% FOR slots 1` | Lead · any slot before a Payoff |
| **LOADED DICE** | Sequence | `ONCE -> NEXTROLL 20` (or Fragile 1, §7) | before your best Payoff · before your hardest slot |
| **SHADOWSTEP** | Setup | `-> APPLY bleed 1` · `ONAFTERMISS -> GRANT COMBO 2 FOR rolls 1` | Lead (after a turn that ended on a miss, the next link is steadier) · anywhere for the Bleed |
| **HEADHUNT** | Payoff | `IF TARGET HP<30 -> SWING DAMAGE 100%` · `ONKILL -> RETRIGGER retrigger_opener` | Close (finisher) · Lead against weakened targets; a kill restarts the chain on the next enemy |

### Wizard: composition, Burn, AMP (wand)

| Card | Role | Lines | Homes |
|---|---|---|---|
| **BOLT** (starter) | Payoff | `-> APPLY burn 1` · `IF SLOTSLEFT=0 -> APPLY burn 2` | Lead · Close |
| **PRELUDE** (MODIFY) | Setup | `ONCOMBO -> GRANT AMP 10% FOR slots 3 RAMP` | Lead · any slot with three cards after it |
| **ECHO** (TRIGGER) | Sequence | `-> APPLY burn 1` · `ONCOMBO -> RETRIGGER retrigger_next` | before any card: doubles its statuses and grants. It works in every slot but the last |
| **WARP** (FLOW) | Sequence | `ONCOMBO IF SLOT=1 -> STRIP strip_jump 2` · `ONCOMBO IF SLOTSLEFT=0 -> STRIP strip_loop 1` | Lead (jump past two setups to your Payoff) · Close (loop the strip; the threshold keeps climbing) |
| **CHANNEL** | Setup | `-> ADD focus 1 PER SELF SLOT` ⚠ | deep (more Focus for the next turn) · Lead (1 Focus now) |
| **CODA** | Payoff | `-> RELEASE 40` · `-> SWING AMP 5% PER TARGET burn` | Close (everything queued lands here) · Lead (releases what's left from the last turn) |

### Hybrids: one card each; each turns one parent's resource into the other's

| Hybrid | Card | Lines | The remix |
|---|---|---|---|
| Warbrute (Barb + War) | **IRONHIDE** | `-> ADD harden 1` · `IF harden>=3 -> APPLY stagger 2` | Guard becomes Stagger |
| Ravager (Barb + Rogue) | **RIP** | `-> APPLY bleed 1 PER TARGET stagger` | Stagger becomes Bleed |
| Ragecaller (Barb + Wiz) | **SCREAM** | cost HP 5 · `ONSELFCOST -> APPLY burn 1 PER SELF MISSINGHP 20` | paying the HP becomes Burn |
| Duelist (War + Rogue) | **FEINT** | `ONEVEN -> ADD harden 1` · `ONODD -> APPLY bleed 1` | the die picks Guard or Bleed |
| Spellblade (War + Wiz) | **WARD ECHO** | `-> ADD harden 1` · `ONCOMBO -> RETRIGGER retrigger_slot:1` | replays your Lead card, with Guard each time |
| Hexblade (Rogue + Wiz) | **HEX** | `-> APPLY bleed 1` · `ONSTATUSAPPLY:bleed -> APPLY burn 1` · `ONSTATUSAPPLY:burn -> APPLY bleed 1` | each DoT applied on its swing, by HEX or by your gear, applies the other. One step: a status a rule applies doesn't raise the event again, so it can't loop |

Each hybrid card works in both parents' strips. That's the broadness P3 asks for.

### Neutral: the shared payoffs and the glue

| Card | Role | Lines | Homes |
|---|---|---|---|
| **CASH IN** | Payoff | `-> CASH FULLEST 100` (payout `INTO …`: Q2) · `ONCASH -> GRANT COMBO 1 FOR rolls 1` | Close (the biggest store) · Lead (cash what's banked; the next link gets easier) |
| **DETONATE** | Payoff | `-> DETONATE 100` · `ONCASH -> APPLY expose 1` | Close (this chain's statuses) · Lead (the last turn's; Expose helps the rest of the chain) |
| **CONVERT** (one design, filled in by the set) | Payoff | `-> SWING DAMAGE 3% PER SELF FULLEST` (scales, doesn't spend) · `ONSTOREFULL -> GRANT DAMAGE 50% FOR slots 1` | anywhere; grows as the store does. The swing that fills the store (10) boosts the next card |
| **SUNDER** | Setup | `-> APPLY expose 1` · `IF PREFIX armored -> APPLY expose 2` | Lead (everything after hits harder) · before a Payoff |
| **STARE DOWN** | Setup | `-> ADD focus 1` · `IF SLOTSLEFT=0 -> APPLY brittle 2` | Lead (steadier links now) · Close (sets up the next turn's crits) |
| **WHETSTONE** | Setup | `ONFIRSTHIT -> GRANT WEAPONDAMAGE 1 FOR dungeon` · `ONKILL -> GRANT WEAPONDAMAGE 1 FOR dungeon` | Lead (first hit) · Close (killing blows). It grows over the dungeon |
| **SECOND WIND** | Setup | `-> HEAL 2 PER SELF SLOT` · `ONKILL -> HEAL 10 HP` | deep (heals more) · Close (the killing blow heals) |

**Enemy-only cards (the mirror):** enemies play these same 37 cards. They add three of their own:
- **Swarm**: a multi-hit body with no rules.
- **Jam**: `STRIP strip_skip` on your strip.
- **Burn out**: `STRIP strip_disable` (D3.15).

## 4. How they combine (examples)

- **Barbarian, 3 slots:** WARCRY → ANVIL → TOPPLE. Rattle makes your links easier. ANVIL repeats once Stagger hits 3. TOPPLE cashes all of it. Swap in SLAM DOWN at slot 2 when the odds are bad: the chain ends there, and the next turn's CRUSH lands at +50%.
- **Wizard, 5 slots:** PRELUDE → ECHO → BOLT → CHANNEL → WARP. ECHO doubles BOLT's Burn. CHANNEL banks Focus for the next turn. At Close, WARP loops back to PRELUDE at a higher threshold. Put WARP first instead and it jumps straight to BOLT.
- **Cross-class:** SUNDER and BLOOD PRICE feed any Payoff. HEX turns a Rogue's Bleed and a Wizard's Burn into each other. CASH IN pays out whichever set you wear.

## 5. Synergy with the other systems

**Materials: every earn event has a card that causes it.**

| Material (store) | Earns on | Cards that cause it |
|---|---|---|
| Iron (CRISIS) | health milestone | CRUSH, TOPPLE (big hits) |
| Steel (TRIUMPH) | chain end | SLAM DOWN |
| Bone (RAGE) | take hit | BLOOD PRICE (adds RAGE directly), low-block bodies |
| Bronze (BEAT) | turn | PARRY (Haste means more turns) |
| Gold (DRAG) | slow | HAMSTRING |
| Mithril (STREAK) | hit streak | MARCH, RALLY |
| Glass (GRAZE) | crit | TAKING AIM, LOADED DICE |
| Shadow (SWING) | attack | FAN OF KNIVES, STAB |
| Obsidian (TROPHY) | kill | HEADHUNT, WHETSTONE |
| Willow (CHAIN) | action | ECHO, WARP (more links) |
| Silver (LENS) | focus | CHANNEL, STARE DOWN |
| Crystal (CONTACT) | connect | ECHO, FAN OF KNIVES |
| Stone (GRIT) | connect | any multi-hit |
| Unknown (ENIGMA) | turn | PARRY |
| Strange (ODDITY) | first hit | WARCRY, WHETSTONE |
| Celestial (OMEN) | after miss | SHADOWSTEP (its own line fires on the same event) |
| Wood (KINDLING) | odd roll | FEINT |
| Cloth (FRAY) | take hit | low-block bodies |

**Skills:**
- Skill nodes read role tags (`IF TAG payoff`), class tags and the stores these cards fill.
- The 28 card names that skill nodes mention today need remapping (§8).

**Items:**
- With 37 cards, **variety moves into items.** An Uncommon base modifier targets its own card or the card's role ("RIPOSTE also counts Fortify", "your Lead card applies +1 status").
- TAGAS lets a card count as another class, which is how hybrid builds start.

**Enemies:**
- Enemies use the same cards (the mirror).
- `IF PREFIX x` lets cards answer enemy prefixes. SUNDER vs Armored is the first; more can follow per dungeon lesson.

**Dice (D2.2):** cards touch each kind of roll modifier:
- **Nudge:** STARE DOWN, CHANNEL, WARCRY (Rattle).
- **Bands:** HAMSTRING, MARCH, PARRY.
- **Dice:** LOADED DICE, TAKING AIM.

## 6. Coverage: what these 37 cards use, and what they leave

**Used:**
- **Events (own swing):** connect (bare lines), action, first hit, kill, crit, after miss, even, odd, plus the hub events self cost, status applied, cash and store full.
- **Event mix:** of the 69 card lines, 42 are bare ("when this lands", 61%) and 27 name one of 11 events. ONCOMBO is the most common named event (10 lines), then ONKILL (3). Before this pass, 46 lines named ONCONNECT and 4 of the hub events were unused.
- **Verbs:** APPLY, ADD, HEAL, GRANT (spans rolls / slots / fight / dungeon; RAMP, EVERY, UNTILMISS, IFTAG, SLOT), SWING, STRIP (jump, loop, repeat, stop, plus skip and disable on enemies), RETRIGGER (next, opener, finisher, slot), CRITFACE, NEXTROLL, CASH, DETONATE, RELEASE.
- **Conditions:** SLOT, SLOTSLEFT, TARGET status and HP, PREFIX, self stores, HP; PER over TARGET, SELF SLOT, SELF MISSINGHP and a store; ONCE.
- **Statuses:** Stagger, Guard, Bleed, Burn, Focus, Rattle, Expose, Brittle, Haste, Slow.
- **Body:** HP cost, multi-hit, block.

**Reached through listeners, not card triggers (P4):** take hit, enemy act, turn, fight start, room clear, health milestone, hit streak, slow, focus, attack, after miss.

**Not used by any card. Proposal: retire from cards** (items, skills or enemies may keep them):

| Mechanic | Why |
|---|---|
| Poison, Acid, Weaken, Mark, Confuse, Pierce, Stun (as a direct apply) | outside the status core (D3.13); Stun emerges from Stagger |
| `strip_random`, `strip_shuffle`, `strip_replace_next` | the board can't show them clearly; `replace_next` is tied to a card name |
| GRANT timing: DELAY, DECAY, PERSLOT, PERTAG, SLOTIF, CHARGE | IFTAG, RAMP, SLOT and RELEASE cover the same intent more readably |
| GRANT SPEED / MULTIHIT / AGI / TEC / INT / WEAPONSPEED | tempo is Haste; attribute grants were the samey stat cards |
| REFLECT, SPEND, BUFF / NEXT spellings | defensive (card can't hear take hit) / CASH covers / GRANT covers |
| Card flags: opener, finisher, target self | replaced by Lead / Close faces; SELF TARGET has no use |
| ONNATURALROLL, ONROLLVALUE, ONCRITICALMISS, ONMISS on cards | a card only rolls at 14+, so a natural 7 or 1 never fires its own line, and a miss carries no card (CARDSNAP: miss lines name no action), so a card's ONMISS never fires. They belong to items and skills. ONAFTERMISS does work: it is the next card that lands |

Open: **LUCK / UNLUCK / EXPLODING DICE** have no rule verb (Q3).

## 7. Things to check or build

- **Miss lines (checked):** a missed roll carries no card, so a card's own `ONMISS` never fires. SHADOWSTEP uses `ONAFTERMISS` instead. Today's STRIP STOP card (`ONMISS -> STRIP strip_stop`) is likely dead for the same reason.
- ⚠ **New PER and condition combinations:** `PER SELF SLOT` on ADD and HEAL, `PER SELF <store>` on SWING, `IF harden>=n` on a card. Each needs a parse test plus a CARDSNAP line.
- **Bare lines:** `ActionRules.ParseWritten` reads a card line with no event (`-> …`, `IF … -> …`, `ONCE -> …`, `CHANCE n% -> …`) as ONCONNECT. Card rules only; item and skill rules keep naming their event. `CrossWires.Describe` drops the "on connect" lead-in for card lines.
- ⚠ **Hub events on cards:** ONSELFCOST, ONSTATUSAPPLY, ONCASH and ONSTOREFULL reach the card being swung (`ActionRules.BeginSwing`, 2026-11-23). Checked in code: CASH and DETONATE both raise ONCASH, the `cost` column raises ONSELFCOST, every status a hero applies to an enemy raises ONSTATUSAPPLY, and a mint store fills at 10 (`MintStoreFullThreshold`). Still to check with CARDSNAP:
  - HEX's ping-pong stops after 2 generations as expected.
  - ONCRITICAL fires per hit on FAN OF KNIVES.
  - BLOOD PRICE's IFTAG grant survives into the next turn.
  - The hub only raises these for heroes. When enemies play these cards (the mirror), the hub lines do nothing; that needs a decision or an enemy-side raise.
- **IFTAG payoff** needs the role tags (`setup` / `sequence` / `payoff`) on every card.
- **Fragile** (D5.4) isn't built. LOADED DICE and SLAM DOWN are the natural first Fragile cards; until then, `ONCE`.
- **WIND UP's carry** (a ×1 grant from Close to the next opener) matters for SLAM DOWN and CODA at Lead. The `SLOT first` timing covers SLAM DOWN.

## 7b. Built (branch `card-redesign-2026-11-27`)

- **Card set switch.** `GameData/CardSets/redesign-2026-11-27/` holds the 37 cards (plus JAM, BURN OUT and the three swarms) as `Actions.json` and an `ActionAliases.json` that maps all 198 retired card names to their nearest new card. Starter tables, saves, enemy kits, skill nodes and material converts all resolve through it. Turn it on with GeneralSettings `cardSet` or env `DF_CARD_SET=redesign-2026-11-27`; off, the game loads `GameData/Actions.json` as before. Regenerate with `python Scripts/build-card-set.py`.
- **Warrior starter is STRIKE**, not CUT: CUT is the current Rogue starter's name, and reusing it would hand the Rogue a Warrior card.
- **Bare lines** parse (`ActionRules.WithDefaultEvent`) and read as the plain effect (`CrossWires.Describe`).
- **Card rules now check IF conditions, ONCE / CHANCE / EVERY gates and PER on ADD, APPLY and HEAL.** Before, a card line ignored all of them; SWING was the only verb that read PER. That would have made every Lead / Close face fire in every slot. No current card used them, and CARDSNAP shows all 233 current cards unchanged.
- **Card HEAL n** (no % and no HP) is n% of max HP, the same as item rules.
- **New self key FULLEST** = units in your fullest material store (CONVERT).
- **The mirror hears ONSTATUSAPPLY.** A card an enemy swings hears its own status applies, and the swinger's target is recorded, so the APPLY lands on the foe. Enemies don't pay HP costs or cash stores, so ONSELFCOST and ONCASH stay hero-only.
- **Checked by test (`CardSetTests`):** every line of every card parses; ONSELFCOST adds RAGE; HEX's Bleed applies Burn and stops; FULLEST reads the fullest store; a store filling during the swing fires ONSTOREFULL; IF and ONCE hold.
- **Checked in CARDSNAP:** ONCRITICAL fires once per swing, not per hit (a crit is a property of the roll), so FAN OF KNIVES adds 1 Bleed per critting swing. Misses carry no card, so SHADOWSTEP moved to ONAFTERMISS.
- **Still unchecked:** whether BLOOD PRICE's IFTAG grant survives into the next turn.
- **Not built:** Fragile, `GRANT ADVANTAGE` (Q3), and skill-tree rewrites (nodes still name the old cards; the aliases keep them resolving to the nearest card). No balance run has been done.

## 7c. Why setups lose, and items that react (2026-11-27)

**Measured.** In dungeons 59-76% of swings land on strip slot 1, 24-35% on slot 2 and at most 6% on slot 3 (each step needs a
combo, the combo roll needed rises 1 per slot, fights last 7-9 hero actions). In SEQLAB a third card changes damage taken per
kill by about 2%. The required starter and the set's free CONVERT fill the two live slots, and CONVERT is the best second
card for Mace, Dagger and Wand. Setups are not weak alone: setup + starter beats starter alone by 20-35%. Even the smart bot
plays starter + CONVERT.

**Direction (user, 11-27).** Items take part in the same conditions as cards: a card, a roll outcome or the situation fires an
item, and the item can fire a card or change something else. That moves sequences off the strip: a setup in slot 1 and an
item that answers it do what a three-card strip rarely reaches.

**Already there.** Item rules use the card event vocabulary (ONNATURALROLL, ONROLLVALUE, ONEVEN/ONODD, ONCRITICAL,
ONCRITICALMISS, ONMISS, ONAFTERMISS, ONCOMBO, ONCOMBOEND, ONKILL, ONTAKEHIT, ONSTATUSAPPLY, ONCASH, ONSTOREFULL, ...), the
conditions (ROLL, LASTROLL, SLOT, SLOTS, SLOTSLEFT, combo step, HP / MISSINGHP, target status / HP, card tag) and the verbs
RETRIGGER (next / opener / finisher / slot:n), STRIP (repeat / stop / jump / loop / skip / ...), GRANT, NEXTROLL, APPLY, ADD.
Chains run through the rule engine (card -> item -> card, two generations). No gear uses any of the card verbs today: 0 of
490 base-modifier rules use RETRIGGER, STRIP, GRANT or NEXTROLL, and roll-outcome events are nearly unused.

**Gaps (small).**
1. `RETRIGGER tag:<tag>`: replay the first strip card with that tag (`tag:payoff`, `tag:setup`), so an item links a setup to
   the payoff wherever it sits.
2. `PLAY <card>`: swing a named card that is not on the strip (the forced-action path RETRIGGER uses). This is "items
   trigger actions"; it also lets a material set's CONVERT fire from `ONSTOREFULL -> PLAY CONVERT` instead of taking a slot.

**Example reaction lines** (one rolled line on gear; tier = strength / reliability):

| Fires on | Line | Does |
|---|---|---|
| natural 20 | `ONNATURALROLL:20 -> RETRIGGER finisher` | a perfect roll plays your finisher too |
| natural 1 | `ONCRITICALMISS -> NEXTROLL 15` | bad luck buys the next roll |
| high roll on a setup | `ONROLLVALUE:17 IF CARD setup -> RETRIGGER tag:payoff` | a strong setup cashes at once |
| reaching slot 2 | `ONCOMBO IF SLOT=2 -> GRANT COMBO 2 FOR rolls 1` | the chain reaches slot 3 |
| a miss mid-chain | `ONAFTERMISS IF SLOT>=2 -> GRANT COMBO 1 FOR rolls 1` | recover the chain |
| enemy low | `ONCONNECT IF TARGET HP<30 -> RETRIGGER tag:payoff` | finish faster |
| status threshold | `ONSTATUSAPPLY:stagger IF TARGET stagger>=3 -> PLAY TOPPLE` | the item supplies the payoff card |
| hurt | `ONTAKEHIT IF MISSINGHP>=50 -> RETRIGGER opener` | swing back from behind |
| store full | `ONSTOREFULL -> PLAY CONVERT` | the set's payoff without a strip slot |
| a kill | `ONKILL -> STRIP strip_jump 1` | carry tempo into the next target |

**Where they roll.** A `reaction` prefix family in ItemMods.json (rolled lines with tiers, like other families), not the
one fixed base modifier per base; card-tag lines lean to the class's cards.

**Check after building.** Swings by slot, setup pick rate when owned (smart bot), clear rate vs the old set, and rule
fires per reaction line (trace).

**Built (11-27, branch card-redesign-2026-11-27).** `PLAY <card>` (a RETRIGGER of a named card, `retrigger_play:`, swung
after your next hit, on the strip or not) and `RETRIGGER tag:<tag>`; 12 reaction families as rare (poetic) suffixes in
`CardSets/redesign-2026-11-27/ItemMods.json` + `Modifications.json` (generated by `build-card-set.py`, loaded on top of the
game's files only while the set is active); the bot values a card-playing line only when its cards can feed it and adds
strip points to cards a worn line answers (synergy-bot.json `reactionStripBonus`, `reactionUnfedShare`). Tests:
`ReactionLinesTests`.

**Measured (L13, seed 11, 8x4 per class).** As rare suffixes they almost never reach worn gear: 87% of worn pieces are plain
Commons, 2% of L23 fights wore one, clear rate unchanged. Forced onto every item (`--affix mod:<family>`), retrigger damage
rises to 2.7% of hero damage (Lucky), 1.7% (Culling), 1.2% (Brimming), under 0.5% for the rest, and clear rates (58-66%) stay
below a forced Vampiric line (68%). Pressing / Steadfast do not move slot reach (63 / 34 / 3%): most L13 strips are two cards.

## 8. Migration

- **221 → 37 hero cards + 3 enemy-only cards.**
  - Old card names load as their nearest new card through `ActionLoader` aliases, so saves keep working.
  - Gear that grants a cut card is granted the nearest new card instead.
- **Skill trees** mention 28 card names (the hybrid cards, AVENGE, CONCENTRATED CHAOS, READ BOOK, …). Each node gets rewritten against role tags or the new cards.
- **Enemy kits** move to these cards (they still use the old bundle format).
- **Balance:** a new card set needs the full measure (balance-loop measure, then the class spread).
- **Bare lines:** none of the 221 current cards change meaning (they all name their event); the parser change only adds a spelling.
- **Sheet:** a new tab with the 37 cards, written by `PUSH_ACTION_MODEL`.

## Questions

- Q1 **Size:** 37 cards (this draft), or closer to D5.2's ~80 hero cards with more variants per role?
- Q2 **CASH IN payout:** one card whose `INTO` (damage, heal, Guard, Haste, …) is rolled on the item that grants it, or one plain card (damage only)?
- Q3 **Dice cards:**
  - Add one grammar piece, `GRANT ADVANTAGE FOR rolls n`, for a LUCK card?
  - Cut exploding dice?
- Q4 **Material converts:** one CONVERT design filled in by the set (this draft), or each material keeps its own card?
- Q5 **The retire list in §6:** agree, or keep any of them on cards?
- Q6 **Starter pattern (P5):** the same for every class (1 status, 3 at Close)?
