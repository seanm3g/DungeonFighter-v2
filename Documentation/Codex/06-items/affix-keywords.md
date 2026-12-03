[Codex](../README.md) › [Items](README.md) › Affix keywords

# Affix keywords

Every keyword an item line can carry. A mod family is a ladder of tiers; each tier has its own keyword, which is
the line's name on the tooltip and, for the item's best prefix and best suffix, a word in the item's name. This page
lists every tier keyword of every family, base data and card sets.

**Zoom out:** [Items](README.md) · **Related:** [base-modifiers-and-lines.md](base-modifiers-and-lines.md),
[item-generation.md](item-generation.md), [materials-and-sets.md](materials-and-sets.md),
[../03-rules/rule-vocabulary.md](../03-rules/rule-vocabulary.md)

## Design intent

- Every family tier has its own name (2026-11-15), so the keyword alone tells the player the family and the tier.
- Tier words climb with item level on one shared ladder: L1, 6, 14, 25, 40, 60, 80 (Quality has its own).
- Common-only "Uncanny" tiers are the high rolls only a Common can get; the word marks the line, not a new family.

## How it works

### Reading the tables

- Each section has two tables. The first says what a family does and the range its lowest and highest tier roll;
  `n` in an effect is the rolled value. The second is the keyword ladder: columns L1 … L80 are the item level a tier
  needs (`level`), and a tier rolls only within the top 3 tier steps the item level reaches (`affinity.tierWindow`).
  *Reads* holds the words every tier of the family shares, so *of …* with **Brawn** reads "of Brawn".
- **Uncanny twins.** 33 families (every stat-pool family except Quality) carry a
  Common-only twin at each tier: the same keyword with "Uncanny" inserted before the tier word, rolling higher
  values. `Rough` → `Uncanny Rough`; `of Brawn` → `of Uncanny Brawn`; `of the Young Bear` → `of the Uncanny Young
  Bear`. The twins are not repeated below.
- **Item name.** `[Uncanny] [best prefix keyword] [Material] Base [best suffix keyword]`, best = highest tier of that
  affix (first rolled wins ties); an Uncanny line moves one "Uncanny" to the front of the name ("Uncanny Wicked Iron
  Cuirass of the Ox"). Every line still shows on the tooltip under its own keyword.

### Stat suffixes: descriptors (Common items)

| Family | Effect | Lowest tier | Highest tier |
|---|---|--:|--:|
| **Might** | +n% strength | 10.8–17.2 | 62.4–73.1 |
| **Grace** | +n% agility | 16.1–25.7 | 93.2–109.2 |
| **Finesse** | +n% technique | 3.4–5.5 | 20–23.4 |
| **Wit** | +n% intelligence | 4.9–7.8 | 28.4–33.3 |
| **Vigor** | +n% max health | 4.8–7.7 | 27.8–32.6 |
| **Warding** | +n% defense | 1.2–1.9 | 7–8.2 |
| **Mending** | +n health regen | 0.8–1.3 | 4.6–5.4 |
| **Fortune** | +n magic find | 0.95–1.5 | 5.5–6.5 |

Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):

| Family | Reads | L1 | L6 | L14 | L25 | L40 | L60 | L80 |
|---|---|---|---|---|---|---|---|---|
| **Might** | *of …* | Brawn | Might | Strength | Power | Force | Titans | Colossi |
| **Grace** | *of …* | Ease | Grace | Agility | Nimbleness | Celerity | Gales | Zephyrs |
| **Finesse** | *of …* | Skill | Finesse | Craft | Artistry | Precision | Mastery | Perfection |
| **Wit** | *of …* | Wit | Insight | Intellect | Wisdom | Brilliance | Genius | Enlightenment |
| **Vigor** | *of …* | Health | Vigor | Vitality | Stamina | Fortitude | Endurance | Immortality |
| **Warding** | *of …* | Guarding | Warding | Shielding | Bulwarks | Ramparts | Bastions | Citadels |
| **Mending** | *of …* | Healing | Mending | Restoration | Renewal | Rejuvenation | Regrowth | Rebirth |
| **Fortune** | *of …* | Luck | Fortune | Plenty | Riches | Treasure | Bounty | Providence |

### Stat suffixes: animals (Uncommon items)

| Family | Effect | Lowest tier | Highest tier |
|---|---|--:|--:|
| **Strength** | +n% strength | 13.4–21.5 | 78–91.4 |
| **Agility** | +n% agility | 20.1–32.1 | 116.5–136.6 |
| **Technique** | +n% technique | 4.3–6.9 | 25–29.3 |
| **Intelligence** | +n% intelligence | 6.1–9.8 | 35.5–41.6 |
| **Life** | +n% max health | 6–9.6 | 34.8–40.8 |
| **Defense** | +n% defense | 1.5–2.4 | 8.7–10.2 |
| **Regeneration** | +n health regen | 1–1.6 | 5.8–6.8 |
| **Magic Find** | +n magic find | 1.2–1.9 | 6.9–8.1 |
| **Griffin** | Strength + Agility | 8.1–12.9 | 46.8–54.8 |
| **Minotaur** | Strength + Life | 8.1–12.9 | 46.8–54.8 |
| **Sphinx** | Intelligence + Technique | 3.7–5.9 | 21.3–25 |
| **Basilisk** | Technique + Defense | 2.6–4.1 | 15–17.6 |
| **Phoenix** | Regeneration + Intelligence | 0.6–0.96 | 3.5–4.1 |
| **Kraken** | Life + Defense | 3.6–5.8 | 20.9–24.5 |

Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):

