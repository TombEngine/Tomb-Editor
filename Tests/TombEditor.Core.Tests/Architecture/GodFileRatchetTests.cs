using TestSupport;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the size of the file of Tomb Editor that holds the work of many areas at once (<see cref="GodFileScan"/>): <c>EditorActions.cs</c>, the static helpers that the
/// commands, the views and the services call, with its lines and its methods. Each measure has a ceiling, and the measure must equal it: one that grows fails with what to do
/// instead, and one that drops fails until its ceiling is lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The file is read from the working tree, so the rules run on Linux although TombEditor is a WPF application. A measure that has to grow on purpose raises its ceiling below
/// by hand in the same change, where review sees it. The areas of the file and the services they move to are in <c>docs/god-files.md</c>.
/// </remarks>
[TestClass]
public sealed class GodFileRatchetTests
{
    private const string EditorActions = "TombEditor/EditorActions.cs";

    private const string EditorActionsFix =
        "Put new editor logic in the service of its area, and move a method that a change reworks into that service instead of growing it here (docs/god-files.md).";

    // The ceilings, keyed "file: measure". Lower one when its measure drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor/EditorActions.cs: lines"] = 4232,
        ["TombEditor/EditorActions.cs: methods"] = 156,
    };

    /// <summary>Gets the measures, each with the file it reads and the count it takes.</summary>
    internal static IReadOnlyList<GodFileMeasure> Measures { get; } =
    [
        new(EditorActions, "lines", "lines", EditorActionsFix, GodFileScan.CountLines),
        new(EditorActions, "methods", "methods of the class EditorActions", EditorActionsFix, static source => GodFileScan.CountMethods(source, "EditorActions")),
    ];

    public static IEnumerable<object[]> Ratchets
        => Measures.Select(static measure => new object[] { measure.Key });

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheMeasureOfAFileStaysAtItsCeiling(string key)
        => GodFileScan.AssertAtCeiling(Measures.Single(measure => measure.Key == key), s_ceilings, nameof(GodFileRatchetTests));

    [TestMethod]
    public void EveryCeilingNamesAMeasure()
        => GodFileScan.AssertEveryCeilingNamesAMeasure(Measures, s_ceilings);
}
