#nullable enable

using System.Collections.Generic;
using System.Linq;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombLib.LevelData.SectorEditing;

/// <summary>A floor or a ceiling of a sector.</summary>
/// <param name="Room">The room.</param>
/// <param name="X">The x of the sector in the room.</param>
/// <param name="Z">The z of the sector in the room.</param>
/// <param name="IsCeiling">Whether it is the ceiling.</param>
public readonly record struct SurfacePlace(Room Room, int X, int Z, bool IsCeiling);

/// <summary>
/// Remembers which floors and ceilings of rooms are square, so that an edit can be asked afterwards where it made triangles: the surfaces that were square before it and are not after it. What was
/// a triangle before does not count, whatever the edit did to it.
/// </summary>
/// <remarks>
/// A surface is square when all of it lies in one plane, also when a split divides it for its textures. A sector that is a wall as a whole shows neither floor nor ceiling, so both count as
/// square; a diagonal wall is a triangle. The surface that the game collides with counts too: a ghost block that tilts one corner or has a diagonal makes a triangle that nobody sees. A sector that was not there before, in a new room or in the part that a room grew by, counts as square before.
/// </remarks>
public sealed class SquareSurfaces
{
    private readonly Dictionary<Room, HashSet<(VectorInt2 Position, bool IsCeiling)>> _trianglesBefore;

    /// <summary>Remembers the surfaces of rooms as they are now.</summary>
    /// <param name="rooms">The rooms that the edit can change.</param>
    public SquareSurfaces(IEnumerable<Room> rooms)
        => _trianglesBefore = rooms.Distinct().ToDictionary(static room => room, static room => Triangles(room).ToHashSet());

    /// <summary>Tells whether the floor or the ceiling of a sector is square.</summary>
    /// <param name="sector">The sector.</param>
    /// <param name="isCeiling">Whether to look at the ceiling.</param>
    /// <returns><see langword="true"/> for a surface that is square as it is drawn and in the collision, and for a wall that fills the sector.</returns>
    public static bool IsSquare(Sector sector, bool isCeiling)
        => sector.IsFullWall || (!sector.HasCollisionWall && IsPlane(isCeiling ? sector.Ceiling : sector.Floor) && (!sector.HasGhostBlock || IsPlane(sector.GetCollisionSurface(!isCeiling))));

    /// <summary>Finds the surfaces of a room that were square and are not any more.</summary>
    /// <param name="room">The room: one that was remembered, or a new one.</param>
    /// <param name="offset">How far the sectors of the room moved since, which they do when a room grows west or south.</param>
    /// <returns>The surfaces, by column and row.</returns>
    public IEnumerable<SurfacePlace> FindNewTriangles(Room room, VectorInt2 offset = default)
    {
        HashSet<(VectorInt2 Position, bool IsCeiling)>? before = _trianglesBefore.GetValueOrDefault(room);

        foreach ((VectorInt2 position, bool isCeiling) in Triangles(room))
        {
            if (before is null || !before.Contains((position - offset, isCeiling)))
                yield return new SurfacePlace(room, position.X, position.Y, isCeiling);
        }
    }

    /// <summary>Finds the surfaces of all remembered rooms that were square and are not any more.</summary>
    /// <returns>The surfaces, room by room.</returns>
    public IEnumerable<SurfacePlace> FindNewTriangles()
        => _trianglesBefore.Keys.SelectMany(room => FindNewTriangles(room));

    private static IEnumerable<(VectorInt2 Position, bool IsCeiling)> Triangles(Room room)
    {
        for (int x = 0; x < room.NumXSectors; x++)
        {
            for (int z = 0; z < room.NumZSectors; z++)
            {
                foreach (bool isCeiling in new[] { false, true })
                {
                    if (!IsSquare(room.Sectors[x, z], isCeiling))
                        yield return (new VectorInt2(x, z), isCeiling);
                }
            }
        }
    }

    // The main half is a plane with the corner opposite to it when the four corners are, and the step half meets it when both have the same heights along the diagonal.
    private static bool IsPlane(SectorSurface surface)
    {
        if (!SectorSurface.IsQuad2(surface.XnZp, surface.XpZp, surface.XpZn, surface.XnZn))
            return false;

        if (surface.DiagonalSplit == DiagonalSplit.None)
            return true;

        (SectorEdge lowXEnd, SectorEdge highXEnd) = surface.DiagonalSplit.GetDiagonalCorners();

        return surface.GetStepDiagonal() == (surface.GetHeight(lowXEnd), surface.GetHeight(highXEnd));
    }
}
