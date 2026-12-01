"""Builds the item generation data for the 2026-11-14 redesign (Documentation/ITEM_GENERATION_REDESIGN_2026-11-14.md).

Writes / updates, in GameData/:
  ItemMods.json     mod families with tier ladders (keyword, value range, item level, weight, rarity requirement)
  Weapons.json      + class, damageMin / damageMax (tier-scaled, fixed per base), modifier
  Armor.json        + class, defenseMin / defenseMax, modifier
  RarityTable.json  + MinLevel, MinLines, MaxLines, Explode (old StatBonuses / ActionBonuses / Modifications columns dropped)

Sources: StatBonuses.json (stat suffixes + animal suffixes), Modifications.json (adjectives, RULE
prefixes, affix templates), PrefixMaterialQuality.json (Quality), Actions.json + BaseModifiers.json (base modifiers).

Re-run after editing the ladders below; it overwrites ItemMods.json and the generated catalog columns.
Usage: python -I Scripts/build-item-mods.py [--gamedata GameData]
"""
import argparse
import json
import os
import re
from collections import Counter, defaultdict

CLASSES = ["barbarian", "warrior", "rogue", "wizard"]
ATTR_CLASS = {"strength": "barbarian", "agility": "warrior", "technique": "rogue", "intelligence": "wizard"}

# Normal ladder: 7 tiers. (item level, value multiplier range on the family's base value, weight)
STAT_LADDER = [
    (1, 0.5, 0.8, 100), (6, 0.8, 1.1, 140), (14, 1.1, 1.5, 180), (25, 1.5, 1.9, 220),
    (40, 1.9, 2.4, 260), (60, 2.4, 2.9, 300), (80, 2.9, 3.4, 340),
]
# Common-only tier above each normal tier: same level, values past that tier's max, rarer.
EXCEPTIONAL_LOW, EXCEPTIONAL_HIGH, EXCEPTIONAL_WEIGHT = 1.05, 1.5, 0.25
# Keyword word for those tiers ("Uncanny Sharp", "of the Uncanny Ox"); "Lucky" is the Leather roll advantage.
EXCEPTIONAL_WORD = "Uncanny"
# Every family climbs the animal ladder (Documentation/ITEM_MOD_AFFINITY_2026-11-30.md): statuses, rules and material
# lines too, 7 tiers, values = the family's base value x the tier's range. Uncanny tiers stay on stat families (material
# and mechanic lines never roll on a Common).
STATUS_LADDER = RULE_LADDER = MATERIAL_LADDER = STAT_LADDER
# Valueless cross-wires (`ONX CHANCE {n}% -> COUNTAS ONY`) scale their chance instead.
CHANCE_LADDER = [(20, 30), (30, 40), (40, 55), (55, 70), (70, 85), (85, 100), (100, 100)]

# Stat suffixes are animals (Documentation/AFFIX_PASS_2026-11-15.md section 4b): one animal per body stat, and one
# shared tier ladder for every animal ("of the Young Bear" ... "of the Primal Bear"). Suffixes never repeat a prefix's
# combat number: Damage / Hit / Crit / Combo / Speed live on prefixes only, Health / Defense / Magic find on suffixes.
TIER_WORDS = ["Young", "", "Great", "Dire", "Elder", "Ancient", "Primal"]


def animal_ladder(animal):
    return [(w + " " + animal).strip() for w in TIER_WORDS]


SUFFIX_STATS = {
    # StatType: (family, animal, description, tags, integer)
    "STR": ("Strength", "Bear", "+{n}% strength", ["str", "strength", "barbarian"], False),
    "AGI": ("Agility", "Fox", "+{n}% agility", ["agi", "agility", "warrior"], False),
    "TEC": ("Technique", "Spider", "+{n}% technique", ["tec", "technique", "rogue"], False),
    "INT": ("Intelligence", "Owl", "+{n}% intelligence", ["int", "intelligence", "wizard"], False),
    "Health": ("Life", "Ox", "+{n}% max health", ["health", "defense", "barbarian", "ontakehit"], False),
    "Armor": ("Defense", "Tortoise", "+{n}% defense", ["armor", "defense", "ontakehit"], False),
    "HealthRegen": ("Regeneration", "Salamander", "+{n} health regen", ["regen", "health", "defense"], False),
    "MagicFind": ("Magic Find", "Magpie", "+{n} magic find", ["luck", "magicfind"], False),
}

# Hybrid creatures: two body stats in one suffix, each part at lootSystem.itemGeneration.hybridPartShare.
SUFFIX_HYBRIDS = [
    ("Griffin", ["Strength", "Agility"]),
    ("Minotaur", ["Strength", "Life"]),
    ("Sphinx", ["Intelligence", "Technique"]),
    ("Basilisk", ["Technique", "Defense"]),
    ("Phoenix", ["Regeneration", "Intelligence"]),
    ("Kraken", ["Life", "Defense"]),
]
HYBRID_WEIGHT = 5
HYBRID_SHARE = 0.6  # only for the indicative min/max written on hybrid tiers; the roller uses the config value


# Every family names each of its tiers (user 2026-11-15): a line's keyword says how strong it is, from the level-1
# version to the level-100 one. Ladders below run weakest -> strongest; "Uncanny <word>" marks the common-only tier.

# Stat prefixes: the direct numbers of a swing, one word per tier (7 tiers).
PREFIX_EFFECTS = {
    # Modification Effect: (family, tier words, tags, integer)
    "DAMAGE": ("Brutality", ["Rough", "Heavy", "Brutal", "Crushing", "Ruinous", "Devastating", "Cataclysmic"],
               ["damage", "offense", "barbarian"], False),
    "HIT": ("Aim", ["Steady", "Sure", "True", "Keen", "Unerring", "Infallible", "Fated"],
            ["hit", "accuracy", "onconnect"], False),
    "CRIT": ("Menace", ["Sharp", "Wicked", "Deadly", "Lethal", "Murderous", "Merciless", "Executioner's"],
             ["crit", "oncritical", "rogue"], False),
    "COMBO": ("Poise", ["Balanced", "Poised", "Graceful", "Fluid", "Harmonious", "Masterful", "Transcendent"],
              ["combo", "oncombo", "warrior"], False),
    "SPEED": ("Swiftness", ["Quick", "Swift", "Fleet", "Rapid", "Blurring", "Lightning", "Timeless"],
              ["speed", "onturn", "warrior"], False),
    "MULTI-HIT": ("Flurry", ["Twin", "Darting", "Flurrying", "Volleying", "Storming", "Myriad", "Endless"],
                  ["multihit", "onconnect", "rogue"], False),
    "AMP": ("Amplify", ["Focused", "Honed", "Amplified", "Empowered", "Overcharged", "Exalted", "Apotheotic"],
            ["amp", "wizard", "oncombo"], False),
}

