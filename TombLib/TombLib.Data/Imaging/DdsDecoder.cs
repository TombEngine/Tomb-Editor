#nullable enable

using Nickelony.Toolkit.Imaging;
using System;
using System.Buffers.Binary;
using System.IO;

namespace TombLib.Imaging;

/// <summary>
/// Reads DDS files with Pfim: the uncompressed 24-bit and 32-bit color formats, and the block-compressed formats that Pfim expands to them.
/// </summary>
/// <remarks>
/// A DDS file that Pfim gives in another pixel format, such as 16-bit color or a single channel, ends as <see cref="ImageDecodeOutcome.Unsupported"/>.
/// Only the main image is read; mipmaps are ignored.
/// </remarks>
public sealed class DdsDecoder : IImageDecoder
{
    // The magic number and the header up to the width: the height is at 12 and the width at 16.
    private const int SizeHeaderBytes = 20;

    private DdsDecoder() { }

    /// <summary>Gets the decoder.</summary>
    public static IImageDecoder Instance { get; } = new DdsDecoder();

    /// <inheritdoc/>
    public int MinHeaderBytes => 4;

    /// <inheritdoc/>
    public bool CanDecode(ReadOnlySpan<byte> data)
        => data.Length >= MinHeaderBytes && data[..4].SequenceEqual("DDS "u8);

    /// <inheritdoc/>
    public ImageDecodeResult Decode(ReadOnlySpan<byte> data, ImageDecodeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!CanDecode(data))
            return ImageDecodeResult.Declined(ImageDecodeOutcome.Unrecognized, "The data is not a DDS file.");

        if (data.Length < SizeHeaderBytes)
            throw new InvalidDataException("The header of the DDS file is truncated.");

        uint height = BinaryPrimitives.ReadUInt32LittleEndian(data[12..]);
        uint width = BinaryPrimitives.ReadUInt32LittleEndian(data[16..]);

        if (width == 0 || height == 0)
            throw new InvalidDataException("The DDS file states a size of no pixel.");

        if (width > RasterImage.MaxSize || height > RasterImage.MaxSize || (long)width * height > options.MaxPixels)
        {
            return ImageDecodeResult.Declined(ImageDecodeOutcome.TooLarge,
                $"The DDS image is {width} by {height} pixels, and a decode reads at most {options.MaxPixels} pixels with sides of at most {RasterImage.MaxSize}.",
                (int)Math.Min(width, int.MaxValue), (int)Math.Min(height, int.MaxValue));
        }

        using Pfim.IImage image = Read(data);

        byte[]? pixels = ToRgba(image);

        return pixels is null
            ? ImageDecodeResult.Declined(ImageDecodeOutcome.Unsupported, $"A DDS file in the pixel format {image.Format} is not read.", image.Width, image.Height)
            : ImageDecodeResult.FromImage(new RasterImage(image.Width, image.Height, pixels));
    }

    private static unsafe Pfim.IImage Read(ReadOnlySpan<byte> data)
    {
        try
        {
            fixed (byte* bytes = data)
            {
                using var stream = new UnmanagedMemoryStream(bytes, data.Length);
                return Pfim.Dds.Create(stream, new Pfim.PfimConfig());
            }
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or InvalidDataException))
        {
            // Pfim reports a damaged or truncated file with whatever exception its reader happens to raise.
            throw new InvalidDataException("The DDS file cannot be read.", exception);
        }
    }

    // Pfim gives the pixels as blue, green, red (and alpha) bytes, row by row from the top, with a stride that may exceed the row.
    private static byte[]? ToRgba(Pfim.IImage image)
    {
        int width = image.Width;
        int height = image.Height;
        int rowBytes = width * 4;
        byte[] pixels = new byte[rowBytes * height];

        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> source = image.Data.AsSpan(y * image.Stride);
            Span<byte> target = pixels.AsSpan(y * rowBytes, rowBytes);

            switch (image.Format)
            {
                case Pfim.ImageFormat.Rgba32:
                    PixelOperations.SwapRedBlue(source[..rowBytes], target);
                    break;

                case Pfim.ImageFormat.Rgb24:
                    PixelOperations.ExpandBgr(source[..(width * 3)], target);
                    break;

                default:
                    return null;
            }
        }

        return pixels;
    }
}
