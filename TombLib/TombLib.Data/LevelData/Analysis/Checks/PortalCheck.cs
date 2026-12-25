#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Portals;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Analysis.Checks;

/// <summary>
/// Checks every portal of every room, flip rooms included: it leads to another room of the level, every sector of it meets that room, that room has the portal back at each of
/// those sectors, and a wall portal does not lead into a sector of the other room that is a wall portal back to the first one. The floors before a wall portal have no torn corner
/// (<see cref="TornFloorCorners"/>).
/// </summary>
/// <remarks>
/// <para>
/// A portal goes wrong when rooms are moved, resized, split or merged after the portal was made. The compilers report two of these cases as they meet them: a sector of a floor or
/// ceiling portal outside the other room as a disjointed portal (<c>LevelCompilerClassicTR.BuildFloorData</c>, the climb test of the floor data), and a wall portal whose sector in the
/// other room leads straight back as a recursive portal setup (<c>PathfindingGenerator.ClampRoom</c>, the box builder of the pathfinding).
/// </para>
/// <para>
/// The editor adds a portal to both rooms and to their flip rooms, and a portal always names the base room of a flip pair (<see cref="PortalInstance.AdjoiningRoom"/>), so the portal
/// back is looked for in the base room of the other side and has to name the base room of this side. One finding is given per problem of a portal, at its first sector with the problem.
/// </para>
/// </remarks>
public sealed class PortalCheck : ILevelCheck
{
    /// <summary>The id of the check.</summary>
    public const string CheckId = "portals";

    private const string RemakeSuggestion = "Delete the portal and add it again where the two rooms meet.";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public string Description
        => "Bad portals: a portal that leads to a room that is no longer in the level or to its own room, a portal whose sectors fall outside the other room (disjointed), a portal that the other room "
            + "has no portal back for (one-sided), a wall portal that leads into a wall portal of the other room straight back (recursive), and a wall portal that is not at the wall of its room. Rooms that were moved, resized, split or merged "
            + "after their portals were made leave these behind. Also a floor corner at a wall portal that was moved in one of the two rooms only, so that Lara slides there or cannot pass.";

    /// <inheritdoc />
    public IEnumerable<LevelFinding> Run(Level level)
    {
        var findings = new List<LevelFinding>();
        var space = new LevelSpace(level);

        foreach (Room room in level.ExistingRooms)
        {
            foreach (PortalInstance portal in room.Portals)
            {
                Check(level, room, portal, findings);

                if (room.AlternateBaseRoom is null)
                    CheckFloor(space, room, portal, findings);
            }
        }

        return findings;
    }

