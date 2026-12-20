#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Analysis.Texturing;

/// <summary>
/// Reads the textured faces of rooms from their geometry, the faces that the editor draws and the compiler writes.
/// </summary>
public static class TexturedFaces
{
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

            Vector3[] corners = range.Count switch
            {
                // A quad is stored as the triangles (p1, p2, p0) and (p3, p0, p2), and corner p0 shows TexCoord1, p1 TexCoord2, p2 TexCoord3 and p3 TexCoord0.
                6 => [At(geometry, range.Start + 3), At(geometry, range.Start + 2), At(geometry, range.Start), At(geometry, range.Start + 1)],
                3 => [At(geometry, range.Start), At(geometry, range.Start + 1), At(geometry, range.Start + 2)],
                _ => []
            };

            if (corners.Length == 0)
                continue;

            for (int i = 0; i < corners.Length; i++)
                corners[i] += origin;

            Vector2[] uvs = corners.Length == 4
                ? [texture.TexCoord0, texture.TexCoord1, texture.TexCoord2, texture.TexCoord3]
                : [texture.TexCoord0, texture.TexCoord1, texture.TexCoord2];

            faces.Add(new TexturedFace(room, identity, texture.Texture, corners, uvs));
        }

        return faces;
    }

    private static Vector3 At(RoomGeometry geometry, int index)
        => geometry.VertexPositions[index];
}
