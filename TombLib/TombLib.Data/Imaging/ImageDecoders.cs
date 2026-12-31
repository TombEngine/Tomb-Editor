#nullable enable

using Nickelony.Toolkit.Imaging;
using Nickelony.Toolkit.Imaging.Pcx;
using Nickelony.Toolkit.Imaging.Png;
using Nickelony.Toolkit.Imaging.Psd;
using Nickelony.Toolkit.Imaging.Tga;
using System;
using System.Collections.Generic;
using System.Threading;

namespace TombLib.Imaging;

/// <summary>
/// The decoders that image files are read with, by the format of their data: the first decoder that recognizes the data decodes it.
/// </summary>
/// <remarks>
/// <para>
/// PNG, BMP, PCX, PSD and TGA are read by the managed decoders of the Toolkit, and DDS by Pfim, so these formats give the same pixels on every
/// platform and need no native library. Reading level and wad files therefore needs no native library either. BMP goes through
/// <see cref="BmpDecoder"/>, which keeps the alpha of a bitmap only where its header states an alpha mask.
/// </para>
/// <para>
/// The formats that a native library reads, JPEG and GIF, come from the image layer in the TombLib assembly, which adds its decoders with
/// <see cref="Add"/> before any of its code runs; a program that uses this library alone does not read them. The decoders with a signature are tried
/// first; PCX and TGA, which are told by a few header values only, are tried last, after the added ones.
/// </para>
/// </remarks>
public static class ImageDecoders
{
    private static readonly IImageDecoder[] s_withSignature = [PngCodec.Instance, BmpDecoder.Instance, PsdDecoder.Instance, DdsDecoder.Instance];
    private static readonly IImageDecoder[] s_byHeaderValues = [PcxCodec.Instance, TgaCodec.Instance];
    private static readonly object s_addLock = new();

    private static IImageDecoder[] s_added = [];
    private static IImageDecoder[] s_all = [.. s_withSignature, .. s_byHeaderValues];

    /// <summary>
    /// Gets the bounds of a decode: an image may have the largest size that the decoders read, 16384 pixels on each side, as textures that large
    /// are legal.
    /// </summary>
    public static ImageDecodeOptions Options { get; } = new() { MaxPixels = RasterImage.MaxSize * RasterImage.MaxSize };

    /// <summary>Gets the decoders in the order they are tried.</summary>
    public static IReadOnlyList<IImageDecoder> All => Volatile.Read(ref s_all);

    /// <summary>
    /// Adds a decoder for a format that the built-in decoders do not read. It is tried after the built-in decoders that recognize a signature and
    /// before PCX and TGA, so it must recognize its own format by a signature too. Adding a decoder twice adds it once.
    /// </summary>
    /// <param name="decoder">The decoder.</param>
    public static void Add(IImageDecoder decoder)
    {
        lock (s_addLock)
        {
            if (Array.IndexOf(s_added, decoder) >= 0)
                return;

            s_added = [.. s_added, decoder];

            IImageDecoder[] all = [.. s_withSignature, .. s_added, .. s_byHeaderValues];
            Volatile.Write(ref s_all, all);
        }
    }

    /// <summary>Decodes an image file with the first decoder that recognizes it, within <see cref="Options"/>.</summary>
    /// <param name="data">The complete content of the file.</param>
    /// <returns>
    /// The image, or the outcome that says why there is none; <see cref="ImageDecodeOutcome.Unrecognized"/> when no decoder recognizes the data.
    /// </returns>
    /// <exception cref="System.IO.InvalidDataException">The decoder that recognizes the file finds it damaged.</exception>
    public static ImageDecodeResult Decode(ReadOnlySpan<byte> data)
        => ImageDecoderOperations.Decode(All, data, Options);
}
