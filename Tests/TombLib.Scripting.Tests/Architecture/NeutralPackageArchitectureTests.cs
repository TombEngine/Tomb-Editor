using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.Text;
using System.Reflection;

namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Guards the neutral text model and editor logic packages that Layer A builds on: they must stay free of UI and host
/// assemblies and must not depend on the scripting projects or on the language server provider contract.
/// </summary>
[TestClass]
public class NeutralPackageArchitectureTests
{
	private static readonly string[] s_forbiddenReferences =
	[
		"AvalonEdit",
		"ICSharpCode.AvalonEdit",
		"DarkUI",
		"DarkUI.WPF",
		"PresentationFramework",
		"WindowsBase",
		"System.Windows.Forms",
		"TombLib",
		"TombLib.Forms",
		"TombLib.WPF"
	];

	// The neutral packages are the text model and the editor logic.
	private static readonly Assembly[] s_neutralAssemblies = [typeof(TextRange).Assembly, typeof(IndentationOperations).Assembly];

	[TestMethod]
	public void NeutralPackages_DoNotReferenceUiOrHostAssemblies()
	{
		string[] offending = [.. s_neutralAssemblies
			.SelectMany(ScriptingAssemblies.GetReferencedNames)
			.Where(static name => s_forbiddenReferences.Contains(name))];

		Assert.AreEqual(0, offending.Length, "The neutral packages must not reference UI or host assemblies: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void NeutralPackages_DoNotReferenceTheScriptingProjects()
	{
		string[] offending = [.. s_neutralAssemblies
			.SelectMany(ScriptingAssemblies.GetReferencedNames)
			.Where(static name => name.StartsWith("TombLib.Scripting", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, "The neutral packages must not reference the scripting projects: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void NeutralPackages_DoNotReferenceTheLanguageServerProviderContract()
	{
		foreach (Assembly neutral in s_neutralAssemblies)
		{
			Assert.IsFalse(
				ScriptingAssemblies.GetReferencedNames(neutral).Contains("Nickelony.Lsp.Provider.Abstractions", StringComparer.Ordinal),
				$"{neutral.GetName().Name} must remain dependency-free.");
		}
	}

	[TestMethod]
	public void NeutralPackages_AreNotWindowsTargeted()
	{
		foreach (Assembly neutral in s_neutralAssemblies)
			Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(neutral), $"{neutral.GetName().Name} must not be Windows-targeted.");
	}
}
