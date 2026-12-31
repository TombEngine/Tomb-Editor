#nullable enable

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using TombLib.Utils;

namespace TombLib.LevelData.Compilers.Util;

/// <summary>
/// Draws the texture of an animation that scrolls for the classic engines: squeezed to half its height and drawn twice, one below the other. So the engine can scroll over one of the halves, and what
/// comes in at its end is on the page already.
/// </summary>
internal static class ScrollingPicture
{
    /// <summary>Squeezes a part of a picture to half its height and repeats it.</summary>
    /// <param name="source">The picture.</param>
    /// <param name="position">The top left corner of the part, in pixels.</param>
    /// <param name="size">The size of the part, in pixels.</param>
    /// <returns>A picture of the same size as the part.</returns>
    public static ImageC Repeat(ImageC source, VectorInt2 position, VectorInt2 size)
    {
        int halfHeight = size.Y / 2;
        ImageC result = ImageC.CreateNew(size.X, size.Y);

        result.CopyFrom(0, 0, source, position.X, position.Y, size.X, size.Y);

        // A single row of pixels has no half, and all of it looks the same when it scrolls.
        if (halfHeight == 0)
            return result;

        ImageC squeezed = Squeeze(result, halfHeight);

        result.CopyFrom(0, 0, squeezed, 0, 0, size.X, halfHeight);
        result.CopyFrom(0, halfHeight, squeezed, 0, 0, size.X, halfHeight);

        return result;
    }

    private static ImageC Squeeze(ImageC picture, int height)
    {
        using var squeezed = new Bitmap(picture.Width, height);

        using (var graphics = System.Drawing.Graphics.FromImage(squeezed))
        using (var attributes = new ImageAttributes())
        using (Bitmap bitmap = picture.ToBitmap())
        {
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            squeezed.MakeTransparent();
            attributes.SetWrapMode(WrapMode.TileFlipXY);

            graphics.DrawImage(bitmap, new Rectangle(0, 0, squeezed.Width, squeezed.Height), 0, 0, picture.Width, picture.Height, GraphicsUnit.Pixel, attributes);
        }

        return ImageC.FromSystemDrawingImage(squeezed);
    }
}
