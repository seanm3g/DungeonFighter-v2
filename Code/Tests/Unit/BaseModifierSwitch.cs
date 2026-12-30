using System;

namespace RPGGame.Tests.Unit
{
    /// <summary>Sets <c>lootSystem.itemGeneration.baseModifiers</c> for one suite, whatever the active patch says, and restores it.</summary>
    internal sealed class BaseModifierSwitch : IDisposable
    {
        private readonly ItemGenerationConfig _cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
        private readonly bool _old;

        public BaseModifierSwitch(bool on)
        {
            _old = _cfg.BaseModifiers;
            _cfg.BaseModifiers = on;
        }

        public void Dispose() => _cfg.BaseModifiers = _old;
    }

    /// <summary>Same for <c>leatherLuckAffix</c>: off = the 3-piece Lucky set, on = the Luck re-roll affix.</summary>
    internal sealed class LeatherLuckSwitch : IDisposable
    {
        private readonly ItemGenerationConfig _cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
        private readonly bool _old;

        public LeatherLuckSwitch(bool affix)
        {
            _old = _cfg.LeatherLuckAffix;
            _cfg.LeatherLuckAffix = affix;
        }

        public void Dispose() => _cfg.LeatherLuckAffix = _old;
    }

    /// <summary>Same for <c>affixSlots</c>: null = the weighted lines, else the given table.</summary>
    internal sealed class AffixSlotSwitch : IDisposable
    {
        private readonly ItemGenerationConfig _cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
        private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, int[]>> _old;

        public AffixSlotSwitch(System.Collections.Generic.Dictionary<string, System.Collections.Generic.Dictionary<string, int[]>>? table)
        {
            _old = _cfg.AffixSlots;
            _cfg.AffixSlots = table ?? new();
        }

        public void Dispose() => _cfg.AffixSlots = _old;
    }

    /// <summary>Same for <c>animalAffixes</c>: off = animal suffixes and packs, on = an animal boosts its stat lines.</summary>
    internal sealed class AnimalAffixSwitch : IDisposable
    {
        private readonly ItemGenerationConfig _cfg = GameConfiguration.Instance.LootSystem.ItemGeneration;
        private readonly bool _old;
        private readonly double _oldChance;

        public AnimalAffixSwitch(bool on, double chance = 0.25)
        {
            _old = _cfg.AnimalAffixes;
            _oldChance = _cfg.AnimalChance;
            _cfg.AnimalAffixes = on;
            _cfg.AnimalChance = chance;
        }

        public void Dispose()
        {
            _cfg.AnimalAffixes = _old;
            _cfg.AnimalChance = _oldChance;
        }
    }
}