# Prefix hybrids: one adjective ladder for two swing numbers.
PREFIX_HYBRIDS = [
    ("Savage", ["Brutality", "Menace"], ["Feral", "Savage", "Vicious", "Ferocious", "Bloodthirsty", "Rampaging", "Primeval"]),
    ("Flowing", ["Poise", "Swiftness"], ["Nimble", "Flowing", "Streaming", "Rushing", "Cascading", "Torrential", "Tidal"]),
    ("Precise", ["Aim", "Menace"], ["Careful", "Precise", "Exacting", "Surgical", "Pinpoint", "Flawless", "Immaculate"]),
    ("Echoing", ["Amplify", "Flurry"], ["Ringing", "Echoing", "Reverberating", "Thundering", "Booming", "Clamorous", "Deafening"]),
]

# Material-pool families: one word per tier, weakest -> strongest (7 tiers, the animal ladder).
MATERIAL_WORDS = {
    "Listening": ["Heeding", "Attentive", "Hearkening", "Listening", "Keen-Eared", "All-Hearing", "Omniscient"],
    "Attuned": ["Tuned", "Pitched", "Tempered", "Attuned", "Consonant", "Harmonized", "Symphonic"],
    "Charged-Up": ["Primed", "Charged", "Crackling", "Charged-Up", "Surging", "Supercharged", "Thunderstruck"],
    "Doubled": ["Paired", "Matched", "Twinned", "Doubled", "Mirrored", "Redoubled", "Manifold"],
    "Spiteful": ["Petty", "Sullen", "Bitter", "Spiteful", "Rancorous", "Vengeful", "Implacable"],
    "Resonant": ["Humming", "Droning", "Chiming", "Resonant", "Pealing", "Thrumming", "Sonorous"],
    "Measured": ["Careful-Handed", "Deliberate", "Paced", "Measured", "Calibrated", "Metered", "Metronomic"],
    "Syncopated": ["Offbeat", "Skipping", "Lilting", "Syncopated", "Swung", "Polyrhythmic", "Contrapuntal"],
    "Headhunter's": ["Tracker's", "Stalker's", "Bounty-Hunter's", "Headhunter's", "Manhunter's", "Skullreaver's",
                     "Kingslayer's"],
    "Frayed": ["Worn-Edged", "Threadbare", "Tattered", "Frayed", "Shredded", "Unraveling", "Unwoven"],
    "Smouldering": ["Warm", "Glowing", "Smoking", "Smouldering", "Simmering", "Seething", "Volcanic"],
    "Gritted": ["Clenched", "Set-Jawed", "Stubborn", "Gritted", "Steel-Jawed", "Ironjawed", "Unbreaking"],
    "Grim": ["Dour", "Somber", "Bleak", "Grim", "Mournful", "Funereal", "Deathly"],
    "Weighted": ["Heavy-Set", "Stout", "Ballasted", "Weighted", "Laden", "Anchored", "Immovable"],
    "Exultant": ["Glad", "Cheerful", "Jubilant", "Exultant", "Elated", "Triumphant", "Glorious"],
    "Restless": ["Fidgeting", "Twitching", "Antsy", "Restless", "Unquiet", "Unsleeping", "Ceaseless"],
    "Scrying": ["Peering", "Glimpsing", "Gazing", "Scrying", "Seeing", "Farseeing", "All-Seeing"],
    "Rhythmic": ["Tapping", "Clapping", "Stomping", "Rhythmic", "Pounding", "Drumming", "Earthshaking"],
    "Prismatic": ["Glinting", "Gleaming", "Shimmering", "Prismatic", "Dazzling", "Iridescent", "Radiant"],
    "Cryptic": ["Veiled", "Hooded", "Shrouded", "Cryptic", "Arcane", "Enigmatic", "Unknowable"],
    "Peculiar": ["Odd", "Quirky", "Curious", "Peculiar", "Outlandish", "Bizarre", "Eldritch"],
    "Ominous": ["Foreboding", "Shadowed", "Portentous", "Ominous", "Baleful", "Doom-Laden", "Apocalyptic"],
}


STATUS_EFFECTS = {
    "BURN": ("Burning", ["Smoldering", "Flaming", "Blazing", "Searing", "Infernal"], ["burn", "fire", "onconnect", "wizard"]),
    "POISON": ("Venom", ["Tainted", "Poisonous", "Venomous", "Toxic", "Virulent"], ["poison", "onconnect", "rogue"]),
    "BLEED": ("Bleeding", ["Notched", "Serrated", "Barbed", "Rending", "Exsanguinating"], ["bleed", "onconnect", "barbarian"]),
}

# Slot prefixes (2026-11-21, user item 14): RULE rows in Modifications.json whose rule is gated on one strip slot
# (`WHILE IF SLOT=n -> DAMAGE|HIT|CRIT ...`; OPENER / FINISHER already cover slot 1 / the last slot). They roll as
# weighted prefixes in the material pool (Uncommon and up; never on a Common, D0.7), 3 tiers like the cross-wires.
SLOT_WORDS = {
    "Follow-Through": ["Following", "Trailing", "Continuing", "Follow-Through", "Relentless", "Unbroken", "Unending"],
    "Third-Strike": ["Thrice-Struck", "Thrice-Rung", "Triplet", "Third-Strike", "Trinity", "Triple-Tolled",
                     "Thrice-Blessed"],
    "Late-Blooming": ["Patient", "Waiting", "Biding", "Late-Blooming", "Ripening", "Long-Awaited", "Harvest"],
    "Sighting": ["Eyeing", "Spotting", "Marking", "Sighting", "Targeting", "Deadeyed", "Hawkeyed"],
    "Steadied": ["Steadying", "Settled", "Braced", "Steadied", "Planted", "Unshaking", "Mountain-Still"],
}

# Material-store templates sit in the material pool; a RULE row joins it with "Pool": "material" (the cross-wires, which
# spend one material store into another). CROSSWIRE was its own Effect until 2026-11-23.
MATERIAL_TEMPLATES = {"LISTEN", "TUNE", "STORECOND", "COUNTSDOUBLE"}
MECHANIC_TEMPLATES = {"RULE", "OPENER", "FINISHER", "BLOODPRICE"}

QUALITY_LADDER = [  # keyword, min, max, level, weight
    ("Worn", 1.02, 1.05, 1, 100), ("Second Hand", 1.05, 1.08, 8, 140), ("Like New", 1.08, 1.12, 18, 180),
    ("New", 1.12, 1.18, 30, 220), ("Perfect", 1.18, 1.25, 45, 260), ("Masterwork", 1.25, 1.35, 60, 300),
    ("Heirloom", 1.35, 1.50, 80, 340), ("Cosmic", 2.0, 2.5, 101, 1),
]

