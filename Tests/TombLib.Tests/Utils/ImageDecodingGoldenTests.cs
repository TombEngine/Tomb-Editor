using System.Text;
using TestSupport;
using TombLib.Imaging;
using TombLib.LevelData;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.Utils;

/// <summary>
/// The pixels that the image decoders of the suite give for a committed corpus of small pictures in every format and variant they read, and for the
/// textures embedded in TombLib, compared with goldens. They say whether another decoder gives the same pixels: run it over the same files with
/// <see cref="ImageCorpus.Dump"/> and compare with the golden of the decoder it replaces.
/// </summary>
/// <remarks>
/// <see cref="ImageC.DecodeTexture"/> reads with <see cref="ImageDecoders"/> alone: the managed decoders of the Toolkit for PNG, BMP, PCX, PSD and TGA
/// and Pfim for DDS, which give the same pixels everywhere, and SkiaSharp for JPEG and GIF, so those goldens are shared.
/// <see cref="ImageC.FromStream"/> uses the same decoders, but reads an RGB PSD with an extra channel through bzPSD and System.Drawing, and on Windows
/// reads a PNG that states its gamma, and every format that no decoder recognizes, through GDI+. System.Drawing is libgdiplus outside Windows. Its
/// results have one golden per platform. A platform without its golden yet reports the test as inconclusive; a run with <c>TE_UPDATE_GOLDENS=1</c> on
/// that platform writes it.
/// </remarks>
[TestClass]
public class ImageDecodingGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "Utils", "Goldens", "ImageCodecs");

    private static readonly string[] s_embeddedTextures = ["Extra.Tr5.pc.png", "Font.pc.png", "pcsky.raw.png"];

    [TestMethod]
    public void TheFormatsThatAreReadInManagedCodeDecodeToThePixelsOfTheGolden()
    {
        string[] files = [.. ImageCorpus.Png, .. ImageCorpus.Bmp, .. ImageCorpus.Pcx, .. ImageCorpus.Psd, .. ImageCorpus.Tga, .. ImageCorpus.Dds];

        Golden.Verify(s_goldenFolder, "Managed", ImageCorpus.Dump(files, ImageC.DecodeTexture));
    }

    [TestMethod]
    public void TheFormatsThatSkiaSharpReadsDecodeToThePixelsOfTheGolden()
        => Golden.Verify(s_goldenFolder, "SkiaSharp", ImageCorpus.Dump([.. ImageCorpus.Jpeg, .. ImageCorpus.Gif], ImageC.DecodeTexture));

    [TestMethod]
    public void TheFormatsThatThePlatformReadsDecodeToThePixelsOfThePlatformGolden()
    {
        string[] files = [.. ImageCorpus.Png, .. ImageCorpus.Bmp, .. ImageCorpus.Pcx, .. ImageCorpus.Psd, .. ImageCorpus.Jpeg, .. ImageCorpus.Gif];

        VerifyForPlatform("Platform", ImageCorpus.Dump(files, ImageC.FromStream));
    }

    // The default font, sky and TR5 extra textures of a level come from embedded PNG files through the managed texture decoder. Reading the same bytes
    // with the decoder of a platform must give these pixels too, so the dump has both paths.
    [TestMethod]
    public void TheEmbeddedTexturesDecodeToThePixelsOfThePlatformGolden()
    {
        var settings = new LevelSettings();
        var text = new StringBuilder();

        text.Append("font (level settings): ").Append(ImageDump.Bands(settings.LoadFontTexture()));
        text.Append("sky (level settings): ").Append(ImageDump.Bands(settings.LoadSkyTexture()));
        text.Append("TR5 extra (level settings): ").Append(ImageDump.Bands(settings.LoadTr5ExtraSprites()));

        foreach (string name in s_embeddedTextures)
        {
            using Stream stream = OpenEmbedded(name);

            text.Append(name).Append(" (stream): ").Append(ImageDump.Bands(ImageC.FromStream(stream)));
        }

        VerifyForPlatform("Embedded", text.ToString());
    }

    [TestMethod]
    public void TheEmbeddedResourcesAreWhatTheGoldenSays()
    {
        var text = new StringBuilder();

        foreach (string name in s_embeddedTextures)
        {
            using Stream stream = OpenEmbedded(name);

            text.Append(name).Append(" (texture decoder): ").Append(ImageDump.Bands(ImageC.DecodeTexture(stream)));
        }

        foreach (string name in new[] { "font.bin", "palette.bin" })
        {
            byte[] bytes = ReadEmbedded(name);

            text.Append(name).Append(": bytes=").Append(bytes.Length).Append(" fnv=").AppendLine(TextChecksum.Of(bytes));
        }

        List<ColorC> palette = LevelSettings.LoadPalette();
        byte[] colors = [.. palette.SelectMany(color => new[] { color.R, color.G, color.B, color.A })];

        text.Append("default palette: colors=").Append(palette.Count).Append(" fnv=").AppendLine(TextChecksum.Of(colors));

        Golden.Verify(s_goldenFolder, "Embedded", text.ToString());
    }

    private static string PlatformName
    {
        get
        {
            if (OperatingSystem.IsWindows())
                return "Windows";

            return OperatingSystem.IsLinux() ? "Linux" : "Other";
        }
    }

    private static void VerifyForPlatform(string caseName, string actual)
    {
        string platformCase = caseName + "." + PlatformName;

        if (!Golden.Updating && !File.Exists(Path.Combine(s_goldenFolder, platformCase + ".txt")))
        {
            Assert.Inconclusive($"There is no golden {platformCase} for this platform yet. Run the test with {Golden.UpdateVariable}=1 on this platform, "
                + "review the file and commit it.");
        }

        Golden.Verify(s_goldenFolder, platformCase, actual);
    }

    private static Stream OpenEmbedded(string name)
        => typeof(ImageC).Assembly.GetManifestResourceStream("TombLib.ResourcesC." + name)
            ?? throw new InvalidOperationException($"TombLib has no embedded resource {name}.");

    private static byte[] ReadEmbedded(string name)
    {
        using Stream stream = OpenEmbedded(name);
        using var memory = new MemoryStream();

        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
