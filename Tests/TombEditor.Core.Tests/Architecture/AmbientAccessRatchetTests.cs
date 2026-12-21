using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the ways into the state of Tomb Editor that bypass injection (<see cref="AmbientAccessScan"/>): the uses of the editor singleton <c>Editor.Instance</c>, the
/// mentions of <c>EditorAccessor</c>, which hands the editor to the services of the container, the uses of the service locator of TombLib.WPF and the mutable static state,
/// counted in the sources of each project of the editor. Each count has a ceiling, and the count must equal it: a count that grows fails with the files that hold the uses, and a
/// count that drops fails until its ceiling is lowered to it, so a later change cannot take the room back.
/// </summary>
/// <remarks>
/// The sources are read as syntax, so the rules run on Linux although TombEditor is a WPF application. A count that has to grow on purpose raises its ceiling below by hand
/// in the same change, where review sees it.
/// </remarks>
[TestClass]
public sealed class AmbientAccessRatchetTests
{
    // The ceilings, keyed "project: rule". Lower one when its count drops; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor: Editor.Instance"] = 85,
        // Each command group names the accessor once, in the constructor that passes it to CommandGroupContributor, which runs the claimed interactive bodies on the editor of the moment.
        ["TombEditor: EditorAccessor"] = 85,
        ["TombEditor: ServiceLocator"] = 97,
        ["TombEditor: Mutable static state"] = 24,
        ["TombEditor.Core: Editor.Instance"] = 0,
        ["TombEditor.Core: EditorAccessor"] = 0,
        ["TombEditor.Core: ServiceLocator"] = 0,
        ["TombEditor.Core: Mutable static state"] = 0,
    };

    /// <summary>Gets the rules, each with the scan that finds its uses.</summary>
    internal static IReadOnlyList<AmbientAccessRule> Rules { get; } =
    [
        new(
            "Editor.Instance",
            "uses of the editor singleton Editor.Instance",
            "New code takes the services it needs by injection and adds no use of Editor.Instance (AGENTS.md, Architecture and Composition; docs/editor-state.md, section 6).",
            static source => AmbientAccessScan.FindMemberUses(source, "Editor", "Instance")),
        new(
            "EditorAccessor",
            "mentions of EditorAccessor, which hands the editor to the services of the container",
            "Take the service of the state by injection; where the state still lives in Editor, read it through the accessor that the class already has, in one place (docs/editor-state.md, section 6).",
            static source => AmbientAccessScan.FindNames(source, "EditorAccessor")),
        new(
            "ServiceLocator",
            "uses of the service locator of TombLib.WPF",
            "The service locator is for the composition boundaries that already use it (AGENTS.md, Architecture and Composition): take the service by constructor instead.",
            static source => AmbientAccessScan.FindNames(source, "ServiceLocator")),
        new(
            "Mutable static state",
            "static members that hold mutable state",
            "State that the program shares belongs to a service with a lifetime of its own (a singleton of the container, or a service of the level session), not to a static member.",
            AmbientAccessScan.FindMutableStaticState),
    ];

    public static IEnumerable<object[]> Ratchets
        => EditorProjects.All.SelectMany(static project => Rules.Select(rule => new object[] { project, rule.Name }));

    [TestMethod]
    [DataRow(EditorProjects.App)]
    [DataRow(EditorProjects.Core)]
    public void TheProjectsAndTheirSourcesAreWhereTheRulesLook(string project)
        => AmbientAccessScan.AssertProjectIsRead(project);

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheCountOfAProjectStaysAtItsCeiling(string project, string ruleName)
        => AmbientAccessScan.AssertAtCeiling(project, Rules.Single(rule => rule.Name == ruleName), s_ceilings, nameof(AmbientAccessRatchetTests));

    [TestMethod]
    public void EveryCeilingNamesAProjectAndARule()
        => AmbientAccessScan.AssertEveryCeilingNamesAProjectAndARule(EditorProjects.All, Rules, s_ceilings);
}
