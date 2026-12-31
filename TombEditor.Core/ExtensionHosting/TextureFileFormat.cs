using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Bmp;
using Nickelony.Toolkit.Imaging.Png;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using TombLib.Imaging;
using TombLib.Utils;

namespace TombEditor.ExtensionHosting;

/// <summary>
/// Tells whether a texture file can be written anew with every pixel as it was. The files that the editor writes have 8 bits for each color, no gamma, and in a BMP file no transparency.
/// </summary>
internal static class TextureFileFormat
{
    private const int BitsPerColor = 8;

    // The signature of a PNG file, the frame of its first chunk and the size of the picture come before it.
    private const int PngDepthOffset = 24;

    // The first bitmaps have a header of 12 bytes, and at most 8 bits for each color.
    private const int BmpHeaderSizeOffset = 14;
    private const int BmpInfoHeaderBytes = 40;
    private const int BmpDepthOffset = 28;
    private const int BmpCompressionOffset = 30;
    private const int BmpMasksOffset = 54;
    private const int BmpMaskCount = 3;

    // The compressions that say with masks where the colors are in a pixel: BI_BITFIELDS and BI_ALPHABITFIELDS.
    private const uint BmpBitFields = 3;
    private const uint BmpAlphaBitFields = 6;

    /// <summary>
    /// Tells whether nothing of the pixels of a file is lost when the picture is written as the editor has read it.
    /// </summary>
    /// <param name="content">The content of the file, which the editor can read.</param>
    /// <param name="picture">The picture that the editor reads from it.</param>
    /// <returns><see langword="false"/> for finer colors, for values that the gamma of the file changed, for transparency that the editor leaves out, and for a file that is neither PNG nor BMP whatever its name.</returns>
    public static bool KeepsPixels(ReadOnlySpan<byte> content, ImageC picture)
    {
        if (PngCodec.CanDecode(content))
            return content[PngDepthOffset] <= BitsPerColor && HasValuesOfFile(content, picture);

        return BmpDecoder.Instance.CanDecode(content) && !HasFineColors(content) && !HidesTransparency(content);
    }

    // Windows applies the gamma that a PNG file states, and the values of the file are gone then.
    private static bool HasValuesOfFile(ReadOnlySpan<byte> content, ImageC picture)
        => ImageC.DecodeTexture(new MemoryStream(content.ToArray())).ToByteArray().AsSpan().SequenceEqual(picture.ToByteArray());

    private static bool HasFineColors(ReadOnlySpan<byte> content)
    {
        if (BinaryPrimitives.ReadUInt32LittleEndian(content[BmpHeaderSizeOffset..]) < BmpInfoHeaderBytes)
            return false;

        if (content.Length < BmpMasksOffset + (BmpMaskCount * sizeof(uint)) || BinaryPrimitives.ReadUInt32LittleEndian(content[BmpCompressionOffset..]) is not (BmpBitFields or BmpAlphaBitFields))
            return BinaryPrimitives.ReadUInt16LittleEndian(content[BmpDepthOffset..]) > BitsPerColor * ImageC.PixelSize;

        for (int i = 0; i < BmpMaskCount; i++)
        {
            if (BitOperations.PopCount(BinaryPrimitives.ReadUInt32LittleEndian(content[(BmpMasksOffset + (i * sizeof(uint)))..])) > BitsPerColor)
                return true;
        }

        return false;
    }

    // Some programs keep transparency in the fourth byte of the pixels and do not say so in the header. The level shows such a picture as opaque.
    private static bool HidesTransparency(ReadOnlySpan<byte> content)
        => !BmpDecoder.StatesAlpha(content) && BmpCodec.Decode(content, ImageDecoders.Options).Image is RasterImage image && !PixelOperations.IsOpaque(image.Pixels.Span);
}