| Family | Reads | L1 | L6 | L14 | L25 | L40 | L60 | L80 |
|---|---|---|---|---|---|---|---|---|
| **Strength** | *of the …* | Young Bear | Bear | Great Bear | Dire Bear | Elder Bear | Ancient Bear | Primal Bear |
| **Agility** | *of the …* | Young Fox | Fox | Great Fox | Dire Fox | Elder Fox | Ancient Fox | Primal Fox |
| **Technique** | *of the …* | Young Spider | Spider | Great Spider | Dire Spider | Elder Spider | Ancient Spider | Primal Spider |
| **Intelligence** | *of the …* | Young Owl | Owl | Great Owl | Dire Owl | Elder Owl | Ancient Owl | Primal Owl |
| **Life** | *of the …* | Young Ox | Ox | Great Ox | Dire Ox | Elder Ox | Ancient Ox | Primal Ox |
| **Defense** | *of the …* | Young Tortoise | Tortoise | Great Tortoise | Dire Tortoise | Elder Tortoise | Ancient Tortoise | Primal Tortoise |
| **Regeneration** | *of the …* | Young Salamander | Salamander | Great Salamander | Dire Salamander | Elder Salamander | Ancient Salamander | Primal Salamander |
| **Magic Find** | *of the …* | Young Magpie | Magpie | Great Magpie | Dire Magpie | Elder Magpie | Ancient Magpie | Primal Magpie |
| **Griffin** | *of the …* | Young Griffin | Griffin | Great Griffin | Dire Griffin | Elder Griffin | Ancient Griffin | Primal Griffin |
| **Minotaur** | *of the …* | Young Minotaur | Minotaur | Great Minotaur | Dire Minotaur | Elder Minotaur | Ancient Minotaur | Primal Minotaur |
| **Sphinx** | *of the …* | Young Sphinx | Sphinx | Great Sphinx | Dire Sphinx | Elder Sphinx | Ancient Sphinx | Primal Sphinx |
| **Basilisk** | *of the …* | Young Basilisk | Basilisk | Great Basilisk | Dire Basilisk | Elder Basilisk | Ancient Basilisk | Primal Basilisk |
| **Phoenix** | *of the …* | Young Phoenix | Phoenix | Great Phoenix | Dire Phoenix | Elder Phoenix | Ancient Phoenix | Primal Phoenix |
| **Kraken** | *of the …* | Young Kraken | Kraken | Great Kraken | Dire Kraken | Elder Kraken | Ancient Kraken | Primal Kraken |

Hybrid creatures roll each part at 60% of its range at the same tier (`hybridPartShare`).

### Stat prefixes

| Family | Effect | Lowest tier | Highest tier |
|---|---|--:|--:|
| **Brutality** | DAMAGE | 0.66–1.1 | 3.8–4.5 |
| **Aim** | HIT | 4.2–6.8 | 24.6–28.8 |
| **Menace** | CRIT | 3.1–5 | 18.1–21.2 |
| **Poise** | COMBO | 0.55–0.87 | 3.2–3.7 |
| **Swiftness** | SPEED | 0.02–0.03 | 0.12–0.14 |
| **Flurry** | MULTI-HIT | 0.04–0.06 | 0.22–0.26 |
| **Amplify** | AMP | 0.04–0.06 | 0.21–0.24 |
| **Savage** | Brutality + Menace | 0.4–0.63 | 2.3–2.7 |
| **Flowing** | Poise + Swiftness | 0.33–0.52 | 1.9–2.2 |
| **Precise** | Aim + Menace | 2.5–4.1 | 14.7–17.3 |
| **Echoing** | Amplify + Flurry | 0.02–0.04 | 0.13–0.14 |

Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):

| Family | Reads | L1 | L6 | L14 | L25 | L40 | L60 | L80 |
|---|---|---|---|---|---|---|---|---|
| **Brutality** |  | Rough | Heavy | Brutal | Crushing | Ruinous | Devastating | Cataclysmic |
| **Aim** |  | Steady | Sure | True | Keen | Unerring | Infallible | Fated |
| **Menace** |  | Sharp | Wicked | Deadly | Lethal | Murderous | Merciless | Executioner's |
| **Poise** |  | Balanced | Poised | Graceful | Fluid | Harmonious | Masterful | Transcendent |
| **Swiftness** |  | Quick | Swift | Fleet | Rapid | Blurring | Lightning | Timeless |
| **Flurry** |  | Twin | Darting | Flurrying | Volleying | Storming | Myriad | Endless |
| **Amplify** |  | Focused | Honed | Amplified | Empowered | Overcharged | Exalted | Apotheotic |
| **Savage** |  | Feral | Savage | Vicious | Ferocious | Bloodthirsty | Rampaging | Primeval |
| **Flowing** |  | Nimble | Flowing | Streaming | Rushing | Cascading | Torrential | Tidal |
| **Precise** |  | Careful | Precise | Exacting | Surgical | Pinpoint | Flawless | Immaculate |
| **Echoing** |  | Ringing | Echoing | Reverberating | Thundering | Booming | Clamorous | Deafening |

### Quality

Quality scales the base's own stats; its ladder has its own item levels.

| Keyword | Item level |
|---|---|
| Worn | 1 |
| Second Hand | 8 |
| Like New | 18 |
| New | 30 |
| Perfect | 45 |
| Masterwork | 60 |
| Heirloom | 80 |
| Cosmic | 101 |

### Material-pool prefixes (rule lines)

`{n}` in the rule is the rolled value. A family with a materials filter rolls only on those materials.

