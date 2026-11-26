namespace TombIDE.Fixtures;

/// <summary>
/// The V1 <c>.trproj</c> files that the legacy code wrote, checked in under <c>Expected/V1</c>. The characterization tests regenerate each file with the legacy code and
/// compare it with the checked-in one (so a golden file cannot drift from what the legacy code writes), and the tests of the rewrite migrate the checked-in files. A golden
/// file has the folder that holds the project folder replaced by <see cref="WorkspaceKey"/>, because the legacy code writes the absolute path of a level outside the project
/// and every test runs in a folder of its own.
/// </summary>
public static class GoldenFiles
{
	/// <summary>The text that stands for the folder of the test workspace in a golden file.</summary>
	public const string WorkspaceKey = "$(Workspace)";

	/// <summary>The environment variable that makes the characterization tests write the golden files instead of comparing them.</summary>
	public const string UpdateVariable = "TOMBIDE_UPDATE_GOLDEN";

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

	/// <summary>
	/// Makes the text that the legacy code wrote independent of the workspace and of the line ending of the platform.
	/// </summary>
	/// <param name="legacyText">The text of the file that the legacy code wrote.</param>
	/// <param name="workspaceFolder">The folder of the test workspace.</param>
	public static string Normalize(string legacyText, string workspaceFolder)
		=> legacyText.ReplaceLineEndings("\n").Replace(workspaceFolder, WorkspaceKey, StringComparison.Ordinal);

	/// <summary>
	/// The path of a golden file in the source tree, where a regenerated file is written.
	/// </summary>
	public static string SourcePathOf(string fileName)
	{
		string? folder = AppContext.BaseDirectory;

		while (folder is not null && !File.Exists(Path.Combine(folder, "Tomb Editor.sln")))
			folder = Path.GetDirectoryName(folder);

		return Path.Combine(folder ?? throw new DirectoryNotFoundException("The repository root was not found above " + AppContext.BaseDirectory), "Tests", "TombIDE.Fixtures", "Expected", "V1", fileName);
	}
}
