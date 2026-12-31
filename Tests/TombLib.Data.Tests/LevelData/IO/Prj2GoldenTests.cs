using System.IO;
using System.Text;
using System.Threading;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.IO;

namespace TombLib.Data.Tests.LevelData.IO;

/// <summary>
/// The PRJ2 file of the fixture level in every game version, compared with goldens: the bytes the writer makes (length, checksum and the chunk tree),
/// what a load of those bytes changes in the level, whether saving the loaded level gives the same bytes, what reading only the settings gives, and what
/// the clipboard format (only some objects with the settings they use) writes and reads back. Every level the editors save goes through this code, so
/// any change to the bytes or to what survives a round trip has to be a deliberate one.
/// </summary>
/// <remarks>
/// <para>
/// The default settings of a new level hold paths built with the separator of the platform (the game folder, the level file, the executable, the Lua
/// script and the sample folders). The tests write them with the Windows separator before saving, so the bytes and the goldens are the same on every
/// platform; on Windows that changes nothing.
/// </para>
/// <para>
/// The level is saved to and loaded from memory under the file name <see cref="FileName"/>, which the loader keeps as the path of the level. A level is
/// loaded with the settings the editor opens a level with, and the objects with the settings of the editor's clipboard. The fixture refers to no wad and
/// no sound catalog, and its texture and imported geometry name files that do not exist, so a load reads no file.
/// </para>
/// </remarks>
[TestClass]
public class Prj2GoldenTests
{
    private const string FileName = "fixture.prj2";