| Family | Effect | Materials | Lowest tier | Highest tier |
|---|---|---|--:|--:|
| **Listening** | LISTEN | any | 1 | 3 |
| **Attuned** | TUNE | any | 1 | 3 |
| **Charged-Up** | STORECOND | any | 5–8 | 29–34 |
| **Doubled** | COUNTSDOUBLE | any | 1 | 3 |
| **Spiteful** | `ONTAKEHIT CHANCE {n}% -> COUNTAS ONCRITICAL` | Bone, Cloth, Glass | 20–30 | 100 |
| **Resonant** | `ONCOMBO CHANCE {n}% -> COUNTAS ONTAKEHIT` | Bone, Cloth, Willow | 20–30 | 100 |
| **Measured** | `ONCONSECUTIVEATTACK CHANCE {n}% -> COUNTAS ONFOCUS` | Mithril, Silver | 20–30 | 100 |
| **Syncopated** | `ONCRITICAL CHANCE {n}% -> COUNTAS ONTURN` | Bronze, Glass, Unknown | 20–30 | 100 |
| **Headhunter's** | `ONKILL CHANCE {n}% -> COUNTAS ONHEALTHTHRESHOLD` | Iron, Obsidian | 20–30 | 100 |
| **Frayed** | `ONTAKEHIT EVERY 3 -> ADD temphp {n}` | Bone, Cloth | 2–4 | 14–17 |
| **Smouldering** | `ONODD IF COUNT:ONODD>=1 -> APPLY burn {n}` | Wood | 1 | 3 |
| **Gritted** | `ONCONNECT EVERY 3 -> ADD harden {n}` | Crystal, Stone | 1 | 3 |
| **Grim** | `ONHEALTHTHRESHOLD CHANCE {n}% -> COUNTAS ONSLOW` | Gold, Iron | 20–30 | 100 |
| **Weighted** | `ONSLOW CHANCE {n}% -> COUNTAS ONCOMBOEND` | Gold, Steel | 20–30 | 100 |
| **Exultant** | `ONCOMBOEND CHANCE {n}% -> COUNTAS ONATTACK` | Shadow, Steel | 20–30 | 100 |
| **Restless** | `ONATTACK CHANCE {n}% -> COUNTAS ONCONSECUTIVEATTACK` | Mithril, Shadow | 20–30 | 100 |
| **Scrying** | `ONFOCUS CHANCE {n}% -> COUNTAS ONKILL` | Obsidian, Silver | 20–30 | 100 |
| **Rhythmic** | `ONTURN CHANCE {n}% -> COUNTAS ONCONNECT` | Bronze, Crystal, Stone, Unknown | 20–30 | 100 |
| **Prismatic** | `ONCONNECT CHANCE {n}% -> COUNTAS ONCOMBO` | Crystal, Stone, Willow | 20–30 | 100 |
| **Cryptic** | `ONTURN EVERY 3 -> ADD focus {n}` | Bronze, Unknown | 1 | 3 |
| **Peculiar** | `ONFIRSTHIT -> APPLY expose {n}` | Strange | 1 | 3 |
| **Ominous** | `ONAFTERMISS -> ADD fortify {n}` | Celestial | 1 | 3 |
| **Follow-Through** | `WHILE IF SLOT=2 -> DAMAGE +{n}%` | any | 6–10 | 36–42 |
| **Third-Strike** | `WHILE IF SLOT=3 -> DAMAGE +{n}%` | any | 8–12 | 44–51 |
| **Late-Blooming** | `WHILE IF SLOT>=4 -> DAMAGE +{n}%` | any | 5–8 | 29–34 |
| **Sighting** | `WHILE IF SLOT=2 -> CRIT +{n}` | any | 1 | 3 |
| **Steadied** | `WHILE IF SLOT=3 -> HIT +{n}` | any | 1 | 3 |

Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):

| Family | Reads | L1 | L6 | L14 | L25 | L40 | L60 | L80 |
|---|---|---|---|---|---|---|---|---|
| **Listening** |  | Heeding | Attentive | Hearkening | Listening | Keen-Eared | All-Hearing | Omniscient |
| **Attuned** |  | Tuned | Pitched | Tempered | Attuned | Consonant | Harmonized | Symphonic |
| **Charged-Up** |  | Primed | Charged | Crackling | Charged-Up | Surging | Supercharged | Thunderstruck |
| **Doubled** |  | Paired | Matched | Twinned | Doubled | Mirrored | Redoubled | Manifold |
| **Spiteful** |  | Petty | Sullen | Bitter | Spiteful | Rancorous | Vengeful | Implacable |
| **Resonant** |  | Humming | Droning | Chiming | Resonant | Pealing | Thrumming | Sonorous |
| **Measured** |  | Careful-Handed | Deliberate | Paced | Measured | Calibrated | Metered | Metronomic |
| **Syncopated** |  | Offbeat | Skipping | Lilting | Syncopated | Swung | Polyrhythmic | Contrapuntal |
| **Headhunter's** |  | Tracker's | Stalker's | Bounty-Hunter's | Headhunter's | Manhunter's | Skullreaver's | Kingslayer's |
| **Frayed** |  | Worn-Edged | Threadbare | Tattered | Frayed | Shredded | Unraveling | Unwoven |
| **Smouldering** |  | Warm | Glowing | Smoking | Smouldering | Simmering | Seething | Volcanic |
| **Gritted** |  | Clenched | Set-Jawed | Stubborn | Gritted | Steel-Jawed | Ironjawed | Unbreaking |
| **Grim** |  | Dour | Somber | Bleak | Grim | Mournful | Funereal | Deathly |
| **Weighted** |  | Heavy-Set | Stout | Ballasted | Weighted | Laden | Anchored | Immovable |
| **Exultant** |  | Glad | Cheerful | Jubilant | Exultant | Elated | Triumphant | Glorious |
| **Restless** |  | Fidgeting | Twitching | Antsy | Restless | Unquiet | Unsleeping | Ceaseless |
| **Scrying** |  | Peering | Glimpsing | Gazing | Scrying | Seeing | Farseeing | All-Seeing |
| **Rhythmic** |  | Tapping | Clapping | Stomping | Rhythmic | Pounding | Drumming | Earthshaking |
| **Prismatic** |  | Glinting | Gleaming | Shimmering | Prismatic | Dazzling | Iridescent | Radiant |
| **Cryptic** |  | Veiled | Hooded | Shrouded | Cryptic | Arcane | Enigmatic | Unknowable |
| **Peculiar** |  | Odd | Quirky | Curious | Peculiar | Outlandish | Bizarre | Eldritch |
| **Ominous** |  | Foreboding | Shadowed | Portentous | Ominous | Baleful | Doom-Laden | Apocalyptic |
| **Follow-Through** |  | Following | Trailing | Continuing | Follow-Through | Relentless | Unbroken | Unending |
| **Third-Strike** |  | Thrice-Struck | Thrice-Rung | Triplet | Third-Strike | Trinity | Triple-Tolled | Thrice-Blessed |
| **Late-Blooming** |  | Patient | Waiting | Biding | Late-Blooming | Ripening | Long-Awaited | Harvest |
| **Sighting** |  | Eyeing | Spotting | Marking | Sighting | Targeting | Deadeyed | Hawkeyed |
| **Steadied** |  | Steadying | Settled | Braced | Steadied | Planted | Unshaking | Mountain-Still |

