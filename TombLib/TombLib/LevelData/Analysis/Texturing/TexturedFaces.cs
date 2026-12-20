#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Reads the textured faces of rooms from their geometry, the faces that the editor draws and the compiler writes.
/// </summary>
public static class TexturedFaces
{
    private static readonly int[] s_quad = [3, 2, 0, 1];
    private static readonly int[] s_triangle = [0, 1, 2];
    private static readonly int[] s_ceilingQuad = [5, 0, 2, 1];
    private static readonly int[] s_ceilingTriangle = [2, 1, 0];

    /// <summary>
    /// Gets the faces of a room that show a loaded texture: invisible and untextured faces, and faces whose texture file is not loaded, are left out.
    /// </summary>
    /// <param name="room">The room, with its geometry built.</param>
    /// <param name="area">The sectors whose faces to take, in the coordinates of the room, or <see langword="null"/> for every sector.</param>
    /// <returns>The faces, in the order of the geometry of the room.</returns>
    public static IReadOnlyList<TexturedFace> Of(Room room, RectangleInt2? area = null)
    {
        RoomGeometry geometry = room.RoomGeometry;
        var origin = (Vector3)room.WorldPos;
        var faces = new List<TexturedFace>();

        foreach ((SectorFaceIdentity identity, VertexRange range) in geometry.VertexRangeLookup)
        {
            if (area is { } sectors && !sectors.Contains(identity.Position))
                continue;

            TextureArea texture = room.Sectors[identity.Position.X, identity.Position.Y].GetFaceTexture(identity.Face);

            if (texture.Texture is null || texture.TextureIsInvisible || texture.Texture.IsUnavailable)
                continue;

            int[] layout = CornerLayout(identity.Face, range.Count);

            if (layout.Length == 0)
                continue;

            var corners = new Vector3[layout.Length];

            for (int i = 0; i < corners.Length; i++)
                corners[i] = geometry.VertexPositions[range.Start + layout[i]] + origin;

            Vector2[] uvs = corners.Length == 4
                ? [texture.TexCoord0, texture.TexCoord1, texture.TexCoord2, texture.TexCoord3]
                : [texture.TexCoord0, texture.TexCoord1, texture.TexCoord2];

            faces.Add(new TexturedFace(room, identity, texture.Texture, corners, uvs));
        }

        return faces;
    }

    // Where the corner that shows TexCoord0, TexCoord1 and so on is in the vertex range of a face. A quad is stored as the triangles (p1, p2, p0) and (p3, p0, p2), where p0 shows
    // TexCoord1, p1 TexCoord2, p2 TexCoord3 and p3 TexCoord0. A ceiling has every triangle reversed (its first and third vertex swapped) so it faces down: a quad becomes
    // (p0, p2, p1) and (p2, p0, p3), and a triangle (p2, p1, p0).
    private static int[] CornerLayout(SectorFace face, int vertexCount)
    {
        bool ceiling = face is SectorFace.Ceiling or SectorFace.Ceiling_Triangle2;

        return vertexCount switch
        {
            6 => ceiling ? s_ceilingQuad : s_quad,
            3 => ceiling ? s_ceilingTriangle : s_triangle,
            _ => []
        };
    }
}
