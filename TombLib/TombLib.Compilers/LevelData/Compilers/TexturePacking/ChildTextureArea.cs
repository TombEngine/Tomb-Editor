#nullable enable

using System.Numerics;
using System.Runtime.CompilerServices;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The texture area of a face inside a parent area: its texture info, its corners relative to the parent and in the texture, and
/// the parameters in which the children of one parent may differ. The texture and the destination are those of the parent.
/// </summary>
public sealed class ChildTextureArea
{
    private ChildTextureArea(Vector2[] relCoord, Vector2[] absCoord, BlendMode blendMode, bool isForTriangle)
    {
        RelCoord = relCoord;
        AbsCoord = absCoord;
        BlendMode = blendMode;
        IsForTriangle = isForTriangle;
    }

    /// <summary>Gets or sets the number of the texture info in the level file. The frames of an animation that no face shows have none, so it stays zero there.</summary>
    public int TexInfoIndex { get; set; }

    /// <summary>Gets or sets the place of a frame in its animation, from zero on, or <see langword="null"/> when the area belongs to no animation.</summary>
    public int? FrameNumber { get; set; }

    /// <summary>Gets the corners relative to the top left corner of the parent area: three for a triangle, four for a quad.</summary>
    public Vector2[] RelCoord { get; }

    /// <summary>Gets the corners in the texture.</summary>
    public Vector2[] AbsCoord { get; }

    /// <summary>Gets or sets the blend mode of the area.</summary>
    public BlendMode BlendMode { get; set; }

    /// <summary>Gets a value that says whether the area is a triangle.</summary>
    public bool IsForTriangle { get; }

    /// <summary>Makes the child of a texture area in a parent area.</summary>
    /// <param name="texture">The texture area of the face.</param>
    /// <param name="isForTriangle">Whether the face is a triangle, so only its first three corners count.</param>
    /// <param name="parentStart">The top left corner of the parent area in the texture.</param>
    public static ChildTextureArea Of(TextureArea texture, bool isForTriangle, Vector2 parentStart)
    {
        var relative = new Vector2[isForTriangle ? 3 : 4];
        var absolute = new Vector2[isForTriangle ? 3 : 4];

        for (int i = 0; i < relative.Length; i++)
        {
            absolute[i] = texture.GetTexCoord(i);
            relative[i] = absolute[i] - parentStart;
        }

        return new ChildTextureArea(relative, absolute, texture.BlendMode, isForTriangle);
    }

    /// <summary>Gets the bounds of the corners in the texture.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Rectangle2 GetRect()
    {
        if (AbsCoord.Length == 3)
            return Rectangle2.FromCoordinates(AbsCoord[0], AbsCoord[1], AbsCoord[2]);
        else
            return Rectangle2.FromCoordinates(AbsCoord[0], AbsCoord[1], AbsCoord[2], AbsCoord[3]);
    }

    /// <summary>Moves the corners relative to the parent by a distance, for a parent area whose top left corner moved by the opposite.</summary>
    /// <param name="delta">The distance, in pixels.</param>
    public void Shift(Vector2 delta)
    {
        for (int i = 0; i < RelCoord.Length; i++)
            RelCoord[i] += delta;
    }

    /// <summary>
    /// Gets the same area as the child of another parent in the same texture: the same corners in the texture, which it shares with this one, and
    /// new corners relative to the other parent.
    /// </summary>
    /// <param name="parentStart">The top left corner of the other parent area in the texture.</param>
    public ChildTextureArea RelativeTo(Vector2 parentStart)
    {
        var relative = new Vector2[AbsCoord.Length];

        for (int i = 0; i < relative.Length; i++)
            relative[i] = AbsCoord[i] - parentStart;

        return new ChildTextureArea(relative, AbsCoord, BlendMode, IsForTriangle) { TexInfoIndex = TexInfoIndex, FrameNumber = FrameNumber };
    }

    /// <summary>
    /// Gets the same area as the child of a parent elsewhere, for example in another texture with the same pixels: the same corners relative to the
    /// parent, which it shares with this one, and new corners in the texture.
    /// </summary>
    /// <param name="parentStart">The top left corner of the other parent area in its texture.</param>
    public ChildTextureArea MovedTo(Vector2 parentStart)
    {
        var absolute = new Vector2[AbsCoord.Length];

        for (int i = 0; i < absolute.Length; i++)
            absolute[i] = RelCoord[i] + parentStart;

        return new ChildTextureArea(RelCoord, absolute, BlendMode, IsForTriangle) { TexInfoIndex = TexInfoIndex, FrameNumber = FrameNumber };
    }

    /// <summary>Gets a copy of a frame with another blend mode and no texture info.</summary>
    /// <param name="blendMode">The blend mode.</param>
    public ChildTextureArea CopyWith(BlendMode blendMode)
        => new([.. RelCoord], AbsCoord, blendMode, IsForTriangle) { FrameNumber = FrameNumber };
}
