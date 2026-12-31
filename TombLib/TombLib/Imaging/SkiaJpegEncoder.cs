#nullable enable

using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using TombLib.Utils;

namespace TombLib.Imaging;

/// <summary>Writes JPEG files with SkiaSharp. The alpha of the image is left out; the colors under a transparent alpha are kept.</summary>
/// <remarks>It belongs to the image layer of TombLib and adds itself to <see cref="ImageEncoders"/> for the reasons given at <see cref="SkiaImageDecoder"/>.</remarks>
public sealed class SkiaJpegEncoder : IImageEncoder
{
    private const int Quality = 95;

    private SkiaJpegEncoder() { }

    /// <summary>Gets the encoder.</summary>
    public static IImageEncoder Instance { get; } = new SkiaJpegEncoder();

    /// <inheritdoc/>
    public IReadOnlyList<string> Extensions { get; } = ["jpg", "jpeg", "jpe", "jif", "jfif", "jfi"];

    /// <inheritdoc/>
    public unsafe byte[] Encode(ImageC image)
    {
        var info = new SKImageInfo(image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);

        fixed (byte* pixels = image.ToByteArray())
        {
            using var pixmap = new SKPixmap(info, (IntPtr)pixels);
            using SKData encoded = pixmap.Encode(new SKJpegEncoderOptions(Quality, SKJpegEncoderDownsample.Downsample420, SKJpegEncoderAlphaOption.Ignore))
                ?? throw new InvalidOperationException($"An image of {image.Width} by {image.Height} pixels cannot be written as a JPEG file.");

            return encoded.ToArray();
        }
    }

    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "TombLib adds its native encoder to the encoders of the libraries below it, before any of its code runs.")]
    internal static void AddToImageEncoders()
        => ImageEncoders.Add(Instance);
}
