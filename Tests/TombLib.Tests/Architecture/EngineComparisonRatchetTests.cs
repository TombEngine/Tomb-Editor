using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.Architecture;

/// <summary>
/// A ratchet over the places that compare the game version for themselves (<see cref="EngineComparisonScan"/>). What an engine can do is answered by its spec, and the counts only go down.
/// </summary>
[TestClass]
public sealed class EngineComparisonRatchetTests
{
    // The specs of the engines, which answer for the version, and the readers and writers of a file format, which are laid out per version. The compilers hold formats and rules in the
    // same files, so they are counted, but for the files that only say how a level file is laid out:
    // - ClassicFileFormat.cs has the differences between the files of the classic games, one entry for each file.
    // - LevelCompilerClassicTR.WriteLevel.cs is the one place that chooses which writer runs.
    // - NgHeaderVersion.cs has the version number that the header of a TRNG file gets.
    private static readonly string[] s_exempt =
    [
        "TombLib/TombLib.Compilers/LevelData/Compilers/ClassicFileFormat.cs",
        "TombLib/TombLib.Compilers/LevelData/Compilers/LevelCompilerClassicTR.WriteLevel.cs",
        "TombLib/TombLib.Compilers/LevelData/Compilers/NgHeaderVersion.cs",
        "TombLib/TombLib.Data/LevelData/Engines/",
        "TombLib/TombLib.Data/LevelData/IO/",
        "TombLib/TombLib.Data/Wad/Tr4Wad/",
        "TombLib/TombLib.Data/Wad/TrLevels/",
        "TombLib/TombLib.Data/Wad/Wad2Loader.cs",
        "TombLib/TombLib.Data/Wad/Wad2Writer.cs"
    ];

    // The number of comparisons of each project; a project that is not listed has none.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor"] = 56,
        ["TombEditor.Core"] = 17,
        ["TombLib.Compilers"] = 3,
        ["TombLib.Data"] = 67,
        ["TombLib.Rendering"] = 2,
        ["TombLib.WPF"] = 2,
        ["WadTool"] = 27
    };

    [TestMethod]
    public void NoProjectComparesTheGameVersionMoreOftenThanBefore()
    {
        SortedDictionary<string, List<string>> places = EngineComparisonScan.FindByProject(static file => s_exempt.Any(exempt => file.StartsWith(exempt, StringComparison.Ordinal)));
        var problems = new List<string>();

        foreach (string project in places.Keys.Union(s_ceilings.Keys).Order(StringComparer.Ordinal))
        {
            List<string> found = places.GetValueOrDefault(project) ?? [];
            int count = found.Count;
            int ceiling = s_ceilings.GetValueOrDefault(project);

            if (count > ceiling)
                problems.Add($"{project} compares the game version in {count} places, more than its ceiling of {ceiling}. Ask the spec of the engine (EngineSpec, or LevelSettings.Engine) by the name of the question, and add the question there when it is new. The places are:\n{string.Join("\n", found)}");
            else if (count < ceiling)
                problems.Add($"{project} compares the game version in {count} places, fewer than its ceiling of {ceiling}: lower the ceiling to {count}, so that the count cannot grow back.");
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }
}
