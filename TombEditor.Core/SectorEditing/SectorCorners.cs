using System;
using TombLib.LevelData.SectorEnums;

namespace TombEditor.SectorEditing;

/// <summary>A set of the four corners of a sector, one flag per <see cref="SectorEdge"/>.</summary>
[Flags]
public enum SectorCorners : byte
{
    None = 0,
    XnZp = 1 << (int)SectorEdge.XnZp,
    XpZp = 1 << (int)SectorEdge.XpZp,
    XpZn = 1 << (int)SectorEdge.XpZn,
    XnZn = 1 << (int)SectorEdge.XnZn,
    All = XnZp | XpZp | XpZn | XnZn
}

/// <summary>Builds a set of corners.</summary>
public static class SectorCornersExtensions
{
    /// <summary>Gets the set that holds only one corner.</summary>
    /// <param name="corner">The corner.</param>
    /// <returns>The set.</returns>
    public static SectorCorners ToCorners(this SectorEdge corner)
        => (SectorCorners)(1 << (int)corner);
}
