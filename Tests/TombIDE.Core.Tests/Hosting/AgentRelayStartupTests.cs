using System.Diagnostics;
using System.Text;
using TestSupport;

namespace TombIDE.Core.Tests.Hosting;

/// <summary>
/// Starts the real executable of TombIDE in relay mode: it must answer the agent over its standard streams before any UI library loads, create no window, and end when
/// the agent closes its input. The relay finds no running instance here (the bridge is off by default), so it answers what it can answer itself.
/// </summary>
[TestClass]
public class AgentRelayStartupTests
{
	private static readonly TimeSpan s_timeout = TimeSpan.FromSeconds(20);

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

		Assert.IsNotNull(exe, "TombIDE.exe was not built.");

		var startInfo = new ProcessStartInfo(exe, "--mcp-relay")
		{
			WorkingDirectory = Path.GetDirectoryName(exe)!,
			UseShellExecute = false,
			RedirectStandardInput = true,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
			CreateNoWindow = true
		};

		using Process process = Process.Start(startInfo)!;

		try
		{
			// A ping is the one request that the relay answers by itself without a bridge, so its answer shows that the relay runs.
			process.StandardInput.WriteLine("""{"jsonrpc":"2.0","id":1,"method":"ping"}""");
			process.StandardInput.Flush();

			Task<string?> answer = process.StandardOutput.ReadLineAsync();

			Assert.IsTrue(answer.Wait(s_timeout), "The relay did not answer the ping.");
			StringAssert.Contains(answer.Result, "\"id\":1", "The answer names the request.");
			StringAssert.Contains(answer.Result, "\"result\"", "The relay answers a ping without a bridge.");

			string[] loaded = [.. process.Modules.Cast<ProcessModule>().Select(static module => Path.GetFileNameWithoutExtension(module.ModuleName))];
			string[] ui = [.. s_uiAssemblies.Where(name => loaded.Contains(name, StringComparer.OrdinalIgnoreCase))];

			// The relay is code of the workbench library: the list must see that managed assembly, or the check below proves nothing.
			CollectionAssert.Contains(loaded, "TombLib.Workbench");
			Assert.AreEqual(0, ui.Length, "The relay loaded UI libraries: " + string.Join(", ", ui));
			Assert.AreEqual(IntPtr.Zero, process.MainWindowHandle, "The relay created a window.");

			// The agent closes its input, which ends the relay.
			process.StandardInput.Close();

			Assert.IsTrue(process.WaitForExit(s_timeout), "The relay did not end when the agent closed its input.");
			Assert.AreEqual(0, process.ExitCode);
			Assert.AreEqual(string.Empty, process.StandardOutput.ReadToEnd(), "The relay writes nothing for the agent that the agent did not ask for.");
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
		string? root = RepositoryLocator.TryFindRoot();

		if (root is null)
			return null;

		bool release = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);
		string configuration = release ? "Release" : "Debug";
		string shared = Path.Combine(root, (release ? "BuildRelease" : "Build") + " (x64)", "net10.0-windows", "TombIDE.exe");
		string own = Path.Combine(root, "TombIDE", "TombIDE", "bin", "x64", configuration, "net10.0-windows", "TombIDE.exe");

		return new[] { shared, own }.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
	}
}