### Mechanic suffixes (poetic phrases, Rare items and up)

| Family | Effect | Lowest tier | Highest tier |
|---|---|--:|--:|
| **Burning** | BURN | 4.3–6.9 | 24.9–29.2 |
| **Venom** | POISON | 1–1.6 | 5.8–6.8 |
| **Bleeding** | BLEED | 20–32 | 116–136 |
| **Opening** | OPENER | 6–10 | 36–42 |
| **Closing** | FINISHER | 6–10 | 36–42 |
| **Bloodbound** | BLOODPRICE | 8–12 | 44–51 |
| **Vampiric** | `ONCONNECT -> HEAL {n}%` | 3–5 | 17–20 |
| **Thorned** | `ONTAKEHIT -> REFLECT {n}%` | 11–18 | 65–76 |
| **Butcher's** | `WHILE -> DAMAGE +{n}% PER TARGET bleed` | 1–2 | 7–8 |
| **Leaden** | `WHILE IF TARGET slow -> DAMAGE +{n}%` | 6–10 | 36–42 |
| **Bloodied** | `WHILE IF HP<50 -> CRIT +{n}` | 1 | 4–5 |
| **Towering** | `WHILE -> ARMOR +{n}%; WHILE -> SPEED -10%` | 20–32 | 116–136 |
| **Ponderous** | `WHILE -> DAMAGE +{n}%; WHILE -> SPEED -8%` | 6–10 | 36–42 |
| **Headsman's** | `WHILE IF TARGET HP<30 -> DAMAGE +{n}%` | 12–20 | 72–85 |
| **Berserker's** | `WHILE IF HP<50 -> DAMAGE +{n}%` | 10–16 | 58–68 |
| **Concussive** | `ONCRITICAL EVERY 2 -> APPLY stun {n}` | 1 | 3 |
| **Prying** | `ONCONNECT EVERY 2 -> APPLY expose {n}` | 1 | 3 |
| **Sapping** | `ONCONNECT EVERY 3 -> APPLY weaken {n}` | 1 | 3 |
| **Envenomed** | `ONODD -> APPLY poison {n}` | 2–3 | 12–14 |
| **Jester's** | `ONMISS -> GRANT TECH {n} FOR fight` | 1 | 4–5 |
| **Silvered** | `WHILE IF PREFIX undead -> DAMAGE +{n}%` | 12–20 | 72–85 |
| **Giantslaying** | `WHILE IF PREFIX giant -> DAMAGE +{n}%` | 12–20 | 72–85 |
| **Hourglass** | `ONSTATUSAPPLY:slow -> GRANT AGI {n} FOR fight` | 1 | 3 |
| **Ember-Woven** | `ONSTATUSAPPLY:burn -> GRANT INT {n} FOR fight` | 1 | 3 |
| **Ledgered** | `ONCASH IF SPENT>=10 -> ADD focus {n}` | 1 | 3 |
| **Mismatched** | `WHILE IF DISTINCT>=4 -> DAMAGE +{n}%` | 5–8 | 29–34 |
| **Linked** | `WHILE IF STEP>=2 -> DAMAGE +{n}%` | 4–6 | 23–27 |
| **Winged** | `ONATTACK IF LENGTH<0.7 -> ADD harden {n}` | 1 | 3 |
| **Feasting** | `ONKILL -> HEAL {n}` | 5–8 | 29–34 |
| **Hunter's** | `WHILE IF TARGET mark -> ARMOR +{n}%` | 10–16 | 58–68 |
| **Trophy-Strung** | `ONKILL EVERY 3 -> GRANT HIT {n} FOR dungeon` | 1 | 3 |
| **Bountied** | `ONKILL IF TARGET mark -> GRANT CRIT {n} FOR dungeon` | 1 | 3 |

Keywords by item level (*Reads* is the words every tier shares; the cells fill the …):

