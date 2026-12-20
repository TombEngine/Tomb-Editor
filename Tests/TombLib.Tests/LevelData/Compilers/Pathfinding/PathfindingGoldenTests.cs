using System.IO;
using System.Text;
using TestSupport;
using TombLib.LevelData;

namespace TombLib.Tests.LevelData.Compilers.Pathfinding;

/// <summary>
/// The enemy pathfinding data that the level compilers write (boxes, overlaps, zones and the box of every sector) for small levels built in code, compiled
/// for every game version and compared with goldens. The generator is old, fragile code whose output is right as far as anyone knows, so any change to
/// its output has to be a deliberate one.
/// </summary>
[TestClass]
public class PathfindingGoldenTests
{
    private static readonly string s_goldenFolder = Path.Combine(Golden.RepositoryRoot, "Tests", "TombLib.Tests", "LevelData", "Compilers", "Pathfinding", "Goldens");

    public static IEnumerable<object[]> Levels
        => PathfindingLevels.Names.Select(name => new object[] { name });

    [TestMethod]
    [DynamicData(nameof(Levels), DynamicDataSourceType.Property)]
    public void ThePathfindingDataOfEveryGameVersionIsWhatTheGoldenSays(string levelName)
    {
        var text = new StringBuilder();

        foreach (TRVersion.Game version in Enum.GetValues<TRVersion.Game>())
        {
            text.AppendLine("== " + version + " ==");
            text.Append(CompiledPathfinding.Dump(PathfindingLevels.Build(levelName, version)));
            text.AppendLine();
        }

        Golden.Verify(s_goldenFolder, levelName, text.ToString());
    }
}
