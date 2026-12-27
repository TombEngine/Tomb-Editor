#nullable enable

using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// How a sprite is placed around its point, as the alignment fields of the sprite editor set it: the side or the middle of the image that sits on the point, and the size of
/// one pixel of the image in world units. <see cref="Apply"/> recalculates the alignment rectangle of a sprite from it, as Recalculate alignment of the editor does.
/// </summary>
/// <param name="Horizontal">Which side of the image, or its middle, is on the point.</param>
/// <param name="Vertical">Which edge of the image, or its middle, is on the point.</param>
/// <param name="Scale">The world units of one pixel of the image.</param>
public readonly record struct SpriteAlignment(WadSprite.HorizontalAlignment Horizontal, WadSprite.VerticalAlignment Vertical, float Scale)
{
    /// <summary>The alignment that a sprite gets when the sprite editor adds it or replaces it with an image: centered on the point, standing on it, five world units to a pixel.</summary>
    public static SpriteAlignment New { get; } = new(WadSprite.HorizontalAlignment.Center, WadSprite.VerticalAlignment.Bottom, 5.0f);

    /// <summary>Recalculates the alignment rectangle of a sprite from the size of its image.</summary>
    /// <param name="sprite">The sprite.</param>
    public void Apply(ref WadSprite sprite)
        => sprite.RecalculateAlignment(Horizontal, Vertical, Scale);
}
