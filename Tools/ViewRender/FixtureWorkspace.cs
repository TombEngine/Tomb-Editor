namespace TombIDE.Fixtures;

/// <summary>
/// The workspace of the shell scenarios: the <c>FixtureWorkspace</c> of the tests, with a folder name that is the same in every run (a number, not a GUID), because the
/// shell shows the path of the fixture project and two renders of one build must draw the same text. The tool compiles this file in place of the one of the tests.
/// </summary>
public sealed class FixtureWorkspace : IDisposable
{
    private static int s_next;

    /// <summary>Gets the folder of the workspace.</summary>
    public string Root { get; }

    /// <summary>Creates a workspace in a folder that is named by the order of creation, and empty.</summary>
    public FixtureWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "ViewRender-fixtures", Interlocked.Increment(ref s_next).ToString(System.Globalization.CultureInfo.InvariantCulture));

        if (Directory.Exists(Root))
            Directory.Delete(Root, recursive: true);

        Directory.CreateDirectory(Root);
    }

    /// <summary>Generates a project of the given engine in a new subfolder of the workspace.</summary>
    public FixtureProject CreateProject(string engineId, FixtureOptions? options = null, string name = FixtureProjects.DefaultName)
        => FixtureProjects.Create(this, engineId, options ?? new FixtureOptions(), name);

    /// <summary>A path inside the workspace.</summary>
    public string PathOf(string relativePath)
        => Path.Combine(Root, relativePath);

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // A scanner can hold a file for a moment; a leftover folder is emptied by the next workspace of that number.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
