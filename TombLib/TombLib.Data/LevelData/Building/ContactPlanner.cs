#nullable enable

using System;
using System.Collections.Generic;
using TombLib.LevelData.Analysis.Spatial;

namespace TombLib.LevelData.Building;

/// <summary>
/// Plans the portal between two rooms that touch: rooms side by side whose border walls overlap (the editor joins such rooms with a wall portal on the border
/// of each), or rooms one over the other whose open sectors share world sectors (a floor portal in the upper room and a ceiling portal in the lower one).
/// </summary>
public static class ContactPlanner
{
    /// <summary>Plans the portal.</summary>
    /// <param name="from">The first room; not a flip room.</param>
    /// <param name="to">The second room; not a flip room.</param>
    /// <param name="limit">The sectors of the first room that the portal may take, or <see langword="null"/> for all the sectors where the rooms touch.</param>
    /// <param name="profile">The movement limits of Lara, which the notes judge the opening by.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="BuildRefusedException">The rooms do not touch, the limit leaves nothing of where they touch, or a sector there has a portal already.</exception>
    public static ContactPlan Plan(Room from, Room to, RectangleInt2? limit, MovementProfile profile)
    {
        int fromSlot = BuildSite.SlotOf(from);
        int toSlot = BuildSite.SlotOf(to);

        return Wall(from, to, limit, profile)
            ?? Vertical(from, to, limit, profile)
            ?? throw new BuildRefusedException(
                $"Rooms {fromSlot} and {toSlot} do not touch: side by side their border walls must overlap (two sectors deep, as rooms.create-adjoining makes them), or one over the other their open sectors must share world sectors with the floor of the upper room at the ceiling of the lower one. A corridor joins rooms with a gap between them (build.corridor).");
    }

