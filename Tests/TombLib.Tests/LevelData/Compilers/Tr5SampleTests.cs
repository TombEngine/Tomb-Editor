using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.Wad;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>
/// The samples in a TR5 level: each one is packed as MS-ADPCM and stands behind its two sizes. The codec belongs to Windows, so its bytes are not compared, and without it the test only sees that
/// the compiler asks for it.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class Tr5SampleTests
{
    private const ushort MsAdpcm = 2;

    [TestMethod]
    public void ASampleOfTr5_IsPackedAndStandsBehindItsTwoSizes()
    {
        Level level = CompileLevels.Build("Objects", TRVersion.Game.TR5);
        byte[] samples = [];
        string missingCodec = string.Empty;

        CompiledLevel.Compile(level, compiler =>
        {
            CompileLevels.AddSound(level, level.Settings.GameDirectory, alsoForTr5: true);
            _ = CompilerStateText.Call(compiler, "PrepareSoundsData");

            try
            {
                samples = CompilerStateText.Written(writer => CompilerStateText.Call(compiler, "WriteSoundData", writer));
            }
            catch (AggregateException exception)
            {
                missingCodec = exception.ToString();
            }

            return string.Empty;
        });

        if (missingCodec.Length > 0)
        {
            StringAssert.Contains(missingCodec, nameof(WadSample.CompressToMsAdpcm), "Only the packing of a sample may fail here.");
            return;
        }

        using var reader = new BinaryReader(new MemoryStream(samples));

        Assert.AreEqual(1u, reader.ReadUInt32(), "The level has one sample.");

        uint unpackedSize = reader.ReadUInt32();
        uint packedSize = reader.ReadUInt32();
        byte[] sample = reader.ReadBytes((int)packedSize);

        Assert.AreEqual(samples.Length, reader.BaseStream.Position, "Nothing follows the sample.");
        Assert.IsTrue(packedSize < unpackedSize, $"A sample of {unpackedSize} bytes is packed to {packedSize}.");
        Assert.AreEqual("RIFF", Encoding.ASCII.GetString(sample, 0, 4));
        Assert.AreEqual("fmt ", Encoding.ASCII.GetString(sample, 12, 4));
        Assert.AreEqual(MsAdpcm, BitConverter.ToUInt16(sample, 20));
    }
}