| Family | Reads | L1 | L6 | L14 | L25 | L40 | L60 | L80 |
|---|---|---|---|---|---|---|---|---|
| **Burning** | *… Flame* | Warmed by | Touched by | Kissed by | Wreathed in | Forged in | Crowned in | Born of |
| **Venom** | *… the Serpent* | Grazed by | Nicked by | Kissed by | Bitten by | Fed by | Sworn to | Crowned by |
| **Bleeding** | *… for the Fallen* | Scarred | Cut | Bled | Wept | Sworn | Emptied | Drowned |
| **Opening** | *Danced …* | Before Dawn | at Dawn | at Sunrise | in Daylight | at Noon | Beneath the Sun | Upon the Sun |
| **Closing** | *Given by … Hands* | Steady | Tired | Weary | Failing | Dying | Cold | Dead |
| **Bloodbound** | *… Debt* | Lent Against | Borrowed Against | Pledged Against | Gambled by | Sold for | Bound by Blood | Damned by Blood |
| **Vampiric** | *… Blood* | Tasted of | Sipped of | Drank of | Bathed in | Steeped in | Drowned in | Made of |
| **Thorned** | *… on Edge* | Rested | Sat | Slept | Cradled | Raised | Crowned | Enthroned |
| **Butcher's** | *Worn to …* | the Skin | the Flesh | the Sinew | the Bone | the Marrow | the Soul | Nothing |
| **Leaden** | *Held …* | for a Moment | for a Beat | for a Sigh | in Breath | Past Breath | Beyond Breath | Forever |
| **Bloodied** | *Carried …* | til Noon | til Dusk | til Midnight | til Waking | til Winter | til the Grave | Beyond the Grave |
| **Towering** | *Named After …* | a Neighbor | a Cousin | an Uncle | a Father | a Lord | a King | a God |
| **Ponderous** | *Burden of …* | Strangers | Friends | Neighbors | Kin | Elders | Ancestors | Ages |
| **Headsman's** | *Claimed by …* | Many | Some | Few | One | None | Death | the Void |
| **Berserker's** | *… Rage* | Stirred by | Roused by | Woken by | Lost to | Ruled by | Consumed by | Become |
| **Concussive** | *… of Will* | Short | Low | Lacking | Lost | Bereft | Robbed | Emptied |
| **Prying** | *Dipped in …* | Dusk | Starlight | Twilight | Moonlight | Midnight | Eclipse | the Void |
| **Sapping** | *Absent …* | for a Breath | for a While | for an Hour | for Long | for Years | Forever | from Memory |
| **Envenomed** | *… in Secret* | Whispered | Murmured | Spoken | Hushed | Sealed | Buried | Lost |
| **Jester's** |  | Lost and Found | Lost and Found Twice | Lost and Found Again | Lost and Found Thrice | Lost and Found Always | Lost and Found Forever | Never Lost |
| **Silvered** | *Kept in …* | Hope | Prayer | Trust | Faith | Vigil | Devotion | Sanctity |
| **Giantslaying** | *Carried by …* | a Cousin | a Brother | a Clan | a Company | an Army | a Legion | a Nation |
| **Hourglass** | *… Time* | Brushed by | Touched by | Kissed by | Held by | Embraced by | Kept by | Outside of |
| **Ember-Woven** |  | Spun from Sparks | Spun from Cinders | Woven from Embers | Woven from Coals | Forged from Flame | Forged from Wildfire | Forged from the Sun |
| **Ledgered** | *Owed to …* | a Stranger | a Friend | a Brother | an Heir | a House | a Dynasty | the Crown |
| **Mismatched** |  | Spotted by Dew | Beaded by Dew | Tarnished by Dew | Rusted by Dew | Pitted by Rust | Eaten by Rust | Crumbled to Rust |
| **Linked** |  | Shared by Strangers | Shared by Friends | Bound by Friends | Cherished by Lovers | Sworn by Lovers | Sworn by Soulmates | Sworn Beyond Death |
| **Winged** | *Hidden by …* | Haze | Mist | Fog | Rain | Gale | Storm | Tempest |
| **Feasting** | *… by a Sister* | Fed | Nursed | Mended | Healed | Raised | Blessed | Reborn |
| **Hunter's** | *Hidden …* | Nearby | Close | Within | Beneath | Deep | Below the World | Beyond the World |
| **Trophy-Strung** |  | Admired by a Child | Admired by a Village | Worshipped by a Child | Worshipped by a Village | Worshipped by a City | Worshipped by a Nation | Worshipped by the World |
| **Bountied** |  | Forgotten | Overlooked | Whispered | Forgotten and Remembered | Remembered | Remembered Forever | Sung Forever |

**Extra Action Slot**: one tier, keyword `Remembered by the Careless`, item level 20, +1 combo strip slot.

### Card set families

A card set adds its families while it is active; a family joins only if no base family has its name.

#### groundup-2026-11-29 (92 families)

