#nullable enable

using System;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorEnums.Extensions;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>A face of a room as both compilers write it. Its corners are those of <see cref="RoomFaces.Corner"/>.</summary>
/// <param name="Face">The face in the list of the room.</param>
/// <param name="Texture">The texture of the face as the sector keeps it.</param>
internal readonly record struct WrittenRoomFace(RoomFace Face, TextureArea Texture)
{
    /// <summary>Gets whether the face is written as a triangle and not as a quad. The level files have no other faces.</summary>
    /// <exception cref="NotSupportedException">The face has another shape.</exception>
    public bool IsTriangle => Face.Shape switch
    {
        FaceShape.Triangle => true,
        FaceShape.Quad => false,
        _ => throw new NotSupportedException($"The compilers write triangles and quads, and the face {Face.Id} has the shape {Face.Shape}.")
    };

    /// <summary>
    /// Gets the texture of the face as it is seen from the room. A ceiling is seen from below, so its texture is mirrored.
    /// </summary>
    public TextureArea FrontTexture
    {
        get
        {
            TextureArea texture = Texture;

            if (Face.Id.TryGetSector(out SectorFaceIdentity sectorFace) && sectorFace.Face.IsCeiling())
                texture.Mirror(IsTriangle);

            return texture;
        }
    }

    /// <summary>Gets the texture of the back of a double-sided face, whose corners the compilers write in reverse order.</summary>
    public TextureArea BackTexture
    {
        get
        {
            TextureArea texture = FrontTexture;
            texture.Mirror(IsTriangle);
            return texture;
        }
    }
}
