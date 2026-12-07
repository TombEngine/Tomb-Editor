using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The assemblies, projects and allowed references of the target layering (plan section 2.1), shared by the architecture tests.
/// </summary>
internal static class ScriptingAssemblies
{
	/// <summary>The Layer A core assembly.</summary>
	public const string Core = "TombLib.Scripting";

	/// <summary>The Layer A project that holds engine profile data, registries and integrations (created in phase 2).</summary>
	public const string Engines = "TombLib.Scripting.Engines";

	/// <summary>The Layer B editor host (created in phase 3); it is WPF by design and not governed by the Layer A rules.</summary>
	public const string EditorHost = "TombLib.Scripting.Wpf";

	/// <summary>
	/// The application theme project (<c>TombLib/TombLib.Theming.Wpf</c>): the one project beside the core that the editor host may reference, because the editor colours
	/// contributor of the host (<c>EditorColorsContributor</c>) is a part of the window theme and Tomb Editor will host the editor without the studio (R9 decision D22).
	/// It knows no editor and no studio.
	/// </summary>
	public const string Theming = "TombLib.Theming.Wpf";

	/// <summary>The tests project of the editor host (below <c>Tests/</c>); new code under the same rules as the host.</summary>
	public const string EditorHostTests = "TombLib.Scripting.Wpf.Tests";

	/// <summary>The Scripting Studio (Layer D, <c>TombIDE/TombIDE.ScriptingStudio</c>); no library below it may reference it.</summary>
	public const string Studio = "TombIDE.ScriptingStudio";

	/// <summary>The language libraries of Layer A.</summary>
	public static readonly string[] Languages =
	[
		"TombLib.Scripting.IrisScript",
		"TombLib.Scripting.GameFlowScript",
		"TombLib.Scripting.TRX",
		"TombLib.Scripting.Lua"
	];

	/// <summary>
	/// Packages a Layer A project may list only to pin the version that the shared output folder holds (Directory.Build.props, plan
	/// 7.1): they add no compiled reference, and <see cref="AllowedInLayerA"/> does not list them.
	/// </summary>
	public static readonly string[] SharedOutputPins = ["System.IO.Pipelines"];

	/// <summary>Assemblies and prefixes that Layer A must never reference (plan section 2.1).</summary>
	public static readonly string[] ForbiddenInLayerA =
	[
		"PresentationFramework",
		"PresentationCore",
		"WindowsBase",
		"ICSharpCode.AvalonEdit",
		"System.Windows.Forms",
		"TombLib",
		"TombLib.WPF",
		"TombLib.Forms",
		"DarkUI",
		"DarkUI.WPF",
		Studio
	];

	/// <summary>Package ids and name fragments that no Layer A project may resolve, directly or through another package.</summary>
	public static readonly string[] ForbiddenPackageFragments =
	[
		".Wpf",
		".WinForms",
		"Avalonia",
		"AvalonEdit",
		"AvalonDock",
		"DarkUI",
		"WindowsBase",
		"PresentationFramework",
		"Microsoft.WindowsDesktop",
		"System.Windows.",
		"System.Drawing",
		"SharpDX",
		"NAudio",
		"AssimpNet"
	];

	/// <summary>
	/// The packages and assemblies every Layer A project may reference besides the framework (plan section 2.1). References
	/// that only one language may use are in <see cref="LanguageOnlyReferences"/>, and the scripting projects themselves in
	/// <see cref="GetAllowedScriptingProjects"/>.
	/// </summary>
	public static readonly string[] AllowedInLayerA =
	[
		"Nickelony.CodeKit.Text",
		"Nickelony.CodeKit.LanguageFeatures",
		"Nickelony.CodeKit.LanguageFeatures.Controllers",
		"Nickelony.CodeKit.Editor",
		"Nickelony.Toolkit.AsyncCoordination",
		"Nickelony.Toolkit.ColorSpaces",
		"Nickelony.Toolkit.FileEnumeration",
		"Nickelony.Toolkit.LocalPaths",
		"Nickelony.Toolkit.Subprocess",
		"Nickelony.Toolkit.TextFiles",
		"Nickelony.Lsp.Provider.Abstractions",
		"Microsoft.Extensions.Logging.Abstractions"
	];

	/// <summary>
	/// References that exactly one language may use (plan section 2.1): the TRNG compiler and NCalc for IrisScript (NCalc
	/// until T48 stage B), the language server client stack for Lua.
	/// </summary>
	public static readonly IReadOnlyDictionary<string, string[]> LanguageOnlyReferences = new Dictionary<string, string[]>
	{
		["TombLib.Scripting.IrisScript"] = ["IrisScript.Compiler", "IrisScript.Core", "IrisScript.LanguageService", "NCalc", "CoreCLR-NCalc"],
		["TombLib.Scripting.Lua"] = ["Nickelony.Lsp.Lua", "Nickelony.Lsp.Provider", "Nickelony.Lsp.Client"]
	};

