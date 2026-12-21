using TestSupport;
using TombLib.Imaging;
using TombLib.Tests.Infrastructure;
using TombLib.Utils;

namespace TombLib.Tests.Utils;

/// <summary>
/// The pixels that the image decoders which call a native library give for the committed corpus of <see cref="ImageCorpus"/>, compared with
/// goldens: SkiaSharp for JPEG and GIF, and the decoders of the platform that <see cref="ImageC.FromStream"/> falls back to. The managed decoders
/// are compared in <see cref="ImageDecodingGoldenTests"/>.
/// </summary>
/// <remarks>
/// <see cref="ImageC.DecodeTexture"/> reads JPEG and GIF with <see cref="SkiaImageDecoder"/>, which gives the same pixels everywhere, so that golden is
/// shared. <see cref="ImageC.FromStream"/> uses the same decoders, but reads an RGB PSD with an extra channel through bzPSD and System.Drawing, and on
/// Windows reads a PNG that states its gamma, and every format that no decoder recognizes, through GDI+. System.Drawing is libgdiplus outside Windows.
/// Its results have one golden per platform. A platform without its golden yet reports the test as inconclusive; a run with
/// <c>TE_UPDATE_GOLDENS=1</c> on that platform writes it.
/// </remarks>
[TestClass]
public class NativeImageDecodingGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "Utils", "Goldens", "ImageCodecs");

    // TombLib adds the SkiaSharp decoder when its code first runs; these tests may touch nothing but TombLib.Data before they decode.
    [ClassInitialize]
    public static void AddTheSkiaSharpDecoder(TestContext context)
        => ImageDecoders.Add(SkiaImageDecoder.Instance);

    [TestMethod]
    public void TheFormatsThatSkiaSharpReadsDecodeToThePixelsOfTheGolden()
        => Golden.Verify(s_goldenFolder, "SkiaSharp", ImageCorpus.Dump([.. ImageCorpus.Jpeg, .. ImageCorpus.Gif], ImageC.DecodeTexture));

    [TestMethod]
    public void TheFormatsThatThePlatformReadsDecodeToThePixelsOfThePlatformGolden()
    {
        string[] files = [.. ImageCorpus.Png, .. ImageCorpus.Bmp, .. ImageCorpus.Pcx, .. ImageCorpus.Psd, .. ImageCorpus.Jpeg, .. ImageCorpus.Gif];

        Golden.VerifyForPlatform(s_goldenFolder, "Platform", ImageCorpus.Dump(files, ImageC.FromStream));
    }
}
