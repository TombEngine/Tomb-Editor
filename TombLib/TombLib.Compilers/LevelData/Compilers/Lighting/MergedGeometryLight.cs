#nullable enable

using System.Numerics;
using TombLib.LevelData.Lighting;

namespace TombLib.LevelData.Compilers.Lighting;

/// <summary>The light that the lights of a room give a vertex of a static mesh merged into the room or of imported geometry.</summary>
internal static class MergedGeometryLight
{
    /// <summary>
    /// Adds to the ambient color the light of every light of the room that lights such geometry (lights for imported geometry, or static lights for
    /// merged static meshes), for a vertex inside the room's sector grid. The sum is not below zero; each compiler scales it to its color range.
    /// </summary>
    /// <param name="room">The room.</param>
    /// <param name="position">The position of the vertex in the room, in world units with Y up.</param>
    /// <param name="normal">The normal of the vertex.</param>
    /// <param name="forImportedGeometry">Whether the vertex is of imported geometry rather than of a merged static mesh.</param>
    /// <param name="ambientColor">The light the vertex has without the lights of the room.</param>
    public static Vector3 Sum(Room room, Vector3 position, Vector3 normal, bool forImportedGeometry, Vector3 ambientColor)
    {
        Vector3 output = ambientColor;

        if (position.X >= 0 && position.Z >= 0 &&
            position.X < room.NumXSectors * Level.SectorSizeUnit && position.Z < room.NumZSectors * Level.SectorSizeUnit)
        {
            foreach (var obj in room.Objects)
            {
                if (obj is not LightInstance light)
                    continue;

                if ((!light.IsUsedForImportedGeometry && forImportedGeometry) || (!light.IsStaticallyUsed && !forImportedGeometry))
                    continue;

                output += VertexLighting.CalculateLightForVertex(room, light, position, normal, false, false);
            }
        }

        return Vector3.Max(output, Vector3.Zero);
    }
}
