#nullable enable

using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Bmp;
using System;
using System.Collections.Generic;
using TombLib.Utils;

namespace TombLib.Imaging;

/// <summary>Writes 24-bit BMP files with the Toolkit encoder. The alpha of the image is left out; the colors under a transparent alpha are kept.</summary>
public sealed class BmpEncoder : IImageEncoder
{
    private BmpEncoder() { }

    /// <summary>Gets the encoder.</summary>
    public static IImageEncoder Instance { get; } = new BmpEncoder();

    /// <inheritdoc/>
    public IReadOnlyList<string> Extensions { get; } = ["bmp", "dib"];

    /// <inheritdoc/>
    public byte[] Encode(ImageC image)
    {
        byte[] pixels = new byte[image.DataSize];
        PixelOperations.SwapRedBlue(image.ToByteArray().AsSpan(0, image.DataSize), pixels);

        // The Toolkit writes an opaque image with 24 bits per pixel, and any other with 32.
        for (int i = 3; i < pixels.Length; i += ImageC.PixelSize)
            pixels[i] = 255;

        return BmpCodec.Encode(new RasterImage(image.Width, image.Height, pixels));
    }
}
