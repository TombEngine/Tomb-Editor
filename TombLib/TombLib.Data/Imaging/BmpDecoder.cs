#nullable enable

using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Bmp;
using System;
using System.Buffers.Binary;

namespace TombLib.Imaging;

/// <summary>
/// Reads BMP files with the Toolkit decoder, with the alpha rule of the suite: a bitmap has transparency only when it is 32-bit and its header (a V4 or
/// V5 header, 108 or 124 bytes) states an alpha mask. Every other bitmap is opaque.
/// </summary>
/// <remarks>
/// The fourth byte of a 32-bit bitmap without an alpha mask is unused by the format, and old tools often leave anything in it. The Toolkit decoder takes
/// that byte as alpha where some pixel has one above zero; GDI+, which read BMP files on Windows before, ignores it. Tomb Editor, WadTool and the Game
/// page of TombIDE therefore make such a bitmap opaque, so the same file looks the same in each tool.
/// </remarks>
public sealed class BmpDecoder : IImageDecoder
{
    // The file header is 14 bytes; the information header that follows holds its size at 0, the depth at 14 and, in a V4 or V5 header, the alpha mask
    // at 52.
    private const int FileHeaderBytes = 14;
    private const int AlphaMaskHeaderBytes = 108;

    private BmpDecoder() { }

    /// <summary>Gets the decoder.</summary>
    public static IImageDecoder Instance { get; } = new BmpDecoder();

    /// <inheritdoc/>
    public int MinHeaderBytes => BmpCodec.MinHeaderBytes;

    /// <inheritdoc/>
    public bool CanDecode(ReadOnlySpan<byte> data)
        => BmpCodec.CanDecode(data);

    /// <summary>Tells whether a BMP file has transparency by the rule of the suite: it is 32-bit and its V4 or V5 header states an alpha mask.</summary>
    /// <param name="data">The content of the file, or its beginning up to the end of the information header.</param>
    /// <returns><see langword="true"/> when the alpha byte of the pixels is transparency; <see langword="false"/> when the bitmap is opaque.</returns>
    public static bool StatesAlpha(ReadOnlySpan<byte> data)
    {
        if (data.Length < FileHeaderBytes + 56)
            return false;

        ReadOnlySpan<byte> header = data[FileHeaderBytes..];

        return BinaryPrimitives.ReadInt32LittleEndian(header) >= AlphaMaskHeaderBytes
            && BinaryPrimitives.ReadUInt16LittleEndian(header[14..]) == 32
            && BinaryPrimitives.ReadUInt32LittleEndian(header[52..]) != 0;
    }

    /// <inheritdoc/>
    public ImageDecodeResult Decode(ReadOnlySpan<byte> data, ImageDecodeOptions options)
    {
        ImageDecodeResult decoded = BmpCodec.Decode(data, options);

        if (!decoded.Succeeded || decoded.Image is not RasterImage image || StatesAlpha(data) || PixelOperations.IsOpaque(image.Pixels.Span))
            return decoded;

        byte[] pixels = image.Pixels.ToArray();

        for (int i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;

        return ImageDecodeResult.FromImage(new RasterImage(image.Width, image.Height, pixels));
    }
}
