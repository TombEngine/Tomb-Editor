#nullable enable

using TombLib.Utils;

namespace TombLib.LevelData.Compilers.TexturePacking;

/// <summary>
/// Fills the padding around a picture on a page with its edge pixels: each edge row or column is repeated outwards and each corner pixel fills its
/// corner, as the bordered texture atlas of OpenTomb does.
/// </summary>
internal static class EdgePadding
{
    /// <summary>Repeats the edges of an area of a picture into the padding around its copy on a page.</summary>
    /// <param name="source">The picture whose edges are repeated; it can be the page itself, when the copy on it is the source.</param>
    /// <param name="sourceX">The left edge of the area in the source, in pixels.</param>
    /// <param name="sourceY">The top edge of the area in the source, in pixels.</param>
    /// <param name="width">The width of the area, in pixels.</param>
    /// <param name="height">The height of the area, in pixels.</param>
    /// <param name="page">The page that holds the copy.</param>
    /// <param name="block">The top left corner of the copy with its padding on the page; the copy starts at the left and top padding from it.</param>
    /// <param name="padding">The padding of each side, in pixels.</param>
    /// <param name="maxPadding">The padding of the page: no side is filled further out than this, even when its own padding is larger.</param>
    public static void Extend(ImageC source, int sourceX, int sourceY, int width, int height, ImageC page, VectorInt2 block, PagePadding padding, int maxPadding)
    {
        ColorC topLeft = source.GetPixel(sourceX, sourceY);
        ColorC topRight = source.GetPixel(sourceX + width - 1, sourceY);
        ColorC bottomLeft = source.GetPixel(sourceX, sourceY + height - 1);
        ColorC bottomRight = source.GetPixel(sourceX + width - 1, sourceY + height - 1);

        int left = block.X;
        int top = block.Y;
        int right = block.X + padding.Left + width;
        int bottom = block.Y + padding.Top + height;

        for (int x = 0; x < maxPadding; x++)
        {
            if (x < padding.Left)
                page.CopyFrom(left + x, top + padding.Top, source, sourceX, sourceY, 1, height);

            if (x < padding.Right)
                page.CopyFrom(right + x, top + padding.Top, source, sourceX + width - 1, sourceY, 1, height);

            for (int y = 0; y < maxPadding; y++)
            {
                if (y < padding.Top)
                    page.CopyFrom(left + padding.Left, top + y, source, sourceX, sourceY, width, 1);

                if (y < padding.Bottom)
                    page.CopyFrom(left + padding.Left, bottom + y, source, sourceX, sourceY + height - 1, width, 1);

                if (x < padding.Left && y < padding.Top)
                    page.SetPixel(left + x, top + y, topLeft);

                if (x < padding.Right && y < padding.Top)
                    page.SetPixel(right + x, top + y, topRight);

                if (x < padding.Left && y < padding.Bottom)
                    page.SetPixel(left + x, bottom + y, bottomLeft);

                if (x < padding.Right && y < padding.Bottom)
                    page.SetPixel(right + x, bottom + y, bottomRight);
            }
        }
    }
}
