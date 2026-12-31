using System.IO;
using TombLib.IO;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>A whole number in a chunk of its own: the size of the chunk covers the number, so the reader comes to the next chunk.</summary>
[TestClass]
public class ChunkNumberTests
{
    [TestMethod]
    [DataRow(0L)]
    [DataRow(63L)]
    [DataRow(64L)]
    [DataRow(-1L)]
    [DataRow(-64L)]
    [DataRow(-65L)]
    [DataRow(-8192L)]
    [DataRow(-8193L)]
    [DataRow((long)int.MinValue)]
    [DataRow(long.MaxValue)]
    [DataRow(long.MinValue)]
    public void ANumberTakesTheSizeThatItsChunkNames(long value)
    {
        using var stream = new MemoryStream();
        var writer = new BinaryWriterFast(stream);
        LEB128.Write(writer, value);
        writer.Flush();

        Assert.AreEqual(stream.Length, LEB128.GetLength(writer, value));
    }
}
