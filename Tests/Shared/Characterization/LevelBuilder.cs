using System;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.RoomEditing;

namespace TestSupport;

/// <summary>
/// Builds a level in code for the tests: rooms in chosen slots and places, their sectors shaped through <see cref="RoomBuilder"/>, portals, flip rooms,
/// ghost blocks and objects. Nothing touches the disk or the renderer, so a built level can be dumped, saved, loaded and compiled by a test on any platform.
/// </summary>
/// <remarks>
/// The builder does the same steps on the level model that the editor does (it adds objects and portals through <see cref="Room.AddObject"/> and makes a
/// flip room the way the editor does), so a built level is one that the editor could have made. Positions of rooms are in sectors on X and Z and in world
/// units on Y, like <see cref="Room.Position"/>; heights of sectors are in world units relative to the room (256 is one click).
/// </remarks>
public sealed class LevelBuilder
{
    /// <summary>Creates a builder over a new, empty level of a game version, with the engine catalogs loaded.</summary>
    /// <param name="version">The game version of the level.</param>
    public LevelBuilder(TRVersion.Game version)
    {
        // The editors always run with the engine catalogs loaded; loading them here also keeps the results independent of test order.
        CatalogSetup.EnsureLoaded();

        Level = Level.CreateSimpleLevel(version);

        // A new level has a default room in the first slot; the rooms of the test take its place.
        Level.Rooms[0] = null;
    }

    /// <summary>Gets the level that is being built; its settings can be changed directly.</summary>
    public Level Level { get; }

    /// <summary>Adds a room with a flat floor at height 0 and walls around its border, lit by the default ambient light of the level.</summary>
    /// <param name="name">The name of the room.</param>
    /// <param name="sizeX">The number of sectors on X, the border walls included (at least 3).</param>
    /// <param name="sizeZ">The number of sectors on Z, the border walls included (at least 3).</param>
    /// <param name="position">The position of the room: sectors on X and Z, world units on Y.</param>
    /// <param name="slot">The slot of the room in the room table, or <see langword="null"/> for the first free slot.</param>
    /// <param name="ceiling">The height of the ceiling in world units.</param>
    /// <exception cref="InvalidOperationException">The slot holds a room already.</exception>
    public RoomBuilder AddRoom(string name, int sizeX, int sizeZ, VectorInt3 position = default, int? slot = null, int ceiling = Room.DefaultHeight)
    {
        var room = new Room(Level, sizeX, sizeZ, Level.Settings.DefaultAmbientLight, name, ceiling) { Position = position };

        Assign(room, slot);
        return new RoomBuilder(Level, room);
    }

    /// <summary>
    /// Makes the flip room of a room with the steps of the editor: a copy of the room with the objects that go to flip rooms, unlocked, named after the
    /// room, and linked with it in an alternate group. Portals that are added to either room afterwards are copied to the other one.
    /// </summary>
    /// <param name="baseRoom">The room that gets a flip room.</param>
    /// <param name="group">The alternate group (the flip map number).</param>
    /// <param name="slot">The slot of the flip room in the room table, or <see langword="null"/> for the first free slot.</param>
    /// <exception cref="InvalidOperationException">The room has a flip room or is one, or the slot holds a room already.</exception>
    public RoomBuilder AddFlipRoom(Room baseRoom, short group, int? slot = null)
    {
        if (baseRoom.Alternated)
            throw new InvalidOperationException($"The room {baseRoom.Name} has a flip room or is one already.");

        Room flipped = RoomCopy.Create(baseRoom, Level, instance => instance.CopyToAlternateRooms);

        flipped.Properties.Locked = false;
        flipped.Name = baseRoom.Name + " (Flipped)";
        flipped.Rebuild(relight: false);

        Assign(flipped, slot);

        baseRoom.AlternateGroup = group;
        baseRoom.AlternateRoom = flipped;
        flipped.AlternateGroup = group;
        flipped.AlternateBaseRoom = baseRoom;

        return new RoomBuilder(Level, flipped);
    }

    /// <summary>Rebuilds the geometry of every room (without relighting) and returns the level.</summary>
    public Level Build()
    {
        foreach (Room room in Level.ExistingRooms)
            room.Rebuild(relight: false);

        return Level;
    }

    private void Assign(Room room, int? slot)
    {
        if (slot is not int index)
        {
            Level.AssignRoomToFree(room);
            return;
        }

        if (Level.Rooms[index] is not null)
            throw new InvalidOperationException($"The slot {index} holds the room {Level.Rooms[index].Name} already.");

        Level.Rooms[index] = room;
    }
}
