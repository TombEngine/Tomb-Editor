#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.LevelData;
using TombLib.LevelData.Lighting.Objects;

namespace TombEditor.Rendering;

/// <summary>
/// Collects what the game can light the objects of each room with, once in a frame. A room keeps the same instance while nothing changes, which spares each of its objects the comparison.
/// </summary>
internal sealed class GameLightCollector
{
    private readonly ConditionalWeakTable<Room, Known> _rooms = [];

    private long _frame;

    /// <summary>Starts a frame, in which every room is looked at again.</summary>
    public void BeginFrame()
        => _frame++;

    /// <summary>Forgets everything.</summary>
    public void Clear()
        => _rooms.Clear();

    /// <summary>Gives the lights for the objects of a room, with those of the rooms around it that the game takes.</summary>
    /// <param name="room">The room.</param>
    public RoomGameLights Of(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);

        if (known.All is null || known.AllFrame != _frame)
        {
            RoomGameLights own = OwnOf(room);
            int portals = own.Lighting.PortalsToNeighbors;
            RoomGameLights[] sources = portals == 0 ? [own] : [own, .. NeighborsOf(room, portals).Select(OwnOf)];

            // The lights of each room are the same instance while nothing changes in it.
            if (known.All is null || !sources.AsSpan().SequenceEqual(known.Sources))
            {
                known.All = portals == 0 ? own : new RoomGameLights(own, sources.Skip(1));
                known.Sources = sources;
            }

            known.AllFrame = _frame;
        }

        return known.All;
    }

    private RoomGameLights OwnOf(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);

        if (known.Own is null || known.OwnFrame != _frame)
        {
            var own = new RoomGameLights(room, room.Level.Settings.Engine.Lights);

            if (!own.Equals(known.Own))
                known.Own = own;

            known.OwnFrame = _frame;
        }

        return known.Own;
    }

    private IEnumerable<Room> NeighborsOf(Room room, int portals)
    {
        var found = new HashSet<Room> { room };
        Room[] last = [room];

        for (int i = 0; i < portals; i++)
            last = [.. last.SelectMany(AdjoiningRoomsOf).Where(found.Add)];

        found.Remove(room);
        return found;
    }

    private Room[] AdjoiningRoomsOf(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);

        if (known.AdjoiningRooms is null || known.AdjoiningFrame != _frame)
        {
            known.AdjoiningRooms = FindAdjoiningRooms(room);
            known.AdjoiningFrame = _frame;
        }

        return known.AdjoiningRooms;
    }

    // Runs for each room in each frame, so it does without the list that Room.Portals makes.
    private static Room[] FindAdjoiningRooms(Room room)
    {
        var rooms = new List<Room>();
        PortalInstance? last = null;

        foreach (Sector sector in room.Sectors)
        {
            Add(sector.WallPortal);
            Add(sector.FloorPortal);
            Add(sector.CeilingPortal);
        }

        return [.. rooms];

        void Add(PortalInstance? portal)
        {
            if (portal is null || ReferenceEquals(portal, last))
                return;

            last = portal;

            if (!rooms.Contains(portal.AdjoiningRoom))
                rooms.Add(portal.AdjoiningRoom);
        }
    }

    private sealed class Known
    {
        public long OwnFrame { get; set; }

        public RoomGameLights? Own { get; set; }

        public long AllFrame { get; set; }

        public RoomGameLights? All { get; set; }

        public RoomGameLights[] Sources { get; set; } = [];

        public long AdjoiningFrame { get; set; }

        public Room[]? AdjoiningRooms { get; set; }
    }
}
