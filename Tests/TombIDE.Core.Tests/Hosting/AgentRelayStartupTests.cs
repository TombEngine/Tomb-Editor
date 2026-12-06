using System.Diagnostics;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// Starts the real executable of the new TombIDE in relay mode (plan step 4.8): it must reach the bridge check before any UI library loads, create no window, and say why when
/// nobody listens (the bridge is off by default, and the studio that serves it is hosted in step 8.1).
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
		"DarkUI.WPF",
		"TombLib.WPF"
	];

	[TestMethod]
	public void TheRelaySwitchRunsTheRelayWithoutLoadingTheUiLibraries()
	{
		string? exe = FindExecutable();

		Assert.IsNotNull(exe, "TombIDE.Wpf.exe was not built.");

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

			Assert.IsTrue(process.StandardError.ReadToEnd().Length > 0, "The relay should say on standard error why it could not connect.");
			Assert.AreEqual(string.Empty, process.StandardOutput.ReadToEnd(), "The relay writes only what the application sends to standard output.");
		}
		finally
		{
			if (!process.HasExited)
				process.Kill(entireProcessTree: true);
		}
	}

	// The executable is in the shared output folder after a build of the solution, and in the folder of its own project after a build of the project: the newer one counts.
	private static string? FindExecutable()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);

		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Tomb Editor.sln")))
			directory = directory.Parent;

		if (directory is null)
			return null;

		bool release = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
		string configuration = release ? "Release" : "Debug";
		string shared = Path.Combine(directory.FullName, (release ? "BuildRelease" : "Build") + " (x64)", "net10.0-windows", "TombIDE.Wpf.exe");
		string own = Path.Combine(directory.FullName, "TombIDE", "TombIDE.Wpf", "bin", "x64", configuration, "net10.0-windows", "TombIDE.Wpf.exe");

		return new[] { shared, own }.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
	}
}
