using System;
using System.Linq;
using System.Runtime.CompilerServices;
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
    /// Kept per hero (the Stable runs several heroes' dungeons at once); an enemy reads its foe's. Set by the dungeon loop
    /// (<c>DungeonOrchestrator</c>), which sims play through too. Outside a dungeon every key reads 0.
    /// </summary>
    public static class DungeonContext
    {
        private sealed class State
        {
            public Dungeon? Dungeon;
            public RPGGame.Environment? Room;
            public int RoomNumber, TotalRooms, Cleared, PendingSkips;
        }

        private static readonly ConditionalWeakTable<Character, State> _states = new();

        /// <summary>The hero whose dungeon <paramref name="c"/> is in (an enemy: its foe).</summary>
        private static Character? HeroOf(Character? c) =>
            c is Enemy e ? HeroEventHub.CurrentTarget(e) as Character : c;

        private static State? Of(Character? c) =>
            HeroOf(c) is { } h && _states.TryGetValue(h, out var s) && s.Dungeon != null ? s : null;

        public static Dungeon? Current(Character? c) => Of(c)?.Dungeon;

        /// <summary>The room the hero is in (the dungeon loop's, else the combat context's).</summary>
        public static RPGGame.Environment? RoomOf(Character? c) => Of(c)?.Room ?? CombatEnvironmentContext.CurrentRoom;

        public static void Begin(Dungeon dungeon, Character hero)
        {
            var s = _states.GetOrCreateValue(hero);
            s.Dungeon = dungeon;
            s.Room = null;
            s.RoomNumber = s.Cleared = s.PendingSkips = 0;
            s.TotalRooms = dungeon.Rooms?.Count ?? 0;
            RuleBook.Invalidate(hero);
            HeroEventHub.Raise(hero, "ONDUNGEONSTART");
        }

        public static void EnterRoom(Character hero, RPGGame.Environment? room, int roomNumber, int totalRooms)
        {
            if (Of(hero) is not { } s)
                return;
            s.Room = room;
            s.RoomNumber = roomNumber;
            s.TotalRooms = totalRooms;
        }

        public static void RoomCleared(Character hero)
        {
            if (Of(hero) is { } s)
                s.Cleared++;
        }

        /// <summary>The dungeon was cleared: ONDUNGEONCLEAR, then the context ends.</summary>
        public static void Clear(Character hero)
        {
            if (Of(hero) != null)
                HeroEventHub.Raise(hero, "ONDUNGEONCLEAR");
            End(hero);
        }

        public static void End(Character? hero)
        {
            if (hero != null && _states.TryGetValue(hero, out var s))
            {
                s.Dungeon = null;
                s.Room = null;
                s.RoomNumber = s.TotalRooms = s.Cleared = s.PendingSkips = 0;
                RuleBook.Invalidate(hero);
            }
        }

        /// <summary>Rooms to skip on the next advance; resets to 0.</summary>
        public static int TakeSkips(Character hero)
        {
            if (Of(hero) is not { } s)
                return 0;
            int n = s.PendingSkips;
            s.PendingSkips = 0;
            return n;
        }

        /// <summary>The dungeon theme's identity (EnemyAffixes.json), with its <c>heroRules</c>.</summary>
        public static RPGGame.Data.EnemyDungeonIdentity? Identity(Character? c) =>
            Current(c) is { } d ? RPGGame.Data.AffixDataLoader.Enemy.DungeonFor(d.Theme) : null;

        public static double Key(Character c, string key)
        {
            var s = Of(c);
            if (s == null)
                return 0;
            return key switch
            {
                "DEPTH" => s.RoomNumber,
                "ROOMS" => s.TotalRooms,
                "ROOMSLEFT" => Math.Max(0, s.TotalRooms - s.RoomNumber),
                "CLEARED" => s.Cleared,
                "DLEVEL" => s.Dungeon?.MinLevel ?? 0,
                _ => 0
            };
        }

        /// <summary>ROOM x: the current room's affix name, theme, room type or a terrain tag.</summary>
        public static bool RoomIs(Character c, string what)
        {
            var room = RoomOf(c);
            if (room == null)
                return false;
            bool eq(string? s) => !string.IsNullOrWhiteSpace(s)
                && string.Equals(s.Replace(" ", "").Replace("_", ""), what.Replace(" ", "").Replace("_", ""), StringComparison.OrdinalIgnoreCase);
            return eq(room.RoomAffix?.Name) || eq(room.Theme) || eq(room.RoomType) || room.Tags.Any(eq);
        }

        /// <summary>DUNGEON x: the dungeon's theme or name. REGION x: its identity's region (else its spawn region).</summary>
        public static bool DungeonIs(Character c, string what) =>
            Current(c) is { } d && (string.Equals(d.Theme, what, StringComparison.OrdinalIgnoreCase)
                                    || string.Equals(d.Name?.Replace(" ", "_"), what, StringComparison.OrdinalIgnoreCase));

        public static bool RegionIs(Character c, string what) =>
            Current(c) is { } d && (string.Equals(Identity(c)?.Region, what, StringComparison.OrdinalIgnoreCase)
                                    || string.Equals(d.SpawnRegionId, what, StringComparison.OrdinalIgnoreCase));

        /// <summary>The room after this one (null at the last room or outside a dungeon).</summary>
        public static RPGGame.Environment? NextRoom(Character c)
        {
            var d = Current(c);
            var t = d?.TraversalState;
            if (d == null || t == null)
                return null;
            int next = t.NextContentIndex + 1;
            return next >= 0 && next < d.Rooms.Count ? d.Rooms[next] : null;
        }

        /// <summary>NEXTROOM AFFIX name: the next room takes that room affix (its hazards and rules; its enemies are already rolled).</summary>
        public static bool SetNextRoomAffix(Character c, string name)
        {
            var room = NextRoom(c);
            var def = RPGGame.Data.AffixDataLoader.Room.Affixes.FirstOrDefault(a =>
                string.Equals(a.Name.Replace(" ", "_"), name, StringComparison.OrdinalIgnoreCase)
                || string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
            if (room == null || def == null)
                return false;
            room.RoomAffix = def;
            return true;
        }

        /// <summary>NEXTROOM ENEMIES -n: the next room loses up to n enemies (at least one stays).</summary>
        public static bool RemoveNextRoomEnemies(Character c, int n)
        {
            var enemies = NextRoom(c)?.GetEnemies();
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
        public static bool Skip(Character c, int n)
        {
            if (Of(c) is not { } s || n <= 0 || NextRoom(c) == null)
                return false;
            s.PendingSkips += n;
            return true;
        }
    }
}
