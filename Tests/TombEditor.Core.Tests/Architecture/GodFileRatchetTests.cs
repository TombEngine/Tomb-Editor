using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the size of <c>Command.cs</c> and <c>EditorActions.cs</c> (<see cref="GodFileScan"/>): their lines, the entries of the legacy command table and the methods of
/// <c>EditorActions</c>. Each measure has a ceiling, and the measure must equal it: one that grows fails with what to do instead, and one that drops fails until its ceiling is
/// lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The files are read from the working tree, so the rules run on Linux although TombEditor is a WPF application. A measure that has to grow on purpose raises its ceiling below
/// by hand in the same change, where review sees it. The areas of both files and the services they move to are in <c>docs/god-files.md</c>.
/// </remarks>
[TestClass]
public sealed class GodFileRatchetTests
{
    // The ceilings, keyed "file: measure". Lower one when its measure drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor/Command.cs: lines"] = 1785,
        ["TombEditor/Command.cs: AddCommand entries"] = 337,
        ["TombEditor/EditorActions.cs: lines"] = 4294,
        ["TombEditor/EditorActions.cs: methods"] = 157,
    };

    public static IEnumerable<object[]> Ratchets
        => GodFileScan.Measures.Select(static measure => new object[] { measure.Key });

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheMeasureOfAFileStaysAtItsCeiling(string key)
    {
        GodFileMeasure measure = GodFileScan.Measures.Single(measure => measure.Key == key);

        Assert.IsTrue(s_ceilings.TryGetValue(key, out int ceiling), $"\"{key}\" has no ceiling in {nameof(GodFileRatchetTests)}.cs.");

        string path = Path.Combine(EditorProjects.RepositoryRoot, measure.File);

        if (!File.Exists(path))
            Assert.Fail($"{measure.File} is gone. If it moved, point {nameof(GodFileScan)} at its new place; if nothing is left of it, delete its measures in {nameof(GodFileScan)}.cs and their ceilings in {nameof(GodFileRatchetTests)}.cs.");

        int count = measure.Count(File.ReadAllText(path));

        if (count > ceiling)
            Assert.Fail($"{measure.File} has {count} {measure.What}, more than its ceiling of {ceiling}. {measure.Fix} A measure that grows on purpose raises its ceiling \"{key}\" in {nameof(GodFileRatchetTests)}.cs by hand.");

        if (count < ceiling)
            Assert.Fail($"{measure.File} has {count} {measure.What}, fewer than its ceiling of {ceiling}: lower the ceiling \"{key}\" in {nameof(GodFileRatchetTests)}.cs to {count}, so that the file cannot grow back.");
    }

    [TestMethod]
    public void EveryCeilingNamesAMeasure()
    {
        string[] known = [.. GodFileScan.Measures.Select(static measure => measure.Key)];

        CollectionAssert.AreEquivalent(known, s_ceilings.Keys.ToArray(), "A ceiling of a measure that is gone is stale, and every measure has a ceiling.");
    }
}
