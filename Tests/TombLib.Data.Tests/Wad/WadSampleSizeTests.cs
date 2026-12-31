using System.IO;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>
/// The warning about a sound that is too long measures the sound as it goes into the level. The conversion belongs to Windows, so the tests with a file say nothing where it is missing.
/// </summary>
[TestClass]
public sealed class WadSampleSizeTests
{
    private const int HeaderSize = 44;

    [ClassInitialize]
    public static void LoadCatalogs(TestContext context)
        => CatalogSetup.EnsureLoaded();

    [TestMethod]
    [DataRow(TRVersion.Game.TR4)]
    [DataRow(TRVersion.Game.TRNG)]
    [DataRow(TRVersion.Game.TRNGCE)]
    public void AShortFileThatBecomesLongInTheLevel_IsAWarning(TRVersion.Game version)
    {
        // 20 seconds at 11 kHz and 8 bits are 220,544 bytes, and four times as much at 22 kHz and 16 bits.
        (WadSample sample, IReadOnlyList<string> warnings) = Convert(version, rate: 11025, bits: 8, channels: 1, seconds: 20);

        Assert.IsTrue(sample.Data.Length > 800_000, $"The sample has {sample.Data.Length} bytes.");
        StringAssert.Contains(warnings.Single(), "is more than 256 kbytes long after its conversion.");
    }

    [TestMethod]
    [DataRow(220_544, 882_044, "Sample a.wav is more than 256 kbytes long after its conversion. It may be too big for this game version, crashes may occur.")]
    [DataRow(882_044, 882_044, "Sample a.wav is more than 256 kbytes long. It may be too big for this game version, crashes may occur.")]
    [DataRow(576_044, 132_344, null)]
    [DataRow(262_144, 262_144, null)]
    public void TheWarningMeasuresTheConvertedSample(int fileLength, int length, string? expected)
        => Assert.AreEqual(expected, WadSample.DescribeLongSample("a.wav", fileLength, length, 256 * 1024));

    [TestMethod]
    public void ALongFileThatBecomesShortInTheLevel_IsNoWarning()
    {
        (WadSample sample, IReadOnlyList<string> warnings) = Convert(TRVersion.Game.TR4, rate: 48000, bits: 16, channels: 2, seconds: 3);

        Assert.IsTrue(sample.Data.Length < 256 * 1024, $"The sample has {sample.Data.Length} bytes.");
        Assert.AreEqual(0, warnings.Count, string.Join(" ", warnings));
    }

    private static (WadSample Sample, IReadOnlyList<string> Warnings) Convert(TRVersion.Game version, int rate, int bits, int channels, int seconds)
    {
        string folder = Directory.CreateTempSubdirectory("te-sample-").FullName;

        try
        {
            File.WriteAllBytes(Path.Combine(folder, "sample.wav"), Wave(rate, bits, channels, seconds));

            var settings = new LevelSettings { GameVersion = version };
            settings.WadSoundPaths.Clear();
            settings.WadSoundPaths.Add(new WadSoundPath(folder));

            var reporter = new CollectingProgressReporter();
            WadSample sample = WadSample.CompileSamples([new WadSoundInfo(1) { Samples = [new WadSample("sample.wav")] }], settings, false, reporter)[0];

            if (ReferenceEquals(sample, WadSample.NullSample))
                Assert.Inconclusive("This system has no conversion for sounds.");

            return (sample, reporter.Warnings);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static byte[] Wave(int rate, int bits, int channels, int seconds)
    {
        int blockSize = bits / 8 * channels;
        int length = rate * blockSize * seconds;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write("RIFF"u8);
        writer.Write(HeaderSize - 8 + length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(rate);
        writer.Write(rate * blockSize);
        writer.Write((short)blockSize);
        writer.Write((short)bits);
        writer.Write("data"u8);
        writer.Write(length);
        writer.Write(new byte[length]);

        return stream.ToArray();
    }
}
