using System.Text;

namespace TombLib.Tests.LevelData.Compilers;

/// <summary>Reads the chunks that a TRNG level has behind the data of the original engine. The last eight bytes of the file say where they begin.</summary>
internal static class NgHeaderChunks
{
    private const int EndSize = 8;
    private const int SignatureSize = 2;

    /// <summary>Gets the words of a chunk without its size and its tag.</summary>
    /// <param name="file">The bytes of the level file.</param>
    /// <param name="tag">The tag of the chunk.</param>
    /// <returns>The words, or an empty array when the file has no such chunk.</returns>
    public static ushort[] Find(byte[] file, ushort tag)
    {
        Assert.AreEqual("NGLE", Encoding.ASCII.GetString(file, file.Length - EndSize, 4));

        int position = file.Length - BitConverter.ToInt32(file, file.Length - 4);
        Assert.AreEqual("NG", Encoding.ASCII.GetString(file, position, SignatureSize));
        position += SignatureSize;

        while (BitConverter.ToUInt16(file, position) is var size && size != 0)
        {
            if (BitConverter.ToUInt16(file, position + 2) == tag)
                return [.. Enumerable.Range(2, size - 2).Select(index => BitConverter.ToUInt16(file, position + (index * 2)))];

            position += size * 2;
        }

        return [];
    }
}
