using System.IO;
using System.Text;
using TestSupport;
using TombLib.IO;
using TombLib.Wad;

namespace TombLib.Data.Tests.Wad;

/// <summary>
/// The WAD2 files of the fixture wad and of the TombEngine wad that ships with the editors, compared with goldens: what a load gives (the text dump of the
/// wad), the bytes the writer makes (length, checksum and the chunk tree), and whether loading and saving those bytes again gives the same bytes. Every wad
/// that WadTool saves and every level that uses a wad goes through this code, so any change to the bytes or to what survives a round trip has to be a
/// deliberate one.
/// </summary>
/// <remarks>
/// <para>
/// A new wad takes the current time as its time stamp, and the writer stores it; the tests pin it before they save the fixture wad, and before the chunk
/// tree of a save is compared. A wad is read with <see cref="Wad2Loader.LoadFromStream"/>, which keeps the stamp stored in the file
/// (<see cref="Wad2Loader.LoadFromFile"/> takes the time of the file when the wad has none), so the shipped wad saved with its own stamp is comparable with
/// its file.
/// </para>
/// <para>
/// The writer stores the path of a texture file relative to the folder of the file that <see cref="Wad2Writer.SaveToFile"/> wrote last in the process, even
/// when it writes to a stream. The textures of these wads have no file, so their bytes do not depend on that; the tests check it.
/// </para>
/// </remarks>
[TestClass]
public class Wad2GoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "Wad", "Goldens");
    private static readonly string s_tombEngineWad = Path.Combine(Golden.RepositoryRoot, "TombEditor", "Resources", "assets", "Wads", "TombEngine.wad2");
    private static readonly DateTime s_pinnedTimestamp = new(2024, 5, 17, 13, 45, 30);
    private static readonly IReadOnlySet<ChunkId> s_knownIds = ChunkTreeDump.IdsOf(typeof(Wad2Chunks));

    [TestMethod]
    public void TheSavedFixtureWadIsWhatTheGoldenSays_AndLoadsAndSavesAgainUnchanged()
    {
        Wad2 wad = WadFixture.Create();

        wad.Timestamp = s_pinnedTimestamp;

        string source = WadTextDump.Dump(wad);
        byte[] file = Save(wad);

        CollectionAssert.AreEqual(file, Save(wad), "Saving the same wad twice gives the same bytes.");

        var text = new StringBuilder();

        text.Append("load: the wad dump changes (- saved wad, + loaded wad)\n");
        AppendDifference(text, source, WadTextDump.Dump(Load(file)));
        text.Append(DescribeFile(file, maxDepth: null));

        Golden.Verify(s_goldenFolder, "Wad2.Fixture", text.ToString());
    }

    [TestMethod]
    public void TheTombEngineWadLoadsAndSavesAsTheGoldenSays()
    {
        byte[] shipped = File.ReadAllBytes(s_tombEngineWad);
        Wad2 wad = Load(shipped);

        Assert.IsFalse(wad.HasUnknownData, "Every chunk of the wad is one the format declares.");

        byte[] file = Save(wad);
        var text = new StringBuilder();

        text.Append(WadTextDump.Dump(wad));
        text.Append('\n');
        text.Append("save of the shipped wad, with the time stamp it stores: ");

        if (file.AsSpan().SequenceEqual(shipped))
        {
            text.Append("the same bytes\n");
        }
        else
        {
            text.Append("the chunk tree changes\n");
            AppendDifference(text, Tree(shipped, maxDepth: 1), Tree(file, maxDepth: 1));
        }

        wad.Timestamp = s_pinnedTimestamp;

        // Each texture, sprite, moveable and static is one line: a changed object shows which one it is, and the dump above shows what changed in it.
        text.Append(DescribeFile(Save(wad), maxDepth: 1));

        Golden.Verify(s_goldenFolder, "Wad2.TombEngine", text.ToString());
    }

    /// <summary>Describes the bytes of a saved wad and whether loading and saving them again gives the same bytes.</summary>
    private static string DescribeFile(byte[] file, int? maxDepth)
    {
        string tree = Tree(file, maxDepth);
        Wad2 loaded = Load(file);

        Assert.AreEqual(s_pinnedTimestamp, loaded.Timestamp, "The time stamp is stored to the second.");

        byte[] resaved = Save(loaded);
        var text = new StringBuilder();

        Assert.IsFalse(tree.Contains(" unknown", StringComparison.Ordinal), "Every chunk the writer makes is one the format declares:" + Environment.NewLine + tree);

        text.Append("file length=").Append(Invariant.I(file.Length)).Append(" fnv=").Append(TextChecksum.Of(file)).Append('\n');
        text.Append(tree);
        text.Append("save of the loaded wad: ");

        if (resaved.AsSpan().SequenceEqual(file))
        {
            text.Append("the same bytes\n");
        }
        else
        {
            text.Append("length=").Append(Invariant.I(resaved.Length)).Append(" fnv=").Append(TextChecksum.Of(resaved)).Append(", the chunk tree changes\n");
            AppendDifference(text, tree, Tree(resaved, maxDepth));
        }

        return text.ToString();
    }

    private static void AppendDifference(StringBuilder text, string before, string after)
    {
        List<string> lines = LineDiff.Compare(before, after);

        if (lines.Count == 0)
            text.Append("  none\n");

        foreach (string line in lines)
            text.Append("  ").Append(line).Append('\n');
    }

    private static byte[] Save(Wad2 wad)
    {
        Assert.IsTrue(wad.MeshTexturesUnique.All(texture => string.IsNullOrEmpty(texture.Image.FileName)),
            "No texture of the wad has a file, so the bytes do not depend on the file the writer saved last.");

        using var stream = new MemoryStream();

        Wad2Writer.SaveToStream(wad, stream);

        return stream.ToArray();
    }

    private static Wad2 Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Wad2Loader.LoadFromStream(stream, string.Empty);
    }

    private static string Tree(byte[] file, int? maxDepth)
        => ChunkTreeDump.Create(file, Wad2Chunks.MagicNumber, s_knownIds, maxDepth);
}
