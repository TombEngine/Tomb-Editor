#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.Analysis.Spatial;
using TombLib.LevelData.SectorEnums;

namespace TombLib.LevelData.Analysis.Playability;

/// <summary>
/// Finds the ropes, poles and monkey swings that Lara gets to. The check follows none of them, so what lies behind may be reached in the game all the same.
/// </summary>
internal static class UnfollowedWays
{
    // Lara jumps to a rope or a pole that hangs over a gap, from the edge of the gap.
    private const int JumpDistance = 2;

    /// <summary>Lists the ways that start where Lara gets to, one for each rope, each pole and each connected monkey swing.</summary>
    /// <param name="space">The space of the level.</param>
    /// <param name="reached">The places that Lara reaches.</param>
    /// <param name="links">The ways that the caller vouches for; a rope, a pole or a monkey swing where one of them starts is not listed.</param>
    /// <returns>The ways, in the order of the rooms.</returns>
    public static IEnumerable<UnfollowedWay> Of(LevelSpace space, IReadOnlyCollection<RoomCell> reached, IReadOnlyList<PlayLink> links)
    {
        ILookup<VectorInt2, RoomCell> reachedAt = reached.ToLookup(static place => place.WorldSector);
        ILookup<VectorInt2, RoomCell> linkedAt = links.Select(static link => link.From).ToLookup(static place => place.WorldSector);

        return space.Rooms.SelectMany(room => Hanging(room, reachedAt, linkedAt)).Concat(MonkeySwings(space, reached, linkedAt));
    }

    private static IEnumerable<UnfollowedWay> Hanging(Room room, ILookup<VectorInt2, RoomCell> reachedAt, ILookup<VectorInt2, RoomCell> linkedAt)
    {
        foreach (MoveableInstance moveable in room.Objects.OfType<MoveableInstance>())
        {
            VectorInt2 sector = moveable.SectorPosition;

            if (room.CoordinateInvalid(sector) || KindOf(PlayRoles.SlotName(room.Level.Settings.GameVersion, moveable.WadObjectId.TypeId)) is not { } kind)
                continue;

            var place = new RoomCell(room, sector.X, sector.Y);
            HashSet<Room> near = [room, .. room.Portals.Select(static portal => portal.AdjoiningRoom)];

            if (IsNear(reachedAt) && !IsNear(linkedAt))
                yield return new UnfollowedWay(kind, place, 1);

            bool IsNear(ILookup<VectorInt2, RoomCell> places)
            {
                for (int x = -JumpDistance; x <= JumpDistance; x++)
                {
                    for (int z = -JumpDistance; z <= JumpDistance; z++)
                    {
                        if (places[place.WorldSector + new VectorInt2(x, z)].Any(other => near.Contains(other.Room)))
                            return true;
                    }
                }

                return false;
            }
        }
    }

    private static IEnumerable<UnfollowedWay> MonkeySwings(LevelSpace space, IReadOnlyCollection<RoomCell> reached, ILookup<VectorInt2, RoomCell> linkedAt)
    {
        if (!space.Level.Settings.Engine.Sectors.HasMonkeySwing)
            yield break;

        HashSet<RoomCell> open = [.. space.Rooms.SelectMany(MonkeySectorsOf)];
        var under = new HashSet<RoomCell>(reached.SelectMany(space.Stack));

        while (open.Count > 0)
        {
            var swing = new List<RoomCell> { open.First() };
            open.Remove(swing[0]);

            for (int i = 0; i < swing.Count; i++)
            {
                foreach (Direction direction in LevelSpace.AxisDirections)
                {
                    if (space.Step(swing[i], direction) is { } next && open.Remove(next))
                        swing.Add(next);
                }
            }

            RoomCell[] entries = [.. swing.Where(under.Contains)];

            // Under a swing whose every sector she reaches she walks as well.
            if (entries.Length > 0 && entries.Length < swing.Count && !swing.Any(cell => linkedAt.Contains(cell.WorldSector)))
                yield return new UnfollowedWay(UnfollowedWayKind.MonkeySwing, entries[0], swing.Count);
        }
    }

    private static IEnumerable<RoomCell> MonkeySectorsOf(Room room)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                if (room.Sectors[x, z] is { IsFullWall: false, WallPortal: null } sector && sector.Flags.HasFlag(SectorFlags.Monkey))
                    yield return new RoomCell(room, x, z);
            }
        }
    }

    private static UnfollowedWayKind? KindOf(string slotName) => slotName switch
    {
        "ROPE" or "FIREROPE" => UnfollowedWayKind.Rope,
        "POLEROPE" => UnfollowedWayKind.Pole,
        "TIGHT_ROPE" => UnfollowedWayKind.TightRope,
        _ => null
    };
}