RARITY_COLUMNS = {
    # MinLevel, MinLines, MaxLines, Explode. Each line picks its pool by lootSystem.itemGeneration.poolWeights
    # (the first is the guaranteed action), so rarity only says how many lines an item gets.
    "Common": (1, 1, 2, 0.5),  # the action, and half the time one descriptor suffix (user 2026-11-15: min 1, max 2)
    "Uncommon": (1, 2, 4, 0.30),
    "Rare": (1, 4, 6, 0.35),
    "Epic": (1, 5, 7, 0.40),
    "Legendary": (1, 6, 8, 0.45),
    "Mythic": (1, 6, 10, 0.50),
}


def load(gd, name):
    with open(os.path.join(gd, name), encoding="utf-8-sig") as f:
        return json.load(f)


def save(gd, name, data, compact_rows=False):
    path = os.path.join(gd, name)
    if compact_rows:
        text = "[\r\n" + ",\r\n".join("  " + json.dumps(r, ensure_ascii=False) for r in data) + "\r\n]\r\n"
    else:
        text = json.dumps(data, indent=2, ensure_ascii=False).replace("\n", "\r\n") + "\r\n"
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(text)


def rnd(v, integer):
    return max(1, int(round(v))) if integer else round(v, 2)


def ladder_tiers(base, ladder, keywords, fmt, integer, exceptional):
    tiers = []
    for i, (level, lo, hi, weight) in enumerate(ladder):
        tmin, tmax = rnd(base * lo, integer), rnd(base * hi, integer)
        tmax = max(tmax, tmin)
        tiers.append({"keyword": fmt(keywords[i]), "min": tmin, "max": tmax, "level": level, "weight": weight})
        if exceptional:
            emin = rnd(tmax * EXCEPTIONAL_LOW, integer)
            emax = rnd(tmax * EXCEPTIONAL_HIGH, integer)
            if integer and emin <= tmax:
                emin = tmax + 1
            emax = max(emax, emin)
            tiers.append({"keyword": fmt(EXCEPTIONAL_WORD + " " + keywords[i]), "min": emin, "max": emax, "level": level,
                          "weight": max(1, int(weight * EXCEPTIONAL_WEIGHT)), "maxRarity": "Common"})
    return tiers


def event_tags(text):
    tags = []
    for token in ("ONCONNECT", "ONTAKEHIT", "ONCRITICAL", "ONMISS", "ONKILL", "ONCOMBOEND", "ONCOMBO", "ONFIRSTHIT",
                  "ONTURN", "ONROOMSCLEARED", "HEAL", "REFLECT", "BUFF", "APPLY", "EVERY", "BLEED", "POISON", "BURN"):
        if token in (text or "").upper().replace("_", ""):
            tags.append(token.lower())
    return tags


# Three suffix kinds (user 2026-11-15), written in this order after the base: common = descriptor ("of Might"),
# uncommon = animal ("of the Dire Bear", Pack-able), rare = poetic phrase for the fanciest effects ("Bathed in Blood").
# An item gets at most one suffix of each kind; its rarity sets the minimum (lootSystem.itemGeneration.suffixKinds).
DESCRIPTORS = {
    # animal family -> (descriptor family, one word per tier, weakest -> strongest)
    "Strength": ("Might", ["Brawn", "Might", "Strength", "Power", "Force", "Titans", "Colossi"]),
    "Agility": ("Grace", ["Ease", "Grace", "Agility", "Nimbleness", "Celerity", "Gales", "Zephyrs"]),
    "Technique": ("Finesse", ["Skill", "Finesse", "Craft", "Artistry", "Precision", "Mastery", "Perfection"]),
    "Intelligence": ("Wit", ["Wit", "Insight", "Intellect", "Wisdom", "Brilliance", "Genius", "Enlightenment"]),
    "Life": ("Vigor", ["Health", "Vigor", "Vitality", "Stamina", "Fortitude", "Endurance", "Immortality"]),
    "Defense": ("Warding", ["Guarding", "Warding", "Shielding", "Bulwarks", "Ramparts", "Bastions", "Citadels"]),
    "Regeneration": ("Mending", ["Healing", "Mending", "Restoration", "Renewal", "Rejuvenation", "Regrowth", "Rebirth"]),
    "Magic Find": ("Fortune", ["Luck", "Fortune", "Plenty", "Riches", "Treasure", "Bounty", "Providence"]),
}
DESCRIPTOR_SHARE = 0.8  # descriptor values = this x the animal's range at the same tier

