#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Placeables;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Building;

/// <summary>
/// Plans a door with what opens it: where the door stands and how it turns, where a switch or a key hole hangs, and which sectors a trigger may take.
/// </summary>
/// <remarks>
/// <para>
/// <b>Which way a door turns.</b> A door object closes the sector next to its own sector that its rotation points to, as the door code of the engines reads
/// it when the level starts (<c>InitializeDoor</c> in <c>Objects/Generic/Doors/generic_doors.cpp</c> of TombEngine, <c>Door_Initialise</c> in
/// <c>game/objects/general/door.c</c> of TRX, both from <c>InitialiseDoor</c> of TR4): at a rotation of 0 the sector on
/// negative Z, at 90 degrees the sector on negative X, at 180 the sector on positive Z and at 270 the sector on positive X. While the door is shut that sector
/// is a wall for Lara and the enemies; when it is a wall portal, the matching sector of the room beyond is closed too. Any other rotation closes the sector on
/// positive X, so a door always gets one of the four.
/// </para>
/// <para>
/// <b>Which way a switch or a key hole turns.</b> Lara uses an object on a wall facing the wall, and the object takes the rotation she has then: 0 degrees
/// faces positive Z, 90 positive X, 180 negative Z and 270 negative X. The engine lets her use it only when her heading is close to the rotation of the
/// object, and then turns her to it (<c>TestLaraPosition</c> and <c>AlignLaraPosition</c> in <c>Game/collision/collide_item.cpp</c> of TombEngine). The
/// editor writes the rotation in degrees and the compiler turns it into the angle of the engine, 65536 to a full turn, the same way round.
/// </para>
/// </remarks>
public static class DoorPlanner
{
    /// <summary>Plans a door.</summary>
    /// <param name="room">The room of the door; not a flip room.</param>
    /// <param name="sector">The sector of the door, in the room; open floor inside the border walls.</param>
    /// <param name="blocks">The side of the sector that the door closes (one of the four axis directions).</param>
    /// <param name="profile">The movement limits of Lara.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The room is a flip room, the sector is not open floor, the side is a solid wall, or the doorway is too low for Lara.</exception>
    public static DoorPlan Door(Room room, VectorInt2 sector, Direction blocks, MovementProfile profile)
    {
        RequireMoveableRoom(room);
        RequireOpenSector(room, sector, "the door");

        VectorInt2 blocked = sector + LevelSpace.OffsetOf(blocks);
        Sector beyond = room.Sectors[blocked.X, blocked.Y];
        bool portal = beyond.WallPortal is not null;

        if (beyond.IsAnyWall && !portal)
        {
            throw new BuildRefusedException(
                $"The door would close the {BuildSite.Name(room, blocked.X, blocked.Y)}, which is a wall. A door closes the doorway next to its sector: give the side where the way goes on.");
        }

        Sector own = room.Sectors[sector.X, sector.Y];
        int clearance = BuildSite.Clearance(own, BuildSite.FloorOf(own));

        if (!beyond.IsAnyWall)
            clearance = Math.Min(clearance, BuildSite.Clearance(beyond, BuildSite.FloorOf(beyond)));

        if (clearance < profile.LeastHeight)
            throw new BuildRefusedException($"The doorway is {clearance} units high, less than the {profile.LeastHeight} that Lara needs to get through.");

        var notes = new List<string>
        {
            $"While the door is shut, the {BuildSite.Name(room, blocked.X, blocked.Y)} is closed{(portal ? ", and so is the matching sector of the room beyond its portal" : string.Empty)}."
        };

        if (clearance < profile.Headroom)
            notes.Add($"The doorway is {clearance} units high, so Lara crawls through it.");

        return new DoorPlan(sector, blocks, DoorRotation(blocks), blocked, portal, clearance, notes);
    }

    /// <summary>Plans an object that hangs on a wall, such as a switch or a key hole.</summary>
    /// <param name="room">The room of the object; not a flip room.</param>
    /// <param name="sector">The sector in front of the wall, in the room; open floor inside the border walls.</param>
    /// <param name="wall">The side of the sector where the wall is (one of the four axis directions).</param>
    /// <param name="what">What the object is, for the messages.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The room is a flip room, the sector is not open floor, or no solid wall is on that side.</exception>
    public static WallFixturePlan WallFixture(Room room, VectorInt2 sector, Direction wall, string what)
    {
        RequireMoveableRoom(room);
        RequireOpenSector(room, sector, what);

        VectorInt2 behind = sector + LevelSpace.OffsetOf(wall);
        Sector next = room.Sectors[behind.X, behind.Y];

        if (!next.IsAnyWall || next.WallPortal is not null)
            throw new BuildRefusedException($"The {what} needs a wall on its side, but the {BuildSite.Name(room, behind.X, behind.Y)} is open. Give the side where the wall is.");

        return new WallFixturePlan(sector, wall, FixtureRotation(wall));
    }

