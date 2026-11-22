namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the Layer C rules (plan sections 2.1 and 2.4, T38): the shared workbench infrastructure has no scripting
/// references; <c>TombLib.Workbench</c> is a <c>net8.0</c> library over the neutral Toolkit packages only, and
/// <c>TombLib.Workbench.Wpf</c> adds the WPF half. Both projects are created in phase 4, so the rules are ignored until then.
/// </summary>
[TestClass]
public class WorkbenchArchitectureTests
{
	private const string Phase4 = "Phase 4: TombLib.Workbench and TombLib.Workbench.Wpf are created.";

	private const string Workbench = "TombLib.Workbench";
	private const string WorkbenchWpf = "TombLib.Workbench.Wpf";

	private static readonly string[] s_allowedWorkbenchPackages =
	[
		"Nickelony.Toolkit.Commands",
		"Nickelony.Toolkit.Commands.Surface",
		"Nickelony.Toolkit.KeyBindings",
		"Nickelony.Toolkit.Settings",
		"Nickelony.Toolkit.Settings.KeyBindings",
		"Nickelony.Toolkit.QuickPick",
		"Nickelony.Toolkit.QuickPick.Commands",
		"Nickelony.Toolkit.Commands.Mcp",
		"Nickelony.Toolkit.LocalPaths",
		"Microsoft.Extensions.DependencyInjection.Abstractions",
		"Microsoft.Extensions.Logging.Abstractions"
	];

	[TestMethod]
	[Ignore(Phase4)]
	public void Workbench_TargetsNet8WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(ScriptingAssemblies.Load(Workbench)), "TombLib.Workbench must target net8.0, not net8.0-windows.");

	[TestMethod]
	[Ignore(Phase4)]
	public void Workbench_OnlyReferencesNeutralToolkitPackages()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(Workbench))
			.Where(static name => !IsFramework(name) && !s_allowedWorkbenchPackages.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Workbench may reference only the neutral Toolkit packages of plan section 2.1: " + string.Join(", ", offending));
	}

	[DataTestMethod]
	[DataRow(Workbench)]
	[DataRow(WorkbenchWpf)]
	[Ignore(Phase4)]
	public void Workbench_ReferencesNoScriptingProject(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(assemblyName))
			.Where(static name => name.StartsWith("TombLib.Scripting", StringComparison.Ordinal) || name.StartsWith("TombIDE", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} is shared infrastructure and must not reference scripting or the host: {string.Join(", ", offending)}");
	}

	[TestMethod]
	[Ignore(Phase4)]
	public void WorkbenchWpf_ReferencesTheNeutralWorkbench()
		=> Assert.IsTrue(ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(WorkbenchWpf)).Contains(Workbench, StringComparer.Ordinal), "TombLib.Workbench.Wpf must build on TombLib.Workbench.");

	[TestMethod]
	[Ignore(Phase4)]
	public void Workbench_ReferencesNoUiAssembly()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(ScriptingAssemblies.Load(Workbench))
			.Where(static name => ScriptingAssemblies.ForbiddenInLayerA.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Workbench must stay UI-free: " + string.Join(", ", offending));
	}

	private static bool IsFramework(string name)
		=> name.StartsWith("System", StringComparison.Ordinal) && !name.StartsWith("System.Windows", StringComparison.Ordinal)
			|| name is "netstandard" or "mscorlib";
}
