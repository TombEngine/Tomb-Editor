#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.TombEngine;
using TombLib.LevelData.Compilers.Util;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Decides which room geometry vertices the TombEngine compiler writes as one vertex: those with the same position and
/// the same color. The polygons that share a vertex also share its averaged normal, so the corner index of the vertex
/// in its polygon is not part of the comparison. The hash code is the same on every run.
/// </summary>
public sealed class TombEngineRoomVertexComparer : IEqualityComparer<TombEngineVertex>
{
    /// <summary>The comparer instance.</summary>
    public static TombEngineRoomVertexComparer Instance { get; } = new();

    private TombEngineRoomVertexComparer() { }

    public bool Equals(TombEngineVertex? x, TombEngineVertex? y)
    {
        if (ReferenceEquals(x, y))
            return true;

        if (x is null || y is null)
            return false;

        return x.Position.Equals(y.Position) && x.Color.Equals(y.Color);
    }

    public int GetHashCode(TombEngineVertex obj)
        => StableHash.Add(StableHash.Add(StableHash.Start, obj.Position), obj.Color);
}
