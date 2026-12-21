using TestSupport;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the size of the two files of Tomb Editor that hold the work of many areas at once (<see cref="GodFileScan"/>): <c>Command.cs</c>, the legacy table of the
/// commands (<c>CommandHandler</c>), with its lines and its entries, and <c>EditorActions.cs</c>, the static helpers that the commands, the views and the services call, with its
/// lines and its methods. Each measure has a ceiling, and the measure must equal it: one that grows fails with what to do instead, and one that drops fails until its ceiling is
/// lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The files are read from the working tree, so the rules run on Linux although TombEditor is a WPF application. A measure that has to grow on purpose raises its ceiling below
/// by hand in the same change, where review sees it. The areas of both files and the services they move to are in <c>docs/god-files.md</c>.
/// </remarks>
[TestClass]
public sealed class GodFileRatchetTests
{
    private const string CommandTable = "TombEditor/Command.cs";
    private const string EditorActions = "TombEditor/EditorActions.cs";

    private const string CommandTableFix =
        "Declare a new command in a command group (a CommandGroupContributor, with its core in the service of its area), and move a legacy command there instead of editing its entry in place (docs/god-files.md).";

    private const string EditorActionsFix =
        "Put new editor logic in the service of its area, and move a method that a change reworks into that service instead of growing it here (docs/god-files.md).";

    // The ceilings, keyed "file: measure". Lower one when its measure drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor/Command.cs: lines"] = 1194,
        ["TombEditor/Command.cs: AddCommand entries"] = 228,
        ["TombEditor/EditorActions.cs: lines"] = 4291,
        ["TombEditor/EditorActions.cs: methods"] = 157,
    };

    /// <summary>Gets the measures, each with the file it reads and the count it takes. An entry of the legacy table is a call of <c>AddCommand</c>.</summary>
    internal static IReadOnlyList<GodFileMeasure> Measures { get; } =
    [
        new(CommandTable, "lines", "lines", CommandTableFix, GodFileScan.CountLines),
        new(CommandTable, "AddCommand entries", "entries of the legacy table (calls of AddCommand)", CommandTableFix, static source => GodFileScan.CountCalls(source, "AddCommand")),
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
