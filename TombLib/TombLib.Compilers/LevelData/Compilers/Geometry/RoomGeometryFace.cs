#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>
/// A face of a room's own geometry as both compilers write it: a quad or a triangle of a sector face, with its corners in the order the engines draw
/// them. The corners are indices into <see cref="RoomGeometry.VertexPositions"/> and <see cref="RoomGeometry.VertexColors"/> of the room.
/// </summary>
/// <param name="X">The X position of the sector in the room.</param>
/// <param name="Z">The Z position of the sector in the room.</param>
/// <param name="Face">The face of the sector.</param>
/// <param name="Shape">The shape of the face: <see cref="FaceShape.Quad"/> or <see cref="FaceShape.Triangle"/>.</param>
/// <param name="Texture">The texture of the face as the editor keeps it.</param>
/// <param name="GeometryStart">The index of the first room geometry vertex of the face; a quad has six (two triangles), a triangle three.</param>
internal readonly record struct RoomGeometryFace(int X, int Z, SectorFace Face, FaceShape Shape, TextureArea Texture, int GeometryStart)
{
    /// <summary>Gets the first corner, in the order the engines draw the face.</summary>
    public int Corner0 => GeometryStart + (Shape != FaceShape.Quad ? 0 : Face == SectorFace.Ceiling ? 1 : 3);

    /// <summary>Gets the second corner.</summary>
    public int Corner1 => GeometryStart + (Shape != FaceShape.Quad ? 1 : 2);

    /// <summary>Gets the third corner.</summary>
    public int Corner2 => GeometryStart + (Shape != FaceShape.Quad ? 2 : 0);

    /// <summary>Gets the fourth corner of a quad. A triangle has three corners.</summary>
    public int Corner3 => GeometryStart + (Face == SectorFace.Ceiling ? 5 : 1);

    /// <summary>Gets the corner of each vertex that the room geometry has for the face: six for a quad, in which two corners come twice, and three for a triangle.</summary>
    public ReadOnlySpan<byte> GetCornersOfVertices()
        => Shape != FaceShape.Quad ? [0, 1, 2] : Face == SectorFace.Ceiling ? [2, 0, 1, 0, 2, 3] : [2, 3, 1, 0, 1, 3];

    /// <summary>
    /// Gets the texture of the face as it is seen from the room. A ceiling is seen from below, so its texture is mirrored.
    /// </summary>
    public TextureArea FrontTexture
    {
        get
        {
            TextureArea texture = Texture;

            if (Shape == FaceShape.Quad && Face == SectorFace.Ceiling)
                texture.Mirror();
            else if (Shape != FaceShape.Quad && (Face == SectorFace.Ceiling || Face == SectorFace.Ceiling_Triangle2))
                texture.Mirror(true);

            return texture;
        }
    }

    /// <summary>Gets the texture of the back of a double-sided face, whose corners the compilers write in reverse order.</summary>
    public TextureArea BackTexture
    {
        get
        {
            TextureArea texture = FrontTexture;
            texture.Mirror(Shape != FaceShape.Quad);
            return texture;
        }
    }
}
