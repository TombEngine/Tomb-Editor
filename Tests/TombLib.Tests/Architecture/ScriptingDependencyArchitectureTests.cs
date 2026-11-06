using System.Reflection;
using Nickelony.CodeKit.Editor.Indentation;
using Nickelony.CodeKit.Text;
using TombLib.Scripting.ClassicScript;
using TombLib.Scripting.GameFlowScript;
using TombLib.Scripting.Lua;
using TombLib.Scripting.TRX;
using TombLib.Scripting.UI.Bases;

namespace TombLib.Tests;

[TestClass]
public class ScriptingDependencyArchitectureTests
{
	private static readonly string[] ForbiddenNeutralCoreReferences =
	[
		"AvalonEdit",
		"DarkUI",
		"DarkUI.WPF",
		"PresentationFramework",
		"WindowsBase",
		"System.Windows.Forms",
		"TombLib",
		"TombLib.Forms",
		"TombLib.WPF"
	];

	// The neutral core is the text model and the editor logic.
	private static readonly Assembly[] NeutralCoreAssemblies = [typeof(TextRange).Assembly, typeof(IndentationOperations).Assembly];

	[TestMethod]
	public void NeutralCore_DoesNotReferenceUiOrHostAssemblies()
	{
		string[] offending = NeutralCoreAssemblies.SelectMany(GetReferencedAssemblyNames)
			.Where(static name => ForbiddenNeutralCoreReferences.Contains(name))
			.ToArray();

		Assert.AreEqual(0, offending.Length, "TombLib.Scripting must not reference UI or host assemblies: " + string.Join(", ", offending));
	}

	[TestMethod]
	public void NeutralCore_DoesNotReferenceSiblingScriptingProjects()
	{
		string[] siblingReferences = NeutralCoreAssemblies.SelectMany(GetReferencedAssemblyNames)
			.Where(static name => name.StartsWith("TombLib.Scripting", StringComparison.Ordinal))
			.ToArray();

		Assert.AreEqual(0, siblingReferences.Length, "TombLib.Scripting must not reference sibling scripting projects: " + string.Join(", ", siblingReferences));
	}

	[TestMethod]
	public void NeutralCore_RemainsDependencyFree()
	{
		foreach (Assembly neutralCore in NeutralCoreAssemblies)
		{
			Assert.IsFalse(
				ReferencesAssembly(neutralCore, "Nickelony.Lsp.Provider.Abstractions"),
				$"{neutralCore.GetName().Name} must remain dependency-free.");
		}
	}

	[TestMethod]
	public void EditorIntegrationProjects_ReferenceTheNeutralCore()
	{
		Assert.IsTrue(ReferencesAssembly(typeof(TextEditorBase).Assembly, "Nickelony.CodeKit.Editor"), "TombLib.Scripting.UI must reference Nickelony.CodeKit.Editor.");
		Assert.IsTrue(ReferencesAssembly(typeof(ClassicScriptEditor).Assembly, "Nickelony.CodeKit.Editor"), "TombLib.Scripting.ClassicScript must reference Nickelony.CodeKit.Editor.");
		Assert.IsTrue(ReferencesAssembly(typeof(GameFlowEditor).Assembly, "Nickelony.CodeKit.Editor"), "TombLib.Scripting.GameFlowScript must reference Nickelony.CodeKit.Editor.");
		Assert.IsTrue(ReferencesAssembly(typeof(TRXEditor).Assembly, "Nickelony.CodeKit.Editor"), "TombLib.Scripting.TRX must reference Nickelony.CodeKit.Editor.");
		Assert.IsTrue(ReferencesAssembly(typeof(LuaEditor).Assembly, "Nickelony.CodeKit.Editor"), "TombLib.Scripting.Lua must reference Nickelony.CodeKit.Editor.");
	}

	private static string[] GetReferencedAssemblyNames(Assembly assembly)
	{
		return assembly.GetReferencedAssemblies()
			.Select(static reference => reference.Name)
			.OfType<string>()
			.ToArray();
	}

	private static bool ReferencesAssembly(Assembly assembly, string assemblyName)
		=> GetReferencedAssemblyNames(assembly).Contains(assemblyName, StringComparer.Ordinal);
}
