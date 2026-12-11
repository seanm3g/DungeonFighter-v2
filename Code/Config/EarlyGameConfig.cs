using System;

namespace RPGGame
{
    /// <summary>
    /// Tunable knobs for level 1–early progression: starter gear and bonus class points.
    /// </summary>
    public class EarlyGameConfig
    {
        public StartingClassPointsBonusConfig StartingClassPointsBonus { get; set; } = new();

        public void EnsureValidDefaults()
        {
            StartingClassPointsBonus ??= new StartingClassPointsBonusConfig();
            StartingClassPointsBonus.EnsureValidDefaults();
        }
    }

    public class StartingClassPointsBonusConfig
    {
        public int Mace { get; set; }
        public int Sword { get; set; }
        public int Dagger { get; set; }
        public int Wand { get; set; }

        public void EnsureValidDefaults()
        {
            Mace = Math.Clamp(Mace, 0, 5);
            Sword = Math.Clamp(Sword, 0, 5);
            Dagger = Math.Clamp(Dagger, 0, 5);
            Wand = Math.Clamp(Wand, 0, 5);
        }
    }
}
