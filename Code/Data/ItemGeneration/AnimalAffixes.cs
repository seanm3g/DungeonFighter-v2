using System;
using System.Collections.Generic;
using System.Linq;

namespace RPGGame.Data.ItemGeneration
{
    /// <summary>
    /// Animals as "a mod for a mod" (<c>lootSystem.itemGeneration.animalAffixes</c>, user 2026-12-30; draft patch). Once an
    /// item's lines are rolled, it has <see cref="ItemGenerationConfig.AnimalChance"/> to gain one animal among those whose
    /// stats it carries: a Bear needs a STR line, a Griffin needs STR and AGI. The animal strengthens those lines on its
    /// own item: single +20%, +10% more per other worn piece with the same animal; double +40%, +20% more per other piece.
    /// <see cref="AnimalPacks"/> applies it when gear stats are summed. Off = animals are stat suffixes with the pack rule.
    /// </summary>
    public static class AnimalAffixes
    {
        /// <summary>An animal and the stat line types it strengthens (one = single, two = double).</summary>
        public sealed record Animal(string Name, params string[] Stats)
        {
            public bool IsDouble => Stats.Length > 1;
        }

        public static readonly IReadOnlyList<Animal> All = new[]
        {
            new Animal("Bear", "STR"),
            new Animal("Fox", "AGI"),
            new Animal("Spider", "TEC"),
            new Animal("Owl", "INT"),
            new Animal("Ox", "Health"),
            new Animal("Tortoise", "Armor"),
            new Animal("Salamander", "HealthRegen"),
            new Animal("Magpie", "MagicFind"),
            new Animal("Griffin", "STR", "AGI"),
            new Animal("Minotaur", "STR", "Health"),
            new Animal("Sphinx", "INT", "TEC"),
            new Animal("Basilisk", "TEC", "Armor"),
            new Animal("Phoenix", "HealthRegen", "INT"),
            new Animal("Kraken", "Health", "Armor")
        };

        private static ItemGenerationConfig Cfg =>
            GameConfiguration.Instance?.LootSystem?.ItemGeneration ?? new ItemGenerationConfig();

        /// <summary>True when animals roll on top of an item's lines; false = animal stat suffixes and packs.</summary>
        public static bool Enabled => Cfg.AnimalAffixes;

        public static Animal? Find(string? name) => string.IsNullOrWhiteSpace(name)
            ? null
            : All.FirstOrDefault(a => a.Name.Equals(name.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// The item's animal. Gear saved with an old animal suffix ("of the Dire Bear") counts as that animal, so it keeps
        /// working without rewriting the save.
        /// </summary>
        public static Animal? Of(Item? item)
        {
            if (item == null)
                return null;
            if (Find(item.Animal) is { } own)
                return own;
            var old = item.StatBonuses?.FirstOrDefault(AnimalPacks.IsAnimalLine);
            if (old == null)
                return null;
            return Find(old.ModLine!.Family) ?? All.FirstOrDefault(a => !a.IsDouble && Strengthens(a, old));
        }

        /// <summary>True when <paramref name="line"/> is a line of one of the animal's stats.</summary>
        public static bool Strengthens(Animal animal, StatBonus? line) =>
            line != null && animal.Stats.Any(s => s.Equals(line.StatType?.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>Animals whose every stat is on one of the item's lines.</summary>
        public static List<Animal> Eligible(Item item) =>
            All.Where(a => a.Stats.All(s => item.StatBonuses.Any(b => s.Equals(b?.StatType?.Trim(), StringComparison.OrdinalIgnoreCase))))
                .ToList();

        /// <summary>The check after every line is rolled: at most one animal, each eligible one equally likely.</summary>
        public static void Roll(Item item, Random rng)
        {
            if (!Enabled)
                return;
            var options = Eligible(item);
            if (options.Count > 0 && rng.Chance(Cfg.AnimalChance))
                item.Animal = options[rng.Next(options.Count)].Name;
        }

        /// <summary>% added to the animal's lines with <paramref name="pieces"/> worn pieces carrying it (this one included).</summary>
        public static int BoostPercent(Animal animal, int pieces)
        {
            int first = animal.IsDouble ? Cfg.AnimalDoublePercent : Cfg.AnimalSinglePercent;
            int more = animal.IsDouble ? Cfg.AnimalDoublePerExtraPercent : Cfg.AnimalSinglePerExtraPercent;
            return first + more * Math.Max(0, pieces - 1);
        }

        /// <summary>"of the Bear", or "" for an item without a rolled animal.</summary>
        public static string NameSuffix(Item? item) =>
            Enabled && Find(item?.Animal) is { } a ? $"of the {a.Name}" : "";

        /// <summary>"Bear: +20% to this item's Strength; +10% more per other Bear worn", or null.</summary>
        public static string? Describe(Item? item)
        {
            if (!Enabled || Of(item) is not { } a)
                return null;
            int first = BoostPercent(a, 1), more = BoostPercent(a, 2) - first;
            return $"{a.Name}: +{first}% to this item's {string.Join(" and ", a.Stats.Select(Label))}; +{more}% more per other {a.Name} worn";
        }

        private static string Label(string stat) => stat switch
        {
            "STR" => "Strength",
            "AGI" => "Agility",
            "TEC" => "Technique",
            "INT" => "Intelligence",
            "HealthRegen" => "Health Regen",
            "MagicFind" => "Magic Find",
            _ => stat
        };
    }
}
