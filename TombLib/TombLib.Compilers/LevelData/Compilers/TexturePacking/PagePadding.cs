#nullable enable

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// The padding around a picture on a texture page or atlas, in pixels on each side: the edge pixels of the picture are repeated into it, so a filtered
/// lookup near an edge does not read the neighbouring picture.
/// </summary>
/// <param name="Left">The padding on the left, in pixels.</param>
/// <param name="Top">The padding on the top, in pixels.</param>
/// <param name="Right">The padding on the right, in pixels.</param>
/// <param name="Bottom">The padding on the bottom, in pixels.</param>
public readonly record struct PagePadding(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Gets a value that says whether no side is padded.</summary>
    public bool IsNone
        => Left == 0 && Top == 0 && Right == 0 && Bottom == 0;

    /// <summary>Gets the same padding on every side.</summary>
    /// <param name="padding">The padding of each side, in pixels.</param>
    public static PagePadding All(int padding)
        => new(padding, padding, padding, padding);

    /// <summary>
    /// Fits a padding around a picture so that the padded picture still fits into a tile: where the two sides of an axis do not both fit, they share
    /// the space that is left, the second side getting the odd pixel.
    /// </summary>
    /// <param name="size">The size of the picture, in pixels.</param>
    /// <param name="padding">The padding wanted on each side, in pixels.</param>
    /// <param name="tileSize">The largest padded picture, in pixels on both axes.</param>
    /// <param name="unpaddedTop">Whether the top has no padding; it keeps none, and the bottom gets all the space that is left.</param>
    public static PagePadding Fit(VectorInt2 size, int padding, int tileSize, bool unpaddedTop = false)
    {
        int left = padding;
        int top = unpaddedTop ? 0 : padding;
        int right = padding;
        int bottom = padding;

        int horizontalSpace = tileSize - size.X;
        int verticalSpace = tileSize - size.Y;

        if (verticalSpace < top + bottom)
        {
            top = unpaddedTop ? 0 : verticalSpace / 2;
            bottom = verticalSpace - top;
        }

        if (horizontalSpace < padding * 2)
        {
            left = horizontalSpace / 2;
            right = horizontalSpace - left;
        }

        return new PagePadding(left, top, right, bottom);
    }

    /// <summary>Gets the size of a picture with this padding around it.</summary>
    /// <param name="size">The size of the picture, in pixels.</param>
    public VectorInt2 Around(VectorInt2 size)
        => new(size.X + Left + Right, size.Y + Top + Bottom);
}
