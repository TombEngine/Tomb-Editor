using System.Text.Json;
using System.Xml.Linq;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Reads the project files and the restore results of the scripting projects, so the architecture rules also see what the
/// compiled references cannot: a package or project reference that no code uses, a UI switch, or a UI package that comes in
/// through an allowed one.
/// </summary>
internal static class ScriptingProjects
{
	/// <summary>
	/// Discovers every <c>TombLib/TombLib.Scripting*</c> project in the repository, so a new project cannot escape the rules.
	/// </summary>
	/// <returns>The project names, ordered.</returns>
	public static string[] Discover()
	{
		string libraries = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombLib");

		return [.. Directory.EnumerateDirectories(libraries, "TombLib.Scripting*")
			.Select(static directory => Path.GetFileName(directory))
			.Where(name => File.Exists(GetProjectPath(name)))
			.Order(StringComparer.Ordinal)];
	}

	/// <summary>
	/// Reads the project file of a scripting project.
	/// </summary>
	/// <param name="project">The project name.</param>
	/// <returns>What the project file declares.</returns>
	public static ProjectFile ReadProjectFile(string project)
	{
		XDocument document = XDocument.Load(GetProjectPath(project));
		XElement[] elements = [.. document.Descendants()];

		return new(
			project,
			[.. elements.Where(static element => element.Name.LocalName == "TargetFramework").Select(static element => element.Value.Trim())],
			elements.Any(static element => element.Name.LocalName == "UseWPF" && IsTrue(element)),
			elements.Any(static element => element.Name.LocalName == "UseWindowsForms" && IsTrue(element)),
			[.. GetIncludes(elements, "PackageReference")],
			[.. GetIncludes(elements, "ProjectReference").Select(static include => Path.GetFileNameWithoutExtension(include.Replace('\\', '/')))]);
	}

	/// <summary>
	/// Reads the value of a property that a scripting project has, from its project file or else from the defaults of
	/// <c>Directory.Build.props</c> at the root of the repository.
	/// </summary>
	/// <param name="project">The project name.</param>
	/// <param name="property">The property name, for example <c>Nullable</c>.</param>
	/// <returns>The trimmed value, or <see langword="null"/> when neither file sets the property.</returns>
	public static string? ReadProperty(string project, string property)
	{
		return ReadPropertyOf(GetProjectPath(project), property)
			?? ReadPropertyOf(Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "Directory.Build.props"), property);
	}

	private static string? ReadPropertyOf(string file, string property)
	{
		return XDocument.Load(file)
			.Descendants()
			.FirstOrDefault(element => element.Name.LocalName == property)
			?.Value.Trim();
	}

	/// <summary>
	/// Reads the restore result of a scripting project (<c>obj/project.assets.json</c>), which lists every resolved package,
	/// the transitive ones included.
	/// </summary>
	/// <param name="project">The project name.</param>
	/// <returns>The resolved package ids and the framework references of the project.</returns>
	public static ProjectAssets ReadAssets(string project)
	{
		string path = Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombLib", project, "obj", "project.assets.json");

		using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
		JsonElement root = document.RootElement;

		string[] packages = [.. root.GetProperty("libraries").EnumerateObject()
			.Where(static library => library.Value.GetProperty("type").GetString() == "package")
			.Select(static library => library.Name[..library.Name.IndexOf('/')])];

		string[] projects = [.. root.GetProperty("libraries").EnumerateObject()
			.Where(static library => library.Value.GetProperty("type").GetString() == "project")
			.Select(static library => library.Name[..library.Name.IndexOf('/')])];

		string[] frameworkReferences = [.. root.GetProperty("project").GetProperty("frameworks").EnumerateObject()
			.Where(static framework => framework.Value.TryGetProperty("frameworkReferences", out _))
			.SelectMany(static framework => framework.Value.GetProperty("frameworkReferences").EnumerateObject().Select(static reference => reference.Name))];

		return new(packages, frameworkReferences) { Projects = projects };
	}

	private static string GetProjectPath(string project)
		=> Path.Combine(ScriptingAssemblies.FindRepositoryRoot(), "TombLib", project, project + ".csproj");

	private static bool IsTrue(XElement element)
		=> string.Equals(element.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase);

	private static IEnumerable<string> GetIncludes(XElement[] elements, string itemName)
	{
		return elements
			.Where(element => element.Name.LocalName == itemName)
			.Select(static element => element.Attribute("Include")?.Value)
			.OfType<string>();
	}
}

/// <summary>
/// What a project file declares.
/// </summary>
/// <param name="Name">The project name.</param>
/// <param name="TargetFrameworks">Every <c>TargetFramework</c> value in the file; empty when the file inherits the default.</param>
/// <param name="UsesWpf">Whether <c>UseWPF</c> is switched on.</param>
/// <param name="UsesWindowsForms">Whether <c>UseWindowsForms</c> is switched on.</param>
/// <param name="Packages">The ids of the package references.</param>
/// <param name="ProjectReferences">The names of the referenced projects.</param>
internal sealed record ProjectFile(
	string Name,
	string[] TargetFrameworks,
	bool UsesWpf,
	bool UsesWindowsForms,
	string[] Packages,
	string[] ProjectReferences);

/// <summary>
/// What a restore resolved for a project.
/// </summary>
/// <param name="Packages">Every resolved package id, direct and transitive.</param>
/// <param name="FrameworkReferences">The shared frameworks the project references, for example <c>Microsoft.WindowsDesktop.App.WPF</c>.</param>
internal sealed record ProjectAssets(string[] Packages, string[] FrameworkReferences)
{
	/// <summary>
	/// Gets the names of the projects the restore resolved, the transitive ones included.
	/// </summary>
	public string[] Projects { get; init; } = [];
}
