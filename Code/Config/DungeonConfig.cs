using System;
using System.Collections.Generic;

namespace RPGGame
{
    /// <summary>
    /// Dungeon scaling configuration
    /// </summary>
    public class DungeonScalingConfig
    {
        public int RoomCountBase { get; set; } = 2;
        public double RoomCountPerLevel { get; set; } = 0.5;
        /// <summary>
        /// Optional room count by level band (<see cref="CurveBand.Multiplier"/> = rooms; a fraction is the chance of one
        /// more room). When present it replaces <see cref="RoomCountPerLevel"/>; a level outside every band takes the
        /// nearest band. <see cref="RoomCountBase"/> and <see cref="MaxRoomCount"/> still clamp it.
        /// </summary>
        public List<CurveBand> RoomCountBands { get; set; } = new();
        /// <summary>
        /// Optional cap on fights (enemies fought) per dungeon by level band (2026-12-14, user: "level 1 dungeons no more
        /// than 2 fights"; <see cref="CurveBand.Multiplier"/> = max fights). A level outside every band has no cap. The
        /// merged boss counts as one fight; extra enemies (e.g. a Crowded room) are dropped from the earliest rooms.
        /// </summary>
        public List<CurveBand> MaxFightsBands { get; set; } = new();

        /// <summary>Max fights for a dungeon at <paramref name="level"/> (0 = no cap).</summary>
        public int GetMaxFights(int level)
        {
            foreach (var b in MaxFightsBands ?? new List<CurveBand>())
            {
                if (level >= b.From && level <= b.To)
                    return Math.Max(0, (int)Math.Round(b.Multiplier));
            }
            return 0;
        }

        /// <summary>Upper bound on rooms per dungeon (0 = no cap). Keeps fights-per-dungeon inside the health budget.</summary>
        public int MaxRoomCount { get; set; }
        /// <summary>Percent of effective max HP restored after each won fight inside a dungeon (0 = none, legacy).</summary>
        public double PostFightHealPercent { get; set; }
        public int EnemyCountPerRoom { get; set; } = 2;
        public double BossRoomChance { get; set; } = 0.1;
        /// <summary>
        /// When true, the final room's enemies merge into one boss: every enemy's actions in one sequence (the dungeon's
        /// longest), the room's summed HP and rewards. Off = the final room fights like any other (legacy).
        /// </summary>
        public bool BossMergesRoom { get; set; }
        /// <summary>Damage scale on the merged boss's swings (1 = one room enemy's hit; the merged fight keeps the
        /// hero's combo running, so a boss at 1 costs less HP than the room it replaced).</summary>
        public double BossDamageMultiplier { get; set; } = 1.0;
        /// <summary>Scale on the merged boss's summed room HP (1 = the whole room's HP in one body).</summary>
        public double BossHealthMultiplier { get; set; } = 1.0;
        public double TrapRoomChance { get; set; } = 0.2;
        public double TreasureRoomChance { get; set; } = 0.15;
        public string Description { get; set; } = "";

        /// <summary>
        /// The two room counts a dungeon at <paramref name="level"/> can roll and the chance of the larger one.
        /// Rooms grow by <see cref="RoomCountPerLevel"/> per level; the fraction is a chance of one more room, so the
        /// average grows smoothly instead of stepping (0.5/level: L5 rolls 2 or 3 rooms, L6 always 3, L7 3 or 4).
        /// Never below <see cref="RoomCountBase"/> (or 1), never above <see cref="MaxRoomCount"/> when set.
        /// </summary>
        public (int Low, int High, double HighChance) GetRoomCountRange(int level)
        {
            double exact = RoomCountBands is { Count: > 0 }
                ? Math.Max(0, RoomCountBandAt(level))
                : Math.Max(0, level) * RoomCountPerLevel;
            int low = (int)Math.Floor(exact);
            double frac = exact - low;
            int floor = Math.Max(1, RoomCountBase);
            int Clamp(int n)
            {
                n = Math.Max(floor, n);
                return MaxRoomCount > 0 ? Math.Min(n, MaxRoomCount) : n;
            }
            int lo = Clamp(low), hi = Clamp(low + 1);
            if (frac < 1e-9 || lo == hi)
                return (lo, lo, 0);
            return (lo, hi, frac);
        }

        private double RoomCountBandAt(int level)
        {
            CurveBand? nearest = null;
            int best = int.MaxValue;
            foreach (var b in RoomCountBands)
            {
                if (level >= b.From && level <= b.To)
                    return b.Multiplier;
                int d = level < b.From ? b.From - level : level - b.To;
                if (d < best) { best = d; nearest = b; }
            }
            return nearest?.Multiplier ?? RoomCountBase;
        }

        /// <summary>Rolls a dungeon's room count from <see cref="GetRoomCountRange"/>.</summary>
        public int RollRoomCount(int level, Random random)
        {
            var (low, high, chance) = GetRoomCountRange(level);
            return chance > 0 && random.Chance(chance) ? high : low;
        }

        public void EnsureSensibleDefaults()
        {
            if (RoomCountBase <= 0)
                RoomCountBase = 2;
            if (RoomCountPerLevel <= 0)
                RoomCountPerLevel = 0.5;
            if (EnemyCountPerRoom <= 0)
                EnemyCountPerRoom = 2;
            if (BossRoomChance < 0)
                BossRoomChance = 0;
            if (TrapRoomChance < 0)
                TrapRoomChance = 0;
            if (TreasureRoomChance < 0)
                TreasureRoomChance = 0;
        }
    }

    /// <summary>
    /// Dungeon generation configuration
    /// </summary>
    public class DungeonGenerationConfig
    {
        public int minRooms { get; set; } = 2;
        public double roomCountScaling { get; set; } = 0.5;
        public double hostileRoomChance { get; set; } = 0.8;
        public string bossRoomName { get; set; } = "Boss";
        public string DefaultTheme { get; set; } = "Forest";
        public string DefaultRoomType { get; set; } = "Chamber";
        public int DefaultDungeonLevels { get; set; } = 5;
        public int DefaultRoomCount { get; set; } = 3;
        public List<string> EquipmentSlots { get; set; } = new() { "Head", "Chest", "Feet", "Weapon" };
        public List<string> StatusEffectTypes { get; set; } = new() { "bleed", "poison", "burn", "slow", "weaken", "stun" };
        public string DefaultCharacterName { get; set; } = "Unknown";
        public string Description { get; set; } = "Dungeon generation defaults and configuration";
    }
}
