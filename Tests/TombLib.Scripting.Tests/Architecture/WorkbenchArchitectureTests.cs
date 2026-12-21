namespace TombLib.Scripting.Tests.Architecture;

/// <summary>
/// Enforces the Layer C rules: the shared workbench infrastructure has no scripting
/// references; <c>TombLib.Workbench</c> is a <c>net10.0</c> library over the neutral Toolkit packages only, and
/// <c>TombLib.Workbench.Wpf.Hosting</c> and <c>TombLib.Workbench.Wpf</c> add the WPF half (the editor-free hosting part and the part
/// that faces the editor). The three projects are built before the tests and read as metadata (<see cref="OutputAssemblies"/>), like the
/// editor host, so the test host does not load their packages.
/// </summary>
[TestClass]
public class WorkbenchArchitectureTests
{
	private const string Workbench = "TombLib.Workbench";
	private const string WorkbenchWpf = "TombLib.Workbench.Wpf";
	private const string WorkbenchWpfHosting = "TombLib.Workbench.Wpf.Hosting";

	private static readonly string[] s_allowedWorkbenchPackages =
	[
		"Nickelony.Toolkit.AsyncCoordination",
		"Nickelony.Toolkit.AtomicFiles",
		"Nickelony.Toolkit.Commands",
		"Nickelony.Toolkit.Commands.Surface",
		"Nickelony.Toolkit.KeyBindings",
		"Nickelony.Toolkit.Settings",
		"Nickelony.Toolkit.Settings.KeyBindings",
		"Nickelony.Toolkit.Settings.QuickPick",
		"Nickelony.Toolkit.MessageBox",
		"Nickelony.Toolkit.QuickPick",
		"Nickelony.Toolkit.QuickPick.Commands",
		"Nickelony.Toolkit.Commands.Mcp",
		"Nickelony.Toolkit.LocalPaths",
		"Nickelony.Toolkit.OperationTracking",
		// The per-user pipe of the agent bridge: a named pipe on Windows and a Unix socket elsewhere.
		"Nickelony.Toolkit.UserPipes",
		"System.Text.Json",
		"Microsoft.Extensions.DependencyInjection.Abstractions",
		"Microsoft.Extensions.Logging.Abstractions"
	];

	[TestMethod]
	public void Workbench_TargetsNet10WithoutWindows()
		=> Assert.IsFalse(ScriptingAssemblies.IsWindowsTargeted(OutputAssemblies.LoadFromOutput(Workbench)), "TombLib.Workbench must target net10.0.");

	[TestMethod]
	public void WorkbenchWpf_TargetsWindows()
		=> Assert.IsTrue(ScriptingAssemblies.IsWindowsTargeted(OutputAssemblies.LoadFromOutput(WorkbenchWpf)), "TombLib.Workbench.Wpf must target net10.0-windows.");

	[TestMethod]
	public void Workbench_OnlyReferencesNeutralToolkitPackages()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadFromOutput(Workbench))
			.Where(static name => !ScriptingAssemblies.IsFramework(name) && !s_allowedWorkbenchPackages.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Workbench may reference only the neutral Toolkit packages: " + string.Join(", ", offending));
	}

	[DataTestMethod]
	[DataRow(Workbench)]
	[DataRow(WorkbenchWpf)]
	[DataRow(WorkbenchWpfHosting)]
	public void Workbench_ReferencesNoScriptingProject(string assemblyName)
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadFromOutput(assemblyName))
			.Where(static name => IsScriptingOrHost(name))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} must not reference scripting or the host: {string.Join(", ", offending)}");
	}

	[TestMethod]
	public void WorkbenchWpf_ReferencesTheNeutralWorkbench()
		=> Assert.IsTrue(ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadFromOutput(WorkbenchWpf)).Contains(Workbench), "TombLib.Workbench.Wpf must build on TombLib.Workbench.");

	[TestMethod]
	public void Workbench_ReferencesNoUiAssembly()
	{
		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadFromOutput(Workbench))
			.Where(static name => ScriptingAssemblies.ForbiddenInLayerA.Contains(name, StringComparer.Ordinal))];

		Assert.AreEqual(0, offending.Length, "TombLib.Workbench must stay UI-free: " + string.Join(", ", offending));
	}

	// The agent bridge speaks over a named pipe of the current user and opens no port: the workbench must not reference an assembly
	// that listens on the network, so a web page or another machine cannot reach it. Only the direct references of each assembly are read.
	// The MCP server of the toolkit is the one that a listener would appear in, so it is read too (its protocol package ModelContextProtocol.Core
	// references System.Net.Http for its client transports, which is not a listener and is not read here).
	[DataTestMethod]
	[DataRow(Workbench)]
	[DataRow(WorkbenchWpf)]
	[DataRow(WorkbenchWpfHosting)]
	[DataRow("Nickelony.Toolkit.Commands.Mcp")]
	public void Workbench_ReferencesNoNetworkingAssembly(string assemblyName)
	{
		string[] networking = ["System.Net.Sockets", "System.Net.HttpListener", "System.Net.WebSockets", "System.Net.WebSockets.Client", "System.Net.Http", "System.Net.Security", "System.Net.Quic", "System.Net.ServerSentEvents"];

		string[] offending = [.. ScriptingAssemblies.GetReferencedNames(OutputAssemblies.LoadFromOutput(assemblyName))
			.Where(name => networking.Contains(name, StringComparer.Ordinal) || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal))];

		Assert.AreEqual(0, offending.Length, $"{assemblyName} must open no network listener: {string.Join(", ", offending)}");
	}

	private static bool IsScriptingOrHost(string name)
		=> name.StartsWith("TombLib.Scripting", StringComparison.Ordinal) || name.StartsWith("TombIDE", StringComparison.Ordinal);
}