# Rare suffixes: one poetic phrase per tier (7 tiers, the animal ladder).
POETIC = {
    "Burning": ["Warmed by Flame", "Touched by Flame", "Kissed by Flame", "Wreathed in Flame", "Forged in Flame",
                "Crowned in Flame", "Born of Flame"],
    "Venom": ["Grazed by the Serpent", "Nicked by the Serpent", "Kissed by the Serpent", "Bitten by the Serpent",
              "Fed by the Serpent", "Sworn to the Serpent", "Crowned by the Serpent"],
    "Bleeding": ["Scarred for the Fallen", "Cut for the Fallen", "Bled for the Fallen", "Wept for the Fallen",
                 "Sworn for the Fallen", "Emptied for the Fallen", "Drowned for the Fallen"],
    "Opening": ["Danced Before Dawn", "Danced at Dawn", "Danced at Sunrise", "Danced in Daylight", "Danced at Noon",
                "Danced Beneath the Sun", "Danced Upon the Sun"],
    "Closing": ["Given by Steady Hands", "Given by Tired Hands", "Given by Weary Hands", "Given by Failing Hands",
                "Given by Dying Hands", "Given by Cold Hands", "Given by Dead Hands"],
    "Bloodbound": ["Lent Against Debt", "Borrowed Against Debt", "Pledged Against Debt", "Gambled by Debt",
                   "Sold for Debt", "Bound by Blood Debt", "Damned by Blood Debt"],
    "Vampiric": ["Tasted of Blood", "Sipped of Blood", "Drank of Blood", "Bathed in Blood", "Steeped in Blood",
                 "Drowned in Blood", "Made of Blood"],
    "Thorned": ["Rested on Edge", "Sat on Edge", "Slept on Edge", "Cradled on Edge", "Raised on Edge",
                "Crowned on Edge", "Enthroned on Edge"],
    "Butcher's": ["Worn to the Skin", "Worn to the Flesh", "Worn to the Sinew", "Worn to the Bone",
                  "Worn to the Marrow", "Worn to the Soul", "Worn to Nothing"],
    "Leaden": ["Held for a Moment", "Held for a Beat", "Held for a Sigh", "Held in Breath", "Held Past Breath",
               "Held Beyond Breath", "Held Forever"],
    "Bloodied": ["Carried til Noon", "Carried til Dusk", "Carried til Midnight", "Carried til Waking",
                 "Carried til Winter", "Carried til the Grave", "Carried Beyond the Grave"],
    "Towering": ["Named After a Neighbor", "Named After a Cousin", "Named After an Uncle", "Named After a Father",
                 "Named After a Lord", "Named After a King", "Named After a God"],
    "Ponderous": ["Burden of Strangers", "Burden of Friends", "Burden of Neighbors", "Burden of Kin",
                  "Burden of Elders", "Burden of Ancestors", "Burden of Ages"],
    "Headsman's": ["Claimed by Many", "Claimed by Some", "Claimed by Few", "Claimed by One", "Claimed by None",
                   "Claimed by Death", "Claimed by the Void"],
    "Concussive": ["Short of Will", "Low of Will", "Lacking of Will", "Lost of Will", "Bereft of Will",
                   "Robbed of Will", "Emptied of Will"],
    "Prying": ["Dipped in Dusk", "Dipped in Starlight", "Dipped in Twilight", "Dipped in Moonlight",
               "Dipped in Midnight", "Dipped in Eclipse", "Dipped in the Void"],
    "Sapping": ["Absent for a Breath", "Absent for a While", "Absent for an Hour", "Absent for Long",
                "Absent for Years", "Absent Forever", "Absent from Memory"],
    "Envenomed": ["Whispered in Secret", "Murmured in Secret", "Spoken in Secret", "Hushed in Secret",
                  "Sealed in Secret", "Buried in Secret", "Lost in Secret"],
    "Jester's": ["Lost and Found", "Lost and Found Twice", "Lost and Found Again", "Lost and Found Thrice",
                 "Lost and Found Always", "Lost and Found Forever", "Never Lost"],
    "Silvered": ["Kept in Hope", "Kept in Prayer", "Kept in Trust", "Kept in Faith", "Kept in Vigil",
                 "Kept in Devotion", "Kept in Sanctity"],
    "Giantslaying": ["Carried by a Cousin", "Carried by a Brother", "Carried by a Clan", "Carried by a Company",
                     "Carried by an Army", "Carried by a Legion", "Carried by a Nation"],
    "Hourglass": ["Brushed by Time", "Touched by Time", "Kissed by Time", "Held by Time", "Embraced by Time",
                  "Kept by Time", "Outside of Time"],
    "Ember-Woven": ["Spun from Sparks", "Spun from Cinders", "Woven from Embers", "Woven from Coals",
                    "Forged from Flame", "Forged from Wildfire", "Forged from the Sun"],
    "Ledgered": ["Owed to a Stranger", "Owed to a Friend", "Owed to a Brother", "Owed to an Heir", "Owed to a House",
                 "Owed to a Dynasty", "Owed to the Crown"],
    "Mismatched": ["Spotted by Dew", "Beaded by Dew", "Tarnished by Dew", "Rusted by Dew", "Pitted by Rust",
                   "Eaten by Rust", "Crumbled to Rust"],
    "Linked": ["Shared by Strangers", "Shared by Friends", "Bound by Friends", "Cherished by Lovers",
               "Sworn by Lovers", "Sworn by Soulmates", "Sworn Beyond Death"],
    "Winged": ["Hidden by Haze", "Hidden by Mist", "Hidden by Fog", "Hidden by Rain", "Hidden by Gale",
               "Hidden by Storm", "Hidden by Tempest"],
    "Feasting": ["Fed by a Sister", "Nursed by a Sister", "Mended by a Sister", "Healed by a Sister",
                 "Raised by a Sister", "Blessed by a Sister", "Reborn by a Sister"],
    "Hunter's": ["Hidden Nearby", "Hidden Close", "Hidden Within", "Hidden Beneath", "Hidden Deep",
                 "Hidden Below the World", "Hidden Beyond the World"],
    "Trophy-Strung": ["Admired by a Child", "Admired by a Village", "Worshipped by a Child", "Worshipped by a Village",
                      "Worshipped by a City", "Worshipped by a Nation", "Worshipped by the World"],
    "Bountied": ["Forgotten", "Overlooked", "Whispered", "Forgotten and Remembered", "Remembered",
                 "Remembered Forever", "Sung Forever"],
    "Berserker's": ["Stirred by Rage", "Roused by Rage", "Woken by Rage", "Lost to Rage", "Ruled by Rage",
                    "Consumed by Rage", "Become Rage"],
    "Extra Action Slot": ["Remembered by the Careless"],
}

# Affinity (Documentation/ITEM_MOD_AFFINITY_2026-11-30.md): the roller weighs a family by how its tags match the item's
# material, weapon class, slot and dungeon. Tags come from the rule text (events, statuses, stats), the materials whose
# trigger the rule reads (their names and classes), and this class table for the fancier families.
CLASS_TAGS = {
    "Vampiric": ["barbarian"], "Thorned": ["barbarian"], "Butcher's": ["barbarian"], "Bloodied": ["barbarian"],
    "Towering": ["barbarian"], "Ponderous": ["barbarian"], "Berserker's": ["barbarian"], "Bloodbound": ["barbarian"],
    "Leaden": ["warrior"], "Hourglass": ["warrior"], "Linked": ["warrior"],
    "Headsman's": ["rogue"], "Concussive": ["rogue"], "Prying": ["rogue"], "Envenomed": ["rogue"], "Jester's": ["rogue"],
    "Winged": ["rogue"], "Feasting": ["rogue"], "Hunter's": ["rogue"], "Trophy-Strung": ["rogue"], "Bountied": ["rogue"],
    "Opening": ["rogue"], "Ember-Woven": ["wizard"], "Ledgered": ["wizard"], "Closing": ["wizard"],
}
# Hard slot filters: these only roll on armor.
ARMOR_ONLY = {"Thorned", "Towering"}
ARMOR_SLOTS = ["head", "chest", "legs", "feet"]
# Weight of a material-bound rule family (was 1.0 when every material could roll every one).
BOUND_MATERIAL_WEIGHT = 4.0


def material_events(gd):
    """Trigger event (ONTAKEHIT) -> [(material, class)] from MaterialBuilds.json ("ON_TAKE_HIT = RAGE")."""
    out = defaultdict(list)
    for b in load(gd, "MaterialBuilds.json"):
        when = (b.get("synthesis") or "").split("=")[0].strip().upper().replace("_", "")
        if when:
            out[when].append((b["material"], (b.get("class") or "").lower()))
    return out


