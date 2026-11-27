using TombIDE.Core;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// The files of the repository that a new project is made of, read in place (the tests never write to them). The same members as the class of the tests of Core, which finds the root with
/// the architecture scanner that this project does not have.
/// </summary>
internal static class RepositoryResources
{
	private static readonly string s_root = FindRoot();

	public static string TemplatesDirectory { get; } = Path.Combine(s_root, "TombIDE", "TombIDE.Shared", "TIDE", "Templates");

	public static string TenApiDirectory { get; } = Path.Combine(s_root, "TombIDE", "TombIDE.Shared", "TIDE", "TEN");

	public static string AssetsDirectory { get; } = Path.Combine(s_root, "TombEditor", "Resources", "assets");

	public static IdeResources Resources { get; } = new(TemplatesDirectory, AssetsDirectory, TenApiDirectory);

	private static string FindRoot()
	{
		for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
		{
			if (File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
				return directory.FullName;
		}

		throw new DirectoryNotFoundException("The repository root was not found above " + AppContext.BaseDirectory);
	}
}
