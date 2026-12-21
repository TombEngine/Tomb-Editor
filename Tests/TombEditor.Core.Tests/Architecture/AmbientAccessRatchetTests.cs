using TestSupport;
using TombEditor.Tests.Infrastructure;

namespace TombEditor.Tests.Architecture;

/// <summary>
/// Ratchets over the ways into the state of Tomb Editor that bypass injection (<see cref="AmbientAccessScan"/>): the uses of <c>Editor.Instance</c>, the mentions of
/// <c>EditorAccessor</c>, the uses of the service locator and the mutable static state, counted in the sources of each project of the editor. Each count has a ceiling,
/// and the count must equal it: a count that grows fails with the files that hold the uses, and a count that drops fails until its ceiling is lowered to it, so a later
/// change cannot take the room back.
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
        ["TombEditor: EditorAccessor"] = 83,
        ["TombEditor: ServiceLocator"] = 101,
        ["TombEditor: Mutable static state"] = 24,
        ["TombEditor.Core: Editor.Instance"] = 0,
        ["TombEditor.Core: EditorAccessor"] = 0,
        ["TombEditor.Core: ServiceLocator"] = 0,
        ["TombEditor.Core: Mutable static state"] = 0,
    };

    public static IEnumerable<object[]> Ratchets
        => EditorProjects.All.SelectMany(static project => AmbientAccessScan.Rules.Select(rule => new object[] { project, rule.Name }));

    [TestMethod]
    [DataRow(EditorProjects.App)]
    [DataRow(EditorProjects.Core)]
    public void TheProjectsAndTheirSourcesAreWhereTheRulesLook(string project)
    {
        // A count over a missing or empty folder is 0, which no ceiling can catch, so the rules start by proving that they read the project.
        Assert.IsTrue(File.Exists(EditorProjects.ProjectFileOf(project)), EditorProjects.ProjectFileOf(project));
        Assert.IsTrue(EditorProjects.SourcesOf(project).Count() > 10, project + " has the sources of a project");
    }

    [TestMethod]
    [DynamicData(nameof(Ratchets))]
    public void TheCountOfAProjectStaysAtItsCeiling(string project, string ruleName)
    {
        AmbientAccessRule rule = AmbientAccessScan.Rules.Single(rule => rule.Name == ruleName);
        string key = KeyOf(project, rule.Name);

        Assert.IsTrue(s_ceilings.TryGetValue(key, out int ceiling), $"\"{key}\" has no ceiling in {nameof(AmbientAccessRatchetTests)}.cs.");

        var perFile = new List<(string Path, IReadOnlyList<string> Findings)>();

        foreach ((string path, string source) in EditorProjects.SourcesOf(project))
        {
            IReadOnlyList<string> findings = rule.Find(source);

            if (findings.Count > 0)
                perFile.Add((path, findings));
        }

        int count = perFile.Sum(static file => file.Findings.Count);

        if (count > ceiling)
        {
            string where = string.Join(Environment.NewLine, perFile.Select(static file => $"  {file.Path}: {file.Findings.Count} ({string.Join(" | ", file.Findings)})"));

            Assert.Fail($"{project} has {count} {rule.What}, more than its ceiling of {ceiling}. {rule.Fix}{Environment.NewLine}Where they are:{Environment.NewLine}{where}");
        }

        if (count < ceiling)
        {
            Assert.Fail($"{project} has {count} {rule.What}, fewer than its ceiling of {ceiling}: lower the ceiling \"{key}\" in {nameof(AmbientAccessRatchetTests)}.cs to {count}, so that the count cannot grow back.");
        }
    }

    [TestMethod]
    public void EveryCeilingNamesAProjectAndARule()
    {
        string[] known = [.. EditorProjects.All.SelectMany(static project => AmbientAccessScan.Rules.Select(rule => KeyOf(project, rule.Name)))];

        CollectionAssert.AreEquivalent(known, s_ceilings.Keys.ToArray(), "A ceiling of a project or a rule that is gone is stale, and every project has a ceiling for every rule.");
    }

    private static string KeyOf(string project, string rule)
        => project + ": " + rule;
}