def rule_tags(text, events):
    """Affinity tags read off a rule: every ON* event, the statuses / stats it applies, adds, grants or reads, and the
    materials (with their classes) whose trigger is one of those events. Returns (tags, materials)."""
    text = text or ""
    up = text.upper()
    tags, mats = set(), []
    for ev in re.findall(r"\bON[A-Z]+", up):
        tags.add(ev.lower())
        for mat, cls in events.get(ev, []):
            tags.add(mat.lower())
            if cls:
                tags.add(cls)
            if mat not in mats:
                mats.append(mat)
    for word in re.findall(r"\b(?:APPLY|ADD|GRANT|TARGET)\s+([A-Za-z]+)", text):
        tags.add(word.lower())
    for verb in re.findall(r"->\s*(DAMAGE|ARMOR|SPEED|HIT|CRIT|HEAL|REFLECT|COUNTAS)", up):
        tags.add(verb.lower())
    tags.discard("hp")
    return tags, mats


def apply_suffix_kinds(families):
    by_name = {f["family"]: f for f in families}
    # Uncommon: the animals and hybrid creatures.
    for f in families:
        if f["pool"] == "stat" and f["affix"] == "suffix":
            f["suffixKind"] = "uncommon"
    # Common: one descriptor per animal stat, same tier gates, values at DESCRIPTOR_SHARE.
    for animal, (name, words) in DESCRIPTORS.items():
        a = by_name[animal]
        tiers = []
        normal = 0
        for t in a["tiers"]:
            uncanny = t.get("maxRarity") == "Common"
            word = words[normal - 1 if uncanny else normal]
            if not uncanny:
                normal += 1
            tier = {"keyword": f"of {EXCEPTIONAL_WORD + ' ' if uncanny else ''}{word}",
                    "min": rnd(t["min"] * DESCRIPTOR_SHARE, a["integer"]), "max": rnd(t["max"] * DESCRIPTOR_SHARE, a["integer"]),
                    "level": t["level"], "weight": t["weight"]}
            if uncanny:
                tier["maxRarity"] = "Common"
            tiers.append(tier)
        families.append({**{k: v for k, v in a.items() if k != "tiers"}, "family": name, "suffixKind": "common", "tiers": tiers})
    # Rare: every identity / fancy family moves to the suffix as a poetic phrase, one phrase per tier.
    for f in families:
        if f["pool"] == "mechanic":
            phrases = POETIC.get(f["family"])
            if not phrases or len(phrases) < len(f["tiers"]):
                raise SystemExit(f"{f['family']}: needs {len(f['tiers'])} poetic phrases (one per tier) in POETIC")
            f["affix"] = "suffix"
            f["suffixKind"] = "rare"
            for t, phrase in zip(f["tiers"], phrases):
                t["keyword"] = phrase


def check_tier_names(families):
    """Every tier of a family has its own name (user 2026-11-15); stops the build otherwise."""
    for f in families:
        names = [t["keyword"] for t in f["tiers"]]
        dupes = sorted(n for n, c in Counter(names).items() if c > 1)
        if dupes:
            raise SystemExit(f"{f['family']}: tiers share a name: {dupes}")



