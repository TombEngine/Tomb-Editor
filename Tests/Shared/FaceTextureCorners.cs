using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;

namespace TestSupport;

/// <summary>Reads which point of its texture a floor or a ceiling shows at each corner of the sector, from the built geometry.</summary>
internal static class FaceTextureCorners
{
    /// <summary>Gets the texture coordinate at each corner that a face reaches.</summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="position">The sector.</param>
    /// <param name="face">The face of the floor or the ceiling.</param>
    /// <returns>The coordinates by corner: three of them for a triangle, four for a square, none for a face that is not drawn.</returns>
    public static Dictionary<SectorEdge, Vector2> Of(Room room, VectorInt2 position, SectorFace face)
    {
        var corners = new Dictionary<SectorEdge, Vector2>();

        if (!room.Drawn.TryGet(new FaceId(position.X, position.Y, face), out RoomFace drawn))
            return corners;

        for (int i = drawn.FirstVertex; i < drawn.FirstVertex + drawn.VertexCount; i++)
            corners[CornerOf(room.Drawn.Positions[i], position)] = room.Drawn.TextureCoordinates[i];

        return corners;
    }

    private static SectorEdge CornerOf(Vector3 vertex, VectorInt2 position)
    {
        bool isHighX = vertex.X > (position.X + 0.5f) * Level.SectorSizeUnit;
        bool isHighZ = vertex.Z > (position.Y + 0.5f) * Level.SectorSizeUnit;

        return (isHighX, isHighZ) switch
        {
            (false, true) => SectorEdge.XnZp,
            (true, true) => SectorEdge.XpZp,
            (true, false) => SectorEdge.XpZn,
            _ => SectorEdge.XnZn
        };
    }
}
