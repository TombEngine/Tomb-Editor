using TestSupport;

namespace WadTool.Tests.Architecture;

/// <summary>
/// Ratchets over the ways into the state of WadTool that bypass injection (<see cref="AmbientAccessScan"/>): the uses of the service locator of TombLib.WPF and of the static
/// dialog host <c>DialogHost.Current</c>, and the mutable static state, counted in the sources of each project of the tool. Each count has a ceiling, and the count must equal
/// it: a count that grows fails with the files that hold the uses, and a count that drops fails until its ceiling is lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The sources are read as syntax and no WPF starts, so the rules run on Linux although WadTool is a WPF application. A count that has to grow on purpose raises its ceiling
/// below by hand in the same change, where review sees it. Where the state of WadTool lives is in <c>docs/wadtool-architecture.md</c>, section 4.
/// </remarks>
[TestClass]
public sealed class WadToolAmbientAccessRatchetTests
{
    /// <summary>The WPF application.</summary>
    private const string App = "WadTool";

    /// <summary>The part of the tool that needs no user interface: its open wads and their sessions.</summary>
    private const string Core = "WadTool.Core";

    // The ceilings, keyed "project: rule". Lower one when its count drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["WadTool: ServiceLocator"] = 13,
        ["WadTool: DialogHost.Current"] = 0,
        ["WadTool: Mutable static state"] = 2,
        ["WadTool.Core: ServiceLocator"] = 0,
        ["WadTool.Core: DialogHost.Current"] = 0,
        ["WadTool.Core: Mutable static state"] = 0,
    };

    /// <summary>The projects of the tool.</summary>
    private static readonly string[] s_projects = [App, Core];

    /// <summary>Gets the rules, each with the scan that finds its uses.</summary>
    internal static IReadOnlyList<AmbientAccessRule> Rules { get; } =
    [
        new(
            "ServiceLocator",
            "uses of the service locator of TombLib.WPF",
            "The service locator is for the composition boundaries that already use it (AGENTS.md, Architecture and Composition): take the service by constructor instead.",
            static source => AmbientAccessScan.FindNames(source, "ServiceLocator")),
        new(
            "DialogHost.Current",
            "uses of the static dialog host DialogHost.Current",
            "Take the dialogs by constructor (IWadToolDialogs, or the dialog service of the container) instead of the static host.",
            static source => AmbientAccessScan.FindMemberUses(source, "DialogHost", "Current")),
        new(
            "Mutable static state",
            "static members that hold mutable state",
            "State that the program shares belongs to a service with a lifetime of its own (a singleton of the container, or a service of an open wad or editor), not to a static member.",
            AmbientAccessScan.FindMutableStaticState),
    ];

    public static IEnumerable<object[]> Ratchets
        => s_projects.SelectMany(static project => Rules.Select(rule => new object[] { project, rule.Name }));

    [TestMethod]
    [DataRow(App, 11)]
    [DataRow(Core, 5)]
    public void TheProjectsAndTheirSourcesAreWhereTheRulesLook(string project, int leastSources)
        => AmbientAccessScan.AssertProjectIsRead(project, leastSources);

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheCountOfAProjectStaysAtItsCeiling(string project, string ruleName)
        => AmbientAccessScan.AssertAtCeiling(project, Rules.Single(rule => rule.Name == ruleName), s_ceilings, nameof(WadToolAmbientAccessRatchetTests));

    [TestMethod]
    public void EveryCeilingNamesAProjectAndARule()
        => AmbientAccessScan.AssertEveryCeilingNamesAProjectAndARule(s_projects, Rules, s_ceilings);
}
