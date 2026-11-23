using System.Reflection;
using System.Runtime.InteropServices;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Loads the WPF projects (the legacy editor framework and the editor host) as metadata only, so this test project needs no reference to them: it can be a plain
/// <c>net8.0</c> project once the language libraries are UI-free (phase 2), and nothing here runs WPF code.
/// </summary>
/// <remarks>
/// The legacy editor framework is built by a project reference that does not reference its assembly (see the project file),
/// which makes the solution build it first. The assembly is found in the shared output folder of the configuration that
/// the tests run in.
/// </remarks>
internal static class LegacyAssemblies
{
	private static readonly Lazy<MetadataLoadContext> s_context = new(CreateContext);

	/// <summary>
	/// Loads the legacy editor framework <c>TombLib.Scripting.UI</c> as metadata.
	/// </summary>
	/// <returns>The assembly; its types can be inspected but not run.</returns>
	public static Assembly LoadUi()
		=> s_context.Value.LoadFromAssemblyPath(FindOutputFile(ScriptingAssemblies.LegacyUi + ".dll"));

	/// <summary>
	/// Loads a project of the shared output folder as metadata, such as <c>TombLib.Workbench</c> (<c>net8.0</c>) or
	/// <c>TombLib.Workbench.Wpf</c> (<c>net8.0-windows</c>).
	/// </summary>
	/// <param name="assemblyName">The assembly name without the extension.</param>
	/// <returns>The assembly; its types can be inspected but not run.</returns>
	public static Assembly LoadFromOutput(string assemblyName)
		=> s_context.Value.LoadFromAssemblyPath(FindOutputFile(assemblyName + ".dll"));

	/// <summary>
	/// Loads the editor host <c>TombLib.Scripting.Wpf</c> as metadata, so a rule can read its references without WPF.
	/// </summary>
	/// <returns>The assembly; its types can be inspected but not run.</returns>
	public static Assembly LoadEditorHost()
		=> s_context.Value.LoadFromAssemblyPath(FindOutputFile(ScriptingAssemblies.EditorHost + ".dll"));

	private static MetadataLoadContext CreateContext()
	{
		string runtime = RuntimeEnvironment.GetRuntimeDirectory();
		string output = Path.GetDirectoryName(FindOutputFile(ScriptingAssemblies.LegacyUi + ".dll")) ?? string.Empty;

		// The first folder that holds an assembly name wins: runtime, then the desktop runtime, the test output, the build output.
		string[] folders = [runtime, .. FindDesktopRuntime(runtime), AppContext.BaseDirectory, output, Path.Combine(Path.GetDirectoryName(output) ?? string.Empty, "net8.0")];
		string[] files = [.. folders.Where(Directory.Exists).SelectMany(static folder => Directory.EnumerateFiles(folder, "*.dll"))];

		return new(new PathAssemblyResolver(files), typeof(object).Assembly.GetName().Name);
	}

	private static string[] FindDesktopRuntime(string runtime)
	{
		string shared = Path.GetDirectoryName(Path.GetDirectoryName(runtime.TrimEnd(Path.DirectorySeparatorChar))) ?? string.Empty;
		string desktop = Path.Combine(shared, "Microsoft.WindowsDesktop.App");

		if (!Directory.Exists(desktop))
			return [];

		string? latest = Directory.EnumerateDirectories(desktop)
			.Where(static folder => Path.GetFileName(folder).StartsWith("8.", StringComparison.Ordinal))
			.Order(StringComparer.Ordinal)
			.LastOrDefault();

		return latest is null ? [] : [latest];
	}

	private static string FindOutputFile(string fileName)
	{
		string root = ScriptingAssemblies.FindRepositoryRoot();
		string folder = AppContext.BaseDirectory.Contains(Path.DirectorySeparatorChar + "Release" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
			? "BuildRelease (x64)"
			: "Build (x64)";
		string path = Path.Combine(root, folder, "net8.0-windows", fileName);

		// The net8.0 projects build to their own folder next to it.
		string neutralPath = Path.Combine(root, folder, "net8.0", fileName);

		return File.Exists(path)
			? path
			: File.Exists(neutralPath)
				? neutralPath
				: throw new FileNotFoundException($"Build the solution first: {fileName} is not in '{Path.GetDirectoryName(path)}'.", path);
	}
}
