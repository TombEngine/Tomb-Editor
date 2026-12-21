using System.Text;
using TestSupport;
using TombLib.Utils;

namespace TombLib.Tests.Infrastructure;

/// <summary>
/// The committed corpus of small pictures that the image decoding goldens read (<c>Tests/TombLib.Tests/Utils/ImageCorpus</c>): one pattern of 13 by
/// 10 pixels (16 by 12 for the block-compressed DDS files) in each format and variant that the suite reads textures from. The run-length encoded
/// files (<c>tga-rgba32-rle.tga</c>, <c>psd-rgba8-rle.psd</c>) hold a variant of the pattern with runs of equal pixels, so their pixels differ
/// from the other files on purpose. The goldens hold the pixels that each decoder gives for every file, so another decoder can be run over the
/// same files and compared pixel by pixel.
/// </summary>
internal static class ImageCorpus
{
    /// <summary>Gets the folder of the corpus in the source tree.</summary>
    public static string Folder { get; } = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "Utils", "ImageCorpus");

    /// <summary>Gets the PNG files: 8-bit RGBA and RGB, with and without a gamma chunk, gray, gray with alpha, 16-bit RGB, and a palette with transparency.</summary>
    public static IReadOnlyList<string> Png { get; } =
    [
        "png-rgba8.png", "png-rgb8.png", "png-rgb8-gama45455.png", "png-rgb8-gama100000.png", "png-rgba8-gama100000.png",
        "png-gray8.png", "png-gray-alpha8.png", "png-rgb16.png", "png-palette-trns.png"
    ];

    /// <summary>Gets the TGA files: 24-bit from the bottom, 32-bit from the top, 32-bit run-length encoded, gray, and a palette.</summary>
    public static IReadOnlyList<string> Tga { get; } = ["tga-rgb24.tga", "tga-rgba32-top.tga", "tga-rgba32-rle.tga", "tga-gray8.tga", "tga-palette8.tga"];

    /// <summary>Gets the BMP files: 24-bit from the bottom and from the top, 32-bit with alpha bytes, and a palette.</summary>
    public static IReadOnlyList<string> Bmp { get; } = ["bmp-rgb24.bmp", "bmp-rgb24-top-down.bmp", "bmp-bgra32.bmp", "bmp-palette8.bmp"];

    /// <summary>Gets the PCX files: an 8-bit palette and 24-bit color in three planes, both run-length encoded.</summary>
    public static IReadOnlyList<string> Pcx { get; } = ["pcx-palette8.pcx", "pcx-rgb24.pcx"];

    /// <summary>
    /// Gets the PSD files without layers: raw RGB and run-length encoded RGB with an alpha channel, each with a resolution resource and empty layer
    /// sections as image editors write them, and raw RGB with empty resource and layer sections.
    /// </summary>
    public static IReadOnlyList<string> Psd { get; } = ["psd-rgb8.psd", "psd-rgba8-rle.psd", "psd-rgb8-flat.psd"];

    /// <summary>Gets the DDS files: uncompressed 32-bit and 24-bit, DXT1 with some blocks in the mode with a transparent color, and DXT5.</summary>
    public static IReadOnlyList<string> Dds { get; } = ["dds-bgra8.dds", "dds-bgr8.dds", "dds-dxt1.dds", "dds-dxt5.dds"];

    /// <summary>Gets the JPEG files: baseline with 4:2:0 and 4:4:4 chroma, progressive, and gray.</summary>
    public static IReadOnlyList<string> Jpeg { get; } = ["jpeg-420-q90.jpg", "jpeg-444-q95.jpg", "jpeg-progressive.jpg", "jpeg-gray.jpg"];

    /// <summary>Gets the GIF files: a palette with a transparent index, and an animation of two frames.</summary>
    public static IReadOnlyList<string> Gif { get; } = ["gif-palette-transparent.gif", "gif-animated.gif"];

    /// <summary>Gets every file of the corpus, grouped by format.</summary>
    public static IReadOnlyList<string> All { get; } = [.. Png, .. Tga, .. Bmp, .. Pcx, .. Psd, .. Dds, .. Jpeg, .. Gif];

    /// <summary>
    /// Decodes files of the corpus and writes the pixels of each (see <see cref="ImageDump.Pixels"/>), or the type of the exception when the decoder
    /// cannot read the file.
    /// </summary>
    /// <param name="files">The names of the files, from the lists of this class.</param>
    /// <param name="decode">The decoder; it gets a stream that starts at the first byte of the file.</param>
    public static string Dump(IEnumerable<string> files, Func<Stream, ImageC> decode)
    {
        var text = new StringBuilder();

        foreach (string file in files)
        {
            text.Append(file).Append(": ");

            using var stream = new MemoryStream(File.ReadAllBytes(Path.Combine(Folder, file)), writable: false);

            text.Append(Decode(stream, decode));
        }

        return text.ToString();
    }

    private static string Decode(Stream stream, Func<Stream, ImageC> decode)
    {
        try
        {
            return ImageDump.Pixels(decode(stream));
        }
        catch (Exception exception)
        {
            // A decoder that cannot read a format is a result of the golden, not a failure of the test.
            return "not decoded: " + Describe(exception) + Environment.NewLine;
        }
    }

    // The exceptions of a parallel loop come wrapped, as many as threads failed; only their distinct types say what went wrong.
    private static string Describe(Exception exception)
    {
        if (exception is not AggregateException aggregate)
            return exception.GetType().FullName ?? exception.GetType().Name;

        IEnumerable<string> inner = aggregate.Flatten().InnerExceptions.Select(Describe).Distinct().Order(StringComparer.Ordinal);

        return aggregate.GetType().FullName + " (" + string.Join(", ", inner) + ")";
    }
}