| Keyword | Item level | Kind | Materials | Rule |
|---|--:|---|---|---|
| **Etched Bone** | 1 | material prefix | Bone | `ONMATERIAL EVERY 2 -> ADD harden 1` |
| **Bound Bone** | 8 | material prefix | Bone | `ONMATERIAL -> APPLY rattle 1` |
| **Forged Bone** | 20 | material prefix | Bone | `ONMATERIAL -> REFLECT 5` |
| **Runed Bone** | 40 | material prefix | Bone | `ONMATERIAL ONCE IF HP<30 -> ADD ward 1` |
| **Wrought Bone** | 60 | material prefix | Bone | `ONMATERIAL -> ADD temphp 2; ONGAIN:temphp IF temphp>=10 -> APPLY stagger 2` |
| **Etched Iron** | 1 | material prefix | Iron | `ONMATERIAL -> APPLY stagger 1` |
| **Bound Iron** | 8 | material prefix | Iron | `ONMATERIAL -> APPLY expose 1` |
| **Forged Iron** | 20 | material prefix | Iron | `ONMATERIAL -> APPLY weaken 1 THEN ADD harden 1` |
| **Runed Iron** | 40 | material prefix | Iron | `ONMATERIAL -> PURGE harden all` |
| **Wrought Iron** | 60 | material prefix | Iron | `ONMATERIAL -> APPLY stagger 2 ALL; ONKILL -> DAMAGE 1 PER OVERKILL RANDOM` |
| **Etched Steel** | 1 | material prefix | Steel | `ONMATERIAL -> ADD harden 1` |
| **Bound Steel** | 8 | material prefix | Steel | `ONMATERIAL -> APPLY stagger 1` |
| **Forged Steel** | 20 | material prefix | Steel | `ONMATERIAL -> GRANT HIT 1 FOR rolls 2` |
| **Runed Steel** | 40 | material prefix | Steel | `ONMATERIAL IF STEP>=3 -> ADD haste 2` |
| **Wrought Steel** | 60 | material prefix | Steel | `ONMATERIAL -> ADD harden 1; ONGAIN:harden IF harden>=4 -> STRIP repeat` |
| **Etched Bronze** | 1 | material prefix | Bronze | `ONMATERIAL EVERY 2 -> ADD fortify 1` |
| **Bound Bronze** | 8 | material prefix | Bronze | `ONMATERIAL EVERY 3 -> ADD haste 1` |
| **Forged Bronze** | 20 | material prefix | Bronze | `ONMATERIAL IF TURN>=3 -> APPLY rattle 1` |
| **Runed Bronze** | 40 | material prefix | Bronze | `ONMATERIAL EVERY 4 -> ADD ward 1` |
| **Wrought Bronze** | 60 | material prefix | Bronze | `ONMATERIAL -> ADD haste 1; ONGAIN:haste IF haste>=3 -> RETRIGGER next` |
| **Etched Gold** | 1 | material prefix | Gold | `ONMATERIAL -> ADD harden 1` |
| **Bound Gold** | 8 | material prefix | Gold | `ONMATERIAL -> APPLY weaken 1` |
| **Forged Gold** | 20 | material prefix | Gold | `ONMATERIAL -> REFLECT 5` |
| **Runed Gold** | 40 | material prefix | Gold | `ONMATERIAL EVERY 2 -> APPLY stun 1` |
| **Wrought Gold** | 60 | material prefix | Gold | `ONMATERIAL -> ADD harden 1; ONGAIN:harden IF harden>=4 -> APPLY slow 1` |
| **Etched Mithril** | 1 | material prefix | Mithril | `ONMATERIAL EVERY 2 -> ADD harden 1` |
| **Bound Mithril** | 8 | material prefix | Mithril | `ONMATERIAL EVERY 3 -> APPLY expose 1` |
| **Forged Mithril** | 20 | material prefix | Mithril | `ONMATERIAL -> GRANT COMBO 1 FOR rolls 1` |
| **Runed Mithril** | 40 | material prefix | Mithril | `ONMATERIAL IF HITSTREAK>=4 -> ADD haste 1` |
| **Wrought Mithril** | 60 | material prefix | Mithril | `ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=3 -> RETRIGGER finisher` |
| **Etched Glass** | 1 | material prefix | Glass | `ONMATERIAL -> APPLY brittle 1` |
| **Bound Glass** | 8 | material prefix | Glass | `ONMATERIAL -> APPLY mark 1` |
| **Forged Glass** | 20 | material prefix | Glass | `ONMATERIAL -> GRANT CRIT 2 FOR rolls 1` |
| **Runed Glass** | 40 | material prefix | Glass | `ONMATERIAL -> DAMAGE 15%` |
| **Wrought Glass** | 60 | material prefix | Glass | `ONMATERIAL -> APPLY brittle 1; ONSTATUSAPPLY:brittle IF TARGET brittle>=3 -> NEXTROLL 20` |
| **Etched Shadow** | 1 | material prefix | Shadow | `ONMATERIAL EVERY 3 -> APPLY bleed 1` |
| **Bound Shadow** | 8 | material prefix | Shadow | `ONMATERIAL EVERY 3 -> APPLY expose 1` |
| **Forged Shadow** | 20 | material prefix | Shadow | `ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1` |
| **Runed Shadow** | 40 | material prefix | Shadow | `ONMATERIAL IF EXTRAHITS>=2 -> APPLY bleed 2` |
| **Wrought Shadow** | 60 | material prefix | Shadow | `ONMATERIAL EVERY 2 -> ADD haste 1; ONGAIN:haste IF haste>=3 -> APPLY expose 2` |
| **Etched Obsidian** | 1 | material prefix | Obsidian | `ONMATERIAL -> ADD haste 2` |
| **Bound Obsidian** | 8 | material prefix | Obsidian | `ONMATERIAL -> APPLY bleed 3 RANDOM` |
| **Forged Obsidian** | 20 | material prefix | Obsidian | `ONMATERIAL -> HEAL 10` |
| **Runed Obsidian** | 40 | material prefix | Obsidian | `ONMATERIAL -> DAMAGE 1 PER OVERKILL RANDOM` |
| **Wrought Obsidian** | 60 | material prefix | Obsidian | `ONMATERIAL -> APPLY poison 3 ALL; ONTICK:poison EVERY 3 -> HEAL 2 HP` |
| **Etched Willow** | 1 | material prefix | Willow | `ONMATERIAL EVERY 3 -> ADD focus 1` |
| **Bound Willow** | 8 | material prefix | Willow | `ONMATERIAL EVERY 2 -> APPLY burn 1` |
| **Forged Willow** | 20 | material prefix | Willow | `ONMATERIAL -> GRANT COMBO 1 FOR slots 1` |
| **Runed Willow** | 40 | material prefix | Willow | `ONMATERIAL IF SLOT>=4 -> RETRIGGER next` |
| **Wrought Willow** | 60 | material prefix | Willow | `ONMATERIAL -> ADD focus 1; ONGAIN:focus IF focus>=4 -> STRIP loop` |
| **Etched Silver** | 1 | material prefix | Silver | `ONMATERIAL EVERY 2 -> ADD resist 1` |
| **Bound Silver** | 8 | material prefix | Silver | `ONMATERIAL EVERY 2 -> APPLY rattle 1` |
| **Forged Silver** | 20 | material prefix | Silver | `ONMATERIAL -> GRANT HIT 1 FOR rolls 1` |
| **Runed Silver** | 40 | material prefix | Silver | `ONMATERIAL IF focus>=3 -> ADD ward 1` |
| **Wrought Silver** | 60 | material prefix | Silver | `ONMATERIAL -> APPLY weaken 1; ONSTATUSAPPLY:weaken -> ADD focus 1` |
| **Etched Crystal** | 1 | material prefix | Crystal | `ONMATERIAL EVERY 4 -> APPLY burn 1` |
| **Bound Crystal** | 8 | material prefix | Crystal | `ONMATERIAL EVERY 4 -> APPLY expose 1` |
| **Forged Crystal** | 20 | material prefix | Crystal | `ONMATERIAL IF TARGET burn>=3 -> ADD focus 1` |
| **Runed Crystal** | 40 | material prefix | Crystal | `ONMATERIAL EVERY 5 -> APPLY burn 2 ALL` |
| **Wrought Crystal** | 60 | material prefix | Crystal | `ONMATERIAL EVERY 3 -> APPLY burn 1; ONTICK:burn EVERY 2 -> ADD focus 1` |
| **Steady** | 1 | mechanic prefix | any | `ONMATERIAL EVERY 3 -> GRANT COMBO 1 FOR rolls 1` |
| **Deep** | 10 | mechanic prefix | any | `WHILE IF STEP>=4 -> COMBO 2` |
| **Last Breath** | 25 | mechanic prefix | any | `WHILE IF ward>=1 -> EXEMPT COMBO; ONMISS -> SPEND ward 1` |
| **Unwavering** | 25 | mechanic prefix | any | `WHILE IF fortify>=2 -> EXEMPT COMBO; ONMISS -> SPEND fortify 2` |
| **of Long Reach** | 50 | mechanic suffix (rare) | any | `WHILE -> STRIPSLOT 1` |
| **Tactician's** | 10 | mechanic prefix | any | `ONMATERIAL ONCE PER FIGHT -> GRANT COMBO 2 FOR rolls 1` |
| **Vampiric (ground-up)** | 10 | mechanic prefix | any | `ONMATERIAL EVERY 2 -> HEAL 2%` |
| **Thorned (ground-up)** | 1 | mechanic prefix | any | `ONMATERIAL -> REFLECT 5` |
| **Opportunist** | 1 | mechanic prefix | any | `ONMATERIAL EVERY 2 -> GRANT DAMAGE 20% FOR rolls 1` |
| **Headsman's (ground-up)** | 10 | mechanic prefix | any | `WHILE IF TARGET HP<25 -> DAMAGE 15%` |
| **Lucky** | 10 | mechanic prefix | any | `ONMATERIAL EVERY 5 -> ADD focus 2` |
| **Plunderer's** | 25 | mechanic prefix | any | `ONMATERIAL ONCE PER FIGHT -> GRANT DAMAGE 3% FOR dungeon` |
| **Explorer's** | 10 | mechanic prefix | any | `WHILE -> FIND 5 PER CLEARED` |
| **Warded** | 1 | mechanic prefix | any | `ONMATERIAL ONCE PER FIGHT -> ADD resist 1` |
| **Etched Stone** | 1 | material prefix | Stone | `ONMATERIAL EVERY 4 -> ADD harden 1` |
| **Bound Stone** | 8 | material prefix | Stone | `ONMATERIAL EVERY 5 -> APPLY expose 1` |
| **Forged Stone** | 20 | material prefix | Stone | `ONMATERIAL EVERY 4 -> GRANT COMBO 1 FOR rolls 1` |
| **Etched Unknown** | 1 | material prefix | Unknown | `ONMATERIAL EVERY 3 -> ADD focus 1` |
| **Bound Unknown** | 8 | material prefix | Unknown | `ONMATERIAL EVERY 4 -> HEAL 3` |
| **Forged Unknown** | 20 | material prefix | Unknown | `ONMATERIAL EVERY 5 -> SHUFFLE FOE ENEMY STORE` |
| **Etched Strange** | 1 | material prefix | Strange | `ONMATERIAL -> APPLY expose 2` |
| **Bound Strange** | 8 | material prefix | Strange | `ONMATERIAL -> ADD ward 1` |
| **Forged Strange** | 20 | material prefix | Strange | `ONMATERIAL -> NEXTROLL 20` |
| **Etched Celestial** | 1 | material prefix | Celestial | `ONMATERIAL -> ADD focus 1` |
| **Bound Celestial** | 8 | material prefix | Celestial | `ONMATERIAL -> HEAL 2` |
| **Forged Celestial** | 20 | material prefix | Celestial | `ONMATERIAL -> GRANT COMBO 2 FOR rolls 1` |
| **Etched Wood** | 1 | material prefix | Wood | `ONMATERIAL EVERY 2 -> APPLY burn 1` |
| **Bound Wood** | 8 | material prefix | Wood | `ONMATERIAL EVERY 3 -> ADD fortify 1` |
| **Forged Wood** | 20 | material prefix | Wood | `ONMATERIAL -> GRANT COMBO 1 FOR rolls 1` |
| **Etched Cloth** | 1 | material prefix | Cloth | `ONMATERIAL EVERY 2 -> ADD temphp 2` |
| **Bound Cloth** | 8 | material prefix | Cloth | `ONMATERIAL EVERY 3 -> ADD resist 1` |
| **Forged Cloth** | 20 | material prefix | Cloth | `ONMATERIAL -> ADD haste 1` |

