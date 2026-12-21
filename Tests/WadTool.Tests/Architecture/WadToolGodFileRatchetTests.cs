using TestSupport;

namespace WadTool.Tests.Architecture;

/// <summary>
/// Ratchets over the size of the files of WadTool that hold the work of many areas at once (<see cref="GodFileScan"/>): the tool object <c>WadToolClass.cs</c>, with its
/// lines and the event types of its hub; the interactive operations <c>WadActions.cs</c>, with its lines and its methods; and the view models of the mesh editor and of the
/// animation editor (all the parts of the partial class), with their lines. Each measure has a ceiling, and the measure must equal it: one that grows fails with what to do
/// instead, and one that drops fails until its ceiling is lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The files are read from the working tree and no WPF starts, so the rules run on Linux although WadTool is a WPF application. A measure that has to grow on purpose raises
/// its ceiling below by hand in the same change, where review sees it. Where each part of these files goes is in <c>docs/wadtool-architecture.md</c>, section 4.
/// </remarks>
[TestClass]
public sealed class WadToolGodFileRatchetTests
{
    private const string ToolObject = "WadTool/WadToolClass.cs";
    private const string Actions = "WadTool/WadActions.cs";
    private const string MeshEditor = "WadTool/Features/Dialogs/MeshEditor/MeshEditorWindowViewModel.cs";
    private const string AnimationEditor = "WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs";

    private const string ToolObjectFix =
        "Put new state in the service of its slice, taken by constructor, and send what changed as a message of the messenger; a signal of an editor stays in the editor (docs/wadtool-architecture.md, sections 4.1 and 4.2).";

    private const string ActionsFix =
        "Put the work of an operation in the service of its area in WadTool/Operations, which shows nothing, and ask the questions of the user before calling it (docs/wadtool-architecture.md, section 4.2).";

    private const string EditorFix =
        "Put new editor logic in a model or service of its own area, which the view model calls, instead of growing the view model (docs/wadtool-architecture.md).";

    // The ceilings, keyed "file: measure". Lower one when its measure drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["WadTool/WadToolClass.cs: lines"] = 314,
        ["WadTool/WadToolClass.cs: nested event types"] = 15,
        ["WadTool/WadActions.cs: lines"] = 1021,
        ["WadTool/WadActions.cs: methods"] = 21,
        ["WadTool/Features/Dialogs/MeshEditor/MeshEditorWindowViewModel.cs: lines"] = 1560,
        // Raised by 3 in WT-GOD-3: the view model takes the reference level service, which loads the level when playback asks for sound.
        ["WadTool/Features/Dialogs/AnimationEditor/AnimationEditorWindowViewModel*.cs: lines"] = 2636,
    };

    /// <summary>Gets the measures, each with the file it reads and the count it takes. The types nested in the tool object are the events of its hub.</summary>
    internal static IReadOnlyList<GodFileMeasure> Measures { get; } =
    [
        new(ToolObject, "lines", "lines", ToolObjectFix, GodFileScan.CountLines),
        new(ToolObject, "nested event types", "event types nested in WadToolClass", ToolObjectFix, static source => GodFileScan.CountNestedTypes(source, "WadToolClass")),
        new(Actions, "lines", "lines", ActionsFix, GodFileScan.CountLines),
        new(Actions, "methods", "methods of the class WadActions", ActionsFix, static source => GodFileScan.CountMethods(source, "WadActions")),
        new(MeshEditor, "lines", "lines", EditorFix, GodFileScan.CountLines),
        new(AnimationEditor, "lines", "lines in the parts of the view model of the animation editor", EditorFix, GodFileScan.CountLines),
    ];

    public static IEnumerable<object[]> Ratchets
        => Measures.Select(static measure => new object[] { measure.Key });

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheMeasureOfAFileStaysAtItsCeiling(string key)
        => GodFileScan.AssertAtCeiling(Measures.Single(measure => measure.Key == key), s_ceilings, nameof(WadToolGodFileRatchetTests));

    [TestMethod]
    public void EveryCeilingNamesAMeasure()
        => GodFileScan.AssertEveryCeilingNamesAMeasure(Measures, s_ceilings);
}
