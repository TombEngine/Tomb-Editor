using TombIDE.Core;
using TombIDE.Core.Tests.Architecture;

namespace TombIDE.Core.Tests.Support;

/// <summary>
/// The files of the repository that a new project is made of, read in place (the tests never write to them).
/// </summary>
internal static class RepositoryResources
{
	public static string TemplatesDirectory { get; } = Path.Combine(NewProjects.RepositoryRoot, "TombIDE", "TombIDE.Shared", "TIDE", "Templates");

	public static string TenApiDirectory { get; } = Path.Combine(NewProjects.RepositoryRoot, "TombIDE", "TombIDE.Shared", "TIDE", "TEN");

	public static string AssetsDirectory { get; } = Path.Combine(NewProjects.RepositoryRoot, "TombEditor", "Resources", "assets");

	public static IdeResources Resources { get; } = new(TemplatesDirectory, AssetsDirectory, TenApiDirectory);
}
