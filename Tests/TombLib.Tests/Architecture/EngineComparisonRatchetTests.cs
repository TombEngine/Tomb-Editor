using TombLib.Tests.Infrastructure;

namespace TombLib.Tests.Architecture;

/// <summary>
/// A ratchet over the places that compare the game version for themselves (<see cref="EngineComparisonScan"/>). What an engine can do is answered by its spec, and the counts only go down.
/// </summary>
[TestClass]
public sealed class EngineComparisonRatchetTests
{
    // The specs of the engines, which answer for the version, and the readers and writers of a file format, which are laid out per version. The compilers hold formats and rules in the
    // same files, so they are counted.
    private static readonly string[] s_exempt =
    [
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
        ["TombEditor"] = 117,
        ["TombEditor.Core"] = 18,
        ["TombLib.Compilers"] = 139,
        ["TombLib.Data"] = 146,
        ["TombLib.Rendering"] = 2,
        ["TombLib.WPF"] = 2,
        ["WadTool"] = 27
    };

    [TestMethod]
    public void NoProjectComparesTheGameVersionMoreOftenThanBefore()
    {
        SortedDictionary<string, int> counts = EngineComparisonScan.CountByProject(static file => s_exempt.Any(exempt => file.StartsWith(exempt, StringComparison.Ordinal)));
        var problems = new List<string>();

        foreach (string project in counts.Keys.Union(s_ceilings.Keys).Order(StringComparer.Ordinal))
        {
            int count = counts.GetValueOrDefault(project);
            int ceiling = s_ceilings.GetValueOrDefault(project);

            if (count > ceiling)
                problems.Add($"{project} compares the game version in {count} places, more than its ceiling of {ceiling}. Ask the spec of the engine (EngineSpec, or LevelSettings.Engine) by the name of the question, and add the question there when it is new.");
            else if (count < ceiling)
                problems.Add($"{project} compares the game version in {count} places, fewer than its ceiling of {ceiling}: lower the ceiling to {count}, so that the count cannot grow back.");
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }
}
