#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using TombLib.LevelData;
using TombLib.LevelData.Engines;
using TombLib.LevelData.Lighting.Objects;

namespace TombEditor.Rendering;

/// <summary>
/// Collects what the game can light the objects of each room with, once in a frame. A room keeps the same instance while nothing changes, which spares each of its objects the comparison.
/// </summary>
internal sealed class GameLightCollector
{
    private readonly ConditionalWeakTable<Room, Known> _rooms = [];

    // The room that is looked at and those around it, kept only to spare each frame the memory.
    private readonly List<Room> _roomsInReach = [];

    private long _frame;

    /// <summary>Starts a frame, in which every room is looked at again.</summary>
    public void BeginFrame()
        => _frame++;

    /// <summary>Forgets everything.</summary>
    public void Clear()
    {
        _rooms.Clear();
        _roomsInReach.Clear();
    }

    /// <summary>Gives the lights for the objects of a room, with those of the rooms around it that the game takes.</summary>
    /// <param name="room">The room.</param>
    public RoomGameLights Of(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);

        if (known.All is null || known.AllFrame != _frame)
        {
            RoomGameLights own = OwnOf(room);
            int portals = own.Lighting.PortalsToNeighbors;

            if (portals == 0)
            {
                known.All = own;
            }
            else
            {
                FindRoomsInReach(room, portals);

                if (known.All is null || !AreFromRoomsInReach(known.Sources))
                {
                    known.Sources = [.. _roomsInReach.Select(OwnOf)];
                    known.All = new RoomGameLights(own, known.Sources.Skip(1));
                }
            }

            known.AllFrame = _frame;
        }

        return known.All;
    }

    // The lights of a room are the same instance while nothing changes in it.
    private bool AreFromRoomsInReach(RoomGameLights[] sources)
    {
        if (sources.Length != _roomsInReach.Count)
            return false;

        for (int i = 0; i < sources.Length; i++)
        {
            if (!ReferenceEquals(sources[i], OwnOf(_roomsInReach[i])))
                return false;
        }

        return true;
    }

    private RoomGameLights OwnOf(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);

        if (known.Own is null || known.OwnFrame != _frame)
        {
            LightRules rules = room.Level.Settings.Engine.Lights;

            if (known.Own?.IsStillOf(room, rules) != true)
                known.Own = new RoomGameLights(room, rules);

            known.OwnFrame = _frame;
        }

        return known.Own;
    }

    // Puts the room first, then those behind its portals, then those behind theirs.
    private void FindRoomsInReach(Room room, int portals)
    {
        _roomsInReach.Clear();
        _roomsInReach.Add(room);

        int next = 0;

        for (int i = 0; i < portals; i++)
        {
            int end = _roomsInReach.Count;

            for (; next < end; next++)
            {
                Room from = _roomsInReach[next];

                foreach (PortalInstance portal in PortalsOf(from))
                {
                    // A portal that was removed has no room any more.
                    if (portal.Room == from && !_roomsInReach.Contains(portal.AdjoiningRoom))
                        _roomsInReach.Add(portal.AdjoiningRoom);
                }
            }
        }
    }

    // Can hold portals that were removed since.
    private PortalInstance[] PortalsOf(Room room)
    {
        Known known = _rooms.GetOrCreateValue(room);
        int geometryVersion = room.RoomGeometry.Version;

        // Whoever adds or restores a portal builds the geometry of its rooms again, because the portal is an opening in it.
        if (known.Portals is null || known.GeometryVersion != geometryVersion)
        {
            known.Portals = [.. room.Portals];
            known.GeometryVersion = geometryVersion;
        }

        return known.Portals;
    }

    private sealed class Known
    {
        public long OwnFrame { get; set; }

        public RoomGameLights? Own { get; set; }

        public long AllFrame { get; set; }

        public RoomGameLights? All { get; set; }

        // What All was made from: the lights of the room, then those of the rooms around it.
        public RoomGameLights[] Sources { get; set; } = [];

        public int GeometryVersion { get; set; }

        public PortalInstance[]? Portals { get; set; }
    }
}
