#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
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
    private static readonly FindingFormat s_floorAbove = new("Portals.FloorAbove", "One floor corner at the {0} portal to the room '{1}' stands {2:0} units above the floor of that room, so Lara slides there or cannot pass. Sectors like this at the portal: {3}.");
    private static readonly FindingFormat s_floorBelow = new("Portals.FloorBelow", "One floor corner at the {0} portal to the room '{1}' stands {2:0} units below the floor of that room, so Lara slides there or cannot pass. Sectors like this at the portal: {3}.") { Kind = "Portals.FloorAbove" };
    private static readonly FindingFormat s_unitsAbove = new("Portals.UnitsAbove", "corner {0:0} units above the other floor");
    private static readonly FindingFormat s_unitsBelow = new("Portals.UnitsBelow", "corner {0:0} units below the other floor");
    private static readonly FindingFormat s_setCorner = new("Portals.SetCorner", "Set the corner to the height that the other room has there.");
    private static readonly FindingFormat s_roomIsGone = new("Portals.RoomIsGone", "The {0} portal leads to the room '{1}', which is no longer in the level.");
    private static readonly FindingFormat s_remake = new("Portals.Remake", "Delete the portal and add it again where the two rooms meet.");
    private static readonly FindingFormat s_ownRoom = new("Portals.OwnRoom", "The {0} portal leads to its own room.");
    private static readonly FindingFormat s_delete = new("Portals.Delete", "Delete the portal.");
    private static readonly FindingFormat s_notAtWall = new("Portals.NotAtWall", "The {0} portal to the room '{1}' stands inside the room, not at its {0}, so it is no opening there. The room was resized after the portal was made.");
    private static readonly FindingFormat s_disjointed = new("Portals.Disjointed", "The {0} portal to the room '{1}' is disjointed: {2} of its {3} sectors fall outside that room, so the compiler skips them.");
    private static readonly FindingFormat s_oneSided = new("Portals.OneSided", "The {0} portal to the room '{1}' is one-sided: that room has no portal back at {2} of its {3} sectors, so the opening works from this side only.");
    private static readonly FindingFormat s_recursive = new("Portals.Recursive", "The {0} portal to the room '{1}' is recursive: at {2} of its {3} sectors it leads into a wall portal of that room straight back to this one, so the compiler cannot find a way through it.");
    private static readonly FindingFormat s_separate = new("Portals.Separate", "Delete the wall portal of one of the two rooms that overlaps the other, then add the portal again where the rooms meet.");

    /// <summary>The id of the check.</summary>
    public const string CheckId = "portals";

    /// <inheritdoc />
    public string Id => CheckId;

    /// <inheritdoc />
    public FindingText Name { get; } = new FindingFormat("Portals.Name", "Portals");

    /// <inheritdoc />
    public FindingText Description { get; } = new FindingFormat("Portals.Description",
        "Looks for portals that do not work: they lead to a room that is gone, stand away from their wall, lie outside the other room, have no way back, or have a floor corner that does not meet the floor of the other room.");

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

        FindingFormat format = torn[0].Gap > 0 ? s_floorAbove : s_floorBelow;

        findings.Add(new LevelFinding(CheckId, LevelFindingSeverity.Warning, room, torn[0].Sector,
            format.With(PlaceTexts.Side(portal.Direction), portal.AdjoiningRoom.Name, MathF.Abs(torn[0].Gap), torn.Length), s_setCorner)
            {
                Object = portal,
                Places = LevelFindingPlace.OfSectors(torn.Select(static corner => (corner.Sector, (corner.Gap > 0 ? s_unitsAbove : s_unitsBelow).With(MathF.Abs(corner.Gap)))))
            });
    }

    private static void Check(Level level, Room room, PortalInstance portal, List<LevelFinding> findings)
    {
        Room other = portal.AdjoiningRoom;
        Room self = room.AlternateBaseRoom ?? room;
        FindingText side = PlaceTexts.Side(portal.Direction);

        if (Array.IndexOf(level.Rooms, other) < 0)
        {
            findings.Add(Finding(portal, portal.Area.Start, s_roomIsGone.With(side, other.Name), s_remake));
            return;
        }

        if (other == self)
        {
            findings.Add(Finding(portal, portal.Area.Start, s_ownRoom.With(side), s_delete));
            return;
        }

        if (IsWall(portal.Direction) && !IsAtItsWall(room, portal))
        {
            findings.Add(Finding(portal, portal.Area.Start, s_notAtWall.With(side, other.Name), s_remake));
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

        if (disjointed.First is { } outside)
            findings.Add(Finding(portal, outside, s_disjointed.With(side, other.Name, disjointed.Count, count), s_remake));

        if (oneSided.First is { } noWayBack)
            findings.Add(Finding(portal, noWayBack, s_oneSided.With(side, other.Name, oneSided.Count, count), s_remake));

        if (recursive.First is { } loop)
            findings.Add(Finding(portal, loop, s_recursive.With(side, other.Name, recursive.Count, count), s_separate));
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

    private static LevelFinding Finding(PortalInstance portal, VectorInt2 sector, FindingText message, FindingText suggestion)
        => new(CheckId, LevelFindingSeverity.Error, portal.Room, sector, message, suggestion) { Object = portal };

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