	private static readonly Lazy<HashSet<string>> s_frameworkAssemblies = new(LoadFrameworkAssemblies);

	/// <summary>
	/// Gets the scripting projects that a Layer A project may reference: the core references none (it is the sink), a language
	/// references the core only, and the engines project references the core and every language.
	/// </summary>
	/// <param name="project">The Layer A project.</param>
	/// <returns>The names of the allowed scripting projects.</returns>
	public static string[] GetAllowedScriptingProjects(string project) => project switch
	{
		Core => [],
		Engines => [Core, .. Languages],
		_ => [Core]
	};

	/// <summary>
	/// Determines whether an assembly or package is the shared framework: only <c>Microsoft.NETCore.App</c> counts, so
	/// <c>System.Drawing.Common</c>, <c>System.Management</c> and the <c>System.Windows.*</c> assemblies are not framework.
	/// </summary>
	/// <param name="name">The assembly name.</param>
	/// <returns><see langword="true"/> when the runtime ships the assembly in <c>Microsoft.NETCore.App</c>.</returns>
	public static bool IsFramework(string name)
		=> s_frameworkAssemblies.Value.Contains(name);

	/// <summary>
	/// Determines whether a Layer A project may reference an assembly, package or project by name.
	/// </summary>
	/// <param name="project">The Layer A project that references it.</param>
	/// <param name="name">The referenced assembly, package or project name.</param>
	/// <returns><see langword="true"/> when the reference is the framework, on the allowed list, allowed for this language only, or an allowed scripting project.</returns>
	public static bool IsAllowedInLayerA(string project, string name)
	{
		return IsFramework(name)
			|| AllowedInLayerA.Contains(name, StringComparer.Ordinal)
			|| GetAllowedScriptingProjects(project).Contains(name, StringComparer.Ordinal)
			|| (LanguageOnlyReferences.TryGetValue(project, out string[]? own) && own.Contains(name, StringComparer.Ordinal));
	}

	/// <summary>
	/// Determines whether an assembly references another assembly directly.
	/// </summary>
	/// <param name="assemblyName">The assembly to inspect.</param>
	/// <param name="referenced">The name of the referenced assembly.</param>
	/// <returns><see langword="true"/> when <paramref name="assemblyName"/> references <paramref name="referenced"/>.</returns>
	public static bool References(string assemblyName, string referenced)
		=> GetReferencedNames(Assembly.Load(assemblyName)).Contains(referenced, StringComparer.Ordinal);

	/// <summary>
	/// Gets the names of the assemblies that an assembly references.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <returns>The referenced assembly names.</returns>
	public static string[] GetReferencedNames(Assembly assembly)
	{
		return [.. assembly.GetReferencedAssemblies()
			.Select(static reference => reference.Name)
			.OfType<string>()];
	}

	/// <summary>
	/// Determines whether an assembly is built for Windows, which Layer A must not be. The attributes are read as metadata, so
	/// the rule works for assemblies loaded into a <see cref="MetadataLoadContext"/> as well.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <returns><see langword="true"/> when the assembly carries a target platform or supported OS platform attribute.</returns>
	public static bool IsWindowsTargeted(Assembly assembly)
	{
		return assembly.GetCustomAttributesData()
			.Any(static attribute => attribute.AttributeType.Name is "TargetPlatformAttribute" or "SupportedOSPlatformAttribute");
	}

	/// <summary>
	/// Finds the repository root, the folder that holds <c>Tomb Editor.sln</c>.
	/// </summary>
	/// <returns>The full path of the repository root.</returns>
	public static string FindRepositoryRoot()
	{
		DirectoryInfo? directory = new(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		return directory?.FullName ?? throw new DirectoryNotFoundException("Tomb Editor.sln was not found above " + AppContext.BaseDirectory);
	}

	private static HashSet<string> LoadFrameworkAssemblies()
	{
		// The trusted platform assemblies of the test host; only the ones in the shared Microsoft.NETCore.App folder are framework.
		string platformAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string ?? string.Empty;
		string marker = Path.DirectorySeparatorChar + "Microsoft.NETCore.App" + Path.DirectorySeparatorChar;

		HashSet<string> assemblies = new(
			platformAssemblies.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
				.Where(path => path.Contains(marker, StringComparison.OrdinalIgnoreCase))
				.Select(static path => Path.GetFileNameWithoutExtension(path)),
			StringComparer.Ordinal);

		// The shared runtime ships a WindowsBase facade, but the name belongs to WPF: Layer A never uses it, whichever host runs the tests.
		assemblies.Remove("WindowsBase");

		return assemblies;
	}
}