def build_families(gd):
    stat_rows = load(gd, "StatBonuses.json")
    mods = load(gd, "Modifications.json")
    families = []

    # Stat suffixes: base = Common row value (or half the Rare value).
    by_type = defaultdict(list)
    for r in stat_rows:
        if r.get("StatType"):
            by_type[r["StatType"]].append(r)
    for stat, (family, animal, desc, tags, integer) in SUFFIX_STATS.items():
        rows = by_type.get(stat, [])
        common = [r["Value"] for r in rows if (r.get("Rarity") or "Common") == "Common" and r["Value"] > 0]
        rare = [r["Value"] for r in rows if r.get("Rarity") == "Rare" and r["Value"] > 0]
        base = common[0] if common else (sum(rare) / len(rare) / 2 if rare else 1)
        families.append({
            "family": family, "pool": "stat", "affix": "suffix", "kind": "stat", "statType": stat,
            "description": desc, "weight": 10, "tags": tags, "integer": integer,
            "tiers": ladder_tiers(base, STAT_LADDER, animal_ladder(animal), lambda w: f"of the {w}", integer, True),
        })

    # Stat prefixes from adjectives, grouped by Effect.
    adj = [m for m in mods if (m.get("prefixCategory") or "").upper() == "ADJECTIVE"]
    by_effect = defaultdict(list)
    for m in adj:
        by_effect[(m.get("Effect") or "").upper()].append(m)
    for effect, (family, words, tags, integer) in PREFIX_EFFECTS.items():
        rows = by_effect.get(effect)
        if not rows:
            continue
        base = sum(r["MinValue"] for r in rows) / len(rows)
        families.append({
            "family": family, "pool": "stat", "affix": "prefix", "kind": "mod", "template": rows[0]["Name"],
            "weight": 10, "tags": tags, "integer": integer,
            "tiers": ladder_tiers(base, STAT_LADDER, words, lambda w: w, integer, True),
        })

    # Quality: multiplies the base item's own numbers.
    families.append({
        "family": "Quality", "pool": "stat", "affix": "prefix", "kind": "mod", "template": "Worn",
        "weight": 10, "tags": ["quality"], "integer": False,
        "tiers": [{"keyword": k, "min": lo, "max": hi, "level": lv, "weight": w} for k, lo, hi, lv, w in QUALITY_LADDER],
    })

    # Hybrids: tiers copy the first part's gates (level, weight, Uncanny); values come from each part at roll time.
    by_name = {f["family"]: f for f in families}
    prefix_hybrids = [(name, parts) for name, parts, _ in PREFIX_HYBRIDS]
    hybrid_words = {name: words for name, _, words in PREFIX_HYBRIDS}
    for affix, hybrids in (("suffix", SUFFIX_HYBRIDS), ("prefix", prefix_hybrids)):
        for name, parts in hybrids:
            first = by_name[parts[0]]
            words = animal_ladder(name) if affix == "suffix" else hybrid_words[name]
            tiers = []
            for i, t in enumerate(first["tiers"]):
                word = words[i // 2]
                if t.get("maxRarity") == "Common":
                    word = EXCEPTIONAL_WORD + " " + word
                keyword = f"of the {word}" if affix == "suffix" else word
                tier = {"keyword": keyword, "min": round(t["min"] * HYBRID_SHARE, 2), "max": round(t["max"] * HYBRID_SHARE, 2),
                        "level": t["level"], "weight": t["weight"]}
                if t.get("maxRarity"):
                    tier["maxRarity"] = t["maxRarity"]
                tiers.append(tier)
            families.append({
                "family": name, "pool": "stat", "affix": affix, "kind": "hybrid", "parts": parts,
                "description": " + ".join(by_name[p].get("description") or p for p in parts),
                "weight": HYBRID_WEIGHT, "tags": sorted(set(t for p in parts for t in by_name[p].get("tags") or [])),
                "integer": False, "tiers": tiers,
            })

    # On-hit statuses.
    for effect, (family, words, tags) in STATUS_EFFECTS.items():
        rows = by_effect.get(effect)
        if not rows:
            continue
        base = rows[0]["MinValue"]
        families.append({
            "family": family, "pool": "mechanic", "affix": "prefix", "kind": "mod", "template": rows[0]["Name"],
            "weight": 10, "tags": sorted(set(tags + CLASS_TAGS.get(family, []))), "integer": False,
            # Placeholder keywords: apply_suffix_kinds names each tier with its poetic phrase.
            "tiers": ladder_tiers(base, STATUS_LADDER, [f"{family} {i + 1}" for i in range(len(STATUS_LADDER))],
                                  lambda w: w, False, False),
        })

    # Affix templates, rule and cross-wire prefixes: one family each, the 7-tier animal ladder.
    events = material_events(gd)
    for m in adj:
        effect = (m.get("Effect") or "").upper()
        slot = m["Name"] in SLOT_WORDS
        pool = ("material" if effect in MATERIAL_TEMPLATES or slot or (m.get("Pool") or "").lower() == "material"
                else "mechanic" if effect in MECHANIC_TEMPLATES else None)
        if pool is None:
            continue
        lo, hi = float(m.get("MinValue") or 0), float(m.get("MaxValue") or 0)
        integer = float(lo).is_integer() and float(hi).is_integer()
        rule = m.get("crossWire") or ""
        chance = "CHANCE {N}%" in rule.upper()
        base = (lo + hi) / 2
        tiers = []
        words = SLOT_WORDS if slot else MATERIAL_WORDS
        if pool == "material" and m["Name"] not in words:
            raise SystemExit(f"{m['Name']}: needs one word per tier in MATERIAL_WORDS")
        ladder = MATERIAL_LADDER if pool == "material" else RULE_LADDER
        for i, (level, mlo, mhi, weight) in enumerate(ladder):
            if chance:
                tmin, tmax = CHANCE_LADDER[i]
            elif hi > 0:
                tmin, tmax = rnd(base * mlo, integer), rnd(base * mhi, integer)
            else:
                tmin, tmax = lo, hi
            # Mechanic families get their poetic phrase per tier in apply_suffix_kinds.
            keyword = words[m["Name"]][i] if pool == "material" else f"{m['Name']} {i + 1}"
            tiers.append({"keyword": keyword, "min": tmin, "max": max(tmin, tmax),
                          "level": level, "weight": weight})
        tags, mats = rule_tags(rule, events)
        tags |= set(event_tags(m.get("triggerWhen")) + CLASS_TAGS.get(m["Name"], []))
        tags |= {effect.lower(), "slot" if slot else "material" if pool == "material" else "rule"}
        family = {
            "family": m["Name"], "pool": pool, "affix": "prefix", "kind": "mod", "template": m["Name"],
            "weight": round(10 * float(m.get("Weight") if m.get("Weight") is not None else 1.0), 2),
            "tags": sorted(tags), "integer": integer, "tiers": tiers,
        }
        # Material-bound rules (a cross-wire or trigger line written on material events) only roll on those materials.
        # Each material now sees 1-4 of them instead of all 18, so each carries the weight the group used to share.
        if pool == "material" and not slot and effect == "RULE" and mats:
            family["materials"] = sorted(mats)
            family["weight"] = BOUND_MATERIAL_WEIGHT
        if m["Name"] in ARMOR_ONLY:
            family["slots"] = ARMOR_SLOTS
        families.append(family)

    # The 120 one-tier animal proc suffixes (StatBonuses.json rows with a triggerName) no longer roll: animals are the
    # stat suffixes now. The rows stay for old saves.

    # Extra combo-strip slot.
    families.append({
        "family": "Extra Action Slot", "pool": "mechanic", "affix": "suffix", "kind": "slots",
        "weight": 4, "tags": ["combo", "action"], "integer": True,
        "tiers": [{"keyword": "of Repertoire", "min": 1, "max": 1, "level": 20, "weight": 100}],
    })

    apply_suffix_kinds(families)
    check_tier_names(families)
    return families


# Weapon damage is fixed to the base (user 2026-11-15): no item-level multiplier at roll time. The tier carries the
# level instead: each tier's range is the old item-level-1 range x the old multiplier at that tier's usual drop level
# (TierDistribution.json: T1 ~L6, T2 ~L24, T3 ~L48, T4 ~L72, T5 ~L92), so the numbers match the old curve at mid-tier.
WEAPON_TIER_DAMAGE = {1: 1.05, 2: 1.23, 3: 1.47, 4: 1.71, 5: 1.91}
# Each base rolls in center x (1 -/+ this): a 0.2 spread is a 1 : 1.5 range, e.g. [50-75].
WEAPON_DAMAGE_SPREAD = 0.2


# Base modifiers (user 2026-11-15): every base, starters included, carries one fixed modifier written into the catalog
# ("modifier" = CrossWires WHILE rule(s), "{lo-hi}" = the value range rolled per drop). Low tiers are simple, high tiers
# add conditions and a second rule. Modifiers have no name (the old "modifierName" was flavor only, retired 2026-11-17).
MODIFIER_STATUSES = {"barbarian": ["bleed", "burn"], "warrior": ["bleed"], "rogue": ["poison", "bleed", "acid"],
                     "wizard": ["burn", "acid"]}
# Synergy pass (2026-11-16, Documentation/SYNERGY_PASS_2026-11-16.md): bases from tier 2 up name a tag (class, hybrid or
# theme tag, so one base pulls toward a family of actions instead of one action), then change what those actions do.
# Foe statuses a class's bases apply and self resources they grant:
MODIFIER_FOE_STATUS = {"barbarian": ["stagger", "brittle", "expose"], "warrior": ["stagger", "rattle", "slow"],
                       "rogue": ["brittle", "mark", "expose"], "wizard": ["rattle", "weaken", "brittle"]}
MODIFIER_SELF_STATUS = {"barbarian": ["harden", "haste"], "warrior": ["haste", "fortify"],
                        "rogue": ["haste", "focus"], "wizard": ["focus", "haste"]}
# Shapes per tier, dealt round-robin across the bases of one class x tier cell. A tuple is (kind, stat, lo, hi[, second]).
MODIFIER_SHAPES = {
    # User 2026-11-17: a base modifier changes or enhances another system (an action, a tag, a status, a store, a class
    # skill, the item's set count, the combo) and never hands out a conditional "+n% damage / speed" bonus. The one
    # percent left is POTENCY, which strengthens a status rather than the hero. Tier 1 touches one action or the class,
    # tier 2 a tag or a status chain, tier 3 the skill tree / set / store systems, tier 4 bends a rule (combo, events,
    # tags), tier 5 is a pair whose halves feed each other.
    # User 2026-11-30: every base modifier is a trigger whose WHEN is the piece's material (ONMATERIAL: Bone = take a
    # hit, Glass = crit, Willow = combo, ...), so no WHILE passives and no swing-card conditions (ACTION / TAG / CLASS
    # read the swinging card, which a take-hit or combo event may not have).
    1: [("foe-apply",), ("self-add",), ("dot-apply",), ("class-dot",)],
    2: [("status-chain",), ("store-gate",), ("step-add",), ("apply-then-add",)],
    3: [("rank",), ("amplify-sets",), ("spend-apply",), ("dot-chain",)],
    4: [("retrigger",), ("nextroll",), ("full-add",), ("status-grow",)],
    5: [("own-feeds-foe",), ("foe-feeds-retrigger",), ("dot-feeds-own",), ("rank-feeds-foe",)],
}

SUBJECT_NAMES = {"verb": "Verbal", "status": "Affliction", "store": "Hoarder", "swift": "Swift", "action": "Action"}


def title(s):
    s = SUBJECT_NAMES.get(str(s).lower(), s)
    return " ".join(w[:1].upper() + w[1:].lower() for w in str(s).replace("_", " ").split())


class ModifierAssigner:
    """Deals each base a fixed modifier; deterministic for a given catalog + Actions.json."""

    def __init__(self, gd):
        self.cursor = Counter()
        self.by_name = {}
        # Class skill nodes a RANK modifier can deepen: ranked rule nodes (their amounts scale by rank), per class tree.
        # The active card set's trees when one is set (GeneralSettings "cardSet"), so RANK names a node that exists.
        trees_path = os.path.join(gd, "SkillTrees.json")
        settings_path = os.path.join(gd, "GeneralSettings.json")
        set_id = os.environ.get("DF_CARD_SET")
        if not set_id and os.path.exists(settings_path):
            set_id = ((load(gd, "GeneralSettings.json") or {}).get("gameSettings") or {}).get("cardSet")
        if set_id and os.path.exists(os.path.join(gd, "CardSets", set_id, "SkillTrees.json")):
            trees_path = os.path.join(gd, "CardSets", set_id, "SkillTrees.json")
        with open(trees_path, encoding="utf-8-sig") as f:
            trees = json.load(f)["trees"]
        self.nodes = {}
        for c in CLASSES:
            tree = next((t for t in trees if t["classKey"].lower() == c), {"nodes": []})
            self.nodes[c] = sorted((n["id"], n["name"]) for n in tree["nodes"]
                                   if n.get("crossWire") and int(n.get("maxRank") or 1) > 1
                                   and any(ch.isdigit() for ch in n["crossWire"]))

    def _next(self, key, options):
        i = self.cursor[key]
        self.cursor[key] += 1
        return options[i % len(options)]

    def _rule(self, cls, shape, ctx=None):
        """One rule (or a tier-5 pair) for a shape; ctx keeps the tag / status / store picked so far for this base."""
        kind = shape[0]
        ctx = ctx if ctx is not None else {}

        def pick(key, options):
            if key not in ctx:
                ctx[key] = self._next((key, cls), options)
            return ctx[key]

        foe = lambda: pick("foe", MODIFIER_FOE_STATUS[cls])
        own = lambda: pick("own", MODIFIER_SELF_STATUS[cls])
        dot = lambda: pick("status", MODIFIER_STATUSES[cls])

        def node():
            used = ctx.setdefault("nodes", [])
            pool = [n for n in self.nodes[cls] if n[0] not in used] or self.nodes[cls]
            picked = self._next(("node", cls), pool)
            used.append(picked[0])
            return picked

        M = "ONMATERIAL"
        # Tier 1: one status or resource.
        if kind == "foe-apply":
            return f"{M} EVERY 2 -> APPLY {foe()} 1", title(foe())
        if kind == "self-add":
            return f"{M} EVERY 2 -> ADD {own()} 1", title(own())
        if kind == "dot-apply":
            return f"{M} EVERY 2 -> APPLY {dot()} 1", title(dot())
        if kind == "class-dot":
            return f"{M} EVERY 3 IF {cls.upper()}>=1 -> APPLY {dot()} 1", title(dot())
        # Tier 2: a condition on a status, a store or the combo.
        if kind == "status-chain":
            return f"{M} IF TARGET {dot()} -> APPLY {foe()} 1", title(foe())
        if kind == "store-gate":
            return f"{M} IF {own()}>=2 -> APPLY {foe()} 1", title(foe())
        if kind == "step-add":
            return f"{M} EVERY 2 IF STEP>=2 -> ADD {own()} 1", title(own())
        if kind == "apply-then-add":
            return f"{M} EVERY 3 -> APPLY {foe()} 1 THEN ADD {own()} 1", title(foe())
        # Tier 3: the skill tree, sets and stores.
        if kind == "rank":
            nid, name = node()
            return f"{M} ONCE -> RANK {nid} 1", name
        if kind == "amplify-sets":
            return f"{M} ONCE -> AMPLIFY SETS 25%", "Paired"
        if kind == "spend-apply":
            return f"{M} IF {own()}>=3 -> SPEND {own()} 3 THEN APPLY {foe()} 2", title(foe())
        if kind == "dot-chain":
            return f"{M} EVERY 2 IF TARGET {foe()} -> APPLY {dot()} 2", title(dot())
        # Tier 4: bends a rule (replays, dice, big grants).
        if kind == "retrigger":
            return f"{M} EVERY 4 -> RETRIGGER next", "Echo"
        if kind == "nextroll":
            return f"{M} EVERY 5 -> NEXTROLL 18", "Loaded"
        if kind == "full-add":
            return f"{M} EVERY 5 -> ADD {own()} 3", title(own())
        if kind == "status-grow":
            return f"{M} IF TARGET {foe()}>=2 -> APPLY {foe()} 2", title(foe())
        # Tier 5: two lines on the material event, the first feeding the second (gains resolve first).
        if kind == "own-feeds-foe":
            return f"{M} -> ADD {own()} 1; {M} IF {own()}>=2 -> APPLY {foe()} 2", title(foe())
        if kind == "foe-feeds-retrigger":
            return f"{M} EVERY 2 -> APPLY {foe()} 1; {M} IF TARGET {foe()}>=3 -> RETRIGGER next", title(foe())
        if kind == "dot-feeds-own":
            return f"{M} EVERY 2 -> APPLY {dot()} 1; {M} IF TARGET {dot()}>=3 -> ADD {own()} 2", title(dot())
        if kind == "rank-feeds-foe":
            nid, name = node()
            return f"{M} ONCE -> RANK {nid} 1; {M} EVERY 3 IF RANK:{nid}>=2 -> APPLY {foe()} 1", name
        raise ValueError(kind)

    def assign(self, row, cls):
        # Same-named bases (a few catalog rows repeat a name) share one modifier, so a name always means one mechanic.
        key = (str(row.get("name") or "").strip().lower(), str(row.get("type") or row.get("slot") or "").lower())
        if key in self.by_name:
            row["modifier"] = self.by_name[key]
            row.pop("modifierName", None)
            row.pop("triggerName", None)
            return
        tier = min(5, max(1, int(row.get("tier") or 1)))
        cls = cls if cls in CLASSES else "barbarian"
        shape = self._next(("shape", cls, tier), MODIFIER_SHAPES[tier])
        ctx = {}
        rule, _subject = self._rule(cls, shape, ctx)
        row["modifier"] = rule
        row.pop("modifierName", None)  # retired 2026-11-17: the name was flavor only (subject + tier word)
        row.pop("triggerName", None)
        self.by_name[key] = rule


def weapon_rows(gd, assigner):
    rows = load(gd, "Weapons.json")
    for w in rows:
        tags = [t.lower() for t in (w.get("tags") or [])]
        cls = next((c for c in CLASSES if c in tags), "barbarian")
        w["class"] = cls
        tier = int(w.get("tier") or 1)
        base = int(w.get("baseDamage") or 0)
        bmin, bmax = sorted((int(w.get("damageBonusMin") or 0), int(w.get("damageBonusMax") or 0)))
        center = (base + (bmin + bmax) / 2 + 3 * tier) * WEAPON_TIER_DAMAGE.get(tier, 1.0)
        w["damageMin"] = max(1, int(round(center * (1 - WEAPON_DAMAGE_SPREAD))))
        w["damageMax"] = max(w["damageMin"] + 1, int(round(center * (1 + WEAPON_DAMAGE_SPREAD))))
        assigner.assign(w, cls)
    return rows


def armor_rows(gd, assigner):
    rows = load(gd, "Armor.json")
    attrs = list(ATTR_CLASS)

    def scores(a):
        return {ATTR_CLASS[k]: int(a.get(k) or 0) for k in attrs}

    for a in rows:
        s = scores(a)
        top = max(s.values())
        a["class"] = None if top == 0 else max(CLASSES, key=lambda c: (s[c], -CLASSES.index(c)))
    # Every slot x tier cell gets at least one base per class: move the weakest-margin pieces from crowded classes.
    cells = defaultdict(list)
    for a in rows:
        cells[(a["slot"], int(a.get("tier") or 1))].append(a)
    for cell in cells.values():
        for a in cell:
            if a["class"] is None:
                counts = Counter(x["class"] for x in cell if x["class"])
                a["class"] = min(CLASSES, key=lambda c: counts[c])
        for want in CLASSES:
            if any(a["class"] == want for a in cell):
                continue
            counts = Counter(a["class"] for a in cell)
            donors = [a for a in cell if counts[a["class"]] > 1 and "starter" not in [t.lower() for t in (a.get("tags") or [])]]
            if not donors:
                continue
            donor = max(donors, key=lambda a: (scores(a)[want] - max(scores(a).values()), counts[a["class"]]))
            donor["class"] = want
    for a in rows:
        armor = int(a.get("armor") or 0)
        a["defenseMin"] = int(round(armor * 0.85))
        a["defenseMax"] = max(a["defenseMin"], int(round(armor * 1.15)))
        assigner.assign(a, a["class"])
    return rows


def rarity_rows(gd):
    rows = load(gd, "RarityTable.json")
    out = []
    for r in rows:
        min_level, min_lines, max_lines, explode = RARITY_COLUMNS[r["Name"]]
        out.append({"Name": r["Name"], "Weight": r["Weight"], "MinLevel": min_level, "MinLines": min_lines,
                    "MaxLines": max_lines, "Explode": explode})
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--gamedata", default=os.path.join(os.path.dirname(__file__), "..", "GameData"))
    ap.add_argument("--modifiers-only", action="store_true",
                    help="only rewrite Weapons.json / Armor.json (base modifiers); keep the hand-edited ItemMods.json")
    ap.add_argument("--families-only", action="store_true",
                    help="only rewrite ItemMods.json (mod families); keep Weapons / Armor / RarityTable")
    args = ap.parse_args()
    gd = os.path.abspath(args.gamedata)
    if args.families_only:
        families = build_families(gd)
        doc = load(gd, "ItemMods.json").get("_doc", "")
        save(gd, "ItemMods.json", {"_doc": doc, "families": families})
        print(f"ItemMods.json: {len(families)} families {dict(Counter(f['pool'] for f in families))}")
        return
    if args.modifiers_only:
        assigner = ModifierAssigner(gd)
        save(gd, "Weapons.json", weapon_rows(gd, assigner))
        save(gd, "Armor.json", armor_rows(gd, assigner))
        print("Weapons.json / Armor.json: base modifiers rewritten")
        return
    families = build_families(gd)
    save(gd, "ItemMods.json", {
        "_doc": "Item mod families (Documentation/ITEM_GENERATION_REDESIGN_2026-11-14.md). Generated by "
                "Scripts/build-item-mods.py, then hand-edited. pool: material|stat|mechanic|action. kind: stat "
                "(StatBonus of statType), mod (clone of the Modifications/PrefixMaterialQuality template), suffix "
                "(clone of a StatBonuses row), slots (+combo strip slots). Tier: keyword, min/max value, level (item "
                "level needed; slotLevel overrides per slot), weight, maxRarity (highest item rarity that can roll it; "
                "'Common' tiers are the common-only highs), slots (optional per-tier slot limit).",
        "families": families,
    })
    assigner = ModifierAssigner(gd)
    save(gd, "Weapons.json", weapon_rows(gd, assigner))
    save(gd, "Armor.json", armor_rows(gd, assigner))
    save(gd, "RarityTable.json", rarity_rows(gd), compact_rows=True)
    pools = Counter(f["pool"] for f in families)
    print(f"ItemMods.json: {len(families)} families {dict(pools)}")


if __name__ == "__main__":
    main()
