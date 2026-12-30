using System.Numerics;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;

namespace TombEditor.Pathfinding;

/// <summary>
/// Gives the two triangles of a floor as pieces that can be cut. Their corners are in the space of the sector: X and Z from 0 to the size of a sector, and the height that the room has them at.
/// </summary>
internal static class FloorTriangles
{
    /// <summary>Gets the corners that name the triangles of a floor: each triangle has one corner beside the diagonal.</summary>
    /// <param name="surface">The floor.</param>
    /// <returns>The corner of each triangle.</returns>
    public static (SectorEdge First, SectorEdge Second) CornersOf(SectorSurface surface)
        => surface.SplitDirectionIsXEqualsZWithDiagonalSplit ? (SectorEdge.XnZp, SectorEdge.XpZn) : (SectorEdge.XnZn, SectorEdge.XpZp);

    /// <summary>Gets the triangle of a floor that has a corner alone, with the two corners on the diagonal.</summary>
    /// <param name="surface">The floor.</param>
    /// <param name="corner">The corner, one of <see cref="CornersOf"/>.</param>
    /// <returns>The triangle.</returns>
    public static FloorPolygon At(SectorSurface surface, SectorEdge corner)
    {
        bool isStep = surface.DiagonalSplit != DiagonalSplit.None && corner == surface.DiagonalSplit.GetApex();
        SurfaceHalf half = isStep ? SurfaceHalf.Step : SurfaceHalf.Main;
        (SectorEdge first, SectorEdge second) = surface.SplitDirectionIsXEqualsZWithDiagonalSplit ? (SectorEdge.XnZn, SectorEdge.XpZp) : (SectorEdge.XnZp, SectorEdge.XpZn);

        return new FloorPolygon([PointAt(corner), PointAt(first), PointAt(second)]);

        Vector3 PointAt(SectorEdge edge)
        {
            float x = edge is SectorEdge.XpZn or SectorEdge.XpZp ? Level.SectorSizeUnit : 0.0f;
            float z = edge is SectorEdge.XnZp or SectorEdge.XpZp ? Level.SectorSizeUnit : 0.0f;
            return new Vector3(x, surface.GetHeight(edge, half), z);
        }
    }
}
