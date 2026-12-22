#nullable enable

using Nickelony.Toolkit.Imaging;
using SkiaSharp;
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;

namespace TombLib.Imaging;

/// <summary>
/// Reads JPEG and GIF files with SkiaSharp. An animated GIF gives its first frame, and a file whose data ends early gives the part that is there,
/// with the rest of the image as SkiaSharp fills it.
/// </summary>
/// <remarks>
/// SkiaSharp calls a native library, so this decoder belongs to the image layer of TombLib and not to TombLib.Data, which reads level and wad files:
/// it adds itself to <see cref="ImageDecoders"/> before any code of the TombLib assembly runs. A decode reads JPEG and GIF only once that has
/// happened: the applications use TombLib from the start, and a program or test that uses TombLib.Data alone reads neither format unless it adds this
/// decoder itself.
/// </remarks>
public sealed class SkiaImageDecoder : IImageDecoder
{
    private static readonly byte[] s_jpegSignature = [0xFF, 0xD8, 0xFF];

    private SkiaImageDecoder() { }

    /// <summary>Gets the decoder.</summary>
    public static IImageDecoder Instance { get; } = new SkiaImageDecoder();

    /// <inheritdoc/>
    public int MinHeaderBytes => 6;

    /// <inheritdoc/>
    public bool CanDecode(ReadOnlySpan<byte> data)
        => data.StartsWith(s_jpegSignature) || data.StartsWith("GIF87a"u8) || data.StartsWith("GIF89a"u8);

    /// <inheritdoc/>
    public ImageDecodeResult Decode(ReadOnlySpan<byte> data, ImageDecodeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!CanDecode(data))
            return ImageDecodeResult.Declined(ImageDecodeOutcome.Unrecognized, "The data is neither a JPEG nor a GIF file.");

        using SKData encoded = SKData.CreateCopy(data);
        using SKCodec codec = SKCodec.Create(encoded) ?? throw new InvalidDataException("The JPEG or GIF file cannot be read.");

        SKImageInfo info = codec.Info;

        if (info.Width > RasterImage.MaxSize || info.Height > RasterImage.MaxSize || (long)info.Width * info.Height > options.MaxPixels)
        {
            return ImageDecodeResult.Declined(ImageDecodeOutcome.TooLarge,
                $"The image is {info.Width} by {info.Height} pixels, and a decode reads at most {options.MaxPixels} pixels with sides of at most {RasterImage.MaxSize}.",
                info.Width, info.Height);
        }

        // Straight alpha in the order red, green, blue, alpha, as a RasterImage holds it.
        var target = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        byte[] pixels = new byte[target.BytesSize];

        SKCodecResult result = GetPixels(codec, target, pixels);

        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
            throw new InvalidDataException($"The JPEG or GIF file cannot be read: {result}.");

        return ImageDecodeResult.FromImage(new RasterImage(info.Width, info.Height, pixels));
    }

    private static unsafe SKCodecResult GetPixels(SKCodec codec, SKImageInfo target, byte[] pixels)
    {
        fixed (byte* address = pixels)
            return codec.GetPixels(target, (IntPtr)address);
    }

    // The module initializer is the composition point of the image layer: every host that runs code of TombLib reads JPEG and GIF without
    // composing anything itself, and TombLib.Data never names this type.
    [ModuleInitializer]
    [SuppressMessage("Usage", "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "TombLib adds its native decoders to the decoders of the libraries below it, before any of its code runs.")]
    internal static void AddToImageDecoders()
        => ImageDecoders.Add(Instance);
}
