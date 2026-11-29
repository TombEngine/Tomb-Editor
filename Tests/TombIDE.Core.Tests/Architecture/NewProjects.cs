using System.Xml.Linq;
using TombLib.Scripting.Tests.Architecture;

namespace TombIDE.Core.Tests.Architecture;

/// <summary>
/// Where the new TombIDE projects are and what their project files say.
/// </summary>
internal static class NewProjects
{
	public const string Core = "TombIDE.Core";
	public const string Presentation = "TombIDE.Presentation";
	public const string Wpf = "TombIDE.Wpf";

	/// <summary>The projects of the UI-free layers.</summary>
	public static readonly string[] UiFree = [Core, Presentation];

	/// <summary>The projects that the app is made of.</summary>
	public static readonly string[] App = [Core, Presentation, Wpf];

	/// <summary>The Scripting Studio and its hosting contract, which the app hosts (plan section 2: reused as is).</summary>
	public static readonly string[] Studio = ["TombIDE.ScriptingStudio", "TombIDE.ScriptingStudio.Hosting"];

	public static string RepositoryRoot { get; } = FindRepositoryRoot();

	public static string FolderOf(string project)
		=> Path.Combine(RepositoryRoot, "TombIDE", project);

	public static string ProjectFileOf(string project)
		=> Path.Combine(FolderOf(project), project + ".csproj");

	/// <summary>
	/// Whether a source file is part of the engine catalog and the services that know which engine a project has: the files below <c>TombIDE.Core/Engines</c>, and nothing
	/// else. A folder of that name anywhere else, or in another project, does not count.
	/// </summary>
	/// <param name="project">The project that the file is in.</param>
	/// <param name="relativePath">The path of the file relative to the folder of the project.</param>
	public static bool IsEngineCatalogFile(string project, string relativePath)
	{
		string[] segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

		return project == Core && segments.Length > 1 && segments[0] == "Engines";
	}

	/// <summary>
	/// The test project of the new projects, whose own project file follows the same reference rules.
	/// </summary>
	public static string TestProjectFile
		=> Path.Combine(RepositoryRoot, "Tests", "TombIDE.Core.Tests", "TombIDE.Core.Tests.csproj");

	/// <summary>
	/// The C# sources of a project, with their path relative to the project folder.
	/// </summary>
	public static IEnumerable<(string RelativePath, string Source)> SourcesOf(string project)
	{
		string folder = FolderOf(project);

		return SourceScanner.EnumerateSources(folder).Select(file => (Path.GetRelativePath(folder, file), File.ReadAllText(file)));
	}

	/// <summary>
	/// The <c>Include</c> values of one kind of item in a project file (<c>ProjectReference</c>, <c>PackageReference</c>, <c>FrameworkReference</c>,
	/// <c>Reference</c>).
	/// </summary>
	public static IReadOnlyList<string> ItemsOf(string projectFile, string itemName)
		=> [.. XDocument.Load(projectFile).Descendants(itemName).Select(static item => (string?)item.Attribute("Include") ?? string.Empty)];

	/// <summary>
	/// The names (without folder and extension) of the projects that a project file references.
	/// </summary>
	public static IReadOnlyList<string> ProjectReferencesOf(string projectFile)
		=> [.. ItemsOf(projectFile, "ProjectReference").Select(static include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))];

	/// <summary>
	/// The value of a boolean property of a project file, or <see langword="false"/> when it is not set.
	/// </summary>
	public static bool IsSet(string projectFile, string propertyName)
		=> XDocument.Load(projectFile).Descendants(propertyName).Any(static property => string.Equals(property.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase));

	private static string FindRepositoryRoot()
	{
		string? folder = AppContext.BaseDirectory;

		while (folder is not null && !File.Exists(Path.Combine(folder, "Tomb Editor.sln")))
			folder = Path.GetDirectoryName(folder);

		return folder ?? throw new DirectoryNotFoundException("The repository root (the folder with Tomb Editor.sln) was not found above " + AppContext.BaseDirectory);
	}
}
