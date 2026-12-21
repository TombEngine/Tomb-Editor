#nullable enable

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// The plane of one sector, or one triangle of a sector, of a floor or ceiling portal: its height at a grid corner is
/// <c>Height + x * SlopeX + z * SlopeZ</c>, with <c>x</c> and <c>z</c> in sectors of the room and the heights in the unit of the corner heights it is
/// made from. The compilers cover the sectors of one plane with one portal quad. Planes are equal when all three values are, so sectors with the same
/// tilt at another height get a quad of their own.
/// </summary>
internal readonly record struct PortalPlane
{
    /// <summary>Creates the plane with a slope that passes through a grid corner at a height.</summary>
    /// <param name="anchorX">The grid corner on X, in sectors of the room.</param>
    /// <param name="anchorY">The height of the plane at the grid corner.</param>
    /// <param name="anchorZ">The grid corner on Z, in sectors of the room.</param>
    /// <param name="slopeX">The rise of the plane per sector toward positive X.</param>
    /// <param name="slopeZ">The rise of the plane per sector toward positive Z.</param>
    public PortalPlane(int anchorX, int anchorY, int anchorZ, int slopeX, int slopeZ)
    {
        SlopeX = slopeX;
        SlopeZ = slopeZ;
        Height = anchorY - anchorX * slopeX - anchorZ * slopeZ;
    }

    /// <summary>Gets the rise of the plane per sector toward positive X.</summary>
    public int SlopeX { get; }

    /// <summary>Gets the rise of the plane per sector toward positive Z.</summary>
    public int SlopeZ { get; }

    /// <summary>Gets the height of the plane at the grid corner 0, 0 of the room.</summary>
    public int Height { get; }

    /// <summary>Gets the height of the plane at a grid corner, in sectors of the room.</summary>
    public int EvaluateHeight(int x, int z)
        => Height + x * SlopeX + z * SlopeZ;

    /// <summary>Gets whether another plane has the same slopes, at any height.</summary>
    public bool HasSameTilt(PortalPlane other)
        => SlopeX == other.SlopeX && SlopeZ == other.SlopeZ;
}