    /// <summary>Checks that a trigger may take an area: open sectors of the room that hold no trigger yet (the triggers of one sector act as one).</summary>
    /// <param name="room">The room of the trigger.</param>
    /// <param name="area">The sectors, in the room.</param>
    /// <exception cref="BuildRefusedException">A sector is a wall or holds a trigger already.</exception>
    public static void RequireFreeTriggerArea(Room room, RectangleInt2 area)
    {
        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                Sector sector = room.Sectors[x, z];

                if (sector.IsAnyWall)
                    throw new BuildRefusedException($"The {BuildSite.Name(room, x, z)} is a wall, where Lara never sets off a trigger. Pass open sectors.");

                if (sector.Triggers.Count > 0)
                    throw new BuildRefusedException($"The {BuildSite.Name(room, x, z)} holds a trigger already; the triggers of one sector act together. Pass sectors without triggers.");
            }
        }
    }

    /// <summary>Checks that a moveable of the wads is of a category, as the catalogs tell it (<see cref="PlaceableCategories.OfMoveable"/>).</summary>
    /// <param name="game">The game version of the level.</param>
    /// <param name="id">The slot id of the moveable.</param>
    /// <param name="role">What the moveable is meant to be, for the message.</param>
    /// <param name="expected">The categories that fit the role.</param>
    /// <exception cref="BuildRefusedException">The moveable is of another category.</exception>
    public static void RequireCategory(TRVersion.Game game, uint id, string role, params PlaceableCategory[] expected)
    {
        PlaceableCategory category = PlaceableCategories.OfMoveable(game, id);

        if (!expected.Contains(category))
        {
            string wanted = string.Join(" or ", expected.Select(static value => value.ToString()));

            throw new BuildRefusedException($"The moveable {id} is no {role}: the catalogs make it {category}, not {wanted}. placeables.list names the moveables of each category.");
        }
    }

    // A door closes the sector its rotation points to: 0 negative Z, 90 negative X, 180 positive Z, 270 positive X.
    private static float DoorRotation(Direction blocks) => blocks switch
    {
        Direction.NegativeZ => 0.0f,
        Direction.NegativeX => 90.0f,
        Direction.PositiveZ => 180.0f,
        Direction.PositiveX => 270.0f,
        _ => throw new ArgumentOutOfRangeException(nameof(blocks), blocks, "A door closes one of the four sides of its sector.")
    };

    // An object on a wall faces the way Lara faces it: 0 positive Z, 90 positive X, 180 negative Z, 270 negative X.
    private static float FixtureRotation(Direction wall) => wall switch
    {
        Direction.PositiveZ => 0.0f,
        Direction.PositiveX => 90.0f,
        Direction.NegativeZ => 180.0f,
        Direction.NegativeX => 270.0f,
        _ => throw new ArgumentOutOfRangeException(nameof(wall), wall, "An object hangs on one of the four sides of its sector.")
    };

    private static void RequireMoveableRoom(Room room)
    {
        if (room.AlternateBaseRoom is not null)
            throw new BuildRefusedException($"Room {BuildSite.SlotOf(room)} is a flip room, which takes no moveables. Place them in its base room, room {BuildSite.SlotOf(room.AlternateBaseRoom)}.");
    }

    private static void RequireOpenSector(Room room, VectorInt2 sector, string what)
    {
        bool inside = sector.X >= 1 && sector.Y >= 1 && sector.X <= room.NumXSectors - 2 && sector.Y <= room.NumZSectors - 2;

        if (!inside)
            throw new BuildRefusedException($"The sector ({sector.X}, {sector.Y}) of {what} is not inside the border walls of room {BuildSite.SlotOf(room)}.");

        if (room.Sectors[sector.X, sector.Y].IsAnyWall)
            throw new BuildRefusedException($"The {BuildSite.Name(room, sector.X, sector.Y)} of {what} is a wall.");
    }
}
