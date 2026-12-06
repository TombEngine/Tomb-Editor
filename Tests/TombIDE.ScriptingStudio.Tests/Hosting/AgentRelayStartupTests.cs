using System.Diagnostics;
using System.IO;

namespace TombIDE.ScriptingStudio.Tests.Hosting;

/// <summary>
/// Starts the real TombIDE executable in relay mode (plan section 7): it must reach the bridge check before any UI library loads, create
/// no window, and say why when nobody listens (the bridge is off until phase 9).
/// </summary>
[TestClass]
public class AgentRelayStartupTests
{
	private static readonly string[] s_uiAssemblies =
	[
		"PresentationFramework",
		"PresentationCore",
		"WindowsBase",
		"System.Windows.Forms",
		"DarkUI",
		"DarkUI.WPF"
	];

	[TestMethod]
	public void RelayFlag_RunsTheRelayWithoutLoadingTheUiLibraries()
	{
		string? exe = FindTombIdeExecutable();

		Assert.IsNotNull(exe, "TombIDE.exe was not built next to the shared output folder.");

		var startInfo = new ProcessStartInfo(exe, "--mcp-relay")
		{
			WorkingDirectory = Path.GetDirectoryName(exe)!,
			UseShellExecute = false,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};

		using Process process = Process.Start(startInfo)!;

		try
		{
			// The relay waits a few seconds for the application; look at what it has loaded in the meantime.
			Thread.Sleep(1500);

			Assert.IsFalse(process.HasExited, "The relay exited at once.");

			string[] loaded = [.. process.Modules.Cast<ProcessModule>().Select(static module => Path.GetFileNameWithoutExtension(module.ModuleName))];
			string[] ui = [.. s_uiAssemblies.Where(name => loaded.Contains(name, StringComparer.OrdinalIgnoreCase))];

			// The list must see managed assemblies at all, or the check below proves nothing.
			CollectionAssert.Contains(loaded, "Nickelony.Toolkit.Commands.Mcp");
			Assert.AreEqual(0, ui.Length, "The relay loaded UI libraries before it connected: " + string.Join(", ", ui));
			Assert.AreEqual(IntPtr.Zero, process.MainWindowHandle, "The relay created a window.");

			Assert.IsTrue(process.WaitForExit(TimeSpan.FromSeconds(20)), "The relay did not give up.");
			Assert.AreEqual(1, process.ExitCode);

			string error = process.StandardError.ReadToEnd();
			Assert.IsTrue(error.Length > 0, "The relay should say on standard error why it could not connect.");
			Assert.AreEqual(string.Empty, process.StandardOutput.ReadToEnd(), "The relay writes only what the application sends to standard output.");
		}
		finally
		{
			if (!process.HasExited)
				process.Kill(entireProcessTree: true);
		}
	}

	private static string? FindTombIdeExecutable()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		if (directory is null)
			return null;

		// The test project and the shared output use the same configuration and platform.
		string configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? "BuildRelease" : "Build";
		string platform = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}x86{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ? "x86" : "x64";
		string path = Path.Combine(directory.FullName, $"{configuration} ({platform})", "net10.0-windows", "TombIDE.exe");

		return File.Exists(path) ? path : null;
	}
}
