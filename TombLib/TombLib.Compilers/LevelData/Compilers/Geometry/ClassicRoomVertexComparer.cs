#nullable enable

using System.Collections.Generic;
using TombLib.LevelData.Compilers.Util;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// Decides which room geometry vertices the classic compiler writes as one vertex: those equal in every field of
/// <see cref="tr_room_vertex"/>, including the TR5 color, the normal and the portal flag that the struct's own
/// equality leaves out. The hash code is the same on every run.
/// </summary>
public sealed class ClassicRoomVertexComparer : IEqualityComparer<tr_room_vertex>
{
    /// <summary>The comparer instance.</summary>
    public static ClassicRoomVertexComparer Instance { get; } = new();

    private ClassicRoomVertexComparer() { }

    public bool Equals(tr_room_vertex x, tr_room_vertex y)
    {
        return x.Position.X == y.Position.X &&
               x.Position.Y == y.Position.Y &&
               x.Position.Z == y.Position.Z &&
               x.Lighting1 == y.Lighting1 &&
               x.Attributes == y.Attributes &&
               x.Lighting2 == y.Lighting2 &&
               x.Color == y.Color &&
               x.Normal.Equals(y.Normal) &&
               x.IsOnPortal == y.IsOnPortal;
    }

    public int GetHashCode(tr_room_vertex obj)
    {
        int hash = StableHash.Start;
        hash = StableHash.Add(hash, obj.Position.X);
        hash = StableHash.Add(hash, obj.Position.Y);
        hash = StableHash.Add(hash, obj.Position.Z);
        hash = StableHash.Add(hash, obj.Lighting1);
        hash = StableHash.Add(hash, obj.Lighting2);
        return StableHash.Add(hash, unchecked((int)obj.Color));
    }
}