#### redesign-2026-11-27 (12 families)

| Keyword | Item level | Kind | Materials | Rule |
|---|--:|---|---|---|
| **That Answers** (Answering), n = 20 | 1 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TAG setup -> RETRIGGER tag:payoff` |
| **That Replies in Kind** (Answering), n = 30 | 25 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TAG setup -> RETRIGGER tag:payoff` |
| **That Has the Last Word** (Answering), n = 40 | 55 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TAG setup -> RETRIGGER tag:payoff` |
| **of Good Fortune** (Lucky), n = 19 | 1 | mechanic suffix (rare) | any | `ONCONNECT IF ROLL>={n} -> RETRIGGER finisher` |
| **Kissed by Luck** (Lucky), n = 18 | 25 | mechanic suffix (rare) | any | `ONCONNECT IF ROLL>={n} -> RETRIGGER finisher` |
| **Written in the Stars** (Lucky), n = 17 | 55 | mechanic suffix (rare) | any | `ONCONNECT IF ROLL>={n} -> RETRIGGER finisher` |
| **That Will Not Fall** (Stubborn), n = 12 | 1 | mechanic suffix (rare) | any | `ONCRITICALMISS -> NEXTROLL {n}` |
| **That Rises Again** (Stubborn), n = 15 | 25 | mechanic suffix (rare) | any | `ONCRITICALMISS -> NEXTROLL {n}` |
| **That Defies the Dice** (Stubborn), n = 18 | 55 | mechanic suffix (rare) | any | `ONCRITICALMISS -> NEXTROLL {n}` |
| **That Presses On** (Pressing), n = 2 | 1 | mechanic suffix (rare) | any | `ONCOMBO IF SLOT=1 -> GRANT COMBO {n} FOR rolls 1` |
| **That Drives Forward** (Pressing), n = 3 | 25 | mechanic suffix (rare) | any | `ONCOMBO IF SLOT=1 -> GRANT COMBO {n} FOR rolls 1` |
| **That Never Relents** (Pressing), n = 4 | 55 | mechanic suffix (rare) | any | `ONCOMBO IF SLOT=1 -> GRANT COMBO {n} FOR rolls 1` |
| **That Holds Fast** (Steadfast), n = 2 | 1 | mechanic suffix (rare) | any | `ONMISS -> GRANT COMBO {n} FOR rolls 1` |
| **That Shakes It Off** (Steadfast), n = 3 | 25 | mechanic suffix (rare) | any | `ONMISS -> GRANT COMBO {n} FOR rolls 1` |
| **That Cannot Be Shaken** (Steadfast), n = 4 | 55 | mechanic suffix (rare) | any | `ONMISS -> GRANT COMBO {n} FOR rolls 1` |
| **That Culls the Weak** (Culling), n = 30 | 1 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TARGET HP<30 -> RETRIGGER tag:payoff` |
| **That Smells Blood** (Culling), n = 45 | 25 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TARGET HP<30 -> RETRIGGER tag:payoff` |
| **That Grants No Mercy** (Culling), n = 60 | 55 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF TARGET HP<30 -> RETRIGGER tag:payoff` |
| **That Strikes Back** (Retorting), n = 25 | 1 | mechanic suffix (rare) | any | `ONTAKEHIT CHANCE {n}% IF HP<50 -> RETRIGGER opener` |
| **That Repays in Kind** (Retorting), n = 35 | 25 | mechanic suffix (rare) | any | `ONTAKEHIT CHANCE {n}% IF HP<50 -> RETRIGGER opener` |
| **That Avenges Every Wound** (Retorting), n = 50 | 55 | mechanic suffix (rare) | any | `ONTAKEHIT CHANCE {n}% IF HP<50 -> RETRIGGER opener` |
| **Filled to the Brim** (Brimming) | 1 | mechanic suffix (rare) | any | `ONSTOREFULL -> PLAY CONVERT` |
| **Overflowing** (Brimming) | 25 | mechanic suffix (rare) | any | `ONSTOREFULL -> PLAY CONVERT` |
| **Bursting at the Seams** (Brimming) | 55 | mechanic suffix (rare) | any | `ONSTOREFULL -> PLAY CONVERT` |
| **That Topples Towers** (Toppling), n = 25 | 1 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:stagger CHANCE {n}% IF TARGET stagger>=3 -> PLAY TOPPLE` |
| **That Fells Giants** (Toppling), n = 35 | 25 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:stagger CHANCE {n}% IF TARGET stagger>=3 -> PLAY TOPPLE` |
| **That Shakes the Earth** (Toppling), n = 50 | 55 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:stagger CHANCE {n}% IF TARGET stagger>=3 -> PLAY TOPPLE` |
| **That Flenses** (Flensing), n = 25 | 1 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:bleed CHANCE {n}% IF TARGET bleed>=3 -> PLAY FAN OF KNIVES` |
| **That Flays to the Bone** (Flensing), n = 35 | 25 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:bleed CHANCE {n}% IF TARGET bleed>=3 -> PLAY FAN OF KNIVES` |
| **That Leaves Ribbons** (Flensing), n = 50 | 55 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:bleed CHANCE {n}% IF TARGET bleed>=3 -> PLAY FAN OF KNIVES` |
| **That Crests** (Cresting), n = 25 | 1 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:burn CHANCE {n}% IF TARGET burn>=3 -> PLAY CODA` |
| **That Surges to the Close** (Cresting), n = 35 | 25 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:burn CHANCE {n}% IF TARGET burn>=3 -> PLAY CODA` |
| **That Ends in Fire** (Cresting), n = 50 | 55 | mechanic suffix (rare) | any | `ONSTATUSAPPLY:burn CHANCE {n}% IF TARGET burn>=3 -> PLAY CODA` |
| **That Turns the Blade** (Bulwarked), n = 25 | 1 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF harden>=3 -> PLAY RIPOSTE` |
| **That Answers Every Blow** (Bulwarked), n = 35 | 25 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF harden>=3 -> PLAY RIPOSTE` |
| **That Was Never Breached** (Bulwarked), n = 50 | 55 | mechanic suffix (rare) | any | `ONCONNECT CHANCE {n}% IF harden>=3 -> PLAY RIPOSTE` |

