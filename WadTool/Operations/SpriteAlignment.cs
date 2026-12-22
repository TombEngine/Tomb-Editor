#nullable enable

using System;
using System.Globalization;
using TombLib.Wad;

namespace WadTool.Operations;

/// <summary>
/// How a sprite is placed around its point, as the alignment fields of the sprite editor set it: the side or the middle of the image that sits on the point, and the size of
/// one pixel of the image in world units. <see cref="Apply"/> recalculates the alignment rectangle of a sprite from it, as Recalculate alignment of the editor does.
/// </summary>
/// <param name="Horizontal">Which side of the image, or its middle, is on the point.</param>
/// <param name="Vertical">Which edge of the image, or its middle, is on the point.</param>
/// <param name="Scale">The world units of one pixel of the image, from <see cref="MinScale"/> to <see cref="MaxScale"/>.</param>
public readonly record struct SpriteAlignment(WadSprite.HorizontalAlignment Horizontal, WadSprite.VerticalAlignment Vertical, float Scale)
{
    /// <summary>The smallest scale, the lowest value of the Scale box of the sprite editor.</summary>
    public const float MinScale = 0.1f;

    /// <summary>The largest scale, the highest value of the Scale box of the sprite editor.</summary>
    public const float MaxScale = 100.0f;

    /// <summary>The alignment that a sprite gets when the sprite editor adds it or replaces it with an image: centered on the point, standing on it, five world units to a pixel.</summary>
    public static SpriteAlignment New { get; } = new(WadSprite.HorizontalAlignment.Center, WadSprite.VerticalAlignment.Bottom, 5.0f);

    /// <summary>Recalculates the alignment rectangle of a sprite from the size of its image.</summary>
    /// <param name="sprite">The sprite.</param>
    public void Apply(ref WadSprite sprite)
        => sprite.RecalculateAlignment(Horizontal, Vertical, Scale);

    /// <summary>Makes an alignment from the values that a command takes; what is not given is taken from another alignment.</summary>
    /// <param name="horizontal">The horizontal alignment, or <see langword="null"/>.</param>
    /// <param name="vertical">The vertical alignment, or <see langword="null"/>.</param>
    /// <param name="scale">The scale, or <see langword="null"/>.</param>
    /// <param name="fallback">The alignment whose values stand for what is not given.</param>
    /// <returns>The alignment.</returns>
    /// <exception cref="ArgumentException">An alignment is not one of its values, or the scale is outside its range.</exception>
    public static SpriteAlignment From(WadSprite.HorizontalAlignment? horizontal, WadSprite.VerticalAlignment? vertical, float? scale, SpriteAlignment fallback)
    {
        if (scale is { } value && (float.IsNaN(value) || value < MinScale || value > MaxScale))
        {
            throw new ArgumentException(
                "The scale of a sprite is from " + MinScale.ToString(CultureInfo.InvariantCulture) + " to " + MaxScale.ToString(CultureInfo.InvariantCulture) + " world units per pixel, not "
                + value.ToString(CultureInfo.InvariantCulture) + ".");
        }

        return new(
            RequireDefined(horizontal ?? fallback.Horizontal, "The horizontal alignment of a sprite is left, center or right."),
            RequireDefined(vertical ?? fallback.Vertical, "The vertical alignment of a sprite is top, center or bottom."),
            scale ?? fallback.Scale);
    }

    // A binder that reads names can still make a value that has none, such as two names joined by a comma.
    private static T RequireDefined<T>(T value, string message)
        where T : struct, Enum
        => Enum.IsDefined(value) ? value : throw new ArgumentException(message);
}
