using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the ways into the state of Tomb Editor that bypass injection (<see cref="AmbientAccessScan"/>): the uses of the editor singleton <c>Editor.Instance</c>, the
/// mentions of <c>EditorAccessor</c>, which hands the editor to the services of the container, the uses of the service locator of TombLib.WPF, the services that are looked up
/// in a container outside of the composition and the mutable static state, counted in the sources of each project of the editor. Each top folder has a ceiling of its own, and its
/// count must equal it: a count that grows fails with the files that hold the uses, and a count that drops fails until its ceiling is lowered to it, so a later change cannot take the
/// room back.
/// </summary>
/// <remarks>
/// The sources are read as syntax, so the rules run on Linux although TombEditor is a WPF application. A count that has to grow on purpose raises its ceiling below by hand
/// in the same change, where review sees it.
/// </remarks>
[TestClass]
public sealed class AmbientAccessRatchetTests
{
    // The ceilings, keyed "folder: rule"; the project itself is the folder of the sources beside its project file. A folder that is not named has none of what the rule counts.
    // Lower one when its count drops, and remove it at 0; raise one only on purpose.
    private static readonly Dictionary<string, int> s_ceilings = new(StringComparer.Ordinal)
    {
        ["TombEditor: Editor.Instance"] = 2,
        ["TombEditor: Editor.Service"] = 14,
        ["TombEditor: EditorSlot"] = 1,
        ["TombEditor: ServiceLocator"] = 19,
        ["TombEditor: Service lookup"] = 17,
        ["TombEditor: Mutable static state"] = 4,

        ["TombEditor/Agent: EditorAccessor"] = 5,
        ["TombEditor/Agent: Service lookup"] = 6,

        // Each command group names the accessor once, in the constructor that passes it to CommandGroupContributor, which runs the claimed interactive bodies on the editor of the moment.
        ["TombEditor/Commands: EditorAccessor"] = 76,
        ["TombEditor/Commands: Editor.Service"] = 80,
        ["TombEditor/Commands: ServiceLocator"] = 5,
        ["TombEditor/Commands: Service lookup"] = 11,
        ["TombEditor/Commands: Mutable static state"] = 3,

        ["TombEditor/Composition: Editor.Instance"] = 1,
        ["TombEditor/Composition: EditorAccessor"] = 4,
        ["TombEditor/Composition: EditorSlot"] = 36,

        ["TombEditor/Controls: Editor.Instance"] = 3,
        ["TombEditor/Controls: Editor.Service"] = 23,
        ["TombEditor/Controls: ServiceLocator"] = 1,
        ["TombEditor/Controls: Service lookup"] = 2,

        ["TombEditor/Features: Editor.Instance"] = 75,
        ["TombEditor/Features: Editor.Service"] = 47,
        ["TombEditor/Features: ServiceLocator"] = 70,
        ["TombEditor/Features: Service lookup"] = 6,
        ["TombEditor/Features: Mutable static state"] = 11,

        ["TombEditor/FileWatching: Mutable static state"] = 1,

        ["TombEditor/LevelFiles: Editor.Service"] = 2,

        ["TombEditor/LevelResources: Editor.Service"] = 1,

        ["TombEditor/Lights: ServiceLocator"] = 1,

        ["TombEditor/Objects: Editor.Service"] = 5,
        ["TombEditor/Objects: ServiceLocator"] = 1,

        ["TombEditor/Properties: Mutable static state"] = 1,

        ["TombEditor/Rooms: Editor.Service"] = 8,

        ["TombEditor/Texturing: Mutable static state"] = 2,

        ["TombEditor/Undo: Service lookup"] = 1,
        ["TombEditor/Undo: Mutable static state"] = 1,

        ["TombEditor.Core/Documents: Service lookup"] = 3,

        ["TombEditor.Core/Modes: Service lookup"] = 1,

        ["TombEditor.Core/Picks: Service lookup"] = 2,

        ["TombEditor.Core/Selection: Service lookup"] = 2,

        ["TombEditor.Core/Sessions: Service lookup"] = 2,

        ["TombEditor.Core/Settings: Service lookup"] = 1,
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
            "Editor.Service",
            "services asked of the editor",
            "A class takes the service by constructor; this way through the editor is for the callers that were not moved yet (docs/editor-state.md, section 6).",
            static source => AmbientAccessScan.FindCalls(source, "Service")),
        new(
            "EditorSlot",
            "registrations of classes that take the editor by constructor",
            "Take the services of the level session by constructor and register the class with TryAddScoped (docs/editor-state.md, section 6).",
            static source => [.. AmbientAccessScan.FindCalls(source, "AddScopedWithEditor"), .. AmbientAccessScan.FindNames(source, "EditorSlot")]),
        new(
            "ServiceLocator",
            "uses of the service locator of TombLib.WPF",
            "The service locator is for the composition boundaries that already use it (AGENTS.md, Architecture and Composition): take the service by constructor instead.",
            static source => AmbientAccessScan.FindNames(source, "ServiceLocator")),
        new(
            "Service lookup",
            "services looked up in a container outside of the composition",
            "Take the service by constructor; a container is asked only where the program is put together (AGENTS.md, Architecture and Composition).",
            static source => AmbientAccessScan.FindCalls(source, "GetRequiredService", "GetService"),
            ExceptFolder: "Composition"),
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
    public void TheCountOfEachFolderStaysAtItsCeiling(string project, string ruleName)
        => AmbientAccessScan.AssertAtFolderCeilings(project, Rules.Single(rule => rule.Name == ruleName), s_ceilings, nameof(AmbientAccessRatchetTests));

    [TestMethod]
    public void EveryCeilingNamesAFolderOfAProjectAndARule()
    {
        foreach (string key in s_ceilings.Keys)
        {
            Assert.IsTrue(Rules.Any(rule => key.EndsWith(AmbientAccessScan.KeyOf("", rule.Name), StringComparison.Ordinal)), $"\"{key}\" names no rule.");
            Assert.IsTrue(EditorProjects.All.Any(project => key.StartsWith(project + ":", StringComparison.Ordinal) || key.StartsWith(project + "/", StringComparison.Ordinal)), $"\"{key}\" names no project.");
        }
    }
}