### Template names no family rolls

These Modifications rows are not the template of any family, so no new item rolls them under this name. An old save
may still show one.

| Name | Effect |
|---|---|
| Reinforced | ARMOR |
| Precise | COMBO |
| Hardened | ARMOR |
| Short | HIT |
| Blessed | MAGIC FIND |
| Enchanted | MAGIC FIND |
| Charged | CRIT |
| Acrobatic | MULTI-HIT |
| Ancient | HEALTH BONUS |
| refined | AMP |
| Nimble | SPEED |
| Brutal | DAMAGE |
| Sturdy | HEALTH BONUS |

## System flow

```mermaid
flowchart LR
    FAM[("ItemMods family")] --> TIER["tier picked by item level"]
    TIER --> KW["keyword"]
    KW --> TT["tooltip line"]
    KW -->|"best prefix / best suffix"| NAME["item name"]
```

## Data and knobs

| Data / knob | Holds |
|---|---|
| ItemMods `tiers[].keyword`, `level`, `maxRarity` | the keyword, its item level, Common-only twins |
| Modifications `Name`, `Effect`, `crossWire` | what a `mod` family's line does |
| StatBonuses | suffix line templates for `stat` families |
| Card set ItemMods / Modifications | extra families while the set is active |
| `lootSystem.itemGeneration.affinity.tierWindow` | top tier steps that can roll |

## Connections

- Reads: [item-generation.md](item-generation.md) (which tier rolls), [materials-and-sets.md](materials-and-sets.md)
  (materials filters).
- Read by: [base-modifiers-and-lines.md](base-modifiers-and-lines.md), [../04-cards/card-sets.md](../04-cards/card-sets.md).
