#nullable enable

namespace TombLib.LevelData.SectorEnums;

/// <summary>
/// One of the two triangles of a floor or ceiling surface that a diagonal split divides.
/// </summary>
public enum SurfaceHalf : byte
{
    /// <summary>
    /// The triangle of the corner the split is named after (<see cref="SectorStructs.SectorSurface.DiagonalSplit"/>). It has three of the four stored
    /// corners; on a diagonal wall it is the wall.
    /// </summary>
    Main,

    /// <summary>
    /// The triangle of the opposite corner, the apex: the step of a diagonal step, or the floor or ceiling beside a diagonal wall. It exists only while
    /// the surface has a diagonal split.
    /// </summary>
    Step
}
