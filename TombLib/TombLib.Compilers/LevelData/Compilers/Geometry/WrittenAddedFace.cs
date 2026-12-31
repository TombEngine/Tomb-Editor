#nullable enable

using System.Numerics;
using TombLib.LevelData.AddedFaces;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Geometry;

/// <summary>A face that an extension added to a room, as both compilers write it.</summary>
/// <param name="Room">The added faces of the room.</param>
/// <param name="Face">The face in the list of the room.</param>
/// <param name="FrontTexture">The texture of the face, with a coordinate for each of its corners.</param>
internal readonly record struct WrittenAddedFace(AddedRoomFaces Room, AddedRoomFace Face, TextureArea FrontTexture)
{
    /// <summary>Gets the number of its corners.</summary>
    public int CornerCount => Face.CornerCount;

    /// <summary>Gets whether the face is a triangle and not a quad.</summary>
    public bool IsTriangle => Face.CornerCount == 3;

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

    /// <summary>Gets the position of a corner in the room.</summary>
    /// <param name="number">The number of the corner.</param>
    public Vector3 PositionOf(int number)
        => Room.Corners[Face.FirstCorner + number].Position;

    /// <summary>Gets the normal of a corner.</summary>
    /// <param name="number">The number of the corner.</param>
    public Vector3 NormalOf(int number)
        => Room.Corners[Face.FirstCorner + number].Normal;

    /// <summary>Gets a corner.</summary>
    /// <param name="number">The number of the corner.</param>
    public AddedRoomCorner CornerOf(int number)
        => Room.Corners[Face.FirstCorner + number];

    /// <summary>Gets the light of a corner.</summary>
    /// <param name="number">The number of the corner.</param>
    public Vector3 ColorOf(int number)
        => Room.Colors[Face.FirstCorner + number];
}
