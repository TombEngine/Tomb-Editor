namespace TombLib.Tests.Architecture;

/// <summary>
/// Pins the project references of every project of the <c>TombLib</c> folder to <see cref="TombLibProjectGraph"/>, and the graph to its layers, so that the
/// layers cannot decay: the data at the bottom, the compilers on the data alone, rendering and the WPF libraries without the compilers. The checks read
/// the project files of the working tree, so they need no build and give the same answer on every platform.
/// </summary>
[TestClass]
public class TombLibProjectReferenceTests
{
    private const string Compilers = "TombLib.Compilers";

    [TestMethod]
    public void EveryTombLibProject_IsInTheGraph()
    {
        string[] onDisk = [.. TombLibProjectGraph.FindProjectsOnDisk()];
        string[] unknown = [.. onDisk.Where(name => TombLibProjectGraph.Find(name) is null)];
        string[] stale = [.. TombLibProjectGraph.Projects.Select(project => project.Name).Where(name => !onDisk.Contains(name))];

        Assert.AreEqual(0, unknown.Length,
            "These projects are not in TombLibProjectGraph.Projects. Add each with its layer and its references:" + FormatList(unknown));
        Assert.AreEqual(0, stale.Length, "Remove these projects from TombLibProjectGraph.Projects; they are gone:" + FormatList(stale));
    }

    [TestMethod]
    public void EveryTombLibProject_ReferencesThePinnedProjects()
    {
        List<string> unpinned = [];
        List<string> stale = [];

        foreach (TombLibProject project in TombLibProjectGraph.Projects)
        {
            IReadOnlyList<string> references = TombLibProjectGraph.ReadProjectReferences(project.Name);

            unpinned.AddRange(references.Where(reference => !project.References.Contains(reference)).Select(reference => $"{project} -> {reference}"));
            stale.AddRange(project.References.Where(reference => !references.Contains(reference)).Select(reference => $"{project} -> {reference}"));
        }

        Assert.AreEqual(0, unpinned.Count,
            "These project references are not in TombLibProjectGraph. A library references only the layers below it: move the code that needs the other "
            + "project up, or what it needs down, and add a reference to the graph only when the layers allow it:" + FormatList(unpinned));
        Assert.AreEqual(0, stale.Count, "Remove these references from TombLibProjectGraph; the projects no longer have them:" + FormatList(stale));
    }

    [TestMethod]
    public void PinnedReferences_FollowTheLayers()
    {
        string[] upward = [.. TombLibProjectGraph.Projects
            .SelectMany(project => project.References
                .Select(TombLibProjectGraph.Find)
                .OfType<TombLibProject>()
                .Where(reference => !project.Layer.Allows(reference.Layer))
                .Select(reference => $"{project} ({project.Layer}) -> {reference} ({reference.Layer})"))];

        Assert.AreEqual(0, upward.Length,
            "A project references only its own layer and the layers that ProjectLayer.MayUse lists for it; these references cross the layers:"
            + FormatList(upward));
    }

    [TestMethod]
    public void NoTombLibLibrary_ReachesTheCompilers()
    {
        string[] reaching = [.. TombLibProjectGraph.Projects
            .Where(project => project.Name != Compilers)
            .Select(project => (Project: project, Path: FindPathTo(project.Name, Compilers)))
            .Where(found => found.Path is not null)
            .Select(found => string.Join(" -> ", found.Path ?? []))];

        Assert.AreEqual(0, reaching.Length,
            "Only the applications and their tests reference the level compilers: no library of TombLib, least of all rendering or the WPF libraries, may "
            + "reach them, directly or through another project:" + FormatList(reaching));
    }

    // A breadth-first search over the project files of the TombLib folder; projects from elsewhere in the repository are leaves.
    private static string[]? FindPathTo(string start, string target)
    {
        Dictionary<string, string> parents = new(StringComparer.Ordinal) { [start] = string.Empty };
        Queue<string> pending = new([start]);

        while (pending.TryDequeue(out string? current))
        {
            if (current == target)
                return [.. Unwind(parents, current)];

            if (TombLibProjectGraph.Find(current) is null)
                continue;

            foreach (string reference in TombLibProjectGraph.ReadProjectReferences(current))
            {
                if (parents.TryAdd(reference, current))
                    pending.Enqueue(reference);
            }
        }

        return null;
    }

    private static IEnumerable<string> Unwind(Dictionary<string, string> parents, string last)
    {
        Stack<string> path = new();

        for (string current = last; current.Length > 0; current = parents[current])
            path.Push(current);

        return path;
    }

    private static string FormatList(IEnumerable<string> items)
        => string.Concat(items.Select(item => Environment.NewLine + "  " + item));
}
