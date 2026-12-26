using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;
using TombLib.LevelData.SectorEnums;
using TombLib.LevelData.SectorStructs;
using TombLib.Utils;

namespace TombLib.Tests.LevelData.Develop;

/// <summary>
/// Proves that the output stayed that of the older version, the develop branch, while the compilers and the room code were cleaned up: the levels that both build are the same part by part, and edits
/// of rooms leave the same sectors, faces and light, except for the differences in <see cref="IntendedDifferences"/>. It is needed until the branch is merged into develop and goes afterwards: this
/// folder can be deleted, and nothing else refers to it.
/// </summary>
/// <remarks>
/// <para>The goldens were recorded with the compiled older version, so <c>TE_UPDATE_GOLDENS</c> does not write them. The other goldens hold what the code makes now.</para>
/// <para>Two levels are recorded for every engine, and the others for a few engines whose collision or light differs and without the pixels of the pictures, which keeps the test short.</para>
/// <para>It is not run in parallel: a compile changes the working folder of the process.</para>
/// </remarks>
[TestClass]
[DoNotParallelize]
public class DevelopOutputTests
{
    /// <summary>The name of the level that is built here only (<see cref="ManyRoomsLevel"/>). The others are levels of <see cref="CompileLevels"/>.</summary>
    internal const string ManyRooms = "ManyRooms";

    private const string Objects = "Objects";

    private static readonly string s_goldens = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Develop", "Goldens");
    private static readonly string s_roomOperations = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Data.Tests", "LevelData", "Goldens", "RoomOperations.txt");

    [TestMethod]
    [DataRow(ManyRooms)]
    [DataRow("Slopes")]
    [DataRow("DiagonalSplits")]
    [DataRow("Walls")]
    [DataRow("WallPortals")]
    [DataRow("FloorPortals")]
    [DataRow("Ceilings")]
    [DataRow("Shading")]
    [DataRow(Objects)]
    public void ALevelHasThePartsOfTheOlderVersion(string levelName)
    {
        Dictionary<(TRVersion.Game Engine, string Part), string> recorded = ReadParts(levelName);
        var differences = new StringBuilder();

        foreach (TRVersion.Game engine in recorded.Keys.Select(static key => key.Engine).Distinct())
        {
            var expected = recorded.Where(entry => entry.Key.Engine == engine).ToDictionary(static entry => entry.Key.Part, static entry => entry.Value);
            Dictionary<string, string> actual = Compile(levelName, engine).ToDictionary(static part => part.Name, static part => part.Summary);

            foreach (string part in expected.Keys.Union(actual.Keys))
            {
                string before = expected.GetValueOrDefault(part, "none");
                string now = actual.GetValueOrDefault(part, "none");
                bool isIntended = IntendedDifferences.Levels.Any(difference => difference.Covers(levelName, engine, part));

                if (before != now && !isIntended)
                    differences.AppendLine($"{engine}, {part}: {before} before, {now} now");
            }

            foreach (IntendedDifferences.PartOfLevel difference in IntendedDifferences.Levels)
            {
                List<string> covered = expected.Keys.Union(actual.Keys).Where(part => difference.Covers(levelName, engine, part)).ToList();

                if (covered.Count > 0 && covered.All(part => expected.GetValueOrDefault(part) == actual.GetValueOrDefault(part)))
                    differences.AppendLine($"{engine}, {difference.Part}: listed as a difference and the same");
            }
        }

        Assert.AreEqual(string.Empty, differences.ToString(), "The level is not that of the older version:" + Environment.NewLine + differences);
    }

    // The edits run in the test of the current golden, so the two goldens are compared here.
    [TestMethod]
    public void EditedRoomsAreThoseOfTheOlderVersion()
    {
        Dictionary<string, string> before = ReadEdits(Path.Combine(s_goldens, "RoomOperations.txt"));
        Dictionary<string, string> now = ReadEdits(s_roomOperations);

        CollectionAssert.AreEquivalent(before.Keys, now.Keys, "The goldens hold different edits.");

        List<string> differing = before.Keys.Where(edit => before[edit] != now[edit]).ToList();
        List<string> intended = IntendedDifferences.RoomOperations.Keys.ToList();

        Assert.AreEqual(string.Join(", ", intended.Order(StringComparer.Ordinal)), string.Join(", ", differing.Order(StringComparer.Ordinal)), "Other edits differ than those in the list.");
    }

    private static IReadOnlyList<(string Name, string Summary)> Compile(string levelName, TRVersion.Game engine)
    {
        Level level = levelName == ManyRooms ? CompileLevels.Build(ManyRoomsLevel.Build, engine) : CompileLevels.Build(levelName, engine);
        MakeLikeAFile(level);

        CompiledLevel compiled = CompiledLevel.Compile(level, static _ => string.Empty, gameFolder =>
        {
            if (levelName == ManyRooms)
                CompileLevels.AddSound(level, gameFolder);
            else
                CompileLevels.FillGameFolder(levelName, level, gameFolder);
        });

        return LevelFileParts.Of(engine, compiled.File, level.ExistingRooms.Select(static room => room.Name).ToList(), readPixels: levelName is ManyRooms or Objects);
    }

    // The older version read the levels from files. A file has only the textures of faces that are drawn, and a texture that is read has a bump level for every tile.
    private static void MakeLikeAFile(Level level)
    {
        const int tiles = 4;

        foreach (LevelTexture texture in level.Settings.Textures)
            texture.ResizeBumpMappingInfos(tiles, tiles);

        foreach (Room room in level.ExistingRooms)
        {
            for (int x = 0; x < room.NumXSectors; x++)
            {
                for (int z = 0; z < room.NumZSectors; z++)
                {
                    Sector sector = room.Sectors[x, z];

                    foreach (SectorFace face in sector.GetFaceTextures().Select(static entry => entry.Key).ToList())
                    {
                        if (!room.RoomGeometry.VertexRangeLookup.ContainsKey(new SectorFaceIdentity(x, z, face)))
                            sector.SetFaceTexture(face, TextureArea.None);
                    }
                }
            }
        }
    }

    // A line has the name of a part, the engines that share its value, and the value.
    private static Dictionary<(TRVersion.Game Engine, string Part), string> ReadParts(string levelName)
    {
        var parts = new Dictionary<(TRVersion.Game Engine, string Part), string>();

        foreach (string line in ReadLines(Path.Combine(s_goldens, levelName + ".txt")))
        {
            string[] fields = line.Split(" | ");

            foreach (string engine in fields[1].Split(' '))
                parts.Add((Enum.Parse<TRVersion.Game>(engine), fields[0]), fields[2]);
        }

        return parts;
    }

    private static Dictionary<string, string> ReadEdits(string path)
        => ReadLines(path).Select(static line => line.Split(": ", 2)).ToDictionary(static fields => fields[0], static fields => fields[1], StringComparer.Ordinal);

    // The lines at the top that begin with a number sign say where the golden comes from.
    private static IEnumerable<string> ReadLines(string path)
        => File.ReadLines(path).Where(static line => line.Length > 0 && !line.StartsWith('#'));
}
