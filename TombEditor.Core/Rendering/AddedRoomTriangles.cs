#nullable enable

using System.Collections.Generic;
using System.Numerics;
using TombLib;
using TombLib.LevelData;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombEditor.Rendering;

/// <summary>The triangles of the faces that extensions added to a room, with their textures.</summary>
internal static class AddedRoomTriangles
{
    /// <summary>Gets the triangles in the order of their vertices.</summary>
    /// <param name="faces">The added faces of a room.</param>
    /// <returns>
    /// Each triangle with its texture, and with the part of the picture that the atlas has for it: that of the whole face of the sector, so that the many parts of one do not fill the atlas and have no
    /// seams.
    /// </returns>
    public static IEnumerable<(AddedRoomTriangle Triangle, TextureArea Texture, TextureArea InAtlas)> Get(AddedRoomFaces faces)
    {
        TextureArea whole = default;
        TextureArea inAtlas = default;

        foreach (AddedRoomTriangle triangle in faces.GetTriangles())
        {
            if (triangle.IsFirstOfFace)
            {
                whole = faces.TextureOf(triangle.Face, out Rectangle2 area);
                inAtlas = whole;
                inAtlas.TexCoord0 = area.Start;
                inAtlas.TexCoord1 = new Vector2(area.End.X, area.Start.Y);
                inAtlas.TexCoord2 = area.End;
            }

            TextureArea texture = whole;
            texture.TexCoord1 = whole.GetTexCoord(triangle.Corner2 - triangle.Face.FirstCorner);
            texture.TexCoord2 = whole.GetTexCoord(triangle.Corner3 - triangle.Face.FirstCorner);

            yield return (triangle, texture, inAtlas);
        }
    }
}
