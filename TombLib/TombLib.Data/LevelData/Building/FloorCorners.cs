#nullable enable

using System;

namespace TombLib.LevelData.Building;

/// <summary>The heights of the four corners of the floor of a sector, in world units relative to its room (256 per click), Y up.</summary>
/// <param name="XnZp">The corner of the lower X and the higher Z.</param>
/// <param name="XpZp">The corner of the higher X and the higher Z.</param>
/// <param name="XpZn">The corner of the higher X and the lower Z.</param>
/// <param name="XnZn">The corner of the lower X and the lower Z.</param>
public readonly record struct FloorCorners(int XnZp, int XpZp, int XpZn, int XnZn)
{
    /// <summary>Gets a flat floor at one height.</summary>
    /// <param name="height">The height of every corner.</param>
    /// <returns>The corners.</returns>
    public static FloorCorners Flat(int height)
        => new(height, height, height, height);

    /// <summary>Gets the lowest corner.</summary>
    public int Min
        => Math.Min(Math.Min(XnZp, XpZp), Math.Min(XpZn, XnZn));

    /// <summary>Gets the highest corner.</summary>
    public int Max
        => Math.Max(Math.Max(XnZp, XpZp), Math.Max(XpZn, XnZn));
}