    private static void CheckFloor(LevelSpace space, Room room, PortalInstance portal, List<LevelFinding> findings)
    {
        (VectorInt2 Sector, float Gap)[] torn = [.. TornFloorCorners.At(space, portal)];

        if (torn.Length == 0)
            return;

        findings.Add(new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, torn[0].Sector,
            $"One floor corner at the {Describe(portal.Direction)} portal to room '{portal.AdjoiningRoom.Name}' stands {MathF.Abs(torn[0].Gap):0} units {(torn[0].Gap > 0 ? "above" : "below")} the floor "
                + $"of that room, so Lara slides there or cannot pass ({torn.Length} such sector{(torn.Length == 1 ? string.Empty : "s")} at this portal).",
            "Set the corner to the height that the other room has there."));
    }

    private static void Check(Level level, Room room, PortalInstance portal, List<LevelFinding> findings)
    {
        Room other = portal.AdjoiningRoom;
        Room self = room.AlternateBaseRoom ?? room;
        string what = "The " + Describe(portal.Direction) + " portal";

        if (Array.IndexOf(level.Rooms, other) < 0)
        {
            findings.Add(Finding(room, portal.Area.Start, what + " leads to the room '" + other.Name + "', which is no longer in the level.", RemakeSuggestion));
            return;
        }

        if (other == self)
        {
            findings.Add(Finding(room, portal.Area.Start, what + " leads to its own room.", "Delete the portal."));
            return;
        }

        if (IsWall(portal.Direction) && !IsAtItsWall(room, portal))
        {
            findings.Add(Finding(room, portal.Area.Start, $"{what} to room '{other.Name}' stands inside the room, not at its {Describe(portal.Direction)}, so it is no opening there. The room was resized after the portal was made.",
                RemakeSuggestion));

            return;
        }

        var disjointed = new Tally();
        var oneSided = new Tally();
        var recursive = new Tally();

        for (int z = portal.Area.Y0; z <= portal.Area.Y1; z++)
        {
            for (int x = portal.Area.X0; x <= portal.Area.X1; x++)
            {
                var sector = new VectorInt2(x, z);
                VectorInt2 opposite = PortalInstance.GetOppositePortalArea(portal.Direction, new RectangleInt2(sector)).Start + (room.SectorPos - other.SectorPos);

                if (!Contains(other, opposite))
                {
                    disjointed.Add(sector);
                    continue;
                }

                if (PortalBack(other.Sectors[opposite.X, opposite.Y], portal.Direction)?.AdjoiningRoom != self)
                    oneSided.Add(sector);

                if (IsWall(portal.Direction) && LeadsStraightBack(room, other, self, sector))
                    recursive.Add(sector);
            }
        }

        int count = (portal.Area.Width + 1) * (portal.Area.Height + 1);
        string into = " room '" + other.Name + "'";

        if (disjointed.First is { } outside)
        {
            findings.Add(Finding(room, outside, $"{what} to{into} is disjointed: {disjointed.Count} of its {count} sectors fall outside that room, so the compiler skips them.",
                RemakeSuggestion));
        }

        if (oneSided.First is { } noWayBack)
        {
            findings.Add(Finding(room, noWayBack, $"{what} to{into} is one-sided: that room has no portal back at {oneSided.Count} of its {count} sectors, so the opening works from this side only.",
                RemakeSuggestion));
        }

        if (recursive.First is { } loop)
        {
            findings.Add(Finding(room, loop, $"{what} to{into} is recursive: at {recursive.Count} of its {count} sectors it leads into a wall portal of that room straight back to this one, "
                + "so the pathfinding of the compiler cannot pass it.", "Delete the wall portal of one of the two rooms that overlaps the other, then add the portal again where the rooms meet."));
        }
    }

    // The editor reads the sector of a wall portal in the other room at the same place in the world (Room.GetSectorTryThroughPortal): that sector is inside the other room and is not a
    // wall portal back, or the path of the compiler goes round in a loop.
    private static bool LeadsStraightBack(Room room, Room other, Room self, VectorInt2 sector)
    {
        VectorInt2 same = sector + (room.SectorPos - other.SectorPos);

        return Contains(other, same) && other.Sectors[same.X, same.Y].WallPortal?.AdjoiningRoom == self;
    }

    private static PortalInstance? PortalBack(Sector sector, PortalDirection direction) => direction switch
    {
        PortalDirection.Floor => sector.CeilingPortal,
        PortalDirection.Ceiling => sector.FloorPortal,
        _ => sector.WallPortal
    };

    private static bool IsWall(PortalDirection direction)
        => direction is not (PortalDirection.Floor or PortalDirection.Ceiling);

    private static bool IsAtItsWall(Room room, PortalInstance portal) => portal.Direction switch
    {
        PortalDirection.WallPositiveX => portal.Area.X0 == room.NumXSectors - 1 && portal.Area.X1 == room.NumXSectors - 1,
        PortalDirection.WallNegativeX => portal.Area.X0 == 0 && portal.Area.X1 == 0,
        PortalDirection.WallPositiveZ => portal.Area.Y0 == room.NumZSectors - 1 && portal.Area.Y1 == room.NumZSectors - 1,
        _ => portal.Area.Y0 == 0 && portal.Area.Y1 == 0
    };

    private static bool Contains(Room room, VectorInt2 sector)
        => sector.X >= 0 && sector.Y >= 0 && sector.X < room.NumXSectors && sector.Y < room.NumZSectors;

    private static string Describe(PortalDirection direction) => direction switch
    {
        PortalDirection.Floor => "floor",
        PortalDirection.Ceiling => "ceiling",
        PortalDirection.WallPositiveZ => "north wall",
        PortalDirection.WallNegativeZ => "south wall",
        PortalDirection.WallPositiveX => "east wall",
        _ => "west wall"
    };

    private static LevelFinding Finding(Room room, VectorInt2 sector, string message, string suggestion)
        => new(CheckId, LevelFindingSeverity.Error, room, sector, message, suggestion);

    // The sectors of a portal that have one problem: how many, and the first of them.
    private sealed class Tally
    {
        public int Count { get; private set; }

        public VectorInt2? First { get; private set; }

        public void Add(VectorInt2 sector)
        {
            Count++;
            First ??= sector;
        }
    }
}
