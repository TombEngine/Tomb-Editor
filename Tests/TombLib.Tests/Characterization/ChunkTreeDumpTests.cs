using System.IO;
using System.Text.RegularExpressions;
using TestSupport;
using TombLib.IO;
using TombLib.LevelData;
using TombLib.LevelData.IO;
using TombLib.Utils;

namespace TombLib.Tests.Characterization;

/// <summary>
/// The chunk tree dump that the goldens of the chunk file formats are made of. It must account for every byte of a file in the line of the chunk that
/// holds it, so that a changed byte shows where it is, and it must not depend on the compression of the file.
/// </summary>
[TestClass]
public class ChunkTreeDumpTests
{
    private static readonly byte[] s_magic = "TEST"u8.ToArray();
    private static readonly ChunkId s_name = ChunkId.FromString("TsName");
    private static readonly ChunkId s_room = ChunkId.FromString("TsRoom");
    private static readonly ChunkId s_sector = ChunkId.FromString("TsSector");
    private static readonly ChunkId s_blob = ChunkId.FromString("TsBlob");
    private static readonly HashSet<ChunkId> s_knownIds = [s_name, s_room, s_sector, s_blob];

    [TestMethod]
    public void AChangedByteChangesOnlyTheLineOfTheChunkThatHoldsIt()
    {
        string[] original = Dump(Write(sectorValue: 7));
        string[] changed = Dump(Write(sectorValue: 8));
        int[] differing = Enumerable.Range(0, original.Length).Where(line => original[line] != changed[line]).ToArray();

        Assert.AreEqual(original.Length, changed.Length, "The tree has the same shape.");
        Assert.AreEqual(1, differing.Length, "Exactly one line differs:" + Environment.NewLine + LineDiff.Describe(string.Join("\n", original), string.Join("\n", changed)));
        StringAssert.StartsWith(original[differing[0]], "    TsSector size=", "The differing line is the sector inside the room, below the head of the room.");
    }

    [TestMethod]
    public void ACompressedFileHasTheTreeOfTheSameUncompressedFile()
    {
        byte[] file = Write(sectorValue: 7);
        string[] plain = Dump(file);
        string[] compressed = Dump(Compress(file));

        StringAssert.Contains(plain[0], "compressed=no");
        StringAssert.Contains(compressed[0], "compressed=yes");
        CollectionAssert.AreEqual(plain[1..], compressed[1..]);
    }

    [TestMethod]
    public void AParentWithAHeadShowsItsChildren_AndBytesThatOnlyLookLikeChunksStayALeaf()
    {
        string[] lines = Dump(Write(sectorValue: 7));

        CollectionAssert.AreEqual(
            new[] { "chunks", "TsName", "TsRoom", "  TsName", "  TsBlob", "  TsRoom", "    TsSector", "end" },
            lines.Select(line => Regex.Match(line, "^ *[^ ]+").Value).ToArray(),
            "The ids by depth:" + Environment.NewLine + string.Join(Environment.NewLine, lines));
        StringAssert.Contains(lines[2], " head=", "The room starts with its index before its children.");
        StringAssert.Contains(lines[4], " data=", "A blob whose bytes end like a chunk stream of an unknown id is a leaf.");
        StringAssert.Contains(lines[^1], "end at=", "The walk ends at the end mark of the file.");
        Assert.IsFalse(lines[^1].Contains("trailing", StringComparison.Ordinal), "No byte is left after the end mark.");
    }

    [TestMethod]
    public void TheSavedFixtureLevelDumpsAsAFullTreeOfKnownChunks()
    {
        (Level level, _) = FixtureLevel.CreateLevel(FixtureKind.TombEngine);
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        string[] lines = ChunkTreeDump.Create(stream.ToArray(), Prj2Chunks.MagicNumber, Prj2Chunks.ChunkList)
            .TrimEnd('\n', '\r').Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        string dump = string.Join(Environment.NewLine, lines);

        Assert.IsFalse(lines.Any(line => line.Contains(" unknown", StringComparison.Ordinal)), "Every chunk of a saved level is one PRJ2 declares:" + Environment.NewLine + dump);
        StringAssert.StartsWith(lines[^1], "end at=", "The walk ends at the end mark of the file.");
        Assert.IsFalse(lines[^1].Contains("trailing", StringComparison.Ordinal), "No byte is left after the end mark.");

        // The rooms, each room and its sectors are parents, so a changed sector shows below the room that holds it.
        int rooms = Array.FindIndex(lines, line => line.StartsWith("TeRooms size=", StringComparison.Ordinal));
        int room = Array.FindIndex(lines, line => line.StartsWith("  TeRoom size=", StringComparison.Ordinal));
        int sectors = Array.FindIndex(lines, line => line.StartsWith("    TeSecs size=", StringComparison.Ordinal));

        Assert.IsTrue(rooms >= 0 && room > rooms && sectors > room, "The rooms, a room and its sectors nest in that order:" + Environment.NewLine + dump);
        Assert.IsTrue(lines[sectors + 1].StartsWith("      ", StringComparison.Ordinal), "The sectors chunk has children:" + Environment.NewLine + dump);
    }

    private static string[] Dump(byte[] file)
        => ChunkTreeDump.Create(file, s_magic, s_knownIds).TrimEnd('\n', '\r').Split('\n').Select(line => line.TrimEnd('\r')).ToArray();

    /// <summary>Writes a small chunk file: a name, then a room with an index before its children, which are a name, a blob and a nested room with one sector.</summary>
    private static byte[] Write(int sectorValue)
    {
        using var stream = new MemoryStream();

        using (var writer = new ChunkWriter(s_magic, stream))
        {
            writer.WriteChunkString(s_name, "level");
            writer.WriteChunkWithChildren(s_room, () =>
            {
                LEB128.Write(writer.Raw, 3);
                writer.WriteChunkString(s_name, "outer");

                // Bytes that end like a chunk stream, but of an id the format does not know.
                using (writer.WriteChunk(s_blob))
                {
                    ChunkId.FromString("XxOther").ToStream(writer.Raw);
                    LEB128.Write(writer.Raw, 0);
                    writer.Raw.Write((byte)0);
                }

                writer.WriteChunkWithChildren(s_room, () => writer.WriteChunkInt(s_sector, sectorValue));
            });
            writer.WriteChunkEnd();
        }

        return stream.ToArray();
    }

    /// <summary>Turns an uncompressed chunk file into the compressed form that <see cref="ChunkReader"/> reads: the flag in the version, the size, then the deflated chunks.</summary>
    private static byte[] Compress(byte[] file)
    {
        byte[] chunks = ZLib.CompressData(file[(s_magic.Length + sizeof(uint))..]);
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);

        writer.Write(s_magic);
        writer.Write(0x80000000u);
        writer.Write(chunks.Length);
        writer.Write(chunks);
        writer.Flush();

        return stream.ToArray();
    }
}