    // The sectors and the objects of a room are the deepest chunks shown, one line each; deeper chunks are part of their checksum.
    private const int TreeDepth = 3;

    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "IO", "Goldens");

    private static readonly MovementProfile s_measuredProfile = new(
        StepHeight: 320,
        ClimbHeight: 1536,
        CrawlHeight: 384,
        Headroom: 768,
        SwimHeight: 420,
        SafeDropHeight: 2048,
        WaterExitHeight: 400,
        LandingGap: 1.75f,
        GrabGap: 3.15f,
        JumpLandingRise: 128,
        JumpGrabRise: 640,
        RopeGap: 3.5f,
        PoleGap: 1.25f);

    public static IEnumerable<object[]> Versions
        => Enum.GetValues<TRVersion.Game>().Select(version => new object[] { version });

    [TestMethod]
    [DynamicData(nameof(Versions), DynamicDataSourceType.Property)]
    public void TheSavedFixtureLevelOfEveryGameVersionIsWhatTheGoldenSays(TRVersion.Game version)
        => Golden.Verify(s_goldenFolder, "Prj2." + version, DescribeRoundTrip(CreateFixture(version)));

    [TestMethod]
    public void AChangedMovementProfileIsSavedInItsOwnChunk_AsTheGoldenSays()
    {
        Level level = CreateFixture(TRVersion.Game.TombEngine);

        level.Settings.MovementProfile = s_measuredProfile;

        Golden.Verify(s_goldenFolder, "Prj2.TombEngine.MovementProfile", DescribeRoundTrip(level));
    }

    [TestMethod]
    [DynamicData(nameof(Versions), DynamicDataSourceType.Property)]
    public void TheObjectsOfARoomSavedAloneAreWhatTheGoldenSays(TRVersion.Game version)
    {
        Level level = CreateFixture(version);

        // The position-based objects of one room, which the editor's clipboard holds as one object group.
        Room hall = level.Rooms[FixtureLevel.HallSlot];

        Golden.Verify(s_goldenFolder, "Prj2Objects." + version, DescribeObjectsRoundTrip(level, hall.Objects));
    }

    /// <summary>Saves a level twice, loads it, reads only its settings and saves the loaded level, and describes each step.</summary>
    private static string DescribeRoundTrip(Level level)
    {
        string source = LevelTextDump.Create(level);
        byte[] file = Save(level);

        CollectionAssert.AreEqual(file, Save(level), "Saving the same level twice gives the same bytes.");
        Assert.AreEqual(source, LevelTextDump.Create(level), "Saving does not change the level.");

        Level loaded = Load(file);
        string loadedDump = LevelTextDump.Create(loaded);
        byte[] resaved = Save(loaded);
        string tree = Tree(file, TreeDepth);
        var text = new StringBuilder();

        text.Append("file length=").Append(Invariant.I(file.Length)).Append(" fnv=").Append(TextChecksum.Of(file)).Append('\n');
        text.Append(tree);
        text.Append('\n');

        text.Append("load: the level dump changes (- saved level, + loaded level)\n");
        AppendDifference(text, source, loadedDump);

        text.Append("save of the loaded level: ");

        if (resaved.AsSpan().SequenceEqual(file))
        {
            text.Append("the same bytes\n");
        }
        else
        {
            text.Append("length=").Append(Invariant.I(resaved.Length)).Append(" fnv=").Append(TextChecksum.Of(resaved)).Append(", the chunk tree changes\n");
            AppendDifference(text, tree, Tree(resaved, TreeDepth));
        }

        text.Append("settings read alone: the level dump changes (- loaded level, + level with only the settings)\n");
        AppendDifference(text, SettingsLines(loadedDump), SettingsLines(LevelTextDump.Create(LoadSettingsOnly(file))));

        return text.ToString();
    }

    /// <summary>Saves some objects of a level the way the editor's clipboard does, reads them back and describes both.</summary>
    /// <remarks>
    /// <para>
    /// The writer gives each object an id made of its room and its hash code (<see cref="object.GetHashCode"/>), which differs from run to run; the loader
    /// uses it to find the target objects in the level again. So the bytes of the object chunks, their sizes and the size of the chunk that holds them
    /// differ from run to run: the chunk tree shows only their ids, and the objects that come back show their content. Two objects of one room whose hash
    /// codes agree in their low 22 bits get the same id, and the loader keeps only the first; that is rare and does not repeat from run to run.
    /// </para>
    /// <para>
    /// The settings that go with the objects start from new settings, whose default paths have the separator of the platform. The chunk tree shows the
    /// settings chunk with its sizes but without checksums, and the settings that come back are shown as their difference from new settings; the bytes of
    /// the settings chunk are those of a whole level, which the goldens of the saved fixture level lock.
    /// </para>
    /// <para>
    /// A copy with a model has the game folder of its level in full, which is another one on each machine, so it is compared here and left out of the text.
    /// </para>
    /// </remarks>
    private static string DescribeObjectsRoundTrip(Level level, IReadOnlyList<ObjectInstance> objects)
    {
        byte[] file;

        using (var stream = new MemoryStream())
        {
            Prj2Writer.SaveToPrj2OnlyObjects(stream, level, objects);
            file = stream.ToArray();
        }

        Prj2Loader.LoadedObjects loaded;

        using (var stream = new MemoryStream(file, writable: false))
            loaded = Prj2Loader.LoadFromPrj2OnlyObjects(FileName, level, stream, new Prj2Loader.Settings { IgnoreTextures = true, IgnoreWads = true });

        bool hasModel = objects.OfType<ImportedGeometryInstance>().Any();
        string newGameFolder = new LevelSettings().GameDirectory;

        Assert.AreEqual(hasModel ? level.Settings.GetVariable(VariableType.GameDirectory) : newGameFolder, loaded.Settings.GameDirectory);
        loaded.Settings.GameDirectory = newGameFolder;

        string pasted = LevelTextDump.Create(Paste(loaded, level.Settings.GameVersion));
        var text = new StringBuilder();

        text.Append(Invariant.I(objects.Count)).Append(" objects saved, ").Append(Invariant.I(loaded.Objects.Count)).Append(" loaded\n");
        text.Append(MaskRunDependentDetails(Tree(file, maxDepth: null), hasModel));
        text.Append('\n');

        text.Append("loaded settings: the level dump changes (- new settings, + loaded settings)\n");
        AppendDifference(text, SettingsLines(LevelTextDump.Create(new Level())), SettingsLines(pasted));

        text.Append("loaded objects, added to an empty room of a level that takes the loaded settings\n");

        foreach (string line in pasted.Split('\n').Where(line => line.StartsWith("room[0] obj[", StringComparison.Ordinal)))
            text.Append("  ").Append(line).Append('\n');

        return text.ToString();
    }

    private static Level CreateFixture(TRVersion.Game version)
    {
        (Level level, _) = FixtureLevel.CreateLevel(version);

        // As a level saved on Windows has them.
        DefaultPathSeparators.Pin(level.Settings, '\\');
        return level;
    }

    private static Level Paste(Prj2Loader.LoadedObjects loaded, TRVersion.Game version)
    {
        var builder = new LevelBuilder(version);
        RoomBuilder room = builder.AddRoom("Paste", 10, 10, slot: 0);

        builder.Level.ApplyNewLevelSettings(loaded.Settings);

        foreach (ObjectInstance instance in loaded.Objects)
            room.Add(instance);

        return builder.Level;
    }

    /// <summary>
    /// Leaves out what the chunk tree of a file of objects does not have in common across runs and platforms: the checksums inside the settings chunk, the
    /// sizes and checksums of the objects chunk and of every chunk inside it, and the length of the file.
    /// </summary>
    /// <param name="tree">The chunk tree.</param>
    /// <param name="hasGameFolder">Whether the game folder is that of the machine, whose length the sizes of its chunk and of the settings chunk have in them.</param>
    private static string MaskRunDependentDetails(string tree, bool hasGameFolder)
    {
        var text = new StringBuilder();
        string topChunk = string.Empty;

        foreach (string line in tree.TrimEnd('\n').Split('\n'))
        {
            if (!line.StartsWith(' '))
                topChunk = line.Split(' ')[0];

            int size = line.IndexOf(" size=", StringComparison.Ordinal);
            int data = line.IndexOf(" data=", StringComparison.Ordinal);

            if (line.StartsWith("chunks ", StringComparison.Ordinal))
                text.Append(line[..line.IndexOf(" length=", StringComparison.Ordinal)]).Append(" length=*");
            else if (line.StartsWith("end at=", StringComparison.Ordinal))
                text.Append("end at=*");
            else if (topChunk == Prj2Chunks.Objects.Name && size >= 0)
                text.Append(line[..size]).Append(" size=*");
            else if (hasGameFolder && size >= 0 && (line[..size] == topChunk && topChunk == Prj2Chunks.Settings.Name || line[..size].Trim() == Prj2Chunks.GameDirectory.Name))
                text.Append(line[..size]).Append(" size=*");
            else if (topChunk == Prj2Chunks.Settings.Name && data >= 0)
                text.Append(line[..data]);
            else
                text.Append(line);

            text.Append('\n');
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

    private static string Tree(byte[] file, int? maxDepth)
        => ChunkTreeDump.Create(file, Prj2Chunks.MagicNumber, Prj2Chunks.ChunkList, maxDepth);

    private static string SettingsLines(string dump)
        => string.Concat(dump.Split('\n').Where(line => line.StartsWith("settings ", StringComparison.Ordinal)).Select(line => line + "\n"));

    private static byte[] Save(Level level)
    {
        using var stream = new MemoryStream();

        Prj2Writer.SaveToPrj2(stream, level);

        return stream.ToArray();
    }

    private static Level Load(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);

        return Prj2Loader.LoadFromPrj2(FileName, stream, null, CancellationToken.None, new Prj2Loader.Settings());
    }

    private static Level LoadSettingsOnly(byte[] file)
    {
        using var stream = new MemoryStream(file, writable: false);
        var level = new Level();

        level.ApplyNewLevelSettings(Prj2Loader.LoadFromPrj2OnlySettings(FileName, stream));
        return level;
    }
}