    // A wall portal: the border of the first room lies over the last open row of the second, and the other way round.
    private static ContactPlan? Wall(Room from, Room to, RectangleInt2? limit, MovementProfile profile)
    {
        PortalDirection? direction = null;

        if (to.Position.X == from.Position.X + from.NumXSectors - 2)
            direction = PortalDirection.WallPositiveX;
        else if (from.Position.X == to.Position.X + to.NumXSectors - 2)
            direction = PortalDirection.WallNegativeX;
        else if (to.Position.Z == from.Position.Z + from.NumZSectors - 2)
            direction = PortalDirection.WallPositiveZ;
        else if (from.Position.Z == to.Position.Z + to.NumZSectors - 2)
            direction = PortalDirection.WallNegativeZ;

        if (direction is not { } wall)
            return null;

        bool alongX = wall is PortalDirection.WallPositiveX or PortalDirection.WallNegativeX;
        RectangleInt2 shared = BuildSite.WorldInterior(from).Intersect(BuildSite.WorldInterior(to));

        // The rows across the portal where both rooms are open; empty when the rooms only meet at a corner.
        int lo = alongX ? shared.Y0 : shared.X0;
        int hi = alongX ? shared.Y1 : shared.X1;

        if (hi < lo)
            return null;

        int border = wall switch
        {
            PortalDirection.WallPositiveX => from.NumXSectors - 1,
            PortalDirection.WallPositiveZ => from.NumZSectors - 1,
            _ => 0
        };

        RectangleInt2 area = alongX
            ? new RectangleInt2(border, lo - from.Position.Z, border, hi - from.Position.Z)
            : new RectangleInt2(lo - from.Position.X, border, hi - from.Position.X, border);

        area = Limit(from, area, limit);

        RectangleInt2 opposite = area + (from.SectorPos - to.SectorPos) + Inward(wall);

        RequireNoPortal(from, area, static sector => sector.WallPortal);
        RequireNoPortal(to, opposite, static sector => sector.WallPortal);

        // The opening of each row: between the open sector of each room on either side of the shared border walls.
        int lowest = int.MaxValue;
        int highest = int.MinValue;
        VectorInt2 inward = Inward(wall);

        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                // The open sector of the second room next to its border lies under the border of the first room.
                Sector near = from.Sectors[x + inward.X, z + inward.Y];
                Sector far = to.Sectors[x + from.Position.X - to.Position.X, z + from.Position.Z - to.Position.Z];
                int opening = near.IsAnyWall || far.IsAnyWall
                    ? 0
                    : Math.Min(from.Position.Y + CeilingOf(near), to.Position.Y + CeilingOf(far)) - Math.Max(from.Position.Y + near.Floor.Max, to.Position.Y + far.Floor.Max);

                lowest = Math.Min(lowest, Math.Max(opening, 0));
                highest = Math.Max(highest, Math.Max(opening, 0));
            }
        }

        var notes = new List<string>();

        if (highest < profile.LeastHeight)
            notes.Add($"The opening is at most {highest} units high, less than the {profile.LeastHeight} that Lara needs: the portal joins the rooms for sight, not for Lara.");
        else if (lowest < profile.Headroom)
            notes.Add($"The opening is from {lowest} to {highest} units high; where it is less than {profile.Headroom}, Lara cannot walk through upright.");

        return new ContactPlan(wall, area, opposite, lowest, highest, notes);
    }

    // A floor or ceiling portal: the open sectors of the rooms share world sectors, and the floor of the upper room meets the ceiling of the lower one.
    private static ContactPlan? Vertical(Room from, Room to, RectangleInt2? limit, MovementProfile profile)
    {
        RectangleInt2 shared = BuildSite.WorldInterior(from).Intersect(BuildSite.WorldInterior(to));

        if (shared.X1 < shared.X0 || shared.Y1 < shared.Y0)
            return null;

        RectangleInt2 area = Limit(from, shared - from.SectorPos, limit);
        RectangleInt2 opposite = area + (from.SectorPos - to.SectorPos);
        (int fromFloor, int fromCeiling) = Extent(from, area);
        (int toFloor, int toCeiling) = Extent(to, opposite);

        if (fromFloor > toCeiling || fromCeiling < toFloor)
            return null;

        // The editor decides the same way: the first room is above when its floor is nearer to the ceiling of the second than its ceiling to the floor of the second.
        bool fromAbove = Math.Abs(toCeiling - fromFloor) < Math.Abs(toFloor - fromCeiling);
        PortalDirection direction = fromAbove ? PortalDirection.Floor : PortalDirection.Ceiling;
        (Room upper, RectangleInt2 upperArea, Room lower, RectangleInt2 lowerArea) = fromAbove ? (from, area, to, opposite) : (to, opposite, from, area);

        RequireNoPortal(upper, upperArea, static sector => sector.FloorPortal);
        RequireNoPortal(lower, lowerArea, static sector => sector.CeilingPortal);
        RequireSomeOpen(from, area);
        RequireSomeOpen(to, opposite);

        int lowest = int.MaxValue;
        int highest = int.MinValue;

        for (int x = upperArea.X0; x <= upperArea.X1; x++)
        {
            for (int z = upperArea.Y0; z <= upperArea.Y1; z++)
            {
                Sector top = upper.Sectors[x, z];
                Sector bottom = lower.Sectors[x + upper.Position.X - lower.Position.X, z + upper.Position.Z - lower.Position.Z];

                if (top.IsAnyWall || bottom.IsAnyWall)
                    continue;

                int gap = Math.Abs(upper.Position.Y + top.Floor.Min - (lower.Position.Y + bottom.Ceiling.Max));

                lowest = Math.Min(lowest, gap);
                highest = Math.Max(highest, gap);
            }
        }

        if (lowest > highest)
            (lowest, highest) = (0, 0);

        var notes = new List<string>();

        if (highest > 0)
            notes.Add($"The floor of the upper room does not meet the ceiling of the lower one everywhere (gaps up to {highest} units): the portal shows the gap as open space. Flatten them to one height for a clean portal.");

        if (lower.Properties.Type == RoomType.Water && upper.Properties.Type != RoomType.Water)
            notes.Add("The lower room is water, so the portal is a water surface that Lara swims up to and dives through.");

        return new ContactPlan(direction, area, opposite, lowest, highest, notes);
    }

    private static RectangleInt2 Limit(Room from, RectangleInt2 area, RectangleInt2? limit)
    {
        if (limit is not { } wanted)
            return area;

        if (!wanted.Intersects(area))
        {
            throw new BuildRefusedException(
                $"The area ({wanted.X0}, {wanted.Y0})-({wanted.X1}, {wanted.Y1}) leaves nothing of where the rooms touch, ({area.X0}, {area.Y0})-({area.X1}, {area.Y1}) in room {BuildSite.SlotOf(from)}.");
        }

        return area.Intersect(wanted);
    }

    // The step from the border of the first room toward its own open sectors, for a wall portal of the first room.
    private static VectorInt2 Inward(PortalDirection wall) => wall switch
    {
        PortalDirection.WallPositiveX => new VectorInt2(-1, 0),
        PortalDirection.WallNegativeX => new VectorInt2(1, 0),
        PortalDirection.WallPositiveZ => new VectorInt2(0, -1),
        _ => new VectorInt2(0, 1)
    };

    private static int CeilingOf(Sector sector)
        => sector.CeilingPortal is null ? sector.Ceiling.Min : int.MaxValue / 2;

    // The lowest floor corner and the highest ceiling corner of the open sectors of an area, in world heights.
    private static (int Floor, int Ceiling) Extent(Room room, RectangleInt2 area)
    {
        int floor = int.MaxValue;
        int ceiling = int.MinValue;

        foreach (Sector sector in BuildSite.OpenSectors(room, area))
        {
            floor = Math.Min(floor, sector.Floor.Min);
            ceiling = Math.Max(ceiling, sector.Ceiling.Max);
        }

        return floor == int.MaxValue ? (int.MaxValue, int.MinValue) : (room.Position.Y + floor, room.Position.Y + ceiling);
    }

    private static void RequireNoPortal(Room room, RectangleInt2 area, Func<Sector, PortalInstance?> portalOf)
    {
        for (int x = area.X0; x <= area.X1; x++)
        {
            for (int z = area.Y0; z <= area.Y1; z++)
            {
                if (portalOf(room.Sectors[x, z]) is not null)
                    throw new BuildRefusedException($"The {BuildSite.Name(room, x, z)} has a portal there already. Pass an area that leaves it out.");
            }
        }
    }

    private static void RequireSomeOpen(Room room, RectangleInt2 area)
    {
        foreach (Sector _ in BuildSite.OpenSectors(room, area))
            return;

        throw new BuildRefusedException($"Every sector of room {BuildSite.SlotOf(room)} where the rooms touch is a wall, so a portal there would join nothing.");
    }
}
