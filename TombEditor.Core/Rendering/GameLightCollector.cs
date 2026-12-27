#nullable enable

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
            RoomGameLights all = portals == 0 ? own : new RoomGameLights(own, NeighborsOf(room, portals).Select(OwnOf));

            if (!all.Equals(known.All))
                known.All = all;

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
            known.AdjoiningRooms = [.. room.Portals.Select(static portal => portal.AdjoiningRoom).Distinct()];
            known.AdjoiningFrame = _frame;
        }

        return known.AdjoiningRooms;
    }

    private sealed class Known
    {
        public long OwnFrame { get; set; }

        public RoomGameLights? Own { get; set; }

        public long AllFrame { get; set; }

        public RoomGameLights? All { get; set; }

        public long AdjoiningFrame { get; set; }

        public Room[]? AdjoiningRooms { get; set; }
    }
}
