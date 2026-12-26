namespace TombIDE.Fixtures;

/// <summary>
/// A folder of its own for one test. Every fixture of the test is generated inside it, and the whole folder is deleted when the test is done.
/// </summary>
public sealed class FixtureWorkspace : IDisposable
{
	public string Root { get; }

	public FixtureWorkspace()
	{
		Root = Path.Combine(Path.GetTempPath(), "tombide-fixtures", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Root);
	}

	/// <summary>
	/// Generates a project of the given engine in a new subfolder of the workspace.
	/// </summary>
	public FixtureProject CreateProject(string engineId, FixtureOptions? options = null, string name = FixtureProjects.DefaultName)
		=> FixtureProjects.Create(this, engineId, options ?? new FixtureOptions(), name);

	/// <summary>
	/// A path inside the workspace.
	/// </summary>
	public string PathOf(string relativePath)
		=> Path.Combine(Root, relativePath);

	public void Dispose()
	{
		try
		{
			Directory.Delete(Root, recursive: true);
		}
		catch (IOException)
		{
			// A scanner can hold a file for a moment. A leftover temp folder is not a test failure.
		}
		catch (UnauthorizedAccessException)
		{
		}
	}
}
