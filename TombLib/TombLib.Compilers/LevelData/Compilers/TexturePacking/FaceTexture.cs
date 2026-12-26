#nullable enable

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>The texture info that a face takes.</summary>
/// <param name="TexInfoIndex">The number of the texture info in the level file.</param>
/// <param name="Rotation">The number of corners to turn the face by (see <see cref="FaceCorners"/>), so that it can share the texture info with faces that show the area turned.</param>
public readonly record struct FaceTexture(int TexInfoIndex, byte Rotation)
{
    /// <summary>Gets a value that says whether the texture info is a frame of an animation.</summary>
    public bool Animated { get; init; }

    /// <summary>Gets a value that says whether a triangle has to become a quad with two equal corners, because the texture info is a quad whose texture scrolls.</summary>
    public bool ConvertToQuad { get; init; }

    /// <summary>
    /// Gets the corner of the triangle that is the first one of the quad, when the triangle has to become one. The last corner of the quad shows the fourth corner of the texture, so it has to be the one
    /// behind the right angle.
    /// </summary>
    public byte FirstQuadCorner { get; init; }
}
