namespace TombIDE.Fixtures;

/// <summary>
/// The V1 <c>.trproj</c> files that the removed WinForms TombIDE wrote, checked in under <c>Expected/V1</c>. They are fixed inputs now: nothing regenerates or checks them, and the
/// tests of the migration read them. A golden file has the folder that holds the project folder replaced by <see cref="WorkspaceKey"/>, because the old code wrote the absolute path
/// of a level outside the project and every test runs in a folder of its own.
/// </summary>
public static class GoldenFiles
{
	/// <summary>The text that stands for the folder of the test workspace in a golden file.</summary>
	public const string WorkspaceKey = "$(Workspace)";

	/// <summary>
	/// The name of the golden file of a scenario of the fixtures (<c>trle:custom-script-folder</c> is <c>trle.custom-script-folder.trproj</c>).
	/// </summary>
	public static string FileNameOf(string scenarioKey)
		=> scenarioKey.Replace(':', '.') + ".trproj";

	/// <summary>
	/// Reads a golden file as it was copied next to the test assembly, for a workspace.
	/// </summary>
	/// <param name="fileName">The name of the golden file.</param>
	/// <param name="workspaceFolder">The folder of the test workspace, which takes the place of <see cref="WorkspaceKey"/>.</param>
	public static string Read(string fileName, string workspaceFolder)
		=> File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Expected", "V1", fileName)).Replace(WorkspaceKey, workspaceFolder, StringComparison.Ordinal);
}
