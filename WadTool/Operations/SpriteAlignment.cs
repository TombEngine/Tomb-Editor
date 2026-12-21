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

    /// <summary>Makes an alignment from the names that a command takes; what is not given is taken from another alignment.</summary>
    /// <param name="horizontal"><c>left</c>, <c>center</c> or <c>right</c>, or <see langword="null"/>.</param>
    /// <param name="vertical"><c>top</c>, <c>center</c> or <c>bottom</c>, or <see langword="null"/>.</param>
    /// <param name="scale">The scale, or <see langword="null"/>.</param>
    /// <param name="fallback">The alignment whose values stand for what is not given.</param>
    /// <returns>The alignment.</returns>
    /// <exception cref="ArgumentException">A name is not one of its values, or the scale is outside its range.</exception>
    public static SpriteAlignment From(string? horizontal, string? vertical, float? scale, SpriteAlignment fallback)
    {
        if (scale is { } value && (float.IsNaN(value) || value < MinScale || value > MaxScale))
        {
            throw new ArgumentException(
                "The scale of a sprite is from " + MinScale.ToString(CultureInfo.InvariantCulture) + " to " + MaxScale.ToString(CultureInfo.InvariantCulture) + " world units per pixel, not "
                + value.ToString(CultureInfo.InvariantCulture) + ".");
        }

        return new(
            Parse(horizontal, fallback.Horizontal, "horizontal alignment", "left, center or right"),
            Parse(vertical, fallback.Vertical, "vertical alignment", "top, center or bottom"),
            scale ?? fallback.Scale);
    }

    private static T Parse<T>(string? name, T fallback, string what, string values)
        where T : struct, Enum
    {
        if (name is null)
            return fallback;

        return Enum.TryParse(name.Trim(), ignoreCase: true, out T value) && Enum.IsDefined(value) && !int.TryParse(name, out _)
            ? value
            : throw new ArgumentException("The " + what + " of a sprite is " + values + ", not \"" + name + "\".");
    }
}
