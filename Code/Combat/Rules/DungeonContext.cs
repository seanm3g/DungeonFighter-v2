using System;
using System.Linq;
using RPGGame.Combat.Events;

namespace RPGGame.Combat.Rules
{
    /// <summary>
    /// Rooms and dungeons in the rule language (2026-11-29, Documentation/RULE_WIRING.md):
    /// <list type="bullet">
    /// <item>Keys: <c>DEPTH</c> (this room's number), <c>ROOMS</c> (rooms in the dungeon), <c>ROOMSLEFT</c>, <c>CLEARED</c>
    /// (rooms cleared this dungeon), <c>DLEVEL</c> (the dungeon's level). Conditions <c>ROOM x</c> (the room's affix, theme,
    /// type or a terrain tag), <c>DUNGEON x</c> (its theme or name), <c>REGION x</c>.</item>
    /// <item>Events ONDUNGEONSTART, ONDUNGEONCLEAR (and ONROOMENTER, ONROOMSCLEARED).</item>
    /// <item>Owners: a room affix's <c>heroRules</c> and a dungeon identity's <c>heroRules</c> sit in the hero's rule book while
    /// the hero is there (<see cref="RuleBook"/>).</item>
    /// <item>Verbs that change what comes next: <c>NEXTROOM AFFIX name</c>, <c>NEXTROOM ENEMIES -n</c>, <c>SKIPROOM [n]</c>.</item>
    /// </list>
    /// Set by the dungeon loop (<c>DungeonOrchestrator</c>), which sims play through too. Outside a dungeon every key reads 0.
    /// </summary>
    public static class DungeonContext
    {
        public static Dungeon? Current { get; private set; }
        public static int RoomNumber { get; private set; }
        public static int TotalRooms { get; private set; }
        public static int Cleared { get; private set; }
        /// <summary>Rooms the next advance skips (SKIPROOM).</summary>
        public static int PendingSkips { get; private set; }
        /// <summary>Changes when a dungeon starts, a room is entered or cleared (RuleBook signatures read it).</summary>
        public static int Version { get; private set; }

        public static void Begin(Dungeon dungeon, Character? hero)
        {
            Current = dungeon;
            RoomNumber = 0;
            TotalRooms = dungeon.Rooms?.Count ?? 0;
            Cleared = 0;
            PendingSkips = 0;
            Version++;
            if (hero != null)
            {
                RuleBook.Invalidate(hero);
                HeroEventHub.Raise(hero, "ONDUNGEONSTART");
            }
        }

        public static void EnterRoom(int roomNumber, int totalRooms)
        {
            RoomNumber = roomNumber;
            TotalRooms = totalRooms;
            Version++;
        }

        public static void RoomCleared()
        {
            Cleared++;
            Version++;
        }

        /// <summary>The dungeon was cleared: ONDUNGEONCLEAR, then the context ends.</summary>
        public static void Clear(Character? hero)
        {
            if (hero != null && Current != null)
                HeroEventHub.Raise(hero, "ONDUNGEONCLEAR");
            End();
        }

        public static void End()
        {
            Current = null;
            RoomNumber = TotalRooms = Cleared = PendingSkips = 0;
            Version++;
        }

        /// <summary>Rooms to skip on the next advance; resets to 0.</summary>
        public static int TakeSkips()
        {
            int n = PendingSkips;
            PendingSkips = 0;
            return n;
        }

        /// <summary>The dungeon theme's identity (EnemyAffixes.json), with its <c>heroRules</c>.</summary>
        public static RPGGame.Data.EnemyDungeonIdentity? Identity =>
            Current == null ? null : RPGGame.Data.AffixDataLoader.Enemy.DungeonFor(Current.Theme);

        public static double Key(string key) => key switch
        {
            "DEPTH" => RoomNumber,
            "ROOMS" => TotalRooms,
            "ROOMSLEFT" => Math.Max(0, TotalRooms - RoomNumber),
            "CLEARED" => Cleared,
            "DLEVEL" => Current?.MinLevel ?? 0,
            _ => 0
        };

        /// <summary>ROOM x: the current room's affix name, theme, room type or a terrain tag.</summary>
        public static bool RoomIs(string what)
        {
            var room = CombatEnvironmentContext.CurrentRoom;
            if (room == null)
                return false;
            bool eq(string? s) => !string.IsNullOrWhiteSpace(s)
                && string.Equals(s.Replace(" ", "").Replace("_", ""), what.Replace(" ", "").Replace("_", ""), StringComparison.OrdinalIgnoreCase);
            return eq(room.RoomAffix?.Name) || eq(room.Theme) || eq(room.RoomType) || room.Tags.Any(eq);
        }

        /// <summary>DUNGEON x: the dungeon's theme or name. REGION x: its identity's region (else its spawn region).</summary>
        public static bool DungeonIs(string what) =>
            Current != null && (string.Equals(Current.Theme, what, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(Current.Name?.Replace(" ", "_"), what, StringComparison.OrdinalIgnoreCase));

        public static bool RegionIs(string what) =>
            Current != null && (string.Equals(Identity?.Region, what, StringComparison.OrdinalIgnoreCase)
                                || string.Equals(Current.SpawnRegionId, what, StringComparison.OrdinalIgnoreCase));

        /// <summary>The room after this one (null at the last room or outside a dungeon).</summary>
        public static RPGGame.Environment? NextRoom()
        {
            var d = Current;
            var t = d?.TraversalState;
            if (d == null || t == null)
                return null;
            int next = t.NextContentIndex + 1;
            return next >= 0 && next < d.Rooms.Count ? d.Rooms[next] : null;
        }

        /// <summary>NEXTROOM AFFIX name: the next room takes that room affix (its hazards and rules; its enemies are already rolled).</summary>
        public static bool SetNextRoomAffix(string name)
        {
            var room = NextRoom();
            var def = RPGGame.Data.AffixDataLoader.Room.Affixes.FirstOrDefault(a =>
                string.Equals(a.Name.Replace(" ", "_"), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
            if (room == null || def == null)
                return false;
            room.RoomAffix = def;
            return true;
        }

        /// <summary>NEXTROOM ENEMIES -n: the next room loses up to n enemies (at least one stays).</summary>
        public static bool RemoveNextRoomEnemies(int n)
        {
            var enemies = NextRoom()?.GetEnemies();
            if (enemies == null || n <= 0)
                return false;
            int removed = 0;
            while (removed < n && enemies.Count > 1)
            {
                enemies.RemoveAt(enemies.Count - 1);
                removed++;
            }
            return removed > 0;
        }

        /// <summary>SKIPROOM n: the next n rooms are passed by (no fight, no loot from them).</summary>
        public static bool Skip(int n)
        {
            if (Current == null || n <= 0 || NextRoom() == null)
                return false;
            PendingSkips += n;
            return true;
        }
    }
}
