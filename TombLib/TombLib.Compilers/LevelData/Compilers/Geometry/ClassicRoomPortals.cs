#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>The portals of a room as the classic compiler writes them.</summary>
internal static class ClassicRoomPortals
{
    private static readonly PortalBuilder s_builder = new(ClassicPortalRules.Instance);

    /// <summary>Gets the compiled portals of a room, in the order of the level file, each with the editor portal that it stands for.</summary>
    /// <param name="room">The room.</param>
    public static IEnumerable<(PortalInstance Instance, tr_vertex[] Vertices, tr_vertex Normal)> Of(Room room)
    {
        foreach (PortalInstance portal in PortalBuilder.PortalsInSectorOrder(room))
        {
            foreach (PortalQuad quad in s_builder.Quads(room, portal))
                yield return (portal, [.. quad.Vertices.Select(ToVertex)], ToVertex(quad.Normal));
        }
    }

    private static tr_vertex ToVertex(VectorInt3 point)
        => new((short)point.X, (short)point.Y, (short)point.Z);
}
