using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// The assemblies and allowed references of the target layering (plan section 2.1), shared by the architecture tests.
/// </summary>
internal static class ScriptingAssemblies
{
	/// <summary>The Layer A core assembly.</summary>
	public const string Core = "TombLib.Scripting";

	/// <summary>The Layer A project that holds engine profile data, registries and integrations (created in phase 2).</summary>
	public const string Engines = "TombLib.Scripting.Engines";

	/// <summary>The legacy editor framework, kept for the current WPF studio and deleted at the end of phase 5 (T23).</summary>
	public const string LegacyUi = "TombLib.Scripting.UI";

	/// <summary>The current WPF studio, deleted at the end of phase 5 (T23).</summary>
	public const string LegacyStudio = "TombIDE.ScriptingStudio";

	/// <summary>The language libraries of Layer A.</summary>
	public static readonly string[] Languages =
	[
		"TombLib.Scripting.ClassicScript",
		"TombLib.Scripting.GameFlowScript",
		"TombLib.Scripting.TRX",
		"TombLib.Scripting.Lua"
	];

	/// <summary>Assemblies the architecture rules do not apply to, until they are deleted (T23).</summary>
	public static readonly string[] Exempt = [LegacyUi, LegacyStudio];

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
		LegacyUi,
		LegacyStudio
	];

	/// <summary>The packages and projects Layer A may reference besides the framework (plan section 2.1).</summary>
	public static readonly string[] AllowedInLayerA =
	[
		"Nickelony.CodeKit.Text",
		"Nickelony.CodeKit.LanguageFeatures",
		"Nickelony.CodeKit.LanguageFeatures.Controllers",
		"Nickelony.CodeKit.Editor",
		"Nickelony.Toolkit.AsyncCoordination",
		"Nickelony.Toolkit.FileEnumeration",
		"Nickelony.Toolkit.LocalPaths",
		"Nickelony.Toolkit.Subprocess",
		"Nickelony.Toolkit.TextFiles",
		"Nickelony.Lsp.Provider.Abstractions",
		"Nickelony.Lsp.Provider",
		"Nickelony.Lsp.Client",
		"Nickelony.Lsp.Lua",
		"TRNGScriptCompiler",
		"TRNGScriptCompiler.LanguageService",
		"Microsoft.Extensions.Logging.Abstractions",
		Core,
		Engines,
		"TombLib.Scripting.ClassicScript",
		"TombLib.Scripting.GameFlowScript",
		"TombLib.Scripting.TRX",
		"TombLib.Scripting.Lua"
	];

	private static readonly string[] s_frameworkPrefixes = ["System", "Microsoft.CSharp", "netstandard", "mscorlib"];

	/// <summary>
	/// Loads an assembly by name.
	/// </summary>
	/// <param name="name">The assembly name.</param>
	/// <returns>The loaded assembly.</returns>
	public static Assembly Load(string name)
		=> Assembly.Load(name);

	/// <summary>
	/// Determines whether an assembly references another assembly directly.
	/// </summary>
	/// <param name="assemblyName">The assembly to inspect.</param>
	/// <param name="referenced">The name of the referenced assembly.</param>
	/// <returns><see langword="true"/> when <paramref name="assemblyName"/> references <paramref name="referenced"/>.</returns>
	public static bool References(string assemblyName, string referenced)
		=> GetReferencedNames(Load(assemblyName)).Contains(referenced, StringComparer.Ordinal);

	/// <summary>
	/// Determines whether an assembly is built for Windows, which Layer A must not be.
	/// </summary>
	/// <param name="assemblyName">The assembly to inspect.</param>
	/// <returns><see langword="true"/> when the assembly carries a target platform or supported OS platform attribute.</returns>
	public static bool IsWindowsTargeted(string assemblyName)
		=> IsWindowsTargeted(Load(assemblyName));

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
	/// Determines whether an assembly is built for Windows, which Layer A must not be.
	/// </summary>
	/// <param name="assembly">The assembly to inspect.</param>
	/// <returns><see langword="true"/> when the assembly carries a target platform or supported OS platform attribute.</returns>
	public static bool IsWindowsTargeted(Assembly assembly)
	{
		return assembly.GetCustomAttributes()
			.Any(static attribute => attribute.GetType().Name is "TargetPlatformAttribute" or "SupportedOSPlatformAttribute");
	}

	/// <summary>
	/// Determines whether a reference is allowed in Layer A: the framework, or a package or project of the allowed list.
	/// </summary>
	/// <param name="name">The referenced assembly name.</param>
	/// <returns><see langword="true"/> when the reference is allowed.</returns>
	public static bool IsAllowedInLayerA(string name)
	{
		if (name.StartsWith("System.Windows", StringComparison.Ordinal))
			return false;

		return s_frameworkPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal))
			|| AllowedInLayerA.Contains(name, StringComparer.Ordinal);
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
}
